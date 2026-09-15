using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class OrbitCameraController : MonoBehaviour
{
    [SerializeField] Camera targetCamera;
    [SerializeField] float minDistance = 0.04f;
    [SerializeField] float maxDistance = 4.5f;
    [SerializeField] float minPitch = 8f;
    [SerializeField] float maxPitch = 82f;
    [SerializeField] float orbitSensitivity = 0.22f;
    [SerializeField] float panSensitivity = 0.0018f;
    [SerializeField] float zoomPerNotch = 0.8f;
    [SerializeField] float orbitSmoothTime = 0.10f;
    [SerializeField] float zoomSmoothTime = 0.14f;
    [SerializeField] float panSmoothTime = 0.10f;
    [SerializeField] float panLimit = 0.85f;
    [SerializeField] float clickPixelThreshold = 5f;

    Vector3 _pivot;
    Vector3 _targetPivot;
    float _yaw;
    float _pitch;
    float _distance;
    float _targetYaw;
    float _targetPitch;
    float _targetDistance;

    float _yawVel;
    float _pitchVel;
    float _distanceVel;
    Vector3 _pivotVel;

    Vector3 _homePivot;
    float _homeYaw;
    float _homePitch;
    float _homeDistance;
    bool _hasHome;

    Bounds _modelBounds;
    bool _hasModelBounds;

    bool _orbiting;
    bool _panning;
    bool _suppressClick;
    Vector2 _pressPosition;
    bool _resetting;

    public Camera Cam => targetCamera != null ? targetCamera : Camera.main;
    public bool IsDragging => _orbiting || _panning;
    public float Distance => _distance;

    public bool ConsumeClickIfNotDrag()
    {
        return !_suppressClick;
    }

    public void FrameOn(Bounds bounds)
    {
        _modelBounds = bounds;
        _hasModelBounds = true;

        _targetPivot = bounds.center;
        float radius = Mathf.Max(bounds.extents.magnitude, 0.15f);
        float fov = Cam.fieldOfView * Mathf.Deg2Rad;
        float fitted = radius / Mathf.Max(Mathf.Sin(fov * 0.5f), 0.01f);
        _targetDistance = Mathf.Clamp(fitted * 1.2f, minDistance, maxDistance);
        _targetYaw = 38f;
        _targetPitch = 26f;
        _pivot = _targetPivot;
        _yaw = _targetYaw;
        _pitch = _targetPitch;
        _distance = _targetDistance;
        ResetVelocities();
        StoreHome();
        ApplyTransform();
    }

    public void ResetView()
    {
        if (!_hasHome)
            return;

        _targetPivot = _homePivot;
        _targetYaw = _homeYaw;
        _targetPitch = _homePitch;
        _targetDistance = _homeDistance;
        _resetting = true;
    }

    void Update()
    {
        HandleInput();
        ClampPivot();
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        _yaw = Mathf.SmoothDampAngle(_yaw, _targetYaw, ref _yawVel, orbitSmoothTime, Mathf.Infinity, dt);
        _pitch = Mathf.SmoothDamp(_pitch, _targetPitch, ref _pitchVel, orbitSmoothTime, Mathf.Infinity, dt);
        _distance = Mathf.SmoothDamp(_distance, _targetDistance, ref _distanceVel, zoomSmoothTime, Mathf.Infinity, dt);
        _pivot = Vector3.SmoothDamp(_pivot, _targetPivot, ref _pivotVel, panSmoothTime, Mathf.Infinity, dt);

        if (_resetting &&
            Mathf.Abs(Mathf.DeltaAngle(_yaw, _targetYaw)) < 0.12f &&
            Mathf.Abs(_pitch - _targetPitch) < 0.12f &&
            Mathf.Abs(_distance - _targetDistance) < 0.0015f &&
            (_pivot - _targetPivot).sqrMagnitude < 0.00008f)
        {
            _yaw = _targetYaw;
            _pitch = _targetPitch;
            _distance = _targetDistance;
            _pivot = _targetPivot;
            ResetVelocities();
            _resetting = false;
        }

        ApplyTransform();
    }

    void HandleInput()
    {
        var mouse = Mouse.current;
        if (mouse == null)
            return;

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        Vector2 pointer = mouse.position.ReadValue();

        if (mouse.leftButton.wasPressedThisFrame && !overUi && !PointerHitsTag())
        {
            _orbiting = true;
            _suppressClick = false;
            _pressPosition = pointer;
        }

        if (mouse.rightButton.wasPressedThisFrame && !overUi)
        {
            _panning = true;
            _suppressClick = true;
        }

        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if ((pointer - _pressPosition).sqrMagnitude > clickPixelThreshold * clickPixelThreshold)
                _suppressClick = true;
            _orbiting = false;
        }

        if (mouse.rightButton.wasReleasedThisFrame)
            _panning = false;

        Vector2 delta = mouse.delta.ReadValue();
        if (_orbiting && !_resetting)
        {
            _targetYaw += delta.x * orbitSensitivity;
            _targetPitch = Mathf.Clamp(_targetPitch - delta.y * orbitSensitivity, minPitch, maxPitch);
        }

        if (_panning && !_resetting)
        {
            Transform cam = Cam.transform;
            float panScale = _targetDistance * panSensitivity;
            _targetPivot -= (cam.right * delta.x + cam.up * delta.y) * panScale;
        }

        if (!overUi)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float notches = Mathf.Clamp(scroll / 120f, -3f, 3f);
                if (Mathf.Abs(notches) < 0.05f)
                    notches = Mathf.Sign(scroll) * 0.35f;

                _targetDistance *= Mathf.Pow(zoomPerNotch, notches);
                _targetDistance = Mathf.Clamp(_targetDistance, minDistance, maxDistance);
            }
        }
    }

    bool PointerHitsTag()
    {
        var cam = Cam;
        if (cam == null)
            return false;

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out var hit, 100f))
            return false;

        return hit.collider.GetComponentInParent<TagHotspot>() != null;
    }

    void ClampPivot()
    {
        if (!_hasModelBounds)
            return;

        Vector3 center = _modelBounds.center;
        Vector3 extents = _modelBounds.extents * panLimit;
        extents.x = Mathf.Max(extents.x, 0.02f);
        extents.y = Mathf.Max(extents.y, 0.02f);
        extents.z = Mathf.Max(extents.z, 0.02f);

        Vector3 offset = _targetPivot - center;
        offset.x = Mathf.Clamp(offset.x, -extents.x, extents.x);
        offset.y = Mathf.Clamp(offset.y, -extents.y, extents.y);
        offset.z = Mathf.Clamp(offset.z, -extents.z, extents.z);
        _targetPivot = center + offset;
    }

    void StoreHome()
    {
        _homePivot = _targetPivot;
        _homeYaw = _targetYaw;
        _homePitch = _targetPitch;
        _homeDistance = _targetDistance;
        _hasHome = true;
    }

    void ResetVelocities()
    {
        _yawVel = 0f;
        _pitchVel = 0f;
        _distanceVel = 0f;
        _pivotVel = Vector3.zero;
    }

    void ApplyTransform()
    {
        var cam = Cam;
        if (cam == null)
            return;

        Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        cam.transform.position = _pivot + rotation * (Vector3.back * _distance);
        cam.transform.rotation = rotation;
        cam.nearClipPlane = Mathf.Clamp(_distance * 0.02f, 0.004f, 0.05f);
    }
}
