using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Act 4, forty winters of iron and no breath. Soon after the player first comes down into the cellar the hatch falls
/// shut (a sound only, nothing is ever locked) and something heavy paces the barn floor overhead with its iron. Trying
/// the stones stops it for a moment. The answer to the child stops it dead; when the stones are down come two blows on
/// the hatch, a line of moonlight across the box, and the steps leave by the yard door. Later, before the first memory,
/// <see cref="Flashback1985Director"/> runs <see cref="LeadIn"/>: the child breathes behind the player, and the hand
/// mirror shows what stands behind the child. Once a night each (setpiece_cellar, setpiece_breath). When a part is
/// skipped or something is missing from the scene, the normal course carries the act. Nothing here can hurt.
/// </summary>
public class CellarSetPiece : MonoBehaviour
{
    private const string PlayedFlag = "setpiece_cellar";
    private const string BreathFlag = "setpiece_breath";
    private const string OpenedFlag = "cellar_opened";
    private const string MemoryFlag = "first_memory_seen";
    private const string FearId = "setpiece_cellar";
    private const float StoneReach = 2.6f;
    private const float FloorPlanY = 0.08f;       // on the barn boards
    private const float CeilingPlanY = -0.27f;    // just under them
    private const float SweepReach = 1.4f;
    private const int AwaySteps = 8;
    private const float ChildHead = 0.95f;
    private const float MonsterBow = 14f;

    // Plan metres.
    private static readonly Vector3 Hatch = new Vector3(11.05f, FloorPlanY, -2.2f);
    private static readonly Vector3[] AwayRoute =
    {
        Hatch, new Vector3(9f, FloorPlanY, -0.8f), new Vector3(6f, FloorPlanY, 1.5f),
        new Vector3(3f, FloorPlanY, 4.5f), new Vector3(0.35f, FloorPlanY, 6f)
    };
    private static readonly Vector2 PaceMin = new Vector2(6.5f, -4.5f);
    private static readonly Vector2 PaceMax = new Vector2(11.5f, -0.5f);
    // Behind the player as the hand mirror sees it (world metres): distance, then sideways.
    private static readonly float[] BehindDistances = { 1.5f, 1.8f, 1.25f, 1.05f, 0.8f };
    private static readonly float[] BehindOffsets = { 0.3f, -0.3f, 0.12f, -0.12f, 0.55f, -0.55f };
    private static readonly float[] MonsterDistances = { 1f, 0.75f, 0.55f };

    private enum Stage { Idle, Pacing, Leaving, Aftermath, Done }

    [Header("Scene (found in the scene when left empty)")]
    [SerializeField] private CellarChild _cellarChild;
    [SerializeField] private Transform _lockbox;

    [Header("Overhead")]
    [SerializeField] private float _hatchDelay = 6f;
    [SerializeField, Tooltip("A player who never answers is left alone after this long in the cellar.")]
    private float _pacingLimit = 150f;
    [SerializeField] private float _moonIntensity = 30f;

    [Header("Lead-in to the first memory")]
    [SerializeField, Tooltip("The memory begins by itself after this long.")] private float _leadInSeconds = 10f;
    [SerializeField] private float _mirrorHoldSeconds = 2.5f;
    [SerializeField, Tooltip("Faint cold light on the figures, drawn by the hand mirror only. 0 disables it.")]
    private float _rimIntensity = 0.9f;

    [Header("Audio (names follow the files)")]
    [SerializeField] private AudioClip _doorSlam;
    [SerializeField] private AudioClip _heavyThudAbove;
    [SerializeField] private AudioClip _atticCombDrag;
    [SerializeField] private AudioClip _woodKnockInside;
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _childHum;
    [SerializeField] private AudioClip _monsterBreathClose;

    /// <summary>The lead-in ran to its dark: the memory begins out of it.</summary>
    public bool LeadInReachedDark { get; private set; }

    /// <summary>The torch was on when the lead-in killed it.</summary>
    public bool LeadInCutTorch { get; private set; }

    private Transform _player;
    private Camera _cam;
    private PlayerInputReader _input;
    private Flashlight _flashlight;
    private HandsRig _hands;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private EncounterDirector _encounters;
    private HuntDirector _hunt;
    private EncounterActors _actors;
    private readonly EncounterContext _ctx = new EncounterContext();
    private OilLampFlicker[] _lamps;
    private float _lampLevel = 1f;

    private bool _holding;
    private bool _heldEncounters;
    private bool _heldHunt;

