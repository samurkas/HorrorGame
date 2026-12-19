using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// Builds the Unity Localization setup (locales, settings, "Game" string table) from
/// Assets/_Project/Localization/Strings.txt. Safe to re-run: existing keys are updated in place.
/// </summary>
public static class LocalizationBuilder
{
    private const string Dir = "Assets/_Project/Localization";
    private const string StringsFile = Dir + "/Strings.txt";

    [MenuItem("Zemheri/Build/Localization Tables")]
    public static void Build()
    {
        Locale en = EnsureLocale("en");
        Locale tr = EnsureLocale("tr");
        EnsureSettings();

        StringTableCollection coll = LocalizationEditorSettings.GetStringTableCollection(Loc.Table);
        if (coll == null) coll = LocalizationEditorSettings.CreateStringTableCollection(Loc.Table, Dir + "/Tables");

        StringTable tEn = coll.GetTable(en.Identifier) as StringTable;
        StringTable tTr = coll.GetTable(tr.Identifier) as StringTable;
        if (tEn == null) tEn = coll.AddNewTable(en.Identifier) as StringTable;
        if (tTr == null) tTr = coll.AddNewTable(tr.Identifier) as StringTable;

        int count = 0;
        foreach (string raw in File.ReadAllLines(StringsFile))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            string[] p = line.Split('|');
            if (p.Length < 3) { Debug.LogWarning("[Localization] Bad line: " + line); continue; }
            string key = p[0].Trim();
            Set(coll, tEn, key, Unescape(p[1]));
            Set(coll, tTr, key, Unescape(p[2]));
            count++;
        }

        EditorUtility.SetDirty(coll.SharedData);
        EditorUtility.SetDirty(tEn);
        EditorUtility.SetDirty(tTr);
        // Save only the localization assets: AssetDatabase.SaveAssets() would also write every other
        // asset that happens to be dirty in the open Editor (it once flushed half-validated materials).
        AssetDatabase.SaveAssetIfDirty(coll);
        AssetDatabase.SaveAssetIfDirty(coll.SharedData);
        AssetDatabase.SaveAssetIfDirty(tEn);
        AssetDatabase.SaveAssetIfDirty(tTr);
        Debug.Log("[Localization] Table '" + Loc.Table + "' updated with " + count + " keys.");
    }

    private static string Unescape(string s) => s.Trim().Replace("\\n", "\n");

    private static void Set(StringTableCollection coll, StringTable table, string key, string value)
    {
        if (coll.SharedData.GetEntry(key) == null) coll.SharedData.AddKey(key);
        StringTableEntry e = table.GetEntry(key) ?? table.AddEntry(key, value);
        e.Value = value;
    }

    private static Locale EnsureLocale(string code)
    {
        string path = Dir + "/Locales/" + code + ".asset";
        Locale l = AssetDatabase.LoadAssetAtPath<Locale>(path);
        if (l != null) return l;
        Directory.CreateDirectory(Dir + "/Locales");
        l = Locale.CreateLocale(new LocaleIdentifier(code));
        AssetDatabase.CreateAsset(l, path);
        LocalizationEditorSettings.AddLocale(l);
        return l;
    }

    private static void EnsureSettings()
    {
        if (LocalizationEditorSettings.ActiveLocalizationSettings != null) return;
        LocalizationSettings s = ScriptableObject.CreateInstance<LocalizationSettings>();
        AssetDatabase.CreateAsset(s, Dir + "/Localization Settings.asset");
        LocalizationEditorSettings.ActiveLocalizationSettings = s;

        // English by default (CLAUDE.md), saved player choice first; never the OS language.
        var selectors = s.GetStartupLocaleSelectors();
        selectors.Clear();
        selectors.Add(new PlayerPrefLocaleSelector());
        selectors.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("en") });
        EditorUtility.SetDirty(s);
    }

    [MenuItem("Zemheri/Debug/Language Turkish")]
    private static void SetTr() => SetLocale("tr");

    [MenuItem("Zemheri/Debug/Language English")]
    private static void SetEn() => SetLocale("en");

    private static void SetLocale(string code)
    {
        Locale l = AssetDatabase.LoadAssetAtPath<Locale>(Dir + "/Locales/" + code + ".asset");
        if (l != null) LocalizationSettings.SelectedLocale = l;
    }
}
