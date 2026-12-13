using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Editor-only tool: builds props, lights, the player rig and the HUD in the open scene.
/// Run "Zemheri / Build / House Blockout" first. Menu: Zemheri / Build / Player, Props and HUD.
/// </summary>
public static class PlayerAndPropsBuilder
{
    public static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Player, Props and HUD")]
    public static void Build()
    {
        foreach (string n in new[] { "Props", "Lights", "Player", "Main Camera", "HUD", "Global Volume" })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        Material furn = HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
        Material stoveM = HouseBlockoutBuilder.LoadMat("Blockout_Stove");
        Material paperM = HouseBlockoutBuilder.LoadMat("Blockout_Paper");
        Material keyM = HouseBlockoutBuilder.LoadMat("Blockout_Key");
        Material combM = HouseBlockoutBuilder.LoadMat("Blockout_Comb");
        NoteData journal = AssetDatabase.LoadAssetAtPath<NoteData>("Assets/_Project/ScriptableObjects/Notes/Note_Journal_01.asset");
        NoteData torn = AssetDatabase.LoadAssetAtPath<NoteData>("Assets/_Project/ScriptableObjects/Notes/Note_TornPage_01.asset");
        ItemData key = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/ScriptableObjects/Items/Item_PantryKey.asset");
        ItemData comb = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/ScriptableObjects/Items/Item_WoolComb.asset");

        // ---------- Player rig ----------
        GameObject player = new GameObject("Player");
        player.transform.position = new Vector3(3f, 0.05f, 1.5f);
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.7f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.85f, 0f); cc.stepOffset = 0.3f; cc.skinWidth = 0.05f;
        PlayerInputReader input = player.AddComponent<PlayerInputReader>();
        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        PlayerLook look = player.AddComponent<PlayerLook>();
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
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

        GameObject camGo = new GameObject("Main Camera");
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
        P(flash, "_input", input); P(flash, "_light", spot); P(flash, "_baseIntensity", 12f);
        P(fpc, "_standHeight", 1.7f); P(fpc, "_eyeOffsetFromTop", 0.15f); P(fpc, "_crouchHeight", 1.05f);
        HandsRig hands = player.AddComponent<HandsRig>();
        P(hands, "_controller", fpc); P(hands, "_input", input); P(hands, "_hands", handsRoot); P(hands, "_flashlight", flash);

        // ---------- HUD ----------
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

        // ---------- Props ----------
        GameObject props = new GameObject("Props");

        // Stove (ocak) in the living room
        GameObject stove = HouseBlockoutBuilder.Box("Ocak_Stove", new Vector3(0.55f, 0.4f, 2.5f), new Vector3(0.8f, 0.8f, 1f), stoveM, props.transform);
        GameObject stoveLightGo = new GameObject("Ocak_Light");
        stoveLightGo.transform.SetParent(stove.transform, false);
        stoveLightGo.transform.position = new Vector3(1.4f, 1.2f, 2.5f);
        Light stoveLight = stoveLightGo.AddComponent<Light>();
        stoveLight.type = LightType.Point; stoveLight.color = new Color(1f, 0.55f, 0.2f);
        stoveLight.intensity = 2.5f; stoveLight.range = 8f; stoveLight.shadows = LightShadows.Soft;

        // Kitchen table + journal note
        HouseBlockoutBuilder.Box("Kitchen_Table", new Vector3(9f, 0.4f, 2f), new Vector3(1.6f, 0.8f, 0.9f), furn, props.transform);
        GameObject journalGo = HouseBlockoutBuilder.Box("Note_Journal", new Vector3(9f, 0.815f, 2f), new Vector3(0.3f, 0.02f, 0.2f), paperM, props.transform);
        NoteInteractable ni = journalGo.AddComponent<NoteInteractable>();
        P(ni, "_note", journal); P(ni, "_reader", reader);
        GameObject kitchenLight = new GameObject("Kitchen_Light");
        kitchenLight.transform.SetParent(props.transform, false);
        kitchenLight.transform.position = new Vector3(9f, 2.0f, 2f);
        Light kl = kitchenLight.AddComponent<Light>();
        kl.type = LightType.Point; kl.color = new Color(1f, 0.7f, 0.35f); kl.intensity = 2.5f; kl.range = 6f;

