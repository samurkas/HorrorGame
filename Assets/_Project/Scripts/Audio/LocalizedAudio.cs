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

    public AudioClip Resolve(AudioClip fallbackClip, string localeCode)
    {
        if (_overrides != null && !string.IsNullOrEmpty(localeCode))
        {
            for (int i = 0; i < _overrides.Count; i++)
            {
                LocaleAudioEntry entry = _overrides[i];
                if (entry.Clip != null && string.Equals(entry.LocaleCode, localeCode, StringComparison.OrdinalIgnoreCase))
                    return entry.Clip;
            }
        }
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

    /// <summary>True when voice audio is in a different language than the player's UI text.</summary>
    public static bool RequiresSubtitlesForTranslation =>
        !string.Equals(ActiveVoiceLocale, GameSettings.Language, StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns the clip for the active voice locale, falling back to the authentic TR clip.</summary>
    public static AudioClip Resolve(AudioClip defaultClip, LocalizedVoiceClip localized = null)
    {
        if (localized == null) return defaultClip;
        return localized.Resolve(defaultClip, ActiveVoiceLocale);
    }
}
