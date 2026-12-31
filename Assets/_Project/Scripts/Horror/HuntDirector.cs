using System.Collections;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// The hunt (Docs/Design/Yeniden_Tasarim.md, section 5). Two hunters walk the house from doorway to doorway:
/// Karakoncolos (loud, fast bursts, checks hiding places, held off by the hand mirror) and the Frozen (slow,
/// silent but for a shiver, opens doors, stands and listens). Nothing is ever written on screen.
///
/// Movement needs no NavMesh: rooms form a graph through their doorways (plan metres, see HouseBlockoutBuilder);
/// each straight leg is checked with a capsule, and a small grid search walks round furniture where a leg is blocked.
///
/// A hunt that starts on its own is bought with pressure: walking, doors, drawers and locks add to it, a dead stove
/// and a dark torch make each of them count for more. Standing still, crouching and hiding add nothing.
/// </summary>
[NoAutoStaticsCleanup]
[DefaultExecutionOrder(100)] // after MonsterPresence (animator speed) and FrozenPresence (the head it tilts)
public class HuntDirector : MonoBehaviour
{
    /// <summary>The first catch of an act only throws the player down. SaveSystem forgets this flag when an act begins.</summary>
    public const string CaughtFlag = "hunt_caught_once";
    private const string FrozenEntersFlag = "beat_frozen_enters";
    private const string FlickerId = "house_hunt";
    private const string MirrorFlickerId = "hunt_mirror";
    private const string MirrorFearId = "hunt_mirror";
    private const string LockOwner = "hunt_thrown";

    private const float HeldPace = 0.25f;        // how much of its pace is left while the mirror has it
    private const float HeldStandOff = 1.6f;     // and it does not push closer than this
    private const float FrozenTiltDegrees = 28f;
    private const float PressureCap = 2f;

    private const float Radius = 0.25f;
    private const float BodyHeight = 1.75f;
    private const float Cell = 0.2f;
    // Hiding must be survivable on one breath (HideSpot._maxBreathSeconds = 9 s). Worst case at the bedroom wardrobe:
    // 3.25 m in + 3.25 m out of earshot at 1.55 m/s = 4.2 s, plus SpotListenMax at its doors = 7.2 s, 1.8 s to spare.
    private const float HidingEarshot = 3.5f;
    private const float SpotListenMin = 1.8f;
    private const float SpotListenMax = 3f;
    private const float MirrorSecondsNeeded = 1.6f;
    private const float MinSpawnDistance = 4f;
    private const float LampEffectRadius = 4f;
    private const float FirstCatchStartSpeed = 0.55f;
    private const float FirstCatchSpeedDuration = 6f;
    private const float FirstCatchMuffleHz = 520f;
    private const float FirstCatchMuffleHold = 0.5f;
    private const float FirstCatchMuffleDuration = 3f;
    private const float FirstCatchBloodDelay = 0.35f;
    private const float OccludedCutoffHz = 800f;
    private const float ClearCutoffHz = 22000f;
    private const float OcclusionCheckInterval = 0.12f;
    private const float OcclusionSmoothSeconds = 0.2f;
    private const int HunterSoundSlots = 4;

    private struct SoundSlot
    {
        public Transform Transform;
        public AudioSource Source;
        public AudioLowPassFilter Filter;
    }

    private sealed class Link
    {
        public HouseRoom A;
        public HouseRoom B;
        public Vector3 Plan;      // middle of the doorway, plan metres
        public Vector3 AtoB;      // unit step through the doorway, plan space
        public string DoorName;
        public Door Door;

        public bool Open => Door == null || !Door.IsLocked;
    }

    public static HuntDirector Instance { get; private set; }
    public static bool IsHunting { get; private set; }

    [Header("Figures (wired by ActorBuilder)")]
    [SerializeField] private EncounterActors _actors;
    [SerializeField] private RuntimeAnimatorController _karakoncolosIdle;
    [SerializeField] private RuntimeAnimatorController _karakoncolosRun;

    [Header("Audio (filled by ActorBuilder, names follow the files)")]
    [SerializeField] private AudioClip[] _stepWood;
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _monsterStingDark;
    [SerializeField] private AudioClip _atticCombDrag;
    [SerializeField] private AudioClip _heavyThudAbove;
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _floorCreak;
    [SerializeField] private AudioClip _doorKnockAngry;
    [SerializeField] private AudioClip _boneCrack;
    [SerializeField] private AudioClip _candlePuff;

    [Header("Pace (m/s)")]
    [SerializeField] private float _karaWalk = 1.55f;
    [SerializeField] private float _karaBurst = 3.45f;
    [SerializeField] private float _karaCreep = 1.15f;
    [SerializeField] private float _frozenWalk = 0.65f;

    [Header("Tempo (seconds)")]
    [SerializeField, Tooltip("Never less than 90: the minimum quiet after a hunt.")] private Vector2 _gap = new Vector2(95f, 185f);
    [SerializeField, Tooltip("No hunt starts on its own for this long after act 2 begins.")]
    private Vector2 _firstQuiet = new Vector2(110f, 150f);

    [Header("Pressure that brings a self-started hunt")]
    [SerializeField, Tooltip("A hunt starts when the pressure reaches a value picked from this range.")]
    private Vector2 _pressureThreshold = new Vector2(0.9f, 1.15f);
    [SerializeField, Range(0.1f, 1f), Tooltip("The first hunt of the night needs only this share of the threshold.")]
    private float _firstHuntShare = 0.65f;
    [SerializeField, Tooltip("Per second of ordinary walking. Nothing while crouching, still or hidden.")]
    private float _walkPressure = 0.006f;
    [SerializeField, Tooltip("Per second of running.")] private float _runPressure = 0.015f;
    [SerializeField, Tooltip("Each door the player opens or closes.")] private float _doorPressure = 0.04f;
    [SerializeField, Tooltip("Each drawer or lid opened or closed.")] private float _drawerPressure = 0.035f;
    [SerializeField, Tooltip("Each lock opened (code lock or key).")] private float _lockPressure = 0.08f;
    [SerializeField, Tooltip("Multiplies all of the above while the stove is dead.")] private float _deadStovePressure = 1.6f;
    [SerializeField, Tooltip("Multiplies all of the above with the torch off in a dark house, away from the fire.")]
    private float _darkPressure = 1.35f;

    [Header("Story mode")]
    [SerializeField, Tooltip("Pressure needed for a self-started hunt, times this.")] private float _storyThreshold = 1.8f;
    [SerializeField, Tooltip("Quiet after a hunt, times this.")] private float _storyGap = 1.6f;
    [SerializeField, Tooltip("Seconds added to the warning.")] private float _storyWarning = 2.5f;

    [Header("Announcement (the player has this long to choose a hiding place)")]
    [SerializeField, Tooltip("From the first sound until the hunter is there.")]
    private Vector2 _warningSeconds = new Vector2(3.5f, 5.5f);
    [SerializeField, Tooltip("It stands this long where it appeared before it moves.")]
    private float _arrivalStillSeconds = 1.2f;
    [SerializeField, Tooltip("The same for StartHuntAt, where the figure has already been shown.")]
    private float _placedStillSeconds = 4.5f;

    private readonly Link[] _links =
    {
        new Link { A = HouseRoom.Living,   B = HouseRoom.Kitchen,     Plan = new Vector3(6f, 0f, 2.5f),   AtoB = Vector3.right },
        new Link { A = HouseRoom.Living,   B = HouseRoom.Corridor,    Plan = new Vector3(3f, 0f, 5f),     AtoB = Vector3.forward },
        new Link { A = HouseRoom.Kitchen,  B = HouseRoom.Corridor,    Plan = new Vector3(9f, 0f, 5f),     AtoB = Vector3.forward },
        new Link { A = HouseRoom.Corridor, B = HouseRoom.Bedroom,     Plan = new Vector3(2.5f, 0f, 7f),   AtoB = Vector3.forward, DoorName = "Door_Bedroom" },
        new Link { A = HouseRoom.Corridor, B = HouseRoom.Pantry,      Plan = new Vector3(6.75f, 0f, 7f),  AtoB = Vector3.forward, DoorName = "Door_Pantry" },
        new Link { A = HouseRoom.Corridor, B = HouseRoom.Grandfather, Plan = new Vector3(10.25f, 0f, 7f), AtoB = Vector3.forward, DoorName = "Door_Grandfather" },
        new Link { A = HouseRoom.Kitchen,  B = HouseRoom.Barn,        Plan = new Vector3(11f, 0f, 0f),    AtoB = Vector3.back,    DoorName = "Door_Barn" },
    };

    private static readonly HouseRoom[] GraphRooms =
    {
        HouseRoom.Living, HouseRoom.Kitchen, HouseRoom.Corridor, HouseRoom.Bedroom,
        HouseRoom.Pantry, HouseRoom.Grandfather, HouseRoom.Barn
    };

    private Transform _player;
    private FirstPersonController _fpc;
    private CharacterController _cc;
    private PlayerLook _look;
    private PlayerInputReader _input;
    private Camera _cam;
    private ColdSystem _cold;
    private Stove _stove;
    private Flashlight _flashlight;
    private HudMessages _hud;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private InterrogationSystem _interrogation;
    private EndingController _ending;
    private BehindYouDirector _behind;
    private HideSpot[] _spots;
    private OilLampFlicker[] _lamps;
    private float[] _lampHuntMul;
    private BloodCoughEffect _bloodCough;
    private AudioListener _listener;

    private readonly Dictionary<Collider, Door> _doorColliders = new Dictionary<Collider, Door>();
    private readonly HashSet<Collider> _wallColliders = new HashSet<Collider>();
    private readonly Collider[] _overlap = new Collider[24];
    private readonly RaycastHit[] _rayHits = new RaycastHit[24];
    private readonly RaycastHit[] _occlusionHits = new RaycastHit[16];
    private readonly List<Vector3> _path = new List<Vector3>();
    private readonly List<Vector3> _legs = new List<Vector3>();

    // First-catch aftermath: speed ramp, short muffled hearing, and one-shot blood-on-palm cue.
    private bool _firstCatchRecovering;
    private float _firstCatchElapsed;
    private bool _firstCatchBloodTriggered;
    private AudioLowPassFilter _muffleFilter;
    private bool _muffleFilterAdded;
    private float _muffleBaseCutoff;
    private bool _muffleBaseEnabled;

    // Occluded 3D hunter audio (non-allocating ray check, smoothed low-pass).
    private SoundSlot[] _soundSlots;
    private int _nextSoundSlot;
    private AudioLowPassFilter _mirrorFilter;
    private Vector3 _lastHunterSoundPos;
    private bool _hasHunterSoundPos;
    private bool _hunterOccluded;
    private float _hunterOcclusion;
    private float _nextOcclusionCheckAt;

    // Pressure that builds up to a hunt.
    private float _pressure;
    private float _threshold;
    private float _dark;          // the part of the pressure gathered in the dark: it favours the Frozen
    private bool _hunted;
    private float _selfStartFrom = -1f;
    private Door[] _doors = new Door[0];
    private Drawer[] _drawers = new Drawer[0];
    private bool[] _drawerOpen = new bool[0];
    private Door _triedDoor;
    private bool _triedDoorWasLocked;