        // Kitchen cabinet with drawer (holds the pantry key)
        GameObject cab = new GameObject("Cabinet");
        cab.transform.SetParent(props.transform, false);
        cab.transform.position = new Vector3(11.6f, 0f, 2.5f);
        HouseBlockoutBuilder.Box("Bottom", new Vector3(0f, 0.025f, 0f), new Vector3(0.5f, 0.05f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("Top", new Vector3(0f, 0.875f, 0f), new Vector3(0.5f, 0.05f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("Back", new Vector3(0.23f, 0.45f, 0f), new Vector3(0.04f, 0.8f, 1.2f), furn, cab.transform);
        HouseBlockoutBuilder.Box("SideL", new Vector3(0f, 0.45f, -0.58f), new Vector3(0.5f, 0.8f, 0.04f), furn, cab.transform);
        HouseBlockoutBuilder.Box("SideR", new Vector3(0f, 0.45f, 0.58f), new Vector3(0.5f, 0.8f, 0.04f), furn, cab.transform);
        GameObject drawer = new GameObject("Drawer");
        drawer.transform.SetParent(cab.transform, false);
        HouseBlockoutBuilder.Box("Front", new Vector3(-0.235f, 0.68f, 0f), new Vector3(0.03f, 0.25f, 1.12f), furn, drawer.transform);
        HouseBlockoutBuilder.Box("Tray", new Vector3(-0.04f, 0.57f, 0f), new Vector3(0.4f, 0.03f, 1.1f), furn, drawer.transform);
        Drawer dr = drawer.AddComponent<Drawer>();
        P(dr, "_openOffset", new Vector3(-0.45f, 0f, 0f));
        GameObject keyGo = HouseBlockoutBuilder.Box("Pickup_PantryKey", new Vector3(-0.05f, 0.605f, 0f), new Vector3(0.14f, 0.02f, 0.05f), keyM, drawer.transform);
        PickupItem keyPick = keyGo.AddComponent<PickupItem>();
        P(keyPick, "_item", key);

        // Bedroom: bed + wardrobe
        HouseBlockoutBuilder.Box("Bed_Bedroom", new Vector3(1.2f, 0.25f, 10f), new Vector3(1f, 0.5f, 2f), furn, props.transform);
        HouseBlockoutBuilder.Box("Wardrobe", new Vector3(4.6f, 1f, 9f), new Vector3(0.6f, 2f, 1.2f), furn, props.transform);

        // Pantry: shelves + comb
        HouseBlockoutBuilder.Box("Shelf_Low", new Vector3(8.2f, 0.8f, 9f), new Vector3(0.5f, 0.06f, 2.6f), furn, props.transform);
        HouseBlockoutBuilder.Box("Shelf_High", new Vector3(8.2f, 1.4f, 9f), new Vector3(0.5f, 0.06f, 2.6f), furn, props.transform);
        GameObject combGo = HouseBlockoutBuilder.Box("Pickup_WoolComb", new Vector3(8.2f, 0.85f, 9.3f), new Vector3(0.25f, 0.03f, 0.08f), combM, props.transform);
        PickupItem combPick = combGo.AddComponent<PickupItem>();
        P(combPick, "_item", comb);

        // Grandfather's room: bed + chest with lid (holds a torn page)
        HouseBlockoutBuilder.Box("Bed_Grandfather", new Vector3(11.2f, 0.25f, 9.3f), new Vector3(1f, 0.5f, 2f), furn, props.transform);
        GameObject chest = new GameObject("Chest");
        chest.transform.SetParent(props.transform, false);
        chest.transform.position = new Vector3(10f, 0f, 10.6f);
        HouseBlockoutBuilder.Box("Bottom", new Vector3(0f, 0.025f, 0f), new Vector3(0.9f, 0.05f, 0.5f), furn, chest.transform);
        HouseBlockoutBuilder.Box("Front", new Vector3(0f, 0.2f, -0.23f), new Vector3(0.9f, 0.4f, 0.04f), furn, chest.transform);
        HouseBlockoutBuilder.Box("Back", new Vector3(0f, 0.2f, 0.23f), new Vector3(0.9f, 0.4f, 0.04f), furn, chest.transform);
        HouseBlockoutBuilder.Box("SideL", new Vector3(-0.43f, 0.2f, 0f), new Vector3(0.04f, 0.4f, 0.5f), furn, chest.transform);
        HouseBlockoutBuilder.Box("SideR", new Vector3(0.43f, 0.2f, 0f), new Vector3(0.04f, 0.4f, 0.5f), furn, chest.transform);
        GameObject tornGo = HouseBlockoutBuilder.Box("Note_TornPage", new Vector3(0f, 0.07f, 0f), new Vector3(0.3f, 0.01f, 0.2f), paperM, chest.transform);
        NoteInteractable tni = tornGo.AddComponent<NoteInteractable>();
        P(tni, "_note", torn); P(tni, "_reader", reader);
        GameObject lid = new GameObject("Lid");
        lid.transform.SetParent(chest.transform, false);
        lid.transform.localPosition = new Vector3(0f, 0.4f, 0.25f);
        HouseBlockoutBuilder.Box("LidMesh", new Vector3(0f, 0.025f, -0.25f), new Vector3(0.9f, 0.05f, 0.5f), furn, lid.transform);
        Drawer lidComp = lid.AddComponent<Drawer>();
        P(lidComp, "_rotate", true);
        P(lidComp, "_openEuler", new Vector3(100f, 0f, 0f));

        BuildDecor(props.transform);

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

        // Build settings: this scene first
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/_Project/Scenes/House_Blockout.unity", true) };

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Player, props and HUD built; scene saved.");
    }

    // ---------- Hands ----------

    public static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(g.GetComponent<Collider>());   // hands must never block rays or movement
        return g;
    }

    public static void BuildHands(Transform camRoot, out Transform handsRoot, out Transform lightMount)
    {
        Material skin = HouseBlockoutBuilder.Mat("Hands_Skin", new Color(0.72f, 0.52f, 0.43f), 0.25f);
        Material sleeve = HouseBlockoutBuilder.Mat("Hands_Sleeve", new Color(0.11f, 0.13f, 0.17f), 0.08f);
        Material metal = HouseBlockoutBuilder.Mat("Hands_Flashlight", new Color(0.13f, 0.13f, 0.14f), 0.55f);
        Material lens = HouseBlockoutBuilder.Mat("Hands_FlashlightLens", new Color(0.9f, 0.88f, 0.75f), 0.9f);
        lens.EnableKeyword("_EMISSION");
        lens.SetColor("_EmissionColor", new Color(0.6f, 0.55f, 0.4f));

        GameObject root = new GameObject("Hands");
        root.transform.SetParent(camRoot, false);
        handsRoot = root.transform;

        // Right hand: holds the flashlight, pointing forward.
        GameObject r = new GameObject("Hand_R");
        r.transform.SetParent(root.transform, false);
        r.transform.localPosition = new Vector3(0.2f, -0.2f, 0.45f);
        r.transform.localEulerAngles = new Vector3(-6f, -8f, 0f);
        BuildArm(r.transform, skin, sleeve, true);
        Part(PrimitiveType.Cylinder, "FlashlightBody", r.transform, new Vector3(0f, 0f, 0.07f), new Vector3(90f, 0f, 0f), new Vector3(0.052f, 0.09f, 0.052f), metal);
        Part(PrimitiveType.Cylinder, "FlashlightHead", r.transform, new Vector3(0f, 0f, 0.175f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.015f, 0.07f), metal);
        Part(PrimitiveType.Cylinder, "FlashlightLens", r.transform, new Vector3(0f, 0f, 0.192f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.002f, 0.06f), lens);
        PointLight("HandFill", root.transform, camRoot.position + new Vector3(0f, -0.05f, 0.1f), new Color(1f, 0.8f, 0.6f), 0.35f, 1.3f, LightShadows.None);
        GameObject mount = new GameObject("LightMount");
        mount.transform.SetParent(r.transform, false);
        mount.transform.localPosition = new Vector3(0f, 0f, 0.2f);
        lightMount = mount.transform;

        // Left hand: relaxed, slightly cupped.
        GameObject l = new GameObject("Hand_L");
        l.transform.SetParent(root.transform, false);
        l.transform.localPosition = new Vector3(-0.2f, -0.21f, 0.43f);
        l.transform.localEulerAngles = new Vector3(-10f, 12f, 0f);
        BuildArm(l.transform, skin, sleeve, false);
    }

    public static void BuildArm(Transform hand, Material skin, Material sleeve, bool gripping)
    {
        // Forearm + sleeve extend back toward the camera.
        Part(PrimitiveType.Capsule, "Forearm", hand, new Vector3(0f, -0.01f, -0.2f), new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.16f, 0.07f), skin);
        Part(PrimitiveType.Cylinder, "Sleeve", hand, new Vector3(0f, -0.012f, -0.27f), new Vector3(90f, 0f, 0f), new Vector3(0.095f, 0.11f, 0.095f), sleeve);
        Part(PrimitiveType.Cube, "Palm", hand, new Vector3(0f, 0f, -0.02f), Vector3.zero, new Vector3(0.085f, 0.035f, 0.1f), skin);
        float spread = gripping ? 0.024f : 0.026f;
        for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * spread;
            if (gripping)
            {
                // Fingers curl around the flashlight body.
                Part(PrimitiveType.Cube, "Finger" + i, hand, new Vector3(x * 1.3f, 0.026f, 0.055f), new Vector3(-10f, 0f, 0f), new Vector3(0.02f, 0.02f, 0.075f), skin);
                Part(PrimitiveType.Cube, "FingerTip" + i, hand, new Vector3(x * 1.6f, 0.005f, 0.085f), new Vector3(60f, 0f, 0f), new Vector3(0.019f, 0.019f, 0.04f), skin);
            }
            else
            {
                Part(PrimitiveType.Cube, "Finger" + i, hand, new Vector3(x, -0.004f, 0.07f), new Vector3(8f + i * 2f, 0f, 0f), new Vector3(0.02f, 0.018f, 0.08f), skin);
            }
        }
        Part(PrimitiveType.Cube, "Thumb", hand, new Vector3(gripping ? -0.05f : -0.052f, 0.012f, 0.02f), new Vector3(0f, gripping ? 25f : 35f, 0f), new Vector3(0.022f, 0.02f, 0.07f), skin);
    }

