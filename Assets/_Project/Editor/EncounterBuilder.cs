using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Puts the encounter director in the scene with every Encounter class in the project on it, and fills their sound
/// fields by name: _childRunWood takes child_run_wood.*, or the first numbered take (child_run_wood_1). A new encounter
/// or a new sound file therefore needs no change here. Safe to run repeatedly; tuned values in the Inspector are kept.
/// Run it after the actor builder and before the voices are bound.
/// </summary>
public static class EncounterBuilder
{
    private const string SfxDir = "Assets/_Project/Audio/SFX";
    private const string VoiceDir = "Assets/_Project/Audio/Voice/";
    private const string RootName = "EncounterDirector";

    // What a caller who is no longer on the line might go on saying in the dark.
    private static readonly string[] FalseCallLines = { "N01_MOTHER_01", "N01_MOTHER_03", "N01_CHECK_01", "N03_MUHTAR_02" };

    private static readonly string[] CoatNames = { "Dress_Corridor_CoatAndScarf", "Dress_Bedroom_Coat" };

    [MenuItem("Zemheri/Build/Encounters")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }

        GameObject root = GameObject.Find(RootName) ?? new GameObject(RootName);
        EncounterDirector director = Ensure<EncounterDirector>(root);
        EncounterActors actors = UnityEngine.Object.FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);
        SetReference(director, "_actors", actors);

        Dictionary<string, AudioClip> clips = LoadClips(out List<AudioClip> takes);
        SetClips(Ensure<SoundVariantBank>(root), "_takes", takes);

        int count = 0;
        List<string> silent = new List<string>();
        foreach (Type type in TypeCache.GetTypesDerivedFrom<Encounter>())
        {
            if (type.IsAbstract) continue;
            Component encounter = root.GetComponent(type);
            if (encounter == null) encounter = root.AddComponent(type);   // Reset() gives it its default tempo
            FillSounds(encounter, clips, silent);
            count++;
        }

        FalseCall falseCall = root.GetComponent<FalseCall>();
        if (falseCall != null)
        {
            SetClips(falseCall, "_voiceLines", LoadVoices("tr"));
            SetClips(falseCall, "_voiceLinesEnglish", LoadVoices("en"));
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Zemheri] Encounters built: " + count + ", numbered takes: " + takes.Count
            + (actors == null ? ". NO ACTORS in the scene, run Zemheri/Build/Actors first" : string.Empty)
            + (silent.Count > 0 ? ". No file for: " + string.Join(", ", silent) : string.Empty));
    }

    /// <summary>
    /// What some encounters borrow from the house: footprints, skin and the coats on their hooks. Run it after the set
    /// dressing, which hangs the coats up.
    /// </summary>
    [MenuItem("Zemheri/Build/Encounter Props")]
    public static void WireProps()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null) { Debug.LogWarning("[Zemheri] Encounter props: build the encounters first."); return; }
        WetPrints prints = root.GetComponent<WetPrints>();
        if (prints != null)
        {
            SetReference(prints, "_leftFootMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Decal_Footprint.mat"));
            SetReference(prints, "_rightFootMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Decal_Footprint_R.mat"));
        }

        DoorframeFingers fingers = root.GetComponent<DoorframeFingers>();
        if (fingers != null)
            SetReference(fingers, "_fingerMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/AssetStore/OldManZombie/OldManZombie_Skin_MAT_URP_V1.mat"));

        CoatThatStands standing = root.GetComponent<CoatThatStands>();
        if (standing == null) return;
        List<Transform> coats = new List<Transform>();
        foreach (string coatName in CoatNames)
        {
            GameObject coat = GameObject.Find(coatName);
            if (coat == null) { Debug.LogWarning("[Zemheri] No coat named " + coatName + " for CoatThatStands"); continue; }
            // It is switched off and swings on its hook, so it must not be batched into the house.
            foreach (Transform t in coat.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            coats.Add(coat.transform);
        }
        SerializedObject so = new SerializedObject(standing);
        SerializedProperty list = so.FindProperty("_coats");
        list.arraySize = coats.Count;
        for (int i = 0; i < coats.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = coats[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Zemheri] Encounter props: " + coats.Count + " coats");
    }

    private static T Ensure<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static void FillSounds(Component target, Dictionary<string, AudioClip> clips, List<string> silent)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty it = so.GetIterator();
        while (it.NextVisible(true))
        {
            if (it.propertyType != SerializedPropertyType.ObjectReference || it.type != "PPtr<$AudioClip>") continue;
            if (it.propertyPath.Contains(".Array.")) continue;
            string name = ToFileName(it.name);
            if (clips.TryGetValue(name, out AudioClip clip)) it.objectReferenceValue = clip;
            else if (it.objectReferenceValue == null) silent.Add(target.GetType().Name + "." + it.name);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // By file name, and by the name without its number for the first take of a numbered sound.
    private static Dictionary<string, AudioClip> LoadClips(out List<AudioClip> takes)
    {
        Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        takes = new List<AudioClip>();
        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxDir })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort(StringComparer.Ordinal);
        foreach (string path in paths)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            string name = Path.GetFileNameWithoutExtension(path);
            clips[name] = clip;
            string family = SoundVariantBank.BaseName(name);
            if (family == name) continue;
            takes.Add(clip);
            if (!clips.ContainsKey(family)) clips[family] = clip;
        }
        return clips;
    }

    private static List<AudioClip> LoadVoices(string locale)
    {
        List<AudioClip> list = new List<AudioClip>();
        foreach (string id in FalseCallLines)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceDir + locale + "/" + id + ".mp3");
            if (clip != null) list.Add(clip);
        }
        return list;
    }

    /// <summary>"_childRunWood" -> "child_run_wood", "_stepWood2" -> "step_wood_2".</summary>
    private static string ToFileName(string field)
    {
        StringBuilder sb = new StringBuilder();
        foreach (char c in field.TrimStart('_'))
        {
            if ((char.IsUpper(c) || char.IsDigit(c)) && sb.Length > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static void SetReference(Component target, string field, UnityEngine.Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetClips(Component target, string field, List<AudioClip> clips)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty list = so.FindProperty(field);
        list.arraySize = clips.Count;
        for (int i = 0; i < clips.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
