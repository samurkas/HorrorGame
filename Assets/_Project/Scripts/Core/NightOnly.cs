using UnityEngine;

/// <summary>
/// Makes a scene object exist only during some nights (the house changes night by night).
/// NightManager calls <see cref="Apply"/> once at the start of the night (it may start inactive).
/// </summary>
public class NightOnly : MonoBehaviour
{
    [Tooltip("First night number the object is present (0 = from the start).")]
    [SerializeField] private int _fromNight;
    [Tooltip("Last night number the object is present (0 = until the end).")]
    [SerializeField] private int _toNight;

    public void Apply(int nightNumber)
    {
        bool present = nightNumber >= _fromNight && (_toNight <= 0 || nightNumber <= _toNight);
        gameObject.SetActive(present);
    }
}
