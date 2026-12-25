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
        foreach (string n in new[] { "Props", "Lights", "Player", "Main Camera", "HUD", "Global Volume", "Candles", "AtmosphereController" })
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

        // ---------- Ambient: bone-chilling pitch-dark winter night (deep true shadows inside & out) ----------
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.020f, 0.028f, 0.048f);
        RenderSettings.ambientEquatorColor = new Color(0.011f, 0.015f, 0.024f);
        RenderSettings.ambientGroundColor = new Color(0.004f, 0.005f, 0.009f);
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.reflectionIntensity = 0.26f;

        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Sky_ZemheriNight.mat");
        if (skyMat != null)
        {
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 0.075f);
            if (skyMat.HasProperty("_Tint")) skyMat.SetColor("_Tint", new Color(0.36f, 0.46f, 0.68f, 1f));
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;
        }
        else
        {
            RenderSettings.skybox = null;
        }
        foreach (Light l in Object.FindObjectsByType<Light>())
            if (l.type == LightType.Directional) Object.DestroyImmediate(l.gameObject);

        GameObject moonGo = new GameObject("MoonLight");
        moonGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
        Light moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.36f, 0.48f, 0.76f);
        moon.intensity = 0.085f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.88f;
        RenderSettings.sun = moon;

        BuildAtmosphere(camGo);

        Phase2Builder.Build();
        Phase3Builder.Build();
        Phase4Builder.BuildPause();
        Phase5Builder.Build();
        WireInventoryCatalog();
        EnforceHudSiblingOrder();
        HouseScaler.Flatten(true);

        // Build settings: keep MainMenu=0 and House_Blockout=1
        AudioFixBuilder.RegisterScenes();

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Player, props and HUD built; scene saved.");
    }

    private static void WireInventoryCatalog()
    {
        Inventory inv = Object.FindAnyObjectByType<Inventory>();
        if (inv == null) return;
        string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/_Project/ScriptableObjects/Items" });
        SerializedObject so = new SerializedObject(inv);
        SerializedProperty cat = so.FindProperty("_catalog");
        if (cat == null) return;
        cat.arraySize = guids.Length;
        for (int i = 0; i < guids.Length; i++)
            cat.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guids[i]));
        so.ApplyModifiedProperties();
    }

    public static void EnforceHudSiblingOrder()
    {
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;
        // Modals sit BELOW SubtitleBg/Subtitle (so wrong-code / missing-piece feedback is visible)
        // and BELOW Fade/CardTitle/CardBody (so death/ending screens always cover open modals).
        string[] order =
        {
            "Frost", "BloodOverlay", "Crosshair", "PromptText", "ObjectiveHud", "HealthBar", "InventoryHudStrip", "PhonePanel", "HideSpotHud",
            "NotePanel", "CaseJournal", "CodeLockUI", "ClockDialPanel", "PhotoBoardPanel", "Interrogation",
            "SubtitleBg", "Subtitle",
            "Fade", "CardTitle", "CardBody", "IntroSkipHint",
            "PauseMenu", "TouchControlsOverlay"
        };
        int idx = 0;
        for (int i = 0; i < order.Length; i++)
        {
            Transform t = hud.transform.Find(order[i]);
            if (t != null) t.SetSiblingIndex(idx++);
        }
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
        P(player.AddComponent<ResumePoint>(), "_input", input);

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
        Renderer lensRenderer;
        GameObject beamObject;
        BuildHands(camRoot.transform, out handsRoot, out lightMount, out lensRenderer, out beamObject);
        GameObject flashGo = new GameObject("Flashlight");
        flashGo.transform.SetParent(lightMount, false);
        flashGo.transform.localPosition = Vector3.zero;
        flashGo.transform.localRotation = Quaternion.identity;
        Light spot = flashGo.AddComponent<Light>();
        spot.type = LightType.Spot; spot.range = 22f; spot.spotAngle = 56f; spot.innerSpotAngle = 24f;
        spot.intensity = 22f; spot.color = new Color(1f, 0.92f, 0.76f);
        spot.shadows = LightShadows.Soft;
        spot.shadowBias = 0.04f;
        spot.shadowNormalBias = 0.25f;
        var flashUrp = flashGo.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>()
            ?? flashGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        P(flashUrp, "m_AdditionalLightsShadowResolutionTier", 1); // Medium (512px) in URP atlas
        Texture cookie = AssetDatabase.LoadAssetAtPath<Texture>("Assets/_Project/Textures/Flashlight_Cookie.png");
        if (cookie != null) spot.cookie = cookie;
        Flashlight flash = flashGo.AddComponent<Flashlight>();

        camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.010f, 0.013f, 0.022f);
        cam.nearClipPlane = 0.04f; cam.fieldOfView = 70f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<CinemachineBrain>();
        camGo.transform.position = camRoot.transform.position;

        InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/_Project/Input/Zemheri_Input.inputactions");
        P(input, "_actions", actions);
        P(fpc, "_input", input); P(fpc, "_cameraRoot", camRoot.transform);
        P(look, "_input", input); P(look, "_cameraRoot", camRoot.transform);
        P(interactor, "_input", input); P(interactor, "_cameraRoot", camRoot.transform); P(interactor, "_inventory", inv);
        P(flash, "_input", input); P(flash, "_light", spot); P(flash, "_baseIntensity", 22f);
        if (lensRenderer != null) P(flash, "_lensRenderer", lensRenderer);
        if (beamObject != null) P(flash, "_beamObject", beamObject);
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
        TMPro.TMP_FontAsset serif = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/Zemheri_Cormorant_SDF.asset");
        if (serif != null) title.font = serif;
        TextMeshProUGUI body = MakeText(panel.transform, "Body", "", 32f, TextAlignmentOptions.TopLeft, new Vector2(0f, -10f), new Vector2(1200f, 600f));
        TextMeshProUGUI closeHint = MakeText(panel.transform, "CloseHint", "", 26f, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(600f, 50f));
        closeHint.color = new Color(1f, 1f, 1f, 0.5f);
        panel.SetActive(false);

        InteractionPromptUI promptUi = hud.AddComponent<InteractionPromptUI>();
        P(promptUi, "_interactor", interactor); P(promptUi, "_label", prompt);
        P(promptUi, "_crosshair", dot.GetComponent<RectTransform>()); P(promptUi, "_crosshairImage", dotImg);
        NoteReaderUI reader = hud.AddComponent<NoteReaderUI>();
        P(reader, "_input", input); P(reader, "_panel", panel); P(reader, "_title", title); P(reader, "_body", body); P(reader, "_closeHint", closeHint);
        P(reader, "_styles", NoteStyleBuilder.Build());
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
