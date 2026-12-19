using UnityEngine;

/// <summary>
/// Controls scene object visibility across story progression.
/// In unified single-chapter mode (<see cref="NightManager.SingleChapterMode"/>), objects stay active
/// unless explicitly gated by <see cref="_requiredFlag"/> or hidden by <see cref="_hideWhenFlag"/>.
/// Retains legacy night-range support for backwards compatibility.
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
        if (!string.IsNullOrEmpty(_requiredFlag) && !GameFlags.Has(_requiredFlag)) show = false;
        if (!string.IsNullOrEmpty(_hideWhenFlag) && GameFlags.Has(_hideWhenFlag)) show = false;
        if (gameObject.activeSelf != show) gameObject.SetActive(show);
    }
}
