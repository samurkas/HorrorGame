using UnityEngine;

/// <summary>
/// Story flags that persist between nights (clues read, rituals done). Stored as one PlayerPrefs
/// string "|a|b|". Methods only, no static state. Cleared together with the night index on reset.
/// </summary>
public static class GameFlags
{
    private const string Key = "zemheri_flags";

    public static bool Any() => PlayerPrefs.GetString(Key, string.Empty).Length > 1;

    public static bool Has(string id)
    {
        if (string.IsNullOrEmpty(id)) return true;
        return PlayerPrefs.GetString(Key, string.Empty).Contains("|" + id + "|");
    }

    public static void Set(string id)
    {
        if (string.IsNullOrEmpty(id) || Has(id)) return;
        string s = PlayerPrefs.GetString(Key, string.Empty);
        if (s.Length == 0) s = "|";
        PlayerPrefs.SetString(Key, s + id + "|");
        PlayerPrefs.Save();
    }

    private const string NightKey = "zemheri_flags_night";

    /// <summary>Remembers the flags as they were when the night began (used to undo a failed night).</summary>
    public static void SnapshotNightStart() => PlayerPrefs.SetString(NightKey, PlayerPrefs.GetString(Key, string.Empty));

    /// <summary>Puts the flags back to the start of the current night, so a retry starts from a clean state.</summary>
    public static void RestoreNightStart()
    {
        if (!PlayerPrefs.HasKey(NightKey)) return;
        PlayerPrefs.SetString(Key, PlayerPrefs.GetString(NightKey, string.Empty));
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.DeleteKey(NightKey);
        PlayerPrefs.Save();
    }
}
