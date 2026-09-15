using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(50)]
public class TagManager : MonoBehaviour
{
    const float Leader = 46f;
    const float ChipGap = 6f;
    const float OcclusionSkin = 0.018f;

    [SerializeField] Transform modelRoot;
    [SerializeField] OrbitCameraController orbitCamera;

    readonly List<TagHotspot> _hotspots = new List<TagHotspot>();
    readonly List<TagChip> _chips = new List<TagChip>();
    readonly List<LayoutItem> _layout = new List<LayoutItem>();
    TagHotspot _selected;
    TagHotspot _hovered;
    TagHotspot _hoveredChip;
    RectTransform _overlay;
    TagHotspot _dragTag;
    Vector2 _dragStart;
    bool _dragMoved;
    bool _skipClick;
    bool _positionsDirty;

    Dictionary<string, Vector3> _savedPositions;

    struct LayoutItem
    {
        public int Index;
        public Vector2 Pin;
        public Vector2 Chip;
        public Vector2 Size;
        public int Priority;
        public float Leader;
    }

    public TagHotspot Selected => _selected;
    public bool PositionsDirty => _positionsDirty;
    public event System.Action<TagHotspot> TagSelected;
    public event System.Action PositionsSaved;

    void Awake()
    {
        if (modelRoot == null)
        {
            var dpal = GameObject.Find("Dpal");
            if (dpal != null)
                modelRoot = dpal.transform;
        }
    }

    void OnEnable()
    {
        if (DataManager.Instance != null)
            DataManager.Instance.DataUpdated += OnDataUpdated;
    }

    void Start()
    {
        if (DataManager.Instance != null)
        {
            DataManager.Instance.DataUpdated -= OnDataUpdated;
            DataManager.Instance.DataUpdated += OnDataUpdated;
            if (DataManager.Instance.Current.Count > 0)
                OnDataUpdated(DataManager.Instance.Current);
        }
    }

    void OnDisable()
    {
        if (DataManager.Instance != null)
            DataManager.Instance.DataUpdated -= OnDataUpdated;
    }

    void Update()
    {
        HandlePlacement();
        UpdateHover();
        HandleClick();
    }

    void LateUpdate()
    {
        UpdateChipLayout();
    }

    void OnDataUpdated(IReadOnlyList<TagPayload> tags)
    {
        EnsureHotspots(tags);
        for (int i = 0; i < _hotspots.Count && i < tags.Count; i++)
        {
            _hotspots[i].Apply(tags[i]);
            if (i < _chips.Count)
                _chips[i].SetText(_hotspots[i].ChipLabel);
        }

        RefreshChipStates();
    }

    void EnsureHotspots(IReadOnlyList<TagPayload> tags)
    {
        if (_hotspots.Count > 0 || modelRoot == null)
            return;

        EnsureOverlay();
        var rend = modelRoot.GetComponentInChildren<Renderer>();
        if (rend == null)
            return;

        if (_savedPositions == null)
            _savedPositions = TagPositionStore.Load();

        Bounds bounds = rend.bounds;
        for (int i = 0; i < tags.Count; i++)
        {
            Vector3 point = ResolveStartPosition(tags[i], bounds, i, tags.Count);
            var go = new GameObject("Tag");
            go.transform.SetParent(transform, true);
            var hotspot = go.AddComponent<TagHotspot>();
            hotspot.Build(tags[i], point);
            _hotspots.Add(hotspot);

            var chip = TagChip.Create(_overlay, hotspot);
            chip.SetText(hotspot.ChipLabel);
            chip.Hovered += OnChipHovered;
            chip.Unhovered += OnChipUnhovered;
            chip.Clicked += OnChipClicked;
            _chips.Add(chip);
        }
    }

