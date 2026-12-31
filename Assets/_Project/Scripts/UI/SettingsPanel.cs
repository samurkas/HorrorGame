using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Unified, single-column scrollable PC settings menu (Audio, Sensitivity, Brightness, FOV, Language,
/// Voices, Subtitles, Story Mode, Hints, Accessibility, Display Mode, Resolution, VSync/FPS, Quality, Keys).
/// Replaces legacy scattered static controls with a single framed ScrollRect + visible Scrollbar so
/// labels, sliders, and buttons NEVER overlap on any resolution or aspect ratio.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] private Slider _volume;
    [SerializeField] private Slider _sensitivity;
    [SerializeField] private Button _language;
    [SerializeField] private TMP_Text _languageLabel;
    [SerializeField] private Button _voiceMode;
    [SerializeField] private TMP_Text _voiceModeLabel;
    [SerializeField] private Button _back;
    [SerializeField] private PlayerInputReader _input;

    public event Action Closed;

    private readonly List<Action> _refreshActions = new List<Action>();
    private readonly List<Resolution> _resolutions = new List<Resolution>();
    private int _resIndex;
    private bool _built;
    private ScrollRect _scrollRect;

    private static readonly int[] FpsOptions = { 0, 60, 120, 144 };
    private static readonly Color FocusColor = new Color(0.784f, 0.482f, 0.227f, 0.28f);

    private struct FocusTarget
    {
        public Selectable Control;
        public RectTransform Row;     // null for the Back button, which sits outside the scroll list
        public Image Highlight;
    }

    private readonly List<FocusTarget> _focusTargets = new List<FocusTarget>();
    private int _focusIndex = -1;
    private bool _pointerDriven;

    // The key row that waits for a new key, if any.
    private bool _listening;
    private GameKey _listeningFor;
    private int _listenStarted;
    private int _listenEnded = -10;

    private void Awake()
    {
        BuildResolutionList();
        if (_back != null) _back.onClick.AddListener(Close);
        BuildUnifiedScrollLayout();
    }

    private void OnEnable()
    {
        RefreshAllLabels();
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;

        // A click or tap that opened the panel means no focus mark until a key or the pad is used.
        Mouse mouse = Mouse.current;
        _pointerDriven = Application.isMobilePlatform || (mouse != null && mouse.leftButton.wasReleasedThisFrame);
        SelectFirstControl();
        ShowFocus(IndexOfSelected());
    }

    private void OnDisable()
    {
        StopListening();
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
    }

    private void Update()
    {
        if (_listening) { ListenForKey(); return; }
        // One frame late, so that the key just chosen does not also move or press something in the menu.
        if (Time.frameCount == _listenEnded + 1 && EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;

        bool wasPointer = _pointerDriven;
        bool navigating = NavigationUsed();
        if (navigating) _pointerDriven = false;
        else if (PointerUsed()) _pointerDriven = true;

        int index = IndexOfSelected();
        // A click on the backdrop deselects; the next key or stick push has to find a control again.
        if (navigating && index < 0)
        {
            SelectFirstControl();
            index = IndexOfSelected();
        }
        if (index != _focusIndex || wasPointer != _pointerDriven) ShowFocus(index);
    }

    private void SelectFirstControl()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;
        GameObject target = _focusTargets.Count > 0 ? _focusTargets[0].Control.gameObject
            : (_back != null ? _back.gameObject : null);
        es.SetSelectedGameObject(target);
    }

    private int IndexOfSelected()
    {
        EventSystem es = EventSystem.current;
        GameObject selected = es != null ? es.currentSelectedGameObject : null;
        if (selected == null) return -1;
        for (int i = 0; i < _focusTargets.Count; i++)
            if (_focusTargets[i].Control.gameObject == selected) return i;
        return -1;
    }

    private void ShowFocus(int index)
    {
        _focusIndex = index;
        for (int i = 0; i < _focusTargets.Count; i++)
            _focusTargets[i].Highlight.enabled = !_pointerDriven && i == index;
        if (!_pointerDriven && index >= 0 && _focusTargets[index].Row != null) ScrollIntoView(_focusTargets[index].Row);
    }

    private void ScrollIntoView(RectTransform row)
    {
        if (_scrollRect == null) return;
        RectTransform content = _scrollRect.content;
        float view = _scrollRect.viewport.rect.height;
        float max = content.rect.height - view;
        if (max <= 0f) return;

        // The content is top-anchored: anchoredPosition.y is how far the list is scrolled down.
        float top = -(row.localPosition.y + row.rect.yMax);
        float bottom = -(row.localPosition.y + row.rect.yMin);
        Vector2 pos = content.anchoredPosition;
        if (top < pos.y) pos.y = top;
        else if (bottom > pos.y + view) pos.y = bottom - view;
        pos.y = Mathf.Clamp(pos.y, 0f, max);
        _scrollRect.StopMovement();
        content.anchoredPosition = pos;
    }

    private static bool NavigationUsed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;
        return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            || (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.25f || pad.dpad.ReadValue().sqrMagnitude > 0.25f
                || pad.buttonSouth.wasPressedThisFrame));
    }

    private static bool PointerUsed()
    {
        Mouse mouse = Mouse.current;
        Touchscreen touch = Touchscreen.current;
        return (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.leftButton.wasPressedThisFrame))
            || (touch != null && touch.primaryTouch.press.isPressed);
    }

    private void ToggleLanguage()
    {
        GameSettings.Language = GameSettings.Language == "en" ? "tr" : "en";
        RefreshAllLabels();
    }

    private void RefreshAllLabels()
    {
        for (int i = 0; i < _refreshActions.Count; i++) _refreshActions[i]?.Invoke();
    }

    public void Close()
    {
        // Escape while a row waits for its key only stops the waiting. The menus call this in the same frame.
        if (_listening) { StopListening(); return; }
        if (Time.frameCount <= _listenEnded) return;

        GameSettings.Save();
        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    // ---------- Keys ----------

    private void StartListening(GameKey key)
    {
        if (_listening || Time.frameCount <= _listenEnded + 1) return;
        _listening = true;
        _listeningFor = key;
        _listenStarted = Time.frameCount;
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
        RefreshAllLabels();
    }

    private void ListenForKey()
    {
        if (Time.frameCount <= _listenStarted) return;   // the press that opened the row
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;
        bool cancelled = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            || (mouse != null && mouse.leftButton.wasPressedThisFrame)
            || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame));
        if (cancelled) { StopListening(); return; }

        string path = KeyBindings.PressedPath();
        if (path == null) return;
        KeyBindings.Set(_listeningFor, path);
        StopListening();
    }

    private void StopListening()
    {
        if (!_listening) return;
        _listening = false;
        _listenEnded = Time.frameCount;
        RefreshAllLabels();
    }

    private void AddKeyRow(Transform parent, TMP_FontAsset font, GameKey key, string labelKey)
    {
        AddToggleRow(parent, font, labelKey,
            () => _listening && _listeningFor == key ? Loc.T("#settings.key_press") : KeyBindings.Label(key),
            () => StartListening(key));
    }

    private void BuildResolutionList()
    {
        _resolutions.Clear();
        Resolution[] all = Screen.resolutions;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].width < 800 || all[i].height < 600) continue;
            bool dup = false;
            for (int k = 0; k < _resolutions.Count; k++)
            {
                if (_resolutions[k].width == all[i].width && _resolutions[k].height == all[i].height)
                { dup = true; break; }
            }
            if (!dup) _resolutions.Add(all[i]);
        }
        if (_resolutions.Count == 0) _resolutions.Add(new Resolution { width = Screen.width, height = Screen.height });
        _resIndex = _resolutions.Count - 1;
        for (int i = 0; i < _resolutions.Count; i++)
        {
            if (_resolutions[i].width == Screen.width && _resolutions[i].height == Screen.height) { _resIndex = i; break; }
        }
    }

    private void BuildUnifiedScrollLayout()
    {
        if (_built || _volume == null || _language == null) return;
        _built = true;

        TMP_FontAsset font = _languageLabel != null ? _languageLabel.font : null;

        // Position Title cleanly at top and Back button cleanly at bottom
        Transform titleTr = transform.Find("Title");
        if (titleTr != null)
        {
            RectTransform trt = titleTr.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -34f);
            trt.sizeDelta = new Vector2(960f, 76f);
            TMP_Text tt = titleTr.GetComponent<TMP_Text>();
            if (tt != null) { tt.fontSize = 54f; tt.enableAutoSizing = true; tt.fontSizeMin = 32f; tt.fontSizeMax = 56f; }
        }

        if (_back != null)
        {
            RectTransform brt = _back.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 36f);
            brt.sizeDelta = new Vector2(300f, 64f);
        }

        // Remove any stale ExtendedSettingsScroll if present
        Transform oldScroll = transform.Find("ExtendedSettingsScroll");
        if (oldScroll != null) Destroy(oldScroll.gameObject);

        // Centered framed card holding ALL settings in one crisp scrollable column
        GameObject frameGo = new GameObject("SettingsCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        frameGo.transform.SetParent(transform, false);
        RectTransform frt = frameGo.GetComponent<RectTransform>();
        frt.anchorMin = new Vector2(0.18f, 0.13f);
        frt.anchorMax = new Vector2(0.82f, 0.85f);
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        frameGo.GetComponent<Image>().color = new Color(0.055f, 0.052f, 0.058f, 0.92f);
        Outline frameOut = frameGo.GetComponent<Outline>();
        frameOut.effectColor = new Color(0.45f, 0.35f, 0.24f, 0.55f);
        frameOut.effectDistance = new Vector2(1.5f, -1.5f);

        // Viewport with RectMask2D (clean clipping, zero stencil artifacts)
        GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewportGo.transform.SetParent(frameGo.transform, false);
        RectTransform vrt = viewportGo.GetComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = new Vector2(16f, 14f);
        vrt.offsetMax = new Vector2(-34f, -14f);
        viewportGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f); // ensures scroll wheel hit-testing

        // Content container with VerticalLayoutGroup + ContentSizeFitter
        GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(viewportGo.transform, false);
        RectTransform contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.offsetMin = Vector2.zero;
        contentRt.offsetMax = Vector2.zero;

        VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 12, 16);
        vlg.spacing = 14f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Visible slim vertical scrollbar on the right edge
        Scrollbar sb = BuildScrollbar(frameGo.transform);

        _scrollRect = frameGo.AddComponent<ScrollRect>();
        _scrollRect.viewport = vrt;
        _scrollRect.content = contentRt;
        _scrollRect.verticalScrollbar = sb;
        _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        _scrollRect.horizontal = false;
        _scrollRect.vertical = true;
        _scrollRect.movementType = ScrollRect.MovementType.Clamped;
        _scrollRect.scrollSensitivity = 36f;

        // Populate ALL rows cleanly in one unified list (using _volume and _language as templates)
        AddSliderRow(contentRt, font, "#settings.volume", 0f, 1f, () => GameSettings.Volume, v => GameSettings.Volume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.sfx_volume", 0f, 1f, () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.voice_volume", 0f, 1f, () => GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.ambience_volume", 0f, 1f, () => GameSettings.AmbienceVolume, v => GameSettings.AmbienceVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.music_volume", 0f, 1f, () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");

        AddSliderRow(contentRt, font, "#settings.sensitivity", 0.3f, 2.0f, () => GameSettings.Sensitivity,
            v => { GameSettings.Sensitivity = v; if (_input != null) _input.ReloadSettings(); },
            v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.brightness", -0.8f, 1.4f, () => GameSettings.Brightness, v => GameSettings.Brightness = v, v => (v >= 0f ? "+" : "") + v.ToString("0.0") + " EV");
        AddSliderRow(contentRt, font, "#settings.fov", 60f, 95f, () => GameSettings.FieldOfView, v => GameSettings.FieldOfView = v, v => Mathf.RoundToInt(v) + "\u00B0");

        AddToggleRow(contentRt, font, "#settings.language", () => Loc.T("#settings.language_name"), ToggleLanguage);
        AddToggleRow(contentRt, font, "#settings.voice_language", FormatVoiceLabel, CycleVoice);
        AddToggleRow(contentRt, font, "#settings.subtitles", FormatSubtitlesLabel, ToggleSubtitles, () => !LocalizedAudio.RequiresSubtitlesForTranslation);
        AddToggleRow(contentRt, font, "#settings.story_mode",
            () => Loc.T(GameSettings.StoryMode ? "#settings.on" : "#settings.off"),
            () => { GameSettings.StoryMode = !GameSettings.StoryMode; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.hints",
            () => Loc.T(GameSettings.Hints ? "#settings.on" : "#settings.off"),
            () => { GameSettings.Hints = !GameSettings.Hints; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.invert_y",
            () => Loc.T(GameSettings.InvertY ? "#settings.on" : "#settings.off"),
            () => { GameSettings.InvertY = !GameSettings.InvertY; if (_input != null) _input.ReloadSettings(); RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.reduced_motion",
            () => Loc.T(GameSettings.ReducedMotion ? "#settings.on" : "#settings.off"),
            () => { GameSettings.ReducedMotion = !GameSettings.ReducedMotion; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.reduced_flashing",
            () => Loc.T(GameSettings.ReducedFlashing ? "#settings.on" : "#settings.off"),
            () => { GameSettings.ReducedFlashing = !GameSettings.ReducedFlashing; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.subtitle_size", FormatSubtitleSize,
            () => { GameSettings.SubtitleSize = (GameSettings.SubtitleSize + 1) % 3; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.crouch_mode",
            () => Loc.T(GameSettings.ToggleCrouch ? "#settings.mode_toggle" : "#settings.mode_hold"),
            () => { GameSettings.ToggleCrouch = !GameSettings.ToggleCrouch; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.sprint_mode",
            () => Loc.T(GameSettings.ToggleSprint ? "#settings.mode_toggle" : "#settings.mode_hold"),
            () => { GameSettings.ToggleSprint = !GameSettings.ToggleSprint; RefreshAllLabels(); });
        AddToggleRow(contentRt, font, "#settings.haptics",
            () => Loc.T(GameSettings.Haptics ? "#settings.on" : "#settings.off"),
            () => { GameSettings.Haptics = !GameSettings.Haptics; if (GameSettings.Haptics) HapticsService.Pulse(0.4f, 0.4f, 0.2f); RefreshAllLabels(); });

        if (!Application.isMobilePlatform)
        {
            AddToggleRow(contentRt, font, "#settings.display_mode", FormatDisplayMode, CycleDisplayMode);
            AddToggleRow(contentRt, font, "#settings.resolution", () => _resolutions[_resIndex].width + " x " + _resolutions[_resIndex].height, CycleResolution);
        }

        AddToggleRow(contentRt, font, "#settings.vsync", FormatVSyncAndFps, CycleVSyncAndFps);
        AddToggleRow(contentRt, font, "#settings.quality", FormatQualityLabel, () =>
        {
            int count = Mathf.Max(1, QualitySettings.names.Length);
            GameSettings.QualityLevel = (GameSettings.QualityLevel + 1) % count;
            RefreshAllLabels();
        });

        if (!Application.isMobilePlatform)
        {
            AddKeyRow(contentRt, font, GameKey.Forward, "#key.forward");
            AddKeyRow(contentRt, font, GameKey.Back, "#key.back");
            AddKeyRow(contentRt, font, GameKey.Left, "#key.left");
            AddKeyRow(contentRt, font, GameKey.Right, "#key.right");
            AddKeyRow(contentRt, font, GameKey.Run, "#key.run");
            AddKeyRow(contentRt, font, GameKey.Crouch, "#key.crouch");
            AddKeyRow(contentRt, font, GameKey.Use, "#key.use");
            AddKeyRow(contentRt, font, GameKey.Torch, "#key.torch");
            AddKeyRow(contentRt, font, GameKey.Mirror, "#key.mirror");
            AddKeyRow(contentRt, font, GameKey.Answer, "#key.answer");
            AddKeyRow(contentRt, font, GameKey.Journal, "#key.journal");
            AddKeyRow(contentRt, font, GameKey.Pockets, "#key.pockets");
            AddToggleRow(contentRt, font, "#settings.keys", () => Loc.T("#settings.keys_reset"),
                () => { KeyBindings.ResetAll(); RefreshAllLabels(); }, () => KeyBindings.AnyChanged);
        }

        AddBackFocus();
        WireNavigation();

        // Hide legacy static controls so NOTHING overlaps behind or in front of SettingsCard
        HideChild("VolumeLabel");
        HideChild("SensLabel");
        HideChild("LangLabel");
        if (_volume != null) _volume.gameObject.SetActive(false);
        if (_sensitivity != null) _sensitivity.gameObject.SetActive(false);
        if (_language != null) _language.gameObject.SetActive(false);
        if (_voiceMode != null) _voiceMode.gameObject.SetActive(false);
    }

    private void AddBackFocus()
    {
        if (_back == null) return;
        GameObject go = new GameObject("Focus", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_back.transform, false);
        go.transform.SetAsFirstSibling();   // above the button face, below its label
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        AddFocusTarget(_back, null, go.GetComponent<Image>());
    }

    private void AddFocusTarget(Selectable control, RectTransform row, Image highlight)
    {
        highlight.color = FocusColor;
        highlight.raycastTarget = false;
        highlight.enabled = false;
        _focusTargets.Add(new FocusTarget { Control = control, Row = row, Highlight = highlight });
    }

    // Explicit up/down chain: automatic navigation could wander to the scrollbar or HUD buttons. Left and
    // right stay unassigned so they change the value of a slider.
    private void WireNavigation()
    {
        for (int i = 0; i < _focusTargets.Count; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            if (i > 0) nav.selectOnUp = _focusTargets[i - 1].Control;
            if (i < _focusTargets.Count - 1) nav.selectOnDown = _focusTargets[i + 1].Control;
            _focusTargets[i].Control.navigation = nav;
        }
    }

    private void HideChild(string childName)
    {
        Transform t = transform.Find(childName);
        if (t != null) t.gameObject.SetActive(false);
    }

    private static Scrollbar BuildScrollbar(Transform parent)
    {
        GameObject sbGo = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        sbGo.transform.SetParent(parent, false);
        RectTransform sbrt = sbGo.GetComponent<RectTransform>();
        sbrt.anchorMin = new Vector2(1f, 0f);
        sbrt.anchorMax = new Vector2(1f, 1f);
        sbrt.pivot = new Vector2(1f, 0.5f);
        sbrt.offsetMin = new Vector2(-22f, 16f);
        sbrt.offsetMax = new Vector2(-10f, -16f);
        sbGo.GetComponent<Image>().color = new Color(0.14f, 0.13f, 0.12f, 0.8f);

        GameObject areaGo = new GameObject("SlidingArea", typeof(RectTransform));
        areaGo.transform.SetParent(sbGo.transform, false);
        RectTransform art = areaGo.GetComponent<RectTransform>();
        art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(2f, 2f); art.offsetMax = new Vector2(-2f, -2f);

        GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleGo.transform.SetParent(areaGo.transform, false);
        RectTransform hrt = handleGo.GetComponent<RectTransform>();
        hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
        hrt.offsetMin = Vector2.zero; hrt.offsetMax = Vector2.zero;
        handleGo.GetComponent<Image>().color = new Color(0.784f, 0.482f, 0.227f, 0.9f);

        Scrollbar sb = sbGo.GetComponent<Scrollbar>();
        sb.handleRect = hrt;
        sb.targetGraphic = handleGo.GetComponent<Image>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.navigation = new Navigation { mode = Navigation.Mode.None };
        return sb;
    }

    private static string FormatQualityLabel()
    {
        if (QualitySettings.names.Length == 0) return "-";
        string raw = QualitySettings.names[Mathf.Clamp(GameSettings.QualityLevel, 0, QualitySettings.names.Length - 1)];
        switch (raw.ToLowerInvariant())
        {
            case "mobile": return Loc.T("#settings.quality_mobile");
            case "low": return Loc.T("#settings.quality_low");
            case "medium": return Loc.T("#settings.quality_medium");
            case "high":
            case "pc": return Loc.T("#settings.quality_high");
            case "ultra": return Loc.T("#settings.quality_ultra");
            default: return raw;
        }
    }

    private static string FormatSubtitleSize()
    {
        switch (GameSettings.SubtitleSize)
        {
            case 2: return Loc.T("#settings.size_xlarge");
            case 1: return Loc.T("#settings.size_large");
            default: return Loc.T("#settings.size_normal");
        }
    }

    private static string FormatVoiceLabel()
    {
        switch (GameSettings.VoiceMode)
        {
            case LocalizedAudio.AuthenticTurkish: return Loc.T("#settings.voice_tr");
            case "en": return Loc.T("#settings.voice_en");
            default: return Loc.T("#settings.voice_auto");
        }
    }

    // Auto -> Turkish -> English -> Auto.
    private void CycleVoice()
    {
        GameSettings.VoiceMode = GameSettings.VoiceMode switch
        {
            LocalizedAudio.MatchTextLanguage => LocalizedAudio.AuthenticTurkish,
            LocalizedAudio.AuthenticTurkish => "en",
            _ => LocalizedAudio.MatchTextLanguage
        };
        RefreshAllLabels();
    }

    private string FormatSubtitlesLabel()
    {
        if (LocalizedAudio.RequiresSubtitlesForTranslation)
            return Loc.T("#settings.subtitles_required");
        return Loc.T(GameSettings.SubtitlesEnabled ? "#settings.on" : "#settings.off");
    }

    private void ToggleSubtitles()
    {
        if (LocalizedAudio.RequiresSubtitlesForTranslation) return;
        GameSettings.SubtitlesEnabled = !GameSettings.SubtitlesEnabled;
        RefreshAllLabels();
    }

    private string FormatDisplayMode()
    {
        switch (GameSettings.ScreenMode)
        {
            case FullScreenMode.ExclusiveFullScreen: return Loc.T("#settings.display_exclusive");
            case FullScreenMode.Windowed: return Loc.T("#settings.display_windowed");
            default: return Loc.T("#settings.display_borderless");
        }
    }

    private void CycleDisplayMode()
    {
        FullScreenMode next = GameSettings.ScreenMode switch
        {
            FullScreenMode.FullScreenWindow => FullScreenMode.ExclusiveFullScreen,
            FullScreenMode.ExclusiveFullScreen => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow
        };
        GameSettings.ScreenMode = next;
        RefreshAllLabels();
    }

    private void CycleResolution()
    {
        if (_resolutions.Count == 0) return;
        _resIndex = (_resIndex + 1) % _resolutions.Count;
        Resolution r = _resolutions[_resIndex];
        GameSettings.SetResolution(r.width, r.height);
        RefreshAllLabels();
    }

    private string FormatVSyncAndFps()
    {
        if (GameSettings.VSync) return "VSync " + Loc.T("#settings.on");
        int cap = GameSettings.FpsLimit;
        return cap <= 0 ? Loc.T("#settings.fps_unlimited") : cap + " FPS";
    }

    private void CycleVSyncAndFps()
    {
        if (GameSettings.VSync)
        {
            GameSettings.VSync = false;
            GameSettings.FpsLimit = FpsOptions[0]; // 0 = Unlimited FPS
        }
        else
        {
            int cur = GameSettings.FpsLimit;
            int nextIdx = FpsOptions.Length;
            for (int i = 0; i < FpsOptions.Length; i++) if (FpsOptions[i] == cur) { nextIdx = i + 1; break; }
            if (nextIdx >= FpsOptions.Length) GameSettings.VSync = true;
            else GameSettings.FpsLimit = FpsOptions[nextIdx];
        }
        RefreshAllLabels();
    }

    private void AddSliderRow(Transform parent, TMP_FontAsset font, string labelKey, float min, float max, Func<float> getter, Action<float> setter, Func<float, string> formatter)
    {
        GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        row.GetComponent<LayoutElement>().preferredHeight = 56f;

        TextMeshProUGUI lbl = MakeText(row.transform, "Label", font, 24f, TextAlignmentOptions.MidlineLeft);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0.42f, 1f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = new Vector2(-12f, 0f);

        Slider slider = Instantiate(_volume, row.transform);
        slider.gameObject.SetActive(true);
        StyleSlider(slider);
        slider.onValueChanged.RemoveAllListeners();
        RectTransform srt = slider.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.44f, 0.26f); srt.anchorMax = new Vector2(0.84f, 0.74f);
        srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
        slider.minValue = min;
        slider.maxValue = max;
        AddFocusTarget(slider, row.GetComponent<RectTransform>(), row.GetComponent<Image>());

        TextMeshProUGUI val = MakeText(row.transform, "Value", font, 22f, TextAlignmentOptions.MidlineRight);
        val.color = new Color(0.92f, 0.80f, 0.55f);
        RectTransform vrt = val.rectTransform;
        vrt.anchorMin = new Vector2(0.86f, 0f); vrt.anchorMax = new Vector2(1f, 1f);
        vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

        slider.onValueChanged.AddListener(v =>
        {
            setter(v);
            val.text = formatter(v);
        });

        _refreshActions.Add(() =>
        {
            lbl.text = Loc.T(labelKey);
            float cur = getter();
            slider.SetValueWithoutNotify(cur);
            val.text = formatter(cur);
        });
    }

    private void AddToggleRow(Transform parent, TMP_FontAsset font, string labelKey, Func<string> valueGetter, Action onClick, Func<bool> interactableGetter = null)
    {
        GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        row.GetComponent<LayoutElement>().preferredHeight = 52f;

        TextMeshProUGUI lbl = MakeText(row.transform, "Label", font, 24f, TextAlignmentOptions.MidlineLeft);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0.42f, 1f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = new Vector2(-12f, 0f);

        Button btn = Instantiate(_language, row.transform);
        btn.gameObject.SetActive(true);
        LocText lt = btn.GetComponentInChildren<LocText>();
        if (lt != null) DestroyImmediate(lt);
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => onClick());
        AddFocusTarget(btn, row.GetComponent<RectTransform>(), row.GetComponent<Image>());
        RectTransform brt = btn.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.44f, 0.06f); brt.anchorMax = new Vector2(1f, 0.94f);
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

        TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>();
        if (btnText != null)
        {
            btnText.fontSize = 22f;
            btnText.enableAutoSizing = true;
            btnText.fontSizeMin = 15f;
            btnText.fontSizeMax = 22f;
            RectTransform trt = btnText.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(12f, 4f); trt.offsetMax = new Vector2(-12f, -4f);
        }

        _refreshActions.Add(() =>
        {
            lbl.text = Loc.T(labelKey);
            if (btnText != null) btnText.text = valueGetter();
            if (interactableGetter != null) btn.interactable = interactableGetter();
        });
    }

    private static void StyleSlider(Slider slider)
    {
        if (slider == null) return;
        Transform bgTr = slider.transform.Find("Background");
        if (bgTr != null)
        {
            Image bgImg = bgTr.GetComponent<Image>();
            if (bgImg != null) bgImg.color = new Color(0.118f, 0.110f, 0.102f, 1f);
        }
        if (slider.fillRect != null)
        {
            Image fillImg = slider.fillRect.GetComponent<Image>();
            if (fillImg != null) fillImg.color = new Color(0.784f, 0.482f, 0.227f, 1f);
        }
        if (slider.handleRect != null)
        {
            Image handleImg = slider.handleRect.GetComponent<Image>();
            if (handleImg != null) handleImg.color = new Color(0.918f, 0.886f, 0.827f, 1f);
        }
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, TMP_FontAsset font, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = 16f;
        t.fontSizeMax = size;
        t.alignment = align;
        t.color = new Color(0.92f, 0.9f, 0.85f);
        t.raycastTarget = false;
        return t;
    }
}