    // ---------- Decor ----------

    public static GameObject Cyl(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = Part(PrimitiveType.Cylinder, name, parent, pos, Vector3.zero, scale, mat);
        g.AddComponent<CapsuleCollider>().height = 2f;
        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        return g;
    }

    public static void PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range, LightShadows shadows)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = shadows;
    }

    // Window on an interior wall face: dark cold glass, frame, cross bars, sill and a faint cold light patch.
    public static void Window(Transform parent, Material door, Material glass, Vector3 center, bool wallAlongX, float inward)
    {
        float w = 1.0f, h = 1.1f, t = 0.06f;
        // inward: +1 / -1 direction the room lies in, perpendicular to the wall
        Vector3 n = wallAlongX ? new Vector3(0f, 0f, inward) : new Vector3(inward, 0f, 0f);
        Vector3 across = wallAlongX ? Vector3.right : Vector3.forward;
        Vector3 sz(float along, float up, float depth) => wallAlongX ? new Vector3(along, up, depth) : new Vector3(depth, up, along);

        Transform g = new GameObject("Window").transform;
        g.SetParent(parent, false);
        HouseBlockoutBuilder.Box("Glass", center + n * 0.01f, sz(w, h, 0.02f), glass, g).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("FrameTop", center + n * 0.03f + Vector3.up * (h * 0.5f), sz(w + 0.12f, t, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameBottom", center + n * 0.03f + Vector3.down * (h * 0.5f), sz(w + 0.12f, t, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameL", center + n * 0.03f - across * (w * 0.5f), sz(t, h, 0.08f), door, g);
        HouseBlockoutBuilder.Box("FrameR", center + n * 0.03f + across * (w * 0.5f), sz(t, h, 0.08f), door, g);
        HouseBlockoutBuilder.Box("BarV", center + n * 0.03f, sz(0.04f, h, 0.05f), door, g);
        HouseBlockoutBuilder.Box("BarH", center + n * 0.03f, sz(w, 0.04f, 0.05f), door, g);
        HouseBlockoutBuilder.Box("Sill", center + n * 0.08f + Vector3.down * (h * 0.5f + 0.04f), sz(w + 0.25f, 0.04f, 0.2f), door, g);
        PointLight("WindowGlow", g, center + n * 0.5f, new Color(0.35f, 0.5f, 0.9f), 0.7f, 3.5f, LightShadows.None);
    }

    public static void BuildDecor(Transform props)
    {
        Material furn = HouseBlockoutBuilder.LoadMat("Blockout_Furniture");
        Material door = HouseBlockoutBuilder.LoadMat("Blockout_Door");
        Material stoveM = HouseBlockoutBuilder.LoadMat("Blockout_Stove");
        Material glass = HouseBlockoutBuilder.Mat("Window_Glass", new Color(0.02f, 0.03f, 0.05f), 0.9f);
        glass.EnableKeyword("_EMISSION");
        glass.SetColor("_EmissionColor", new Color(0.05f, 0.09f, 0.17f));
        Material redRug = HouseBlockoutBuilder.Mat("Rug_Red", new Color(0.34f, 0.07f, 0.06f), 0.05f);
        Material creamRug = HouseBlockoutBuilder.Mat("Rug_Cream", new Color(0.55f, 0.46f, 0.32f), 0.05f);
        Material darkRug = HouseBlockoutBuilder.Mat("Rug_Dark", new Color(0.16f, 0.07f, 0.09f), 0.05f);
        Material cloth = HouseBlockoutBuilder.Mat("Cloth_Blue", new Color(0.16f, 0.2f, 0.3f), 0.05f);
        Material cloth2 = HouseBlockoutBuilder.Mat("Cloth_Wool", new Color(0.42f, 0.34f, 0.26f), 0.05f);
        Material sack = HouseBlockoutBuilder.Mat("Sack", new Color(0.45f, 0.38f, 0.26f), 0.03f);
        Material copper = HouseBlockoutBuilder.Mat("Copper", new Color(0.72f, 0.38f, 0.2f), 0.75f);
        copper.SetFloat("_Metallic", 0.85f);
        Material lampGlow = HouseBlockoutBuilder.Mat("Lamp_Glow", new Color(1f, 0.65f, 0.3f), 0.5f);
        lampGlow.EnableKeyword("_EMISSION");
        lampGlow.SetColor("_EmissionColor", new Color(2.2f, 1.1f, 0.4f));

        GameObject decor = new GameObject("Decor");
        decor.transform.SetParent(props, false);
        Transform d = decor.transform;

        // Ceiling beams
        float by = 2.49f;
        foreach (float z in new[] { 1.5f, 3.5f }) { HouseBlockoutBuilder.Box("Beam_L" + z, new Vector3(3f, by, z), new Vector3(5.8f, 0.22f, 0.18f), door, d); HouseBlockoutBuilder.Box("Beam_K" + z, new Vector3(9f, by, z), new Vector3(5.8f, 0.22f, 0.18f), door, d); }
        HouseBlockoutBuilder.Box("Beam_Corridor", new Vector3(6f, by, 6f), new Vector3(11.8f, 0.22f, 0.18f), door, d);
        foreach (float z in new[] { 8.5f, 10f }) { HouseBlockoutBuilder.Box("Beam_B" + z, new Vector3(2.5f, by, z), new Vector3(4.8f, 0.22f, 0.18f), door, d); HouseBlockoutBuilder.Box("Beam_G" + z, new Vector3(10.25f, by, z), new Vector3(3.3f, 0.22f, 0.18f), door, d); }
        HouseBlockoutBuilder.Box("Beam_P", new Vector3(6.75f, by, 9f), new Vector3(3.2f, 0.22f, 0.18f), door, d);

        // Windows (glass faces sit on the inner wall faces)
        Window(d, door, glass, new Vector3(1.3f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(4.8f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(9.0f, 1.5f, 0.1f), true, 1f);
        Window(d, door, glass, new Vector3(2.5f, 1.5f, 10.9f), true, -1f);
        Window(d, door, glass, new Vector3(10.25f, 1.5f, 10.9f), true, -1f);

        // Living room: kilim rug, sedir (bench), low tray table, stove pipe
        HouseBlockoutBuilder.Box("Rug_Outer", new Vector3(3f, 0.011f, 2.9f), new Vector3(2.8f, 0.02f, 1.9f), redRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Rug_Mid", new Vector3(3f, 0.013f, 2.9f), new Vector3(2.5f, 0.02f, 1.6f), creamRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Rug_Inner", new Vector3(3f, 0.015f, 2.9f), new Vector3(2.2f, 0.02f, 1.3f), darkRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Sedir_Base", new Vector3(3.2f, 0.225f, 4.6f), new Vector3(3.0f, 0.45f, 0.6f), furn, d);
        HouseBlockoutBuilder.Box("Sedir_Cushion", new Vector3(3.2f, 0.5f, 4.6f), new Vector3(2.9f, 0.1f, 0.55f), cloth, d);
        HouseBlockoutBuilder.Box("Sedir_Back", new Vector3(3.2f, 0.85f, 4.88f), new Vector3(3.0f, 0.6f, 0.08f), cloth2, d);
        Cyl("TrayTable", d, new Vector3(3f, 0.2f, 2.9f), new Vector3(0.7f, 0.1f, 0.7f), furn);
        Cyl("StovePipe", d, new Vector3(0.55f, 1.7f, 2.5f), new Vector3(0.14f, 0.9f, 0.14f), stoveM);
        HouseBlockoutBuilder.Box("WoodPile", new Vector3(0.4f, 0.2f, 1.2f), new Vector3(0.6f, 0.4f, 0.8f), furn, d);

        // Kitchen: counter, stools, shelf with copper pots
        HouseBlockoutBuilder.Box("Counter", new Vector3(11.0f, 0.45f, 0.45f), new Vector3(1.6f, 0.9f, 0.6f), furn, d);
        HouseBlockoutBuilder.Box("Stool_A", new Vector3(8.5f, 0.225f, 2.9f), new Vector3(0.35f, 0.45f, 0.35f), furn, d);
        HouseBlockoutBuilder.Box("Stool_B", new Vector3(9.5f, 0.225f, 1.1f), new Vector3(0.35f, 0.45f, 0.35f), furn, d);
        HouseBlockoutBuilder.Box("PotShelf", new Vector3(7.6f, 1.5f, 0.25f), new Vector3(1.6f, 0.04f, 0.25f), furn, d);
        for (int i = 0; i < 3; i++) Cyl("CopperPot" + i, d, new Vector3(7.1f + i * 0.5f, 1.58f, 0.25f), new Vector3(0.2f, 0.06f, 0.2f), copper);
        Cyl("BigPot", d, new Vector3(10.6f, 0.98f, 0.45f), new Vector3(0.4f, 0.08f, 0.4f), copper);

        // Bedroom: pillow, blanket, bedside table with oil lamp
        HouseBlockoutBuilder.Box("Pillow", new Vector3(1.2f, 0.56f, 10.7f), new Vector3(0.5f, 0.12f, 0.35f), cloth2, d);
        HouseBlockoutBuilder.Box("Blanket", new Vector3(1.2f, 0.54f, 9.6f), new Vector3(0.96f, 0.08f, 1.2f), cloth, d);
        HouseBlockoutBuilder.Box("Bedside", new Vector3(2.2f, 0.25f, 10.6f), new Vector3(0.5f, 0.5f, 0.5f), furn, d);
        Cyl("OilLamp_Base_B", d, new Vector3(2.2f, 0.53f, 10.6f), new Vector3(0.12f, 0.03f, 0.12f), stoveM);
        Cyl("OilLamp_Glass_B", d, new Vector3(2.2f, 0.62f, 10.6f), new Vector3(0.09f, 0.06f, 0.09f), lampGlow);
        PointLight("OilLamp_Light_B", d, new Vector3(2.2f, 0.9f, 10.5f), new Color(1f, 0.6f, 0.28f), 0.9f, 4.5f, LightShadows.None);
        HouseBlockoutBuilder.Box("Rug_Bedroom", new Vector3(2.8f, 0.011f, 9.4f), new Vector3(1.6f, 0.02f, 1.0f), creamRug, d).GetComponent<Collider>().enabled = false;

        // Pantry: sacks, crate, barrel
        HouseBlockoutBuilder.Box("Sack_A", new Vector3(6.0f, 0.25f, 10.3f), new Vector3(0.5f, 0.5f, 0.4f), sack, d);
        HouseBlockoutBuilder.Box("Sack_B", new Vector3(6.55f, 0.2f, 10.45f), new Vector3(0.45f, 0.4f, 0.35f), sack, d);
        HouseBlockoutBuilder.Box("Crate", new Vector3(5.9f, 0.2f, 9.4f), new Vector3(0.5f, 0.4f, 0.5f), furn, d);
        Cyl("Barrel", d, new Vector3(6.3f, 0.4f, 7.7f), new Vector3(0.55f, 0.4f, 0.55f), furn);

        // Grandfather's room: table + gas lamp, chair, pillow
        HouseBlockoutBuilder.Box("GF_Table", new Vector3(9.3f, 0.4f, 8.0f), new Vector3(0.9f, 0.8f, 0.6f), furn, d);
        Cyl("GasLamp_Base", d, new Vector3(9.3f, 0.83f, 8.0f), new Vector3(0.12f, 0.03f, 0.12f), stoveM);
        Cyl("GasLamp_Glass", d, new Vector3(9.3f, 0.93f, 8.0f), new Vector3(0.1f, 0.08f, 0.1f), lampGlow);
        PointLight("GasLamp_Light", d, new Vector3(9.3f, 1.25f, 8.1f), new Color(1f, 0.62f, 0.3f), 1.0f, 5f, LightShadows.None);
        HouseBlockoutBuilder.Box("GF_Chair", new Vector3(9.3f, 0.225f, 8.7f), new Vector3(0.4f, 0.45f, 0.4f), furn, d);
        HouseBlockoutBuilder.Box("GF_Pillow", new Vector3(11.2f, 0.56f, 10.2f), new Vector3(0.5f, 0.12f, 0.35f), cloth2, d);
        HouseBlockoutBuilder.Box("GF_Blanket", new Vector3(11.2f, 0.54f, 8.9f), new Vector3(0.96f, 0.08f, 1.2f), cloth, d);

        // Corridor runner
        HouseBlockoutBuilder.Box("Runner", new Vector3(6f, 0.011f, 6f), new Vector3(8f, 0.02f, 0.9f), darkRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Runner_Edge", new Vector3(6f, 0.013f, 6f), new Vector3(7.8f, 0.02f, 0.7f), creamRug, d).GetComponent<Collider>().enabled = false;
        HouseBlockoutBuilder.Box("Runner_Core", new Vector3(6f, 0.015f, 6f), new Vector3(7.6f, 0.02f, 0.5f), redRug, d).GetComponent<Collider>().enabled = false;

        // Real (Poly Haven, CC0) models replace the matching primitive stand-ins
        ModelDecorBuilder.Build(d);
    }

    // ---------- Atmosphere: fog + post-processing ----------

    public static void BuildAtmosphere(GameObject camGo)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.02f;
        RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.11f);

        string dir = "Assets/_Project/Settings";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Project", "Settings");
        string path = dir + "/Zemheri_PostFX.asset";
        AssetDatabase.DeleteAsset(path);
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        Vignette vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.38f); vig.smoothness.Override(0.5f);
        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.28f);
        ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
        ca.contrast.Override(12f); ca.saturation.Override(-10f); ca.colorFilter.Override(new Color(0.88f, 0.92f, 1f));
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.0f); bloom.intensity.Override(0.3f); bloom.scatter.Override(0.6f);
        ChromaticAberration chroma = profile.Add<ChromaticAberration>(true);
        chroma.intensity.Override(0.07f);
        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        foreach (VolumeComponent vc in profile.components) AssetDatabase.AddObjectToAsset(vc, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        GameObject volGo = new GameObject("Global Volume");
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;

        UniversalAdditionalCameraData data = camGo.GetComponent<UniversalAdditionalCameraData>();
        if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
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
