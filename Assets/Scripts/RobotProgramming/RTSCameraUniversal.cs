using UnityEngine;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>RTS camera pan and zoom using Unity's legacy Input Manager.</summary>
[RequireComponent(typeof(Camera))]
public sealed class RTSCameraUniversal : MonoBehaviour
{
    public enum ControlMode
    {
        Auto,
        Desktop,
        Mobile
    }

    [Header("Controls")]
    [SerializeField] private ControlMode controlMode = ControlMode.Auto;
    [SerializeField] private float groundPlaneHeight;
    [SerializeField] private bool ignoreInputOverUI = true;

    [Header("Zoom")]
    [SerializeField, Min(0.01f)] private float zoomSpeedDesktop = 4f;
    [SerializeField, Min(0.001f)] private float zoomSpeedMobile = 0.08f;
    [SerializeField, Min(0.1f)] private float minOrthoSize = 3f;
    [SerializeField, Min(0.1f)] private float maxOrthoSize = 40f;
    [SerializeField, Min(0.01f)] private float zoomDuration = 0.3f;

    private Camera cam;
    private Plane dragPlane;
    private Vector3 dragStartWorldPos;
    private bool isDragging;
    private int activeFingerId = -1;
    private float targetSize;
    private Tweener zoomTween;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        dragPlane = new Plane(Vector3.up, new Vector3(0f, groundPlaneHeight, 0f));
        minOrthoSize = Mathf.Max(0.1f, minOrthoSize);
        maxOrthoSize = Mathf.Max(minOrthoSize, maxOrthoSize);
        targetSize = Mathf.Clamp(cam.orthographicSize, minOrthoSize, maxOrthoSize);
        cam.orthographicSize = targetSize;
    }

    private void Update()
    {
        ControlMode mode = controlMode;
        if (mode == ControlMode.Auto)
            mode = Application.isMobilePlatform ? ControlMode.Mobile : ControlMode.Desktop;

        if (mode == ControlMode.Mobile) HandleMobile();
        else HandleDesktop();
    }

    private void HandleDesktop()
    {
        Vector2 pointerPosition = Input.mousePosition;
        if (Input.GetMouseButtonDown(2))
            isDragging = !IsPointerOverUI(-1) && TryGetWorldPoint(pointerPosition, out dragStartWorldPos);

        if (isDragging && Input.GetMouseButton(2))
            PanFromPointer(pointerPosition);

        if (Input.GetMouseButtonUp(2))
            isDragging = false;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f && !IsPointerOverUI(-1))
            ApplyZoom(scroll * zoomSpeedDesktop);
    }

    private void HandleMobile()
    {
        if (Input.touchCount >= 2)
        {
            isDragging = false;
            activeFingerId = -1;
            HandlePinchZoom(Input.GetTouch(0), Input.GetTouch(1));
            return;
        }

        if (Input.touchCount == 0)
        {
            isDragging = false;
            activeFingerId = -1;
            return;
        }

        Touch touch = Input.GetTouch(0);
        if (touch.phase == TouchPhase.Began || activeFingerId != touch.fingerId)
        {
            activeFingerId = touch.fingerId;
            isDragging = !IsPointerOverUI(touch.fingerId) &&
                         TryGetWorldPoint(touch.position, out dragStartWorldPos);
        }
        else if (isDragging && touch.phase == TouchPhase.Moved)
        {
            PanFromPointer(touch.position);
        }
    }

    private void HandlePinchZoom(Touch firstTouch, Touch secondTouch)
    {
        Vector2 previousFirstPosition = firstTouch.position - firstTouch.deltaPosition;
        Vector2 previousSecondPosition = secondTouch.position - secondTouch.deltaPosition;
        float previousDistance = Vector2.Distance(previousFirstPosition, previousSecondPosition);
        float currentDistance = Vector2.Distance(firstTouch.position, secondTouch.position);
        if (previousDistance <= 0.01f) return;

        ApplyZoom((currentDistance - previousDistance) * zoomSpeedMobile);
    }

    private void PanFromPointer(Vector2 screenPosition)
    {
        if (!TryGetWorldPoint(screenPosition, out Vector3 currentWorldPosition)) return;

        Vector3 difference = dragStartWorldPos - currentWorldPosition;
        difference.y = 0f;
        transform.position += difference;
    }

    private bool TryGetWorldPoint(Vector2 screenPosition, out Vector3 worldPosition)
    {
        Ray ray = cam.ScreenPointToRay(screenPosition);
        if (dragPlane.Raycast(ray, out float distance))
        {
            worldPosition = ray.GetPoint(distance);
            return true;
        }

        worldPosition = default;
        return false;
    }

    private bool IsPointerOverUI(int pointerId)
    {
        return ignoreInputOverUI && EventSystem.current != null &&
               EventSystem.current.IsPointerOverGameObject(pointerId);
    }

    private void ApplyZoom(float amount)
    {
        float updatedTarget = Mathf.Clamp(targetSize - amount, minOrthoSize, maxOrthoSize);
        if (Mathf.Approximately(updatedTarget, targetSize)) return;
        targetSize = updatedTarget;
        zoomTween?.Kill(false);
        zoomTween = DOTween.To(() => cam.orthographicSize, value => cam.orthographicSize = value,
                targetSize, zoomDuration)
            .SetEase(Ease.OutSine)
            .SetLink(gameObject);
    }

    private void OnDisable()
    {
        if (zoomTween != null && zoomTween.IsActive())
            zoomTween.Kill();
        zoomTween = null;
    }
}
