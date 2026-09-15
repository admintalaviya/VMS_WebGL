using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

[Serializable]
public class TagPayload
{
    public string tag_name;
    public string mqtt_tag_name;
    public string tag_value;
    public string alarm;

    public bool IsAlarm =>
        !string.IsNullOrEmpty(alarm) &&
        alarm.Equals("true", StringComparison.OrdinalIgnoreCase);

    public static List<TagPayload> ParseArray(string json)
    {
        var results = new List<TagPayload>();
        if (string.IsNullOrWhiteSpace(json))
            return results;

        foreach (Match objectMatch in Regex.Matches(json, @"\{[^{}]+\}"))
        {
            var block = objectMatch.Value;
            var payload = new TagPayload
            {
                tag_name = ReadString(block, "tag_name"),
                mqtt_tag_name = ReadString(block, "mqtt_tag_name"),
                tag_value = ReadFlexible(block, "tag_value"),
                alarm = ReadString(block, "alarm")
            };

            if (!string.IsNullOrEmpty(payload.tag_name) || !string.IsNullOrEmpty(payload.mqtt_tag_name))
                results.Add(payload);
        }

        return results;
    }

    static string ReadString(string block, string key)
    {
        var match = Regex.Match(block, $"\"{key}\"\\s*:\\s*\"([^\"]*)\"");
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    static string ReadFlexible(string block, string key)
    {
        var quoted = ReadString(block, key);
        if (!string.IsNullOrEmpty(quoted))
            return quoted;

        var raw = Regex.Match(block, $"\"{key}\"\\s*:\\s*([^,\\}}]+)");
        return raw.Success ? raw.Groups[1].Value.Trim() : string.Empty;
    }

    public static string FormatValue(string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return number.ToString("0.##", CultureInfo.InvariantCulture);
        return value ?? string.Empty;
    }
}
