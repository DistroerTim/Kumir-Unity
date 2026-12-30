using UnityEngine;

/// <summary>Reads nearby walls using short, grid-aligned physics raycasts.</summary>
public sealed class RobotEnvironment : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Rigidbody robotBody;
    [SerializeField] private LayerMask wallLayerMask;
    [SerializeField, Min(0.01f)] private float raycastDistance = 1.1f;
    [SerializeField] private float raycastHeightOffset = 0.25f;
    [SerializeField] private bool drawDebugRays;
    [SerializeField, Min(0f)] private float debugRayDuration = 0.15f;

    public bool IsConfigured => grid != null && wallLayerMask.value != 0;

    private void Awake()
    {
        if (grid == null) grid = GetComponent<RobotController>()?.Grid;
        if (robotBody == null) robotBody = GetComponent<Rigidbody>();
        if (wallLayerMask.value == 0)
        {
            int wallLayer = LayerMask.NameToLayer("Wall");
            if (wallLayer >= 0) wallLayerMask = 1 << wallLayer;
        }

        if (grid == null) Debug.LogError("RobotEnvironment: Grid не назначен.", this);
        if (wallLayerMask.value == 0) Debug.LogError("RobotEnvironment: назначьте Layer Mask слоя Wall.", this);
    }

    private void OnValidate()
    {
        raycastDistance = Mathf.Max(0.01f, raycastDistance);
        debugRayDuration = Mathf.Max(0f, debugRayDuration);
    }

    public bool HasWall(Direction direction)
    {
        if (grid == null || wallLayerMask.value == 0) return false;

        Vector3 position = robotBody != null ? robotBody.position : transform.position;
        Vector3Int cell = grid.WorldToCell(position);
        Vector3Int neighborOffset = direction switch
        {
            Direction.Right => Vector3Int.right,
            Direction.Left => Vector3Int.left,
            Direction.Up => new Vector3Int(0, 0, 1),
            Direction.Down => new Vector3Int(0, 0, -1),
            _ => Vector3Int.zero
        };

        Vector3 fromCenter = grid.GetCellCenterWorld(cell);
        Vector3 toCenter = grid.GetCellCenterWorld(cell + neighborOffset);
        Vector3 rayDirection = toCenter - fromCenter;
        rayDirection = Vector3.ProjectOnPlane(rayDirection, grid.transform.up).normalized;
        if (rayDirection.sqrMagnitude < 0.000001f) return false;

        Vector3 rayOrigin = position + grid.transform.up.normalized * raycastHeightOffset;
        bool hasWall = Physics.Raycast(
            rayOrigin,
            rayDirection,
            out _,
            raycastDistance,
            wallLayerMask,
            QueryTriggerInteraction.Ignore);

        if (drawDebugRays)
            Debug.DrawRay(rayOrigin, rayDirection * raycastDistance, hasWall ? Color.red : Color.green, debugRayDuration);

        return hasWall;
    }

    public bool IsFree(Direction direction) => !HasWall(direction);
}
