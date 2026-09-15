using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class TagPositionRecord
{
    public string tag_name;
    public string mqtt_tag_name;
    public float x;
    public float y;
    public float z;
}

public static class TagPositionStore
{
    const string ResourceName = "tag_positions";
    const string PrefsKey = "VMS.TagPositions";
    const string FileName = "tag_positions.json";

    [Serializable]
    class TagPositionList
    {
        public TagPositionRecord[] tags;
    }

    public static string RuntimePath =>
        Path.Combine(Application.persistentDataPath, FileName);

    public static Dictionary<string, Vector3> Load()
    {
        string json = ReadJson();
        var map = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
            return map;

        TagPositionList list = null;
        try
        {
            list = JsonUtility.FromJson<TagPositionList>(json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("TagPositionStore: failed to parse saved positions. " + ex.Message);
            return map;
        }

        if (list?.tags == null)
            return map;

        for (int i = 0; i < list.tags.Length; i++)
        {
            var rec = list.tags[i];
            if (rec == null)
                continue;

            var pos = new Vector3(rec.x, rec.y, rec.z);
            if (!string.IsNullOrEmpty(rec.tag_name))
                map[rec.tag_name] = pos;
            if (!string.IsNullOrEmpty(rec.mqtt_tag_name))
                map[rec.mqtt_tag_name] = pos;
        }

        return map;
    }

    public static void Save(IReadOnlyList<TagPositionRecord> records)
    {
        var list = new TagPositionList { tags = records != null ? ToArray(records) : Array.Empty<TagPositionRecord>() };
        string json = JsonUtility.ToJson(list, true);

        try
        {
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(RuntimePath, json);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("TagPositionStore: could not write runtime file. " + ex.Message);
        }

        PlayerPrefs.SetString(PrefsKey, json);
        PlayerPrefs.Save();

#if UNITY_EDITOR
        try
        {
            string dir = Path.Combine(Application.dataPath, "Project Data/Resources");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, FileName), json);
            UnityEditor.AssetDatabase.Refresh();
        }
        catch (Exception ex)
        {
            Debug.LogWarning("TagPositionStore: could not write project file. " + ex.Message);
        }
#endif
    }

    static string ReadJson()
    {
        try
        {
            if (File.Exists(RuntimePath))
            {
                string fromFile = File.ReadAllText(RuntimePath);
                if (!string.IsNullOrWhiteSpace(fromFile))
                    return fromFile;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("TagPositionStore: could not read runtime file. " + ex.Message);
        }

        string fromPrefs = PlayerPrefs.GetString(PrefsKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(fromPrefs))
            return fromPrefs;

        var asset = Resources.Load<TextAsset>(ResourceName);
        return asset != null ? asset.text : string.Empty;
    }

    static TagPositionRecord[] ToArray(IReadOnlyList<TagPositionRecord> records)
    {
        var arr = new TagPositionRecord[records.Count];
        for (int i = 0; i < records.Count; i++)
            arr[i] = records[i];
        return arr;
    }
}
