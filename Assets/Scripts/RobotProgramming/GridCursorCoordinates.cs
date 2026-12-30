using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed class GridCursorCoordinates : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Camera viewCamera;
    [SerializeField] private TMP_Text label;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (label == null) label = GetComponent<TMP_Text>();
    }

    private void Update()
    {
        if (label == null) return;
        if (grid == null || viewCamera == null ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            label.text = "X - —   Y - —";
            return;
        }

        Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);
        var plane = new Plane(Vector3.up, grid.transform.position);
        if (!plane.Raycast(ray, out float distance))
        {
            label.text = "X - —   Y - —";
            return;
        }

        Vector3Int cell = grid.WorldToCell(ray.GetPoint(distance));
        label.text = $"X - {cell.x}   Y - {cell.z}";
    }
}
