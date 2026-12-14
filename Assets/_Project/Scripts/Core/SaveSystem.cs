using System;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Steam Cloud compatible JSON save store (<c>Application.persistentDataPath/save.json</c>).
/// Separates run progress (night index + active story flags) from persistent profile data
/// (unlocked endings + collected Village Cards) so starting a new game preserves player achievements
/// and collection history. Uses atomic write-then-replace and migrates legacy PlayerPrefs saves.
/// </summary>
[NoAutoStaticsCleanup]
public static class SaveSystem
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "House_Blockout";
    public const string NightIndexKey = "zemheri_night_index";

    private const string LegacyFlagsKey = "zemheri_flags";
    private const string LegacyNightFlagsKey = "zemheri_flags_night";
    private static readonly int[] DefaultNightNumbers = { 1, 3, 7, 11, 12 };

    [Serializable]
    private class SaveData
    {
        public int SchemaVersion = 1;
        public int NightIndex;
        public List<string> Flags = new List<string>();
        public List<string> NightStartFlags = new List<string>();
        public List<string> UnlockedEndings = new List<string>();
        public List<string> CollectedCards = new List<string>();
        public int[] NightNumbers;
    }

    private static SaveData _data;
    private static HashSet<string> _flagSet;
    private static HashSet<string> _endingSet;
    private static HashSet<string> _cardSet;

    public static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        _data = null;
        _flagSet = null;
        _endingSet = null;
        _cardSet = null;
    }

    public static int NightIndex
    {
        get { EnsureLoaded(); return _data.NightIndex; }
    }

    public static bool HasSave
    {
        get { EnsureLoaded(); return _data.NightIndex > 0 || _flagSet.Count > 0; }
    }

    public static IReadOnlyList<string> UnlockedEndings
    {
        get { EnsureLoaded(); return _data.UnlockedEndings; }
    }

    public static IReadOnlyList<string> CollectedCards
    {
        get { EnsureLoaded(); return _data.CollectedCards; }
    }

    public static void SetNightIndex(int index)
    {
        EnsureLoaded();
        _data.NightIndex = Mathf.Max(0, index);
        WriteAtomic();
    }

    /// <summary>Caches the story night numbers from NightManager's NightData list.</summary>
    public static void RegisterNightNumbers(IReadOnlyList<NightData> nights)
    {
        EnsureLoaded();
        if (nights == null || nights.Count == 0) return;
        int[] nums = new int[nights.Count];
        bool changed = _data.NightNumbers == null || _data.NightNumbers.Length != nights.Count;
        for (int i = 0; i < nights.Count; i++)
        {
            nums[i] = nights[i] != null ? nights[i].NightNumber : (i + 1);
            if (!changed && _data.NightNumbers[i] != nums[i]) changed = true;
        }
        if (changed)
        {
            _data.NightNumbers = nums;
            WriteAtomic();
        }
    }

    /// <summary>Story night number (derived from NightData list) for the saved index.</summary>
    public static int NightNumber()
    {
        EnsureLoaded();
        int[] numbers = (_data.NightNumbers != null && _data.NightNumbers.Length > 0)
            ? _data.NightNumbers
            : DefaultNightNumbers;
        return numbers[Mathf.Clamp(_data.NightIndex, 0, numbers.Length - 1)];
    }

    /// <summary>Resets only current run progress; persistent unlocked endings and cards remain intact.</summary>
    public static void NewGame()
    {
        EnsureLoaded();
        _data.NightIndex = 0;
        _data.Flags.Clear();
        _data.NightStartFlags.Clear();
        _flagSet.Clear();
        WriteAtomic();
    }

    /// <summary>Records an ending id in persistent profile data.</summary>
    public static void RecordEnding(string endingId)
    {
        if (string.IsNullOrEmpty(endingId)) return;
        EnsureLoaded();
        if (_endingSet.Add(endingId))
        {
            _data.UnlockedEndings.Add(endingId);
            WriteAtomic();
        }
    }

    public static bool HasUnlockedEnding(string endingId)
    {
        if (string.IsNullOrEmpty(endingId)) return false;
        EnsureLoaded();
        return _endingSet.Contains(endingId);
    }

    /// <summary>Records a collected Village Card id in persistent profile data.</summary>
    public static void RecordCard(string cardFlag)
    {
        if (string.IsNullOrEmpty(cardFlag)) return;
        EnsureLoaded();
        if (_cardSet.Add(cardFlag))
        {
            _data.CollectedCards.Add(cardFlag);
            WriteAtomic();
        }
    }

    // ---------- Internal flag storage used by GameFlags ----------

    internal static bool AnyFlags()
    {
        EnsureLoaded();
        return _flagSet.Count > 0;
    }

    internal static bool HasFlag(string id)
    {
        if (string.IsNullOrEmpty(id)) return true;
        EnsureLoaded();
        return _flagSet.Contains(id);
    }

    internal static void SetFlag(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        EnsureLoaded();
        if (!_flagSet.Add(id)) return;
        _data.Flags.Add(id);
        if (id.StartsWith("card_", StringComparison.Ordinal) && _cardSet.Add(id))
            _data.CollectedCards.Add(id);
        WriteAtomic();
    }

    internal static void SnapshotNightStartFlags()
    {
        EnsureLoaded();
        _data.NightStartFlags.Clear();
        _data.NightStartFlags.AddRange(_data.Flags);
        WriteAtomic();
    }

    internal static void RestoreNightStartFlags()
    {
        EnsureLoaded();
        _data.Flags.Clear();
        _data.Flags.AddRange(_data.NightStartFlags);
        RebuildSets();
        WriteAtomic();
    }

    internal static void ClearRunFlags()
    {
        EnsureLoaded();
        _data.Flags.Clear();
        _data.NightStartFlags.Clear();
        _flagSet.Clear();
        WriteAtomic();
    }

    // ---------- Persistence ----------

    private static void EnsureLoaded()
    {
        if (_data != null) return;
        _data = new SaveData();

        string path = SavePath;
        bool loadedFromDisk = false;
        if (File.Exists(path))
        {
            try
            {
                string json = File.ReadAllText(path);
                SaveData parsed = JsonUtility.FromJson<SaveData>(json);
                if (parsed != null)
                {
                    _data = parsed;
                    EnsureListsNonNull(_data);
                    loadedFromDisk = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSystem] Could not read save.json, falling back cleanly: " + e.Message);
            }
        }

        if (!loadedFromDisk)
        {
            MigrateFromLegacyPlayerPrefs();
        }

        RebuildSets();
    }

    private static void EnsureListsNonNull(SaveData d)
    {
        if (d.Flags == null) d.Flags = new List<string>();
        if (d.NightStartFlags == null) d.NightStartFlags = new List<string>();
        if (d.UnlockedEndings == null) d.UnlockedEndings = new List<string>();
        if (d.CollectedCards == null) d.CollectedCards = new List<string>();
    }

    private static void MigrateFromLegacyPlayerPrefs()
    {
        bool hadLegacy = PlayerPrefs.HasKey(NightIndexKey) || PlayerPrefs.HasKey(LegacyFlagsKey);
        if (!hadLegacy) return;

        _data.NightIndex = Mathf.Max(0, PlayerPrefs.GetInt(NightIndexKey, 0));
        ParsePipeFlags(PlayerPrefs.GetString(LegacyFlagsKey, string.Empty), _data.Flags);
        ParsePipeFlags(PlayerPrefs.GetString(LegacyNightFlagsKey, string.Empty), _data.NightStartFlags);

        for (int i = 0; i < _data.Flags.Count; i++)
        {
            string f = _data.Flags[i];
            if (f.StartsWith("card_", StringComparison.Ordinal) && !_data.CollectedCards.Contains(f))
                _data.CollectedCards.Add(f);
        }

        RebuildSets();
        WriteAtomic();
    }

    private static void ParsePipeFlags(string raw, List<string> target)
    {
        if (string.IsNullOrEmpty(raw)) return;
        string[] parts = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
            if (!target.Contains(parts[i])) target.Add(parts[i]);
    }

    private static void RebuildSets()
    {
        _flagSet = new HashSet<string>(_data.Flags);
        _endingSet = new HashSet<string>(_data.UnlockedEndings);
        _cardSet = new HashSet<string>(_data.CollectedCards);
    }

    private static void WriteAtomic()
    {
        try
        {
            string path = SavePath;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string tmp = path + ".tmp";
            string json = JsonUtility.ToJson(_data, true);
            File.WriteAllText(tmp, json);

            if (File.Exists(path))
                File.Replace(tmp, path, null);
            else
                File.Move(tmp, path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Failed to write save.json: " + e.Message);
        }
    }
}
