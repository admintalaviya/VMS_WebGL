using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class ViewerHUD : MonoBehaviour
{
    [SerializeField] OrbitCameraController orbitCamera;
    [SerializeField] TagManager tagManager;

    TextMeshProUGUI _detail;

    void Start()
    {
        EnsureEventSystem();
        BuildCanvas();

        if (tagManager != null)
            tagManager.TagSelected += OnTagSelected;
    }

    void OnDestroy()
    {
        if (tagManager != null)
            tagManager.TagSelected -= OnTagSelected;
    }

    void OnTagSelected(TagHotspot tag)
    {
        if (_detail == null)
            return;

        if (tag == null)
        {
            _detail.text = "Click a pin to inspect a tag.";
            return;
        }

        var match = FindPayload(tag);
        string value = match != null ? TagPayload.FormatValue(match.tag_value) : string.Empty;
        string alarm = match != null && match.IsAlarm ? "ALARM" : "Normal";
        _detail.text = $"<b>{tag.TagName}</b>\n{tag.MqttName}   {value}\n{alarm}";
        _detail.color = match != null && match.IsAlarm
            ? new Color(0.72f, 0.16f, 0.14f)
            : new Color(0.18f, 0.18f, 0.2f);
    }

    static TagPayload FindPayload(TagHotspot tag)
    {
        if (DataManager.Instance == null)
            return null;

        foreach (var payload in DataManager.Instance.Current)
        {
            if (payload.tag_name == tag.TagName || payload.mqtt_tag_name == tag.MqttName)
                return payload;
        }

        return null;
    }

    void BuildCanvas()
    {
        var canvasGo = new GameObject("ViewerCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);

        CreateLabel(canvasGo.transform, "Hint",
            "Drag a pin to place it    Left drag empty  orbit    Right drag  pan    Scroll  zoom",
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(24f, 18f), new Vector2(-24f, 52f),
            18f, TextAlignmentOptions.BottomLeft);

        _detail = CreateLabel(canvasGo.transform, "Detail",
            "Click a pin to inspect a tag.",
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -88f), new Vector2(420f, -24f),
            20f, TextAlignmentOptions.TopLeft);

        CreateButton(canvasGo.transform, "ResetButton", "Reset", new Vector2(-24f, 20f), () =>
        {
            if (orbitCamera != null)
                orbitCamera.ResetView();
        });
    }

    static GameObject CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction onClick)
    {
        var buttonGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(parent, false);
        var rt = buttonGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = new Vector2(128f, 44f);

        var image = buttonGo.GetComponent<Image>();
        image.color = new Color(0.18f, 0.2f, 0.24f, 0.92f);

        var button = buttonGo.GetComponent<Button>();
        button.onClick.AddListener(onClick);

        var text = CreateLabel(buttonGo.transform, "Label", label,
            new Vector2(0f, 0f), new Vector2(1f, 1f),
            Vector2.zero, Vector2.zero, 22f, TextAlignmentOptions.Center);
        text.color = Color.white;
        return buttonGo;
    }

    static TextMeshProUGUI CreateLabel(
        Transform parent,
        string name,
        string text,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax,
        float fontSize,
        TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.color = new Color(0.22f, 0.22f, 0.24f);
        tmp.raycastTarget = false;
        return tmp;
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(go);
    }
}
