using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class DataManager : MonoBehaviour
{
    public static DataManager Instance { get; private set; }

    public event Action<IReadOnlyList<TagPayload>> DataUpdated;

    [SerializeField] bool injectMockDataOnStart = true;

    IReadOnlyList<TagPayload> _current = Array.Empty<TagPayload>();
    bool _receivedFromHost;

    public IReadOnlyList<TagPayload> Current => _current;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (injectMockDataOnStart && !_receivedFromHost)
            DataReceiver(MockJson);
    }

    public void DataReceiver(string json)
    {
        var parsed = TagPayload.ParseArray(json);
        if (parsed.Count == 0)
        {
            Debug.LogWarning("DataManager.DataReceiver: no tags parsed.");
            return;
        }

        _receivedFromHost = true;
        _current = parsed;
        DataUpdated?.Invoke(_current);
    }

    public const string MockJson = @"[
  {""tag_name"":""Suction Pressure"",""mqtt_tag_name"":""AI_01"",""tag_value"":4.27,""alarm"":""false""},
  {""tag_name"":""Discharge Pressure"",""mqtt_tag_name"":""AI_02"",""tag_value"":8.15,""alarm"":""false""},
  {""tag_name"":""Motor Temperature"",""mqtt_tag_name"":""AI_03"",""tag_value"":72.4,""alarm"":""true""},
  {""tag_name"":""Pump Run Status"",""mqtt_tag_name"":""DI_04"",""tag_value"":100,""alarm"":""false""},
  {""tag_name"":""Vibration RMS"",""mqtt_tag_name"":""AI_05"",""tag_value"":2.1,""alarm"":""false""},
  {""tag_name"":""Oil Level"",""mqtt_tag_name"":""AI_06"",""tag_value"":85.0,""alarm"":""false""}
]";
}
