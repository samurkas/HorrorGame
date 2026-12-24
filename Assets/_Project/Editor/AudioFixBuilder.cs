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

        AudioClip open = Load("door_open.mp3"), close = Load("door_close.mp3"), locked = Load("door_locked.mp3"), rattle = Load("door_handle_rattle.wav");
        int doors = 0;
        foreach (Door d in Object.FindObjectsByType<Door>(FindObjectsInactive.Include))
        {
            HouseBlockoutBuilder.SetProp(d, "_openClip", open);
            HouseBlockoutBuilder.SetProp(d, "_closeClip", close);
            HouseBlockoutBuilder.SetProp(d, "_lockedClip", locked);
            HouseBlockoutBuilder.SetProp(d, "_rattleClip", rattle);
            doors++;
        }

        BuildFoleyBank();

        Stove stove = Object.FindAnyObjectByType<Stove>();
        if (stove != null) HouseBlockoutBuilder.SetProp(stove, "_crackleClip", Load("stove_loop.wav"));

        AmbientAudio ambient = Object.FindAnyObjectByType<AmbientAudio>();
        if (ambient != null) HouseBlockoutBuilder.SetProp(ambient, "_windClip", Load("wind_loop.mp3"));

        FootstepSystem steps = UnityEngine.Object.FindAnyObjectByType<FootstepSystem>();
        AudioClip[] woodSteps = LoadSet("step_wood_", 5, ".mp3");
        AudioClip[] snowSteps = LoadSet("step_snow_", 3, ".mp3");
        AudioClip floorCreak = Load("floor_creak.mp3");
        AudioClip houseCreak = Load("house_creak.mp3");
        AudioClip passWhoosh = Load("monster_pass_whoosh.wav");
        AudioClip closeBreath = Load("monster_breath_close.wav");
        AudioClip darkSting = Load("monster_sting_dark.wav");
        AudioClip realBreath = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/N11_UNKNOWN_01.mp3");
        AudioClip realScrape = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/N11_UNKNOWN_02.mp3");
        AudioClip[] bloodCoughs = LoadSet("blood_cough_", 2, ".wav");

        if (steps != null)
        {
            HouseBlockoutBuilder.SetArray(steps, "_wood", woodSteps);
            HouseBlockoutBuilder.SetArray(steps, "_snow", snowSteps);
            // Stone (cellar) stays empty: FootstepSystem plays the packed-earth steps lower and through a low-pass
            // filter. The synthesized step_stone_*.wav clicks sounded fake and too loud.
            HouseBlockoutBuilder.SetArray(steps, "_stone", new AudioClip[0]);
            HouseBlockoutBuilder.SetArray(steps, "_dirt", LoadSet("step_earth_", 4, ".mp3"));
            HouseBlockoutBuilder.SetArray(steps, "_rug", LoadSet("step_rug_", 3, ".mp3"));
            HouseBlockoutBuilder.SetProp(steps, "_floorCreak", floorCreak);
        }

        OutdoorStalker stalker = Object.FindAnyObjectByType<OutdoorStalker>();
        if (stalker != null)
        {
            HouseBlockoutBuilder.SetArray(stalker, "_snowStepClips", snowSteps);
            HouseBlockoutBuilder.SetProp(stalker, "_breathClipAsset", closeBreath != null ? closeBreath : realBreath);
            HouseBlockoutBuilder.SetProp(stalker, "_stingClipAsset", darkSting);
            HouseBlockoutBuilder.SetProp(stalker, "_scratchClipAsset", realScrape);
        }

        ScareDirector director = Object.FindAnyObjectByType<ScareDirector>();
        AudioClip knockWood = Load("door_knock_wood.wav");
        AudioClip knockAngry = Load("door_knock_angry.wav");
        AudioClip candlePuff = Load("candle_puff.wav");
        AudioClip atticDrag = Load("attic_comb_drag.wav");
        if (director != null)
        {
            HouseBlockoutBuilder.SetArray(director, "_woodStepClips", woodSteps);
            HouseBlockoutBuilder.SetArray(director, "_snowStepClips", snowSteps);
            HouseBlockoutBuilder.SetProp(director, "_propScrapeClip", houseCreak != null ? houseCreak : floorCreak);
            HouseBlockoutBuilder.SetProp(director, "_breathClip", closeBreath != null ? closeBreath : realBreath);
            HouseBlockoutBuilder.SetProp(director, "_stingClip", darkSting);
            HouseBlockoutBuilder.SetProp(director, "_candlePuffClip", candlePuff);
            HouseBlockoutBuilder.SetProp(director, "_knockClip", knockWood);
            HouseBlockoutBuilder.SetProp(director, "_atticDragClip", atticDrag);
        }

        DoorVoiceSystem doorVoice = Object.FindAnyObjectByType<DoorVoiceSystem>();
        if (doorVoice != null)
        {
            HouseBlockoutBuilder.SetProp(doorVoice, "_knockClip", knockWood);
            HouseBlockoutBuilder.SetProp(doorVoice, "_angryKnockClip", knockAngry);
            HouseBlockoutBuilder.SetProp(doorVoice, "_scratchClip", realScrape != null ? realScrape : houseCreak);
        }

        BehindYouDirector behind = Object.FindAnyObjectByType<BehindYouDirector>();
        if (behind != null)
        {
            HouseBlockoutBuilder.SetProp(behind, "_passWhooshClip", passWhoosh);
            HouseBlockoutBuilder.SetProp(behind, "_closeBreathClip", closeBreath != null ? closeBreath : realBreath);
            HouseBlockoutBuilder.SetProp(behind, "_altBreathClip", realBreath);
            HouseBlockoutBuilder.SetProp(behind, "_stingClip", darkSting);
            HouseBlockoutBuilder.SetProp(behind, "_creakClip", floorCreak);
            HouseBlockoutBuilder.SetProp(behind, "_scrapeClip", realScrape != null ? realScrape : houseCreak);
        }

        BloodCoughEffect coughFx = Object.FindAnyObjectByType<BloodCoughEffect>();
        if (coughFx != null)
        {
            HouseBlockoutBuilder.SetArray(coughFx, "_coughClips", bloodCoughs);
        }

        TutorialHints hints = Object.FindAnyObjectByType<TutorialHints>();
        if (hints != null && stove != null) HouseBlockoutBuilder.SetProp(hints, "_stove", stove);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        RegisterScenes();
        Debug.Log("[Zemheri] Audio fixes applied: " + doors + " doors, stove, wind, build settings.");
    }

    // One entry per Foley value; ItemPickup takes item_pickup_1.mp3, item_pickup_2.mp3 ... or a single item_pickup file.
    private static void BuildFoleyBank()
    {
        GameObject host = GameObject.Find("FoleyBank");
        if (host == null) host = new GameObject("FoleyBank");
        FoleyBank bank = host.GetComponent<FoleyBank>();
        if (bank == null) bank = host.AddComponent<FoleyBank>();

        SerializedObject so = new SerializedObject(bank);
        SerializedProperty families = so.FindProperty("_families");
        System.Array sounds = System.Enum.GetValues(typeof(Foley));
        families.arraySize = sounds.Length;
        for (int i = 0; i < sounds.Length; i++)
        {
            string file = System.Text.RegularExpressions.Regex.Replace(sounds.GetValue(i).ToString(), "(?<!^)([A-Z])", "_$1").ToLowerInvariant();
            var takes = new System.Collections.Generic.List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets(file + " t:AudioClip", new[] { Sfx.TrimEnd('/') }))
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null && (clip.name == file || SoundVariantBank.BaseName(clip.name) == file)) takes.Add(clip);
            }
            if (takes.Count == 0) Debug.LogWarning("[Zemheri] No recording for the hand sound " + file);

            SerializedProperty family = families.GetArrayElementAtIndex(i);
            family.FindPropertyRelative("Sound").intValue = (int)sounds.GetValue(i);
            SerializedProperty list = family.FindPropertyRelative("Takes");
            list.arraySize = takes.Count;
            for (int j = 0; j < takes.Count; j++) list.GetArrayElementAtIndex(j).objectReferenceValue = takes[j];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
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

    /// <summary>Tells the footsteps where the rugs lie. Runs once every room is dressed.</summary>
    public static void WireRugs()
    {
        FootstepSystem steps = Object.FindAnyObjectByType<FootstepSystem>();
        if (steps == null) return;
        var areas = new System.Collections.Generic.List<Rect>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || r.name.IndexOf("Rug") < 0 && r.name.IndexOf("Kilim") < 0) continue;
            Bounds b = r.bounds;
            if (b.size.y > 0.08f || b.max.y > 0.3f || b.min.y < -0.3f || b.size.x < 0.5f || b.size.z < 0.5f) continue;   // rolled up, hung up or elsewhere
            areas.Add(new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
        }
        SerializedObject so = new SerializedObject(steps);
        SerializedProperty list = so.FindProperty("_rugAreas");
        list.arraySize = areas.Count;
        for (int i = 0; i < areas.Count; i++) list.GetArrayElementAtIndex(i).rectValue = areas[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(steps.gameObject.scene);
        Debug.Log("[Zemheri] Footsteps: " + areas.Count + " rugs.");
    }

    public static AudioClip[] LoadSet(string prefix, int count, string ext = ".mp3")
    {
        var list = new System.Collections.Generic.List<AudioClip>();
        for (int i = 1; i <= count; i++) { AudioClip c = Load(prefix + i + ext); if (c != null) list.Add(c); }
        return list.ToArray();
    }

    private static AudioClip Load(string file)
    {
        AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + file);
        if (c == null) Debug.LogWarning("[Zemheri] Missing clip " + file);
        return c;
    }
}
