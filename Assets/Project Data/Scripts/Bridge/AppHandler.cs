using UnityEngine;

public class AppHandler : MonoBehaviour
{
    public static AppHandler Instance { get; private set; }

    [SerializeField] string defaultModelUid = "VMS/DPAL/MODULE01";

    void Awake()
    {
        Instance = this;
    }

    public void LoadModel(string uid)
    {
        if (string.IsNullOrWhiteSpace(uid))
            uid = defaultModelUid;

        Debug.Log($"AppHandler.LoadModel: {uid}");
        ReactUnityBridge.Send("SendDataToUnity", uid);
    }
}