    private Stage _stage = Stage.Idle;
    private Coroutine _run;
    private float _nextPoll;
    private bool _below;
    private float _played;          // seconds in the cellar with the player in control
    private bool _slammed;
    private bool _fell;
    private Vector2 _paceCentre;
    private float _sweep;
    private float _sweepDirection = -1f;
    private float _quietUntil;
    private float _nextStepAt;
    private float _nextDragAt;
    private float _ironAt;
    private float _stonesAgainAt;

    private AudioSource _walker;
    private AudioSource _iron;
    private ParticleSystem _dust;
    private Material _dustMaterial;
    private int _dustLeft;
    private float _dustOwed;
    private Light _moon;
    private Texture2D _cookie;

    private bool _leading;

    /// <summary>The breath in the cellar plays, just before the first memory.</summary>
    public static bool IsLeadingIn { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => IsLeadingIn = false;
    private bool _torchDimmed;
    private Transform _child;
    private ChildPresence _childPose;
    private float _childSide = 1f;
    private ChildBreath _breath;
    private AudioSource _breathSource;
    private AudioSource _humSource;
    private AudioSource _wind;
    private bool _monsterShown;
    private Transform[] _layered;
    private int[] _layers;
    private Renderer[] _shadowed;
    private ShadowCastingMode[] _shadowModes;
    private Light _rim;
    private Camera _mirrorCam;
    private bool _renderHooked;

    private bool InControl => _input == null || _input.GameplayEnabled;

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _cam = Camera.main;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _flashlight = FindAnyObjectByType<Flashlight>();
        _hands = FindAnyObjectByType<HandsRig>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _ambient = FindAnyObjectByType<AmbientAudio>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _encounters = FindAnyObjectByType<EncounterDirector>();
        _hunt = FindAnyObjectByType<HuntDirector>();
        _actors = FindAnyObjectByType<EncounterActors>();
        if (_cellarChild == null) _cellarChild = FindAnyObjectByType<CellarChild>(FindObjectsInactive.Include);
        if (_lockbox == null && _cellarChild != null) _lockbox = _cellarChild.Lockbox;

        _ctx.Player = _player;
        _ctx.Cam = _cam;
        _ctx.Input = _input;
        _ctx.Flashlight = _flashlight;
        _ctx.Actors = _actors;

        OilLampFlicker[] all = FindObjectsByType<OilLampFlicker>(FindObjectsInactive.Include);
        int count = 0;
        for (int i = 0; i < all.Length; i++)
            if (HouseMap.RoomAt(all[i].transform.position) == HouseRoom.Cellar) all[count++] = all[i];
        _lamps = new OilLampFlicker[count];
        System.Array.Copy(all, _lamps, count);

        if (_input != null) _input.InteractPressed += OnInteract;

        // Continue after the answer: the moonlight is still there.
        if (GameFlags.Has(PlayedFlag) && GameFlags.Has(CellarChild.TalkedFlag) && !GameFlags.Has(MemoryFlag)) SetMoon(1f);
    }

    private void OnEnable()
    {
        CellarChild.Answered += OnAnswered;
        CellarChild.StonesFell += OnStonesFell;
    }

    private void OnDisable()
    {
        CellarChild.Answered -= OnAnswered;
        CellarChild.StonesFell -= OnStonesFell;
        EndLeadIn();
        Finish(false);
    }

    private void OnDestroy()
    {
        if (_input != null) _input.InteractPressed -= OnInteract;
        HookRendering(false);
        _breath?.Dispose();
        if (_cookie != null) Destroy(_cookie);
        if (_dustMaterial != null) Destroy(_dustMaterial);
    }

    private void Update()
    {
        TickDust();
        if (_holding) KeepDirectorsHeld();
        if (_leading) return;   // the lead-in drives itself

        if (_stage == Stage.Idle) PollStart();
        else if (_stage != Stage.Done)
        {
            if (MustAbort()) Finish(true);
            else if (_stage == Stage.Pacing) TickPacing();
        }
    }

    // ------------------------------------------------------------------ 1. overhead

    private bool CanStage() =>
        NightEvents.IsRunning && _player != null && _cam != null && _cellarChild != null && _lockbox != null && !MustAbort();

    private void PollStart()
    {
        if (Time.time < _nextPoll) return;
        _nextPoll = Time.time + 0.25f;
        if (GameFlags.Has(PlayedFlag) || GameFlags.Has(CellarChild.TalkedFlag) || !GameFlags.Has(OpenedFlag)) return;
        if (!CanStage() || !InControl || HuntDirector.IsHunting) return;
        if (HouseMap.RoomAt(_player.position) == HouseRoom.Cellar) Begin();
    }

