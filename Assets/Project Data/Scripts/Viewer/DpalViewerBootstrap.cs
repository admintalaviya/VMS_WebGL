using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(-20)]
public class DpalViewerBootstrap : MonoBehaviour
{
    static readonly Color OffWhite = new Color(0.945f, 0.933f, 0.91f, 1f);
    static readonly Color GroundTint = new Color(0.91f, 0.898f, 0.875f, 1f);

    [SerializeField] Camera targetCamera;
    [SerializeField] Transform modelRoot;
    [SerializeField] OrbitCameraController orbitCamera;
    [SerializeField] Light keyLight;

    void Awake()
    {
        if (modelRoot == null)
        {
            var dpal = GameObject.Find("Dpal");
            if (dpal != null)
                modelRoot = dpal.transform;
        }

        if (targetCamera == null)
            targetCamera = Camera.main;

        ApplyEnvironment();
        EnsureModelCollider();
        PlaceGround();
        FrameCamera();
    }

    void ApplyEnvironment()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.78f, 0.76f, 0.73f);
        RenderSettings.fog = false;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;

        if (targetCamera != null)
        {
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = OffWhite;
            targetCamera.nearClipPlane = 0.005f;
            targetCamera.farClipPlane = 80f;
            targetCamera.fieldOfView = 40f;
        }

        if (keyLight != null)
        {
            keyLight.type = LightType.Directional;
            keyLight.color = Color.white;
            keyLight.intensity = 1.15f;
            keyLight.shadows = LightShadows.Soft;
            keyLight.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
        }
    }

    void EnsureModelCollider()
    {
        if (modelRoot == null)
            return;

        var filter = modelRoot.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
            return;

        var meshCollider = modelRoot.GetComponent<MeshCollider>();
        if (meshCollider == null)
            meshCollider = modelRoot.gameObject.AddComponent<MeshCollider>();

        meshCollider.sharedMesh = filter.sharedMesh;
        meshCollider.convex = false;
    }

    void PlaceGround()
    {
        if (GameObject.Find("GroundPlane") != null || modelRoot == null)
            return;

        var rend = modelRoot.GetComponentInChildren<Renderer>();
        if (rend == null)
            return;

        Bounds bounds = rend.bounds;
        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "GroundPlane";
        float width = Mathf.Max(bounds.size.x, bounds.size.z) * 6f;
        plane.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        plane.transform.localScale = Vector3.one * (width / 10f);

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader);
        mat.color = GroundTint;
        plane.GetComponent<Renderer>().sharedMaterial = mat;

        var col = plane.GetComponent<Collider>();
        if (col != null)
            Destroy(col);
    }

    void FrameCamera()
    {
        if (orbitCamera == null || modelRoot == null)
            return;

        var rend = modelRoot.GetComponentInChildren<Renderer>();
        if (rend == null)
            return;

        orbitCamera.FrameOn(rend.bounds);
    }
}
