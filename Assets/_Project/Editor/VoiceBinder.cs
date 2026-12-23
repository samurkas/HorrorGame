using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Connects the English voice files. Every spoken line in the project keeps its Turkish clip in a plain AudioClip
/// field and has a LocalizedVoiceClip next to it; this fills that with Voice/en/(same file name) wherever the file
/// exists. Works on any asset or scene component with that pair of fields, so new lines need no code here.
/// Run it after the builders that recreate the voice data.
/// </summary>
public static class VoiceBinder
{
    private const string TurkishDir = "Assets/_Project/Audio/Voice/tr/";
    private const string EnglishDir = "Assets/_Project/Audio/Voice/en/";

    [MenuItem("Zemheri/Build/Bind English Voices")]
    public static void Run()
    {
        int bound = 0;
        List<string> missing = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project/ScriptableObjects" }))
        {
            ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) bound += Bind(asset, missing);
        }

        Scene scene = SceneManager.GetActiveScene();
        int inScene = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null) inScene += Bind(behaviour, missing);

        AssetDatabase.SaveAssets();
        if (inScene > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        string gaps = missing.Count == 0 ? "none" : string.Join(", ", missing);
        Debug.Log("[Zemheri] English voices bound: " + (bound + inScene) + ". Turkish lines without an English file: " + gaps);
    }

    private static int Bind(Object target, List<string> missing)
    {
        SerializedObject so = new SerializedObject(target);
        int count = 0;
        // Collected first: writing while iterating would move the iterator.
        List<string> paths = new List<string>();
        SerializedProperty it = so.GetIterator();
        while (it.Next(true))
            if (it.propertyType == SerializedPropertyType.Generic && it.type == nameof(LocalizedVoiceClip)) paths.Add(it.propertyPath);

        foreach (string path in paths)
        {
            AudioClip turkish = TurkishSibling(so, path);
            if (turkish == null) continue;
            string english = EnglishDir + Path.GetFileName(AssetDatabase.GetAssetPath(turkish));
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(english);
            if (clip == null)
            {
                if (!missing.Contains(turkish.name)) missing.Add(turkish.name);
                continue;
            }
            SerializedProperty overrides = so.FindProperty(path + "._overrides");
            overrides.arraySize = 1;
            SerializedProperty entry = overrides.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("LocaleCode").stringValue = "en";
            entry.FindPropertyRelative("Clip").objectReferenceValue = clip;
            count++;
        }
        if (count > 0 && so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(target);
        return count;
    }

    // The Turkish clip that belongs to a LocalizedVoiceClip: same index in a parallel array, or the AudioClip field in
    // the same object whose name is closest ("Voice" for "LocalizedVoice", "_lampVoice" for "_lampVoiceLocalized").
    private static AudioClip TurkishSibling(SerializedObject so, string path)
    {
        int array = path.LastIndexOf(".Array.data[", System.StringComparison.Ordinal);
        bool inArray = array >= 0 && path.IndexOf('.', array + 12) < 0;
        string suffix = inArray ? path.Substring(array) : string.Empty;
        string field = inArray ? path.Substring(0, array) : path;
        int dot = field.LastIndexOf('.');
        string parent = dot >= 0 ? field.Substring(0, dot + 1) : string.Empty;
        string wanted = Simplify(field.Substring(dot + 1));

        AudioClip best = null;
        int bestScore = -1;
        SerializedProperty it = parent.Length > 0 ? so.FindProperty(parent.TrimEnd('.')) : so.GetIterator();
        SerializedProperty end = parent.Length > 0 ? it.GetEndProperty() : null;
        if (!it.Next(true)) return null;
        do
        {
            if (end != null && SerializedProperty.EqualContents(it, end)) break;
            SerializedProperty candidate = inArray ? so.FindProperty(it.propertyPath + suffix) : it;
            if (candidate == null || candidate.propertyType != SerializedPropertyType.ObjectReference) continue;
            AudioClip clip = candidate.objectReferenceValue as AudioClip;
            if (clip == null || !AssetDatabase.GetAssetPath(clip).StartsWith(TurkishDir)) continue;
            string name = Simplify(it.name);
            int score = name == wanted ? 1000 : wanted.Contains(name) || name.Contains(wanted) ? 100 + name.Length : 0;
            if (score > bestScore) { bestScore = score; best = clip; }
        }
        while (it.Next(false));
        return best;
    }

    private static string Simplify(string fieldName) =>
        fieldName.TrimStart('_').ToLowerInvariant().Replace("localized", string.Empty);
}
