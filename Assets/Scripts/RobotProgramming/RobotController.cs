using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>Executes logical X/Y commands on the world's horizontal X/Z grid plane.</summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class RobotController : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Rigidbody robotBody;
    [SerializeField] private Collider robotCollider;
    [SerializeField] private RobotWheelTrail wheelTrail;
    private RobotCargo cargo;
    public bool LastCargoSucceeded => cargo != null && cargo.LastSucceeded;
    [SerializeField, Min(0.01f)] private float movementSpeed = 4f;
    [SerializeField, Min(0.01f)] private float turnDuration = 0.2f;
    [SerializeField, Min(0.1f)] private float speedMultiplier = 1f;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private Sequence activeMovement;
    private Coroutine interpolationRestore;
    private RigidbodyInterpolation interpolationAfterReset;

    public Grid Grid => grid;
    public float SpeedMultiplier => speedMultiplier;

    public void SetSpeedMultiplier(float multiplier)
    {
        speedMultiplier = Mathf.Clamp(multiplier, 0.1f, 100f);
        if (activeMovement != null && activeMovement.IsActive())
            activeMovement.timeScale = speedMultiplier;
    }

    private void Awake()
    {
        if (robotBody == null) robotBody = GetComponent<Rigidbody>();
        if (robotCollider == null) robotCollider = GetComponent<Collider>();
        if (wheelTrail == null) wheelTrail = GetComponent<RobotWheelTrail>();
        if (wheelTrail == null) wheelTrail = gameObject.AddComponent<RobotWheelTrail>();
        cargo = GetComponent<RobotCargo>();
        if (cargo == null) cargo = gameObject.AddComponent<RobotCargo>();
        startPosition = robotBody != null ? robotBody.position : transform.position;
        startRotation = robotBody != null ? robotBody.rotation : transform.rotation;
        if (grid == null) Debug.LogError("RobotController: ссылка на Grid не назначена.", this);
        if (robotBody == null) Debug.LogError("RobotController: для физических столкновений добавьте Rigidbody.", this);
    }

    /// <summary>Restores the pose captured when the scene started and cancels any active tween.</summary>
    public void ResetToStartPoint()
    {
        CancelMovement();
        if (cargo != null) cargo.ResetCargo();
        if (robotBody != null)
        {
            if (interpolationRestore != null)
            {
                StopCoroutine(interpolationRestore);
                interpolationRestore = null;
            }

            RigidbodyInterpolation interpolation = robotBody.interpolation;
            if (interpolation == RigidbodyInterpolation.None && interpolationAfterReset != RigidbodyInterpolation.None)
                interpolation = interpolationAfterReset;

            // Rigidbody interpolation blends from the old physics pose, which
            // makes a teleport look like a slow move and turn. Snap with it off,
            // then restore it after one physics tick for smooth DOTween travel.
            robotBody.interpolation = RigidbodyInterpolation.None;
            robotBody.position = startPosition;
            robotBody.rotation = startRotation;
            robotBody.linearVelocity = Vector3.zero;
            robotBody.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(startPosition, startRotation);
            Physics.SyncTransforms();

            interpolationAfterReset = interpolation;
            if (interpolation != RigidbodyInterpolation.None)
                interpolationRestore = StartCoroutine(RestoreInterpolationAfterPhysicsStep());
        }
        else
        {
            transform.SetPositionAndRotation(startPosition, startRotation);
            Physics.SyncTransforms();
        }
    }

    public void CancelMovement()
    {
        if (wheelTrail != null) wheelTrail.StopSampling();
        if (activeMovement != null)
        {
            activeMovement.Kill(false);
            activeMovement = null;
        }
        if (robotBody != null)
        {
            robotBody.linearVelocity = Vector3.zero;
            robotBody.angularVelocity = Vector3.zero;
        }
    }

    public void ClearTrail()
    {
        if (wheelTrail != null) wheelTrail.ClearTrail();
    }

    private IEnumerator RestoreInterpolationAfterPhysicsStep()
    {
        yield return new WaitForFixedUpdate();
        if (robotBody != null) robotBody.interpolation = interpolationAfterReset;
        interpolationRestore = null;
    }

    public IEnumerator Execute(RobotCommand command)
    {
        if (command.Type == RobotCommandType.RotateRelative || command.Type == RobotCommandType.RotateAbsolute)
        {
            if (grid == null) yield break;
            float angle;
            if (command.Type == RobotCommandType.RotateRelative) angle = command.Angle;
            else
            {
                Vector3Int cell = grid.WorldToCell(transform.position);
                Vector3 forward = grid.GetCellCenterWorld(cell + new Vector3Int(0, 0, 1)) - grid.GetCellCenterWorld(cell);
                forward.y = 0;
                float targetYaw = Quaternion.LookRotation(forward, Vector3.up).eulerAngles.y + command.Angle;
                angle = Mathf.DeltaAngle(transform.eulerAngles.y, targetYaw);
            }
            if (Mathf.Abs(angle) < .001f) yield break;
            float rotationDuration = Mathf.Max(.01f, turnDuration * Mathf.Abs(angle) / 90f);
            Vector3 euler = new Vector3(0, transform.eulerAngles.y + angle, 0);
            activeMovement = DOTween.Sequence().SetLink(gameObject).SetUpdate(UpdateType.Fixed);
            activeMovement.timeScale = speedMultiplier;
            if (robotBody != null)
                activeMovement.Append(robotBody.DORotate(euler, rotationDuration, RotateMode.FastBeyond360).SetEase(Ease.InOutSine));
            else
                activeMovement.Append(transform.DORotate(euler, rotationDuration, RotateMode.FastBeyond360).SetEase(Ease.InOutSine));
            yield return activeMovement.WaitForCompletion();
            activeMovement = null;
            yield break;
        }
        if (command.Type == RobotCommandType.PickUp || command.Type == RobotCommandType.Place)
        {
            if (cargo != null)
                yield return cargo.Execute(command.Type == RobotCommandType.PickUp, grid, robotCollider, speedMultiplier);
            yield break;
        }
        if (grid == null)
        {
            Debug.LogError($"Строка {command.SourceLine}: невозможно выполнить команду, Grid не назначен.", this);
            yield break;
        }

        // The language uses X/Y for its 2D board, while the scene board lies on world X/Z.
        // Grid's 3D cell Y is held fixed; the robot's world height is preserved below.
        Vector3 target = GetCommandTarget(command);
        float duration = Vector3.Distance(transform.position, target) / Mathf.Max(movementSpeed, 0.01f);
        if (duration <= 0f)
        {
            transform.position = target;
            yield break;
        }

        Vector3 direction = target - transform.position;
        direction.y = 0f;
        Quaternion targetRotation = direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction, Vector3.up)
            : transform.rotation;

        float groundHeight = robotCollider != null ? robotCollider.bounds.min.y : transform.position.y;
        if (wheelTrail != null) wheelTrail.BeginMove(transform.position, groundHeight);
        activeMovement = DOTween.Sequence().SetLink(gameObject).SetUpdate(UpdateType.Fixed);
        activeMovement.timeScale = speedMultiplier;
        if (robotBody != null)
        {
            activeMovement.Append(robotBody.DOMove(target, duration).SetEase(Ease.Linear));
            activeMovement.Join(robotBody.DORotate(targetRotation.eulerAngles, Mathf.Min(turnDuration, duration)).SetEase(Ease.OutSine));
        }
        else
        {
            activeMovement.Append(transform.DOMove(target, duration).SetEase(Ease.Linear));
            activeMovement.Join(transform.DORotateQuaternion(targetRotation, Mathf.Min(turnDuration, duration)).SetEase(Ease.OutSine));
        }

        yield return activeMovement.WaitForCompletion();
        activeMovement = null;
        if (robotBody != null) robotBody.position = target;
        else transform.position = target;
        if (wheelTrail != null) wheelTrail.EndMove(target);
    }

    /// <summary>Checks the full swept path for a wall before starting a command tween.</summary>
    public bool TryGetWallBeforeMove(RobotCommand command, out Collider wallCollider)
    {
        wallCollider = null;
        if (grid == null) return false;

        Vector3 origin = robotBody != null ? robotBody.position : transform.position;
        Vector3 target = GetCommandTarget(command);
        Vector3 offset = target - origin;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance <= 0.0001f) return false;

        Vector3 direction = offset / distance;
        float robotSupport = 0f;
        if (robotCollider != null)
        {
            Vector3 extents = robotCollider.bounds.extents;
            robotSupport = Mathf.Abs(direction.x) * extents.x + Mathf.Abs(direction.z) * extents.z;
        }

        // The extra distance accounts for the robot's leading half, so a wall
        // that would overlap the robot at the target cell is caught in advance.
        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            direction,
            distance + robotSupport,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        float nearestWall = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || !IsWall(hit.collider)) continue;
            if (hit.distance < nearestWall)
            {
                nearestWall = hit.distance;
                wallCollider = hit.collider;
            }
        }

        return wallCollider != null;
    }

    private Vector3 GetCommandTarget(RobotCommand command)
    {
        Vector3Int current = grid.WorldToCell(robotBody != null ? robotBody.position : transform.position);
        Vector3Int destination = command.Type == RobotCommandType.MoveRelative
            ? current + new Vector3Int(command.Coordinates.x, 0, command.Coordinates.y)
            : new Vector3Int(command.Coordinates.x, current.y, command.Coordinates.y);
        Vector3 target = grid.GetCellCenterWorld(destination);
        target.y = robotBody != null ? robotBody.position.y : transform.position.y;
        return target;
    }

    private static bool IsWall(Collider candidate)
    {
        int wallLayer = LayerMask.NameToLayer("Wall");
        return candidate.gameObject.layer == wallLayer || candidate.CompareTag("Wall");
    }

    private void OnDisable()
    {
        CancelMovement();
        if (interpolationRestore != null)
        {
            StopCoroutine(interpolationRestore);
            interpolationRestore = null;
            if (robotBody != null) robotBody.interpolation = interpolationAfterReset;
        }
    }
}
