using UnityEngine;

public class TagHotspot : MonoBehaviour
{
    const float PinRadius = 0.011f;
    const float BaseDiameter = PinRadius * 2.2f;
    const float CloseDistance = 0.08f;
    const float FarDistance = 1.35f;
    const float ClosePixels = 7f;
    const float FarPixels = 15f;

    public string TagName { get; private set; }
    public string MqttName { get; private set; }
    public string DisplayValue { get; private set; }
    public bool IsAlarm { get; private set; }

    Transform _core;
    Transform _halo;
    Transform _ring;
    Material _coreMat;
    Material _haloMat;
    Material _ringMat;
    bool _hovered;
    bool _selected;
    bool _occluded;
    float _stateScale = 1f;
    float _distanceScale = 1f;

    public float ZoomT { get; private set; }

    public void Build(TagPayload payload, Vector3 worldPosition)
    {
        TagName = payload.tag_name;
        MqttName = payload.mqtt_tag_name;
        transform.position = worldPosition;
        name = $"Tag_{Sanitize(TagName)}";

        _halo = CreateSphere("Halo", PinRadius * 2.2f, 0.55f);
        _core = CreateSphere("Core", PinRadius * 1.7f, 1f);
        _ring = CreateSphere("SelectRing", PinRadius * 2.45f, 0.2f);
        var col = _core.GetComponent<SphereCollider>();
        col.radius = 1.35f;
        Destroy(_halo.GetComponent<Collider>());
        Destroy(_ring.GetComponent<Collider>());

        _haloMat = CreatePinMaterial();
        _coreMat = CreatePinMaterial();
        _ringMat = CreatePinMaterial();
        _halo.GetComponent<Renderer>().sharedMaterial = _haloMat;
        _core.GetComponent<Renderer>().sharedMaterial = _coreMat;
        _ring.GetComponent<Renderer>().sharedMaterial = _ringMat;
        _ring.gameObject.SetActive(false);
        Apply(payload);
    }

    public void Apply(TagPayload payload)
    {
        if (payload == null)
            return;

        TagName = string.IsNullOrEmpty(payload.tag_name) ? TagName : payload.tag_name;
        MqttName = string.IsNullOrEmpty(payload.mqtt_tag_name) ? MqttName : payload.mqtt_tag_name;
        DisplayValue = TagPayload.FormatValue(payload.tag_value);
        IsAlarm = payload.IsAlarm;
        RefreshVisual();
    }

    public void SetHovered(bool hovered)
    {
        _hovered = hovered;
        RefreshVisual();
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        RefreshVisual();
    }

    public void SetWorldPosition(Vector3 worldPosition)
    {
        transform.position = worldPosition;
    }

    public void SetOccluded(bool occluded)
    {
        if (_occluded == occluded)
            return;
        _occluded = occluded;
        RefreshVisual();
    }

    public string ChipLabel
    {
        get
        {
            string id = string.IsNullOrEmpty(MqttName) ? TagName : MqttName;
            string value = string.IsNullOrEmpty(DisplayValue) ? "NA" : DisplayValue;
            return $"{id} : {value}";
        }
    }

    public void ApplyCameraScale(Camera cam)
    {
        if (cam == null)
            return;

        float dist = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);
        dist = Mathf.Max(dist, 0.03f);
        ZoomT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(CloseDistance, FarDistance, dist));

        float worldPerPixel = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) /
                              Mathf.Max(Screen.height, 1);
        float targetPx = Mathf.Lerp(ClosePixels, FarPixels, ZoomT);
        _distanceScale = (targetPx * worldPerPixel) / BaseDiameter;
        ApplyCombinedScale();
    }

    void Update()
    {
        if (_core == null)
            return;

        ApplyCameraScale(Camera.main);

        float pulse = 1f;
        if (_selected)
            pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6.5f);
        else if (IsAlarm)
            pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5.5f);
        else if (_hovered)
            pulse = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 8f);

        float targetState = 1f;
        if (_selected)
            targetState = 1.16f;
        else if (_hovered)
            targetState = 1.08f;
        _stateScale = Mathf.Lerp(_stateScale, targetState, Time.unscaledDeltaTime * 14f);

        _core.localScale = Vector3.one * (PinRadius * 1.7f * pulse);
        _halo.localScale = Vector3.one * (PinRadius * 2.2f * pulse);
        if (_ring != null)
            _ring.localScale = Vector3.one * (PinRadius * 2.45f * pulse);
        ApplyCombinedScale();
    }

    void ApplyCombinedScale()
    {
        transform.localScale = Vector3.one * (_distanceScale * _stateScale);
    }

    void RefreshVisual()
    {
        Color color = IsAlarm
            ? new Color(1f, 0.32f, 0.28f)
            : new Color(0.15f, 0.92f, 0.95f);
        Color core = IsAlarm ? Color.white : new Color(0.55f, 1f, 1f);
        float dim = _occluded ? 0.55f : 1f;
        float emit = 4.6f;
        if (_hovered)
            emit = 7.2f;
        if (_selected)
            emit = 10f;
        emit *= dim;

        if (_coreMat != null)
        {
            _coreMat.color = core * dim;
            _coreMat.SetColor("_BaseColor", core * dim);
            _coreMat.EnableKeyword("_EMISSION");
            _coreMat.SetColor("_EmissionColor", color * emit);
        }

        if (_haloMat != null)
        {
            Color halo = color;
            halo.a = 1f;
            float haloMul = _selected ? 0.7f : _hovered ? 0.5f : 0.35f;
            _haloMat.color = halo * (haloMul * dim);
            _haloMat.SetColor("_BaseColor", halo * ((haloMul + 0.1f) * dim));
            _haloMat.EnableKeyword("_EMISSION");
            _haloMat.SetColor("_EmissionColor", color * (emit * haloMul));
        }

        if (_ring != null)
        {
            bool showRing = _selected || _hovered;
            _ring.gameObject.SetActive(showRing);
            if (showRing && _ringMat != null)
            {
                Color ring = color;
                float ringEmit = _selected ? emit * 0.55f : emit * 0.22f;
                _ringMat.color = ring * (_selected ? 0.55f : 0.22f);
                _ringMat.SetColor("_BaseColor", ring * (_selected ? 0.45f : 0.18f));
                _ringMat.EnableKeyword("_EMISSION");
                _ringMat.SetColor("_EmissionColor", color * ringEmit);
            }
        }
    }

    Transform CreateSphere(string name, float worldSize, float colliderScale)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = name;
        sphere.transform.SetParent(transform, false);
        sphere.transform.localScale = Vector3.one * worldSize;
        var col = sphere.GetComponent<SphereCollider>();
        if (col != null)
            col.radius *= colliderScale;
        return sphere.transform;
    }

    static Material CreatePinMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader);
        mat.EnableKeyword("_EMISSION");
        mat.SetFloat("_Smoothness", 0.85f);
        return mat;
    }

    static string Sanitize(string value)
    {
        return string.IsNullOrEmpty(value) ? "Tag" : value.Replace(" ", "_");
    }
}
