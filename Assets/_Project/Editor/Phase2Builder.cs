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
public static class Phase2Builder
{
    private const string SoDir = "Assets/_Project/ScriptableObjects/";

    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);
    private static T Get<T>(string objectName) where T : Component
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
        ItemData wood = HouseBlockoutBuilder.MakeItem("Item_Wood", "Firewood", "A split log. Dry enough to burn.");
        Material woodM = HouseBlockoutBuilder.Mat("Wood_Log", new Color(0.3f, 0.2f, 0.12f), 0.1f);
        GameObject stoveGo = GameObject.Find("Ocak_Stove");
        Stove stove = stoveGo.AddComponent<Stove>();
        AudioSource crackle = stoveGo.AddComponent<AudioSource>();
        crackle.playOnAwake = false;
        P(stove, "_woodItem", wood);
        P(stove, "_light", GameObject.Find("Ocak_Light").GetComponent<Light>());
        P(stove, "_crackle", crackle);

        Transform props = GameObject.Find("Props").transform;
        Vector3[] woodSpots =
        {
            new Vector3(0.4f, 0.46f, 1.2f), new Vector3(11.4f, 0.1f, 4.5f), new Vector3(1.0f, 0.1f, 6.3f),
            new Vector3(7.2f, 0.1f, 10.5f), new Vector3(4.0f, 0.1f, 10.7f), new Vector3(5.5f, 0.1f, 3.5f)
        };
        for (int i = 0; i < woodSpots.Length; i++)
        {
            GameObject log = HouseBlockoutBuilder.Box("Pickup_Wood_" + i, woodSpots[i], new Vector3(0.45f, 0.12f, 0.12f), woodM, props);
            log.transform.localEulerAngles = new Vector3(0f, 25f * i, 0f);
            P(log.AddComponent<PickupItem>(), "_item", wood);
            P(log.GetComponent<PickupItem>(), "_promptPrefix", "Take");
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
        AudioSource wind = ambient.AddComponent<AudioSource>();
        AmbientAudio amb = ambient.AddComponent<AmbientAudio>();

        // ---------- HUD additions ----------
        GameObject hud = GameObject.Find("HUD");
        Image frost = MakeFullImage(hud.transform, "Frost", new Color(0.75f, 0.88f, 1f, 0f));
        frost.transform.SetAsFirstSibling();
        TextMeshProUGUI subtitle = MakeHudText(hud.transform, "Subtitle", 30f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1500f, 110f));
        subtitle.color = new Color(1f, 1f, 1f, 0.92f);
        Image fade = MakeFullImage(hud.transform, "Fade", new Color(0f, 0f, 0f, 1f));
        TextMeshProUGUI cardTitle = MakeHudText(hud.transform, "CardTitle", 64f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1500f, 120f));
        TextMeshProUGUI cardBody = MakeHudText(hud.transform, "CardBody", 32f, TextAlignmentOptions.Top, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1300f, 300f));
        cardBody.color = new Color(1f, 1f, 1f, 0.8f);

        HudMessages messages = hud.AddComponent<HudMessages>();
        P(messages, "_subtitle", subtitle); P(messages, "_fade", fade); P(messages, "_cardTitle", cardTitle); P(messages, "_cardBody", cardBody);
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
        Anchor(anchors, "Ceiling_Living", new Vector3(3f, 2.4f, 2.5f));
        AudioSource frontSource = aFront.gameObject.AddComponent<AudioSource>();
        frontSource.spatialBlend = 1f; frontSource.minDistance = 1.5f; frontSource.maxDistance = 14f; frontSource.playOnAwake = false;
        AudioLowPassFilter muffle = aFront.gameObject.AddComponent<AudioLowPassFilter>();   // voice heard through a thick door
        muffle.cutoffFrequency = 2400f;

        ScareDirector director = horror.AddComponent<ScareDirector>();
        DoorVoiceSystem doorVoice = horror.AddComponent<DoorVoiceSystem>();
        EndingController ending = horror.AddComponent<EndingController>();
        NightManager nights = horror.AddComponent<NightManager>();

        SetIdList(director, "_anchors", "Target", new[] { "Door_Front", "Bedroom", "Pantry", "Grandfather", "Kitchen", "Ceiling_Living" },
            new Object[] { aFront, aBed, aPantry, aGrand, aKitchen, anchors.Find("Ceiling_Living") });
        SetIdList(director, "_doors", "Door", new[] { "Door_Front", "Door_Bedroom", "Door_Pantry", "Door_Grandfather" },
            new Object[] { Get<Door>("Door_Front"), Get<Door>("Door_Bedroom"), Get<Door>("Door_Pantry"), Get<Door>("Door_Grandfather") });
        SetLightGroups(director, new Dictionary<string, string[]>
        {
            { "Kitchen", new[] { "Kitchen_Light" } },
            { "Bedroom", new[] { "OilLamp_Light_B" } },
            { "Grandfather", new[] { "GasLamp_Light" } }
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
        BuildNightData(nights, director, stove, cold, amb, messages, input);

        // ---------- Snow outside the windows ----------
        BuildSnow(particleMat);

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[Zemheri] Phase 2 systems built.");
    }

    // ---------- Night / scare data ----------

    private static void BuildNightData(NightManager nights, ScareDirector director, Stove stove, ColdSystem cold, AmbientAudio amb, HudMessages hud, PlayerInputReader input)
    {
        // Door voice: the mother (voice clips are added after ElevenLabs generation; see Diyaloglar.md)
        DoorVoiceData mother = LoadOrCreate<DoorVoiceData>(SoDir + "Voices/DoorVoice_Mother_N01.asset");
        SerializedObject vo = new SerializedObject(mother);
        vo.FindProperty("_speaker").stringValue = "Mother";
        vo.FindProperty("_knockCount").intValue = 3;
        vo.FindProperty("_patienceSeconds").floatValue = 9f;
        SerializedProperty lines = vo.FindProperty("_lines");
        string[,] data =
        {
            { "N01_DOOR_MOTHER_01", "Deniz... open the door. It's me. I got stuck on the road.", "Deniz... aç kapıyı. Benim. Yolda kaldım." },
            { "N01_DOOR_MOTHER_02", "I'm freezing out here. Why won't you answer me?", "Burada donuyorum. Neden cevap vermiyorsun?" },
            { "N01_DOOR_MOTHER_03", "Deniz... Deniz... please.", "Deniz... Deniz... n'olur." }
        };
        lines.arraySize = data.GetLength(0);
        for (int i = 0; i < data.GetLength(0); i++)
        {
            SerializedProperty l = lines.GetArrayElementAtIndex(i);
            l.FindPropertyRelative("Id").stringValue = data[i, 0];
            l.FindPropertyRelative("TextEn").stringValue = data[i, 1];
            l.FindPropertyRelative("TextTr").stringValue = data[i, 2];
            l.FindPropertyRelative("FallbackSeconds").floatValue = 3.6f;
            l.FindPropertyRelative("PauseAfter").floatValue = 2.2f;
            AudioClip trClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Voice/tr/" + data[i, 0] + ".mp3");
            l.FindPropertyRelative("Clip").objectReferenceValue = trClip;
        }
        vo.FindProperty("_fearOnAnswer").floatValue = 0.65f;
        vo.FindProperty("_fearSeconds").floatValue = 40f;
        vo.FindProperty("_answeredSubtitle").stringValue = "You answered. It knows you are here.";
        vo.FindProperty("_endingTitle").stringValue = "The Door";
        vo.FindProperty("_endingBody").stringValue = "You opened the door to a voice you loved.\nThe winter let itself in.";
        vo.FindProperty("_resolvedSubtitle").stringValue = "The voice goes quiet. Footsteps fade into the snow.";
        vo.ApplyModifiedProperties();
        EditorUtility.SetDirty(mother);

        // Events
        ScareEventData creak = MakeScare("N01_CREAK_BEDROOM", ScareTrigger.NightTime, 75f, "", StoveCondition.Any, true, false,
            A(ScareActionType.PlaySound, 0f, "Bedroom", ProceduralSound.Creak, 0.8f));
        ScareEventData flicker = MakeScare("N01_FLICKER", ScareTrigger.NightTime, 150f, "", StoveCondition.Any, true, false,
            A(ScareActionType.FlickerFlashlight, 0f, "", ProceduralSound.None, 1f, 4f, 0.8f),
            A(ScareActionType.FlickerLights, 0.5f, "Kitchen", ProceduralSound.None, 1f, 3f));
        ScareEventData pantry = MakeScare("N01_PANTRY_SCRATCH", ScareTrigger.Zone, 0f, "Pantry", StoveCondition.Any, true, false,
            A(ScareActionType.PlaySound, 1.0f, "Pantry", ProceduralSound.Scratch, 0.9f),
            A(ScareActionType.Subtitle, 0.5f, "", ProceduralSound.None, 1f, 4f, 0.5f, "Something is dragging along the wall."));
        ScareEventData afterAnswer = MakeScare("N01_AFTER_ANSWER", ScareTrigger.Manual, 0f, "", StoveCondition.Any, true, true,
            A(ScareActionType.DoorSlam, 1.0f, "Door_Bedroom", ProceduralSound.Thump, 1f),
            A(ScareActionType.LightsOut, 0.4f, "Kitchen", ProceduralSound.None, 1f, 8f),
            A(ScareActionType.PlaySound, 0.8f, "Grandfather", ProceduralSound.Thump, 0.9f));
        ScareEventData doorMother = MakeScare("N01_DOOR_MOTHER", ScareTrigger.NightTime, 240f, "", StoveCondition.Any, true, false,
            A(ScareActionType.StartDoorVoice, 0f, "", ProceduralSound.None, 1f, 0f, 0f, "", mother));
        ScareEventData lateKnock = MakeScare("N01_LATE_KNOCK", ScareTrigger.NightTime, 330f, "", StoveCondition.Out, true, false,
            A(ScareActionType.Knock, 0f, "Door_Front", ProceduralSound.None, 1f, 0f, 5f),
            A(ScareActionType.Subtitle, 0.5f, "", ProceduralSound.None, 1f, 5f, 0.5f, "The stove is out. It knows."));
        SetObjectRef(mother, "_onAnswer", afterAnswer);

        NightData n1 = MakeNight("Night_01", 1, "Night 1", "After the funeral", "You made it to the morning.\nThe snow keeps falling.", 420f, 0.3f, 0.85f, 1f, 1f, 1,
            new Object[] { creak, flicker, pantry, doorMother, lateKnock });
        NightData n3 = MakeNight("Night_03", 3, "Night 3", "The comb", "(Placeholder night: content arrives in Phase 3.)", 300f, 0.5f, 0.9f, 1.1f, 1.1f, 1, new Object[0]);
        NightData n7 = MakeNight("Night_07", 7, "Night 7", "Kuymak", "(Placeholder night: content arrives in Phase 3.)", 300f, 0.6f, 1f, 1.2f, 1.2f, 2, new Object[0]);
        NightData n11 = MakeNight("Night_11", 11, "Night 11", "Yusuf", "(Placeholder night: content arrives in Phase 3.)", 300f, 0.7f, 1f, 1.3f, 1.3f, 2, new Object[0]);
        NightData n12 = MakeNight("Night_12", 12, "Night 12", "The questions", "(Placeholder night: content arrives in Phase 3.)", 300f, 0.9f, 1f, 1.3f, 1.4f, 2, new Object[0]);

        SerializedObject so = new SerializedObject(nights);
        SerializedProperty list = so.FindProperty("_nights");
        Object[] all = { n1, n3, n7, n11, n12 };
        list.arraySize = all.Length;
        for (int i = 0; i < all.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
        so.ApplyModifiedProperties();
        P(nights, "_director", director); P(nights, "_stove", stove); P(nights, "_cold", cold);
        P(nights, "_ambient", amb); P(nights, "_hud", hud); P(nights, "_input", input);

        AssetDatabase.SaveAssets();
    }

    private struct Act
    {
        public ScareActionType Type; public float Delay; public string Anchor; public ProceduralSound Placeholder;
        public float Volume, Duration, Intensity; public string Text; public DoorVoiceData Voice;
    }

    private static Act A(ScareActionType type, float delay, string anchor, ProceduralSound ph, float vol, float dur = 3f, float intensity = 0.5f, string text = "", DoorVoiceData voice = null)
    {
        return new Act { Type = type, Delay = delay, Anchor = anchor, Placeholder = ph, Volume = vol, Duration = dur, Intensity = intensity, Text = text, Voice = voice };
    }

    private static ScareEventData MakeScare(string id, ScareTrigger trigger, float time, string zone, StoveCondition cond, bool once, bool jump, params Act[] actions)
    {
        ScareEventData e = LoadOrCreate<ScareEventData>(SoDir + "Scares/Scare_" + id + ".asset");
        SerializedObject so = new SerializedObject(e);
        so.FindProperty("_id").stringValue = id;
        so.FindProperty("_trigger").enumValueIndex = (int)trigger;
        so.FindProperty("_triggerTime").floatValue = time;
        so.FindProperty("_zoneId").stringValue = zone;
        so.FindProperty("_stoveCondition").enumValueIndex = (int)cond;
        so.FindProperty("_once").boolValue = once;
        so.FindProperty("_isJumpScare").boolValue = jump;
        SerializedProperty arr = so.FindProperty("_actions");
        arr.arraySize = actions.Length;
        for (int i = 0; i < actions.Length; i++)
        {
            SerializedProperty p = arr.GetArrayElementAtIndex(i);
            p.FindPropertyRelative("Type").enumValueIndex = (int)actions[i].Type;
            p.FindPropertyRelative("Delay").floatValue = actions[i].Delay;
            p.FindPropertyRelative("AnchorId").stringValue = actions[i].Anchor;
            p.FindPropertyRelative("Placeholder").enumValueIndex = (int)actions[i].Placeholder;
            p.FindPropertyRelative("Volume").floatValue = actions[i].Volume;
            p.FindPropertyRelative("Duration").floatValue = actions[i].Duration;
            p.FindPropertyRelative("Intensity").floatValue = actions[i].Intensity;
            p.FindPropertyRelative("Text").stringValue = actions[i].Text;
            p.FindPropertyRelative("Voice").objectReferenceValue = actions[i].Voice;
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(e);
        return e;
    }

    private static NightData MakeNight(string file, int number, string title, string subtitle, string done, float duration, float stormStart, float stormEnd, float burn, float coldMul, int jumpBudget, Object[] events)
    {
        NightData n = LoadOrCreate<NightData>(SoDir + "Nights/" + file + ".asset");
        SerializedObject so = new SerializedObject(n);
        so.FindProperty("_nightNumber").intValue = number;
        so.FindProperty("_title").stringValue = title;
        so.FindProperty("_subtitle").stringValue = subtitle;
        so.FindProperty("_completedText").stringValue = done;
        so.FindProperty("_durationSeconds").floatValue = duration;
        so.FindProperty("_stormStart").floatValue = stormStart;
        so.FindProperty("_stormEnd").floatValue = stormEnd;
        so.FindProperty("_stoveBurnMultiplier").floatValue = burn;
        so.FindProperty("_coldMultiplier").floatValue = coldMul;
        so.FindProperty("_maxJumpScares").intValue = jumpBudget;
        SerializedProperty arr = so.FindProperty("_events");
        arr.arraySize = events.Length;
        for (int i = 0; i < events.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = events[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(n);
        return n;
    }

    private static void SetObjectRef(Object target, string prop, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(prop).objectReferenceValue = value;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(target);
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
        }
        return a;
    }

    // ---------- Scene helpers ----------

    private static Transform Anchor(Transform parent, string id, Vector3 pos)
    {
        GameObject g = new GameObject(id);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        return g.transform;
    }

    private static void SetIdList(Object target, string listProp, string objField, string[] ids, Object[] objects)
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

    private static void SetLightGroups(Object director, Dictionary<string, string[]> groups)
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
                lights.GetArrayElementAtIndex(k).objectReferenceValue = GameObject.Find(kv.Value[k]).GetComponent<Light>();
        }
        so.ApplyModifiedProperties();
    }

    private static Image MakeFullImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color; img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return img;
    }

    private static TextMeshProUGUI MakeHudText(Transform parent, string name, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 rect)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size; t.alignment = align; t.raycastTarget = false; t.text = string.Empty;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, anchor.y == 0f ? 0f : 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = rect;
        return t;
    }

    // ---------- Particles ----------

    private static Material MakeParticleMaterial()
    {
        string texPath = "Assets/_Project/Textures/SoftCircle.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
        {
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            t.Apply();
            System.IO.File.WriteAllBytes(texPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        string matPath = "Assets/_Project/Materials/Particle_Soft.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void ConfigureBreath(ParticleSystem ps, Material mat)
    {
        ParticleSystem.MainModule main = ps.main;
        main.loop = false; main.playOnAwake = false;
        main.startLifetime = 1.7f; main.startSpeed = 0.28f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startColor = new Color(0.85f, 0.92f, 1f, 0.28f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission; em.enabled = false;
        ParticleSystem.ShapeModule shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = 0.02f;
        shape.rotation = new Vector3(0f, 0f, 0f);
        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 3f)));
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime; col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void BuildSnow(Material mat)
    {
        GameObject root = new GameObject("SnowFX");
        Vector3[] spots =
        {
            new Vector3(1.3f, 1.5f, -0.8f), new Vector3(4.8f, 1.5f, -0.8f), new Vector3(9.0f, 1.5f, -0.8f),
            new Vector3(2.5f, 1.5f, 11.8f), new Vector3(10.25f, 1.5f, 11.8f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            GameObject g = new GameObject("Snow_" + i);
            g.transform.SetParent(root.transform, false);
            g.transform.position = spots[i];
            ParticleSystem ps = g.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 2.6f; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule em = ps.emission; em.rateOverTime = 70f;
            ParticleSystem.ShapeModule shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(2.4f, 2.4f, 1.4f);
            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.0f, -0.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            ParticleSystem.NoiseModule noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.8f;
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
