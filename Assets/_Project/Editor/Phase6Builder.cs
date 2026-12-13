using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 6: the tension director (ambient scare pool per night) and the phone (signal zones, calls,
/// HUD panel). Runs at the end of "Phase 5 Polish" and has its own menu item that rebuilds just this part
/// in the existing scene (un-scales the house first and scales it again afterwards).
/// </summary>
public static class Phase6Builder
{
    private const string So = "Assets/_Project/ScriptableObjects/";
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Phase 6 Tension + Phone")]
    public static void BuildStandalone()
    {
        HouseScaler.Unflatten();
        Build();
        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void Build()
    {
        GameObject horror = GameObject.Find("Horror");
        GameObject player = GameObject.Find("Player");
        GameObject hud = GameObject.Find("HUD");
        if (horror == null || player == null || hud == null)
        {
            Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first.");
            return;
        }
        Phase2Builder.EnsureFolder(So + "Calls");

        NightManager nights = horror.GetComponent<NightManager>();
        ScareDirector director = horror.GetComponent<ScareDirector>();
        DoorVoiceSystem doorVoice = horror.GetComponent<DoorVoiceSystem>();
        HudMessages messages = hud.GetComponent<HudMessages>();
        PlayerInputReader input = player.GetComponent<PlayerInputReader>();
        HandsRig hands = player.GetComponent<HandsRig>();
        ColdSystem cold = player.GetComponent<ColdSystem>();
        Stove stove = Object.FindAnyObjectByType<Stove>();
        Flashlight flash = Object.FindAnyObjectByType<Flashlight>();

        // ---------- Clean old pieces so the builder can be re-run ----------
        foreach (PhoneSystem old in horror.GetComponents<PhoneSystem>()) Object.DestroyImmediate(old);
        foreach (TensionDirector old in horror.GetComponents<TensionDirector>()) Object.DestroyImmediate(old);
        Object.DestroyImmediate(GameObject.Find("PhoneZones"));
        Object.DestroyImmediate(GameObject.Find("PhonePanel"));
        Object.DestroyImmediate(GameObject.Find("PhoneView"));
        Object.DestroyImmediate(GameObject.Find("Landline"));
        // GameObject.Find skips inactive objects, so every re-run used to leave one more hidden stalker behind.
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == "Figure_Stalker" && t.gameObject.scene.IsValid()) Object.DestroyImmediate(t.gameObject);
        foreach (OutdoorStalker old in horror.GetComponents<OutdoorStalker>()) Object.DestroyImmediate(old);

        // ---------- Calls ----------
        PhoneCallData mother1 = MakeCall("Call_Mother_N01", "N01_MOTHER", "#speaker.mother", 0.35f, "call_mother_1", false, 0f, null,
            L("N01_MOTHER_01", false, 3.8f), L("N01_MOTHER_02", true, 3.4f), L("N01_MOTHER_03", false, 5.2f), L("N01_MOTHER_04", false, 4.6f));
        PhoneCallData check = MakeCall("Call_Check_Mother", "N01_CHECK", "#speaker.mother", 0.35f, "mother_checked", false, 0.5f, null,
            L("N01_CHECK_01", false, 4.2f), L("N01_CHECK_02", true, 2.6f), L("N01_CHECK_03", false, 4.4f), L("N01_CHECK_04", true, 3f));
        PhoneCallData muhtar = MakeCall("Call_Muhtar_N03", "N03_MUHTAR", "#speaker.muhtar", 0.35f, "call_muhtar_3", false, 0f, null,
            L("N03_MUHTAR_01", false, 5f), L("N03_MUHTAR_02", false, 6f), L("N03_MUHTAR_03", false, 4.4f));

        ScareEventData fakeAfter = Phase2Builder.MakeScare("N07_FAKE_CALL_AFTER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, false,
            Phase2Builder.A(ScareActionType.Knock, 1.5f, "Door_Front", ProceduralSound.None, 1f, 0f, 3f),
            Phase2Builder.A(ScareActionType.FlickerLights, 2f, "Kitchen", ProceduralSound.None, 1f, 3f),
            Phase2Builder.A(ScareActionType.PlaySound, 3.5f, "Ceiling_Living", ProceduralSound.Thump, 0.9f));
        PhoneCallData fake = MakeCall("Call_FakeMother_N07", "N07_FAKE", "#speaker.mother", 0f, "call_fake_7", true, 0.6f, fakeAfter,
            L("N07_FAKE_01", false, 3.6f), L("N07_FAKE_02", false, 2.8f), L("N07_FAKE_03", false, 3.6f));
        PhoneCallData unknown = MakeCall("Call_Unknown_N11", "N11_UNKNOWN", "#speaker.unknown", 0f, "call_unknown_11", true, 0.4f, null,
            L("N11_UNKNOWN_01", false, 5f), L("N11_UNKNOWN_02", false, 5f));

        ScareEventData ringMother = RingEvent("N01_PHONE_MOTHER", 45f, mother1);
        ScareEventData ringMuhtar = RingEvent("N03_PHONE_MUHTAR", 50f, muhtar);
        ScareEventData ringFake = RingEvent("N07_PHONE_FAKE", 130f, fake);
        ScareEventData ringUnknown = RingEvent("N11_PHONE_UNKNOWN", 110f, unknown);

        // ---------- Ambient pool ----------
        ScareEventData creakBed = Pool("AMB_CREAK_BED", 1f, 0f, 0.6f, 70f, 0.08f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Bedroom", ProceduralSound.Creak, 0.8f));
        ScareEventData creakGrand = Pool("AMB_CREAK_GRAND", 1f, 0f, 0.6f, 70f, 0.08f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Grandfather", ProceduralSound.Creak, 0.8f));
        ScareEventData creakKitchen = Pool("AMB_CREAK_KITCHEN", 1f, 0f, 0.6f, 70f, 0.08f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Kitchen", ProceduralSound.Creak, 0.7f));
        AudioClip houseCreak = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/house_creak.mp3");
        SetClip(creakBed, houseCreak); SetClip(creakGrand, houseCreak); SetClip(creakKitchen, houseCreak);
        ScareEventData attic = Pool("AMB_ATTIC_THUMP", 0.8f, 0.1f, 0.7f, 90f, 0.12f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Ceiling_Living", ProceduralSound.Thump, 0.7f));
        ScareEventData scratch = Pool("AMB_DOOR_SCRATCH", 0.8f, 0.15f, 0.7f, 100f, 0.15f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Door_Front", ProceduralSound.Scratch, 0.6f));
        ScareEventData knock = Pool("AMB_SOFT_KNOCK", 0.7f, 0.2f, 0.7f, 110f, 0.15f,
            Phase2Builder.A(ScareActionType.Knock, 0f, "Kitchen", ProceduralSound.None, 0.6f, 0f, 2f));
        ScareEventData lights = Pool("AMB_LIGHT_FLICKER", 0.7f, 0.1f, 0.8f, 80f, 0.1f,
            Phase2Builder.A(ScareActionType.FlickerLights, 0f, "Kitchen", ProceduralSound.None, 1f, 2.5f));
        ScareEventData stutter = Pool("AMB_FLASH_STUTTER", 0.7f, 0.25f, 0.85f, 90f, 0.12f,
            Phase2Builder.A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 2.5f, 0.6f));
        AudioClip babyClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/baby_cry.mp3");
        if (babyClip == null) Debug.LogWarning("[Zemheri] baby_cry.mp3 not found; the synthesized cry is used.");
        ScareEventData baby = Pool("AMB_BABY_CRY", 0.6f, 0.2f, 0.9f, 120f, 0.3f,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Pantry", ProceduralSound.BabyCry, 1f));
        SetClip(baby, babyClip);
        // Night 1 hook: a scripted, faint cry from the pantry a few minutes in (the player should hear it at least once).
        ScareEventData baby1 = Phase2Builder.MakeScare("N01_BABY", ScareTrigger.NightTime, 100f, "", StoveCondition.Any, true, false,
            Phase2Builder.A(ScareActionType.PlaySound, 0f, "Pantry", ProceduralSound.BabyCry, 1f),
            Phase2Builder.A(ScareActionType.Subtitle, 1.5f, "", ProceduralSound.None, 1f, 5f, 0.5f, "#sys.baby"));
        SetClip(baby1, babyClip);

        SetNight("Night_01", new[] { ringMother, baby1 }, new[] { creakBed, creakGrand, creakKitchen, attic, stutter, baby }, 0.7f, 1f);
        SetNight("Night_03", new[] { ringMuhtar }, new[] { creakBed, creakGrand, creakKitchen, attic, stutter, scratch, knock, baby }, 0.9f, 1f);
        SetNight("Night_07", new[] { ringFake }, new[] { creakBed, creakGrand, creakKitchen, attic, stutter, scratch, knock, baby, lights }, 1.1f, 1f);
        SetNight("Night_11", new[] { ringUnknown }, new[] { creakBed, creakGrand, creakKitchen, attic, stutter, scratch, knock, baby, lights }, 1.3f, 1f);
        SetNight("Night_12", new ScareEventData[0], new[] { creakBed, creakGrand, creakKitchen, attic, stutter, scratch, knock, lights }, 1f, 0f);

        // ---------- Components ----------
        PhoneSystem phone = BuildLandline();
        P(phone, "_input", input); P(phone, "_hud", messages); P(phone, "_hands", hands); P(phone, "_night", nights);
        P(phone, "_director", director); P(phone, "_doorVoice", doorVoice); P(phone, "_checkCall", check);
        P(phone, "_ringAsset", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/phone_ring.mp3"));
        P(phone, "_handset", phone.transform.parent.Find("Handset"));
        P(director, "_phone", phone);

        TensionDirector tension = horror.AddComponent<TensionDirector>();
        P(tension, "_night", nights); P(tension, "_director", director); P(tension, "_cold", cold); P(tension, "_stove", stove);
        P(tension, "_flashlight", flash); P(tension, "_hands", hands); P(tension, "_doorVoice", doorVoice); P(tension, "_phone", phone);
        P(tension, "_input", input);

        BuildPhoneUi(hud.transform, phone, nights);
        BuildStalker(horror, player, cold, stove, hands, messages, tension);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 6 (tension director + phone) built.");
    }

    // ---------- Scene ----------

    private static void BuildPhoneUi(Transform hud, PhoneSystem phone, NightManager nights)
    {
        GameObject panel = new GameObject("PhonePanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(PhoneUI));
        panel.transform.SetParent(hud, false);
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 40f);
        rt.sizeDelta = new Vector2(320f, 150f);
        Image bg = panel.GetComponent<Image>();
        bg.color = new Color(0.03f, 0.05f, 0.08f, 0.82f);
        bg.raycastTarget = false;

        TextMeshProUGUI clock = Phase2Builder.MakeHudText(panel.transform, "Clock", 30f, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(90f, -45f), new Vector2(150f, 40f));
        clock.color = new Color(0.8f, 0.95f, 1f, 1f);
        TextMeshProUGUI title = Phase2Builder.MakeHudText(panel.transform, "Caller", 34f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(300f, 44f));
        title.color = Color.white;
        TextMeshProUGUI status = Phase2Builder.MakeHudText(panel.transform, "Status", 22f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(300f, 60f));
        status.color = new Color(0.7f, 0.85f, 0.95f, 0.9f);

        Image[] bars = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            GameObject b = new GameObject("Bar" + i, typeof(RectTransform), typeof(Image));
            b.transform.SetParent(panel.transform, false);
            RectTransform br = b.GetComponent<RectTransform>();
            br.anchorMin = br.anchorMax = new Vector2(1f, 1f);
            br.pivot = new Vector2(1f, 0f);
            br.anchoredPosition = new Vector2(-24f - (3 - i) * 20f, -52f);
            br.sizeDelta = new Vector2(14f, 12f + i * 7f);
            b.GetComponent<Image>().raycastTarget = false;
            bars[i] = b.GetComponent<Image>();
        }

        PhoneUI ui = panel.GetComponent<PhoneUI>();
        P(ui, "_phone", phone); P(ui, "_night", nights); P(ui, "_group", panel.GetComponent<CanvasGroup>());
        P(ui, "_clock", clock); P(ui, "_title", title); P(ui, "_status", status);
        SerializedObject so = new SerializedObject(ui);
        SerializedProperty arr = so.FindProperty("_bars");
        arr.arraySize = bars.Length;
        for (int i = 0; i < bars.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = bars[i];
        so.ApplyModifiedProperties();
    }

    private static void BuildStalker(GameObject horror, GameObject player, ColdSystem cold, Stove stove, HandsRig hands, HudMessages hud, TensionDirector tension)
    {
        // Slightly self-lit so the silhouette can be read against the fog and the dark snow.
        Material m = HouseBlockoutBuilder.Mat("Figure_Stalker", new Color(0.03f, 0.035f, 0.05f), 0.1f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.16f, 0.2f, 0.3f));
        EditorUtility.SetDirty(m);

        GameObject fig = Phase3Builder.BuildFigure("Figure_Stalker", horror.transform, new Vector3(0f, -60f, 0f), 0f, m, true);
        fig.SetActive(false);
        OutdoorStalker st = horror.AddComponent<OutdoorStalker>();
        P(st, "_cold", cold); P(st, "_player", player.transform); P(st, "_figure", fig.transform);
        P(st, "_houseCenter", stove.transform); P(st, "_hands", hands); P(st, "_hud", hud); P(st, "_tension", tension);
    }

    // The fixed corridor phone: bakelite body, handset on the cradle, 3D ring/voice source (PhoneSystem adds it).
    private static PhoneSystem BuildLandline()
    {
        Material stand = HouseBlockoutBuilder.Mat("Landline_Stand", new Color(0.2f, 0.12f, 0.07f), 0.3f);
        Material bake = HouseBlockoutBuilder.Mat("Landline_Bakelite", new Color(0.05f, 0.045f, 0.045f), 0.7f);
        Material brass = HouseBlockoutBuilder.Mat("Landline_Brass", new Color(0.45f, 0.33f, 0.12f), 0.6f);

        GameObject root = new GameObject("Landline");
        root.transform.position = new Vector3(6f, 0f, 5.35f);

        HouseBlockoutBuilder.Box("PhoneStand", new Vector3(6f, 0.375f, 5.35f), new Vector3(0.55f, 0.75f, 0.4f), stand, root.transform);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "PhoneBody";
        body.transform.SetParent(root.transform, false);
        body.transform.position = new Vector3(6f, 0.75f + 0.04f, 5.35f);
        body.transform.localScale = new Vector3(0.26f, 0.08f, 0.2f);
        body.GetComponent<MeshRenderer>().sharedMaterial = bake;

        GameObject dial = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        dial.name = "Dial";
        dial.transform.SetParent(body.transform, false);
        dial.transform.localPosition = new Vector3(0f, 0.56f, 0.1f);
        dial.transform.localScale = new Vector3(0.45f, 0.06f, 0.6f);
        dial.GetComponent<MeshRenderer>().sharedMaterial = brass;
        Object.DestroyImmediate(dial.GetComponent<Collider>());

        GameObject handset = GameObject.CreatePrimitive(PrimitiveType.Cube);
        handset.name = "Handset";
        handset.transform.SetParent(root.transform, false);
        handset.transform.position = new Vector3(6f, 0.75f + 0.1f, 5.35f - 0.05f);
        handset.transform.localScale = new Vector3(0.3f, 0.04f, 0.06f);
        handset.GetComponent<MeshRenderer>().sharedMaterial = bake;
        Object.DestroyImmediate(handset.GetComponent<Collider>());
        MakeEnd(handset.transform, -0.5f, bake);
        MakeEnd(handset.transform, 0.5f, bake);

        PhoneSystem phone = body.AddComponent<PhoneSystem>();
        return phone;
    }

    private static Transform MakeEnd(Transform handset, float x, Material m)
    {
        GameObject e = GameObject.CreatePrimitive(PrimitiveType.Cube);
        e.name = "HandsetEnd";
        e.transform.SetParent(handset, false);
        e.transform.localPosition = new Vector3(x, -0.6f, 0f);
        e.transform.localScale = new Vector3(0.2f, 2.2f, 1.6f);
        e.GetComponent<MeshRenderer>().sharedMaterial = m;
        Object.DestroyImmediate(e.GetComponent<Collider>());
        return e.transform;
    }

    // ---------- Data ----------

    private struct Line { public string Id; public bool Player; public float Seconds; }
    private static Line L(string id, bool player, float seconds) => new Line { Id = id, Player = player, Seconds = seconds };

    private static PhoneCallData MakeCall(string file, string id, string caller, float minSignal, string doneFlag, bool fake, float fear, ScareEventData onAnswer, params Line[] lines)
    {
        PhoneCallData c = Phase2Builder.LoadOrCreate<PhoneCallData>(So + "Calls/" + file + ".asset");
        SerializedObject so = new SerializedObject(c);
        so.FindProperty("_id").stringValue = id;
        so.FindProperty("_caller").stringValue = caller;
        so.FindProperty("_minSignal").floatValue = minSignal;
        so.FindProperty("_doneFlag").stringValue = doneFlag;
        so.FindProperty("_isFake").boolValue = fake;
        so.FindProperty("_fearOnAnswer").floatValue = fear;
        so.FindProperty("_onAnswer").objectReferenceValue = onAnswer;
        SerializedProperty arr = so.FindProperty("_lines");
        arr.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            SerializedProperty p = arr.GetArrayElementAtIndex(i);
            p.FindPropertyRelative("Id").stringValue = lines[i].Id;
            p.FindPropertyRelative("Text").stringValue = "#phone." + lines[i].Id;
            p.FindPropertyRelative("FallbackSeconds").floatValue = lines[i].Seconds;
            p.FindPropertyRelative("PauseAfter").floatValue = 1.1f;
            p.FindPropertyRelative("FromPlayer").boolValue = lines[i].Player;
            // Real voice (ElevenLabs) is attached automatically once the file exists.
            p.FindPropertyRelative("Clip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/" + lines[i].Id + ".mp3");
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(c);
        return c;
    }

    private static ScareEventData RingEvent(string id, float time, PhoneCallData call)
    {
        ScareEventData e = Phase2Builder.MakeScare(id, ScareTrigger.NightTime, time, "", StoveCondition.Any, true, false,
            Phase2Builder.A(ScareActionType.RingPhone, 0f, "", ProceduralSound.None, 1f));
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("_actions").GetArrayElementAtIndex(0).FindPropertyRelative("Call").objectReferenceValue = call;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(e);
        return e;
    }

    private static void SetClip(ScareEventData e, AudioClip clip)
    {
        if (clip == null) return;
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("_actions").GetArrayElementAtIndex(0).FindPropertyRelative("Clip").objectReferenceValue = clip;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(e);
    }

    private static ScareEventData Pool(string id, float weight, float min, float max, float cooldown, float fright, params Phase2Builder.Act[] actions)
    {
        ScareEventData e = Phase2Builder.MakeScare(id, ScareTrigger.Manual, 0f, "", StoveCondition.Any, false, false, actions);
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("_poolWeight").floatValue = weight;
        so.FindProperty("_minTension").floatValue = min;
        so.FindProperty("_maxTension").floatValue = max;
        so.FindProperty("_cooldown").floatValue = cooldown;
        so.FindProperty("_fright").floatValue = fright;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(e);
        return e;
    }

    private static void SetNight(string file, ScareEventData[] extraEvents, ScareEventData[] pool, float pace, float phoneSignal)
    {
        NightData n = AssetDatabase.LoadAssetAtPath<NightData>(So + "Nights/" + file + ".asset");
        if (n == null) { Debug.LogWarning("[Zemheri] Missing night asset " + file); return; }
        SerializedObject so = new SerializedObject(n);

        SerializedProperty events = so.FindProperty("_events");
        foreach (ScareEventData e in extraEvents)
        {
            bool has = false;
            for (int i = 0; i < events.arraySize; i++) if (events.GetArrayElementAtIndex(i).objectReferenceValue == e) has = true;
            if (has) continue;
            events.arraySize++;
            events.GetArrayElementAtIndex(events.arraySize - 1).objectReferenceValue = e;
        }

        SerializedProperty list = so.FindProperty("_ambientPool");
        list.arraySize = pool.Length;
        for (int i = 0; i < pool.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = pool[i];
        so.FindProperty("_tensionPace").floatValue = pace;
        so.FindProperty("_phoneSignal").floatValue = phoneSignal;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(n);
    }
}
