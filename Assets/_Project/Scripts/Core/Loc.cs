using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// Tiny wrapper over Unity Localization. Any player-visible string stored in data or code may be
/// written as "#some.key"; <see cref="T"/> resolves it from the "Game" string table in the active
/// locale. Strings that do not start with '#' pass through unchanged (useful for placeholders).
/// Source of truth for the texts: Assets/_Project/Localization/Strings.txt.
/// </summary>
[NoAutoStaticsCleanup]
public static class Loc
{
    public const string Table = "Game";

    // Resolved text per key for one locale. Interaction prompts and the phone screen call T() every
    // frame; without this cache each call starts a localization operation and allocates garbage.
    // The cache remembers which locale it was filled for and empties itself when the language changes.
    // (Clearing it from the SelectedLocaleChanged event instead would race with UI scripts that refresh
    // their labels from the same event and could still read the old language.)
    private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
    private static Locale _cacheLocale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        Cache.Clear();
        _cacheLocale = null;
    }

    public static string T(string textOrKey)
    {
        if (string.IsNullOrEmpty(textOrKey) || textOrKey[0] != '#') return textOrKey;
        var db = LocalizationSettings.StringDatabase;
        if (db == null) return textOrKey;

        Locale locale = LocalizationSettings.SelectedLocale;
        if (!ReferenceEquals(locale, _cacheLocale))
        {
            Cache.Clear();
            _cacheLocale = locale;
        }
        if (Cache.TryGetValue(textOrKey, out string cached)) return cached;

        var op = db.GetLocalizedStringAsync(Table, textOrKey.Substring(1));
        string result = op.IsDone ? op.Result : op.WaitForCompletion();
        if (string.IsNullOrEmpty(result)) return textOrKey;   // never cache a miss: the table may still be loading

        Cache[textOrKey] = result;
        return result;
    }
}
