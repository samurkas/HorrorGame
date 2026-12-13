using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Appends playtest events (night start / complete / fail, endings) to a CSV next to the save data:
/// Application.persistentDataPath/playtest_log.csv. Lets testers send one file back, and lets us see
/// where players die or get stuck. Methods only, no static state; failures never affect gameplay.
/// </summary>
public static class PlaytestLog
{
    private const string FileName = "playtest_log.csv";

    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    public static void Write(string eventName, int night, float nightSeconds, string detail = "")
    {
        try
        {
            string line = string.Join(",",
                DateTime.UtcNow.ToString("o"), night, nightSeconds.ToString("F0"),
                eventName, "\"" + (detail ?? string.Empty).Replace("\"", "'") + "\"");
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, "utc,night,night_seconds,event,detail\n");
            File.AppendAllText(FilePath, line + "\n");
        }
        catch (Exception e) { Debug.LogWarning("[PlaytestLog] " + e.Message); }
    }
}
