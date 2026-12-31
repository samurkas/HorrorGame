using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Hardened Steamworks singleton wrapper. Without the Steamworks.NET package (scripting define
/// STEAMWORKS_NET) every call is a harmless no-op so the game runs and builds cleanly without Steam.
/// Place one instance in the first scene; duplicates on returning to the main menu are destroyed
/// immediately so SteamAPI.Init() is never called twice.
/// Achievement ids: NIGHT_1, NIGHT_3, NIGHT_7, NIGHT_11, ENDING_GOOD, ENDING_DENIZ, ENDING_YUSUF,
/// ENDING_BROTHER, ENDING_COMB, ENDING_DOOR, ENDING_HUNTED, ENDING_FROZEN, ALL_CARDS, SILENT_HOUSE, MOTHER_CHECK, ALL_TAPES.
/// In single-chapter mode NIGHT_1/3/7/11 unlock on reaching acts 2/3/4/5 (NightManager.UnlockActAchievements).
/// </summary>
[NoAutoStaticsCleanup]
public class SteamService : MonoBehaviour
{
    [Tooltip("Assigned Steam AppID (leave 0 until Steamworks AppID is issued).")]
    [SerializeField] private uint _appId;

    private static SteamService _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => _instance = null;

#if STEAMWORKS_NET
    private bool _ready;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);

        try
        {
            if (_appId != 0 && Steamworks.SteamAPI.RestartAppIfNecessary(new Steamworks.AppId_t(_appId)))
            {
                Application.Quit();
                return;
            }
            _ready = Steamworks.SteamAPI.Init();
        }
        catch (System.Exception e)
        {
            Debug.Log("[Steam] Disabled: " + e.Message);
        }
    }

    private void Update()
    {
        if (_ready) Steamworks.SteamAPI.RunCallbacks();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
            if (_ready)
            {
                _ready = false;
                Steamworks.SteamAPI.Shutdown();
            }
        }
    }

    private void UnlockInternal(string id)
    {
        if (!_ready || string.IsNullOrEmpty(id)) return;
        Steamworks.SteamUserStats.SetAchievement(id);
        Steamworks.SteamUserStats.StoreStats();
    }

    private void SetRichPresenceInternal(string status)
    {
        if (!_ready) return;
        Steamworks.SteamFriends.SetRichPresence("status", status ?? string.Empty);
    }
#else
    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void UnlockInternal(string id) { }
    private void SetRichPresenceInternal(string status) { }
#endif

    /// <summary>Unlocks an achievement if Steam is running; otherwise does nothing.</summary>
    public static void Unlock(string id)
    {
        if (_instance != null) _instance.UnlockInternal(id);
    }

    /// <summary>Updates Steam Rich Presence status (e.g. "Night 3 - The Combs").</summary>
    public static void SetRichPresence(string status)
    {
        if (_instance != null) _instance.SetRichPresenceInternal(status);
    }
}
