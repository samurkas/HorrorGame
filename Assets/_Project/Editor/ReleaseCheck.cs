using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Lists what still stands between the project and a release: settings and files, not the scene (that is
/// <see cref="SceneHealthCheck"/>). Runs by itself before every build for players and never stops one.
/// </summary>
public static class ReleaseCheck
{
    private const string VoiceFolder = "Assets/_Project/Audio/Voice/";

    // The callers at the door. Without their files the lines are only subtitles.
    private static readonly string[] DoorClips =
    {
        "N03_DOOR_MUHTAR_01", "N03_DOOR_MUHTAR_02", "N03_DOOR_MUHTAR_03", "N03_DOOR_MUHTAR_04", "N03_DOOR_MUHTAR_05", "N03_DOOR_MUHTAR_06",
        "N11_DOOR_MUHTAR_01", "N11_DOOR_MUHTAR_02", "N11_DOOR_MUHTAR_03", "N11_DOOR_MUHTAR_04", "N12_DOOR_KNOWN", "N12_DOOR_SILENT"
    };

    [MenuItem("Zemheri/Tools/Release Check")]
    public static void Run()
    {
        List<string> open = new List<string>();

        if (PlayerSettings.companyName == "DefaultCompany")
            open.Add("Company Name is still 'DefaultCompany' (Project Settings > Player). The save folder is named after it, so change it before the first release and never again.");
        if (!IconBuilder.IsSet)
            open.Add("The game has no icon (run Zemheri/Build/Game Icon).");
        if (PlayerSettings.bundleVersion.StartsWith("0."))
            open.Add("Version is " + PlayerSettings.bundleVersion + ". Make it 1.0.0 for the release.");
        if (!PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Standalone).Contains("STEAMWORKS_NET"))
            open.Add("Steam is not connected: no Steamworks.NET package, so achievements do nothing yet.");

        int missing = 0;
        foreach (string clip in DoorClips)
        {
            if (!File.Exists(VoiceFolder + "tr/" + clip + ".mp3")) missing++;
            if (!File.Exists(VoiceFolder + "en/" + clip + ".mp3")) missing++;
        }
        if (missing > 0)
            open.Add(missing + " voice files of the callers at the door are missing (unzip kapi_sesleri.zip into the project folder).");

        if (open.Count == 0) Debug.Log("[Release check] Nothing open.");
        else Debug.LogWarning("[Release check] " + open.Count + " open point(s):\n- " + string.Join("\n- ", open));
    }
}
