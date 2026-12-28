using UnityEngine;

/// <summary>
/// Sends the callers of Resources/DoorVisits to the front door, one at a time and only into a quiet house: no call,
/// hunt, staged scene or scare runs, and the player is indoors. The seconds of quiet are counted, not the clock, so a
/// visit neither piles up behind a scene nor is lost to one. Also lays out the firewood that a visit has earned.
/// Added to the NightManager's object at runtime.
/// </summary>
public class DoorVisitDirector : MonoBehaviour
{
    /// <summary>The player called back to the real headman: he has left firewood by the yard door.</summary>
    public const string HeadmanAnsweredFlag = "answered_door_muhtar";
    /// <summary>The yard door has been open tonight: whoever was small enough has come in.</summary>
    public const string YardDoorOpenedFlag = "yard_door_opened";

    private const string Folder = "DoorVisits";
    private const float PollSeconds = 0.5f;
    private const float GapSeconds = 45f;      // after any voice at the door, before the next may knock

    private DoorVisitData[] _visits;
    private NightManager _night;
    private DoorVoiceSystem _doorVoice;
    private Stove _stove;
    private Door _yardDoor;
    private FirewoodDrop _headmansWood;
    private DoorVisitData _next;
    private float _quietLeft;
    private float _gapLeft;
    private float _pollTimer;

    private void Start()
    {
        _visits = Resources.LoadAll<DoorVisitData>(Folder);
        _night = GetComponent<NightManager>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _stove = FindAnyObjectByType<Stove>();
        foreach (Door door in FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (door.name == "Door_Yard") { _yardDoor = door; break; }

        _headmansWood = FirewoodDrop.ByTheYardDoor(3);
        if (_headmansWood != null && GameFlags.Has(HeadmanAnsweredFlag)) _headmansWood.Show();
        // The barn is only reached in act 4, which burns the most: its stack is there to be used.
        FirewoodDrop barn = FirewoodDrop.OnTheBarnStack(3);
        if (barn != null) barn.Show();
    }

    private void Update()
    {
        _pollTimer -= Time.deltaTime;
        if (_pollTimer > 0f) return;
        _pollTimer = PollSeconds;
        if (!NightEvents.IsRunning || _night == null) return;

        if (_yardDoor != null && _yardDoor.IsOpen && !GameFlags.Has(YardDoorOpenedFlag)) GameFlags.Set(YardDoorOpenedFlag);
        if (_headmansWood != null && !_headmansWood.Shown && GameFlags.Has(HeadmanAnsweredFlag)) _headmansWood.Show();

        if (_doorVoice != null && _doorVoice.EncounterActive) { _gapLeft = GapSeconds; return; }
        _gapLeft -= PollSeconds;

        if (_next == null || !_next.IsDue(_night.CurrentAct)) PickNext();
        if (_next == null || _gapLeft > 0f || !_night.DoorIsFree) return;
        if (_next.NeedsFire && (_stove == null || !_stove.IsLit)) return;

        _quietLeft -= PollSeconds;
        if (_quietLeft > 0f) return;
        if (_night.RequestDoorVisit(_next.BeatFlag, _next.Voice))
            PlaytestLog.Write("door_visit", _night.CurrentAct, _night.NightSeconds, _next.name);
        _next = null;
    }

    private void PickNext()
    {
        _next = null;
        for (int i = 0; i < _visits.Length; i++)
        {
            if (_visits[i] == null || !_visits[i].IsDue(_night.CurrentAct)) continue;
            _next = _visits[i];
            _quietLeft = Random.Range(_next.QuietSeconds.x, _next.QuietSeconds.y);
            return;
        }
    }
}
