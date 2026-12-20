using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the door death sequence next to the DoorVoiceSystem and wires the creature, the run controller and
/// the sounds. Safe to run again.
/// </summary>
public static class DoorDeathBuilder
{
    private const string Sfx = "Assets/_Project/Audio/SFX/";

    [MenuItem("Zemheri/Build/Door Death Sequence")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }
        DoorVoiceSystem voice = Object.FindAnyObjectByType<DoorVoiceSystem>(FindObjectsInactive.Include);
        if (voice == null) { Debug.LogWarning("[Zemheri] No DoorVoiceSystem in the open scene."); return; }

        DoorDeathSequence death = voice.GetComponent<DoorDeathSequence>();
        if (death == null) death = voice.gameObject.AddComponent<DoorDeathSequence>();

        Transform figure = null;
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t.name == "Figure_Door" && t.gameObject.scene.IsValid()) { figure = t; break; }

        SerializedObject so = new SerializedObject(death);
        so.FindProperty("_input").objectReferenceValue = Object.FindAnyObjectByType<PlayerInputReader>(FindObjectsInactive.Include);
        so.FindProperty("_hud").objectReferenceValue = Object.FindAnyObjectByType<HudMessages>(FindObjectsInactive.Include);
        so.FindProperty("_figure").objectReferenceValue = figure;
        so.FindProperty("_runController").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Materials/Monster_Run.controller");
        so.FindProperty("_doorBurst").objectReferenceValue = Clip("door_open.mp3");
        so.FindProperty("_wind").objectReferenceValue = Clip("wind_loop.mp3");
        so.FindProperty("_breath").objectReferenceValue = Clip("monster_breath_close.wav");
        so.FindProperty("_sting").objectReferenceValue = Clip("monster_sting_dark.wav");
        so.FindProperty("_whoosh").objectReferenceValue = Clip("monster_pass_whoosh.wav");
        so.FindProperty("_impact").objectReferenceValue = Clip("blood_splat_floor.wav");
        so.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject vso = new SerializedObject(voice);
        vso.FindProperty("_death").objectReferenceValue = death;
        vso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(voice.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Door death sequence wired on " + voice.name + (figure == null ? " (Figure_Door missing!)" : ""));
    }

    private static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
}
