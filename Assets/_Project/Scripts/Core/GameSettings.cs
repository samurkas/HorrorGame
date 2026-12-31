using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Player options stored in PlayerPrefs (audio buses, graphics/display, brightness, FOV, accessibility,
/// look sensitivity, text & voice language). Safe with domain reload disabled. Call <see cref="Apply"/>
/// once per scene start.
/// </summary>
[NoAutoStaticsCleanup]
public static class GameSettings
{
    private const string VolumeKey = "zemheri_volume";
    private const string SfxVolumeKey = "zemheri_vol_sfx";
    private const string VoiceVolumeKey = "zemheri_vol_voice";
    private const string AmbienceVolumeKey = "zemheri_vol_ambience";
    private const string MusicVolumeKey = "zemheri_vol_music";
    private const string SensitivityKey = "zemheri_sensitivity";
    public const string LocaleKey = "zemheri_locale";              // "en" or "tr" (public: editor tools set it)
    private const string VoiceModeKey = "zemheri_voice_mode";      // "tr" or "en"; absent = follow the text language
    private const string SubtitlesKey = "zemheri_subtitles";       // 0 = off (default in TR), 1 = on
    private const string InvertYKey = "zemheri_invert_y";
    private const string ReducedMotionKey = "zemheri_reduced_motion";
    private const string ReducedFlashingKey = "zemheri_reduced_flashing";
    private const string ToggleCrouchKey = "zemheri_toggle_crouch";
    private const string ToggleSprintKey = "zemheri_toggle_sprint";
    private const string SubtitleSizeKey = "zemheri_subtitle_size";
    private const string HapticsKey = "zemheri_haptics";
    private const string StoryModeKey = "zemheri_story_mode";
    private const string HintsKey = "zemheri_hints";
    private const string PlainPagesKey = "zemheri_plain_pages";
    public const string FirstRunDoneKey = "zemheri_first_run_done";
    private const string FovKey = "zemheri_fov";
    private const string BrightnessKey = "zemheri_brightness";
    private const string VSyncKey = "zemheri_vsync";
    private const string FpsLimitKey = "zemheri_fps_limit";
    private const string FullscreenKey = "zemheri_fullscreen";
    private const string QualityKey = "zemheri_quality";
    private const string ResWidthKey = "zemheri_res_w";
    private const string ResHeightKey = "zemheri_res_h";

    public static event Action SettingsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        SettingsChanged = null;
        _reducedFlashingCache = -1;
        _storyModeCache = -1;
    }

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 1f);
        set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); Notify(); }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxVolumeKey, 1f);
        set { float v = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxVolumeKey, v); AudioRouting.SetBusVolume(AudioRouting.Bus.Sfx, v); Notify(); }
    }

    public static float VoiceVolume
    {
        get => PlayerPrefs.GetFloat(VoiceVolumeKey, 1f);
        set { float v = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VoiceVolumeKey, v); AudioRouting.SetBusVolume(AudioRouting.Bus.Voice, v); Notify(); }
    }

    public static float AmbienceVolume
    {
        get => PlayerPrefs.GetFloat(AmbienceVolumeKey, 1f);
        set { float v = Mathf.Clamp01(value); PlayerPrefs.SetFloat(AmbienceVolumeKey, v); AudioRouting.SetBusVolume(AudioRouting.Bus.Ambience, v); Notify(); }
    }

    /// <summary>The theme of the menu and of the endings. The night itself has no music.</summary>
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicVolumeKey, 0.8f);
        set { float v = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicVolumeKey, v); AudioRouting.SetBusVolume(AudioRouting.Bus.Music, v); Notify(); }
    }

    /// <summary>Multiplier on the base look speed (0.3 - 2).</summary>
    public static float Sensitivity
    {
        get => PlayerPrefs.GetFloat(SensitivityKey, 1f);
        set { PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, 0.3f, 2f)); Notify(); }
    }

    public static string Language
    {
        // First launch follows the system language (Turkish PCs start in Turkish); any saved choice wins.
        get => PlayerPrefs.GetString(LocaleKey, Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en");
        set { PlayerPrefs.SetString(LocaleKey, value); ApplyLanguage(); Notify(); }
    }

    /// <summary>
    /// Voice language choice: "tr" or "en" when the player picked one, otherwise "match" (Auto: follow the text
    /// language, with Turkish as the fallback for lines that have no dub). Setting anything else clears the choice.
    /// </summary>
    public static string VoiceMode
    {
        get
        {
            string saved = PlayerPrefs.GetString(VoiceModeKey, string.Empty);
            return saved == "tr" || saved == "en" ? saved : LocalizedAudio.MatchTextLanguage;
        }
        set
        {
            if (value == "tr" || value == "en") PlayerPrefs.SetString(VoiceModeKey, value);
            else PlayerPrefs.DeleteKey(VoiceModeKey);
            Notify();
        }
    }

    /// <summary>Locale code the voices should be played in ("tr" or "en"), with Auto resolved.</summary>
    public static string VoiceLocale
    {
        get
        {
            string mode = VoiceMode;
            return mode == LocalizedAudio.MatchTextLanguage ? Language : mode;
        }
    }

    /// <summary>
    /// Accessibility toggle for Turkish spoken dialogue subtitles (default OFF in Turkish).
    /// When English is selected, subtitles are always forced ON regardless of this setting.
    /// </summary>
    public static bool SubtitlesEnabled
    {
        get => PlayerPrefs.GetInt(SubtitlesKey, 0) == 1;
        set { PlayerPrefs.SetInt(SubtitlesKey, value ? 1 : 0); Notify(); }
    }

    /// <summary>
    /// The short lines that teach the controls (default on). Prompts on the things themselves stay either way: without
    /// them there is no telling what can be used.
    /// </summary>
    public static bool Hints
    {
        get => PlayerPrefs.GetInt(HintsKey, 1) == 1;
        set { PlayerPrefs.SetInt(HintsKey, value ? 1 : 0); Notify(); }
    }

    /// <summary>Pages are set in plain print instead of their owners' handwriting.</summary>
    public static bool PlainPages
    {
        get => PlayerPrefs.GetInt(PlainPagesKey, 0) == 1;
        set { PlayerPrefs.SetInt(PlainPagesKey, value ? 1 : 0); Notify(); }
    }

    public static bool InvertY
    {
        get => PlayerPrefs.GetInt(InvertYKey, 0) == 1;
        set { PlayerPrefs.SetInt(InvertYKey, value ? 1 : 0); Notify(); }
    }

    /// <summary>Motion-sickness accessibility: disables camera head bob and reduces hand shake.</summary>
    public static bool ReducedMotion
    {
        get => PlayerPrefs.GetInt(ReducedMotionKey, 0) == 1;
        set { PlayerPrefs.SetInt(ReducedMotionKey, value ? 1 : 0); Notify(); }
    }

    // Read every frame by lights and the flashlight, so the PlayerPrefs value is cached.
    private static int _reducedFlashingCache = -1;

    /// <summary>
    /// Photosensitivity accessibility: softens lamp/flashlight flicker and removes the hard blackout dips.
    /// Independent of <see cref="ReducedMotion"/> (head bob / hand shake).
    /// </summary>
    public static bool ReducedFlashing
    {
        get
        {
            if (_reducedFlashingCache < 0) _reducedFlashingCache = PlayerPrefs.GetInt(ReducedFlashingKey, 0);
            return _reducedFlashingCache == 1;
        }
        set
        {
            _reducedFlashingCache = value ? 1 : 0;
            PlayerPrefs.SetInt(ReducedFlashingKey, _reducedFlashingCache);
            Notify();
        }
    }

    private static int _storyModeCache = -1;   // the stove asks every frame

    /// <summary>
    /// For players who are here for the story: hunts come less often and are announced earlier, being caught never
    /// restarts the act, the stove burns slower and the last questions wait longer. The story itself is the same.
    /// </summary>
    public static bool StoryMode
    {
        get
        {
            if (_storyModeCache < 0) _storyModeCache = PlayerPrefs.GetInt(StoryModeKey, 0);
            return _storyModeCache == 1;
        }
        set
        {
            _storyModeCache = value ? 1 : 0;
            PlayerPrefs.SetInt(StoryModeKey, _storyModeCache);
            Notify();
        }
    }

    /// <summary>When true, one press of Crouch toggles crouching instead of requiring the key to be held.</summary>
    public static bool ToggleCrouch
    {
        get => PlayerPrefs.GetInt(ToggleCrouchKey, 0) == 1;
        set { PlayerPrefs.SetInt(ToggleCrouchKey, value ? 1 : 0); Notify(); }
    }

    /// <summary>When true, one press of Sprint toggles running (it stops when you stop moving forward).</summary>
    public static bool ToggleSprint
    {
        get => PlayerPrefs.GetInt(ToggleSprintKey, 0) == 1;
        set { PlayerPrefs.SetInt(ToggleSprintKey, value ? 1 : 0); Notify(); }
    }

    /// <summary>Subtitle size step: 0 = normal, 1 = large, 2 = extra large.</summary>
    public static int SubtitleSize
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(SubtitleSizeKey, 0), 0, 2);
        set { PlayerPrefs.SetInt(SubtitleSizeKey, Mathf.Clamp(value, 0, 2)); Notify(); }
    }

    /// <summary>Font scale for the current <see cref="SubtitleSize"/> step.</summary>
    public static float SubtitleScale => SubtitleSize == 2 ? 1.6f : SubtitleSize == 1 ? 1.3f : 1f;

    /// <summary>Gamepad rumble for heartbeat, knocks and scares (default on; no effect without a gamepad).</summary>
    public static bool Haptics
    {
        get => PlayerPrefs.GetInt(HapticsKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(HapticsKey, value ? 1 : 0);
            if (!value) HapticsService.Stop();
            Notify();
        }
    }

    /// <summary>True once the player confirmed the one-time "Before you begin" screen (or already had a save).</summary>
    public static bool FirstRunDone
    {
        get => PlayerPrefs.GetInt(FirstRunDoneKey, 0) == 1;
        set { PlayerPrefs.SetInt(FirstRunDoneKey, value ? 1 : 0); }
    }

    /// <summary>Vertical field of view in degrees (60..95).</summary>
    public static float FieldOfView
    {
        get => PlayerPrefs.GetFloat(FovKey, 70f);
        set { PlayerPrefs.SetFloat(FovKey, Mathf.Clamp(value, 60f, 95f)); Notify(); }
    }

    /// <summary>Post-exposure brightness offset in EV (-0.8 .. +1.4, default 0).</summary>
    public static float Brightness
    {
        get => PlayerPrefs.GetFloat(BrightnessKey, 0f);
        set { PlayerPrefs.SetFloat(BrightnessKey, Mathf.Clamp(value, -0.8f, 1.4f)); ApplyBrightness(); Notify(); }
    }

    public static bool VSync
    {
        get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
        set { PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0); ApplyFramePacing(); Notify(); }
    }

    /// <summary>Target FPS cap (0 = unlimited, or 60 / 120 / 144).</summary>
    public static int FpsLimit
    {
        get => PlayerPrefs.GetInt(FpsLimitKey, 0);
        set { PlayerPrefs.SetInt(FpsLimitKey, Mathf.Max(0, value)); ApplyFramePacing(); Notify(); }
    }

    public static FullScreenMode ScreenMode
    {
        get => (FullScreenMode)PlayerPrefs.GetInt(FullscreenKey, (int)FullScreenMode.FullScreenWindow);
        set
        {
            PlayerPrefs.SetInt(FullscreenKey, (int)value);
            if (!Application.isMobilePlatform) Screen.fullScreenMode = value;
            Notify();
        }
    }

    public static int QualityLevel
    {
        get => PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel());
        set
        {
            int clamped = Mathf.Clamp(value, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            PlayerPrefs.SetInt(QualityKey, clamped);
            QualitySettings.SetQualityLevel(clamped, true);
            ApplyFramePacing();   // the quality level brings a vSync setting of its own
            ApplyCameraAntialiasing(clamped);
            Notify();
        }
    }

    public static void SetResolution(int width, int height)
    {
        if (width < 640 || height < 480) return;
        PlayerPrefs.SetInt(ResWidthKey, width);
        PlayerPrefs.SetInt(ResHeightKey, height);
        if (!Application.isMobilePlatform) Screen.SetResolution(width, height, ScreenMode);
        Notify();
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
        AudioRouting.SetBusVolume(AudioRouting.Bus.Sfx, SfxVolume);
        AudioRouting.SetBusVolume(AudioRouting.Bus.Voice, VoiceVolume);
        AudioRouting.SetBusVolume(AudioRouting.Bus.Ambience, AmbienceVolume);
        AudioRouting.SetBusVolume(AudioRouting.Bus.Music, MusicVolume);
        ApplyLanguage();
        ApplyBrightness();

        if (PlayerPrefs.HasKey(QualityKey))
        {
            int q = Mathf.Clamp(QualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (QualitySettings.GetQualityLevel() != q) QualitySettings.SetQualityLevel(q, true);
        }
        ApplyFramePacing();
        ApplyCameraAntialiasing(QualitySettings.GetQualityLevel());

        if (!Application.isMobilePlatform)
        {
            if (PlayerPrefs.HasKey(ResWidthKey) && PlayerPrefs.HasKey(ResHeightKey))
            {
                int w = PlayerPrefs.GetInt(ResWidthKey, Screen.width);
                int h = PlayerPrefs.GetInt(ResHeightKey, Screen.height);
                if (w >= 640 && h >= 480 && (Screen.width != w || Screen.height != h || Screen.fullScreenMode != ScreenMode))
                    Screen.SetResolution(w, h, ScreenMode);
            }
            else if (PlayerPrefs.HasKey(FullscreenKey) && Screen.fullScreenMode != ScreenMode)
            {
                Screen.fullScreenMode = ScreenMode;
            }
        }
        Notify();
    }

    public static void ApplyCameraAntialiasing(int qualityIndex)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
        if (data == null) return;

        string tier = qualityIndex >= 0 && qualityIndex < QualitySettings.names.Length
            ? QualitySettings.names[qualityIndex]
            : string.Empty;

        if (tier.Equals("Mobile", StringComparison.OrdinalIgnoreCase))
        {
            data.antialiasing = AntialiasingMode.None;
        }
        else if (tier.Equals("Low", StringComparison.OrdinalIgnoreCase))
        {
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        }
        else if (tier.Equals("Medium", StringComparison.OrdinalIgnoreCase))
        {
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
        }
        else if (tier.Equals("Ultra", StringComparison.OrdinalIgnoreCase))
        {
            // URP disables TAA (and logs a warning every frame) while MSAA is on, and the Ultra asset
            // ships with MSAA. Use SMAA on top of it in that case so the camera setting is really honoured.
            var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool msaaOn = urpAsset != null && urpAsset.msaaSampleCount > 1;
            if (msaaOn)
            {
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
            else
            {
                data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            }
        }
        else
        {
            // High / PC default
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }

    public static void ApplyBrightness()
    {
        float ev = Brightness;
        Volume[] volumes = UnityEngine.Object.FindObjectsByType<Volume>();
        for (int i = 0; i < volumes.Length; i++)
        {
            Volume vol = volumes[i];
            // Only the scene's authored grading volumes (asset profile). Effect volumes built at runtime
            // (e.g. BloodCoughEffect) leave exposure alone and inherit it, so they must not get an
            // exposure override of their own or they would pull the grade's base EV toward zero.
            if (vol == null || !vol.isGlobal || vol.sharedProfile == null || vol.profile == null) continue;
            float baseEv = 0f;
            if (vol.sharedProfile.TryGet(out ColorAdjustments sharedCa)
                && sharedCa.postExposure.overrideState)
            {
                baseEv = sharedCa.postExposure.value;
            }
            if (!vol.profile.TryGet(out ColorAdjustments ca))
                ca = vol.profile.Add<ColorAdjustments>(false);   // false: override exposure only, not contrast/saturation
            ca.postExposure.overrideState = true;
            ca.postExposure.value = baseEv + ev;
        }
    }

    private static void ApplyFramePacing()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        Application.targetFrameRate = VSync ? -1 : (FpsLimit > 0 ? FpsLimit : -1);
    }

    private static void ApplyLanguage()
    {
        string code = Language;
        var initOp = LocalizationSettings.InitializationOperation;
        if (!initOp.IsDone) initOp.WaitForCompletion();
        if (LocalizationSettings.AvailableLocales == null) return;
        foreach (var l in LocalizationSettings.AvailableLocales.Locales)
            if (l.Identifier.Code == code) { LocalizationSettings.SelectedLocale = l; return; }
    }

    private static void Notify() => SettingsChanged?.Invoke();

    public static void Save() => PlayerPrefs.Save();
}