    void EnsureOverlay()
    {
        if (_overlay != null)
            return;

        var canvasGo = GameObject.Find("ViewerCanvas");
        Canvas canvas;
        if (canvasGo == null)
        {
            canvasGo = new GameObject("TagOverlayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
        }
        else
        {
            canvas = canvasGo.GetComponent<Canvas>();
        }

        var overlayGo = new GameObject("TagOverlay", typeof(RectTransform));
        overlayGo.transform.SetParent(canvas.transform, false);
        _overlay = overlayGo.GetComponent<RectTransform>();
        _overlay.anchorMin = Vector2.zero;
        _overlay.anchorMax = Vector2.one;
        _overlay.offsetMin = Vector2.zero;
        _overlay.offsetMax = Vector2.zero;
    }

    Vector3 ResolveStartPosition(TagPayload payload, Bounds bounds, int index, int count)
    {
        if (_savedPositions != null && TryGetSaved(payload, out var local))
            return modelRoot.TransformPoint(local);

        return SnapToModel(bounds, index, count);
    }

    bool TryGetSaved(TagPayload payload, out Vector3 local)
    {
        local = Vector3.zero;
        if (_savedPositions == null || payload == null)
            return false;

        if (!string.IsNullOrEmpty(payload.tag_name) && _savedPositions.TryGetValue(payload.tag_name, out local))
            return true;
        if (!string.IsNullOrEmpty(payload.mqtt_tag_name) && _savedPositions.TryGetValue(payload.mqtt_tag_name, out local))
            return true;

        return false;
    }

    public bool SavePositions()
    {
        if (_hotspots.Count == 0)
            return false;

        var records = new List<TagPositionRecord>(_hotspots.Count);
        for (int i = 0; i < _hotspots.Count; i++)
        {
            var hot = _hotspots[i];
            Vector3 local = modelRoot != null
                ? modelRoot.InverseTransformPoint(hot.transform.position)
                : hot.transform.position;
            records.Add(new TagPositionRecord
            {
                tag_name = hot.TagName,
                mqtt_tag_name = hot.MqttName,
                x = local.x,
                y = local.y,
                z = local.z
            });
        }

        TagPositionStore.Save(records);
        _savedPositions = TagPositionStore.Load();
        _positionsDirty = false;
        PositionsSaved?.Invoke();
        return true;
    }

    void HandlePlacement()
    {
        var mouse = Mouse.current;
        if (mouse == null)
            return;

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (mouse.leftButton.wasPressedThisFrame && !overUi)
        {
            var tag = RaycastTag();
            if (tag != null)
            {
                _dragTag = tag;
                _dragStart = mouse.position.ReadValue();
                _dragMoved = false;
                SetPinColliders(false);
                Select(tag);
            }
        }

        if (_dragTag != null && mouse.leftButton.isPressed)
        {
            Vector2 pointer = mouse.position.ReadValue();
            if ((pointer - _dragStart).sqrMagnitude > 16f)
                _dragMoved = true;

            if (_dragMoved && TryRaycastModel(out var hit))
                _dragTag.SetWorldPosition(hit.point + hit.normal * 0.01f);
        }

        if (_dragTag != null && mouse.leftButton.wasReleasedThisFrame)
        {
            SetPinColliders(true);
            if (_dragMoved)
                _positionsDirty = true;
            _dragTag = null;
            _skipClick = true;
        }
    }

    TagHotspot RaycastTag()
    {
        var cam = orbitCamera != null ? orbitCamera.Cam : Camera.main;
        if (cam == null)
            return null;

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out var hit, 100f))
            return null;

