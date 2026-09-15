mergeInto(LibraryManager.library, {
  VMS_SendReactEvent: function (eventNamePtr, payloadPtr) {
    var eventName = UTF8ToString(eventNamePtr);
    var payload = UTF8ToString(payloadPtr);
    try {
      if (typeof window !== "undefined" && typeof window.dispatchReactUnityEvent === "function") {
        window.dispatchReactUnityEvent(eventName, payload);
      }
    } catch (err) {
      console.warn("VMS_SendReactEvent", err);
    }
  }
});