    private void Begin()
    {
        _stage = Stage.Pacing;
        _played = 0f;
        _slammed = false;
        _below = true;
        GameFlags.Set(PlayedFlag);
        EnsureOverheadSources();
        Hold(true);
        PlaytestLog.Write("setpiece_start", NightEvents.CurrentAct, NightEvents.NightSeconds, "cellar");
    }

    private void TickPacing()
    {
        // Climbed out: nobody is up there.
        bool below = HouseMap.RoomAt(_player.position) == HouseRoom.Cellar && !HuntDirector.IsHunting;
        if (below != _below)
        {
            _below = below;
            if (!below) Silence();
            Hold(below);
        }
        if (!below) return;

        if (InControl) _played += Time.deltaTime;
        if (_ironAt > 0f && Time.time >= _ironAt)
        {
            _ironAt = 0f;
            Iron(HouseMap.ToPlan(_lockbox.position), 1f);
        }
        if (!_slammed)
        {
            if (_played >= _hatchDelay && InControl) Slam();
            return;
        }
        if (_played >= _pacingLimit)
        {
            _stage = Stage.Leaving;
            _run = StartCoroutine(LeaveOverhead());
            return;
        }
        if (Time.time >= _quietUntil) Pace(Time.deltaTime);
    }

    private void Slam()
    {
        _slammed = true;
        _walker.transform.position = HouseMap.ToWorld(Hatch);
        Play(_walker, _doorSlam, 1f);
        Play(_walker, Thud(), 1f);
        Trickle(Hatch, 34);
        if (_tension != null) _tension.AddFright(0.3f);

        _paceCentre = new Vector2(Hatch.x, Hatch.z);
        _sweep = 0f;
        _sweepDirection = -1f;
        _quietUntil = Time.time + 2.4f;
        _nextStepAt = _quietUntil;
        _nextDragAt = _quietUntil + 4f;
    }

    // Back and forth, drifting after wherever the player stands below.
    private void Pace(float dt)
    {
        Vector3 feet = HouseMap.ToPlan(_player.position);
        _paceCentre = Vector2.MoveTowards(_paceCentre, new Vector2(feet.x, feet.z), 0.45f * dt);
        _sweep += _sweepDirection * 0.55f * dt;
        if (_sweep * _sweepDirection >= SweepReach)
        {
            _sweepDirection = -_sweepDirection;
            _nextStepAt = Mathf.Max(_nextStepAt, Time.time + 1.9f);   // it takes its time turning round
        }

        Vector3 at = new Vector3(Mathf.Clamp(_paceCentre.x + _sweep, PaceMin.x, PaceMax.x), FloorPlanY,
            Mathf.Clamp(_paceCentre.y + _sweep * 0.4f, PaceMin.y, PaceMax.y));
        if (Time.time >= _nextStepAt)
        {
            _nextStepAt = Time.time + Random.Range(1.05f, 1.4f);
            Step(at, 0.8f);
        }
        if (Time.time >= _nextDragAt)
        {
            _nextDragAt = Time.time + Random.Range(11f, 15f);
            Iron(at, 0.75f);
        }
    }

    private IEnumerator LeaveOverhead()
    {
        yield return GoAway();
        _run = null;
        Hold(false);   // the stage stays: the answer still gets its two blows and the moon
    }

    // ------------------------------------------------------------------ 3. the stones

