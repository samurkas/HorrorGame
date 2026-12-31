using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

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
    private static int _cacheKeys;   // KeyBindings.Version the cached texts were written for

    // Base key -> key to show on a gamepad / touch screen. Shared table data is the same for every
    // locale, so these never need clearing on a language change.
    private static readonly Dictionary<string, string> PadKeys = new Dictionary<string, string>();
    private static readonly Dictionary<string, string> TouchKeys = new Dictionary<string, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        Cache.Clear();
        _cacheLocale = null;
        PadKeys.Clear();
        TouchKeys.Clear();
    }

    public static string T(string textOrKey)
    {
        if (string.IsNullOrEmpty(textOrKey) || textOrKey[0] != '#') return textOrKey;
        var db = LocalizationSettings.StringDatabase;
        if (db == null) return textOrKey;

        Locale locale = LocalizationSettings.SelectedLocale;
        if (!ReferenceEquals(locale, _cacheLocale) || _cacheKeys != KeyBindings.Version)
        {
            Cache.Clear();
            _cacheLocale = locale;
            _cacheKeys = KeyBindings.Version;
        }
        if (Cache.TryGetValue(textOrKey, out string cached)) return cached;

        var op = db.GetLocalizedStringAsync(Table, textOrKey.Substring(1));
        string result = op.IsDone ? op.Result : op.WaitForCompletion();
        if (string.IsNullOrEmpty(result)) return textOrKey;   // never cache a miss: the table may still be loading

        result = KeyBindings.FillIn(result);
        Cache[textOrKey] = result;
        return result;
    }

    /// <summary>
    /// For texts that name keys (tutorial hints, the code lock footer): returns the ".pad" or ".touch"
    /// variant of a "#key" when the player is on a gamepad or touch screen and Strings.txt defines that
    /// variant, otherwise the key unchanged. Pass the result to <see cref="T"/>.
    /// </summary>
    public static string ForDevice(string key) => ForDevice(key, PlayerInputReader.CurrentDevice);

    public static string ForDevice(string key, InputDeviceKind device)
    {
        if (string.IsNullOrEmpty(key) || key[0] != '#' || device == InputDeviceKind.KeyboardMouse) return key;
        bool pad = device == InputDeviceKind.Gamepad;
        Dictionary<string, string> known = pad ? PadKeys : TouchKeys;
        if (known.TryGetValue(key, out string resolved)) return resolved;
        string variant = key + (pad ? ".pad" : ".touch");
        // Asking T() for a missing key would show Unity's "No translation found" text, so look the
        // variant up in the table's key list first.
        var db = LocalizationSettings.StringDatabase;
        if (db == null) return key;
        var op = db.GetTableAsync(Table);
        StringTable table = op.IsDone ? op.Result : op.WaitForCompletion();
        if (table == null || table.SharedData == null) return key;   // not loaded yet: try again next time
        resolved = table.SharedData.Contains(variant.Substring(1)) ? variant : key;
        known[key] = resolved;
        return resolved;
    }
}
