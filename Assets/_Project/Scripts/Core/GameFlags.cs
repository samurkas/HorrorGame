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

    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}
