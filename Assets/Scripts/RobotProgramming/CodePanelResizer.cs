using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Moves the shared boundary between the code pane and the world view.</summary>
public sealed class CodePanelResizer : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    [SerializeField] private RectTransform codePanel;
    [SerializeField] private RectTransform handle;
    [SerializeField, Range(0.1f, 0.9f)] private float minimumWidth = 0.28f;
    [SerializeField, Range(0.1f, 0.9f)] private float maximumWidth = 0.72f;
    private RectTransform canvasRect;
    private float dragOffset;

    private void Awake()
    {
        canvasRect = codePanel != null ? codePanel.parent as RectTransform : null;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (canvasRect == null) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position,
                eventData.pressEventCamera, out Vector2 point))
            dragOffset = codePanel.anchorMin.x - NormalizedX(point.x);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (canvasRect == null || handle == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position,
                eventData.pressEventCamera, out Vector2 point)) return;
        float boundary = Mathf.Clamp(NormalizedX(point.x) + dragOffset, 1f - maximumWidth, 1f - minimumWidth);
        codePanel.anchorMin = new Vector2(boundary, codePanel.anchorMin.y);
        handle.anchorMin = new Vector2(boundary, handle.anchorMin.y);
        handle.anchorMax = new Vector2(boundary, handle.anchorMax.y);
    }

    private float NormalizedX(float x) => (x - canvasRect.rect.xMin) / canvasRect.rect.width;
}
