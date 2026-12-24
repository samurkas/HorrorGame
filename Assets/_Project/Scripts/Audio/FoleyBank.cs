using System;
using UnityEngine;

/// <summary>Sounds of the player's own hands. Each value is a file family: ItemPickup = item_pickup_1, _2 ...</summary>
public enum Foley
{
    ItemPickup, IronSetDown, BowlSetDown, PaperOpen, PaperClose, BookOpen, BookClose, StrongboxOpen, BoardsPry,
    LogOnFire, DrawerOpen, DrawerShut, KnifeScratch, MirrorLift, CradleCreak, PotBoilLoop, DoorSlam,
    TorchClick, PhoneLift, PhoneHangUp, PhoneDial, LockWheel, LockRattle, KnockSlowHeavy, ClockHand, StoveDies, StoveBlownOut,
    RopePull, WardrobeTornOpen, PageTurn, LadderClimb, MatchLight, WoodKnockInside, StonesFall
}

/// <summary>
/// One place that holds the recorded sounds of handling things, so items, notes and locks ask for them by name
/// instead of each carrying its own clip. Filled by AudioFixBuilder; callers bring their own fallback.
/// </summary>
[DefaultExecutionOrder(-200)]
public class FoleyBank : MonoBehaviour
{
    [Serializable]
    private class Family
    {
        public Foley Sound;
        public AudioClip[] Takes;
        [NonSerialized] public int Last = -1;
    }

    [SerializeField] private Family[] _families;

    private static FoleyBank _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => _instance = null;

    private void Awake() => _instance = this;

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    /// <summary>A take of the sound, not the one handed out last. Null when there is no bank or no file.</summary>
    public static AudioClip Get(Foley sound)
    {
        if (_instance == null || _instance._families == null) return null;
        foreach (Family family in _instance._families)
        {
            if (family.Sound != sound || family.Takes == null || family.Takes.Length == 0) continue;
            int i = UnityEngine.Random.Range(0, family.Takes.Length);
            if (i == family.Last) i = (i + 1) % family.Takes.Length;
            family.Last = i;
            return family.Takes[i] != null ? family.Takes[i] : null;
        }
        return null;
    }

    /// <summary>Plays the sound at a place in the house. Silent without a recording unless a fallback is given.</summary>
    public static void Play(Foley sound, Vector3 position, float volume = 1f, AudioClip fallback = null, float maxDistance = 14f)
    {
        AudioClip clip = Get(sound);
        AudioRouting.PlayOneShotAt(clip != null ? clip : fallback, position, AudioRouting.Bus.Sfx, volume, 1f, maxDistance);
    }

    /// <summary>Plays the sound in the player's own hands (paper, the case file, the mirror).</summary>
    public static void PlayInHands(Foley sound, float volume = 1f, AudioClip fallback = null)
    {
        Camera view = Camera.main;
        if (view == null) return;
        Play(sound, view.transform.position + view.transform.forward * 0.35f - view.transform.up * 0.25f, volume, fallback, 6f);
    }
}