        return hit.collider.GetComponentInParent<TagHotspot>();
    }

    bool TryRaycastModel(out RaycastHit hit)
    {
        hit = default;
        var cam = orbitCamera != null ? orbitCamera.Cam : Camera.main;
        if (cam == null || modelRoot == null)
            return false;

        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        var hits = Physics.RaycastAll(ray, 100f);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            var candidate = hits[i];
            if (candidate.collider == null)
                continue;
            if (candidate.collider.GetComponentInParent<TagHotspot>() != null)
                continue;
            if (candidate.collider.transform != modelRoot && !candidate.collider.transform.IsChildOf(modelRoot))
                continue;
            if (candidate.distance >= best)
                continue;
            best = candidate.distance;
            hit = candidate;
            found = true;
        }

        return found;
    }

    void SetPinColliders(bool enabled)
    {
        for (int i = 0; i < _hotspots.Count; i++)
        {
            var cols = _hotspots[i].GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++)
                cols[c].enabled = enabled;
        }
    }

    Vector3 SnapToModel(Bounds bounds, int index, int count)
    {
        float t = count <= 1 ? 0.5f : index / (float)(count - 1);
        float x = Mathf.Lerp(bounds.min.x + bounds.size.x * 0.1f, bounds.max.x - bounds.size.x * 0.1f, t);
        float zCenter = bounds.center.z;
        float zExtent = Mathf.Max(bounds.extents.z, 0.04f);
        float side = index % 2 == 0 ? -1f : 1f;
        float[] zTries =
        {
            zCenter + side * zExtent * 0.15f,
            zCenter + side * zExtent * 0.35f,
            zCenter,
            zCenter - side * zExtent * 0.25f,
            zCenter + side * zExtent * 0.55f
        };

        float top = bounds.max.y + Mathf.Max(bounds.size.y, 0.35f);
        float maxDist = bounds.size.y + 1.5f;

        for (int i = 0; i < zTries.Length; i++)
        {
            var origin = new Vector3(x, top, zTries[i]);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, maxDist) || hit.collider == null)
                continue;
            if (hit.collider.GetComponentInParent<TagHotspot>() != null)
                continue;
            if (hit.collider.transform == modelRoot || hit.collider.transform.IsChildOf(modelRoot))
                return hit.point + hit.normal * 0.01f;
        }

        return new Vector3(x, bounds.max.y + 0.01f, zCenter + side * zExtent * 0.2f);
    }

    void UpdateHover()
    {
        if (_dragTag != null)
            return;

        var mouse = Mouse.current;
        if (mouse == null)
            return;

        TagHotspot fromPin = null;
        if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
        {
            var cam = orbitCamera != null ? orbitCamera.Cam : Camera.main;
            if (cam != null)
            {
                Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 100f))
                    fromPin = hit.collider.GetComponentInParent<TagHotspot>();
            }
        }

        TagHotspot next = fromPin != null ? fromPin : _hoveredChip;
        if (next == _hovered)
            return;

        if (_hovered != null)
            _hovered.SetHovered(false);
        _hovered = next;
        if (_hovered != null)
            _hovered.SetHovered(true);

        RefreshChipStates();
    }

    void OnChipHovered(TagChip chip) => _hoveredChip = chip.Hotspot;

    void OnChipUnhovered(TagChip chip)
    {
        if (_hoveredChip == chip.Hotspot)
            _hoveredChip = null;
    }

    void OnChipClicked(TagChip chip) => Select(chip.Hotspot);

    void HandleClick()
    {
        if (_skipClick)
        {
            _skipClick = false;
            return;
        }

        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasReleasedThisFrame)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (orbitCamera != null && (orbitCamera.IsDragging || !orbitCamera.ConsumeClickIfNotDrag()))
            return;

        var cam = orbitCamera != null ? orbitCamera.Cam : Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        if (!Physics.Raycast(ray, out var hit, 100f))
        {
            Select(null);
            return;
        }

        Select(hit.collider.GetComponentInParent<TagHotspot>());
    }

    void UpdateChipLayout()
    {
        if (_overlay == null)
            return;

        var cam = orbitCamera != null ? orbitCamera.Cam : Camera.main;
        if (cam == null)
            return;

        _layout.Clear();
        Rect canvas = _overlay.rect;
        Rect model = GetModelOverlayBounds(cam, canvas);

        for (int i = 0; i < _chips.Count; i++)
        {
            var hotspot = _hotspots[i];
            Vector3 world = hotspot.transform.position;
            hotspot.ApplyCameraScale(cam);
            float zoomT = hotspot.ZoomT;
            _chips[i].SetZoomScale(Mathf.Lerp(0.66f, 1.24f, zoomT));

            Vector3 screen = cam.WorldToScreenPoint(world);
            bool onScreen = screen.z > 0.02f &&
                            screen.x > -80f && screen.x < Screen.width + 80f &&
                            screen.y > -80f && screen.y < Screen.height + 80f;
            bool occluded = onScreen && IsOccluded(cam, hotspot, world);
            hotspot.SetOccluded(occluded);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _overlay, new Vector2(screen.x, screen.y), null, out var pinLocal);

            if (!onScreen)
            {
                _chips[i].Place(pinLocal, pinLocal, false);
                continue;
            }

            int priority = hotspot == _selected ? 3 : hotspot == _hovered ? 2 : hotspot.IsAlarm ? 1 : 0;
            _layout.Add(new LayoutItem
            {
                Index = i,
                Pin = pinLocal,
                Chip = pinLocal,
                Size = _chips[i].ChipSize,
                Priority = priority,
                Leader = Leader * Mathf.Lerp(0.62f, 1.18f, zoomT)
            });
        }

        LayoutBesidePins(model, canvas);

        for (int i = 0; i < _layout.Count; i++)
        {
            var item = _layout[i];
            _chips[item.Index].Place(item.Pin, item.Chip, true);
        }
    }

    Rect GetModelOverlayBounds(Camera cam, Rect canvas)
    {
        if (modelRoot == null)
            return canvas;

        var rend = modelRoot.GetComponentInChildren<Renderer>();
        if (rend == null)
            return canvas;

        Bounds b = rend.bounds;
        Vector3 c = b.center;
        Vector3 e = b.extents;
        Vector3[] corners =
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3(-e.x, -e.y, e.z),
            c + new Vector3(-e.x, e.y, -e.z),
            c + new Vector3(-e.x, e.y, e.z),
            c + new Vector3(e.x, -e.y, -e.z),
            c + new Vector3(e.x, -e.y, e.z),
            c + new Vector3(e.x, e.y, -e.z),
            c + new Vector3(e.x, e.y, e.z)
        };

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        int count = 0;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 screen = cam.WorldToScreenPoint(corners[i]);
            if (screen.z <= 0.01f)
                continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _overlay, new Vector2(screen.x, screen.y), null, out var local);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
            count++;
        }

        if (count == 0)
            return canvas;

        min -= new Vector2(12f, 12f);
        max += new Vector2(12f, 12f);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    void LayoutBesidePins(Rect model, Rect canvas)
    {
        Vector2 center = model.center;
        for (int i = 0; i < _layout.Count; i++)
        {
            var item = _layout[i];
            Vector2 dir = item.Pin - center;
            if (dir.sqrMagnitude < 4f)
                dir = Vector2.right;
            dir.Normalize();

            bool onRight = dir.x >= 0f;
            float yNudge = Mathf.Clamp(dir.y, -0.85f, 0.85f) * 22f;
            float leader = item.Leader > 1f ? item.Leader : Leader;
            Vector2 chip = onRight
                ? new Vector2(item.Pin.x + leader, item.Pin.y + yNudge)
                : new Vector2(item.Pin.x - leader - item.Size.x, item.Pin.y + yNudge);
            item.Chip = ClampChip(chip, item.Size, canvas);
            _layout[i] = item;
        }

        SeparateOverlaps(canvas);
    }

    void SeparateOverlaps(Rect canvas)
    {
        _layout.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        for (int i = 0; i < _layout.Count; i++)
        {
            var a = _layout[i];
            Rect ra = ChipRect(a);
            for (int j = 0; j < i; j++)
            {
                var b = _layout[j];
                Rect rb = ChipRect(b);
                if (!ra.Overlaps(rb))
                    continue;

                float push = (rb.yMax + ChipGap) - ra.yMin;
                if (a.Pin.y < b.Pin.y)
                    push = ra.yMax - (rb.yMin - ChipGap);

                a.Chip = new Vector2(a.Chip.x, a.Chip.y + (a.Pin.y >= b.Pin.y ? push : -push));
                a.Chip = ClampChip(a.Chip, a.Size, canvas);
                _layout[i] = a;
                ra = ChipRect(a);
            }
        }
    }

    static Rect ChipRect(LayoutItem item)
    {
        return new Rect(item.Chip.x, item.Chip.y - item.Size.y * 0.5f, item.Size.x, item.Size.y);
    }

    static Vector2 ClampChip(Vector2 chip, Vector2 size, Rect canvas)
    {
        chip.x = Mathf.Clamp(chip.x, canvas.xMin + 16f, canvas.xMax - size.x - 16f);
        chip.y = Mathf.Clamp(chip.y, canvas.yMin + size.y * 0.5f + 16f, canvas.yMax - size.y * 0.5f - 16f);
        return chip;
    }

    bool IsOccluded(Camera cam, TagHotspot hotspot, Vector3 world)
    {
        Vector3 origin = cam.transform.position;
        Vector3 toPin = world - origin;
        float dist = toPin.magnitude;
        if (dist < 0.04f)
            return false;

        if (!Physics.Raycast(origin, toPin / dist, out var hit, dist - OcclusionSkin))
            return false;

        var hitTag = hit.collider.GetComponentInParent<TagHotspot>();
        return hitTag != hotspot;
    }

    void Select(TagHotspot hotspot)
    {
        if (_selected == hotspot)
            return;

        if (_selected != null)
            _selected.SetSelected(false);

        _selected = hotspot;
        if (_selected != null)
        {
            _selected.SetSelected(true);
            ReactUnityBridge.Send("MessageFromUnity", _selected.TagName);
        }

        RefreshChipStates();
        TagSelected?.Invoke(_selected);
    }

    void RefreshChipStates()
    {
        for (int i = 0; i < _chips.Count; i++)
        {
            var hot = _hotspots[i];
            _chips[i].SetState(hot == _hovered, hot == _selected, hot.IsAlarm);
        }
    }
}
