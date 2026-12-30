using UnityEngine;

public enum RobotCommandType
{
    MoveRelative,
    MoveAbsolute,
    PickUp,
    Place,
    RotateRelative,
    RotateAbsolute
}

/// <summary>Parsed, immutable instruction. Grid coordinates are stored as X/Y.</summary>
public readonly struct RobotCommand
{
    public RobotCommandType Type { get; }
    public Vector2Int Coordinates { get; }
    public int SourceLine { get; }
    public float Angle { get; }

    public RobotCommand(RobotCommandType type, Vector2Int coordinates, int sourceLine, float angle = 0f)
    {
        Type = type;
        Coordinates = coordinates;
        SourceLine = sourceLine;
        Angle = angle;
    }
}
