using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Editor-only tool: wires the Phase 2 horror systems into the open scene (stove + cold, scare
/// director, door voice, night manager, ambience, snow, HUD messages) and creates the Night 1 data
/// assets. Called at the end of "Player, Props and HUD"; can also be run on its own.
/// </summary>
public static partial class Phase2Builder
{
    private const string SoDir = "Assets/_Project/ScriptableObjects/";

    public static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);
    public static T Get<T>(string objectName) where T : Component
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null) { Debug.LogError("[Phase2] Missing scene object: " + objectName); return null; }
        T c = go.GetComponent<T>();
        if (c == null) Debug.LogError("[Phase2] " + objectName + " has no " + typeof(T).Name);
        return c;
    }

    [MenuItem("Zemheri/Debug/Reset Night Progress")]
    public static void ResetNights()
    {
        NightManager.ResetProgress();
        Debug.Log("[Zemheri] Night progress reset to Night 1.");
    }

    [MenuItem("Zemheri/Build/Phase 2 Systems")]
    public static void Build()
    {
        foreach (string n in new[] { "Horror", "Ambient", "SnowFX" })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }
        EnsureFolder("Assets/_Project/ScriptableObjects/Scares");
        EnsureFolder("Assets/_Project/ScriptableObjects/Nights");
        EnsureFolder("Assets/_Project/ScriptableObjects/Voices");
        EnsureFolder("Assets/_Project/Textures");

        GameObject player = GameObject.Find("Player");
        PlayerInputReader input = player.GetComponent<PlayerInputReader>();
        HandsRig hands = player.GetComponent<HandsRig>();
        Flashlight flash = Get<Flashlight>("Flashlight");
        Transform camRoot = GameObject.Find("CameraRoot").transform;
        Volume volume = Get<Volume>("Global Volume");

        Material particleMat = MakeParticleMaterial();

        // ---------- Stove + wood ----------
        ItemData wood = HouseBlockoutBuilder.MakeItem("Item_Wood", "#item.wood", "#item.wood.desc");
        Material woodM = HouseBlockoutBuilder.Mat("Wood_Log", new Color(0.3f, 0.2f, 0.12f), 0.1f);
        GameObject stoveGo = GameObject.Find("Ocak_Stove");
        Stove stove = stoveGo.AddComponent<Stove>();
        AudioSource crackle = stoveGo.AddComponent<AudioSource>();
        crackle.playOnAwake = false;
        P(stove, "_woodItem", wood);
        ItemData seventhComb = AssetDatabase.LoadAssetAtPath<ItemData>(SoDir + "Items/Item_SeventhComb.asset");
        if (seventhComb != null) P(stove, "_seventhCombItem", seventhComb);
        AudioClip ritualBurst = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/monster_sting_dark.wav");
        if (ritualBurst != null) P(stove, "_ritualBurstClip", ritualBurst);
        P(stove, "_light", GameObject.Find("Ocak_Light").GetComponent<Light>());
        P(stove, "_crackle", crackle);
        Transform emberTr = stoveGo.transform.Find("Stove_Embers");
        if (emberTr != null) P(stove, "_emberRenderer", emberTr.GetComponent<Renderer>());

        // Real animated stove flames (Additive HDR glow), upward rising sparks, and warm hearth smoke
        Material fireMat = MakeAdditiveFireMaterial();

        foreach (string oldFx in new[] { "Stove_Flames", "Stove_Sparks", "Stove_Smoke" })
        {
            Transform oldTr = stoveGo.transform.Find(oldFx);
            if (oldTr != null) Object.DestroyImmediate(oldTr.gameObject);
        }

        // 1. Dancing fire tongues right behind the firebox grate
        GameObject flameGo = new GameObject("Stove_Flames");
        flameGo.transform.SetParent(stoveGo.transform, false);
        flameGo.transform.localPosition = new Vector3(0.435f, -0.17f, 0f);
        ParticleSystem flamePs = flameGo.AddComponent<ParticleSystem>();
        var fm = flamePs.main;
        fm.loop = true; fm.playOnAwake = true;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
        fm.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
        fm.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
        fm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.76f, 0.22f, 0.92f),
            new Color(1f, 0.38f, 0.08f, 0.88f));
        fm.simulationSpace = ParticleSystemSimulationSpace.World;
        fm.gravityModifier = -0.32f;
        fm.maxParticles = 64;
        var fe = flamePs.emission; fe.rateOverTime = 28f;
        var fs = flamePs.shape;
        fs.shapeType = ParticleSystemShapeType.Box;
        fs.scale = new Vector3(0.05f, 0.04f, 0.34f);
        fs.rotation = new Vector3(-90f, 0f, 0f); // emit strictly UPWARD!
        var fcol = flamePs.colorOverLifetime; fcol.enabled = true;
        Gradient fg = new Gradient();
        fg.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.92f, 0.48f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.42f), new GradientColorKey(new Color(0.68f, 0.08f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.14f), new GradientAlphaKey(0.65f, 0.65f), new GradientAlphaKey(0f, 1f) });
        fcol.color = fg;
        var fsol = flamePs.sizeOverLifetime; fsol.enabled = true;
        fsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.25f, 1.05f), new Keyframe(1f, 0.18f)));
        var fnoise = flamePs.noise; fnoise.enabled = true; fnoise.strength = 0.14f; fnoise.frequency = 2.4f; fnoise.scrollSpeed = 1.6f;
        var fr = flamePs.GetComponent<ParticleSystemRenderer>();
        fr.sharedMaterial = fireMat; fr.shadowCastingMode = ShadowCastingMode.Off;
        P(stove, "_fireParticles", flamePs);

        // 2. Bright glowing ember sparks drifting upward
        GameObject sparkGo = new GameObject("Stove_Sparks");
        sparkGo.transform.SetParent(stoveGo.transform, false);
        sparkGo.transform.localPosition = new Vector3(0.45f, -0.08f, 0f);
        ParticleSystem sparkPs = sparkGo.AddComponent<ParticleSystem>();
        var sm = sparkPs.main;
        sm.loop = true; sm.playOnAwake = true;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
        sm.startColor = new Color(1f, 0.68f, 0.18f, 0.95f);
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.gravityModifier = -0.38f; sm.maxParticles = 40;
        var se = sparkPs.emission; se.rateOverTime = 10f;
        var ss = sparkPs.shape; ss.shapeType = ParticleSystemShapeType.Box; ss.scale = new Vector3(0.04f, 0.08f, 0.32f);
        ss.rotation = new Vector3(-90f, 0f, 0f);
        var snoise = sparkPs.noise; snoise.enabled = true; snoise.strength = 0.18f; snoise.frequency = 2.0f;
        var sr = sparkPs.GetComponent<ParticleSystemRenderer>();
        sr.sharedMaterial = fireMat; sr.shadowCastingMode = ShadowCastingMode.Off;
        P(stove, "_sparkParticles", sparkPs);

        // 3. Faint warm smoke curling from the upper hearth vent
        GameObject smokeGo = new GameObject("Stove_Smoke");
        smokeGo.transform.SetParent(stoveGo.transform, false);
        smokeGo.transform.localPosition = new Vector3(0.44f, 0.12f, 0f);
        ParticleSystem smokePs = smokeGo.AddComponent<ParticleSystem>();
        var km = smokePs.main;
        km.loop = true; km.playOnAwake = true;
        km.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        km.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
        km.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        km.startColor = new Color(0.28f, 0.24f, 0.22f, 0.14f);
        km.simulationSpace = ParticleSystemSimulationSpace.World;
        km.gravityModifier = -0.06f; km.maxParticles = 24;
        var ke = smokePs.emission; ke.rateOverTime = 4f;
        var ks = smokePs.shape; ks.shapeType = ParticleSystemShapeType.Box; ks.scale = new Vector3(0.04f, 0.02f, 0.26f);
        ks.rotation = new Vector3(-90f, 0f, 0f);
        var kcol = smokePs.colorOverLifetime; kcol.enabled = true;
        Gradient kg = new Gradient();
        kg.SetKeys(
            new[] { new GradientColorKey(new Color(0.32f, 0.26f, 0.22f), 0f), new GradientColorKey(new Color(0.18f, 0.18f, 0.20f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.16f, 0.25f), new GradientAlphaKey(0f, 1f) });
        kcol.color = kg;
        var ksol = smokePs.sizeOverLifetime; ksol.enabled = true;
        ksol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 2.1f)));
        var kr = smokePs.GetComponent<ParticleSystemRenderer>();
        kr.sharedMaterial = particleMat; kr.shadowCastingMode = ShadowCastingMode.Off;
        P(stove, "_smokeParticles", smokePs);

        Transform props = GameObject.Find("Props").transform;
        Vector3[] woodSpots =
        {
            new Vector3(0.45f, 0.46f, 1.15f), new Vector3(11.55f, 0.08f, 4.55f)   // the rest of the firewood lies in the yard
        };
        for (int i = 0; i < woodSpots.Length; i++)
        {
            GameObject log = HouseBlockoutBuilder.Box("Pickup_Wood_" + i, woodSpots[i], new Vector3(0.45f, 0.12f, 0.12f), woodM, props);
            log.transform.localEulerAngles = new Vector3(0f, 25f * i, 0f);
            P(log.AddComponent<PickupItem>(), "_item", wood);
            P(log.GetComponent<PickupItem>(), "_promptPrefix", "#ui.take");
        }

        // ---------- Cold ----------
        ColdSystem cold = player.AddComponent<ColdSystem>();
        P(cold, "_stove", stove); P(cold, "_hands", hands); P(cold, "_flashlight", flash);

        GameObject breath = new GameObject("Breath");
        breath.transform.SetParent(camRoot, false);
        breath.transform.localPosition = new Vector3(0f, -0.13f, 0.25f);
        ParticleSystem bps = breath.AddComponent<ParticleSystem>();
        ConfigureBreath(bps, particleMat);
        BreathVapor bv = player.AddComponent<BreathVapor>();
        P(bv, "_cold", cold); P(bv, "_particles", bps);

        // ---------- Ambient audio ----------
        GameObject ambient = new GameObject("Ambient");
        ambient.AddComponent<AudioSource>();
        ambient.AddComponent<AmbientAudio>();

        // ---------- HUD additions ----------
        GameObject hud = GameObject.Find("HUD");
        Image frost = MakeFullImage(hud.transform, "Frost", new Color(0.75f, 0.88f, 1f, 0f));
        frost.transform.SetAsFirstSibling();

        GameObject subBgGo = new GameObject("SubtitleBg", typeof(RectTransform), typeof(Image));
        subBgGo.transform.SetParent(hud.transform, false);
        RectTransform sbrt = subBgGo.GetComponent<RectTransform>();
        sbrt.anchorMin = sbrt.anchorMax = new Vector2(0.5f, 0f);
        sbrt.pivot = new Vector2(0.5f, 0.5f);
        sbrt.anchoredPosition = new Vector2(0f, 126f);
        sbrt.sizeDelta = new Vector2(1420f, 114f);
        Image subBgImg = subBgGo.GetComponent<Image>();
        subBgImg.color = new Color(0.02f, 0.02f, 0.03f, 0.72f);
        subBgImg.raycastTarget = false;
        subBgGo.SetActive(false);

        TextMeshProUGUI subtitle = MakeHudText(hud.transform, "Subtitle", 26f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 126f), new Vector2(1360f, 102f));
        subtitle.color = new Color(1f, 1f, 1f, 0.94f);
        Image fade = MakeFullImage(hud.transform, "Fade", new Color(0f, 0f, 0f, 1f));
        TextMeshProUGUI cardTitle = MakeHudText(hud.transform, "CardTitle", 64f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1500f, 120f));
        TextMeshProUGUI cardBody = MakeHudText(hud.transform, "CardBody", 30f, TextAlignmentOptions.Top, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1300f, 300f));
        cardBody.color = new Color(1f, 1f, 1f, 0.84f);
        TextMeshProUGUI skipHint = MakeHudText(hud.transform, "IntroSkipHint", 24f, TextAlignmentOptions.Right, new Vector2(1f, 0f), new Vector2(-190f, 52f), new Vector2(340f, 44f));
        skipHint.color = new Color(0.92f, 0.88f, 0.78f, 0.75f);
        skipHint.gameObject.SetActive(false);

        HudMessages messages = hud.AddComponent<HudMessages>();
        P(messages, "_subtitle", subtitle); P(messages, "_subtitleBackground", subBgGo); P(messages, "_fade", fade); P(messages, "_cardTitle", cardTitle); P(messages, "_cardBody", cardBody);
        ColdUI coldUi = hud.AddComponent<ColdUI>();
        P(coldUi, "_cold", cold); P(coldUi, "_frost", frost); P(coldUi, "_volume", volume);

        // ---------- Horror systems ----------
        GameObject horror = new GameObject("Horror");
        Transform anchors = new GameObject("Anchors").transform;
        anchors.SetParent(horror.transform, false);
        Transform aFront = Anchor(anchors, "Door_Front", new Vector3(3f, 1.3f, 0.25f));
        Transform aBed = Anchor(anchors, "Bedroom", new Vector3(2.5f, 1.2f, 9.5f));
        Transform aPantry = Anchor(anchors, "Pantry", new Vector3(6.75f, 1.2f, 8.5f));
        Transform aGrand = Anchor(anchors, "Grandfather", new Vector3(10.25f, 1.2f, 9f));
        Transform aKitchen = Anchor(anchors, "Kitchen", new Vector3(9f, 1.2f, 2f));
        Transform aCorridor = Anchor(anchors, "Corridor", new Vector3(6f, 1.2f, 6f));
        Transform aCeil = Anchor(anchors, "Ceiling_Living", new Vector3(3f, 2.4f, 2.5f));
        AudioSource frontSource = aFront.gameObject.AddComponent<AudioSource>();
        frontSource.spatialBlend = 1f; frontSource.minDistance = 1.5f; frontSource.maxDistance = 14f; frontSource.playOnAwake = false;
        AudioLowPassFilter muffle = aFront.gameObject.AddComponent<AudioLowPassFilter>();   // voice heard through a thick door
        muffle.cutoffFrequency = 2400f;

        ScareDirector director = horror.AddComponent<ScareDirector>();
        DoorVoiceSystem doorVoice = horror.AddComponent<DoorVoiceSystem>();
        EndingController ending = horror.AddComponent<EndingController>();
        NightManager nights = horror.AddComponent<NightManager>();

        IntroCinematicPlayer introPlayer = horror.AddComponent<IntroCinematicPlayer>();
        IntroSequenceData introSeq = AssetDatabase.LoadAssetAtPath<IntroSequenceData>(SoDir + "Intro/Intro_NewGame.asset");
        P(introPlayer, "_sequence", introSeq); P(introPlayer, "_hud", messages); P(introPlayer, "_input", input); P(introPlayer, "_skipHintLabel", skipHint);
        P(nights, "_introCinematic", introPlayer);

        AtmosphereZoneController atmo = horror.AddComponent<AtmosphereZoneController>();
        P(atmo, "_cold", cold);
        P(atmo, "_windowGlassMaterial", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Window_Glass.mat"));

        List<string> anchorIds = new List<string> { "Door_Front", "Bedroom", "Pantry", "Grandfather", "Kitchen", "Corridor", "Ceiling_Living" };
        List<Object> anchorObjs = new List<Object> { aFront, aBed, aPantry, aGrand, aKitchen, aCorridor, aCeil };
        foreach (string extraName in new[] { "Candle_Living", "Candle_Corridor_W", "Candle_Corridor_E", "Candle_Phone", "Shift_Chair_Living", "Shift_Chair_GF", "Shift_Stool_Kitchen" })
        {
            GameObject found = GameObject.Find(extraName);
            if (found != null) { anchorIds.Add(extraName); anchorObjs.Add(found.transform); }
        }
        SetIdList(director, "_anchors", "Target", anchorIds.ToArray(), anchorObjs.ToArray());
        SetIdList(director, "_doors", "Door", new[] { "Door_Front", "Door_Bedroom", "Door_Pantry", "Door_Grandfather" },
            new Object[] { Get<Door>("Door_Front"), Get<Door>("Door_Bedroom"), Get<Door>("Door_Pantry"), Get<Door>("Door_Grandfather") });
        SetLightGroups(director, new Dictionary<string, string[]>
        {
            { "Kitchen", new[] { "Kitchen_Light" } },
            { "Bedroom", new[] { "OilLamp_Light_B" } },
            { "Grandfather", new[] { "GasLamp_Light" } },
            { "Corridor", new[] { "Candle_Corridor_W", "Candle_Corridor_E" } }
        });
        P(director, "_flashlight", flash); P(director, "_hands", hands); P(director, "_stove", stove);
        P(director, "_hud", messages); P(director, "_doorVoice", doorVoice);

        P(doorVoice, "_door", Get<Door>("Door_Front")); P(doorVoice, "_voiceSource", frontSource);
        P(doorVoice, "_input", input); P(doorVoice, "_hud", messages); P(doorVoice, "_director", director);
        P(doorVoice, "_ending", ending); P(doorVoice, "_hands", hands);

        P(ending, "_hud", messages); P(ending, "_input", input); P(ending, "_director", director); P(ending, "_cold", cold);

        // Pantry scare zone
        GameObject zone = new GameObject("Zone_Pantry");
        zone.transform.SetParent(horror.transform, false);
        zone.transform.position = new Vector3(6.75f, 1f, 8.7f);
        BoxCollider zc = zone.AddComponent<BoxCollider>();
        zc.isTrigger = true; zc.size = new Vector3(2.4f, 2f, 1.5f);
        ScareZone sz = zone.AddComponent<ScareZone>();
        P(sz, "_zoneId", "Pantry"); P(sz, "_director", director);

        // ---------- Data assets: Night 1 ----------
        BuildNightData(nights, messages);

        // ---------- Snow outside the windows ----------
        BuildSnow(particleMat);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 2 systems built.");
    }

    // ---------- Scene helpers ----------

    public static Transform Anchor(Transform parent, string id, Vector3 pos)
    {
        GameObject g = new GameObject(id);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        return g.transform;
    }

    public static void SetIdList(Object target, string listProp, string objField, string[] ids, Object[] objects)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty arr = so.FindProperty(listProp);
        arr.arraySize = ids.Length;
        for (int i = 0; i < ids.Length; i++)
        {
            SerializedProperty e = arr.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("Id").stringValue = ids[i];
            e.FindPropertyRelative(objField).objectReferenceValue = objects[i];
        }
        so.ApplyModifiedProperties();
    }

    public static void SetLightGroups(Object director, Dictionary<string, string[]> groups)
    {
        SerializedObject so = new SerializedObject(director);
        SerializedProperty arr = so.FindProperty("_lightGroups");
        arr.arraySize = groups.Count;
        int i = 0;
        foreach (KeyValuePair<string, string[]> kv in groups)
        {
            SerializedProperty e = arr.GetArrayElementAtIndex(i++);
            e.FindPropertyRelative("Id").stringValue = kv.Key;
            SerializedProperty lights = e.FindPropertyRelative("Lights");
            lights.arraySize = kv.Value.Length;
            for (int k = 0; k < kv.Value.Length; k++)
            {
                GameObject go = GameObject.Find(kv.Value[k]);
                Light l = go != null ? go.GetComponentInChildren<Light>(true) : null;
                lights.GetArrayElementAtIndex(k).objectReferenceValue = l;
            }
        }
        so.ApplyModifiedProperties();
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
