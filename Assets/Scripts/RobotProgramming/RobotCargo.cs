using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public sealed class RobotCargo : MonoBehaviour
{
    [SerializeField, Min(.01f)] private float liftDuration = .55f;
    [SerializeField, Min(.01f)] private float placeDuration = .55f;
    [SerializeField, Min(0)] private float hoverGap = .25f;
    [SerializeField, Min(0)] private float bobAmplitude = .07f;
    [SerializeField, Min(0)] private float bobFrequency = 2f;

    private readonly Dictionary<CargoBox, Pose> originals = new Dictionary<CargoBox, Pose>();
    private CargoBox carried;
    private Tween animationTween;
    private bool hovering;
    private float hoverStart;
    private float carriedHalfHeight = .5f;
    public bool LastSucceeded { get; private set; }

    private Vector3Int FrontCell(Grid grid)
    {
        Vector3Int cell = grid.WorldToCell(transform.position);
        Vector3 origin = grid.GetCellCenterWorld(cell);
        Vector3 right = (grid.GetCellCenterWorld(cell + Vector3Int.right) - origin).normalized;
        Vector3 up = (grid.GetCellCenterWorld(cell + new Vector3Int(0, 0, 1)) - origin).normalized;
        float x = Vector3.Dot(transform.forward, right);
        float z = Vector3.Dot(transform.forward, up);
        return cell + (Mathf.Abs(x) > Mathf.Abs(z)
            ? new Vector3Int(x >= 0 ? 1 : -1, 0, 0)
            : new Vector3Int(0, 0, z >= 0 ? 1 : -1));
    }

    private float GroundHeight(Collider robotCollider)
        => robotCollider != null ? robotCollider.bounds.min.y : transform.position.y - .5f;

    private bool WallBetween(Vector3 destination, float ground)
    {
        Vector3 origin = transform.position;
        origin.y = ground + Mathf.Max(.1f, (transform.position.y - ground));
        Vector3 direction = destination - origin;
        direction.y = 0f;
        float distance = direction.magnitude;
        if (distance < .001f) return false;
        int wallLayer = LayerMask.NameToLayer("Wall");
        int mask = wallLayer >= 0 ? 1 << wallLayer : ~0;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction / distance, distance, mask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.gameObject.layer == wallLayer || hit.collider.CompareTag("Wall")) return true;
        }
        return false;
    }

    private Vector3 HoverPosition()
    {
        float robotTop = GetComponent<Collider>() != null ? GetComponent<Collider>().bounds.max.y : transform.position.y + .5f;
        float half = carriedHalfHeight;
        return new Vector3(transform.position.x, robotTop + hoverGap + half +
            Mathf.Sin((Time.time - hoverStart) * bobFrequency) * bobAmplitude, transform.position.z);
    }

    public IEnumerator Execute(bool pickUp, Grid grid, Collider robotCollider, float speed)
    {
        LastSucceeded = false;
        if (grid == null) yield break;
        Vector3 center = grid.GetCellCenterWorld(FrontCell(grid));
        float ground = GroundHeight(robotCollider);
        // A wall can sit on the shared cell boundary without overlapping the
        // destination volume. Check the path before either cargo action.
        if (WallBetween(center, ground)) yield break;
        float cellWidth = Vector3.Distance(center, grid.GetCellCenterWorld(FrontCell(grid) + Vector3Int.right));
        if (cellWidth < .01f) yield break;

        if (pickUp)
        {
            if (carried != null) yield break;
            Vector3 probe = new Vector3(center.x, ground + cellWidth * .4f, center.z);
            Collider[] hits = Physics.OverlapBox(probe, new Vector3(cellWidth * .4f, cellWidth * .39f, cellWidth * .4f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            CargoBox found = null;
            foreach (Collider hit in hits)
            {
                CargoBox box = hit.GetComponentInParent<CargoBox>();
                if (box != null && grid.WorldToCell(box.transform.position).x == FrontCell(grid).x &&
                    grid.WorldToCell(box.transform.position).z == FrontCell(grid).z) { found = box; break; }
            }
            if (found == null) yield break;
            carried = found;
            if (!originals.ContainsKey(found)) originals.Add(found, new Pose(found.transform.position, found.transform.rotation));
            carriedHalfHeight = found.BoxCollider != null ? found.BoxCollider.bounds.extents.y : .5f;
            if (found.BoxCollider != null) found.BoxCollider.enabled = false;
            hoverStart = Time.time;
            Vector3 destination = HoverPosition();
            Vector3 arc = (found.transform.position + destination) * .5f + Vector3.up * .35f;
            animationTween = found.transform.DOPath(new[] { arc, destination }, liftDuration / Mathf.Max(.1f, speed), PathType.CatmullRom)
                .SetEase(Ease.InOutSine);
            yield return animationTween.WaitForCompletion();
            animationTween = null;
            hovering = true;
            LastSucceeded = true;
        }
        else
        {
            if (carried == null) yield break;
            Collider boxCollider = carried.BoxCollider;
            // Disabled colliders have empty bounds. Temporarily enable it to measure its size.
            Vector3 half = Vector3.one * (cellWidth * .3f);
            if (boxCollider != null)
            {
                boxCollider.enabled = true;
                half = boxCollider.bounds.extents;
                boxCollider.enabled = false;
            }
            Vector3 destination = new Vector3(center.x, ground + half.y + .01f, center.z);
            Collider[] occupied = Physics.OverlapBox(destination, half * .95f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in occupied)
                if (hit != robotCollider && hit.GetComponentInParent<CargoBox>() != carried) yield break;

            hovering = false;
            CargoBox placing = carried;
            Vector3 arc = (placing.transform.position + destination) * .5f + Vector3.up * .35f;
            animationTween = placing.transform.DOPath(new[] { arc, destination }, placeDuration / Mathf.Max(.1f, speed), PathType.CatmullRom)
                .SetEase(Ease.InOutSine);
            yield return animationTween.WaitForCompletion();
            animationTween = null;
            if (boxCollider != null) boxCollider.enabled = true;
            carried = null;
            LastSucceeded = true;
        }
    }

    private void LateUpdate()
    {
        if (hovering && carried != null) carried.transform.position = HoverPosition();
    }

    public void ResetCargo()
    {
        animationTween?.Kill(false);
        animationTween = null;
        hovering = false;
        carried = null;
        foreach (var entry in originals)
        {
            if (entry.Key == null) continue;
            entry.Key.transform.SetPositionAndRotation(entry.Value.position, entry.Value.rotation);
            if (entry.Key.BoxCollider != null) entry.Key.BoxCollider.enabled = true;
        }
        originals.Clear();
        Physics.SyncTransforms();
    }

    private void OnDestroy() => ResetCargo();
}
