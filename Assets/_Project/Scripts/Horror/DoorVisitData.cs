using UnityEngine;

/// <summary>
/// When somebody may come to the front door. One asset per visit in Resources/DoorVisits: <see cref="DoorVisitDirector"/>
/// finds them there, so a new visit needs no code. Who comes and what they say is the <see cref="DoorVoiceData"/>.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Door Visit", fileName = "DoorVisit_")]
public class DoorVisitData : ScriptableObject
{
    [SerializeField] private DoorVoiceData _voice;
    [Tooltip("Saved once the visit has been heard to its end, e.g. beat_door_muhtar. Must be different for every visit.")]
    [SerializeField] private string _beatFlag = "beat_door_";

    [Header("When")]
    [SerializeField, Range(1, 5)] private int _firstAct = 1;
    [SerializeField, Range(1, 5)] private int _lastAct = 4;
    [Tooltip("All of these flags must be set first.")]
    [SerializeField] private string[] _after = new string[0];
    [Tooltip("As soon as one of these is set, it is too late and the visit never happens.")]
    [SerializeField] private string[] _before = new string[0];
    [Tooltip("Comes only while the stove burns.")]
    [SerializeField] private bool _needsFire;
    [Tooltip("Seconds of quiet (indoors, no other scene) before the knock: least and most.")]
    [SerializeField] private Vector2 _quietSeconds = new Vector2(20f, 40f);

    public DoorVoiceData Voice => _voice;
    public string BeatFlag => _beatFlag;
    public Vector2 QuietSeconds => _quietSeconds;
    public bool NeedsFire => _needsFire;

    /// <summary>The story has reached the part of the night this visit belongs to, and has not gone past it.</summary>
    public bool IsDue(int act)
    {
        if (_voice == null || act < _firstAct || act > _lastAct || GameFlags.Has(_beatFlag)) return false;
        for (int i = 0; i < _after.Length; i++)
            if (!GameFlags.Has(_after[i])) return false;
        for (int i = 0; i < _before.Length; i++)
            if (GameFlags.Has(_before[i])) return false;
        return true;
    }
}
