using UnityEngine;

/// <summary>Marks a box that the robot can carry.</summary>
public sealed class CargoBox : MonoBehaviour
{
    public Collider BoxCollider => GetComponentInChildren<Collider>();
}
