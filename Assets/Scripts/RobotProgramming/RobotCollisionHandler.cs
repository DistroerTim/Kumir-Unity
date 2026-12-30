using UnityEngine;

/// <summary>Stops the active program the first time the robot collides with a wall.</summary>
public sealed class RobotCollisionHandler : MonoBehaviour
{
    private const string CollisionMessage = "РОБОТ СТОЛКНУЛСЯ СО СТЕНОЙ! Выполнение программы остановлено.";

    [SerializeField] private ProgramRunner programRunner;
    private bool handledCollision;

    private void Awake()
    {
        if (programRunner == null) programRunner = GetComponent<ProgramRunner>();
        if (programRunner == null) Debug.LogError("RobotCollisionHandler: ProgramRunner не назначен.", this);
    }

    public void ResetForNewProgram() => handledCollision = false;

    /// <summary>Handles a wall found by the command's pre-movement raycast.</summary>
    public void HandleRaycastWall(Collider wallCollider)
    {
        HandleWallCollision(wallCollider);
    }

    private void OnCollisionEnter(Collision collision)
    {
        HandleWallCollision(collision.collider);
    }

    private void OnCollisionStay(Collision collision)
    {
        // A restart can begin while the robot is still touching the same wall.
        // In that case Unity does not send another Enter event.
        HandleWallCollision(collision.collider);
    }

    private void HandleWallCollision(Collider wallCollider)
    {
        if (handledCollision || programRunner == null || !programRunner.IsRunning || !IsWall(wallCollider)) return;

        handledCollision = true;
        Debug.LogError(CollisionMessage, this);
        programRunner.StopForWallCollision();
    }

    private static bool IsWall(Collider wallCollider)
    {
        if (wallCollider == null) return false;
        int wallLayer = LayerMask.NameToLayer("Wall");
        return wallCollider.gameObject.layer == wallLayer || wallCollider.CompareTag("Wall");
    }
}