    // What the mirror does to the hunter and to the player's hands.
    private HandsRig _hands;
    private AudioSource _mirrorSound;
    private Transform _shudderPart;
    private Vector3 _shudderPos;
    private Quaternion _shudderRot;
    private bool _mirrorFelt;
    private bool _frozenShownMirror;
    private Transform _tiltBone;
    private Quaternion _tiltUndo;
    private bool _tiltApplied;
    private float _tilt;
    private float _nextAllowedAt;
    private bool _pending;
    private float _pendingAt;
    private EncounterActorId _pendingWho;
    private HouseRoom _pendingFrom;

    // The hunt in progress.
    private EncounterActorId _who;
    private Transform _body;
    private Animator _bodyAnimator;
    private bool _present;
    private bool _caught;
    private bool _repelled;
    private bool _resolving;
    private bool _catching;
    private bool _held;
    private bool _seesPlayer;
    private HideSpot _pullSpot;
    private Vector3 _lastKnown;
    private float _lastSensedAt;
    private float _mirrorSeconds;
    private float _breathHeard;
    private float _breathGrace;
    private Vector3 _lastBodyPos;
    private float _stride;
    private float _nextVoiceAt;
    private bool _bursting;
    private float _burstFlipAt;
    private bool _noticed;
    private bool _lockHeld;
    private GameObject _grabGlow;

    // Slow swing of a door the Frozen opens.
    private Door _swingDoor;
    private Quaternion _swingClosed;
    private float _swingStart;

    private bool Interrupted => !_resolving && (_caught || _repelled || _pullSpot != null);
    private bool IsFrozenHunting => _who == EncounterActorId.Frozen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        Instance = null;
        IsHunting = false;
    }

    private void Awake()
    {
        Instance = this;
        _threshold = NewThreshold();
    }

    private void OnEnable()
    {
        EncounterSignals.Raised += OnSignal;
        NightEvents.NightFailed += OnNightFailed;
        NightEvents.NightCompleted += OnNightCompleted;
    }

    private void Start()
    {
        _fpc = FindAnyObjectByType<FirstPersonController>();
        if (_fpc != null)
        {
            _player = _fpc.transform;
            _cc = _fpc.GetComponent<CharacterController>();
            _look = _fpc.GetComponent<PlayerLook>();
        }
        _cam = Camera.main;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _cold = FindAnyObjectByType<ColdSystem>();
        _stove = FindAnyObjectByType<Stove>();
        _flashlight = FindAnyObjectByType<Flashlight>();
        _hud = FindAnyObjectByType<HudMessages>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _ending = FindAnyObjectByType<EndingController>();
        _behind = FindAnyObjectByType<BehindYouDirector>();
        _bloodCough = FindAnyObjectByType<BloodCoughEffect>();
        _listener = FindAnyObjectByType<AudioListener>();
        _spots = FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
        _lamps = FindObjectsByType<OilLampFlicker>(FindObjectsInactive.Include);
        _lampHuntMul = new float[_lamps.Length];
        for (int i = 0; i < _lampHuntMul.Length; i++) _lampHuntMul[i] = 1f;
        if (_actors == null) _actors = FindAnyObjectByType<EncounterActors>();
        _hands = FindAnyObjectByType<HandsRig>();

        _doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
        foreach (Door door in _doors)
        {
            door.InteractAttempted += OnDoorTried;
            foreach (Collider c in door.GetComponentsInChildren<Collider>(true)) _doorColliders[c] = door;
            for (int i = 0; i < _links.Length; i++)
                if (_links[i].DoorName == door.name) _links[i].Door = door;
        }
        CacheWallColliders();

        _drawers = FindObjectsByType<Drawer>(FindObjectsInactive.Include);
        _drawerOpen = new bool[_drawers.Length];
        for (int i = 0; i < _drawers.Length; i++) _drawerOpen[i] = _drawers[i].IsOpen;
    }

    private void OnDisable()
    {
        EncounterSignals.Raised -= OnSignal;
        NightEvents.NightFailed -= OnNightFailed;
        NightEvents.NightCompleted -= OnNightCompleted;
        if (IsHunting) Abort();
        RestoreLamps();
        ClearFirstCatchRecovery();
        StopHunterAudio();
    }

    private void OnDestroy()
    {
        if (IsHunting) Abort();
        RestoreLamps();
        ClearFirstCatchRecovery();
        if (_muffleFilterAdded && _muffleFilter != null) Destroy(_muffleFilter);
        _muffleFilter = null;
        foreach (Door door in _doors)
            if (door != null) door.InteractAttempted -= OnDoorTried;
        if (Instance == this) Instance = null;
    }

    private void OnNightFailed(string _, string __) => ClearFirstCatchRecovery();

    private void OnNightCompleted(NightData _) => ClearFirstCatchRecovery();

    /// <summary>World position of the active hunter while it is physically present in the house.</summary>
    public bool TryGetActiveHunterPosition(out Vector3 position)
    {
        if (IsHunting && _present && !_catching && _body != null && _body.gameObject.activeInHierarchy)
        {
            position = _body.position;
            return true;
        }
        position = Vector3.zero;
        return false;
    }

    // ---------------------------------------------------------------- public API

    /// <summary>
    /// Sends a hunter in from a room (None = wherever the player cannot see). When the moment does not allow it
    /// (a call, a door voice, an encounter, too soon after the last hunt) it waits and starts as soon as it may.
    /// </summary>
    public void StartHunt(EncounterActorId who, HouseRoom from)
    {
        if (IsHunting || HuntsOver || _actors == null || !_actors.Has(who)) return;
        _pending = true;
        _pendingWho = who;
        _pendingFrom = from;
        _pendingAt = Time.time;
        if (CanHunt()) Begin(null);
    }

    /// <summary>
    /// Begins a hunt at once with the figure standing exactly at <paramref name="worldPosition"/> (for a set piece
    /// that has already shown it there). Returns false, and queues nothing, when a scripted hunt could not start now:
    /// a hunt is running, hunts are over, the quiet after the last one has not passed, a story scene or an encounter
    /// is on, the Frozen has not been let in yet, or the spot is not a room the player can be reached from.
    /// </summary>
    public bool StartHuntAt(EncounterActorId who, Vector3 worldPosition)
    {
        if (!isActiveAndEnabled || !MayScript(who) || !CanHunt()) return false;
        HouseRoom room = HouseMap.RoomAt(worldPosition);
        if (!InGraph(room) || !Reachable(room, HouseMap.RoomAt(_player.position))) return false;
        // Never on top of the player: the announcement must still leave time to act.
        if (FlatDistance(worldPosition, _player.position) < 2f) return false;

        _pendingWho = who;
        _pendingFrom = room;
        Begin(worldPosition);
        return IsHunting;
    }

    /// <summary>
    /// Asks for a scripted hunt after a delay. It starts as soon after that as the moment allows. Returns false when
    /// a hunt is already running or waiting, or this hunter may not hunt.
    /// </summary>
    public bool RequestHunt(EncounterActorId who, float delaySeconds)
    {
        if (!MayScript(who) || _pending) return false;
        _pending = true;
        _pendingWho = who;
        _pendingFrom = HouseRoom.None;
        _pendingAt = Time.time + Mathf.Max(0f, delaySeconds);
        return true;
    }

    private bool MayScript(EncounterActorId who) =>
        !IsHunting && !HuntsOver && who != EncounterActorId.Child && _actors != null && _actors.MayAppear(who);

    /// <summary>Something was heard. A dropped mirror is about 0.9, a third wrong code 1.</summary>
    public void ReportNoise(Vector3 where, float loudness01)
    {
        float loud = Mathf.Clamp01(loudness01);
        if (IsHunting)
        {
            if (_body != null && FlatDistance(_body.position, where) < Mathf.Lerp(3f, 20f, loud)) _lastKnown = where;
            return;
        }
        _pressure = Mathf.Min(PressureCap, _pressure + loud);
    }

#if UNITY_EDITOR
    [ContextMenu("Test: Karakoncolos hunt (Play mode)")]
    private void TestKarakoncolos() { _nextAllowedAt = 0f; StartHunt(EncounterActorId.Karakoncolos, HouseRoom.None); }

    [ContextMenu("Test: Frozen hunt (Play mode)")]
    private void TestFrozen() { _nextAllowedAt = 0f; StartHunt(EncounterActorId.Frozen, HouseRoom.None); }
