using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Steam Cloud compatible JSON save store (<c>Application.persistentDataPath/save.json</c>).
/// Persists unified single-chapter progress (current act, story flags, carried inventory items)
/// separately from persistent profile data (unlocked endings + collected Village Cards + how the last act began).
/// </summary>
[NoAutoStaticsCleanup]
public static class SaveSystem
{
    public const string MenuScene = "MainMenu";
    public const string GameScene = "House_Blockout";
    private const int LastActIndex = 4;
    private static readonly int[] DefaultNightNumbers = { 1, 2, 3, 4, 5 };

    [Serializable]
    private class SaveData
    {
        public int SchemaVersion = 2;
        public int NightIndex;
        public List<string> Flags = new List<string>();
        public List<string> NightStartFlags = new List<string>();
        public List<string> InventoryItemIds = new List<string>();
        public List<string> NightStartInventoryItemIds = new List<string>();
        public List<string> UnlockedEndings = new List<string>();
        public List<string> CollectedCards = new List<string>();
        public int[] NightNumbers;
        public float StoveFuel = -1f;             // below zero: never burned in this run
        public float NightStartStoveFuel = -1f;
        public List<string> OpenDoors = new List<string>();
        public bool HasSpot;                      // where the player last stood with control in their hands
        public Vector3 Spot;
        public float SpotYaw;
        public List<string> LastActFlags = new List<string>();   // how act 5 began; kept after an ending
        public List<string> LastActInventoryItemIds = new List<string>();
        public float LastActStoveFuel = -1f;
    }

    private static SaveData _data;
    private static HashSet<string> _flagSet;
    private static HashSet<string> _endingSet;
    private static HashSet<string> _cardSet;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private static string _testPath;

    /// <summary>For the play bot: from now on the game reads and writes this file, never the player's own save. Null undoes it.</summary>
    public static void UseTestFile(string path)
    {
        _testPath = path;
        ResetDomain();
    }

    public static string SavePath => _testPath ?? Path.Combine(Application.persistentDataPath, "save.json");
#else
    public static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");
#endif

    /// <summary>
    /// The save as it was before the last write (File.Replace keeps it). Read only when save.json exists
    /// but cannot be parsed, so a deleted save is never brought back.
    /// </summary>
    public static string BackupPath => SavePath + ".bak";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _testPath = null;
#endif
        _quitting = false;
        ResetDomain();
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting()
    {
        _quitting = true;
        FinishWriting();
    }

    private static void ResetDomain()
    {
        FinishWriting();
        _data = null;
        _flagSet = null;
        _endingSet = null;
        _cardSet = null;
    }

    /// <summary>
    /// Drops the in-memory copy so the next read loads save.json again. For editor tools that swap the
    /// file underneath the game (the playthrough audit restores the developer's own save this way).
    /// </summary>
    public static void ReloadFromDisk() => ResetDomain();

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

    public static IReadOnlyList<string> SavedInventoryIds
    {
        get { EnsureLoaded(); return _data.InventoryItemIds; }
    }

    // A retry of an act never begins in front of a nearly dead stove, and with no wood in hand it needs more still:
    // finding some takes time.
    private const float RetryFuelFloor = 0.35f;
    private const float RetryFuelFloorNoWood = 0.6f;
    private const string WoodItemId = "Item_Wood";

    /// <summary>How much was left in the stove when the game was last saved, or the given amount in a new run.</summary>
    public static float StoveFuel(float fresh)
    {
        EnsureLoaded();
        return _data.StoveFuel < 0f ? fresh : Mathf.Clamp01(_data.StoveFuel);
    }

    public static void SetStoveFuel(float fuel)
    {
        EnsureLoaded();
        _data.StoveFuel = Mathf.Clamp01(fuel);
        Write();
    }

    /// <summary>True when the named door stood open the last time it moved in this run.</summary>
    public static bool IsDoorOpen(string door)
    {
        EnsureLoaded();
        return _data.OpenDoors.Contains(door);
    }

    public static void SetDoorOpen(string door, bool open)
    {
        if (string.IsNullOrEmpty(door)) return;
        EnsureLoaded();
        if (_data.OpenDoors.Contains(door) == open) return;
        if (open) _data.OpenDoors.Add(door);
        else _data.OpenDoors.Remove(door);
        Write();
    }

    /// <summary>
    /// Keeps where the player stands. In memory only, because it is called several times a second: it reaches the
    /// disk with the next flag, or through <see cref="Flush"/> when the scene is left.
    /// </summary>
    public static void RememberSpot(Vector3 position, float yaw)
    {
        EnsureLoaded();
        _data.HasSpot = true;
        _data.Spot = position;
        _data.SpotYaw = yaw;
    }

    public static bool TryGetSpot(out Vector3 position, out float yaw)
    {
        EnsureLoaded();
        position = _data.Spot;
        yaw = _data.SpotYaw;
        return _data.HasSpot;
    }

    /// <summary>Writes what is only in memory so far, and returns when it is on the disk.</summary>
    public static void Flush()
    {
        if (_data != null) Write();
        FinishWriting();
    }

