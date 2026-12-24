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
        cb.selectedColor = new Color(1f, 0.8f, 0.6f, 1f);   // a pad or keyboard player has to see where they are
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
        // A click on the picture must not leave keyboard and gamepad without a selected item.
        InputSystemUIInputModule module = Object.FindAnyObjectByType<InputSystemUIInputModule>();
        if (module != null) { module.deselectOnBackgroundClick = false; EditorUtility.SetDirty(module); }

        GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Bottom to top: the gradient under the text, the black of the fades, then the menu.
        BuildMenuGradient(canvasGo.transform);
        Image blackout = Panel(canvasGo.transform, "Blackout", new Color(0f, 0f, 0f, 0f)).GetComponent<Image>();
        blackout.raycastTarget = false;

        GameObject main = new GameObject("MainPanel", typeof(RectTransform));
        main.transform.SetParent(canvasGo.transform, false);
        Stretch(main);

        GameObject column = new GameObject("Column", typeof(RectTransform));
        column.transform.SetParent(main.transform, false);
        RectTransform colRt = column.GetComponent<RectTransform>();
        colRt.anchorMin = colRt.anchorMax = colRt.pivot = new Vector2(0f, 0.5f);
        colRt.anchoredPosition = new Vector2(130f, -20f);
        colRt.sizeDelta = new Vector2(900f, 880f);

        GameObject titleBlock = new GameObject("TitleBlock", typeof(RectTransform), typeof(CanvasGroup));
        titleBlock.transform.SetParent(column.transform, false);
        PlaceTopLeft(titleBlock.GetComponent<RectTransform>(), Vector2.zero, new Vector2(900f, 260f));
        TextMeshProUGUI title = Label(titleBlock.transform, "Title", "menu.title", 120f, TextAlignmentOptions.BottomLeft, Vector2.zero, Vector2.zero);
        PlaceTopLeft(title.rectTransform, new Vector2(0f, -10f), new Vector2(900f, 160f));
        TMP_FontAsset serif = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Zemheri_Cormorant_SDF.asset");
        if (serif != null) title.font = serif;
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 18f;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.color = new Color(0.93f, 0.90f, 0.84f, 1f);
        GameObject rule = new GameObject("Rule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(titleBlock.transform, false);
        PlaceTopLeft(rule.GetComponent<RectTransform>(), new Vector2(4f, -186f), new Vector2(380f, 1.5f));
        Image ruleImage = rule.GetComponent<Image>();
        ruleImage.color = new Color(0.93f, 0.90f, 0.84f, 0.35f);
        ruleImage.raycastTarget = false;
        TextMeshProUGUI sub = Label(titleBlock.transform, "Subtitle", "menu.subtitle", 24f, TextAlignmentOptions.TopLeft, Vector2.zero, Vector2.zero);
        PlaceTopLeft(sub.rectTransform, new Vector2(4f, -204f), new Vector2(700f, 40f));
        sub.color = new Color(0.62f, 0.68f, 0.78f, 1f);
        if (serif != null) { sub.font = serif; sub.fontStyle = FontStyles.Italic; sub.fontSize = 32f; }

        GameObject btnGroup = new GameObject("MenuButtons", typeof(RectTransform), typeof(CanvasGroup), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        btnGroup.transform.SetParent(column.transform, false);
        PlaceTopLeft(btnGroup.GetComponent<RectTransform>(), new Vector2(0f, -300f), new Vector2(520f, 420f));
        VerticalLayoutGroup mvlg = btnGroup.GetComponent<VerticalLayoutGroup>();
        mvlg.spacing = 6f; mvlg.childAlignment = TextAnchor.UpperLeft;
        mvlg.childControlWidth = true; mvlg.childControlHeight = true;
        mvlg.childForceExpandWidth = true; mvlg.childForceExpandHeight = false;
        ContentSizeFitter mcsf = btnGroup.GetComponent<ContentSizeFitter>();
        mcsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        mcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Button cont = MakeMenuItem(btnGroup.transform, "Continue", "menu.continue");
        Button newGame = MakeMenuItem(btnGroup.transform, "NewGame", "menu.new_game");
        Button archiveBtn = MakeMenuItem(btnGroup.transform, "Archive", "menu.archive");
        Button settingsBtn = MakeMenuItem(btnGroup.transform, "Settings", "menu.settings");
        Button creditsBtn = MakeMenuItem(btnGroup.transform, "Credits", "menu.credits");
        Button quit = MakeMenuItem(btnGroup.transform, "Quit", "menu.quit");

        // Last in the column, so it stays right under Quit whether Continue is shown or not.
        TextMeshProUGUI confirm = Phase2Builder.MakeHudText(btnGroup.transform, "ConfirmHint", 22f, TextAlignmentOptions.BottomLeft, new Vector2(0f, 1f), Vector2.zero, new Vector2(520f, 72f));
        confirm.color = new Color(1f, 0.6f, 0.4f, 0.95f);
        confirm.enableAutoSizing = true; confirm.fontSizeMin = 16f; confirm.fontSizeMax = 22f;
        confirm.textWrappingMode = TextWrappingModes.Normal;
        LayoutElement hintLayout = confirm.gameObject.AddComponent<LayoutElement>();
        hintLayout.preferredHeight = 72f; hintLayout.minHeight = 72f;

        SettingsPanel settings = BuildSettings(canvasGo.transform, null);
        // Only here: the pause menu keeps its own, denser settings backdrop.
        settings.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.90f);

        // Framed scrollable CreditsPanel — ZERO overlap between Title, Body, and Back!
        GameObject credits = Panel(canvasGo.transform, "CreditsPanel", new Color(0.02f, 0.02f, 0.03f, 0.90f));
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
        P(mc, "_titleGroup", titleBlock.GetComponent<CanvasGroup>());
        P(mc, "_menuGroup", btnGroup.GetComponent<CanvasGroup>());
        HouseBlockoutBuilder.SetArray(mc, "_itemGroups", new Object[]
        {
            cont.GetComponent<CanvasGroup>(), newGame.GetComponent<CanvasGroup>(), archiveBtn.GetComponent<CanvasGroup>(),
            settingsBtn.GetComponent<CanvasGroup>(), creditsBtn.GetComponent<CanvasGroup>(), quit.GetComponent<CanvasGroup>(),
        });
        P(mc, "_blackout", blackout);

        // Winter wind and the brightness fallback
        GameObject atmGo = new GameObject("MainMenuAtmosphere");
        MainMenuAtmosphere atm = atmGo.AddComponent<MainMenuAtmosphere>();
        AudioClip windClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/wind_loop.mp3");
        if (windClip != null) P(atm, "_windClipOverride", windClip);

        new GameObject("SteamService").AddComponent<SteamService>();

        System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
        // Saved first: the picture is copied from the house scene, which cannot open beside an untitled one.
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        MenuDiorama diorama = MenuDioramaBuilder.Build(scene);
        P(diorama, "_mainPanel", main);
        P(mc, "_diorama", diorama);
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        Debug.Log("[Zemheri] Main menu scene built; build settings: MainMenu=0, House_Blockout=1.");
    }

    // ---------- Main menu parts ----------

    private static void PlaceTopLeft(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>A plain left-aligned text item: invisible hit area, label, warm mark, hover and selection motion.</summary>
    private static Button MakeMenuItem(Transform parent, string name, string key)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(520f, 52f);
        Image hit = go.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);   // a transparent graphic still takes the pointer
        LayoutElement layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = 52f; layout.minHeight = 52f;

        TextMeshProUGUI label = Label(go.transform, "Label", key, 34f, TextAlignmentOptions.MidlineLeft, Vector2.zero, Vector2.zero);
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = new Color(0.93f, 0.90f, 0.84f, 0.62f);

        GameObject mark = new GameObject("Mark", typeof(RectTransform), typeof(Image));
        mark.transform.SetParent(go.transform, false);
        RectTransform mrt = mark.GetComponent<RectTransform>();
        mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0f, 0.5f);
        mrt.anchoredPosition = Vector2.zero;
        mrt.sizeDelta = new Vector2(3f, 22f);
        Image markImage = mark.GetComponent<Image>();
        markImage.color = new Color(0.78f, 0.48f, 0.23f, 0f);
        markImage.raycastTarget = false;

        Button button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;   // MenuButtonFx draws the states

        MenuButtonFx fx = go.AddComponent<MenuButtonFx>();
        P(fx, "_label", label);
        P(fx, "_mark", markImage);
        HouseBlockoutBuilder.SetArray(fx, "_moveClips", AudioFixBuilder.LoadSet("ui_move_", 2));
        HouseBlockoutBuilder.SetArray(fx, "_confirmClips", AudioFixBuilder.LoadSet("ui_confirm_", 2));
        return button;
    }

    // Darkness under the text column, fading out to the right.
    private static void BuildMenuGradient(Transform canvas)
    {
        const string path = "Assets/_Project/Textures/UI_MenuGradient.png";
        const int width = 256, height = 4;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int x = 0; x < width; x++)
        {
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, x / (width - 1f)));
            for (int y = 0; y < height; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
        }
        tex.Apply();
        System.IO.Directory.CreateDirectory("Assets/_Project/Textures");
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        GameObject go = new GameObject("MenuGradient", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(canvas, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(0.58f, 1f);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        RawImage image = go.GetComponent<RawImage>();
        image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        image.color = new Color(0.006f, 0.008f, 0.014f, 0.9f);
        image.raycastTarget = false;
    }
}
