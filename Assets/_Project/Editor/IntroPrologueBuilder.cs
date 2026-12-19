using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the permanent snowy exterior Graveyard (Hüsrev's fresh grave + Yusuf's empty unmarked stone),
/// the temporary 3D Funeral Ceremony & Rocking Baby Cradle intro vignettes, and updates Intro_NewGame.asset
/// with the full 8-beat (~82s) cinematic opening sequence.
/// Runs cleanly inside Phase5Builder.Build() (unscaled coordinates; HouseScaler applies 1.25x).
/// </summary>
public static class IntroPrologueBuilder
{
    private const string IntroAssetPath = "Assets/_Project/ScriptableObjects/Intro/Intro_NewGame.asset";
    private const string SfxDir = "Assets/_Project/Audio/SFX/";
    private const string VoiceDir = "Assets/_Project/Audio/Voice/tr/";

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
        foreach (string n in new[] { "Exterior_Graveyard", "Intro_FuneralMourners", "Intro_CribSet" })
        {
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t != null && t.name == n && t.gameObject.scene.IsValid())
                    Object.DestroyImmediate(t.gameObject);
        }

        Material wood = HouseBlockoutBuilder.LoadMat("Blockout_Door") ?? HouseBlockoutBuilder.Mat("Blockout_Door", new Color(0.24f, 0.16f, 0.10f), 0.15f);
        Material earthMat = HouseBlockoutBuilder.Mat("Grave_FreshEarth", new Color(0.08f, 0.06f, 0.05f), 0.08f);
        Material stoneMat = HouseBlockoutBuilder.Mat("Grave_Headstone", new Color(0.36f, 0.37f, 0.40f), 0.12f);
        Material shroudMat = HouseBlockoutBuilder.Mat("Funeral_Shroud", new Color(0.06f, 0.11f, 0.08f), 0.10f);
        Material coatDark = HouseBlockoutBuilder.Mat("Mourner_Coat", new Color(0.04f, 0.045f, 0.055f), 0.08f);
        Material skinPale = HouseBlockoutBuilder.Mat("Mourner_Skin", new Color(0.42f, 0.36f, 0.33f), 0.12f);
        Material lanternGlow = HouseBlockoutBuilder.Mat("Funeral_LanternGlow", new Color(1f, 0.72f, 0.28f), 0.2f);
        lanternGlow.EnableKeyword("_EMISSION");
        lanternGlow.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.18f) * 3.8f);
        EditorUtility.SetDirty(lanternGlow);

        NoteReaderUI reader = Object.FindAnyObjectByType<NoteReaderUI>();

        // =========================================================================
        // 1. PERMANENT EXTERIOR GRAVEYARD (west snowy knoll beyond the yard well)
        //    Unscaled (-7.8, 0, 4.2) -> Scaled (-9.75, 0, 5.25)
        // =========================================================================
        GameObject graveRoot = new GameObject("Exterior_Graveyard");
        graveRoot.transform.position = new Vector3(-7.8f, 0f, 4.2f);

        // Hüsrev's fresh grave mound + wooden funeral marker
        GameObject mound = HouseBlockoutBuilder.Box("Grave_Husrev_Mound", new Vector3(0f, 0.12f, 0f), new Vector3(1.05f, 0.28f, 2.05f), earthMat, graveRoot.transform);
        mound.transform.localEulerAngles = new Vector3(0f, 4f, 0f);
        HouseBlockoutBuilder.Box("Grave_Husrev_Headstone", new Vector3(0f, 0.56f, 1.05f), new Vector3(0.46f, 0.92f, 0.09f), wood, graveRoot.transform);
        HouseBlockoutBuilder.Box("Grave_Husrev_Footstone", new Vector3(0f, 0.32f, -1.02f), new Vector3(0.28f, 0.48f, 0.07f), wood, graveRoot.transform);

        // Wooden lantern post beside Hüsrev's grave (gives eerie warm silhouette in the snow!)
        HouseBlockoutBuilder.Box("Grave_Post", new Vector3(-0.95f, 0.68f, 0.95f), new Vector3(0.08f, 1.38f, 0.08f), wood, graveRoot.transform);
        GameObject gGlass = HouseBlockoutBuilder.Box("Grave_LanternGlass", new Vector3(-0.95f, 1.38f, 0.95f), new Vector3(0.14f, 0.20f, 0.14f), lanternGlow, graveRoot.transform);
        Object.DestroyImmediate(gGlass.GetComponent<Collider>());
        PlayerAndPropsBuilder.PointLight("Grave_LanternLight", graveRoot.transform, new Vector3(-0.95f, 1.42f, 0.95f), new Color(1f, 0.62f, 0.24f), 2.1f, 5.8f, LightShadows.None, true);

        // Yusuf's EMPTY UNMARKED STONE right beside Hüsrev (2.1m north, tilted gently in the snow!)
        GameObject emptyStone = HouseBlockoutBuilder.Box("Grave_Yusuf_Empty", new Vector3(0.15f, 0.50f, 2.35f), new Vector3(0.48f, 0.96f, 0.12f), stoneMat, graveRoot.transform);
        emptyStone.transform.localEulerAngles = new Vector3(-5f, -11f, 4f);
        NoteData emptyGraveNote = HouseBlockoutBuilder.MakeNote("Note_EmptyGrave", "#note.empty_grave.title", "#note.empty_grave.body");
        NoteInteractable egNi = emptyStone.AddComponent<NoteInteractable>();
        HouseBlockoutBuilder.SetProp(egNi, "_note", emptyGraveNote);
        HouseBlockoutBuilder.SetProp(egNi, "_reader", reader);
        HouseBlockoutBuilder.SetProp(egNi, "_flagOnRead", "inspected_empty_grave");

        // =========================================================================
        // 2. TEMPORARY INTRO VIGNETTE A: FUNERAL CEREMONY (Wooden Coffin + 4 Mourners)
        //    Activated ONLY during Intro Beats 1-2, hidden before gameplay begins!
        // =========================================================================
        GameObject funeral = new GameObject("Intro_FuneralMourners");
        funeral.transform.position = new Vector3(-7.8f, 0f, 4.2f);

        // Traditional wooden coffin resting on two low timber biers beside the grave
        GameObject coffin = new GameObject("Funeral_Coffin");
        coffin.transform.SetParent(funeral.transform, false);
        coffin.transform.localPosition = new Vector3(0f, 0.34f, 0f);
        HouseBlockoutBuilder.Box("Coffin_Body", new Vector3(0f, 0.18f, 0f), new Vector3(0.64f, 0.38f, 1.92f), wood, coffin.transform);
        HouseBlockoutBuilder.Box("Coffin_Lid", new Vector3(0f, 0.40f, 0f), new Vector3(0.68f, 0.08f, 1.96f), shroudMat, coffin.transform);
        HouseBlockoutBuilder.Box("Coffin_BierN", new Vector3(0f, -0.05f, 0.62f), new Vector3(0.84f, 0.14f, 0.12f), wood, coffin.transform);
        HouseBlockoutBuilder.Box("Coffin_BierS", new Vector3(0f, -0.05f, -0.62f), new Vector3(0.84f, 0.14f, 0.12f), wood, coffin.transform);

        // 4 Solemn dark-coated mourners (Imam at head, 3 villagers flanking) with 2 warm hand lanterns
        (Vector3 p, float yaw, bool lantern)[] mourners =
        {
            (new Vector3(0.05f, 0f, 1.65f), 182f, true),    // Imam standing at the head of the grave
            (new Vector3(-1.15f, 0f, 0.35f), 85f, false),   // Villager left-north
            (new Vector3(-1.22f, 0f, -0.65f), 68f, true),   // Villager left-south holding lantern
            (new Vector3(1.18f, 0f, -0.25f), -95f, false),  // Villager right
        };
        for (int i = 0; i < mourners.Length; i++)
        {
            GameObject m = new GameObject("Mourner_" + i);
            m.transform.SetParent(funeral.transform, false);
            m.transform.localPosition = mourners[i].p;
            m.transform.localEulerAngles = new Vector3(0f, mourners[i].yaw, 0f);
            // Heavy winter coat torso + bowed head + shoulders
            NoColBox(m.transform, "Coat", new Vector3(0f, 0.72f, 0f), new Vector3(0.46f, 1.38f, 0.30f), coatDark);
            NoColBox(m.transform, "Shoulders", new Vector3(0f, 1.36f, 0.02f), new Vector3(0.54f, 0.18f, 0.28f), coatDark);
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(m.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.56f, 0.05f);
            head.transform.localScale = new Vector3(0.21f, 0.24f, 0.22f);
            head.GetComponent<MeshRenderer>().sharedMaterial = skinPale;
            Object.DestroyImmediate(head.GetComponent<Collider>());
            // Dark winter hat / headscarf
            NoColBox(m.transform, "Cap", new Vector3(0f, 1.66f, 0.03f), new Vector3(0.23f, 0.10f, 0.24f), coatDark);

            if (mourners[i].lantern)
            {
                NoColBox(m.transform, "Lantern", new Vector3(0.26f, 0.92f, 0.26f), new Vector3(0.11f, 0.16f, 0.11f), lanternGlow);
                PlayerAndPropsBuilder.PointLight("MournerLight_" + i, m.transform, new Vector3(0.26f, 0.96f, 0.30f), new Color(1f, 0.65f, 0.25f), 2.4f, 5.2f, LightShadows.None, true);
            }
        }
        funeral.SetActive(false);

        // =========================================================================
        // 3. TEMPORARY INTRO VIGNETTE B: ROCKING BABY CRADLE & RISING MONSTER SHADOW
        //    Placed in darkened Bedroom during Intro Beat 3, hidden before gameplay!
        // =========================================================================
        GameObject cribSet = new GameObject("Intro_CribSet");
        cribSet.transform.position = new Vector3(2.55f, 0f, 8.95f);

        Phase3Builder.BuildWoodenCrib(cribSet.transform, "Intro_BabyCrib", Vector3.zero, 28f, wood, true);

        // Dramatic warm bedside candle illuminating the rocking cradle & looming shadow
        Material waxMat = HouseBlockoutBuilder.LoadMat("Rug_Cream") ?? stoneMat;
        Material flameMat = HouseBlockoutBuilder.LoadMat("Lamp_Glow") ?? lanternGlow;
        PlayerAndPropsBuilder.BuildCandle(cribSet.transform, "Candle_IntroCrib", new Vector3(-0.62f, 0.02f, -0.35f), 2.2f, 4.8f, waxMat, flameMat);

        // Towering Karakoncolos silhouette rising slowly behind the rocking crib slats!
        Material shadowM = HouseBlockoutBuilder.LoadMat("Figure_Dark") ?? coatDark;
        GameObject shadowFig = Phase3Builder.BuildFigure("Intro_ShadowFigure", cribSet.transform, new Vector3(0.55f, 0f, 0.78f), 215f, shadowM, false);
        shadowFig.SetActive(false);
        cribSet.SetActive(false);

        // =========================================================================
        // 4. UPDATE Intro_NewGame.asset WITH FULL 8-BEAT (~82s) CINEMATIC SEQUENCE
        //    Note: Camera coordinates are in final scaled (1.25x) world space!
        // =========================================================================
        BuildIntroSequenceAsset();
        Debug.Log("[Zemheri] Intro Prologue (3D Funeral, Empty Grave, Rocking Baby Crib, 8-Beat Sequence) built.");
    }

    private static void NoColBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = HouseBlockoutBuilder.Box(name, localPos, size, mat, parent);
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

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
        AudioClip funeralAudio = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "funeral_wind_shovel.wav");
        AudioClip snowStep = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "step_snow_1.mp3");
        AudioClip babyCry = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "baby_cry.mp3");
        AudioClip mirrorCrack = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "mirror_crack.wav");
        AudioClip breathClose = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "monster_breath_close.wav");
        AudioClip doorClose = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "door_close.mp3");
        AudioClip stoveLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "stove_loop.mp3");
        AudioClip motherWarn = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceDir + "N01_MOTHER_04.mp3");
        AudioClip houseCreak = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "house_creak.mp3");

        SerializedObject so = new SerializedObject(seq);
        so.FindProperty("_ambienceLoop").objectReferenceValue = windLoop;
        so.FindProperty("_ambienceVolume").floatValue = 0.40f;
        so.FindProperty("_skipHintKey").stringValue = "#intro.skip";

        SerializedProperty beats = so.FindProperty("_beats");
        beats.arraySize = 8;

        // Beat 1 (11s): 3D Snowy Funeral Ceremony (Coffin, Imam & Lantern-Holding Villagers)
        SetBeat(beats.GetArrayElementAtIndex(0), 11f,
            new Vector3(-13.6f, 2.35f, 2.1f), new Vector3(-11.1f, 1.85f, 3.65f), new Vector3(-9.75f, 0.95f, 5.25f),
            "#intro.beat1.title", "#intro.beat1.body", "",
            funeralAudio != null ? funeralAudio : snowStep, 0.85f, null, 0f, 0, 0f,
            "Intro_FuneralMourners", false, false);

        // Beat 2 (10s): Drift from Hüsrev's Fresh Grave to Yusuf's Empty Unmarked Headstone
        SetBeat(beats.GetArrayElementAtIndex(1), 10f,
            new Vector3(-11.4f, 1.55f, 5.6f), new Vector3(-10.55f, 1.30f, 7.25f), new Vector3(-9.55f, 0.65f, 8.15f),
            "#intro.beat2_grave.title", "#intro.beat2_grave.body", "",
            snowStep, 0.78f, breathClose, 4.5f, 0, 0f,
            "Intro_FuneralMourners", false, false);

        // Beat 3 (11.5s): Darkened Room — Rocking Wooden Baby Cradle + Real Baby Cry + Rising Karakoncolos Shadow!
        SetBeat(beats.GetArrayElementAtIndex(2), 11.5f,
            new Vector3(1.55f, 1.48f, 9.55f), new Vector3(2.35f, 1.18f, 10.35f), new Vector3(3.19f, 0.72f, 11.19f),
            "#intro.beat3_crib.title", "#intro.beat3_crib.body", "#intro.beat3_crib.sub",
            babyCry, 0.92f, breathClose, 5.5f, 0, 0f,
            "Intro_CribSet", false, true);

        // Beat 4 (9.5s): Cracked Hallway Mirror + Live Reflection + Glass Crack + Brief Ghost Flash!
        SetBeat(beats.GetArrayElementAtIndex(3), 9.5f,
            new Vector3(5.81f, 1.88f, 6.55f), new Vector3(5.81f, 1.84f, 7.52f), new Vector3(5.81f, 1.86f, 8.55f),
            "#intro.beat4_mirror.title", "#intro.beat4_mirror.body", "",
            houseCreak, 0.68f, mirrorCrack, 3.2f, 0, 0f,
            "", true, false);

        // Beat 5 (9.5s): Living Room — Blazing Stove Fire & Forty Winters Alone
        SetBeat(beats.GetArrayElementAtIndex(4), 9.5f,
            new Vector3(4.15f, 1.68f, 1.65f), new Vector3(2.30f, 1.05f, 2.85f), new Vector3(1.12f, 0.58f, 3.12f),
            "#intro.beat2.title", "#intro.beat2.body", "",
            doorClose, 0.80f, stoveLoop, 1.5f, 0, 0f,
            "", false, false);

        // Beat 6 (10.5s): Corridor Landline — Mother's Warning From Istanbul
        SetBeat(beats.GetArrayElementAtIndex(5), 10.5f,
            new Vector3(4.8f, 1.65f, 7.6f), new Vector3(6.8f, 1.45f, 7.2f), new Vector3(7.5f, 1.02f, 6.69f),
            "#intro.beat3.title", "#intro.beat3.body", "#intro.beat3.sub",
            motherWarn, 0.95f, null, 0f, 0, 0f,
            "", false, false);

        // Beat 7 (9.5s): Kitchen Table — Hüsrev's Half-Torn Notebook
        SetBeat(beats.GetArrayElementAtIndex(6), 9.5f,
            new Vector3(10.1f, 1.7f, 1.65f), new Vector3(11.0f, 1.48f, 2.1f), new Vector3(11.25f, 1.02f, 2.46f),
            "#intro.beat4.title", "#intro.beat4.body", "",
            houseCreak, 0.72f, null, 0f, 0, 0f,
            "", false, false);

        // Beat 8 (10s): Front Door — Three Slow Knocks & The Seventh Seal Grand Mystery
        SetBeat(beats.GetArrayElementAtIndex(7), 10f,
            new Vector3(3.75f, 1.55f, 2.85f), new Vector3(3.75f, 1.55f, 1.85f), new Vector3(3.75f, 1.35f, 0.05f),
            "#intro.beat5.title", "#intro.beat5.body", "",
            breathClose, 0.86f, null, 0f, 3, 2.4f,
            "", false, false);

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(seq);
        AssetDatabase.SaveAssets();
    }

    private static void SetBeat(
        SerializedProperty el, float duration,
        Vector3 startPos, Vector3 endPos, Vector3 lookTarget,
        string titleKey, string bodyKey, string subKey,
        AudioClip clip, float vol, AudioClip secondary, float secDelay,
        int knocks, float knockDelay, string groupName, bool flashMirror, bool revealCribShadow)
    {
        el.FindPropertyRelative("Duration").floatValue = duration;
        el.FindPropertyRelative("CameraStartPos").vector3Value = startPos;
        el.FindPropertyRelative("CameraEndPos").vector3Value = endPos;
        el.FindPropertyRelative("LookTarget").vector3Value = lookTarget;
        el.FindPropertyRelative("TitleKey").stringValue = titleKey;
        el.FindPropertyRelative("BodyKey").stringValue = bodyKey;
        el.FindPropertyRelative("SubtitleKey").stringValue = subKey;
        el.FindPropertyRelative("Clip").objectReferenceValue = clip;
        el.FindPropertyRelative("Volume").floatValue = vol;
        el.FindPropertyRelative("SecondaryClip").objectReferenceValue = secondary;
        el.FindPropertyRelative("SecondaryDelay").floatValue = secDelay;
        el.FindPropertyRelative("ProceduralKnocks").intValue = knocks;
        el.FindPropertyRelative("KnockDelay").floatValue = knockDelay;
        el.FindPropertyRelative("FadeIn").floatValue = 1.15f;
        el.FindPropertyRelative("FadeOut").floatValue = 1.05f;
        el.FindPropertyRelative("ActivateGroupName").stringValue = groupName;
        el.FindPropertyRelative("FlashMirrorGhost").boolValue = flashMirror;
        el.FindPropertyRelative("RevealCribShadow").boolValue = revealCribShadow;
    }
}