    private void OnInteract()
    {
        if (_stage != Stage.Pacing || !_below || !InControl || Time.time < _stonesAgainAt) return;
        Transform eye = _cam.transform;
        if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, StoneReach, ~0, QueryTriggerInteraction.Ignore)
            || !_cellarChild.Buries(hit.transform)) return;

        _stonesAgainAt = Time.time + 7f;
        Silence();
        _quietUntil = Time.time + 3.8f;
        _nextStepAt = _quietUntil;
        _nextDragAt = Time.time + 12f;
        _ironAt = Time.time + 0.9f;   // right over the box
    }

    // ------------------------------------------------------------------ 4. the answer

    private void OnAnswered()
    {
        if (!isActiveAndEnabled || _stage == Stage.Aftermath || _stage == Stage.Done) return;
        if (_stage == Stage.Idle)
        {
            if (GameFlags.Has(PlayedFlag) || !CanStage()) return;
            Begin();
        }
        if (_run != null) StopCoroutine(_run);
        Silence();   // everything above stops dead
        _stage = Stage.Aftermath;
        _fell = false;
        Hold(true);
        _run = StartCoroutine(Aftermath());
    }

    private void OnStonesFell() => _fell = true;

    private IEnumerator Aftermath()
    {
        // The child waits for a player who has run upstairs, so only the time down here counts.
        float waited = 0f;
        while (!_fell && waited < 30f)
        {
            if (_player != null && HouseMap.RoomAt(_player.position) == HouseRoom.Cellar) waited += Time.deltaTime;
            yield return null;
        }

        yield return Pause(0.8f);
        Blow(0.85f);
        yield return Pause(1.2f);
        Blow(1f);
        yield return Pause(0.6f);
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            SetMoon(t / 1.6f);
            yield return null;
        }
        SetMoon(1f);
        yield return Pause(1.4f);
        yield return GoAway();
        _run = null;
        Finish(true);
    }

    private void Blow(float volume)
    {
        _walker.transform.position = HouseMap.ToWorld(Hatch);
        Play(_walker, Thud(), volume);
        Play(_walker, _woodKnockInside, volume);
        Trickle(Hatch, 24);
        if (_tension != null) _tension.AddFright(0.2f);
    }

    // Over the corridor and out by the yard door, fading.
    private IEnumerator GoAway()
    {
        for (int i = 1; i <= AwaySteps; i++)
        {
            float k = i / (float)AwaySteps;
            float along = k * (AwayRoute.Length - 1);
            int leg = Mathf.Min((int)along, AwayRoute.Length - 2);
            Step(Vector3.Lerp(AwayRoute[leg], AwayRoute[leg + 1], along - leg), Mathf.Lerp(0.85f, 0.35f, k));
            yield return Pause(0.85f);
        }
        AudioRouting.PlayOneShotAt(SoundVariantBank.Pick(_doorSlam), HouseMap.ToWorld(AwayRoute[AwayRoute.Length - 1]),
            AudioRouting.Bus.Sfx, 0.45f, 2f, 30f);
    }

    private void Finish(bool keepMoon)
    {
        if (_stage == Stage.Idle || _stage == Stage.Done) return;
        if (_run != null) StopCoroutine(_run);
        _run = null;
        bool answered = _stage == Stage.Aftermath;
        _stage = Stage.Done;
        Silence();
        if (answered && keepMoon) SetMoon(1f);
        Hold(false);
    }

    // ------------------------------------------------------------------ 5. before the first memory

    /// <summary>The mirror lead-in can play where the player stands now.</summary>
    public bool CanLeadIn() =>
        isActiveAndEnabled && !_leading && !GameFlags.Has(BreathFlag) && HandMirror.Instance != null && HandMirror.Owned
        && _player != null && _cam != null && _input != null && _actors != null && _actors.Has(EncounterActorId.Child)
        && _actors.Has(EncounterActorId.Karakoncolos) && LayerMask.NameToLayer(HandMirror.LayerName) >= 0
        && !LeadInBroken();

    private bool LeadInBroken() =>
        !NightEvents.IsRunning || !InControl || HideSpot.IsPlayerHidden
        || HouseMap.RoomAt(_player.position) != HouseRoom.Cellar
        || (_doorVoice != null && _doorVoice.EncounterActive)
        || (_phone != null && _phone.State == PhoneState.Talking);

    /// <summary>
    /// Ends in the dark (<see cref="LeadInReachedDark"/>) or, when the player reads, hides or climbs out, without it.
    /// After the dark the caller calls <see cref="EndLeadIn"/> once the screen is black.
    /// </summary>
    public IEnumerator LeadIn()
    {
        LeadInReachedDark = false;
        LeadInCutTorch = false;
        if (!CanLeadIn()) yield break;

        GameFlags.Set(BreathFlag);
        Finish(true);
        _leading = true;
        IsLeadingIn = true;
        Hold(true);
        SetMoon(1f);
        EnsureOverheadSources();
        EnsureLeadInParts();
        PlaytestLog.Write("setpiece_start", NightEvents.CurrentAct, NightEvents.NightSeconds, "breath");

        HandMirror mirror = HandMirror.Instance;
        float time = 0f, raised = 0f;
        bool wasHeld = false, turned = false, reflected = false, hummed = false;
        while (time < _leadInSeconds || (wasHeld && time < _leadInSeconds + 2f))
        {
            if (Time.timeScale <= 0f) { yield return null; continue; }
            if (!_leading) yield break;
            if (LeadInBroken()) { EndLeadIn(); yield break; }
            float dt = Time.deltaTime;
            time += dt;
            DimLamps(time / 1.6f);

            if (_child == null)
            {
                if (time > 0.8f) PlaceChild();
            }
            else
            {
                Breathe(dt);
                if (!hummed && time > 2.6f)
                {
                    hummed = true;
                    _humSource.transform.position = _breath.Mouth;
                    Play(_humSource, _childHum, 0.25f);
                }
                if (SeesChild()) { turned = true; break; }

                bool held = _input.MirrorHeld;
                if (held && !wasHeld) ComposeReflection();
                wasHeld = held;
                if (mirror.IsRaised)
                {
                    raised += dt;
                    // Looking too high or low to catch it: the glass still gets a moment.
                    if (mirror.Shows(_child.position + Vector3.up * ChildHead, _child) || raised > 2.5f)
                    {
                        reflected = true;
                        break;
                    }
                }
                else
                {
                    raised = 0f;
                    if (!held) KeepChildBehind();
                }
            }
            yield return null;
        }

        float linger = 0f;
        if (reflected)
        {
            linger = _mirrorHoldSeconds;
            if (!_monsterShown) ComposeReflection();
            if (_childPose != null) _childPose.LookUp = 22f;
            if (_child != null)
            {
                _iron.transform.position = _child.position - _ctx.LookFlat * 0.8f + Vector3.up * 1.9f;
                Play(_iron, _monsterBreathClose, 0.55f);
            }
            if (_hands != null) _hands.SetFearSource(FearId, GameSettings.ReducedMotion ? 0.2f : 0.55f);
            if (_tension != null) _tension.AddFright(0.4f);
        }
        else if (turned)
        {
            linger = 0.9f;
            HideMonster();   // turning round finds only the child
        }

        for (float t = 0f; t < linger;)
        {
            if (Time.timeScale > 0f)
            {
                if (!_leading) yield break;
                if (LeadInBroken()) { EndLeadIn(); yield break; }
                t += Time.deltaTime;
                DimLamps(1f);
                if (_child != null) Breathe(Time.deltaTime);
            }
            yield return null;
        }

        // The torch dies, the sound falls away to wind.
        if (GameSettings.ReducedFlashing && _flashlight != null)
        {
            _torchDimmed = true;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                if (!_leading) yield break;
                _flashlight.Dim = 1f - t / 0.8f;
                yield return null;
            }
        }
        if (!_leading) yield break;
        if (_flashlight != null)
        {
            LeadInCutTorch = _flashlight.IsOn;
            _flashlight.Suppress(5f);
            _flashlight.Dim = 1f;
            _torchDimmed = false;
        }
        ClearFigures();
        StopLeadInSounds();
        if (_ambient != null) _ambient.DuckForScare(8f);
        _wind.Play();
        for (float t = 0f; t < 1.7f; t += Time.deltaTime)
        {
            if (!_leading) yield break;
            if (!NightEvents.IsRunning) { EndLeadIn(); yield break; }
            _wind.volume = 0.4f * Mathf.Clamp01(t / 1.2f) * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
            yield return null;
        }
        LeadInReachedDark = true;
    }

    /// <summary>Puts figures, lamps and directors back. Safe to call at any time.</summary>
    public void EndLeadIn()
    {
        if (!_leading) return;
        _leading = false;
        IsLeadingIn = false;
        ClearFigures();
        StopLeadInSounds();
        if (_wind != null) _wind.Stop();
        DimLamps(0f);
        if (_torchDimmed && _flashlight != null) _flashlight.Dim = 1f;
        _torchDimmed = false;
        if (_hands != null) _hands.SetFearSource(FearId, 0f);
        if (!LeadInReachedDark && LeadInCutTorch) _ctx.RestoreFlashlight();
        Hold(false);
    }

    // A free floor point behind the player's back, never one that is on screen.
    private void PlaceChild()
    {
        Vector3 back = -_ctx.LookFlat;
        Vector3 side = Vector3.Cross(Vector3.up, back);
        for (int d = 0; d < BehindDistances.Length; d++)
        {
            for (int o = 0; o < BehindOffsets.Length; o++)
            {
                Vector3 p = _player.position + back * BehindDistances[d] + side * BehindOffsets[o];
                if (!Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.1f, ~0,
                        QueryTriggerInteraction.Ignore)) continue;
                if (ground.normal.y < 0.9f || Mathf.Abs(ground.point.y - _player.position.y) > 0.45f) continue;
                p.y = ground.point.y;
                Vector3 head = p + Vector3.up * ChildHead;
                if (!_ctx.Fits(p, 0.2f, 1.15f) || !_ctx.Clear(_ctx.Eye, head) || _ctx.CanSee(head)) continue;

                bool first = _child == null;
                _child = _actors.Show(EncounterActorId.Child, p, _player.position - p);
                if (_child == null) return;
                _childSide = Mathf.Sign(BehindOffsets[o]);
                if (!first) return;
                _actors.SetAnimationSpeed(EncounterActorId.Child, GameSettings.ReducedMotion ? 0f : 0.35f);
                _childPose = _child.GetComponentInChildren<ChildPresence>(true);
                return;
            }
        }
    }

    private void KeepChildBehind()
    {
        float x = _player.position.x - _child.position.x, z = _player.position.z - _child.position.z;
        float sqr = x * x + z * z;
        if (sqr > 2.7f * 2.7f || sqr < 0.65f * 0.65f) PlaceChild();
    }

    private bool SeesChild() =>
        _ctx.CanSee(_child.position + Vector3.up * ChildHead, 0.06f) || _ctx.CanSee(_child.position + Vector3.up * 0.55f, 0.06f);

    private void Breathe(float dt)
    {
        if (!_breath.Tick(_child, dt)) return;
        _breathSource.transform.position = _breath.Mouth;
        Play(_breathSource, _breathShiverOld, 0.35f);
    }

    // The child squarely behind the shoulder, and behind the child, bent under the ceiling, the one with the iron.
    private void ComposeReflection()
    {
        PlaceChild();
        if (_child == null) return;
        HandMirror.Instance.Level = 1f;   // the mitten lay in a box on the floor: they are still looking down
        Vector3 back = -_ctx.LookFlat;
        Vector3 side = Vector3.Cross(Vector3.up, back);

        Vector3 at = _child.position + back * 0.4f;
        for (int i = 0; i < MonsterDistances.Length; i++)
        {
            Vector3 p = _child.position + back * MonsterDistances[i] - side * (_childSide * 0.25f);
            if (!_ctx.Clear(_ctx.Eye, p + Vector3.up * 1.7f) || !_ctx.Fits(p, 0.25f, 1.9f)) continue;
            at = p;
            break;
        }

        // Onto the mirrors' layer before it is switched on, so the eye never catches it.
        if (!_monsterShown) MoveToMirrorLayer(_actors.Get(EncounterActorId.Karakoncolos));
        Transform monster = _actors.Show(EncounterActorId.Karakoncolos, at, -back);
        if (monster == null)
        {
            RestoreLayers();
            return;
        }
        _monsterShown = true;
        monster.rotation = Quaternion.AngleAxis(MonsterBow, monster.right) * monster.rotation;
        _actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 0.15f);

        if (_mirrorCam == null)
        {
            Transform cam = HandMirror.Instance.transform.Find("HandMirrorCamera");
            if (cam != null) _mirrorCam = cam.GetComponent<Camera>();
        }
        if (_mirrorCam == null || _rimIntensity <= 0f) return;
        _rim.intensity = _rimIntensity;
        _rim.transform.position = _child.position - back * 0.45f - side * (_childSide * 0.45f) + Vector3.up * 1.5f;
        HookRendering(true);
    }

    private void ClearFigures()
    {
        if (HandMirror.Instance != null) HandMirror.Instance.Level = 0f;
        if (_child != null && _actors != null)
        {
            _actors.SetAnimationSpeed(EncounterActorId.Child, 1f);
            _actors.Hide(EncounterActorId.Child);
        }
        _child = null;
        _childPose = null;
        _breath?.Clear();
        HideMonster();
    }

    private void HideMonster()
    {
        if (_monsterShown && _actors != null && !HuntDirector.IsHunting)
        {
            _actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 1f);
            _actors.Hide(EncounterActorId.Karakoncolos);
        }
        _monsterShown = false;
        RestoreLayers();
        HookRendering(false);
    }

    private void MoveToMirrorLayer(GameObject root)
    {
        RestoreLayers();
        int layer = LayerMask.NameToLayer(HandMirror.LayerName);
        _layered = root.GetComponentsInChildren<Transform>(true);
        _layers = new int[_layered.Length];
        for (int i = 0; i < _layered.Length; i++)
        {
            _layers[i] = _layered[i].gameObject.layer;
            _layered[i].gameObject.layer = layer;
        }
        _shadowed = root.GetComponentsInChildren<Renderer>(true);
        _shadowModes = new ShadowCastingMode[_shadowed.Length];
        for (int i = 0; i < _shadowed.Length; i++)
        {
            _shadowModes[i] = _shadowed[i].shadowCastingMode;
            _shadowed[i].shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void RestoreLayers()
    {
        if (_layered != null)
            for (int i = 0; i < _layered.Length; i++)
                if (_layered[i] != null) _layered[i].gameObject.layer = _layers[i];
        if (_shadowed != null)
            for (int i = 0; i < _shadowed.Length; i++)
                if (_shadowed[i] != null) _shadowed[i].shadowCastingMode = _shadowModes[i];
        _layered = null;
        _shadowed = null;
    }

    private void HookRendering(bool on)
    {
        if (on == _renderHooked) return;
        _renderHooked = on;
        if (on)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }
        else
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            if (_rim != null) _rim.enabled = false;
        }
    }

    // The rim light exists only while the hand mirror renders, so nothing glows in the cellar itself.
    private void OnBeginCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering == _mirrorCam && _rim != null) _rim.enabled = true;
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering == _mirrorCam && _rim != null) _rim.enabled = false;
    }

    private void EnsureLeadInParts()
    {
        if (_breath == null) _breath = new ChildBreath(transform);
        if (_breathSource == null)
        {
            _breathSource = MakeSource("CellarChildBreathing", 0f);
            _breathSource.pitch = 1.3f;   // small lungs
        }
        if (_humSource == null) _humSource = MakeSource("CellarChildHum", 0f);
        if (_wind == null)
        {
            _wind = MakeSource("CellarLeadInWind", 0f);
            _wind.spatialBlend = 0f;
            _wind.loop = true;
            _wind.clip = ProceduralAudio.Wind();
            AudioRouting.Route(_wind, AudioRouting.Bus.Ambience);
            _wind.volume = 0f;   // faded in by hand
        }
        if (_rim == null)
        {
            GameObject host = new GameObject("CellarMirrorRim");
            host.transform.SetParent(transform, false);
            _rim = host.AddComponent<Light>();
            _rim.type = LightType.Point;
            _rim.range = 3.5f;
            _rim.color = new Color(0.55f, 0.68f, 1f);
            _rim.shadows = LightShadows.None;
            _rim.enabled = false;
        }
    }

    private void StopLeadInSounds()
    {
        if (_breathSource != null) _breathSource.Stop();
        if (_humSource != null) _humSource.Stop();
        if (_iron != null) _iron.Stop();
    }

    // k: 0 = as they were, 1 = all but out.
    private void DimLamps(float k)
    {
        float level = Mathf.Lerp(1f, 0.02f, Mathf.Clamp01(k));
        if (_lamps == null || Mathf.Approximately(level, _lampLevel)) return;
        _lampLevel = level;
        for (int i = 0; i < _lamps.Length; i++)
            if (_lamps[i] != null) _lamps[i].SetScareMultiplier(level);
    }

    // ------------------------------------------------------------------ sounds, dust, moonlight

    private void EnsureOverheadSources()
    {
        if (_walker == null) _walker = MakeSource("CellarOverheadSteps", 1800f);   // through the boards
        if (_iron == null) _iron = MakeSource("CellarOverheadIron", 3600f);
    }

    private AudioSource MakeSource(string sourceName, float cutoff)
    {
        GameObject host = new GameObject(sourceName);
        host.transform.SetParent(transform, false);
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 30f;
        if (cutoff > 0f) host.AddComponent<AudioLowPassFilter>().cutoffFrequency = cutoff;
        AudioRouting.Route(source, AudioRouting.Bus.Sfx);
        return source;
    }

    private AudioClip Thud()
    {
        AudioClip clip = SoundVariantBank.Pick(_heavyThudAbove);
        return clip != null ? clip : ProceduralAudio.Thump();
    }

    private static void Play(AudioSource source, AudioClip clip, float volume)
    {
        clip = SoundVariantBank.Pick(clip);
        if (source != null && clip != null) source.PlayOneShot(clip, volume);
    }

    private void Step(Vector3 plan, float volume)
    {
        _walker.transform.position = HouseMap.ToWorld(plan);
        Play(_walker, Thud(), volume);
        Trickle(plan, 9);
    }

    private void Iron(Vector3 plan, float volume)
    {
        plan.y = FloorPlanY;
        _iron.transform.position = HouseMap.ToWorld(plan);
        Play(_iron, _atticCombDrag, volume);
        Trickle(plan, 16);
    }

    private void Silence()
    {
        if (_walker != null) _walker.Stop();
        if (_iron != null) _iron.Stop();
        _ironAt = 0f;
        _dustLeft = 0;
    }

    // Dust runs from between the boards under whatever walks on them.
    private void Trickle(Vector3 plan, int count)
    {
        if (plan.x < 6f || plan.x > 12f || plan.z < -5f || plan.z > 0f) return;   // not over the cellar
        if (_dust == null && !BuildDust()) return;
        _dust.transform.position = HouseMap.ToWorld(new Vector3(plan.x, CeilingPlanY, plan.z));
        _dustLeft = count;
    }

    private void TickDust()
    {
        if (_dustLeft <= 0 || _dust == null) return;
        _dustOwed += 22f * Time.deltaTime;
        int count = Mathf.Min((int)_dustOwed, _dustLeft);
        if (count <= 0) return;
        _dustOwed -= count;
        _dustLeft -= count;
        _dust.Emit(count);
    }

    private bool BuildDust()
    {
        _dustMaterial = RuntimeParticleMaterial.CreateSoftAlpha(new Color(0.25f, 0.22f, 0.18f, 0.55f));
        if (_dustMaterial == null) return false;

        GameObject go = new GameObject("CellarCeilingDust");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // the cone opens downwards
        _dust = go.AddComponent<ParticleSystem>();
        _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = _dust.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.055f);
        main.gravityModifier = 0.12f;
        main.maxParticles = 160;

        ParticleSystem.EmissionModule emission = _dust.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = _dust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.06f;

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule fade = _dust.colorOverLifetime;
        fade.enabled = true;
        fade.color = gradient;

        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _dustMaterial;
        _dust.Play();
        return true;
    }

    private void SetMoon(float level)
    {
        if (_moon == null && !BuildMoon()) return;
        _moon.intensity = _moonIntensity * level;
        _moon.enabled = level > 0f;
    }

    // A narrow bar of cold light from the hatch side, lying across the box. No shadows.
    private bool BuildMoon()
    {
        if (_lockbox == null) return false;
        Vector3 box = _lockbox.position;
        Vector3 toHatch = HouseMap.ToWorld(Hatch) - box;
        toHatch.y = 0f;
        Vector3 from = box + toHatch.normalized * 1.1f;
        from.y = HouseMap.CeilingY(HouseRoom.Cellar) - 0.06f;

        GameObject host = new GameObject("CellarMoonlight");
        host.transform.SetParent(transform, false);
        host.transform.SetPositionAndRotation(from, Quaternion.LookRotation(box - from));
        _moon = host.AddComponent<Light>();
        _moon.type = LightType.Spot;
        _moon.spotAngle = 44f;
        _moon.innerSpotAngle = 30f;
        _moon.range = 6f;
        _moon.color = new Color(0.55f, 0.68f, 1f);
        _moon.shadows = LightShadows.None;
        _cookie = Crack();
        _moon.cookie = _cookie;
        return true;
    }

    private static Texture2D Crack()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "CellarMoonCrack",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float line = (y - (size - 1) * 0.5f) / 3.5f;
            for (int x = 0; x < size; x++)
            {
                float edge = Mathf.Clamp01(Mathf.Min(x, size - 1 - x, y, size - 1 - y) / 10f);
                byte v = (byte)(255f * edge * (0.05f + 0.95f * Mathf.Exp(-line * line)));
                pixels[y * size + x] = new Color32(v, v, v, v);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // ------------------------------------------------------------------ directors

    private void Hold(bool on)
    {
        _holding = on;
        if (on) KeepDirectorsHeld();
        else ReleaseDirectors();
    }

    // Asserted every frame: another set piece may switch a director back on while this one still holds it.
    // Only what was switched off here is switched on again.
    private void KeepDirectorsHeld()
    {
        if (_encounters != null && _encounters.enabled)
        {
            _encounters.enabled = false;   // also cuts short an encounter that is running
            _heldEncounters = true;
        }
        if (_hunt != null && _hunt.enabled)
        {
            _hunt.enabled = false;
            _heldHunt = true;
        }
    }

    private void ReleaseDirectors()
    {
        if (_heldEncounters && _encounters != null) _encounters.enabled = true;
        if (_heldHunt && _hunt != null) _hunt.enabled = true;
        _heldEncounters = false;
        _heldHunt = false;
    }

    private bool MustAbort() =>
        _player == null || !NightEvents.IsRunning || Flashback1985Director.IsRunning
        || (_input != null && (_input.HasLock("ending") || _input.HasLock("door_death") || _input.HasLock("interrogation")
            || _input.HasLock("flashback_leadin") || _input.HasLock("intro_cinematic")));

    private static IEnumerator Pause(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }
}
