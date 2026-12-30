using UnityEngine;

public class StaticGrid : MonoBehaviour
{
    public static Grid grid;

    void Awake()
    {
        grid = this.gameObject.GetComponent<Grid>();
    }
}
