using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Wires the real sound effects into the existing scene (doors, stove fire, storm wind) and registers
/// both scenes in the build settings. Safe to run repeatedly.
/// </summary>
public static class AudioFixBuilder
{
    private const string Sfx = "Assets/_Project/Audio/SFX/";

    [MenuItem("Zemheri/Build/Audio Fixes (doors, fire, wind, build settings)")]
    public static void Build()
    {
        if (Application.isPlaying) { Debug.LogWarning("[Zemheri] Leave play mode first."); return; }

        AudioClip open = Load("door_open.mp3"), close = Load("door_close.mp3"), locked = Load("door_locked.mp3");
        int doors = 0;
        foreach (Door d in Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
        {
            HouseBlockoutBuilder.SetProp(d, "_openClip", open);
            HouseBlockoutBuilder.SetProp(d, "_closeClip", close);
            HouseBlockoutBuilder.SetProp(d, "_lockedClip", locked);
            doors++;
        }

        Stove stove = Object.FindAnyObjectByType<Stove>();
        if (stove != null) HouseBlockoutBuilder.SetProp(stove, "_crackleClip", Load("stove_loop.mp3"));

        AmbientAudio ambient = Object.FindAnyObjectByType<AmbientAudio>();
        if (ambient != null) HouseBlockoutBuilder.SetProp(ambient, "_windClip", Load("wind_loop.mp3"));

        FootstepSystem steps = UnityEngine.Object.FindAnyObjectByType<FootstepSystem>();
        if (steps != null)
        {
            HouseBlockoutBuilder.SetArray(steps, "_wood", LoadSet("step_wood_", 5));
            HouseBlockoutBuilder.SetArray(steps, "_dirt", LoadSet("step_snow_", 3));
            HouseBlockoutBuilder.SetProp(steps, "_floorCreak", Load("floor_creak.mp3"));
        }

        TutorialHints hints = Object.FindAnyObjectByType<TutorialHints>();
        if (hints != null && stove != null) HouseBlockoutBuilder.SetProp(hints, "_stove", stove);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        RegisterScenes();
        Debug.Log("[Zemheri] Audio fixes applied: " + doors + " doors, stove, wind, build settings.");
    }

    // MainMenu must be scene 0, the game scene second; without this a build cannot start or return to the menu.
    public static void RegisterScenes()
    {
        string menu = "Assets/_Project/Scenes/MainMenu.unity";
        string game = "Assets/_Project/Scenes/House_Blockout.unity";
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(menu, true),
            new EditorBuildSettingsScene(game, true),
        };
    }

    private static AudioClip[] LoadSet(string prefix, int count)
    {
        var list = new System.Collections.Generic.List<AudioClip>();
        for (int i = 1; i <= count; i++) { AudioClip c = Load(prefix + i + ".mp3"); if (c != null) list.Add(c); }
        return list.ToArray();
    }

    private static AudioClip Load(string file)
    {
        AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
        if (c == null) Debug.LogWarning("[Zemheri] Missing clip " + file);
        return c;
    }
}
