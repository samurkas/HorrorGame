using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decides when the house frightens the player, and with what. It replaces the separate countdown timers the old
/// directors each ran, because a player learns a timer.
///
/// How it stays unpredictable:
///  - Gaps come from three very different ranges (a quick second hit, an ordinary gap, a long silence), so the
///    length of the last gap says nothing about the next.
///  - What the player does (closing a note, taking an item, opening a door, coming back to a room) can set one off,
///    and becomes likelier the longer nothing has happened.
///  - Encounters the player has not seen yet are favoured, and the last one never repeats straight away.
///  - Two loud ones never follow each other; a quiet one, or nothing, comes between.
/// </summary>
public class EncounterDirector : MonoBehaviour
{
    [Header("Tempo (seconds)")]
    [SerializeField, Tooltip("The first encounter of a new game arrives inside this window.")] private Vector2 _first = new Vector2(32f, 52f);
    [SerializeField] private Vector2 _quickGap = new Vector2(7f, 18f);
    [SerializeField] private Vector2 _normalGap = new Vector2(24f, 52f);
    [SerializeField] private Vector2 _longGap = new Vector2(62f, 95f);
    [SerializeField, Range(0f, 1f)] private float _quickChance = 0.24f;
    [SerializeField, Range(0f, 1f)] private float _longChance = 0.2f;
    [SerializeField, Tooltip("Never closer together than this, whatever the player does.")] private float _floorGap = 10f;

    [Header("Answering the player")]
    [SerializeField, Range(0f, 1f), Tooltip("Chance that a signal sets one off right after the last encounter.")] private float _signalChanceMin = 0.12f;
    [SerializeField, Range(0f, 1f), Tooltip("The same chance once nothing has happened for a while.")] private float _signalChanceMax = 0.68f;
    [SerializeField] private float _signalRampSeconds = 55f;

    [Header("Figures")]
    [SerializeField] private EncounterActors _actors;

    private readonly EncounterContext _ctx = new EncounterContext();
    private readonly List<Encounter> _library = new List<Encounter>();
    private readonly List<Encounter> _fitting = new List<Encounter>();
    private readonly HashSet<HouseRoom> _seenRooms = new HashSet<HouseRoom>();
    private bool[] _doorWasOpen;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private HouseMutationDirector _mutation;
    private DoorDeathSequence _doorDeath;
    private readonly Stack<IEnumerator> _steps = new Stack<IEnumerator>();
    private Encounter _running;
    private Encounter _last;
    private Coroutine _routine;
    private EncounterWeight _lastWeight = EncounterWeight.Doubt;
    private float _nextAt;
    private float _lastEndedAt;
    private float _runStartedAt;
    private bool _started;
    private bool _wasEnabled = true;
    private bool _wasCrouched;
    private bool _phoneWasBusy;
    private float _stillSince;
    private EncounterTrigger _pending;
    private Vector3 _pendingPoint;
    private float _pendingUntil;

    /// <summary>True while an encounter is on; other scripted scares wait for it.</summary>
    public static bool Busy { get; private set; }

