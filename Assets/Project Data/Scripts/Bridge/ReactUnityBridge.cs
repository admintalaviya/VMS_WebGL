using System.Runtime.InteropServices;
using UnityEngine;

public static class ReactUnityBridge
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void VMS_SendReactEvent(string eventName, string payload);
#endif

    public static void Send(string eventName, string payload)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        VMS_SendReactEvent(eventName, payload ?? string.Empty);
#else
        Debug.Log($"[VMS→React] {eventName}: {payload}");
#endif
    }
}
