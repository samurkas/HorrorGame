/// <summary>
/// Story flags that persist between nights (clues read, rituals done). Backed by
/// <see cref="SaveSystem"/>'s Steam Cloud compatible JSON file (with O(1) HashSet lookups).
/// </summary>
public static class GameFlags
{
    public static bool Any() => SaveSystem.AnyFlags();

    public static bool Has(string id) => SaveSystem.HasFlag(id);

    public static void Set(string id) => SaveSystem.SetFlag(id);

    /// <summary>Remembers the flags as they were when the night began (used to undo a failed night).</summary>
    public static void SnapshotNightStart() => SaveSystem.SnapshotNightStartFlags();

    /// <summary>Puts the flags back to the start of the current night, so a retry starts from a clean state.</summary>
    public static void RestoreNightStart() => SaveSystem.RestoreNightStartFlags();

    public static void ResetAll() => SaveSystem.ClearRunFlags();
}
