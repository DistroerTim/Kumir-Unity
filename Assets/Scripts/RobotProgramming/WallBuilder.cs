using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Builds or removes a wall on the nearest horizontal Grid cell boundary.</summary>
public sealed class WallBuilder : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Collider ground;
    [SerializeField] private Transform wallContainer;
    [SerializeField, Min(0.1f)] private float wallHeight = 1.5f;
    [SerializeField, Min(0.01f)] private float wallThickness = 0.2f;
    [SerializeField, Min(0f), Tooltip("0 uses the grid cell size along the wall.")] private float wallLength;
    [SerializeField] private bool buildingEnabled = true;

    private readonly Dictionary<GridBoundaryKey, WallGridPosition> placedWalls = new Dictionary<GridBoundaryKey, WallGridPosition>();
    private int wallLayer;

    private void Awake()
    {
        if (grid == null) grid = GetComponent<Grid>();
        if (mainCamera == null) mainCamera = Camera.main;
        if (wallContainer == null)
        {
            GameObject existing = GameObject.Find("Walls");
            if (existing != null) wallContainer = existing.transform;
            else
            {
                var container = new GameObject("Walls");
                wallContainer = container.transform;
            }
        }

        wallLayer = LayerMask.NameToLayer("Wall");
        if (grid == null || wallPrefab == null || mainCamera == null || ground == null || wallContainer == null)
        {
            Debug.LogError("WallBuilder: назначьте Grid, Wall Prefab, Main Camera, Ground и Walls в Inspector.", this);
            enabled = false;
            return;
        }
        if (wallLayer < 0)
        {
            Debug.LogError("WallBuilder: слой Wall отсутствует в Project Settings > Tags and Layers.", this);
            enabled = false;
            return;
        }

        foreach (WallGridPosition wall in wallContainer.GetComponentsInChildren<WallGridPosition>(true))
            placedWalls[wall.Boundary] = wall;
    }

    private void Update()
    {
        if (!buildingEnabled || !Input.GetMouseButtonDown(0)) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        TryBuildOrRemove(Input.mousePosition);
    }

    private void TryBuildOrRemove(Vector2 screenPosition)
    {
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, mainCamera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return;
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit hit = hits[0];
        WallGridPosition hitWall = GetWall(hit.collider);
        if (hitWall != null)
        {
            RemoveWall(hitWall);
            return;
        }
        if (hit.collider != ground) return;

        PlaceAtNearestBoundary(hit.point);
    }

    private void PlaceAtNearestBoundary(Vector3 hitPoint)
    {
        Vector3 gridLocalPoint = grid.transform.InverseTransformPoint(hitPoint);
        gridLocalPoint.y = 0.001f;
        Vector3Int cell = grid.WorldToCell(grid.transform.TransformPoint(gridLocalPoint));
        Vector3 cellCenter = grid.GetCellCenterWorld(cell);
        Vector3 stepX = grid.GetCellCenterWorld(cell + Vector3Int.right) - cellCenter;
        Vector3 stepZ = grid.GetCellCenterWorld(cell + new Vector3Int(0, 0, 1)) - cellCenter;
        if (stepX.sqrMagnitude < 0.000001f || stepZ.sqrMagnitude < 0.000001f) return;

        Vector3 axisX = stepX.normalized;
        Vector3 axisZ = stepZ.normalized;
        Vector3 relative = hitPoint - cellCenter;
        float localX = Vector3.Dot(relative, axisX);
        float localZ = Vector3.Dot(relative, axisZ);
        float distanceToXBoundary = Mathf.Abs(stepX.magnitude * 0.5f - Mathf.Abs(localX));
        float distanceToZBoundary = Mathf.Abs(stepZ.magnitude * 0.5f - Mathf.Abs(localZ));

        Vector3Int neighbor;
        Vector3 longAxis;
        float length;
        if (distanceToXBoundary <= distanceToZBoundary)
        {
            int direction = localX >= 0f ? 1 : -1;
            neighbor = cell + new Vector3Int(direction, 0, 0);
            longAxis = stepZ;
            length = wallLength > 0f ? wallLength : stepZ.magnitude;
        }
        else
        {
            int direction = localZ >= 0f ? 1 : -1;
            neighbor = cell + new Vector3Int(0, 0, direction);
            longAxis = stepX;
            length = wallLength > 0f ? wallLength : stepX.magnitude;
        }

        var key = new GridBoundaryKey(cell, neighbor);
        if (placedWalls.TryGetValue(key, out WallGridPosition existing) && existing != null) return;
        placedWalls.Remove(key);

        Vector3 midpoint = (cellCenter + grid.GetCellCenterWorld(neighbor)) * 0.5f;
        Vector3 up = grid.transform.up.normalized;
        float planeOffset = Vector3.Dot(midpoint - grid.transform.position, up);
        Vector3 position = midpoint + up * (wallHeight * 0.5f - planeOffset);
        Quaternion rotation = Quaternion.LookRotation(longAxis.normalized, up);

        GameObject wallObject = Instantiate(wallPrefab, position, rotation, wallContainer);
        wallObject.name = "Wall";
        wallObject.layer = wallLayer;
        wallObject.tag = "Wall";
        wallObject.transform.localScale = new Vector3(wallThickness, wallHeight, length);

        WallGridPosition wallPosition = wallObject.GetComponent<WallGridPosition>();
        if (wallPosition == null) wallPosition = wallObject.AddComponent<WallGridPosition>();
        wallPosition.SetBoundary(cell, neighbor);
        placedWalls[key] = wallPosition;
        Physics.SyncTransforms();
    }

    private void RemoveWall(WallGridPosition wall)
    {
        placedWalls.Remove(wall.Boundary);
        foreach (Collider wallCollider in wall.GetComponentsInChildren<Collider>())
            wallCollider.enabled = false;
        Destroy(wall.gameObject);
        Physics.SyncTransforms();
    }

    private WallGridPosition GetWall(Collider hitCollider)
    {
        if (hitCollider == null) return null;
        bool isWall = hitCollider.gameObject.layer == wallLayer || hitCollider.CompareTag("Wall");
        if (!isWall) return null;
        return hitCollider.GetComponentInParent<WallGridPosition>();
    }
}