    // The house as the act found it: every door shut, the player by the front door.
    private static void ForgetHouseState()
    {
        _data.OpenDoors.Clear();
        _data.HasSpot = false;
    }

    public static void SetNightIndex(int index)
    {
        EnsureLoaded();
        _data.NightIndex = Mathf.Max(0, index);
        Write();
    }

    public static void SaveInventoryIds(List<string> itemIds)
    {
        EnsureLoaded();
        _data.InventoryItemIds.Clear();
        if (itemIds != null) _data.InventoryItemIds.AddRange(itemIds);
        Write();
    }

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
            Write();
        }
    }

    /// <summary>Story act/chapter number (1..5) for Continue label.</summary>
    public static int NightNumber()
    {
        EnsureLoaded();
        if (NightManager.SingleChapterMode)
            return Mathf.Clamp(_data.NightIndex + 1, 1, 5);
        int[] numbers = (_data.NightNumbers != null && _data.NightNumbers.Length > 0)
            ? _data.NightNumbers
            : DefaultNightNumbers;
        return numbers[Mathf.Clamp(_data.NightIndex, 0, numbers.Length - 1)];
    }

    /// <summary>Resets only current run progress; persistent unlocked endings and cards remain intact.</summary>
    public static void NewGame()
    {
        EnsureLoaded();
        if (_data.NightIndex >= LastActIndex && _data.NightStartFlags.Count > 0)
        {
            Copy(_data.NightStartFlags, _data.LastActFlags);
            Copy(_data.NightStartInventoryItemIds, _data.LastActInventoryItemIds);
            _data.LastActStoveFuel = _data.NightStartStoveFuel;
        }
        _data.NightIndex = 0;
        _data.Flags.Clear();
        _data.NightStartFlags.Clear();
        _data.InventoryItemIds.Clear();
        _data.NightStartInventoryItemIds.Clear();
        _data.StoveFuel = _data.NightStartStoveFuel = -1f;
        ForgetHouseState();
        _flagSet.Clear();
        Write();
    }

    public static void RecordEnding(string endingId)
    {
        if (string.IsNullOrEmpty(endingId)) return;
        EnsureLoaded();
        if (_endingSet.Add(endingId))
        {
            _data.UnlockedEndings.Add(endingId);
            Write();
        }
    }

    public static bool HasUnlockedEnding(string endingId)
    {
        if (string.IsNullOrEmpty(endingId)) return false;
        EnsureLoaded();
        return _endingSet.Contains(endingId);
    }

    public static void RecordCard(string cardFlag)
    {
        if (string.IsNullOrEmpty(cardFlag)) return;
        EnsureLoaded();
        if (_cardSet.Add(cardFlag))
        {
            _data.CollectedCards.Add(cardFlag);
            Write();
        }
    }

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
        Write();
    }

    internal static void SnapshotNightStartFlags()
    {
        EnsureLoaded();
        // Each act forgives one catch again.
        if (_flagSet.Remove(HuntDirector.CaughtFlag)) _data.Flags.Remove(HuntDirector.CaughtFlag);
        _data.NightStartFlags.Clear();
        _data.NightStartFlags.AddRange(_data.Flags);
        _data.NightStartInventoryItemIds.Clear();
        _data.NightStartInventoryItemIds.AddRange(_data.InventoryItemIds);
        _data.NightStartStoveFuel = _data.StoveFuel;
        Write();
    }

    private static void Copy(List<string> from, List<string> to)
    {
        to.Clear();
        to.AddRange(from);
    }

    /// <summary>True after an ending, until a new run begins: the last act of that run can be played again.</summary>
    public static bool CanReturnToLastAct
    {
        get { EnsureLoaded(); return !HasSave && _data.LastActFlags.Count > 0; }
    }

    /// <summary>Puts the run back to how its last act began, so that another ending does not cost a whole night.</summary>
    public static void ReturnToLastAct()
    {
        if (!CanReturnToLastAct) return;
        _data.NightIndex = LastActIndex;
        Copy(_data.LastActFlags, _data.NightStartFlags);
        Copy(_data.LastActInventoryItemIds, _data.NightStartInventoryItemIds);
        _data.NightStartStoveFuel = _data.LastActStoveFuel;
        RestoreNightStartFlags();
    }

    /// <summary>False until the first act of a run has begun.</summary>
    public static bool HasNightStart
    {
        get { EnsureLoaded(); return _data.NightStartFlags.Count > 0; }
    }

    internal static void RestoreNightStartFlags()
    {
        EnsureLoaded();
        // A retry undoes the act, but not what the player has seen: the intro and the village cards already read.
        List<string> kept = _data.Flags.FindAll(f => f == IntroCinematicPlayer.SeenFlag || f.StartsWith("card_", StringComparison.Ordinal));
        _data.Flags.Clear();
        _data.Flags.AddRange(_data.NightStartFlags);
        foreach (string flag in kept)
            if (!_data.Flags.Contains(flag)) _data.Flags.Add(flag);
        _data.Flags.Remove(HuntDirector.CaughtFlag);   // saves from before the catch was counted per act still hold it
        _data.InventoryItemIds.Clear();
        _data.InventoryItemIds.AddRange(_data.NightStartInventoryItemIds);
        float floor = _data.InventoryItemIds.Contains(WoodItemId) ? RetryFuelFloor : RetryFuelFloorNoWood;
        _data.StoveFuel = _data.NightStartStoveFuel < 0f ? -1f : Mathf.Max(floor, _data.NightStartStoveFuel);
        ForgetHouseState();
        RebuildSets();
        Write();
    }

    internal static void ClearRunFlags()
    {
        EnsureLoaded();
        _data.Flags.Clear();
        _data.NightStartFlags.Clear();
        _data.InventoryItemIds.Clear();
        _data.NightStartInventoryItemIds.Clear();
        _data.StoveFuel = _data.NightStartStoveFuel = -1f;
        ForgetHouseState();
        _flagSet.Clear();
        Write();
    }

    private static void EnsureLoaded()
    {
        if (_data != null) return;
        _data = new SaveData();

        string path = SavePath;
        if (File.Exists(path))
        {
            if (TryRead(path, out SaveData parsed))
            {
                _data = parsed;
            }
            else
            {
                // Without this a damaged save.json silently became a new game, and the next write replaced
                // it, taking the endings archive and collected cards with it. Keep the damaged file for
                // manual recovery and fall back to the copy from before the last write.
                TryCopy(path, path + ".corrupt");
                if (File.Exists(BackupPath) && TryRead(BackupPath, out parsed))
                {
                    _data = parsed;
                    Debug.LogWarning("[SaveSystem] save.json could not be read; loaded the previous save from save.json.bak.");
                }
            }
        }

        RebuildSets();
    }

    private static bool TryRead(string file, out SaveData data)
    {
        data = null;
        try
        {
            data = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
            if (data == null) return false;
            EnsureListsNonNull(data);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Could not read " + Path.GetFileName(file) + ": " + e.Message);
            data = null;
            return false;
        }
    }

    private static void TryCopy(string from, string to)
    {
        try { File.Copy(from, to, true); }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] Could not keep a copy of the damaged save: " + e.Message); }
    }

    private static void EnsureListsNonNull(SaveData d)
    {
        if (d.Flags == null) d.Flags = new List<string>();
        if (d.NightStartFlags == null) d.NightStartFlags = new List<string>();
        if (d.InventoryItemIds == null) d.InventoryItemIds = new List<string>();
        if (d.NightStartInventoryItemIds == null) d.NightStartInventoryItemIds = new List<string>();
        if (d.UnlockedEndings == null) d.UnlockedEndings = new List<string>();
        if (d.CollectedCards == null) d.CollectedCards = new List<string>();
        if (d.OpenDoors == null) d.OpenDoors = new List<string>();
        if (d.LastActFlags == null) d.LastActFlags = new List<string>();
        if (d.LastActInventoryItemIds == null) d.LastActInventoryItemIds = new List<string>();
    }

    private static void RebuildSets()
    {
        _flagSet = new HashSet<string>(_data.Flags);
        _endingSet = new HashSet<string>(_data.UnlockedEndings);
        _cardSet = new HashSet<string>(_data.CollectedCards);
    }

    // Every door, note and item saves the game. Replacing the file takes around 7 ms on a fast disk and far longer
    // on a slow one, so a worker does it. One worker at a time, and only the newest state waits for it: a save can
    // be skipped by a newer one but never written after it.
    private static readonly object WriteGate = new object();
    private static string _waitingJson;
    private static string _waitingPath;
    private static bool _writing;
    private static bool _quitting;

    private static void Write()
    {
        string json = JsonUtility.ToJson(_data, true);
        string path = SavePath;
        bool idle;
        lock (WriteGate)
        {
            _waitingJson = json;
            _waitingPath = path;
            idle = !_writing;
            _writing = true;
        }
        if (idle) ThreadPool.QueueUserWorkItem(_ => WriteWaiting());
        if (_quitting) FinishWriting();   // objects still save while the last scene is torn down, and nobody waits after that
    }

    private static void WriteWaiting()
    {
        while (true)
        {
            string json, path;
            lock (WriteGate)
            {
                json = _waitingJson;
                path = _waitingPath;
                _waitingJson = null;
                if (json == null)
                {
                    _writing = false;
                    Monitor.PulseAll(WriteGate);
                    return;
                }
            }
            WriteAtomic(path, json);
        }
    }

    /// <summary>Returns when every save handed to the worker is on the disk. Before anyone else touches the file, and on quitting.</summary>
    public static void FinishWriting()
    {
        lock (WriteGate)
            while (_writing) Monitor.Wait(WriteGate);
    }

    private static void WriteAtomic(string path, string json)
    {
        try
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string tmp = path + ".tmp";
            File.WriteAllText(tmp, json);

            if (File.Exists(path))
                File.Replace(tmp, path, path + ".bak");   // the previous save becomes save.json.bak
            else
                File.Move(tmp, path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Failed to write save.json: " + e.Message);
        }
    }
}
