using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decides when the house frightens the player, and with what. It replaces the separate countdown timers the old
/// directors each ran, because a player learns a timer.
///
/// How it paces itself:
///  - It moves in waves: a few encounters with shrinking gaps, the last one the strongest that fits, then a long rest.
///    An even drip teaches the player the rhythm and never leaves them alone with their own fear.
///  - All waiting is counted in seconds during which the player has control and no story scene is on.
///  - What the player does (closing a note, taking an item, opening a door, coming back to a room) can set the next one
///    off a little early, but never inside a rest.
///  - Encounters the player has not seen yet are favoured, and the last one never repeats straight away.
///  - Two loud ones never follow each other; a quiet one, or nothing, comes between.
/// </summary>
public class EncounterDirector : MonoBehaviour
{
    [Header("Start (seconds of play)")]
    [SerializeField, Tooltip("The first encounter of a new game, always a quiet one, arrives inside this window.")] private Vector2 _calmStart = new Vector2(55f, 75f);
    [SerializeField, Tooltip("The first encounter after Continue or a retry arrives inside this window.")] private Vector2 _loadGrace = new Vector2(25f, 45f);

    [Header("Waves (seconds of play)")]
    [SerializeField, Tooltip("Encounters in one wave, the peak included (smallest, largest).")] private Vector2Int _waveSize = new Vector2Int(3, 4);
    [SerializeField, Tooltip("Gap before the 2nd, 3rd, 4th... encounter of a wave. The last value repeats.")] private float[] _buildGaps = { 55f, 38f, 26f };
    [SerializeField, Range(0f, 0.5f), Tooltip("Random share added to or taken from each build gap.")] private float _gapJitter = 0.15f;
    [SerializeField, Tooltip("Silence after the peak of a wave, or after a hunt.")] private Vector2 _waveRest = new Vector2(70f, 110f);
    [SerializeField, Range(0f, 0.2f), Tooltip("Each act after the first shortens the rest by this share.")] private float _restCutPerAct = 0.12f;
    [SerializeField, Tooltip("After a rest, how long only the player's own actions can set one off before it comes by itself.")] private Vector2 _afterRestAnswer = new Vector2(8f, 25f);
    [SerializeField, Range(0f, 1f), Tooltip("Last share of a build gap in which the player's actions can set the next one off early.")] private float _answerShare = 0.45f;
    [SerializeField, Range(1, 5), Tooltip("From this act on a wave may open with a figure, not only with a doubt.")] private int _strongerFromAct = 3;
    [SerializeField, Tooltip("How long an overdue encounter holds out for the wanted strength before it takes what fits.")] private float _weightPatience = 30f;
    [SerializeField, Tooltip("Never closer together than this, whatever the player does.")] private float _floorGap = 10f;
    [SerializeField, Tooltip("An encounter that has used up its runs may come back this long after its last one. Without it a night of two hours has seen them all, and the last act is empty. Those meant for once a night never return.")]
    private float _renewSeconds = 900f;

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
    private float _clock;      // seconds of play with the player in control; the three marks below are on this clock
    private float _openAt;     // from here the player's actions may set one off
    private float _nextAt;     // from here it comes by itself
    private float _dueAt;      // _nextAt as first planned, before any retries
    private int _waveStep;
    private int _waveLength;
    private bool _inRest;
    private bool _needQuiet;
    private bool _resumed;
    private bool _forced;
    private bool _huntSeen;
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

