using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

public class TagChip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    static Sprite _chipSprite;
    static Sprite _lineSprite;

    public TagHotspot Hotspot { get; private set; }

    public event System.Action<TagChip> Hovered;
    public event System.Action<TagChip> Unhovered;
    public event System.Action<TagChip> Clicked;

    RectTransform _root;
    RectTransform _line;
    RectTransform _chip;
    RectTransform _border;
    Image _chipImage;
    Image _lineImage;
    Image _borderImage;
    TextMeshProUGUI _label;
    CanvasGroup _group;
    float _targetAlpha;
    Vector2 _shownPin;
    Vector2 _shownChip;
    bool _hasShown;
    bool _hovered;
    bool _selected;
    bool _alarm;
    float _scale = 1f;
    float _zoomScale = 1f;
    float _lineWidth = 1.5f;

    public float ZoomScale => _zoomScale;

    static readonly Color FillIdle = new Color(0.16f, 0.17f, 0.19f, 0.94f);
    static readonly Color FillHover = new Color(0.22f, 0.30f, 0.34f, 0.97f);
    static readonly Color FillSelected = new Color(0.08f, 0.32f, 0.36f, 0.98f);
    static readonly Color FillAlarmIdle = new Color(0.32f, 0.12f, 0.12f, 0.94f);
    static readonly Color FillAlarmHover = new Color(0.42f, 0.16f, 0.16f, 0.97f);
    static readonly Color FillAlarmSelected = new Color(0.50f, 0.14f, 0.14f, 0.98f);
    static readonly Color LineIdle = new Color(0.32f, 0.34f, 0.36f, 0.9f);
    static readonly Color LineHover = new Color(0.25f, 0.90f, 0.95f, 1f);
    static readonly Color LineSelected = new Color(0.15f, 0.95f, 1f, 1f);
    static readonly Color LineAlarm = new Color(1f, 0.42f, 0.38f, 1f);
    static readonly Color TextIdle = new Color(0.90f, 0.91f, 0.92f, 1f);
    static readonly Color TextActive = Color.white;
    static readonly Color TextAlarm = new Color(1f, 0.86f, 0.86f, 1f);
    static readonly Color Cyan = new Color(0.18f, 0.92f, 0.98f, 1f);
    static readonly Color Alarm = new Color(1f, 0.38f, 0.34f, 1f);

    public Vector2 ChipSize
    {
        get
        {
            if (_chip == null)
                return new Vector2(120f, 22f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_chip);
            float s = _zoomScale;
            return new Vector2(Mathf.Max(_chip.rect.width, 8f) * s, Mathf.Max(_chip.rect.height, 20f) * s);
        }
    }

    public static TagChip Create(RectTransform canvas, TagHotspot hotspot)
    {
        var go = new GameObject($"Chip_{hotspot.name}", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(canvas, false);
        var chip = go.AddComponent<TagChip>();
        chip.Hotspot = hotspot;
        chip.Build();
        return chip;
    }

    void Build()
    {
        _root = (RectTransform)transform;
        _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
        _root.pivot = new Vector2(0.5f, 0.5f);
        _root.sizeDelta = Vector2.zero;
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        EnsureSprites();

        var lineGo = new GameObject("Line", typeof(RectTransform), typeof(Image));
        lineGo.transform.SetParent(_root, false);
        _line = lineGo.GetComponent<RectTransform>();
        _line.pivot = new Vector2(0.5f, 0.5f);
        _line.anchorMin = _line.anchorMax = new Vector2(0.5f, 0.5f);
        _lineImage = lineGo.GetComponent<Image>();
        _lineImage.sprite = _lineSprite;
        _lineImage.color = LineIdle;
        _lineImage.raycastTarget = false;

        var borderGo = new GameObject("Border", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        borderGo.transform.SetParent(_root, false);
        _border = borderGo.GetComponent<RectTransform>();
        _border.anchorMin = _border.anchorMax = new Vector2(0.5f, 0.5f);
        _border.pivot = new Vector2(0f, 0.5f);
        _borderImage = borderGo.GetComponent<Image>();
        _borderImage.sprite = _chipSprite;
        _borderImage.type = Image.Type.Sliced;
        _borderImage.raycastTarget = false;
        var borderColor = Cyan;
        borderColor.a = 0f;
        _borderImage.color = borderColor;

        var chipGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        chipGo.transform.SetParent(_root, false);
        _chip = chipGo.GetComponent<RectTransform>();
        _chip.anchorMin = _chip.anchorMax = new Vector2(0.5f, 0.5f);
        _chip.pivot = new Vector2(0f, 0.5f);

        _chipImage = chipGo.GetComponent<Image>();
        _chipImage.sprite = _chipSprite;
        _chipImage.type = Image.Type.Sliced;
        _chipImage.color = FillIdle;

        var layout = chipGo.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(9, 9, 4, 4);
        layout.spacing = 0;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var fitter = chipGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _label = CreateText(chipGo.transform, "Label", "TAG : —", 12f);
        ApplyVisual(1f);
    }

    void Update()
    {
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, Time.unscaledDeltaTime * 12f);
        bool on = _group.alpha > 0.05f;
        _group.blocksRaycasts = on;
        _group.interactable = on;
        ApplyVisual(Time.unscaledDeltaTime * 12f);
    }

    public void SetText(string text)
    {
        if (_label != null)
            _label.text = text;
        LayoutRebuilder.ForceRebuildLayoutImmediate(_chip);
    }

    public void SetState(bool hovered, bool selected, bool alarm)
    {
        _hovered = hovered;
        _selected = selected;
        _alarm = alarm;
        if (hovered || selected)
            transform.SetAsLastSibling();
    }

    public void SetZoomScale(float zoom)
    {
        _zoomScale = Mathf.Clamp(zoom, 0.55f, 1.45f);
    }

    public void Place(Vector2 pinLocal, Vector2 chipPos, bool visible)
    {
        _targetAlpha = visible ? 1f : 0f;
        if (!visible && _group.alpha < 0.02f)
            return;

        if (!_hasShown || _group.alpha < 0.05f)
        {
            _shownPin = pinLocal;
            _shownChip = chipPos;
            _hasShown = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            _shownPin = Vector2.Lerp(_shownPin, pinLocal, t);
            _shownChip = Vector2.Lerp(_shownChip, chipPos, t);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(_chip);
        float combined = _scale * _zoomScale;
        float width = Mathf.Max(_chip.rect.width, 8f);
        float height = Mathf.Max(_chip.rect.height, 18f);

        _chip.anchoredPosition = _shownChip;
        _chip.localScale = Vector3.one * combined;
        _border.anchoredPosition = _shownChip + new Vector2(-3f * _zoomScale, 0f);
        _border.sizeDelta = new Vector2(width + 6f, height + 6f);
        _border.localScale = Vector3.one * combined;

        bool chipOnRight = _shownChip.x >= _shownPin.x - 8f;
        Vector2 join = _shownChip + (chipOnRight ? Vector2.zero : new Vector2(width * combined, 0f));
        Vector2 mid = (_shownPin + join) * 0.5f;
        Vector2 delta = join - _shownPin;
        _line.sizeDelta = new Vector2(Mathf.Max(delta.magnitude, 1f), _lineWidth * _zoomScale);
        _line.anchoredPosition = mid;
        _line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(this);
    public void OnPointerExit(PointerEventData eventData) => Unhovered?.Invoke(this);
    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke(this);

    void ApplyVisual(float t)
    {
        Color fill = FillIdle;
        Color line = LineIdle;
        Color text = TextIdle;
        Color border = Cyan;
        border.a = 0f;
        float scale = 1f;
        float width = 1.5f;

        if (_selected)
        {
            fill = _alarm ? FillAlarmSelected : FillSelected;
            line = _alarm ? LineAlarm : LineSelected;
            text = _alarm ? TextAlarm : TextActive;
            border = _alarm ? Alarm : Cyan;
            border.a = 1f;
            scale = 1.08f;
            width = 2.7f;
        }
        else if (_hovered)
        {
            fill = _alarm ? FillAlarmHover : FillHover;
            line = _alarm ? LineAlarm : LineHover;
            text = _alarm ? TextAlarm : TextActive;
            border = _alarm ? Alarm : Cyan;
            border.a = 0.7f;
            scale = 1.05f;
            width = 2.1f;
        }
        else if (_alarm)
        {
            fill = FillAlarmIdle;
            line = new Color(LineAlarm.r, LineAlarm.g, LineAlarm.b, 0.65f);
            text = TextAlarm;
        }

        if (_chipImage != null)
            _chipImage.color = Color.Lerp(_chipImage.color, fill, t);
        if (_lineImage != null)
            _lineImage.color = Color.Lerp(_lineImage.color, line, t);
        if (_label != null)
            _label.color = Color.Lerp(_label.color, text, t);
        if (_borderImage != null)
            _borderImage.color = Color.Lerp(_borderImage.color, border, t);

        _scale = Mathf.Lerp(_scale, scale, t);
        _lineWidth = Mathf.Lerp(_lineWidth, width, t);
        float combined = _scale * _zoomScale;
        if (_chip != null)
            _chip.localScale = Vector3.one * combined;
        if (_border != null)
            _border.localScale = Vector3.one * combined;
    }

    static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Normal;
        tmp.color = TextIdle;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = 16f;
        return tmp;
    }

    static void EnsureSprites()
    {
        if (_chipSprite == null)
            _chipSprite = MakeRoundedSprite(64, 10);
        if (_lineSprite == null)
        {
            var tex = Texture2D.whiteTexture;
            _lineSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
    }

    static Sprite MakeRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hw = size * 0.5f - radius;
                float hx = Mathf.Abs(x + 0.5f - size * 0.5f) - hw;
                float hy = Mathf.Abs(y + 0.5f - size * 0.5f) - hw;
                Vector2 q = new Vector2(Mathf.Max(hx, 0f), Mathf.Max(hy, 0f));
                float d = q.magnitude + Mathf.Min(Mathf.Max(hx, hy), 0f) - radius;
                tex.SetPixel(x, y, d <= 0f ? Color.white : Color.clear);
            }
        }

        tex.Apply(false, false);
        float slice = radius + 1;
        return Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(slice, slice, slice, slice));
    }
}
