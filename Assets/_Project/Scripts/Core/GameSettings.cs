using UnityEngine;
using UnityEngine.Localization.Settings;

/// <summary>
/// Player options stored in PlayerPrefs (volume, look sensitivity, language). Methods only, no static
/// state, so it is safe with domain reload disabled. Call <see cref="Apply"/> once per scene start.
/// </summary>
public static class GameSettings
{
    private const string VolumeKey = "zemheri_volume";
    private const string SensitivityKey = "zemheri_sensitivity";
    private const string LocaleKey = "zemheri_locale";   // "en" or "tr"

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 1f);
        set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); }
    }

    /// <summary>Multiplier on the base look speed (0.3 - 2).</summary>
    public static float Sensitivity
    {
        get => PlayerPrefs.GetFloat(SensitivityKey, 1f);
        set => PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, 0.3f, 2f));
    }

    public static string Language
    {
        get => PlayerPrefs.GetString(LocaleKey, "en");
        set { PlayerPrefs.SetString(LocaleKey, value); ApplyLanguage(); }
    }

    public static void Apply()
    {
        AudioListener.volume = Volume;
        ApplyLanguage();
    }

    private static void ApplyLanguage()
    {
        string code = Language;
        foreach (var l in LocalizationSettings.AvailableLocales.Locales)
            if (l.Identifier.Code == code) { LocalizationSettings.SelectedLocale = l; return; }
    }

    public static void Save() => PlayerPrefs.Save();
}
