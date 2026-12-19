using UnityEngine;

/// <summary>
/// Controls scene object visibility across story progression.
/// In unified single-chapter mode (<see cref="NightManager.SingleChapterMode"/>), the legacy night range
/// is read as an act range (see <see cref="NightToAct"/>), and objects can also be gated by
/// <see cref="_requiredFlag"/> or hidden by <see cref="_hideWhenFlag"/>.
/// </summary>
public class NightOnly : MonoBehaviour
{
    [Tooltip("Legacy first night number the object is present (0 = from the start).")]
    [SerializeField] private int _fromNight;
    [Tooltip("Legacy last night number the object is present (0 = until the end).")]
    [SerializeField] private int _toNight;

    [Header("Flag-based progression (Single Chapter)")]
    [Tooltip("Optional flag required before this object becomes active.")]
    [SerializeField] private string _requiredFlag;
    [Tooltip("Optional flag that hides this object once set.")]
    [SerializeField] private string _hideWhenFlag;

    public void Apply(int nightNumber)
    {
        if (NightManager.SingleChapterMode)
        {
            ApplyFlags();
            return;
        }
        bool present = nightNumber >= _fromNight && (_toNight <= 0 || nightNumber <= _toNight);
        gameObject.SetActive(present);
    }

    public void ApplyFlags()
    {
        bool show = true;
        // Legacy night ranges still mean something in the single chapter: each old night became an act,
        // so e.g. the creature's snow trail "from night 7" appears from Act 3 instead of at the very start.
        int act = NightEvents.CurrentAct;
        if (_fromNight > 0 && act < NightToAct(_fromNight)) show = false;
        if (_toNight > 0 && act > NightToAct(_toNight)) show = false;
        if (!string.IsNullOrEmpty(_requiredFlag) && !GameFlags.Has(_requiredFlag)) show = false;
        if (!string.IsNullOrEmpty(_hideWhenFlag) && GameFlags.Has(_hideWhenFlag)) show = false;
        if (gameObject.activeSelf != show) gameObject.SetActive(show);
    }

    /// <summary>Old night numbers (1, 3, 7, 11, 12) mapped onto the single chapter's acts (1..5).</summary>
    public static int NightToAct(int night)
    {
        if (night <= 1) return 1;
        if (night <= 3) return 2;
        if (night <= 7) return 3;
        if (night <= 11) return 4;
        return 5;
    }
}