#endif

    // ---------------------------------------------------------------- frame

    private void Update()
    {
        UndoTilt();
        if (_player == null) return;
        if (_cam == null) _cam = Camera.main;
        UpdateFirstCatchRecovery();
        UpdateHunterOcclusion();
        float handiwork = ReadHandiwork();
        if (IsHunting)
        {
            if (MustAbort()) { Abort(); return; }
            if (Time.timeScale > 0f && _present && !_catching)
            {
                // An encounter that was forced mid-hunt hides every figure when it ends.
                if (_body != null && !_body.gameObject.activeSelf) _body.gameObject.SetActive(true);
                Sense();
                UpdateBody();
            }
            UpdateHuntLamps();
            UpdateMirrorFeel();
            return;
        }

        if (!NightEvents.IsRunning) return;
        // The grace starts with the act that allows hunts, or a slow first act would use it up.
        if (_selfStartFrom < 0f && NightEvents.CurrentAct >= 2)
        {
            _selfStartFrom = Time.time + Random.Range(_firstQuiet.x, _firstQuiet.y);
            _pressure = 0f;
            _dark = 0f;
        }
        UpdatePressure(handiwork);

        if (_pending)
        {
            // A hunt still queued from before the first memory must not walk into the finale.
            if (HuntsOver) _pending = false;
            else if (Time.time >= _pendingAt && CanHunt()) Begin(null);
            return;
        }

        int act = NightEvents.CurrentAct;
        if (act < 2 || act > 4 || _selfStartFrom < 0f || Time.time < _selfStartFrom || Time.time < _nextAllowedAt) return;
        if (_pressure < _threshold || !CanHunt()) return;

        // He does not hunt on his own before the story has let him in (NightManager's beat).
        bool frozenAllowed = act >= 3 && GameFlags.Has(FrozenEntersFlag) && _actors.Has(EncounterActorId.Frozen);
        float darkShare = _pressure > 0f ? Mathf.Clamp01(_dark / _pressure) : 0f;
        bool frozen = frozenAllowed && Random.value < Mathf.Lerp(0.25f, 0.7f, darkShare);
        EncounterActorId who = frozen ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
        _pressure = 0f;
        _dark = 0f;
        if (!_actors.Has(who)) return;
        _pending = true;
        _pendingWho = who;
        _pendingFrom = HouseRoom.None;
        _pendingAt = Time.time + Random.Range(2f, 9f);
    }

    private void LateUpdate()
    {
        TiltHead();
        SlowDoorSwing();
    }

    private void SlowDoorSwing()
    {
        if (_swingDoor == null) return;
        float t = (Time.time - _swingStart) / 3.2f;
        if (t >= 1f || !_swingDoor.IsOpen) { _swingDoor = null; return; }
        // Door.Update has just written its own quick swing; hold the leaf back so it creeps open.
        Transform leaf = _swingDoor.transform;
        leaf.localRotation = Quaternion.Slerp(_swingClosed, leaf.localRotation, Mathf.SmoothStep(0f, 1f, t));
    }

    private float NewThreshold() =>
        Mathf.Min(PressureCap, Random.Range(_pressureThreshold.x, _pressureThreshold.y) * (_hunted ? 1f : _firstHuntShare)
            * (GameSettings.StoryMode ? _storyThreshold : 1f));

    private void UpdatePressure(float handiwork)
    {
        bool playing = _input == null || _input.GameplayEnabled;
        if (!playing || HideSpot.IsPlayerHidden) return;

        float gain = handiwork;
        if (_fpc != null && _fpc.enabled && !_fpc.IsCrouching)
        {
            float speed = _fpc.CurrentSpeed;
            if (speed > 0.5f) gain += Time.deltaTime * (speed > 3f ? _runPressure : _walkPressure);
        }
        AddPressure(gain);
    }

    // Everything the player does counts for more with a dead stove, and in the dark without a torch.
    private void AddPressure(float amount)
    {
        if (amount <= 0f || _player == null) return;
        bool stoveDead = _stove != null && !_stove.IsLit;
        if (stoveDead) amount *= _deadStovePressure;

        bool lightOff = _flashlight != null && !_flashlight.IsOn;
        bool byFire = _stove != null && _stove.IsLit && FlatDistance(_player.position, _stove.transform.position) < 4.5f;
        bool darkHouse = NightEvents.CurrentAct >= 3 || stoveDead;
        if (lightOff && !byFire && darkHouse)
        {
            amount *= _darkPressure;
            _dark += amount;
        }
        _pressure = Mathf.Min(PressureCap, _pressure + amount);
    }

    // Doors tried and drawers moved since the last frame. Always read, so that nothing is counted late.
    private float ReadHandiwork()
    {
        float sum = 0f;
        if (_triedDoor != null)
        {
            if (!_triedDoor.IsLocked) sum += _triedDoorWasLocked ? _lockPressure + _doorPressure : _doorPressure;
            _triedDoor = null;
        }
        for (int i = 0; i < _drawers.Length; i++)
        {
            if (_drawers[i] == null || _drawers[i].IsOpen == _drawerOpen[i]) continue;
            _drawerOpen[i] = !_drawerOpen[i];
            sum += _drawerPressure;
        }
        return sum;
    }

    // Raised before the door has answered, so the result is read on the next Update.
    private void OnDoorTried(Door door)
    {
        _triedDoor = door;
        _triedDoorWasLocked = door.IsLocked;
    }

    private void OnSignal(EncounterTrigger trigger, Vector3 where)
    {
        if (trigger == EncounterTrigger.LockSolved && !IsHunting && NightEvents.IsRunning) AddPressure(_lockPressure);
    }

    // Act 5 and the finale belong to the story. The flag covers the moment before the new act is published.
    private static bool HuntsOver => NightEvents.CurrentAct > 4 || GameFlags.Has("first_memory_seen");

    private bool CanHunt()
    {
        if (_player == null || _actors == null || !NightEvents.IsRunning || Time.time < _nextAllowedAt || HuntsOver) return false;
        if (EncounterDirector.Busy || Flashback1985Director.IsRunning || NightEvents.DoorEncounterActive) return false;
        if (_doorVoice != null && _doorVoice.EncounterActive) return false;
        if (_phone != null && _phone.Busy) return false;
        if (_interrogation != null && _interrogation.IsActive) return false;
        if (_behind != null && _behind.EncounterActive) return false;
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return false;
        if (_cold != null && _cold.IsOutdoors) return false;
        return InGraph(HouseMap.RoomAt(_player.position));
    }

    // Story scenes and endings cut a hunt short. Notes, locks and the journal deliberately do not.
    private bool MustAbort()
    {
        if (!NightEvents.IsRunning || Flashback1985Director.IsRunning) return true;
        if (_interrogation != null && _interrogation.IsActive) return true;
        if (_input == null) return false;
        return _input.HasLock("ending") || _input.HasLock("interrogation") || _input.HasLock("door_death")
            || _input.HasLock("flashback_leadin") || _input.HasLock("intro_cinematic");
    }

    // ---------------------------------------------------------------- senses

    private void Sense()
    {
        float dt = Time.deltaTime;
        Vector3 pos = _body.position;
        bool hidden = HideSpot.IsPlayerHidden;
        HouseRoom playerRoom = HouseMap.RoomAt(_player.position);
        HouseRoom myRoom = HouseMap.RoomAt(pos);
        bool reachable = InGraph(playerRoom);
        float dist = FlatDistance(pos, _player.position);
        Vector3 eye = pos + Vector3.up * (IsFrozenHunting ? 1.55f : 2.2f);
        float speed = _fpc != null && _fpc.enabled ? _fpc.CurrentSpeed : 0f;
        bool crouched = _fpc != null && _fpc.IsCrouching;

        // The mirror slows Karakoncolos and then drives it off. The Frozen only tilts his head at it.
        _held = false;
        _frozenShownMirror = false;
        if (!_repelled)
        {
            HandMirror mirror = HandMirror.Instance;
            bool shown = mirror != null && mirror.IsRaised
                && (mirror.Shows(pos + Vector3.up * 2.2f, _body) || mirror.Shows(pos + Vector3.up * 1.5f, _body)
                    || mirror.Shows(pos + Vector3.up * 0.8f, _body));
            if (IsFrozenHunting) _frozenShownMirror = shown;
            else if (shown)
            {
                _held = true;
                _mirrorSeconds += dt;
                if (_mirrorSeconds >= MirrorSecondsNeeded) _repelled = true;
            }
            else _mirrorSeconds = Mathf.Max(0f, _mirrorSeconds - dt * 0.6f);
        }

        // Sight and hearing.
        _seesPlayer = false;
        if (!hidden && reachable)
        {
            bool clear = LineClear(eye, _player.position + Vector3.up * 1.2f);
            if (IsFrozenHunting)
                _seesPlayer = clear && (dist < 1.6f || (dist < 4.5f && playerRoom == myRoom && speed > 0.3f && !crouched));
            else
            {
                Vector3 to = _player.position - pos;
                to.y = 0f;
                _seesPlayer = clear && dist < 10f && (dist < 2.5f || Vector3.Angle(_body.forward, to) < 65f);
            }
            bool heard = (speed > 3f && dist < 16f) || (speed > 0.3f && !crouched && dist < 4f);
            if (_seesPlayer || heard)
            {
                _lastKnown = _player.position;
                _lastSensedAt = Time.time;
            }
            // The Frozen never loses the thread entirely.
            else if (IsFrozenHunting && Random.value < dt * 0.25f) _lastKnown = _player.position;
        }
        if (hidden && HideSpot.JustGaspedLoudly && dist < 9f) _lastKnown = _player.position;

        if (_seesPlayer && !_noticed)
        {
            _noticed = true;
            if (_tension != null) _tension.AddFright(IsFrozenHunting ? 0.4f : 0.65f);
        }

        // Hiding only works while the breath is held.
        HideSpot spot = HideSpot.ActiveSpot;
        if (hidden && spot != null && !_resolving && !_repelled && !_held && dist < HidingEarshot
            && (playerRoom == myRoom || LineClear(eye, spot.FrontPoint + Vector3.up * 1.4f)) && !HideSpot.IsHoldingBreath)
        {
            _breathHeard += dt;
            if (_breathHeard >= _breathGrace) _pullSpot = spot;
        }
        else
        {
            _breathHeard = Mathf.Max(0f, _breathHeard - dt);
        }

        // Caught.
        float reach = IsFrozenHunting ? 0.95f : 1.2f;
        bool climbing = _input != null && _input.HasLock("attic_ladder");   // a hand's breadth away, and gone up
        if (!hidden && !climbing && reachable && !_held && !_repelled && dist < reach
            && Mathf.Abs(_player.position.y - pos.y) < 1.2f && LineClear(pos + Vector3.up, _player.position + Vector3.up))
            _caught = true;
    }

    private void UpdateBody()
    {
        float dt = Time.deltaTime;
        Vector3 pos = _body.position;
        float moved = FlatDistance(pos, _lastBodyPos);
        _lastBodyPos = pos;
        bool moving = dt > 0f && moved / dt > 0.2f;

        if (IsFrozenHunting)
        {
            // Silent but for the shiver.
            if (Time.time >= _nextVoiceAt)
            {
                _nextVoiceAt = Time.time + Random.Range(4f, 9f);
                PlayHunter(_breathShiverOld != null ? _breathShiverOld : ProceduralAudio.CloseBreath(), pos + Vector3.up * 1.6f, 0.55f, 1f, 11f);
            }
            return;
        }

        if (_bodyAnimator != null)
        {
            RuntimeAnimatorController wanted = moving ? _karakoncolosRun : _karakoncolosIdle;
            if (wanted != null && _bodyAnimator.runtimeAnimatorController != wanted) _bodyAnimator.runtimeAnimatorController = wanted;
        }

        _stride += moved;
        if (_stride >= 0.75f)
        {
            _stride = 0f;
            AudioClip step = _stepWood != null && _stepWood.Length > 0 ? _stepWood[Random.Range(0, _stepWood.Length)] : null;
            PlayHunter(step != null ? step : ProceduralAudio.Thump(), pos + Vector3.up * 0.2f, 1f, 2f, 24f);
        }

        float dist = FlatDistance(pos, _player.position);
        if (dist < 6f && Time.time >= _nextVoiceAt)
        {
            _nextVoiceAt = Time.time + Random.Range(2.5f, 5f);
            PlayHunter(_monsterBreathClose, pos + Vector3.up * 2f, 0.85f, 1.2f, 14f);
        }
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, Mathf.Clamp01(1f - dist / 9f) * 0.75f);
    }

    // ---------------------------------------------------------------- the mirror

    // Felt from the first moment and growing until it breaks away: the scrape, the torch, the hands, the figure.
    private void UpdateMirrorFeel()
    {
        if (!_present || _catching || !_held || _repelled || Time.timeScale <= 0f || _body == null)
        {
            EndMirrorFeel();
            return;
        }

        float p = Mathf.Clamp01(_mirrorSeconds / MirrorSecondsNeeded);
        AudioSource sound = MirrorSound();
        sound.transform.position = _body.position + Vector3.up * 1.7f;
        sound.volume = Mathf.Lerp(0.35f, 0.9f, p) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
        sound.pitch = Mathf.Lerp(0.55f, 0.75f, p);
        if (!_mirrorFelt)
        {
            _mirrorFelt = true;
            if (sound.clip != null) sound.Play();
            PlayHunter(_monsterBreathClose != null ? _monsterBreathClose : ProceduralAudio.CloseBreath(), _body.position + Vector3.up * 2f, 1f, 2f, 16f);
        }

        // Flashlight and HandsRig soften these themselves for reduced flashing and reduced motion.
        if (_flashlight != null) _flashlight.SetFlickerSource(MirrorFlickerId, Mathf.Lerp(0.3f, 1f, p));
        if (_hands != null) _hands.SetFearSource(MirrorFearId, Mathf.Lerp(0.35f, 0.9f, p));
        if (_bodyAnimator != null) _bodyAnimator.speed = Mathf.Lerp(0.5f, 0.15f, p);

        if (_shudderPart != null)
        {
            float amount = Mathf.Lerp(0.35f, 1f, p) * (GameSettings.ReducedMotion ? 0.3f : 1f);
            float t = Time.time * 23f;
            float a = Mathf.PerlinNoise(t, 0.3f) - 0.5f;
            float b = Mathf.PerlinNoise(0.7f, t) - 0.5f;
            _shudderPart.localPosition = _shudderPos + new Vector3(a, 0f, b) * (0.07f * amount);
            _shudderPart.localRotation = _shudderRot * Quaternion.Euler(0f, a * 12f * amount, b * 9f * amount);
        }
    }

    private void EndMirrorFeel()
    {
        if (!_mirrorFelt) return;
        _mirrorFelt = false;
        if (_mirrorSound != null) _mirrorSound.Stop();
        if (_flashlight != null) _flashlight.SetFlickerSource(MirrorFlickerId, 0f);
        if (_hands != null) _hands.SetFearSource(MirrorFearId, 0f);
        if (_bodyAnimator != null) _bodyAnimator.speed = 1f;
        if (_shudderPart != null)
        {
            _shudderPart.localPosition = _shudderPos;
            _shudderPart.localRotation = _shudderRot;
        }
    }

    private AudioSource MirrorSound()
    {
        if (_mirrorSound != null) return _mirrorSound;
        GameObject host = new GameObject("HuntMirrorScrape");
        host.transform.SetParent(transform, false);
        _mirrorSound = host.AddComponent<AudioSource>();
        _mirrorSound.playOnAwake = false;
        _mirrorSound.loop = true;
        _mirrorSound.spatialBlend = 1f;
        _mirrorSound.rolloffMode = AudioRolloffMode.Linear;
        _mirrorSound.minDistance = 2f;
        _mirrorSound.maxDistance = 18f;
        AudioRouting.Route(_mirrorSound, AudioRouting.Bus.Sfx);
        _mirrorSound.clip = _atticCombDrag != null ? _atticCombDrag : ProceduralAudio.Scratch();
        _mirrorFilter = host.AddComponent<AudioLowPassFilter>();
        _mirrorFilter.cutoffFrequency = OcclusionCutoff(_hunterOcclusion);
        _mirrorFilter.lowpassResonanceQ = 1f;
        return _mirrorSound;
    }

    // Layered on top of FrozenPresence's head for one frame; UndoTilt takes it off again before the next pose.
    private void TiltHead()
    {
        if (_tiltBone == null || Time.deltaTime <= 0f) return;
        bool wanted = IsHunting && _present && !_catching && _frozenShownMirror;
        _tilt = Mathf.MoveTowards(_tilt, wanted ? 1f : 0f, Time.deltaTime / 0.7f);
        if (_tilt <= 0f || _body == null) return;
        _tiltUndo = _tiltBone.localRotation;
        _tiltBone.rotation = Quaternion.AngleAxis(FrozenTiltDegrees * Mathf.SmoothStep(0f, 1f, _tilt), _body.forward) * _tiltBone.rotation;
        _tiltApplied = true;
    }

    private void UndoTilt()
    {
        // While paused nothing poses the figure again, so the tilt stays where it is.
        if (!_tiltApplied || Time.deltaTime <= 0f) return;
        _tiltApplied = false;
        if (_tiltBone != null) _tiltBone.localRotation = _tiltUndo;
    }

    // ---------------------------------------------------------------- the hunt

    // placedAt: the figure has already been shown there (StartHuntAt); otherwise a spot out of sight is chosen.
    private void Begin(Vector3? placedAt)
    {
        _pending = false;
        _who = _pendingWho;
        GameObject figure = _actors.Get(_who);
        if (figure == null) return;

        _body = figure.transform;
        _bodyAnimator = figure.GetComponentInChildren<Animator>(true);
        if (_bodyAnimator != null) _bodyAnimator.speed = 1f;   // an encounter may have left it frozen
        IsHunting = true;
        _present = false;
        _caught = false;
        _repelled = false;
        _resolving = false;
        _catching = false;
        _held = false;
        _seesPlayer = false;
        _noticed = false;
        _pullSpot = null;
        _mirrorSeconds = 0f;
        _breathHeard = 0f;
        _breathGrace = Random.Range(0.6f, 1.1f);
        _bursting = false;
        _burstFlipAt = 0f;
        _lastKnown = _player.position;
        _lastSensedAt = -10f;
        _hasHunterSoundPos = false;

        _frozenShownMirror = false;
        _tilt = 0f;
        _tiltBone = null;
        if (IsFrozenHunting)
        {
            FrozenPresence frozen = figure.GetComponentInChildren<FrozenPresence>(true);
            _tiltBone = frozen != null ? frozen.HeadBone : null;
            if (frozen != null) frozen.HeadYaw = null;   // a set piece may have left him looking elsewhere
        }
        _shudderPart = null;
        if (!IsFrozenHunting)
        {
            _shudderPart = _bodyAnimator != null && _bodyAnimator.transform != _body ? _bodyAnimator.transform
                : _body.childCount > 0 ? _body.GetChild(0) : null;
            if (_shudderPart != null)
            {
                _shudderPos = _shudderPart.localPosition;
                _shudderRot = _shudderPart.localRotation;
            }
        }
        StartCoroutine(Hunt(_pendingFrom, placedAt));
    }

    private IEnumerator Hunt(HouseRoom from, Vector3? placedAt)
    {
        Vector3 spawn;
        if (placedAt.HasValue) spawn = placedAt.Value;
        else
        {
            if (!TrySpawnPoint(from, out spawn)) { Finish(true); yield break; }

            // Two sounds, the second one nearer in kind, before anything is there to see.
            float warning = Random.Range(_warningSeconds.x, _warningSeconds.y) + (GameSettings.StoryMode ? _storyWarning : 0f);
            Announce(spawn, false);
            yield return new WaitForSeconds(warning * 0.5f);
            Announce(spawn, true);
            yield return new WaitForSeconds(warning * 0.5f);

            // The player may have walked round to look, or right up to the spot without looking; choose again if so.
            if ((PlayerSees(spawn) || FlatDistance(spawn, _player.position) < MinSpawnDistance)
                && !TrySpawnPoint(from, out spawn)) { Finish(true); yield break; }
        }

        _actors.Show(_who, spawn, _player.position - spawn);
        _lastBodyPos = spawn;
        _present = true;
        if (_flashlight != null && IsFrozenHunting) _flashlight.SetFlickerSource(FlickerId, 0f);
        // The story beat counts only once he is really in the house (a queued or aborted hunt is asked for again).
        if (IsFrozenHunting) GameFlags.Set(FrozenEntersFlag);
        PlaytestLog.Write("hunt_start", NightEvents.CurrentAct, NightEvents.NightSeconds, _who + " in " + HouseMap.RoomAt(spawn));

        // It stands a moment before it comes, so that there is still time to choose a hiding place.
        if (placedAt.HasValue)
        {
            Announce(spawn, false);
            yield return Listen(_placedStillSeconds * 0.5f, null);
            if (!Interrupted) Announce(spawn, true);
            yield return Listen(_placedStillSeconds * 0.5f, null);
        }
        else yield return Listen(_arrivalStillSeconds, null);

        while (!_caught && !_repelled)
        {
            if (_pullSpot != null)
            {
                yield return PullHidingPlace();
                yield return null;
                continue;
            }
            yield return IsFrozenHunting ? FrozenSearch() : KarakoncolosSearch();
            if (Interrupted) { yield return null; continue; }
            yield return Leave();
            if (Interrupted) { yield return null; continue; }
            break;
        }

        if (_repelled) yield return Retreat();
        else if (_caught) yield return Caught();
        Finish(false);
    }

    private void Announce(Vector3 at, bool second)
    {
        if (IsFrozenHunting)
        {
            if (!second)
            {
                if (_ambient != null) _ambient.DuckForScare(8f);
                PlayHunter(_floorCreak != null ? _floorCreak : ProceduralAudio.Creak(), at + Vector3.up * 0.2f, 0.85f, 3f, 30f);
            }
            else PlayHunter(_breathShiverOld != null ? _breathShiverOld : ProceduralAudio.CloseBreath(), at + Vector3.up * 1.6f, 0.75f, 3f, 24f);
        }
        else if (!second)
        {
            AudioClip thud = _heavyThudAbove != null ? _heavyThudAbove : _atticCombDrag;
            PlayHunter(thud != null ? thud : ProceduralAudio.Thump(), at + Vector3.up * 2.8f, 1f, 3f, 30f);
            if (_ambient != null) _ambient.DuckForScare(4f);
        }
        else PlayHunter(_atticCombDrag != null ? _atticCombDrag : ProceduralAudio.Scratch(), at + Vector3.up * 1.6f, 1f, 3f, 30f);

        if (!second && _tension != null) _tension.AddFright(0.2f);
        // The torch notices too. Flashlight softens this for reduced flashing.
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, second ? 0.3f : 0.18f);
    }

    private IEnumerator KarakoncolosSearch()
    {
        float endAt = Time.time + Random.Range(30f, 50f);
        HouseRoom previous = HouseRoom.None;
        while (Time.time < endAt && !Interrupted)
        {
            yield return null;
            if (_seesPlayer) { yield return Chase(); continue; }

            HouseRoom here = HouseMap.RoomAt(_body.position);
            HouseRoom next = ChooseRoom(here, previous);
            previous = here;

            // A hiding place is tried straight from the door, with no stroll and pause first: no breath would last.
            HideSpot spot = SpotIn(next);
            if (spot == null || (spot != HideSpot.ActiveSpot && Random.value > 0.5f))
            {
                yield return WalkTo(RoomPoint(next), _karaWalk, () => _seesPlayer);
                if (_seesPlayer || Interrupted) continue;
                yield return Listen(Random.Range(0.6f, 1.8f), () => _seesPlayer);
                continue;
            }
            yield return WalkTo(spot.FrontPoint, _karaWalk, () => _seesPlayer);
            if (_seesPlayer || Interrupted) continue;
            Face(spot.transform.position);
            yield return Listen(Random.Range(SpotListenMin, SpotListenMax), () => _seesPlayer);
            if (_seesPlayer || Interrupted) continue;
            // Move right out of the room, or a hidden player could never breathe again.
            previous = HouseRoom.None;
            HouseRoom away = Neighbour(HouseMap.RoomAt(_body.position), HouseRoom.None);
            yield return WalkTo(RoomPoint(away), _karaWalk, () => _seesPlayer);
            _lastKnown = HouseMap.Centre(away);
        }
    }

    private IEnumerator Chase()
    {
        while (!Interrupted && (_seesPlayer || Time.time - _lastSensedAt < 2.5f))
        {
            float replanAt = Time.time + 0.45f;
            yield return WalkTo(_lastKnown, -1f, () => Time.time >= replanAt);
            yield return null;
            if (!_seesPlayer && FlatDistance(_body.position, _lastKnown) < 0.6f) break;
        }
        if (!Interrupted) yield return Listen(Random.Range(0.8f, 2f), () => _seesPlayer);
    }

    private IEnumerator FrozenSearch()
    {
        yield return Listen(Random.Range(1f, 3f), null);

        HouseRoom target = HouseRoom.None;
        for (int attempt = 0; attempt < 3 && !Interrupted; attempt++)
        {
            bool wasHidden = HideSpot.IsPlayerHidden;
            HouseRoom playerRoom = HouseMap.RoomAt(_player.position);
            HouseRoom here = HouseMap.RoomAt(_body.position);
            target = InGraph(playerRoom) && Reachable(here, playerRoom) ? playerRoom : Neighbour(here, HouseRoom.None);
            // Now and then he is one room out.
            if (!wasHidden && Random.value < 0.2f) target = Neighbour(target, HouseRoom.None);

            Vector3 goal;
            if (wasHidden && target == playerRoom) goal = DoorwayInside(target);
            else if (target == playerRoom)
            {
                Vector2 off = Random.insideUnitCircle * 1.8f;
                goal = _player.position + new Vector3(off.x, 0f, off.y);
                if (HouseMap.RoomAt(goal) != target) goal = _player.position;
                goal.y = _body.position.y;
            }
            else goal = RoomPoint(target);

            yield return WalkTo(goal, _frozenWalk, () => _seesPlayer || HideSpot.IsPlayerHidden != wasHidden);
            if (_seesPlayer || HideSpot.IsPlayerHidden == wasHidden) break;
            yield return null;
        }

        // Stand and listen. A still, quiet player can outlast him.
        bool nearHidden = HideSpot.IsPlayerHidden && target == HouseMap.RoomAt(_player.position);
        float until = Time.time + (nearHidden ? Random.Range(1.5f, 3f) : Random.Range(7f, 13f));
        while (Time.time < until && !Interrupted)
        {
            if (_seesPlayer)
            {
                float replanAt = Time.time + 0.8f;
                yield return WalkTo(_lastKnown, _frozenWalk, () => Time.time >= replanAt);
            }
            yield return null;
        }
    }

    private IEnumerator Leave()
    {
        float speed = IsFrozenHunting ? _frozenWalk : _karaWalk;
        float started = Time.time;
        System.Func<bool> gone = () => !_held && (Time.time - started > 25f
            || (Time.time - started > 3f && FlatDistance(_body.position, _player.position) > 3.5f && !PlayerSees(_body.position)));

        // Out by the nearest door while someone hides here: no breath lasts through a walk past the hiding place.
        HouseRoom here = HouseMap.RoomAt(_body.position);
        int door = HideSpot.IsPlayerHidden && HouseMap.RoomAt(_player.position) == here ? NearestDoorway(here) : -1;
        if (door >= 0) yield return WalkTo(RoomPoint(_links[door].A == here ? _links[door].B : _links[door].A), speed, gone);

        yield return WalkTo(RoomPoint(FarthestRoom()), speed, gone);
        while (!Interrupted && !gone()) yield return null;
        // Still being stared at after all this: the light stutters and he is not there.
        if (!Interrupted && PlayerSees(_body.position) && _flashlight != null) _flashlight.Suppress(0.7f);
    }

    private IEnumerator PullHidingPlace()
    {
        _resolving = true;
        HideSpot spot = _pullSpot;
        yield return WalkTo(spot.FrontPoint, IsFrozenHunting ? 1.1f : 3f, () => HideSpot.ActiveSpot != spot || _repelled);
        // A blocked way leaves it standing off: it must be at the doors to pull them open.
        if (HideSpot.ActiveSpot == spot && !_repelled && FlatDistance(_body.position, spot.FrontPoint) < 1.6f)
        {
            Face(spot.transform.position);
            yield return new WaitForSeconds(IsFrozenHunting ? 1.2f : 0.35f);
            if (HideSpot.ActiveSpot == spot && !_repelled)
            {
                spot.PullOpen();
                _caught = true;
            }
        }
        _pullSpot = null;
        _breathHeard = 0f;
        _resolving = false;
    }

    private IEnumerator Retreat()
    {
        _resolving = true;
        _held = false;
        PlayHunter(_atticCombDrag, _body.position + Vector3.up * 1.6f, 1f, 2f, 20f);
        PlayHunter(_monsterStingDark, _body.position + Vector3.up * 2f, 0.45f, 2f, 20f);
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, 0.8f);
        PlaytestLog.Write("hunt_repelled", NightEvents.CurrentAct, NightEvents.NightSeconds, "mirror");

        float until = Time.time + 2.2f;
        yield return WalkTo(RoomPoint(FarthestRoom()), _karaBurst + 1f, () => Time.time >= until);
        if (_flashlight != null) _flashlight.Suppress(0.5f);
    }

    private IEnumerator Caught()
    {
        _resolving = true;
        _catching = true;
        if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
        Play(_monsterStingDark != null ? _monsterStingDark : ProceduralAudio.HorrorSting(), _player.position + Vector3.up * 1.4f, 1f, 2f, 20f);
        HapticsService.Pulse(0.8f, 1f, 0.5f);

        yield return Grab();

        if (GameFlags.Has(CaughtFlag) && !GameSettings.StoryMode)
        {
            ClearFirstCatchRecovery();
            if (_flashlight != null) _flashlight.Suppress(3f);
            if (_hud != null) _hud.SetFade(1f);
            Play(_boneCrack != null ? _boneCrack : ProceduralAudio.Thump(), _player.position + Vector3.up, 1f, 2f, 20f);
            yield return new WaitForSeconds(0.55f);
            PlaytestLog.Write("hunt_caught", NightEvents.CurrentAct, NightEvents.NightSeconds, "ending");
            EndingController ending = _ending;
            Finish(false);
            SteamService.Unlock("ENDING_HUNTED");
            if (ending != null) ending.Trigger("#end.hunted.title", "#end.hunted.body", false);
            yield break;
        }

        GameFlags.Set(CaughtFlag);
        PlaytestLog.Write("hunt_caught", NightEvents.CurrentAct, NightEvents.NightSeconds, "thrown down");
        yield return ThrowDown();
    }

    private void HoldPlayer()
    {
        if (_lockHeld) return;
        EndingController.ForceCloseActiveModals();
        _lockHeld = true;
        if (_input != null)
        {
            _input.PushLock(LockOwner);
            if (!Application.isMobilePlatform)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
        if (_hud != null) _hud.ClearSubtitle();
    }

    // Being caught has a face: the head is wrenched round and it is there, a hand's breadth away.
    private IEnumerator Grab()
    {
        if (_cam == null || _body == null) yield break;
        HoldPlayer();

        MonsterPresence presence = _body.GetComponentInChildren<MonsterPresence>(true);
        Transform skull = presence != null ? presence.Skull : null;
        if (skull == null && _bodyAnimator != null && _bodyAnimator.isHuman) skull = _bodyAnimator.GetBoneTransform(HumanBodyBones.Head);
        if (skull == null) yield break;
        if (presence != null) presence.Lunge();

        Vector3 to = _body.position - _player.position;
        to.y = 0f;
        to = to.sqrMagnitude > 0.04f ? to.normalized : _player.forward;
        Quaternion playerFrom = _player.rotation, playerTo = Quaternion.LookRotation(to);
        Quaternion bodyFrom = _body.rotation, bodyTo = Quaternion.LookRotation(-to) * Quaternion.Euler(IsFrozenHunting ? 6f : 14f, 0f, 0f);
        Vector3 bodyStart = _body.position;
        if (_bodyAnimator != null) _bodyAnimator.speed = 0.35f;

        // A little light of its own, so that the face is there to see even with the torch off.
        _grabGlow = new GameObject("GrabGlow");
        Light glow = _grabGlow.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 1.8f;
        glow.intensity = 0.5f;
        glow.color = new Color(1f, 0.84f, 0.68f);
        glow.shadows = LightShadows.None;

        Play(_monsterBreathClose, _player.position + to * 0.5f + Vector3.up * 1.5f, 1f, 2f, 10f);
        // The old man straightens his bowed neck after this runs, which carries his face back again.
        float closer = IsFrozenHunting ? 0.27f : 0f;
        const float Snap = 0.17f, Hold = 0.62f;
        for (float t = 0f; t < Snap + Hold; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / Snap);
            _player.rotation = Quaternion.Slerp(playerFrom, playerTo, k);
            if (_look != null)
            {
                _look.SetPitch(0f);
                float shake = GameSettings.ReducedMotion ? 0f : Mathf.Clamp01(t / Snap) * 2.4f;
                _look.AdditiveRotation = new Vector3(Mathf.PerlinNoise(t * 24f, 1.7f) - 0.5f, Mathf.PerlinNoise(3.1f, t * 21f) - 0.5f, Mathf.PerlinNoise(t * 17f, 8.4f) - 0.5f) * shake;
            }

            _body.rotation = Quaternion.Slerp(bodyFrom, bodyTo, k);
            Vector3 eye = _cam.transform.position;
            float reach = Mathf.Lerp(0.74f, 0.56f, t / (Snap + Hold)) - closer;
            Vector3 face = eye + to * reach + Vector3.down * 0.05f;
            _body.position = Vector3.Lerp(bodyStart, face - (skull.position - _body.position), k);
            glow.transform.position = eye + to * 0.1f + Vector3.down * 0.34f;
            if (_flashlight != null) _flashlight.Dim = Mathf.Lerp(1f, 0.22f, k);   // his arm is a hand's breadth from the lens
            yield return null;
        }
        if (_look != null) _look.AdditiveRotation = Vector3.zero;
        DropGrabGlow();
    }

    private void DropGrabGlow()
    {
        if (_grabGlow != null) Destroy(_grabGlow);
        _grabGlow = null;
        if (_flashlight != null) _flashlight.Dim = 1f;
    }

    // The first time in an act (every time in story mode) it only throws the player down: they come round on the
    // living-room floor, cold, the stove low.
    private IEnumerator ThrowDown()
    {
        HoldPlayer();
        if (_flashlight != null) _flashlight.Suppress(7f);
        Play(_boneCrack != null ? _boneCrack : ProceduralAudio.Thump(), _player.position + Vector3.up, 1f, 2f, 20f);

        float side = Random.value < 0.5f ? -1f : 1f;
        float roll = GameSettings.ReducedMotion ? 0f : 70f * side;
        for (float t = 0f; t < 0.45f; t += Time.deltaTime)
        {
            float k = t / 0.45f;
            Lie(k * k, roll);
            if (_hud != null) _hud.SetFade(Mathf.Clamp01(k * 1.4f - 0.3f));
            yield return null;
        }
        Lie(1f, roll);
        if (_hud != null) _hud.SetFade(1f);
        Play(ProceduralAudio.Thump(), _player.position, 1f, 2f, 20f);

        // In the dark: the figure goes, the player is carried to the floor by the stove.
        _present = false;
        _actors.Hide(_who);
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, 0f);
        yield return new WaitForSeconds(1.6f);
        Play(_candlePuff, _player.position + Vector3.up, 0.7f, 2f, 20f);
        MoveToLivingRoom();
        if (_cold != null) _cold.ApplyColdShock(0.45f, Mathf.Clamp(_cold.Health - 0.25f, 0f, 0.25f));
        if (_stove != null) _stove.DrainFuel(Mathf.Max(0f, _stove.Fuel - 0.18f));
        yield return new WaitForSeconds(2.2f);

        if (_hud != null) yield return _hud.FadeTo(0f, 2.6f);
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            Lie(1f - Mathf.SmoothStep(0f, 1f, t / 2.4f), roll);
            yield return null;
        }
        Lie(0f, 0f);
        ReleaseThrow();
        BeginFirstCatchRecovery();
    }

    private void Lie(float amount, float roll)
    {
        if (_fpc != null) _fpc.AdditiveCameraOffset = new Vector3(0f, -1.15f * amount, 0f);
        if (_look != null) _look.AdditiveRotation = new Vector3(0f, 0f, roll * amount);
    }

    private void ReleaseThrow()
    {
        if (!_lockHeld) return;
        _lockHeld = false;
        Lie(0f, 0f);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void MoveToLivingRoom()
    {
        Vector3[] spots =
        {
            new Vector3(3f, 0f, 2.5f), new Vector3(2.2f, 0f, 2.2f), new Vector3(4f, 0f, 3f),
            new Vector3(3f, 0f, 3.8f), new Vector3(1.6f, 0f, 3.2f), new Vector3(4.5f, 0f, 1.6f)
        };
        float floor = HouseMap.FloorY(HouseRoom.Living);
        Vector3 pick = HouseMap.ToWorld(spots[0]);
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 p = HouseMap.ToWorld(spots[i]);
            if (Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.4f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
            pick = p;
            break;
        }
        pick.y = floor + 0.03f;

        Vector3 facing = _stove != null ? _stove.transform.position - pick : Vector3.forward;
        facing.y = 0f;
        if (_cc != null) _cc.enabled = false;
        _player.position = pick;
        if (facing.sqrMagnitude > 0.01f) _player.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
        if (_cc != null) _cc.enabled = true;
        if (_look != null) _look.SetPitch(0f);
    }

    private void Abort()
    {
        StopAllCoroutines();
        ClearFirstCatchRecovery();
        Finish(false);
    }

    private void Finish(bool neverAppeared)
    {
        if (!IsHunting) return;
        IsHunting = false;
        _present = false;
        _catching = false;
        _held = false;
        _frozenShownMirror = false;
        _swingDoor = null;
        RestoreLamps();
        EndMirrorFeel();
        if (_tiltApplied && _tiltBone != null) _tiltBone.localRotation = _tiltUndo;
        _tiltApplied = false;
        _tiltBone = null;
        if (_body != null) _body.gameObject.SetActive(false);
        if (_bodyAnimator != null && !IsFrozenHunting && _karakoncolosIdle != null) _bodyAnimator.runtimeAnimatorController = _karakoncolosIdle;
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, 0f);
        DropGrabGlow();
        ReleaseThrow();

        float ward = GameFlags.Has("house_warded_combs") ? 1.3f : 1f;
        if (GameSettings.StoryMode) ward *= _storyGap;
        _nextAllowedAt = Time.time + (neverAppeared ? 20f : Mathf.Max(90f, Random.Range(_gap.x, _gap.y) * ward));
        // Nowhere unseen to come from: the request stays queued (a story hunt must not get lost).
        _pending = neverAppeared;
        _pendingAt = Time.time;
        _pressure = 0f;
        _dark = 0f;
        if (!neverAppeared) _hunted = true;
        _threshold = NewThreshold();
        PlaytestLog.Write("hunt_end", NightEvents.CurrentAct, NightEvents.NightSeconds, _who.ToString());
    }

    // ---------------------------------------------------------------- movement

    /// <summary>Walks to a floor point. A negative speed means Karakoncolos' bursts.</summary>
    private IEnumerator WalkTo(Vector3 goal, float speed, System.Func<bool> stop)
    {
        BuildPath(_body.position, goal, _path);
        int i = 0;
        while (i < _path.Count)
        {
            if (Interrupted || (stop != null && stop())) yield break;
            bool slowed = _held && !_repelled;
            if (slowed && FlatDistance(_body.position, _player.position) < HeldStandOff) { yield return null; continue; }

            float pace = speed;
            if (pace < 0f)
            {
                if (Time.time >= _burstFlipAt)
                {
                    _bursting = !_bursting;
                    _burstFlipAt = Time.time + (_bursting ? Random.Range(0.8f, 1.5f) : Random.Range(0.6f, 1.3f));
                }
                pace = _bursting ? _karaBurst : _karaCreep;
            }

            Vector3 pos = _body.position;
            Vector3 to = _path[i] - pos;
            to.y = 0f;
            float dist = to.magnitude;
            float step = pace * (slowed ? HeldPace : 1f) * Time.deltaTime;
            Vector3 next = dist <= step ? _path[i] : pos + to / dist * step;

            Link closed = ClosedDoorAt(next);
            if (closed != null)
            {
                Face(HouseMap.ToWorld(closed.Plan));
                yield return OpenDoor(closed.Door);
                continue;
            }

            _body.position = next;
            if (dist > 0.05f)
                _body.rotation = Quaternion.Slerp(_body.rotation, Quaternion.LookRotation(to / dist, Vector3.up),
                    1f - Mathf.Exp(-(IsFrozenHunting ? 2.5f : 8f) * Time.deltaTime));
            if (dist <= step) i++;
            yield return null;
        }
    }

    private IEnumerator Listen(float seconds, System.Func<bool> stop)
    {
        float until = Time.time + seconds;
        while (Time.time < until && !Interrupted && (stop == null || !stop())) yield return null;
    }

    private Link ClosedDoorAt(Vector3 point)
    {
        for (int i = 0; i < _links.Length; i++)
        {
            Link l = _links[i];
            if (l.Door == null || l.Door.IsOpen || l.Door.IsLocked) continue;
            if (FlatDistance(point, HouseMap.ToWorld(l.Plan)) < 0.85f) return l;
        }
        return null;
    }

    private IEnumerator OpenDoor(Door door)
    {
        if (IsFrozenHunting)
        {
            // The handle is tried, a long pause, then the leaf creeps open.
            // The waits end early on a catch or a repel, so the hunter never stands frozen in front of the player.
            door.Rattle(0.7f);
            yield return Listen(Random.Range(1.3f, 2.6f), null);
            if (Interrupted || door.IsOpen || door.IsLocked) yield break;
            _swingClosed = door.transform.localRotation;
            _swingStart = Time.time;
            _swingDoor = door;
            door.SetOpen(true);
            yield return Listen(2.6f, null);
        }
        else
        {
            PlayHunter(_doorKnockAngry, door.transform.position + Vector3.up * 1.2f, 1f, 2f, 28f);
            yield return Listen(Random.Range(0.25f, 0.6f), null);
            if (Interrupted || door.IsOpen || door.IsLocked) yield break;
            door.ForceOpen(4f);
            yield return Listen(0.25f, null);
        }
    }

    private void Face(Vector3 point)
    {
        Vector3 d = point - _body.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) _body.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
    }

    // ---------------------------------------------------------------- paths

    // Doorway by doorway to the goal; every leg is either straight and clear, or walks round what is in the way.
    private void BuildPath(Vector3 from, Vector3 goal, List<Vector3> path)
    {
        path.Clear();
        _legs.Clear();
        float floor = _body.position.y;
        goal.y = floor;

        HouseRoom a = HouseMap.RoomAt(from);
        HouseRoom b = HouseMap.RoomAt(goal);
        List<Link> route = Route(a, b);
        if (route == null) return;   // behind a locked door

        HouseRoom at = a;
        for (int i = 0; i < route.Count; i++)
        {
            Link l = route[i];
            Vector3 dir = l.A == at ? l.AtoB : -l.AtoB;
            _legs.Add(Floor(HouseMap.ToWorld(l.Plan - dir * 0.6f), floor));
            _legs.Add(Floor(HouseMap.ToWorld(l.Plan), floor));
            _legs.Add(Floor(HouseMap.ToWorld(l.Plan + dir * 0.6f), floor));
            at = l.A == at ? l.B : l.A;
        }
        _legs.Add(goal);

        // Do not walk back to a doorway point that is already behind.
        while (_legs.Count > 1 && SegmentClear(from, _legs[1])) _legs.RemoveAt(0);

        Vector3 prev = from;
        for (int i = 0; i < _legs.Count; i++)
        {
            Vector3 leg = _legs[i];
            if (SegmentClear(prev, leg)) path.Add(leg);
            else if (!Detour(prev, leg, path)) return;
            prev = path.Count > 0 ? path[path.Count - 1] : prev;
        }
    }

    // Breadth-first search on a fine grid over the rooms involved. False when it cannot get close to the target.
    private bool Detour(Vector3 from, Vector3 to, List<Vector3> into)
    {
        Vector2 min = new Vector2(Mathf.Min(from.x, to.x), Mathf.Min(from.z, to.z));
        Vector2 max = new Vector2(Mathf.Max(from.x, to.x), Mathf.Max(from.z, to.z));
        Grow(HouseMap.RoomAt(from), ref min, ref max);
        Grow(HouseMap.RoomAt(to), ref min, ref max);
        min -= Vector2.one * 0.4f;
        max += Vector2.one * 0.4f;

        int nx = Mathf.CeilToInt((max.x - min.x) / Cell) + 1;
        int nz = Mathf.CeilToInt((max.y - min.y) / Cell) + 1;
        int[] parent = new int[nx * nz];   // 0 untouched, -1 blocked, otherwise parent index + 1
        int[] queue = new int[nx * nz];
        int sx = Mathf.Clamp(Mathf.RoundToInt((from.x - min.x) / Cell), 0, nx - 1);
        int sz = Mathf.Clamp(Mathf.RoundToInt((from.z - min.y) / Cell), 0, nz - 1);
        int start = sz * nx + sx;
        parent[start] = start + 1;
        queue[0] = start;
        int head = 0, tail = 1, best = start;
        float bestDist = FlatDistance(from, to);

        while (head < tail)
        {
            int c = queue[head++];
            int cx = c % nx, cz = c / nx;
            float d = FlatDistance(new Vector3(min.x + cx * Cell, from.y, min.y + cz * Cell), to);
            if (d < bestDist)
            {
                best = c;
                bestDist = d;
                if (d <= Cell) break;
            }
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if ((dx == 0 && dz == 0) || x < 0 || z < 0 || x >= nx || z >= nz) continue;
                    int n = z * nx + x;
                    if (parent[n] != 0) continue;
                    if (!Walkable(new Vector3(min.x + x * Cell, from.y, min.y + z * Cell))) { parent[n] = -1; continue; }
                    parent[n] = c + 1;
                    queue[tail++] = n;
                }
        }

        List<Vector3> cells = new List<Vector3>();
        for (int c = best; c != start; c = parent[c] - 1)
            cells.Add(new Vector3(min.x + (c % nx) * Cell, from.y, min.y + (c / nx) * Cell));
        cells.Reverse();
        // The exact target only when the search really got there: never a leg through a wall.
        if (bestDist <= Cell * 1.5f && Walkable(to)) cells.Add(to);

        // Straighten the staircase of cells into as few legs as the capsule allows.
        Vector3 anchor = from;
        int i = 0;
        while (i < cells.Count)
        {
            int far = i;
            for (int k = cells.Count - 1; k > i; k--)
                if (SegmentClear(anchor, cells[k])) { far = k; break; }
            anchor = cells[far];
            into.Add(anchor);
            i = far + 1;
        }
        return bestDist < 1.2f;
    }

    private static void Grow(HouseRoom room, ref Vector2 min, ref Vector2 max)
    {
        if (!HouseMap.TryGet(room, out HouseMap.Room r)) return;
        Vector3 a = HouseMap.ToWorld(r.Min);
        Vector3 b = HouseMap.ToWorld(r.Max);
        min = Vector2.Min(min, new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z)));
        max = Vector2.Max(max, new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
    }

    private bool SegmentClear(Vector3 a, Vector3 b)
    {
        float dist = FlatDistance(a, b);
        int n = Mathf.CeilToInt(dist / 0.15f);
        for (int i = 1; i <= n; i++)
            if (!Walkable(Vector3.Lerp(a, b, i / (float)n))) return false;
        return true;
    }

    // Can the hunter stand here: nothing solid in the capsule (closed unlocked doors excepted) and a floor below.
    private bool Walkable(Vector3 floor)
    {
        int n = Physics.OverlapCapsuleNonAlloc(floor + Vector3.up * (Radius + 0.15f), floor + Vector3.up * (BodyHeight - Radius),
            Radius, _overlap, ~0, QueryTriggerInteraction.Ignore);
        if (n >= _overlap.Length) return false;
        for (int i = 0; i < n; i++)
        {
            Collider c = _overlap[i];
            if (c.transform.IsChildOf(_player)) continue;
            if (_body != null && c.transform.IsChildOf(_body)) continue;
            if (_doorColliders.TryGetValue(c, out Door door) && !door.IsLocked && !door.IsOpen) continue;
            return false;
        }
        return Physics.Raycast(floor + Vector3.up * 0.6f, Vector3.down, 0.75f, ~0, QueryTriggerInteraction.Ignore);
    }

    private bool LineClear(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / dist, _rayHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = _rayHits[i].transform;
            if (t.IsChildOf(_player) || (_body != null && t.IsChildOf(_body))) continue;
            return false;
        }
        return true;
    }

    private bool PlayerSees(Vector3 floor) =>
        InView(floor + Vector3.up * 1.8f) || InView(floor + Vector3.up * 1.1f) || InView(floor + Vector3.up * 0.4f);

    private bool InView(Vector3 point)
    {
        if (_cam == null) return false;
        Vector3 v = _cam.WorldToViewportPoint(point);
        if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return false;
        return LineClear(_cam.transform.position, point);
    }

    // ---------------------------------------------------------------- rooms

    private static bool InGraph(HouseRoom room)
    {
        for (int i = 0; i < GraphRooms.Length; i++)
            if (GraphRooms[i] == room) return true;
        return false;
    }

    // Doorways to pass from one room to another (empty when already there), or null when locked off.
    private List<Link> Route(HouseRoom from, HouseRoom to)
    {
        List<Link> route = new List<Link>();
        if (from == to) return route;
        Dictionary<HouseRoom, Link> came = new Dictionary<HouseRoom, Link> { { from, null } };
        Queue<HouseRoom> open = new Queue<HouseRoom>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            HouseRoom room = open.Dequeue();
            for (int i = 0; i < _links.Length; i++)
            {
                Link l = _links[i];
                if (!l.Open || (l.A != room && l.B != room)) continue;
                HouseRoom other = l.A == room ? l.B : l.A;
                if (came.ContainsKey(other)) continue;
                came[other] = l;
                if (other == to)
                {
                    for (HouseRoom r = to; r != from;)
                    {
                        Link step = came[r];
                        route.Add(step);
                        r = step.A == r ? step.B : step.A;
                    }
                    route.Reverse();
                    return route;
                }
                open.Enqueue(other);
            }
        }
        return null;
    }

    private bool Reachable(HouseRoom from, HouseRoom to) => Route(from, to) != null;

    private HouseRoom Neighbour(HouseRoom of, HouseRoom disliked)
    {
        HouseRoom pick = of;
        float total = 0f;
        for (int i = 0; i < _links.Length; i++)
        {
            Link l = _links[i];
            if (!l.Open || (l.A != of && l.B != of)) continue;
            HouseRoom other = l.A == of ? l.B : l.A;
            float weight = other == disliked ? 0.5f : 1f;
            total += weight;
            if (Random.value * total <= weight) pick = other;
        }
        return pick;
    }

    // Mostly toward where the player was last heard, sometimes wrong, sometimes back the way it came.
    private HouseRoom ChooseRoom(HouseRoom here, HouseRoom previous)
    {
        HouseRoom heard = HouseMap.RoomAt(_lastKnown);
        if (heard != here && InGraph(heard) && Random.value < 0.65f && Reachable(here, heard)) return heard;
        return Neighbour(here, previous);
    }

    private HouseRoom FarthestRoom()
    {
        HouseRoom here = HouseMap.RoomAt(_body.position);
        HouseRoom best = here;
        float bestScore = -1f;
        for (int i = 0; i < GraphRooms.Length; i++)
        {
            HouseRoom room = GraphRooms[i];
            if (!Reachable(here, room)) continue;
            float score = FlatDistance(HouseMap.Centre(room), _player.position) + Random.Range(0f, 3f);
            if (score > bestScore) { bestScore = score; best = room; }
        }
        return best;
    }

    private Vector3 RoomPoint(HouseRoom room)
    {
        Vector2 off = Random.insideUnitCircle * 0.8f;
        Vector3 p = HouseMap.Centre(room) + new Vector3(off.x, 0f, off.y);
        p.y = _body.position.y;
        return p;
    }

    // The way in that is nearest to him. Any other could lead him right across the room, past a hidden player.
    private Vector3 DoorwayInside(HouseRoom room)
    {
        int door = NearestDoorway(room);
        if (door < 0) return RoomPoint(room);
        Link l = _links[door];
        return Floor(HouseMap.ToWorld(l.Plan + l.AtoB * (l.B == room ? 0.35f : -0.35f)), _body.position.y);
    }

    private int NearestDoorway(HouseRoom room)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < _links.Length; i++)
        {
            Link l = _links[i];
            if (!l.Open || (l.A != room && l.B != room)) continue;
            float distance = FlatDistance(HouseMap.ToWorld(l.Plan), _body.position);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = i;
        }
        return best;
    }

    private HideSpot SpotIn(HouseRoom room)
    {
        for (int i = 0; i < _spots.Length; i++)
            if (_spots[i] != null && HouseMap.RoomAt(_spots[i].transform.position + Vector3.up * 0.1f) == room) return _spots[i];
        return null;
    }

    private bool TrySpawnPoint(HouseRoom from, out Vector3 spawn)
    {
        HouseRoom playerRoom = HouseMap.RoomAt(_player.position);
        float floor = HouseMap.FloorY(HouseRoom.Living);

        // The asked-for room first, then every other one in random order, the player's own last.
        List<HouseRoom> order = new List<HouseRoom>(GraphRooms);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        if (order.Remove(playerRoom)) order.Add(playerRoom);
        if (InGraph(from) && order.Remove(from)) order.Insert(0, from);

        for (int i = 0; i < order.Count; i++)
        {
            if (!HouseMap.TryGet(order[i], out HouseMap.Room room) || !Reachable(order[i], playerRoom)) continue;
            int first = Random.Range(0, room.Corners.Length);
            for (int k = 0; k <= room.Corners.Length; k++)
            {
                Vector3 p = k == room.Corners.Length
                    ? HouseMap.Centre(order[i])
                    : HouseMap.ToWorld(room.Corners[(first + k) % room.Corners.Length]);
                p.y = floor;
                if (FlatDistance(p, _player.position) < MinSpawnDistance || !Walkable(p) || PlayerSees(p)) continue;
                spawn = p;
                return true;
            }
        }
        spawn = Vector3.zero;
        return false;
    }

    // ---------------------------------------------------------------- lamps, aftermath & audio occlusion

    private void UpdateHuntLamps()
    {
        if (_lamps == null || _lamps.Length == 0 || Time.timeScale <= 0f) return;
        if (!_present || _catching || _body == null)
        {
            RestoreLamps();
            return;
        }

        Vector3 center = _body.position + Vector3.up * 1.1f;
        float dt = Time.deltaTime;
        bool calm = GameSettings.ReducedFlashing;
        float radiusSqr = LampEffectRadius * LampEffectRadius;

        for (int i = 0; i < _lamps.Length; i++)
        {
            OilLampFlicker lamp = _lamps[i];
            if (lamp == null) { _lampHuntMul[i] = 1f; continue; }
            if (!lamp.gameObject.activeInHierarchy || lamp.IsExtinguished)
            {
                if (_lampHuntMul[i] < 0.9999f)
                {
                    _lampHuntMul[i] = 1f;
                    lamp.SetHuntMultiplier(1f);
                }
                continue;
            }

            Vector3 delta = lamp.transform.position - center;
            float sqr = delta.sqrMagnitude;
            if (sqr < radiusSqr)
            {
                float dist = Mathf.Sqrt(sqr);
                float prox = Mathf.SmoothStep(0f, 1f, 1f - dist / LampEffectRadius);
                float seed = (i + 1) * 17.3f;
                if (IsFrozenHunting)
                {
                    float drift = Mathf.PerlinNoise(seed, Time.time * (calm ? 0.5f : 0.8f));
                    float target = calm
                        ? Mathf.Lerp(1f, 0.72f + 0.08f * drift, prox)
                        : Mathf.Lerp(1f, 0.28f + 0.12f * drift, prox);
                    _lampHuntMul[i] = Mathf.MoveTowards(_lampHuntMul[i], target, dt * (calm ? 0.35f : 0.45f));
                }
                else
                {
                    float target;
                    float rate;
                    if (calm)
                    {
                        float wave = Mathf.PerlinNoise(seed, Time.time * 2.1f);
                        target = Mathf.Lerp(1f, 0.72f + 0.14f * wave, prox);
                        rate = 4.5f;
                    }
                    else
                    {
                        float n1 = Mathf.PerlinNoise(seed, Time.time * 15f);
                        float n2 = Mathf.PerlinNoise(seed + 41.7f, Time.time * 31f);
                        float stutter = n1 * 0.55f + n2 * 0.45f;
                        target = stutter < 0.34f
                            ? Mathf.Lerp(1f, 0.14f, prox)
                            : Mathf.Lerp(1f, 0.55f + 0.45f * stutter, prox);
                        rate = 26f;
                    }
                    _lampHuntMul[i] = Mathf.Lerp(_lampHuntMul[i], target, 1f - Mathf.Exp(-rate * dt));
                }
                lamp.SetHuntMultiplier(_lampHuntMul[i]);
            }
            else if (_lampHuntMul[i] < 0.9999f)
            {
                float recover = IsFrozenHunting ? 0.55f : 2.2f;
                _lampHuntMul[i] = Mathf.MoveTowards(_lampHuntMul[i], 1f, dt * recover);
                lamp.SetHuntMultiplier(_lampHuntMul[i]);
            }
        }
    }

    private void RestoreLamps()
    {
        if (_lamps == null || _lampHuntMul == null) return;
        for (int i = 0; i < _lamps.Length; i++)
        {
            if (_lampHuntMul[i] >= 0.9999f) continue;
            _lampHuntMul[i] = 1f;
            if (_lamps[i] != null) _lamps[i].SetHuntMultiplier(1f);
        }
    }

    private void BeginFirstCatchRecovery()
    {
        _firstCatchRecovering = true;
        _firstCatchElapsed = 0f;
        _firstCatchBloodTriggered = false;
        if (_fpc != null) _fpc.SpeedMultiplier = FirstCatchStartSpeed;

        if (_listener == null && _cam != null) _listener = _cam.GetComponent<AudioListener>();
        if (_muffleFilter == null && _listener != null)
        {
            _muffleFilter = _listener.GetComponent<AudioLowPassFilter>();
            if (_muffleFilter != null)
            {
                _muffleFilterAdded = false;
                _muffleBaseCutoff = _muffleFilter.cutoffFrequency;
                _muffleBaseEnabled = _muffleFilter.enabled;
            }
            else
            {
                _muffleFilter = _listener.gameObject.AddComponent<AudioLowPassFilter>();
                _muffleFilterAdded = true;
                _muffleFilter.lowpassResonanceQ = 1f;
            }
        }
        SetHearingMuffle(FirstCatchMuffleHz);
    }

    private void UpdateFirstCatchRecovery()
    {
        if (!_firstCatchRecovering) return;
        if (MustAbort())
        {
            ClearFirstCatchRecovery();
            return;
        }
        if (Time.timeScale <= 0f) return;

        _firstCatchElapsed += Time.deltaTime;

        float speedT = Mathf.Clamp01(_firstCatchElapsed / FirstCatchSpeedDuration);
        if (_fpc != null)
            _fpc.SpeedMultiplier = Mathf.Lerp(FirstCatchStartSpeed, 1f, Mathf.SmoothStep(0f, 1f, speedT));

        if (_firstCatchElapsed < FirstCatchMuffleDuration)
        {
            float openT = Mathf.Clamp01((_firstCatchElapsed - FirstCatchMuffleHold) / (FirstCatchMuffleDuration - FirstCatchMuffleHold));
            float k = Mathf.SmoothStep(0f, 1f, openT);
            float hz = FirstCatchMuffleHz * Mathf.Pow(ClearCutoffHz / FirstCatchMuffleHz, k);
            SetHearingMuffle(hz);
        }
        else
        {
            ClearHearingMuffle();
        }

        if (!_firstCatchBloodTriggered && _firstCatchElapsed >= FirstCatchBloodDelay)
        {
            if (_bloodCough != null && _bloodCough.TriggerForFirstCatch())
                _firstCatchBloodTriggered = true;
        }

        if (_firstCatchElapsed >= FirstCatchSpeedDuration)
            ClearFirstCatchRecovery();
    }

    private void SetHearingMuffle(float hz)
    {
        if (_muffleFilter == null) return;
        if (!_muffleFilter.enabled) _muffleFilter.enabled = true;
        _muffleFilter.cutoffFrequency = hz;
    }

    private void ClearHearingMuffle()
    {
        if (_muffleFilter == null) return;
        if (_muffleFilterAdded)
        {
            _muffleFilter.cutoffFrequency = ClearCutoffHz;
            _muffleFilter.enabled = false;
        }
        else
        {
            _muffleFilter.cutoffFrequency = _muffleBaseCutoff;
            _muffleFilter.enabled = _muffleBaseEnabled;
        }
    }

    private void ClearFirstCatchRecovery()
    {
        if (!_firstCatchRecovering) return;
        _firstCatchRecovering = false;
        _firstCatchElapsed = 0f;
        _firstCatchBloodTriggered = false;
        if (_fpc != null) _fpc.SpeedMultiplier = 1f;
        ClearHearingMuffle();
    }

    private void CacheWallColliders()
    {
        _wallColliders.Clear();
        GameObject houseRoot = GameObject.Find("HouseRoot");
        Transform root = houseRoot != null ? houseRoot.transform : null;
        AddWallBranch(root != null ? root.Find("Blockout") : GameObject.Find("Blockout")?.transform);
        if (root != null)
        {
            AddWallBranch(root.Find("Annex"));
            AddWallBranch(root.Find("Roof"));
            AddWallBranch(root.Find("Attic"));
        }
    }

    private void AddWallBranch(Transform branch)
    {
        if (branch == null) return;
        Collider[] cols = branch.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            Collider c = cols[i];
            if (c == null || c.isTrigger || _doorColliders.ContainsKey(c)) continue;
            _wallColliders.Add(c);
        }
    }

    private void EnsureSoundSlots()
    {
        if (_soundSlots != null) return;
        _soundSlots = new SoundSlot[HunterSoundSlots];
        for (int i = 0; i < HunterSoundSlots; i++)
        {
            GameObject host = new GameObject("HuntSound_" + i);
            host.transform.SetParent(transform, false);
            AudioSource src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0f;
            src.volume = 1f;
            AudioRouting.Route(src, AudioRouting.Bus.Sfx);
            AudioLowPassFilter filter = host.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = ClearCutoffHz;
            filter.lowpassResonanceQ = 1f;
            _soundSlots[i] = new SoundSlot { Transform = host.transform, Source = src, Filter = filter };
        }
    }

    private void PlayHunter(AudioClip clip, Vector3 where, float volume, float minDistance, float maxDistance)
    {
        if (clip == null) return;
        EnsureSoundSlots();
        if (!_hasHunterSoundPos)
        {
            _lastHunterSoundPos = where;
            _hasHunterSoundPos = true;
            _hunterOccluded = CheckHunterOccluded(where);
            _hunterOcclusion = _hunterOccluded ? 1f : 0f;
            _nextOcclusionCheckAt = Time.time + OcclusionCheckInterval;
            ApplyHunterCutoff();
        }
        else
        {
            _lastHunterSoundPos = where;
        }

        int pick = -1;
        for (int i = 0; i < _soundSlots.Length; i++)
        {
            int idx = (_nextSoundSlot + i) % _soundSlots.Length;
            if (!_soundSlots[idx].Source.isPlaying) { pick = idx; break; }
        }
        if (pick < 0) pick = _nextSoundSlot;
        _nextSoundSlot = (pick + 1) % _soundSlots.Length;

        SoundSlot slot = _soundSlots[pick];
        slot.Transform.position = where;
        slot.Source.minDistance = minDistance;
        slot.Source.maxDistance = maxDistance;
        slot.Filter.cutoffFrequency = OcclusionCutoff(_hunterOcclusion);
        slot.Source.PlayOneShot(SoundVariantBank.Pick(clip), volume);
    }

    private void UpdateHunterOcclusion()
    {
        if (Time.timeScale <= 0f) return;
        if (!IsHunting && !AnyHunterSoundPlaying())
        {
            _hasHunterSoundPos = false;
            return;
        }

        Vector3 sourcePos;
        if (IsHunting && _present && _body != null)
            sourcePos = _body.position + Vector3.up * 1.4f;
        else if (_hasHunterSoundPos)
            sourcePos = _lastHunterSoundPos;
        else
            return;

        if (Time.time >= _nextOcclusionCheckAt)
        {
            _nextOcclusionCheckAt = Time.time + OcclusionCheckInterval;
            _hunterOccluded = CheckHunterOccluded(sourcePos);
        }

        float target = _hunterOccluded ? 1f : 0f;
        float prev = _hunterOcclusion;
        _hunterOcclusion = Mathf.MoveTowards(_hunterOcclusion, target, Time.deltaTime / OcclusionSmoothSeconds);
        if (!Mathf.Approximately(prev, _hunterOcclusion)) ApplyHunterCutoff();
    }

    private bool CheckHunterOccluded(Vector3 sourcePos)
    {
        Vector3 listenerPos = _cam != null ? _cam.transform.position : (_player != null ? _player.position + Vector3.up * 1.55f : sourcePos);
        Vector3 from = new Vector3(sourcePos.x, sourcePos.y < 0.6f ? sourcePos.y + 1f : sourcePos.y, sourcePos.z);
        Vector3 delta = listenerPos - from;
        float dist = delta.magnitude;
        if (dist < 0.25f) return false;

        int n = Physics.RaycastNonAlloc(from, delta / dist, _occlusionHits, dist, ~0, QueryTriggerInteraction.Ignore);
        bool hasWalls = _wallColliders.Count > 0;
        for (int i = 0; i < n; i++)
        {
            Collider col = _occlusionHits[i].collider;
            if (col == null) continue;
            Transform t = col.transform;
            if (_player != null && t.IsChildOf(_player)) continue;
            if (_body != null && t.IsChildOf(_body)) continue;
            if (_doorColliders.TryGetValue(col, out Door door))
            {
                if (!door.IsOpen) return true;
                continue;
            }
            if (hasWalls)
            {
                if (_wallColliders.Contains(col)) return true;
            }
            else
            {
                return true;
            }
        }
        return false;
    }

    private bool AnyHunterSoundPlaying()
    {
        if (_mirrorSound != null && _mirrorSound.isPlaying) return true;
        if (_soundSlots == null) return false;
        for (int i = 0; i < _soundSlots.Length; i++)
            if (_soundSlots[i].Source != null && _soundSlots[i].Source.isPlaying) return true;
        return false;
    }

    private void ApplyHunterCutoff()
    {
        float hz = OcclusionCutoff(_hunterOcclusion);
        if (_mirrorFilter != null) _mirrorFilter.cutoffFrequency = hz;
        if (_soundSlots == null) return;
        for (int i = 0; i < _soundSlots.Length; i++)
            if (_soundSlots[i].Filter != null) _soundSlots[i].Filter.cutoffFrequency = hz;
    }

    private void StopHunterAudio()
    {
        _hasHunterSoundPos = false;
        _hunterOccluded = false;
        _hunterOcclusion = 0f;
        if (_soundSlots == null) return;
        for (int i = 0; i < _soundSlots.Length; i++)
        {
            if (_soundSlots[i].Source != null) _soundSlots[i].Source.Stop();
            if (_soundSlots[i].Filter != null) _soundSlots[i].Filter.cutoffFrequency = ClearCutoffHz;
        }
    }

    private static float OcclusionCutoff(float occlusion01) =>
        ClearCutoffHz * Mathf.Pow(OccludedCutoffHz / ClearCutoffHz, Mathf.Clamp01(occlusion01));

    // ---------------------------------------------------------------- helpers

    private static Vector3 Floor(Vector3 p, float y)
    {
        p.y = y;
        return p;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return Mathf.Sqrt(x * x + z * z);
    }

    private static void Play(AudioClip clip, Vector3 where, float volume, float minDistance, float maxDistance)
    {
        if (clip != null) AudioRouting.PlayOneShotAt(SoundVariantBank.Pick(clip), where, AudioRouting.Bus.Sfx, volume, minDistance, maxDistance);
    }
}
