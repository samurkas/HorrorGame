using UnityEngine.Localization.Settings;

/// <summary>
/// Tiny wrapper over Unity Localization. Any player-visible string stored in data or code may be
/// written as "#some.key"; <see cref="T"/> resolves it from the "Game" string table in the active
/// locale. Strings that do not start with '#' pass through unchanged (useful for placeholders).
/// Source of truth for the texts: Assets/_Project/Localization/Strings.tsv.
/// </summary>
public static class Loc
{
    public const string Table = "Game";

    public static string T(string textOrKey)
    {
        if (string.IsNullOrEmpty(textOrKey) || textOrKey[0] != '#') return textOrKey;
        var db = LocalizationSettings.StringDatabase;
        if (db == null) return textOrKey;
        var op = db.GetLocalizedStringAsync(Table, textOrKey.Substring(1));
        string result = op.IsDone ? op.Result : op.WaitForCompletion();
        return string.IsNullOrEmpty(result) ? textOrKey : result;
    }
}
