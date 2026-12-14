using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Single locale-to-clip mapping used by <see cref="LocalizedVoiceClip"/>.</summary>
[Serializable]
public struct LocaleAudioEntry
{
    [Tooltip("Locale code matching Unity Localization identifiers, e.g. 'tr' or 'en'.")]
    public string LocaleCode;
    public AudioClip Clip;
}

/// <summary>
/// Optional locale-aware audio override container. Existing Turkish AudioClip fields stay intact as
/// the primary authentic fallback when no override exists for the active voice locale.
/// </summary>
[Serializable]
public class LocalizedVoiceClip
{
    [SerializeField] private List<LocaleAudioEntry> _overrides = new List<LocaleAudioEntry>();

    public IReadOnlyList<LocaleAudioEntry> Overrides => _overrides;

    public AudioClip Resolve(AudioClip fallbackClip, string localeCode) => Resolve(fallbackClip, localeCode, out _);

    public AudioClip Resolve(AudioClip fallbackClip, string localeCode, out string resolvedLocale)
    {
        if (_overrides != null && !string.IsNullOrEmpty(localeCode))
        {
            for (int i = 0; i < _overrides.Count; i++)
            {
                LocaleAudioEntry entry = _overrides[i];
                if (entry.Clip != null && string.Equals(entry.LocaleCode, localeCode, StringComparison.OrdinalIgnoreCase))
                {
                    resolvedLocale = entry.LocaleCode;
                    return entry.Clip;
                }
            }
        }
        resolvedLocale = fallbackClip != null ? LocalizedAudio.AuthenticTurkish : string.Empty;
        return fallbackClip;
    }
}

/// <summary>
/// Resolves spoken dialogue clips according to <see cref="GameSettings.VoiceMode"/>.
/// Defaults to authentic Turkish voice acting paired with localized subtitles; when future dubs are
/// added to <see cref="LocalizedVoiceClip"/>, switching the setting uses them automatically.
/// </summary>
public static class LocalizedAudio
{
    public const string AuthenticTurkish = "tr";
    public const string MatchTextLanguage = "match";

    /// <summary>Effective locale code for voice playback ("tr" or the active UI text locale).</summary>
    public static string ActiveVoiceLocale =>
        string.Equals(GameSettings.VoiceMode, MatchTextLanguage, StringComparison.OrdinalIgnoreCase)
            ? GameSettings.Language
            : AuthenticTurkish;

    /// <summary>True when UI text is not Turkish, requiring English translation subtitles over authentic Turkish voice.</summary>
    public static bool RequiresSubtitlesForTranslation =>
        !string.Equals(AuthenticTurkish, GameSettings.Language, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Decides whether a spoken dialogue line should display subtitles.
    /// Silent lines (no clip) always show; non-Turkish UI always shows translation subtitles;
    /// Turkish UI respects the player's <see cref="GameSettings.SubtitlesEnabled"/> accessibility toggle (default OFF).
    /// </summary>
    public static bool ShouldShowVoiceSubtitle(string resolvedLocale, bool hasAudioClip)
    {
        if (!hasAudioClip) return true;
        if (RequiresSubtitlesForTranslation) return true;
        if (!string.IsNullOrEmpty(resolvedLocale)
            && !string.Equals(resolvedLocale, GameSettings.Language, StringComparison.OrdinalIgnoreCase))
            return true;
        return GameSettings.SubtitlesEnabled;
    }

    /// <summary>Returns the clip for the active voice locale, falling back to the authentic TR clip.</summary>
    public static AudioClip Resolve(AudioClip defaultClip, LocalizedVoiceClip localized = null) =>
        Resolve(defaultClip, localized, out _);

    /// <summary>Returns the clip and reports the actual locale of the resolved clip ("tr" on fallback).</summary>
    public static AudioClip Resolve(AudioClip defaultClip, LocalizedVoiceClip localized, out string resolvedLocale)
    {
        if (localized != null) return localized.Resolve(defaultClip, ActiveVoiceLocale, out resolvedLocale);
        resolvedLocale = defaultClip != null ? AuthenticTurkish : string.Empty;
        return defaultClip;
    }
}
