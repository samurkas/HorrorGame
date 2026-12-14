using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full PC-standard settings menu (Audio buses, Brightness, FOV, Look sensitivity, Invert-Y,
/// Reduced Motion accessibility, Text & Voice language, Display mode, Resolution, VSync/FPS, Quality).
/// Works with existing scene wiring by dynamically building any missing rows inside a scrollable column
/// styled after the existing controls so no .unity scene edits are required.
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
    [SerializeField] private PlayerInputReader _input;   // optional: only in the game scene

    public event Action Closed;

    private readonly List<Action> _refreshActions = new List<Action>();
    private readonly List<Resolution> _resolutions = new List<Resolution>();
    private int _resIndex;
    private bool _extrasBuilt;

    private static readonly int[] FpsOptions = { 0, 60, 120, 144 };

    private void Awake()
    {
        BuildResolutionList();

        if (_volume != null)
        {
            StyleSlider(_volume);
            _volume.onValueChanged.AddListener(v => GameSettings.Volume = v);
        }
        if (_sensitivity != null)
        {
            StyleSlider(_sensitivity);
            _sensitivity.onValueChanged.AddListener(v => { GameSettings.Sensitivity = v; if (_input != null) _input.ReloadSettings(); });
        }
        if (_language != null) _language.onClick.AddListener(ToggleLanguage);
        if (_voiceMode != null) _voiceMode.gameObject.SetActive(false);
        if (_back != null) _back.onClick.AddListener(Close);

        BuildExtendedControlsIfNeeded();
    }

    private void OnEnable()
    {
        if (_volume != null) _volume.SetValueWithoutNotify(GameSettings.Volume);
        if (_sensitivity != null) _sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
        RefreshAllLabels();
    }

    private void ToggleLanguage()
    {
        GameSettings.Language = GameSettings.Language == "en" ? "tr" : "en";
        RefreshAllLabels();
    }

    private void ToggleVoiceMode()
    {
        GameSettings.VoiceMode = GameSettings.VoiceMode == LocalizedAudio.AuthenticTurkish
            ? LocalizedAudio.MatchTextLanguage
            : LocalizedAudio.AuthenticTurkish;
        RefreshAllLabels();
    }

    private void RefreshAllLabels()
    {
        if (_languageLabel != null) _languageLabel.text = Loc.T("#settings.language_name");
        if (_voiceModeLabel != null)
        {
            bool authenticTr = GameSettings.VoiceMode == LocalizedAudio.AuthenticTurkish;
            _voiceModeLabel.text = Loc.T(authenticTr ? "#settings.voice_tr_sub" : "#settings.voice_match");
        }
        for (int i = 0; i < _refreshActions.Count; i++) _refreshActions[i]?.Invoke();
    }

    public void Close()
    {
        GameSettings.Save();
        gameObject.SetActive(false);
        Closed?.Invoke();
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

    // Dynamically adds PC settings rows to a compact right-side scrollable column when not manually wired in the scene.
    private void BuildExtendedControlsIfNeeded()
    {
        if (_extrasBuilt || _volume == null || _language == null) return;
        _extrasBuilt = true;

        TMP_FontAsset font = _languageLabel != null ? _languageLabel.font : null;

        GameObject scrollGo = new GameObject("ExtendedSettingsScroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        scrollGo.transform.SetParent(transform, false);
        RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
        scrollRt.anchorMin = new Vector2(0.56f, 0.16f);
        scrollRt.anchorMax = new Vector2(0.95f, 0.84f);
        scrollRt.offsetMin = Vector2.zero;
        scrollRt.offsetMax = Vector2.zero;
        Image scrollBg = scrollGo.GetComponent<Image>();
        scrollBg.color = new Color(0.05f, 0.05f, 0.06f, 0.72f);
        scrollGo.GetComponent<Mask>().showMaskGraphic = true;

        GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        RectTransform contentRt = contentGo.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.offsetMin = Vector2.zero;
        contentRt.offsetMax = Vector2.zero;

        VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(18, 18, 16, 16);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
        sr.content = contentRt;
        sr.horizontal = false;
        sr.vertical = true;
        sr.scrollSensitivity = 28f;

        // Audio bus sliders
        AddSliderRow(contentRt, font, "#settings.sfx_volume", 0f, 1f, () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.voice_volume", 0f, 1f, () => GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");
        AddSliderRow(contentRt, font, "#settings.ambience_volume", 0f, 1f, () => GameSettings.AmbienceVolume, v => GameSettings.AmbienceVolume = v, v => Mathf.RoundToInt(v * 100f) + "%");

        // Visual & camera sliders
        AddSliderRow(contentRt, font, "#settings.brightness", -0.8f, 1.4f, () => GameSettings.Brightness, v => GameSettings.Brightness = v, v => (v >= 0f ? "+" : "") + v.ToString("0.0") + " EV");
        AddSliderRow(contentRt, font, "#settings.fov", 60f, 95f, () => GameSettings.FieldOfView, v => GameSettings.FieldOfView = v, v => Mathf.RoundToInt(v) + "\u00B0");

        // Subtitles (Turkish: OFF by default, toggleable; English: always ON and locked)
        AddToggleRow(contentRt, font, "#settings.subtitles",
            FormatSubtitlesLabel,
            ToggleSubtitles,
            () => !LocalizedAudio.RequiresSubtitlesForTranslation);

        // Accessibility & Controls
        AddToggleRow(contentRt, font, "#settings.invert_y",
            () => Loc.T(GameSettings.InvertY ? "#settings.on" : "#settings.off"),
            () => { GameSettings.InvertY = !GameSettings.InvertY; if (_input != null) _input.ReloadSettings(); RefreshAllLabels(); });

        AddToggleRow(contentRt, font, "#settings.reduced_motion",
            () => Loc.T(GameSettings.ReducedMotion ? "#settings.on" : "#settings.off"),
            () => { GameSettings.ReducedMotion = !GameSettings.ReducedMotion; RefreshAllLabels(); });

        // Display & Performance (desktop)
        if (!Application.isMobilePlatform)
        {
            AddToggleRow(contentRt, font, "#settings.display_mode",
                FormatDisplayMode,
                CycleDisplayMode);

            AddToggleRow(contentRt, font, "#settings.resolution",
                () => _resolutions[_resIndex].width + " x " + _resolutions[_resIndex].height,
                CycleResolution);
        }

        AddToggleRow(contentRt, font, "#settings.vsync",
            FormatVSyncAndFps,
            CycleVSyncAndFps);

        AddToggleRow(contentRt, font, "#settings.quality",
            FormatQualityLabel,
            () =>
            {
                int count = Mathf.Max(1, QualitySettings.names.Length);
                GameSettings.QualityLevel = (GameSettings.QualityLevel + 1) % count;
                RefreshAllLabels();
            });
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
            GameSettings.FpsLimit = 60;
        }
        else
        {
            int cur = GameSettings.FpsLimit;
            int nextIdx = 0;
            for (int i = 0; i < FpsOptions.Length; i++) if (FpsOptions[i] == cur) { nextIdx = i + 1; break; }
            if (nextIdx >= FpsOptions.Length) GameSettings.VSync = true;
            else GameSettings.FpsLimit = FpsOptions[nextIdx];
        }
        RefreshAllLabels();
    }

    private void AddSliderRow(Transform parent, TMP_FontAsset font, string labelKey, float min, float max, Func<float> getter, Action<float> setter, Func<float, string> formatter)
    {
        GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        row.GetComponent<LayoutElement>().preferredHeight = 56f;

        TextMeshProUGUI lbl = MakeText(row.transform, "Label", font, 20f, TextAlignmentOptions.MidlineLeft);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0.5f); lrt.anchorMax = new Vector2(0.55f, 1f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;

        TextMeshProUGUI val = MakeText(row.transform, "Value", font, 18f, TextAlignmentOptions.MidlineRight);
        val.color = new Color(0.9f, 0.8f, 0.55f);
        RectTransform vrt = val.rectTransform;
        vrt.anchorMin = new Vector2(0.55f, 0.5f); vrt.anchorMax = new Vector2(1f, 1f);
        vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;

        Slider slider = Instantiate(_volume, row.transform);
        StyleSlider(slider);
        slider.onValueChanged.RemoveAllListeners();
        RectTransform srt = slider.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 0.45f);
        srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
        slider.minValue = min;
        slider.maxValue = max;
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
        GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform), typeof(LayoutElement));
        row.transform.SetParent(parent, false);
        row.GetComponent<LayoutElement>().preferredHeight = 46f;

        TextMeshProUGUI lbl = MakeText(row.transform, "Label", font, 20f, TextAlignmentOptions.MidlineLeft);
        RectTransform lrt = lbl.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f); lrt.anchorMax = new Vector2(0.48f, 1f);
        lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;

        Button btn = Instantiate(_language, row.transform);
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => onClick());
        RectTransform brt = btn.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 0.05f); brt.anchorMax = new Vector2(1f, 0.95f);
        brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

        TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>();
        if (btnText != null)
        {
            btnText.fontSize = 18f;
            btnText.enableAutoSizing = true;
            btnText.fontSizeMin = 13f;
            btnText.fontSizeMax = 19f;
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
            if (bgImg != null) bgImg.color = new Color(0.118f, 0.110f, 0.102f, 1f); // #1E1C1A
        }
        if (slider.fillRect != null)
        {
            Image fillImg = slider.fillRect.GetComponent<Image>();
            if (fillImg != null) fillImg.color = new Color(0.784f, 0.482f, 0.227f, 1f); // #C87B3A
        }
        if (slider.handleRect != null)
        {
            Image handleImg = slider.handleRect.GetComponent<Image>();
            if (handleImg != null) handleImg.color = new Color(0.918f, 0.886f, 0.827f, 1f); // #EAE2D3
        }
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, TMP_FontAsset font, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(0.92f, 0.9f, 0.85f);
        t.raycastTarget = false;
        return t;
    }
}
