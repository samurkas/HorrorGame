using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the permanent snowy graveyard (the fresh grave and the unmarked stone beside it) and writes
/// Intro_NewGame.asset: three short opening beats (the front door in the snow, the two graves, the door
/// falling shut behind the player). Also removes the vignettes of the old opening from the scene.
/// Runs cleanly inside Phase5Builder.Build() (unscaled coordinates; HouseScaler applies 1.25x).
/// </summary>
public static class IntroPrologueBuilder
{
    private const string IntroAssetPath = "Assets/_Project/ScriptableObjects/Intro/Intro_NewGame.asset";
    private const string SfxDir = "Assets/_Project/Audio/SFX/";
    private const float BeatSeconds = 7f;

    [MenuItem("Zemheri/Build/Intro Prologue & Graveyard")]
    public static void BuildStandalone()
    {
        HouseScaler.Unflatten();
        BuildUnscaled();
        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void BuildUnscaled()
    {
        // "Intro_FuneralMourners" and "Intro_CribSet" belong to the old opening; older scenes still hold them.
        foreach (string n in new[] { "Exterior_Graveyard", "Intro_FuneralMourners", "Intro_CribSet" })
        {
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t != null && t.name == n && t.gameObject.scene.IsValid())
                    Object.DestroyImmediate(t.gameObject);
        }

        Material wood = HouseBlockoutBuilder.LoadMat("Blockout_Door") ?? HouseBlockoutBuilder.Mat("Blockout_Door", new Color(0.24f, 0.16f, 0.10f), 0.15f);
        Material earthMat = HouseBlockoutBuilder.Mat("Grave_FreshEarth", new Color(0.08f, 0.06f, 0.05f), 0.08f);
        Material stoneMat = HouseBlockoutBuilder.Mat("Grave_Headstone", new Color(0.36f, 0.37f, 0.40f), 0.12f);
        Material lanternGlow = HouseBlockoutBuilder.Mat("Funeral_LanternGlow", new Color(1f, 0.72f, 0.28f), 0.2f);
        lanternGlow.EnableKeyword("_EMISSION");
        lanternGlow.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.18f) * 3.8f);
        EditorUtility.SetDirty(lanternGlow);

        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();

        // =========================================================================
        // PERMANENT EXTERIOR GRAVEYARD (west snowy knoll beyond the yard well)
        // Unscaled (-7.8, 0, 4.2) -> Scaled (-9.75, 0, 5.25)
        // =========================================================================
        GameObject graveRoot = new GameObject("Exterior_Graveyard");
        graveRoot.transform.position = new Vector3(-7.8f, 0f, 4.2f);

        // Fresh grave mound + wooden funeral marker
        GameObject mound = HouseBlockoutBuilder.Box("Grave_Husrev_Mound", new Vector3(0f, 0.12f, 0f), new Vector3(1.05f, 0.28f, 2.05f), earthMat, graveRoot.transform);
        mound.transform.localEulerAngles = new Vector3(0f, 4f, 0f);
        HouseBlockoutBuilder.Box("Grave_Husrev_Headstone", new Vector3(0f, 0.56f, 1.05f), new Vector3(0.46f, 0.92f, 0.09f), wood, graveRoot.transform);
        HouseBlockoutBuilder.Box("Grave_Husrev_Footstone", new Vector3(0f, 0.32f, -1.02f), new Vector3(0.28f, 0.48f, 0.07f), wood, graveRoot.transform);

        // Wooden lantern post beside the fresh grave (warm silhouette in the snow)
        HouseBlockoutBuilder.Box("Grave_Post", new Vector3(-0.95f, 0.68f, 0.95f), new Vector3(0.08f, 1.38f, 0.08f), wood, graveRoot.transform);
        GameObject gGlass = HouseBlockoutBuilder.Box("Grave_LanternGlass", new Vector3(-0.95f, 1.38f, 0.95f), new Vector3(0.14f, 0.20f, 0.14f), lanternGlow, graveRoot.transform);
        Object.DestroyImmediate(gGlass.GetComponent<Collider>());
        PlayerAndPropsBuilder.PointLight("Grave_LanternLight", graveRoot.transform, new Vector3(-0.95f, 1.42f, 0.95f), new Color(1f, 0.62f, 0.24f), 2.1f, 5.8f, LightShadows.None, true)
            .transform.localPosition = new Vector3(-0.95f, 1.42f, 0.95f);   // PointLight takes a world position, the grave has its own

        // The empty unmarked stone beside it (2.1m north, tilted in the snow)
        GameObject emptyStone = HouseBlockoutBuilder.Box("Grave_Yusuf_Empty", new Vector3(0.15f, 0.50f, 2.35f), new Vector3(0.48f, 0.96f, 0.12f), stoneMat, graveRoot.transform);
        emptyStone.transform.localEulerAngles = new Vector3(-5f, -11f, 4f);
        NoteData emptyGraveNote = HouseBlockoutBuilder.MakeNote("Note_EmptyGrave", "#note.empty_grave.title", "#note.empty_grave.body");
        NoteInteractable egNi = emptyStone.AddComponent<NoteInteractable>();
        HouseBlockoutBuilder.SetProp(egNi, "_note", emptyGraveNote);
        HouseBlockoutBuilder.SetProp(egNi, "_reader", reader);
        HouseBlockoutBuilder.SetProp(egNi, "_flagOnRead", "inspected_empty_grave");

        BuildIntroSequenceAsset();
        Debug.Log("[Zemheri] Intro prologue (graveyard and three-beat opening) built.");
    }

    // Camera coordinates are in final scaled (1.25x) world space.
    private static void BuildIntroSequenceAsset()
    {
        Phase2Builder.EnsureFolder("Assets/_Project/ScriptableObjects/Intro");
        IntroSequenceData seq = AssetDatabase.LoadAssetAtPath<IntroSequenceData>(IntroAssetPath);
        if (seq == null)
        {
            seq = ScriptableObject.CreateInstance<IntroSequenceData>();
            AssetDatabase.CreateAsset(seq, IntroAssetPath);
        }

        AudioClip windLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "wind_loop.mp3");
        AudioClip snowStep = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "step_snow_1.mp3");
        AudioClip doorClose = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "door_close.mp3");

        SerializedObject so = new SerializedObject(seq);
        so.FindProperty("_ambienceLoop").objectReferenceValue = windLoop;
        so.FindProperty("_ambienceVolume").floatValue = 0.40f;
        so.FindProperty("_skipHintKey").stringValue = "#intro.skip";

        SerializedProperty beats = so.FindProperty("_beats");
        beats.arraySize = 3;

        // Beat 1: outside in the snow, a slow push toward the closed front door.
        SetBeat(beats.GetArrayElementAtIndex(0),
            new Vector3(3.74f, 1.45f, -6.5f), new Vector3(3.74f, 1.35f, -3.6f), new Vector3(3.74f, 1.3f, 0f),
            "#intro.beat1.title", "#intro.beat1.body",
            snowStep, 0.8f, snowStep, 3.4f);

        // Beat 2: from the fresh grave to the stone with no name.
        SetBeat(beats.GetArrayElementAtIndex(1),
            new Vector3(-11.4f, 1.55f, 5.6f), new Vector3(-10.55f, 1.30f, 7.25f), new Vector3(-9.55f, 0.65f, 8.15f),
            "#intro.beat2_grave.title", "#intro.beat2_grave.body",
            snowStep, 0.6f, null, 0f);

        // Beat 3: inside the dark living room, the front door falls shut.
        SetBeat(beats.GetArrayElementAtIndex(2),
            new Vector3(3.05f, 1.62f, 4.9f), new Vector3(3.4f, 1.55f, 3.9f), new Vector3(3.74f, 1.2f, 0f),
            "#intro.beat3.title", "#intro.beat3.body",
            null, 0.9f, doorClose, 1.4f);

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(seq);
        AssetDatabase.SaveAssets();
    }

    private static void SetBeat(
        SerializedProperty el,
        Vector3 startPos, Vector3 endPos, Vector3 lookTarget,
        string titleKey, string bodyKey,
        AudioClip clip, float vol, AudioClip secondary, float secDelay)
    {
        el.FindPropertyRelative("Duration").floatValue = BeatSeconds;
        el.FindPropertyRelative("CameraStartPos").vector3Value = startPos;
        el.FindPropertyRelative("CameraEndPos").vector3Value = endPos;
        el.FindPropertyRelative("LookTarget").vector3Value = lookTarget;
        el.FindPropertyRelative("TitleKey").stringValue = titleKey;
        el.FindPropertyRelative("BodyKey").stringValue = bodyKey;
        el.FindPropertyRelative("SubtitleKey").stringValue = string.Empty;
        el.FindPropertyRelative("Clip").objectReferenceValue = clip;
        el.FindPropertyRelative("Volume").floatValue = vol;
        el.FindPropertyRelative("SecondaryClip").objectReferenceValue = secondary;
        el.FindPropertyRelative("SecondaryDelay").floatValue = secDelay;
        el.FindPropertyRelative("ProceduralKnocks").intValue = 0;
        el.FindPropertyRelative("KnockDelay").floatValue = 0f;
        el.FindPropertyRelative("FadeIn").floatValue = 1.15f;
        el.FindPropertyRelative("FadeOut").floatValue = 1.05f;
        el.FindPropertyRelative("ActivateGroupName").stringValue = string.Empty;
        el.FindPropertyRelative("FlashMirrorGhost").boolValue = false;
        el.FindPropertyRelative("RevealCribShadow").boolValue = false;
    }
}