    /// <summary>True during the calm start and the rest after a wave; ambient sounds thin out.</summary>
    public static bool Resting { get; private set; }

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
        // Read now: a new game sets this flag only when its intro ends, every Continue and retry already has it.
        _resumed = GameFlags.Has(IntroCinematicPlayer.SeenFlag);
        Busy = false;
        Resting = false;
    }

    private void OnEnable() => EncounterSignals.Raised += OnSignal;

    private void OnDisable()
    {
        EncounterSignals.Raised -= OnSignal;
        Stop();
        Resting = false;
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
            _waveLength = WaveLength();
            _needQuiet = !_resumed;
            _inRest = !_resumed;
            Vector2 start = _resumed ? _loadGrace : _calmStart;
            Schedule(start.x, Random.Range(start.x, start.y));
            _lastEndedAt = Time.time;
            _stillSince = Time.time;
        }

        _ctx.Act = NightEvents.CurrentAct;
        TrackRoom();
        WatchPlayer();

        bool yielding = MustYield();
        bool free = _ctx.Input == null || _ctx.Input.GameplayEnabled;
        if (free && !yielding && (_phone == null || !_phone.Busy)) _clock += Time.deltaTime;
        Resting = _inRest && _clock < _openAt;

        // A hunt is as strong as a moment gets: whatever was planned gives way to silence after it.
        if (HuntDirector.IsHunting) _huntSeen = true;
        else if (_huntSeen)
        {
            _huntSeen = false;
            BeginRest();
        }

        if (_running != null)
        {
            if (yielding) Stop();
            return;
        }
        if (yielding || Time.time - _lastEndedAt < _floorGap) return;

        if (_pending != EncounterTrigger.None)
        {
            EncounterTrigger trigger = _pending;
            bool expired = Time.time > _pendingUntil;
            if (expired) _pending = EncounterTrigger.None;
            else if (free)
            {
                _pending = EncounterTrigger.None;
                float waited = Mathf.Clamp01((Time.time - _lastEndedAt) / Mathf.Max(1f, _signalRampSeconds));
                if (_clock >= _openAt && Random.value < Mathf.Lerp(_signalChanceMin, _signalChanceMax, waited) && TryStart(trigger, _pendingPoint)) return;
            }
        }

        if (_clock >= _nextAt && free)
        {
            if (!TryStart(EncounterTrigger.Timer, _ctx.Player.position)) _nextAt = _clock + Random.Range(3f, 7f);
        }
    }

    private void Schedule(float openIn, float dueIn)
    {
        _openAt = _clock + openIn;
        _nextAt = _dueAt = _clock + dueIn;
    }

    private void BeginRest()
    {
        _waveStep = 0;
        _waveLength = WaveLength();
        _inRest = true;
        float act = Mathf.Max(0.4f, 1f - _restCutPerAct * (_ctx.Act - 1));
        float rest = Random.Range(_waveRest.x, _waveRest.y) * act * Ward;
        Schedule(rest, rest + Random.Range(_afterRestAnswer.x, _afterRestAnswer.y));
    }

    private int WaveLength() => Random.Range(_waveSize.x, Mathf.Max(_waveSize.x, _waveSize.y) + 1);

    private float BuildGap(int index)
    {
        float gap = _buildGaps != null && _buildGaps.Length > 0 ? _buildGaps[Mathf.Clamp(index, 0, _buildGaps.Length - 1)] : 45f;
        return gap * Random.Range(1f - _gapJitter, 1f + _gapJitter) * Ward;
    }

    private static float Ward => GameFlags.Has("house_warded_combs") ? 1.2f : 1f;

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

        // How strong this step of the wave may be. The first one of a new game is quiet however long it takes.
        bool peak = _waveStep >= _waveLength - 1;
        bool overdue = _clock > _dueAt + _weightPatience;
        EncounterWeight min = peak && !overdue && !_needQuiet ? EncounterWeight.Presence : EncounterWeight.Doubt;
        EncounterWeight max = _needQuiet ? EncounterWeight.Doubt
            : peak || overdue ? EncounterWeight.Strike
            : (EncounterWeight)Mathf.Min((int)EncounterWeight.Presence, _waveStep + (_ctx.Act >= _strongerFromAct ? 1 : 0));

        _fitting.Clear();
        float total = 0f;
        for (int i = 0; i < _library.Count; i++)
        {
            Encounter e = _library[i];
            if (e == null || !e.isActiveAndEnabled || e == _last) continue;
            if ((e.Triggers & trigger) == 0 || _ctx.Act < e.MinAct || _ctx.Act > e.MaxAct) continue;
            if (IsSpent(e) || Time.time - e.LastEnded < e.Cooldown) continue;
            if (e.Weight == EncounterWeight.Strike && _lastWeight == EncounterWeight.Strike) continue;
            if (e.Weight < min || e.Weight > max) continue;
            // The peak takes only the strongest of those that fit.
            if (peak && _fitting.Count > 0 && e.Weight < _fitting[0].Weight) continue;
            if (!e.CanRun(_ctx)) continue;
            if (peak && _fitting.Count > 0 && e.Weight > _fitting[0].Weight)
            {
                _fitting.Clear();
                total = 0f;
            }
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
        Begin(pick, false);
        return true;
    }

    private bool IsSpent(Encounter e) =>
        e.Runs >= e.MaxRuns && (e.MaxRuns == 1 || Time.time - e.LastEnded < _renewSeconds);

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
            Begin(_library[i], true);
            return true;
        }
        return false;
    }

    private void Begin(Encounter e, bool forced)
    {
        _forced = forced;
        _running = e;
        Busy = true;
        _runStartedAt = Time.time;
        _routine = StartCoroutine(RunRoutine(e));
    }

    private IEnumerator RunRoutine(Encounter e)
    {
        PlaytestLog.Write("encounter", _ctx.Act, NightEvents.NightSeconds, e.GetType().Name + " by " + _ctx.Trigger + " in " + _ctx.Room
            + (_forced ? " forced" : " wave " + (_waveStep + 1) + "/" + _waveLength));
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
            float wait = e.Runs >= e.MaxRuns ? Mathf.Max(e.Cooldown, _renewSeconds) : e.Cooldown;
            e.LastEnded = Time.time - wait + 12f;
            _running = null;
            _routine = null;
            Busy = false;
            if (_clock >= _nextAt) _nextAt = _clock + Random.Range(3f, 7f);   // never pulls one into a rest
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

        if (_forced)
        {
            // A story beat is not a step of the wave; it only keeps the next one from crowding it.
            float earliest = _clock + BuildGap(0);
            _openAt = Mathf.Max(_openAt, earliest);
            if (_nextAt < earliest) _nextAt = _dueAt = earliest;
            return;
        }

        _needQuiet = false;
        _waveStep++;
        // A loud one ends its wave wherever it falls: silence has to follow it.
        if (e.Weight == EncounterWeight.Strike || _waveStep >= _waveLength) BeginRest();
        else
        {
            float gap = BuildGap(_waveStep - 1);
            _inRest = false;
            Schedule(gap * (1f - _answerShare), gap);
        }
    }
}
