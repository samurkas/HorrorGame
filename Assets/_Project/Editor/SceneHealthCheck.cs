using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Guards against the builder pitfalls we hit before: duplicate singleton systems (e.g. a hidden second
/// Figure_Stalker after repeated rebuilds), missing scripts and doors without sounds.
/// Run it after any "Zemheri/Build" step: Zemheri/Tools/Scene Health Check.
/// </summary>
public static class SceneHealthCheck
{
    [MenuItem("Zemheri/Tools/Scene Health Check")]
    public static void Run()
    {
        List<string> problems = new List<string>();

        Type[] singletons =
        {
            typeof(PhoneSystem), typeof(TensionDirector), typeof(OutdoorStalker), typeof(NightManager), typeof(ScareDirector),
            typeof(DoorVoiceSystem), typeof(ColdSystem), typeof(Stove), typeof(HudMessages), typeof(PlayerInputReader),
            typeof(AmbientAudio), typeof(EndingController), typeof(InterrogationSystem), typeof(PauseMenu),
        };
        foreach (Type t in singletons)
        {
            int n = UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include).Length;
            if (n != 1) problems.Add(t.Name + " count = " + n + " (expected 1)");
        }

        foreach (string figure in new[] { "Figure_Window", "Figure_Door", "Figure_Behind", "Figure_Stalker" })
        {
            int n = 0;
            foreach (Transform tr in Resources.FindObjectsOfTypeAll<Transform>())
                if (tr.gameObject.scene.IsValid() && tr.name == figure) n++;
            if (n > 1) problems.Add(figure + " exists " + n + " times (hidden duplicates)");
        }

        foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (!go.scene.IsValid()) continue;
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) > 0) problems.Add("Missing script on " + go.name);
        }

        foreach (Door d in UnityEngine.Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (new SerializedObject(d).FindProperty("_openClip").objectReferenceValue == null) problems.Add("Door without sound: " + d.name + " (run Audio Fixes)");

        if (EditorBuildSettings.scenes.Length < 2) problems.Add("Build Settings must contain MainMenu and House_Blockout");

        if (problems.Count == 0) Debug.Log("[Zemheri] Scene health check: OK.");
        else Debug.LogWarning("[Zemheri] Scene health check found " + problems.Count + " problem(s):\n- " + string.Join("\n- ", problems));
    }
}
