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
        P(stove, "_light", GameObject.Find("Ocak_Light").GetComponent<Light>());
        P(stove, "_crackle", crackle);

        Transform props = GameObject.Find("Props").transform;
        Vector3[] woodSpots =
        {
            new Vector3(0.4f, 0.46f, 1.2f), new Vector3(11.4f, 0.1f, 4.5f)   // the rest of the firewood lies in the yard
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
        TextMeshProUGUI subtitle = MakeHudText(hud.transform, "Subtitle", 30f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(1500f, 110f));
        subtitle.color = new Color(1f, 1f, 1f, 0.92f);
        Image fade = MakeFullImage(hud.transform, "Fade", new Color(0f, 0f, 0f, 1f));
        TextMeshProUGUI cardTitle = MakeHudText(hud.transform, "CardTitle", 64f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1500f, 120f));
        TextMeshProUGUI cardBody = MakeHudText(hud.transform, "CardBody", 32f, TextAlignmentOptions.Top, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1300f, 300f));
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
                lights.GetArrayElementAtIndex(k).objectReferenceValue = GameObject.Find(kv.Value[k]).GetComponent<Light>();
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
