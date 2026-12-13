using UnityEngine;

/// <summary>
/// Thin Steamworks wrapper. Without the Steamworks.NET package (scripting define STEAMWORKS_NET) every
/// call is a harmless no-op, so the game runs and builds fine without Steam. Place one instance in the
/// first scene; it survives scene loads. Achievement ids: NIGHT_1, NIGHT_3, NIGHT_7, NIGHT_11,
/// ENDING_GOOD, ENDING_DENIZ, ENDING_YUSUF, ENDING_COMB.
/// </summary>
public class SteamService : MonoBehaviour
{
#if STEAMWORKS_NET
    private bool _ready;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
        try { _ready = Steamworks.SteamAPI.Init(); }
        catch (System.Exception e) { Debug.Log("[Steam] Disabled: " + e.Message); }
    }

    private void Update() { if (_ready) Steamworks.SteamAPI.RunCallbacks(); }
    private void OnDestroy() { if (_ready) Steamworks.SteamAPI.Shutdown(); }

    private void UnlockInternal(string id)
    {
        if (!_ready) return;
        Steamworks.SteamUserStats.SetAchievement(id);
        Steamworks.SteamUserStats.StoreStats();
    }
#else
    private void Awake() => DontDestroyOnLoad(gameObject);
    private void UnlockInternal(string id) { }
#endif

    /// <summary>Unlocks an achievement if Steam is running; otherwise does nothing.</summary>
    public static void Unlock(string id)
    {
        SteamService s = FindAnyObjectByType<SteamService>();
        if (s != null) s.UnlockInternal(id);
    }
}