    public Encounter Running => _running;
    public IReadOnlyList<Encounter> Library => _library;

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        _ctx.Player = fpc != null ? fpc.transform : null;
        _ctx.Cam = Camera.main;
        _ctx.Input = FindAnyObjectByType<PlayerInputReader>();
        _ctx.Flashlight = FindAnyObjectByType<Flashlight>();
        _ctx.Hands = FindAnyObjectByType<HandsRig>();
        _ctx.Cold = FindAnyObjectByType<ColdSystem>();
        _ctx.Stove = FindAnyObjectByType<Stove>();
        _ctx.Tension = FindAnyObjectByType<TensionDirector>();
        _ctx.Ambient = FindAnyObjectByType<AmbientAudio>();
        _ctx.BloodCough = FindAnyObjectByType<BloodCoughEffect>();
        _ctx.HallMirror = FindAnyObjectByType<PlanarMirror>();
        _ctx.Doors = FindObjectsByType<Door>(FindObjectsInactive.Exclude);
        _ctx.Actors = _actors != null ? _actors : FindAnyObjectByType<EncounterActors>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _mutation = FindAnyObjectByType<HouseMutationDirector>();
        _doorDeath = FindAnyObjectByType<DoorDeathSequence>();
        _doorWasOpen = new bool[_ctx.Doors.Length];
        for (int i = 0; i < _doorWasOpen.Length; i++) _doorWasOpen[i] = _ctx.Doors[i].IsOpen;
        GetComponentsInChildren(true, _library);
        for (int i = 0; i < _library.Count; i++)
            if (_library[i].MaxRuns == 1 && GameFlags.Has(SpentFlag(_library[i]))) _library[i].Runs = 1;
        Busy = false;
    }

    private void OnEnable() => EncounterSignals.Raised += OnSignal;

    private void OnDisable()
    {
        EncounterSignals.Raised -= OnSignal;
        Stop();
    }

    private void OnSignal(EncounterTrigger trigger, Vector3 where)
    {
        // A signal stays valid for a moment: long enough for the note to close or the door to swing.
        _pending = trigger;
        _pendingPoint = where;
        _pendingUntil = Time.time + 1.6f;
    }

    private void Update()
    {
        if (_ctx.Player == null || !NightEvents.IsRunning)
        {
            if (_running != null) Stop();
            return;
        }
        if (_ctx.Cam == null) _ctx.Cam = Camera.main;
        if (_ctx.Cam == null) return;

        if (!_started)
        {
            _started = true;
            _nextAt = Time.time + Random.Range(_first.x, _first.y);
            _lastEndedAt = Time.time;
            _stillSince = Time.time;
        }

        _ctx.Act = NightEvents.CurrentAct;
        TrackRoom();
        WatchPlayer();

        if (_running != null)
        {
            if (MustYield()) Stop();
            return;
        }
        if (MustYield() || Time.time - _lastEndedAt < _floorGap) return;

        if (_pending != EncounterTrigger.None)
        {
            EncounterTrigger trigger = _pending;
            bool expired = Time.time > _pendingUntil;
            bool open = _ctx.Input == null || _ctx.Input.GameplayEnabled;
            if (expired) _pending = EncounterTrigger.None;
            else if (open)
            {
                _pending = EncounterTrigger.None;
                float waited = Mathf.Clamp01((Time.time - _lastEndedAt) / Mathf.Max(1f, _signalRampSeconds));
                if (Random.value < Mathf.Lerp(_signalChanceMin, _signalChanceMax, waited) && TryStart(trigger, _pendingPoint)) return;
            }
        }

        if (Time.time >= _nextAt && (_ctx.Input == null || _ctx.Input.GameplayEnabled))
        {
            if (!TryStart(EncounterTrigger.Timer, _ctx.Player.position)) _nextAt = Time.time + Random.Range(3f, 7f);
        }
    }

    private void TrackRoom()
    {
        HouseRoom room = HouseMap.RoomAt(_ctx.Player.position);
        if (room == _ctx.Room)
        {
            _ctx.SecondsInRoom += Time.deltaTime;
            return;
        }
        _ctx.PreviousRoom = _ctx.Room;
        _ctx.Room = room;
        _ctx.SecondsInRoom = 0f;
        OnSignal(_seenRooms.Add(room) ? EncounterTrigger.RoomEntered : EncounterTrigger.RoomRevisited, _ctx.Player.position);
    }

    // Turns state changes other systems do not announce into signals.
    private void WatchPlayer()
    {
        bool enabledNow = _ctx.Input == null || _ctx.Input.GameplayEnabled;
        if (enabledNow && !_wasEnabled && !HideSpot.IsPlayerHidden) OnSignal(EncounterTrigger.ModalClosed, _ctx.Player.position);
        _wasEnabled = enabledNow;

        bool crouched = _ctx.Input != null && _ctx.Input.CrouchHeld;
        if (crouched && !_wasCrouched) OnSignal(EncounterTrigger.Crouched, _ctx.Player.position);
        _wasCrouched = crouched;

        bool phoneBusy = _phone != null && _phone.Busy;
        if (!phoneBusy && _phoneWasBusy) OnSignal(EncounterTrigger.CallEnded, _phone.transform.position);
        _phoneWasBusy = phoneBusy;

        bool moving = _ctx.Input != null && _ctx.Input.Move.sqrMagnitude > 0.02f;
        if (moving) _stillSince = Time.time;
        else if (Time.time - _stillSince > 7f)
        {
            _stillSince = Time.time;
            OnSignal(EncounterTrigger.StoodStill, _ctx.Player.position);
        }

        for (int i = 0; i < _doorWasOpen.Length; i++)
        {
            Door d = _ctx.Doors[i];
            if (d == null || d.IsOpen == _doorWasOpen[i]) continue;
            _doorWasOpen[i] = d.IsOpen;
            OnSignal(d.IsOpen ? EncounterTrigger.DoorOpened : EncounterTrigger.DoorClosed, d.transform.position);
        }
    }

    // Story scenes always win over an encounter.
    private bool MustYield()
    {
        if (CellarChild.IsPresent) return true;   // it uses the same child
        if (_doorVoice != null && _doorVoice.EncounterActive) return true;
        if (_phone != null && _phone.State == PhoneState.Talking) return true;
        if (_interrogation != null && _interrogation.IsActive) return true;
        if (HuntDirector.IsHunting || (_mutation != null && _mutation.IsHunting)) return true;
        // Running is set the moment the front door is opened, a frame before the input lock.
        if (_doorDeath != null && _doorDeath.Running) return true;
        if (_ctx.Input != null && (_ctx.Input.HasLock("door_death") || _ctx.Input.HasLock("ending"))) return true;
        return Flashback1985Director.IsRunning;
    }

    private bool TryStart(EncounterTrigger trigger, Vector3 where)
    {
        _ctx.Trigger = trigger;
        _ctx.TriggerPoint = where;
        _fitting.Clear();
        float total = 0f;
        for (int i = 0; i < _library.Count; i++)
        {
            Encounter e = _library[i];
            if (e == null || !e.isActiveAndEnabled || e == _last) continue;
            if ((e.Triggers & trigger) == 0 || _ctx.Act < e.MinAct || _ctx.Act > e.MaxAct) continue;
            if (e.Runs >= e.MaxRuns || Time.time - e.LastEnded < e.Cooldown) continue;
            if (e.Weight == EncounterWeight.Strike && _lastWeight == EncounterWeight.Strike) continue;
            if (!e.CanRun(_ctx)) continue;
            _fitting.Add(e);
            total += Odds(e);
        }
        if (_fitting.Count == 0) return false;

        float roll = Random.value * total;
        Encounter pick = _fitting[_fitting.Count - 1];
        for (int i = 0; i < _fitting.Count; i++)
        {
            roll -= Odds(_fitting[i]);
            if (roll <= 0f) { pick = _fitting[i]; break; }
        }
        Begin(pick);
        return true;
    }

    private static string SpentFlag(Encounter e) => "encounter_" + e.GetType().Name;

    private static float Odds(Encounter e) => Mathf.Max(0.01f, e.Chance) * (e.Runs == 0 ? 3f : 1f);

    /// <summary>Starts an encounter by type name, ignoring tempo and conditions. For story beats and testing.</summary>
    public bool Force(string typeName)
    {
        if (_running != null) return false;
        for (int i = 0; i < _library.Count; i++)
        {
            if (_library[i] == null || _library[i].GetType().Name != typeName) continue;
            _ctx.Trigger = EncounterTrigger.Timer;
            _ctx.TriggerPoint = _ctx.Player.position;
            Begin(_library[i]);
            return true;
        }
        return false;
    }

    private void Begin(Encounter e)
    {
        _running = e;
        Busy = true;
        _runStartedAt = Time.time;
        _routine = StartCoroutine(RunRoutine(e));
    }

    private IEnumerator RunRoutine(Encounter e)
    {
        PlaytestLog.Write("encounter", _ctx.Act, NightEvents.NightSeconds, e.GetType().Name + " by " + _ctx.Trigger + " in " + _ctx.Room);
        // Nested steps are driven from here, so that stopping this one coroutine stops all of them.
        _steps.Clear();
        _steps.Push(e.Run(_ctx));
        while (_steps.Count > 0)
        {
            IEnumerator step = _steps.Peek();
            if (!step.MoveNext()) _steps.Pop();
            else if (step.Current is IEnumerator nested) _steps.Push(nested);
            else yield return step.Current;
        }
        Finish(e);
    }

    private void Stop()
    {
        if (_running == null) return;
        if (_routine != null) StopCoroutine(_routine);
        Finish(_running);
    }

    private void Finish(Encounter e)
    {
        e.Cleanup(_ctx);
        _ctx.EndDip();
        if (_ctx.Actors != null) _ctx.Actors.HideAll();
        if (Time.time - _runStartedAt < 0.75f)
        {
            // It could not get going (the player turned towards the spot). That is not a scare: do not spend the gap on it.
            e.LastEnded = Time.time - e.Cooldown + 12f;
            _running = null;
            _routine = null;
            Busy = false;
            _nextAt = Mathf.Min(_nextAt, Time.time + Random.Range(3f, 7f));
            return;
        }
        e.Runs++;
        if (e.MaxRuns == 1) GameFlags.Set(SpentFlag(e));   // once a night, not once a session
        e.LastEnded = Time.time;
        _last = e;
        _lastWeight = e.Weight;
        _running = null;
        _routine = null;
        Busy = false;
        _lastEndedAt = Time.time;
        _nextAt = Time.time + NextGap(e.Weight);
    }

    private float NextGap(EncounterWeight weight)
    {
        float roll = Random.value;
        // After something loud, a second quick hit is rarer and a long silence likelier.
        float quick = weight == EncounterWeight.Strike ? _quickChance * 0.4f : _quickChance;
        float slow = weight == EncounterWeight.Strike ? _longChance * 1.6f : _longChance;
        Vector2 range = roll < quick ? _quickGap : roll > 1f - slow ? _longGap : _normalGap;
        float act = Mathf.Lerp(1f, 0.72f, (_ctx.Act - 1) / 4f);
        float ward = GameFlags.Has("house_warded_combs") ? 1.2f : 1f;
        return Random.Range(range.x, range.y) * act * ward;
    }
}
