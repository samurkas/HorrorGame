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
public static class PlayerAndPropsBuilder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Player, Props and HUD")]
    public static void Build()
    {
        foreach (string n in new[] { "Props", "Lights", "Player", "Main Camera", "HUD" })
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
        cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.3f; cc.skinWidth = 0.05f;
        PlayerInputReader input = player.AddComponent<PlayerInputReader>();
        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        PlayerLook look = player.AddComponent<PlayerLook>();
        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        Inventory inv = player.AddComponent<Inventory>();

        GameObject camRoot = new GameObject("CameraRoot");
        camRoot.transform.SetParent(player.transform, false);
        camRoot.transform.localPosition = new Vector3(0f, 1.65f, 0f);

        GameObject cmGo = new GameObject("CM_PlayerCamera");
        cmGo.transform.SetParent(camRoot.transform, false);
        CinemachineCamera cm = cmGo.AddComponent<CinemachineCamera>();
        LensSettings lens = cm.Lens;
        lens.FieldOfView = 70f; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 100f;
        cm.Lens = lens;

        GameObject flashGo = new GameObject("Flashlight");
        flashGo.transform.SetParent(camRoot.transform, false);
        flashGo.transform.localPosition = new Vector3(0.15f, -0.1f, 0.1f);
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
        TextMeshProUGUI closeHint = MakeText(panel.transform, "CloseHint", "[E] Close", 26f, TextAlignmentOptions.Center, new Vector2(0f, -470f), new Vector2(600f, 50f));
        closeHint.color = new Color(1f, 1f, 1f, 0.5f);
        panel.SetActive(false);

        InteractionPromptUI promptUi = hud.AddComponent<InteractionPromptUI>();
        P(promptUi, "_interactor", interactor); P(promptUi, "_label", prompt);
        NoteReaderUI reader = hud.AddComponent<NoteReaderUI>();
        P(reader, "_input", input); P(reader, "_panel", panel); P(reader, "_title", title); P(reader, "_body", body);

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

        // ---------- Ambient: dark, cold, no sun ----------
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.03f, 0.04f, 0.06f);
        RenderSettings.skybox = null;
        foreach (Light l in Object.FindObjectsByType<Light>())
            if (l.type == LightType.Directional) Object.DestroyImmediate(l.gameObject);

        // Build settings: this scene first
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/_Project/Scenes/House_Blockout.unity", true) };

        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Player, props and HUD built; scene saved.");
    }

    private static void SetRect(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Vector2 pos, Vector2 rect)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align; t.raycastTarget = false;
        SetRect(go, new Vector2(0.5f, 0.5f), pos, rect);
        return t;
    }
}
