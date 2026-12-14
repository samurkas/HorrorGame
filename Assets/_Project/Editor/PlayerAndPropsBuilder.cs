using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Editor-only tool: builds props, lights, the player rig and the HUD in the open scene.
/// Run "Zemheri / Build / House Blockout" first. Menu: Zemheri / Build / Player, Props and HUD.
/// </summary>
public static partial class PlayerAndPropsBuilder
{
    public static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Player, Props and HUD")]
    public static void Build()
    {
        HouseScaler.Unflatten();
        foreach (string n in new[] { "Props", "Lights", "Player", "Main Camera", "HUD", "Global Volume" })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        // ---------- Player rig ----------
        GameObject camGo;
        PlayerInputReader input;
        PlayerInteractor interactor;
        BuildPlayerRig(out camGo, out input, out interactor);

        // ---------- HUD ----------
        NoteReaderUI reader = BuildHud(input, interactor);

        // ---------- Props + Decor ----------
        BuildProps(reader);

        // ---------- Ambient: dark, cold, no sun ----------
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.23f, 0.27f, 0.38f);   // dim moonlit gloom, not pitch black
        RenderSettings.skybox = null;
        foreach (Light l in Object.FindObjectsByType<Light>())
            if (l.type == LightType.Directional) Object.DestroyImmediate(l.gameObject);
        BuildAtmosphere(camGo);

        Phase2Builder.Build();
        Phase3Builder.Build();
        Phase4Builder.BuildPause();
        Phase5Builder.Build();
        HouseScaler.Flatten(true);

        // Build settings: this scene first
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/_Project/Scenes/House_Blockout.unity", true) };

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Player, props and HUD built; scene saved.");
    }

    private static void BuildPlayerRig(out GameObject camGo, out PlayerInputReader input, out PlayerInteractor interactor)
    {
        GameObject player = new GameObject("Player");
        player.transform.position = new Vector3(3f, 0.05f, 1.5f);
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.7f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.85f, 0f); cc.stepOffset = 0.3f; cc.skinWidth = 0.05f;
        input = player.AddComponent<PlayerInputReader>();
        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        PlayerLook look = player.AddComponent<PlayerLook>();
        interactor = player.AddComponent<PlayerInteractor>();
        Inventory inv = player.AddComponent<Inventory>();

        // Footsteps: 2D source on a child, driven by distance walked
        GameObject stepGo = new GameObject("Footsteps");
        stepGo.transform.SetParent(player.transform, false);
        AudioSource stepSrc = stepGo.AddComponent<AudioSource>();
        stepSrc.spatialBlend = 0f; stepSrc.playOnAwake = false;
        FootstepSystem steps = player.AddComponent<FootstepSystem>();
        P(steps, "_controller", fpc); P(steps, "_source", stepSrc);

        GameObject camRoot = new GameObject("CameraRoot");
        camRoot.transform.SetParent(player.transform, false);
        camRoot.transform.localPosition = new Vector3(0f, 1.55f, 0f);

        GameObject cmGo = new GameObject("CM_PlayerCamera");
        cmGo.transform.SetParent(camRoot.transform, false);
        CinemachineCamera cm = cmGo.AddComponent<CinemachineCamera>();
        LensSettings lens = cm.Lens;
        lens.FieldOfView = 70f; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 100f;
        cm.Lens = lens;

        Transform handsRoot;
        Transform lightMount;
        BuildHands(camRoot.transform, out handsRoot, out lightMount);
        GameObject flashGo = new GameObject("Flashlight");
        flashGo.transform.SetParent(lightMount, false);
        flashGo.transform.localPosition = Vector3.zero;
        flashGo.transform.localRotation = Quaternion.identity;
        Light spot = flashGo.AddComponent<Light>();
        spot.type = LightType.Spot; spot.range = 14f; spot.spotAngle = 60f; spot.innerSpotAngle = 28f;
        spot.intensity = 12f; spot.color = new Color(1f, 0.93f, 0.8f); spot.shadows = LightShadows.Soft;
        Flashlight flash = flashGo.AddComponent<Flashlight>();

        camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f; cam.fieldOfView = 70f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>();
        camGo.transform.position = camRoot.transform.position;

        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Input/Zemheri_Input.inputactions");
        P(input, "_actions", actions);
        P(fpc, "_input", input); P(fpc, "_cameraRoot", camRoot.transform);
        P(look, "_input", input); P(look, "_cameraRoot", camRoot.transform);
        P(interactor, "_input", input); P(interactor, "_cameraRoot", camRoot.transform); P(interactor, "_inventory", inv);
        P(flash, "_input", input); P(flash, "_light", spot); P(flash, "_baseIntensity", 20f);
        P(fpc, "_standHeight", 1.7f); P(fpc, "_eyeOffsetFromTop", 0.15f); P(fpc, "_crouchHeight", 1.05f);
        HandsRig hands = player.AddComponent<HandsRig>();
        P(hands, "_controller", fpc); P(hands, "_input", input); P(hands, "_hands", handsRoot); P(hands, "_flashlight", flash);
    }

    private static NoteReaderUI BuildHud(PlayerInputReader input, PlayerInteractor interactor)
    {
        GameObject hud = new GameObject("HUD", typeof(RectTransform));
        Canvas canvas = hud.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = hud.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        hud.AddComponent<GraphicRaycaster>();

        GameObject dot = new GameObject("Crosshair", typeof(RectTransform));
        dot.transform.SetParent(hud.transform, false);
        Image dotImg = dot.AddComponent<Image>();
        dotImg.color = new Color(1f, 1f, 1f, 0.55f); dotImg.raycastTarget = false;
        SetRect(dot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));

        TextMeshProUGUI prompt = MakeText(hud.transform, "PromptText", "", 28f, TextAlignmentOptions.Center, new Vector2(0f, -60f), new Vector2(700f, 50f));
        prompt.color = new Color(1f, 1f, 1f, 0.85f);

        GameObject panel = new GameObject("NotePanel", typeof(RectTransform));
        panel.transform.SetParent(hud.transform, false);
        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.88f);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        TextMeshProUGUI title = MakeText(panel.transform, "Title", "", 52f, TextAlignmentOptions.Center, new Vector2(0f, 330f), new Vector2(1300f, 90f));
        TextMeshProUGUI body = MakeText(panel.transform, "Body", "", 32f, TextAlignmentOptions.TopLeft, new Vector2(0f, -10f), new Vector2(1200f, 600f));
        TextMeshProUGUI closeHint = MakeText(panel.transform, "CloseHint", "", 26f, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(600f, 50f));
        closeHint.color = new Color(1f, 1f, 1f, 0.5f);
        panel.SetActive(false);

        InteractionPromptUI promptUi = hud.AddComponent<InteractionPromptUI>();
        P(promptUi, "_interactor", interactor); P(promptUi, "_label", prompt);
        NoteReaderUI reader = hud.AddComponent<NoteReaderUI>();
        P(reader, "_input", input); P(reader, "_panel", panel); P(reader, "_title", title); P(reader, "_body", body); P(reader, "_closeHint", closeHint);
        return reader;
    }

    public static void SetRect(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    public static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Vector2 pos, Vector2 rect)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align; t.raycastTarget = false;
        SetRect(go, new Vector2(0.5f, 0.5f), pos, rect);
        return t;
    }
}
