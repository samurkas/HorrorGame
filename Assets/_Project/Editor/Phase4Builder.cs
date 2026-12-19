using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Phase 4 UI: the pause menu (added to the game scene's HUD) and the MainMenu scene.
/// Menu: Zemheri / Build / Pause Menu (also runs inside "Player, Props and HUD") and Main Menu Scene.
/// </summary>
public static class Phase4Builder
{
    private const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/_Project/Scenes/House_Blockout.unity";

    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    // ---------- UI helpers ----------

    public static RectTransform Stretch(GameObject go)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static GameObject Panel(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Stretch(go);
        go.GetComponent<Image>().color = color;
        return go;
    }

    /// <summary>A localized label (LocText) anchored in the middle of its parent.</summary>
    public static TextMeshProUGUI Label(Transform parent, string name, string key, float size, TextAlignmentOptions align, Vector2 pos, Vector2 rect)
    {
        TextMeshProUGUI t = Phase2Builder.MakeHudText(parent, name, size, align, new Vector2(0.5f, 0.5f), pos, rect);
        t.color = new Color(0.92f, 0.9f, 0.86f, 1f);
        LocText lt = t.gameObject.AddComponent<LocText>();
        P(lt, "_key", key);
        t.text = key;   // placeholder until LocText refreshes at runtime
        return t;
    }

    private static Button MakeButton(Transform parent, string name, string key, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = new Color(0.11f, 0.10f, 0.10f, 0.88f);
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.37f, 0.30f, 0.22f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);
        GameObject accent = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        accent.transform.SetParent(go.transform, false);
        RectTransform art = accent.GetComponent<RectTransform>();
        art.anchorMin = new Vector2(0f, 0.15f); art.anchorMax = new Vector2(0f, 0.85f);
        art.pivot = new Vector2(0f, 0.5f); art.anchoredPosition = Vector2.zero; art.sizeDelta = new Vector2(3f, 0f);
        Image aimg = accent.GetComponent<Image>();
        aimg.color = new Color(0.784f, 0.482f, 0.227f, 0.85f);
        aimg.raycastTarget = false;
        Button b = go.GetComponent<Button>();
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 0.7f, 0.45f, 1f);
        cb.pressedColor = new Color(0.8f, 0.45f, 0.25f, 1f);
        cb.selectedColor = Color.white;
        b.colors = cb;
        TextMeshProUGUI t = Label(go.transform, "Label", key, 30f, TextAlignmentOptions.Center, Vector2.zero, size);
        t.enableAutoSizing = true; t.fontSizeMin = 18f; t.fontSizeMax = 30f;
        t.raycastTarget = false;
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredWidth = size.x; le.preferredHeight = size.y; le.minHeight = size.y * 0.85f;
        return b;
    }

    private static Slider MakeSlider(Transform parent, string name, Vector2 pos, float min, float max)
    {
        DefaultControls.Resources res = new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
        };
        GameObject go = DefaultControls.CreateSlider(res);
        go.name = name;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(420f, 28f);
        Slider s = go.GetComponent<Slider>();
        s.minValue = min; s.maxValue = max; s.value = 1f;
        Transform bgTr = go.transform.Find("Background");
        if (bgTr != null && bgTr.GetComponent<Image>() != null) bgTr.GetComponent<Image>().color = new Color(0.118f, 0.110f, 0.102f, 1f);
        if (s.fillRect != null && s.fillRect.GetComponent<Image>() != null) s.fillRect.GetComponent<Image>().color = new Color(0.784f, 0.482f, 0.227f, 1f);
        if (s.handleRect != null && s.handleRect.GetComponent<Image>() != null) s.handleRect.GetComponent<Image>().color = new Color(0.918f, 0.886f, 0.827f, 1f);
        return s;
    }

    /// <summary>Settings panel (inactive by default) with volume, sensitivity, language and back.</summary>
    private static SettingsPanel BuildSettings(Transform parent, PlayerInputReader input)
    {
        GameObject root = Panel(parent, "Settings", new Color(0.02f, 0.02f, 0.03f, 0.96f));
        Label(root.transform, "Title", "settings.title", 64f, TextAlignmentOptions.Center, new Vector2(0f, 330f), new Vector2(900f, 100f));
        Label(root.transform, "VolumeLabel", "settings.volume", 34f, TextAlignmentOptions.Right, new Vector2(-380f, 160f), new Vector2(420f, 50f));
        Slider vol = MakeSlider(root.transform, "VolumeSlider", new Vector2(190f, 160f), 0f, 1f);
        Label(root.transform, "SensLabel", "settings.sensitivity", 34f, TextAlignmentOptions.Right, new Vector2(-380f, 60f), new Vector2(420f, 50f));
        Slider sens = MakeSlider(root.transform, "SensitivitySlider", new Vector2(190f, 60f), 0.3f, 2f);
        Label(root.transform, "LangLabel", "settings.language", 34f, TextAlignmentOptions.Right, new Vector2(-380f, -40f), new Vector2(420f, 50f));
        Button lang = MakeButton(root.transform, "LanguageButton", "settings.language_name", new Vector2(190f, -40f), new Vector2(300f, 60f));
        Button back = MakeButton(root.transform, "Back", "ui.back", new Vector2(0f, -200f), new Vector2(300f, 70f));

        SettingsPanel sp = root.AddComponent<SettingsPanel>();
        P(sp, "_volume", vol); P(sp, "_sensitivity", sens); P(sp, "_language", lang);
        P(sp, "_languageLabel", lang.GetComponentInChildren<TextMeshProUGUI>());
        P(sp, "_back", back);
        if (input != null) P(sp, "_input", input);
        // The language button label is driven by SettingsPanel (current language name), not LocText
        Object.DestroyImmediate(lang.GetComponentInChildren<LocText>());
        root.SetActive(false);
        return sp;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    // ---------- Pause menu (game scene) ----------

    [MenuItem("Zemheri/Build/Pause Menu")]
    public static void BuildPause()
    {
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) { Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first."); return; }
        Transform old = hud.transform.Find("PauseMenu");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        EnsureEventSystem();

        GameObject root = new GameObject("PauseMenu", typeof(RectTransform));
        root.transform.SetParent(hud.transform, false);
        Stretch(root);
        GameObject panel = Panel(root.transform, "Panel", new Color(0f, 0f, 0f, 0.78f));
        GameObject buttons = new GameObject("Buttons", typeof(RectTransform));
        buttons.transform.SetParent(panel.transform, false);
        Stretch(buttons);
        Label(buttons.transform, "Title", "pause.title", 64f, TextAlignmentOptions.Center, new Vector2(0f, 235f), new Vector2(900f, 96f));

        GameObject group = new GameObject("ButtonGroup", typeof(RectTransform), typeof(VerticalLayoutGroup));
        group.transform.SetParent(buttons.transform, false);
        RectTransform grt = group.GetComponent<RectTransform>();
        grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
        grt.anchoredPosition = new Vector2(0f, -20f);
        grt.sizeDelta = new Vector2(440f, 280f);
        VerticalLayoutGroup vlg = group.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 18f; vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true; vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

        Button resume = MakeButton(group.transform, "Resume", "pause.resume", Vector2.zero, new Vector2(420f, 74f));
        Button settingsBtn = MakeButton(group.transform, "SettingsButton", "menu.settings", Vector2.zero, new Vector2(420f, 74f));
        Button menuBtn = MakeButton(group.transform, "MainMenuButton", "pause.menu", Vector2.zero, new Vector2(420f, 74f));

        PlayerInputReader input = GameObject.Find("Player").GetComponent<PlayerInputReader>();
        SettingsPanel settings = BuildSettings(panel.transform, input);

        PauseMenu pm = root.AddComponent<PauseMenu>();
        P(pm, "_input", input);
        P(pm, "_interrogation", Object.FindAnyObjectByType<InterrogationSystem>());
        P(pm, "_panel", panel); P(pm, "_buttons", buttons); P(pm, "_settings", settings);
        P(pm, "_resume", resume); P(pm, "_settingsButton", settingsBtn); P(pm, "_mainMenu", menuBtn);
        panel.SetActive(false);
        Debug.Log("[Zemheri] Pause menu built.");
    }

    // ---------- Main menu scene ----------

    [MenuItem("Zemheri/Build/Main Menu Scene")]
    public static void BuildMainMenu()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        Camera cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.015f, 0.02f, 0.03f);

        EnsureEventSystem();

        GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Translucent cold night vignette so the 3D snow & warm window behind MainMenuAtmosphere remain visible
        Panel(canvasGo.transform, "Backdrop", new Color(0.02f, 0.035f, 0.065f, 0.44f));
        Image glow = Panel(canvasGo.transform, "Glow", new Color(0.55f, 0.25f, 0.08f, 0.10f)).GetComponent<Image>();
        RectTransform grt = glow.GetComponent<RectTransform>();
        grt.anchorMin = new Vector2(0f, 0f); grt.anchorMax = new Vector2(1f, 0.28f);
        glow.raycastTarget = false;

        GameObject main = new GameObject("MainPanel", typeof(RectTransform));
        main.transform.SetParent(canvasGo.transform, false);
        Stretch(main);
        TextMeshProUGUI title = Label(main.transform, "Title", "menu.title", 122f, TextAlignmentOptions.Center, new Vector2(0f, 345f), new Vector2(1400f, 165f));
        title.characterSpacing = 18f;
        TextMeshProUGUI sub = Label(main.transform, "Subtitle", "menu.subtitle", 32f, TextAlignmentOptions.Center, new Vector2(0f, 245f), new Vector2(1200f, 54f));
        sub.color = new Color(0.7f, 0.78f, 0.95f, 0.80f);

        GameObject btnGroup = new GameObject("MenuButtons", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        btnGroup.transform.SetParent(main.transform, false);
        RectTransform bgrt = btnGroup.GetComponent<RectTransform>();
        bgrt.anchorMin = bgrt.anchorMax = new Vector2(0.5f, 0.5f);
        bgrt.anchoredPosition = new Vector2(0f, -88f);
        bgrt.sizeDelta = new Vector2(520f, 470f);
        VerticalLayoutGroup mvlg = btnGroup.GetComponent<VerticalLayoutGroup>();
        mvlg.spacing = 12f; mvlg.childAlignment = TextAnchor.MiddleCenter;
        mvlg.childControlWidth = true; mvlg.childControlHeight = true;
        mvlg.childForceExpandWidth = true; mvlg.childForceExpandHeight = false;
        ContentSizeFitter mcsf = btnGroup.GetComponent<ContentSizeFitter>();
        mcsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        mcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Button cont = MakeButton(btnGroup.transform, "Continue", "menu.continue", Vector2.zero, new Vector2(520f, 66f));
        Button newGame = MakeButton(btnGroup.transform, "NewGame", "menu.new_game", Vector2.zero, new Vector2(520f, 66f));
        Button archiveBtn = MakeButton(btnGroup.transform, "Archive", "menu.archive", Vector2.zero, new Vector2(520f, 66f));
        Button settingsBtn = MakeButton(btnGroup.transform, "Settings", "menu.settings", Vector2.zero, new Vector2(520f, 66f));
        Button creditsBtn = MakeButton(btnGroup.transform, "Credits", "menu.credits", Vector2.zero, new Vector2(520f, 66f));
        Button quit = MakeButton(btnGroup.transform, "Quit", "menu.quit", Vector2.zero, new Vector2(520f, 66f));
        TextMeshProUGUI confirm = Phase2Builder.MakeHudText(main.transform, "ConfirmHint", 25f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(1400f, 52f));
        confirm.color = new Color(1f, 0.6f, 0.4f, 0.95f);
        confirm.enableAutoSizing = true; confirm.fontSizeMin = 18f; confirm.fontSizeMax = 25f;

        SettingsPanel settings = BuildSettings(canvasGo.transform, null);

        // Framed scrollable CreditsPanel — ZERO overlap between Title, Body, and Back!
        GameObject credits = Panel(canvasGo.transform, "CreditsPanel", new Color(0.02f, 0.02f, 0.03f, 0.97f));
        TextMeshProUGUI cTitle = Label(credits.transform, "Title", "credits.title", 54f, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1000f, 80f));
        RectTransform ctrt = cTitle.rectTransform;
        ctrt.anchorMin = ctrt.anchorMax = new Vector2(0.5f, 1f);
        ctrt.pivot = new Vector2(0.5f, 1f);
        ctrt.anchoredPosition = new Vector2(0f, -44f);

        GameObject cScrollGo = new GameObject("CreditsScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        cScrollGo.transform.SetParent(credits.transform, false);
        RectTransform csrt = cScrollGo.GetComponent<RectTransform>();
        csrt.anchorMin = new Vector2(0.16f, 0.17f); csrt.anchorMax = new Vector2(0.84f, 0.83f);
        csrt.offsetMin = Vector2.zero; csrt.offsetMax = Vector2.zero;
        cScrollGo.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.06f, 0.72f);

        GameObject cContent = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        cContent.transform.SetParent(cScrollGo.transform, false);
        RectTransform ccrt = cContent.GetComponent<RectTransform>();
        ccrt.anchorMin = new Vector2(0f, 1f); ccrt.anchorMax = new Vector2(1f, 1f);
        ccrt.pivot = new Vector2(0.5f, 1f); ccrt.anchoredPosition = Vector2.zero; ccrt.sizeDelta = new Vector2(0f, 0f);
        VerticalLayoutGroup cvlg = cContent.GetComponent<VerticalLayoutGroup>();
        cvlg.padding = new RectOffset(40, 40, 28, 28);
        cvlg.childControlWidth = true; cvlg.childControlHeight = true;
        cvlg.childForceExpandWidth = true; cvlg.childForceExpandHeight = false;
        ContentSizeFitter ccsf = cContent.GetComponent<ContentSizeFitter>();
        ccsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI body = Label(cContent.transform, "Body", "credits.body", 28f, TextAlignmentOptions.Top, Vector2.zero, new Vector2(1100f, 600f));
        body.textWrappingMode = TextWrappingModes.Normal;
        ScrollRect csr = cScrollGo.GetComponent<ScrollRect>();
        csr.viewport = csrt; csr.content = ccrt; csr.horizontal = false; csr.vertical = true; csr.scrollSensitivity = 32f;

        Button creditsBack = MakeButton(credits.transform, "Back", "ui.back", Vector2.zero, new Vector2(300f, 68f));
        RectTransform cbrt = creditsBack.GetComponent<RectTransform>();
        cbrt.anchorMin = cbrt.anchorMax = new Vector2(0.5f, 0f);
        cbrt.pivot = new Vector2(0.5f, 0f);
        cbrt.anchoredPosition = new Vector2(0f, 44f);
        credits.SetActive(false);

        GameObject ctrl = new GameObject("MenuController");
        MainMenuController mc = ctrl.AddComponent<MainMenuController>();
        ctrl.AddComponent<ArchiveGalleryUI>();
        P(mc, "_mainPanel", main); P(mc, "_settings", settings); P(mc, "_creditsPanel", credits);
        P(mc, "_continue", cont); P(mc, "_continueLabel", cont.GetComponentInChildren<TextMeshProUGUI>());
        P(mc, "_newGame", newGame); P(mc, "_archiveButton", archiveBtn); P(mc, "_settingsButton", settingsBtn); P(mc, "_creditsButton", creditsBtn);
        P(mc, "_creditsBack", creditsBack); P(mc, "_quit", quit); P(mc, "_confirmHint", confirm);
        // Continue label is composed in code ("Continue - Night N"), so drop its LocText
        Object.DestroyImmediate(cont.GetComponentInChildren<LocText>());

        // Live 3D winter atmosphere with real storm wind loop & lurking window silhouette
        GameObject atmGo = new GameObject("MainMenuAtmosphere");
        MainMenuAtmosphere atm = atmGo.AddComponent<MainMenuAtmosphere>();
        AudioClip windClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/wind_loop.mp3");
        if (windClip != null) P(atm, "_windClipOverride", windClip);

        new GameObject("SteamService").AddComponent<SteamService>();

        System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        Debug.Log("[Zemheri] Main menu scene built; build settings: MainMenu=0, House_Blockout=1.");
    }
}
