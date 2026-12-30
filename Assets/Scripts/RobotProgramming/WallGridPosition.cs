using System;
using UnityEngine;

/// <summary>Stores the canonical pair of adjacent grid cells occupied by a wall.</summary>
public sealed class WallGridPosition : MonoBehaviour
{
    [SerializeField] private Vector3Int firstCell;
    [SerializeField] private Vector3Int secondCell;

    public GridBoundaryKey Boundary => new GridBoundaryKey(firstCell, secondCell);

    public void SetBoundary(Vector3Int a, Vector3Int b)
    {
        GridBoundaryKey key = new GridBoundaryKey(a, b);
        firstCell = key.First;
        secondCell = key.Second;
    }
}

public readonly struct GridBoundaryKey : IEquatable<GridBoundaryKey>
{
    public Vector3Int First { get; }
    public Vector3Int Second { get; }

    public GridBoundaryKey(Vector3Int a, Vector3Int b)
    {
        if (Compare(a, b) <= 0)
        {
            First = a;
            Second = b;
        }
        else
        {
            First = b;
            Second = a;
        }
    }

    public bool Equals(GridBoundaryKey other) => First == other.First && Second == other.Second;
    public override bool Equals(object obj) => obj is GridBoundaryKey other && Equals(other);
    public override int GetHashCode() => (First.GetHashCode() * 397) ^ Second.GetHashCode();

    private static int Compare(Vector3Int a, Vector3Int b)
    {
        if (a.x != b.x) return a.x.CompareTo(b.x);
        if (a.y != b.y) return a.y.CompareTo(b.y);
        return a.z.CompareTo(b.z);
    }
}
