using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Act 2, the walk to the well and back. On the way a child hums at the empty grave and is gone under the torch.
/// When the key has been taken the yard door falls shut, the kitchen light dies and the tall thing walks out from
/// behind the woodpile. The door sticks for a moment, wet child's prints lead from it to the dead stove, and there the
/// child crouches with its hands held out to the cold iron until the player disturbs it. Nothing here can hurt.
/// Plays once a night (setpiece_well). When the piece is skipped or cut short, NightManager's normal course runs.
/// </summary>
[DefaultExecutionOrder(100)]   // the child's pose is layered over ChildPresence's LateUpdate
public class WellSetPiece : MonoBehaviour
{
    private const string PlayedFlag = "setpiece_well";
    private const string GravePlayedFlag = "setpiece_well_grave";
    private const string TrailFlag = "read_well_key";
    private const string KeyFlag = "picked_Pickup_GrandfatherKey";
    private const float PrintWidth = 0.12f, PrintLength = 0.24f, PrintStance = 0.068f, PrintStride = 0.36f;
    private const float FloorLift = 0.009f, DrySeconds = 25f;

    // Plan metres: from the yard door, through the corridor and the living room's opening.
    private static readonly Vector3[] PrintRoute =
    {
        new Vector3(0.35f, 0f, 6f), new Vector3(1.9f, 0f, 6f), new Vector3(3f, 0f, 5.6f), new Vector3(3f, 0f, 4.4f)
    };
    // Plan metres: the small steps run through the kitchen to the barn door.
    private static readonly Vector3[] FleeRoute =
    {
        new Vector3(5.2f, 0f, 2.5f), new Vector3(7f, 0f, 2.3f), new Vector3(9.2f, 0f, 1.3f), new Vector3(10.9f, 0f, 0.3f)
    };

    [Header("Scene (found in the scene when left empty)")]
    [SerializeField] private WellInteractable _well;
    [SerializeField] private Door _yardDoor;
    [SerializeField] private Transform _emptyGrave;

    [Header("Figures")]
    [SerializeField, Tooltip("HuntDirector's Karakoncolos run controller, played slowly as a walk.")]
    private RuntimeAnimatorController _walkController;
    [SerializeField, Tooltip("Plan metres: from behind the woodpile round to the wide way back.")]
    private Vector3[] _stalkerPath =
    {
        new Vector3(-1.5f, 0f, 10.4f), new Vector3(-2.8f, 0f, 9.8f), new Vector3(-4.2f, 0f, 8.2f), new Vector3(-4.6f, 0f, 5.6f)
    };
    [SerializeField] private float _stalkerSpeed = 0.85f;
    [SerializeField, Tooltip("How far in front of the stove the child crouches.")] private float _stoveOffset = 0.85f;
    [SerializeField, Tooltip("How far the child sinks, so that it reads as kneeling.")] private float _crouchDrop = 0.34f;
    [SerializeField] private float _crouchLeanDegrees = 14f;

    [Header("Door")]
    [SerializeField, Range(0f, 3f)] private float _stickSeconds = 3f;

    [Header("Wet prints (the materials WetPrints uses)")]
    [SerializeField] private Material _leftFootMaterial;
    [SerializeField] private Material _rightFootMaterial;

    [Header("Audio (names follow the files)")]
    [SerializeField] private AudioClip _childHum;
    [SerializeField] private AudioClip _childRunWood;
    [SerializeField] private AudioClip _doorSlam;
    [SerializeField] private AudioClip _doorHandleRattle;
    [SerializeField] private AudioClip _doorKnockAngry;
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _stepSnow;

    private Transform _player;
    private Camera _cam;
    private PlayerInputReader _input;
    private Flashlight _flashlight;
    private TensionDirector _tension;
    private ColdSystem _cold;
    private Stove _stove;
    private NightManager _nightManager;
    private EncounterDirector _encounters;
    private HuntDirector _hunt;
    private OutdoorStalker _outdoorStalker;
    private EncounterActors _actors;
    private Vector3 _doorPoint;

    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private readonly List<Bounds> _rugs = new List<Bounds>(8);
    private readonly List<GameObject> _prints = new List<GameObject>(32);
    private readonly List<MeshRenderer> _printRenderers = new List<MeshRenderer>(32);
    private MaterialPropertyBlock _block;

    private bool _running;
    private float _played;          // seconds of the piece with the player in control
    private float _nextPoll;
    private Coroutine _grave;
    private bool _torchCut;
    private bool _directorsHeld;
    private bool _encountersWereEnabled;
    private bool _huntWasEnabled;
    private bool _outdoorStalkerWasEnabled;

    private bool _stickArmed;
    private bool _lockedByUs;
    private float _stickUntil;
    private float _savedCold = -1f;

    private Coroutine _walk;
    private Transform _stalker;
    private Animator _stalkerAnimator;
    private RuntimeAnimatorController _stalkerController;
    private float _stalkerAnimatorSpeed;

    private Transform _child;          // non-null while it crouches at the stove
    private Transform _head, _leftUpperArm, _leftForeArm;
    private Vector3 _childSpot;
    private float _armRaise;
    private float _headTurn;           // 0..1, the head coming round to the player
    private bool _turning;
    private bool _stoveTouched;

    private bool InControl => _input == null || _input.GameplayEnabled;

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _cam = Camera.main;
        _input = FindAnyObjectByType<PlayerInputReader>();
        _flashlight = FindAnyObjectByType<Flashlight>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _cold = FindAnyObjectByType<ColdSystem>();
        _stove = FindAnyObjectByType<Stove>();
        _nightManager = FindAnyObjectByType<NightManager>();
        _encounters = FindAnyObjectByType<EncounterDirector>();
        _hunt = FindAnyObjectByType<HuntDirector>();
        _outdoorStalker = FindAnyObjectByType<OutdoorStalker>();
        _actors = FindAnyObjectByType<EncounterActors>();
        if (_well == null) _well = FindAnyObjectByType<WellInteractable>();
        if (_yardDoor == null)
        {
            Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
            for (int i = 0; i < doors.Length; i++)
                if (doors[i].name == "Door_Yard") { _yardDoor = doors[i]; break; }
        }
        if (_yardDoor != null)
        {
            Collider leaf = _yardDoor.GetComponentInChildren<Collider>();
            _doorPoint = leaf != null ? leaf.bounds.center : _yardDoor.transform.position + Vector3.up;
        }
        if (_emptyGrave == null)
        {
            GameObject grave = GameObject.Find("Grave_Yusuf_Empty");
            if (grave != null) _emptyGrave = grave.transform;
        }

        GameObject child = _actors != null ? _actors.Get(EncounterActorId.Child) : null;
        if (child != null)
        {
            Transform[] parts = child.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].name == "Head") _head = parts[i];
                else if (parts[i].name == "UpperArm_L") _leftUpperArm = parts[i];
                else if (parts[i].name == "LowerArm_L") _leftForeArm = parts[i];
            }
        }

        // Rugs have no colliders: the same survey as WetPrints, so that prints lie on top of them.
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            if (r.enabled && r.bounds.size.y < 0.09f && (r.name.StartsWith("Rug") || r.name.StartsWith("Runner")))
                _rugs.Add(r.bounds);
    }

    private void OnEnable() => WellInteractable.KeyTaken += OnKeyTaken;

    private void OnDisable()
    {
        WellInteractable.KeyTaken -= OnKeyTaken;
        EndGrave();
        End(false);
        DestroyPrints();
        NightManager.WellPieceOwnsReturn = false;
    }

    private void Update()
    {
        if (_running)
        {
            if (MustAbort()) { End(false); return; }
            if (Time.timeScale > 0f && (InControl || HideSpot.IsPlayerHidden)) _played += Time.deltaTime;
            TickDoor();
            return;
        }
        if (_grave != null)
        {
            if (MustAbort() || HuntDirector.IsHunting) EndGrave();
            return;
        }
        if (Time.time < _nextPoll) return;
        _nextPoll = Time.time + 0.2f;
        PollGrave();
    }

    // ------------------------------------------------------------------ the way there: the empty grave

    private void PollGrave()
    {
        if (!NightEvents.IsRunning || !GameFlags.Has(TrailFlag) || GameFlags.Has(KeyFlag)
            || GameFlags.Has(PlayedFlag) || GameFlags.Has(GravePlayedFlag)) return;
        if (_player == null || _cam == null || _well == null || _emptyGrave == null || _actors == null
            || !_actors.Has(EncounterActorId.Child) || HuntDirector.IsHunting || !InControl || MustAbort()) return;
        if (HouseMap.RoomAt(_player.position) != HouseRoom.Yard) return;
        if (FlatDistance(_player.position, _well.transform.position) > 5.8f) return;

        // Beside the stone, on the side of the house.
        Vector3 toHouse = (_yardDoor != null ? _doorPoint : _player.position) - _emptyGrave.position;
        toHouse.y = 0f;
        Vector3 spot = _emptyGrave.position + toHouse.normalized * 0.7f;
        spot.y = Ground(spot, _emptyGrave.position.y + 0.7f, _emptyGrave.position.y - 0.5f);
        if (InView(spot + Vector3.up * 0.9f) || FlatDistance(_player.position, spot) < 3.5f) return;

        GameFlags.Set(GravePlayedFlag);
        HoldDirectors();
        _grave = StartCoroutine(AtTheGrave(spot));
    }

    private IEnumerator AtTheGrave(Vector3 spot)
    {
        yield return null;   // so that _grave is assigned before anything here can finish
        Transform figure = _actors.Show(EncounterActorId.Child, spot, _player.position - spot);
        if (figure != null)
        {
            _actors.SetAnimationSpeed(EncounterActorId.Child, 0.4f);
            Sound(_childHum, spot + Vector3.up, 0.75f, 1.5f, 18f);

            float time = 0f, lit = 0f;
            while (time < 14f && lit < 1.5f)
            {
                if (Time.timeScale > 0f && InControl)
                {
                    time += Time.deltaTime;
                    Vector3 to = spot + Vector3.up * 0.9f - _cam.transform.position;
                    if (Vector3.Angle(_cam.transform.forward, to) < 22f && InView(spot + Vector3.up * 0.9f))
                        lit += Time.deltaTime * (_flashlight != null && _flashlight.IsOn ? 1f : 0.5f);
                }
                if (FlatDistance(_player.position, spot) < 3f || HouseMap.RoomAt(_player.position) != HouseRoom.Yard) break;
                yield return null;
            }

            // Gone at a flicker.
            if (InView(spot + Vector3.up * 0.9f))
            {
                float dark = CutTorch(0.25f);
                _actors.Hide(EncounterActorId.Child);
                float end = Time.time + dark;
                while (Time.time < end) yield return null;
                RestoreTorch();
            }
            _actors.Hide(EncounterActorId.Child);
        }
        _grave = null;
        ReleaseDirectors();
    }

    private void EndGrave()
    {
        if (_grave == null) return;
        StopCoroutine(_grave);
        _grave = null;
        if (_actors != null) _actors.Hide(EncounterActorId.Child);
        RestoreTorch();
        ReleaseDirectors();
    }

    // ------------------------------------------------------------------ the way back

    private void OnKeyTaken()
    {
        EndGrave();
        if (_running || !isActiveAndEnabled || !NightEvents.IsRunning || GameFlags.Has(PlayedFlag)) return;
        if (_player == null || _cam == null || _yardDoor == null || _nightManager == null || _stove == null || _actors == null
            || !_actors.Has(EncounterActorId.Child) || !_actors.Has(EncounterActorId.Karakoncolos)) return;
        if (HuntDirector.IsHunting || HouseMap.RoomAt(_player.position) != HouseRoom.Yard) return;

        StopAllCoroutines();   // a previous trail may still be drying
        DestroyPrints();
        _running = true;
        _played = 0f;
        _stickArmed = false;
        _stickUntil = 0f;
        _stoveTouched = false;
        GameFlags.Set(PlayedFlag);
        NightManager.WellPieceOwnsReturn = true;
        HoldDirectors();
        _yardDoor.InteractAttempted += OnYardDoorTried;
        if (_input != null) _input.InteractPressed += OnInteractPressed;
        PlaytestLog.Write("setpiece_start", NightEvents.CurrentAct, NightEvents.NightSeconds, "well");
        StartCoroutine(Piece());
    }

    private IEnumerator Piece()
    {
        // 1. Far behind, the yard door falls shut.
        yield return Wait(0.7f);
        if (_yardDoor.IsOpen) _yardDoor.SlamShut(2.5f);
        else Sound(_doorSlam, _doorPoint, 1f, 3f, 28f);
        _stickArmed = true;

        // 2. The light in the kitchen window dies.
        yield return Wait(1.3f);
        _nightManager.RequestStoveOut();

        // 3. The tall thing steps out from behind the woodpile.
        yield return Wait(1f);
        if (HouseMap.RoomAt(_player.position) == HouseRoom.Yard)
        {
            yield return ShowStalker();
            // What waits inside is laid out now, while nobody can see it.
            LayPrints();
            PlaceChild();
        }
        else
        {
            // Already indoors: only where the player cannot be looking.
            if (!InView(StovePoint() + Vector3.up * 0.6f))
            {
                LayPrints();
                PlaceChild();
            }
        }

        // 4. Outside, for as long as it takes (within reason).
        while (HouseMap.RoomAt(_player.position) == HouseRoom.Yard)
        {
            if (_played > 90f && _stalker != null && !InView(_stalker.position + Vector3.up * 1.8f)) HideStalker();
            if (_played > 150f)
            {
                End(true);
                yield break;
            }
            yield return null;
        }

        // 5. Inside.
        yield return Inside();
        End(true);
    }

    private IEnumerator Inside()
    {
        float time = 0f, away = 0f, watched = 0f;
        float knockAt = -1f;
        bool knocked = false, beenInLiving = false;

        while (time < 60f)
        {
            if (Time.timeScale > 0f && (InControl || HideSpot.IsPlayerHidden))
            {
                float dt = Time.deltaTime;
                time += dt;

                if (_stalker != null && (time > 4f || !InView(_stalker.position + Vector3.up * 1.8f))) HideStalker();

                // Something strikes the door they have just shut.
                if (!knocked && knockAt < 0f && time < 8f && !_yardDoor.IsOpen) knockAt = time + 1.2f;
                if (!knocked && knockAt >= 0f && time >= knockAt)
                {
                    knocked = true;
                    Sound(_doorKnockAngry, _doorPoint + Vector3.left * 0.35f, 0.9f, 2f, 20f);
                }

                if (_child != null)
                {
                    bool inLiving = HouseMap.RoomAt(_player.position) == HouseRoom.Living;
                    if (inLiving) { beenInLiving = true; away = 0f; }
                    else if (beenInLiving) away += dt;
                    if (away > 20f) break;

                    Vector3 body = _childSpot + Vector3.up * 0.5f;
                    float distance = FlatDistance(_player.position, _childSpot);
                    bool sees = InView(body);
                    if (sees && inLiving) watched += dt;
                    HandMirror mirror = HandMirror.Instance;

                    if ((inLiving && distance < 2.4f)
                        || (mirror != null && mirror.IsRaised && (inLiving || (sees && distance < 5f)))
                        || _stoveTouched || watched > 6f
                        || (time > 5f && _stove.IsLit))
                    {
                        yield return ChildLeaves();
                        yield break;
                    }
                }
                else if (time > 8f) break;
            }
            yield return null;
        }

        // Nobody came close: it goes when nobody is looking.
        float giveUp = Time.time + 20f;
        while (_child != null && InView(_childSpot + Vector3.up * 0.5f) && Time.time < giveUp) yield return null;
    }

    private IEnumerator ChildLeaves()
    {
        _turning = true;
        yield return Wait(GameSettings.ReducedMotion ? 1.2f : 0.85f);

        float dark = CutTorch(0.33f);
        HideChild();
        float end = Time.time + dark;
        while (Time.time < end) yield return null;
        RestoreTorch();
        if (_tension != null) _tension.AddFright(0.35f);

        float floor = HouseMap.FloorY(HouseRoom.Living);
        for (int i = 0; i < FleeRoute.Length; i++)
        {
            Vector3 p = HouseMap.ToWorld(FleeRoute[i]);
            p.y = floor + 0.1f;
            Sound(_childRunWood, p, Mathf.Lerp(0.85f, 0.4f, i / (FleeRoute.Length - 1f)), 1.5f, 16f);
            end = Time.time + 0.24f;
            while (Time.time < end) yield return null;
        }
    }

    // ------------------------------------------------------------------ the door

    // Raised before the door answers: locking it here makes this very press meet a stuck latch.
    private void OnYardDoorTried(Door door)
    {
        if (!_stickArmed || door.IsOpen || door.IsLocked || HouseMap.RoomAt(_player.position) != HouseRoom.Yard) return;
        if (_stickUntil <= 0f)
        {
            _stickUntil = Time.time + Mathf.Min(_stickSeconds, 3f);
            if (_cold != null)   // the wait must not cost any health
            {
                _savedCold = _cold.ColdMultiplier;
                _cold.ColdMultiplier = 0f;
            }
        }
        if (Time.time >= _stickUntil) return;
        door.Lock();
        _lockedByUs = true;
    }

    private void TickDoor()
    {
        if (_lockedByUs)
        {
            _lockedByUs = false;
            _yardDoor.Unlock(false);   // never left locked for more than a frame
            _yardDoor.Rattle(0.6f);
            Sound(_doorHandleRattle, _doorPoint, 0.85f, 1f, 12f);
        }
        if (_stickArmed && _stickUntil > 0f && Time.time >= _stickUntil)
        {
            _stickArmed = false;
            RestoreCold();
        }
    }

    private void RestoreCold()
    {
        if (_savedCold < 0f) return;
        // An act change in between has set its own value: leave that one.
        if (_cold != null && _cold.ColdMultiplier == 0f) _cold.ColdMultiplier = _savedCold;
        _savedCold = -1f;
    }

    private void OnInteractPressed()
    {
        if (_child == null || _stove == null || !InControl) return;
        Vector3 to = _stove.transform.position + Vector3.up * 0.6f - _cam.transform.position;
        if (to.magnitude < 3.2f && Vector3.Angle(_cam.transform.forward, to) < 30f) _stoveTouched = true;
    }

    // ------------------------------------------------------------------ the tall thing

    private IEnumerator ShowStalker()
    {
        if (_stalkerPath == null || _stalkerPath.Length < 2) yield break;
        Vector3 start = YardPoint(_stalkerPath[0]);
        float until = _played + 3f;
        while (_played < until && (InView(start + Vector3.up * 1.2f) || InView(start + Vector3.up * 2.2f))) yield return null;

        bool seen = InView(start + Vector3.up * 1.2f) || InView(start + Vector3.up * 2.2f);
        float dark = seen ? CutTorch(0.35f) : 0f;
        Transform figure = _actors.Show(EncounterActorId.Karakoncolos, start, YardPoint(_stalkerPath[1]) - start);
        if (figure != null)
        {
            _stalker = figure;
            _stalkerAnimator = figure.GetComponentInChildren<Animator>(true);
            if (_stalkerAnimator != null)
            {
                _stalkerController = _stalkerAnimator.runtimeAnimatorController;
                _stalkerAnimatorSpeed = _stalkerAnimator.speed;
                if (_walkController != null) _stalkerAnimator.runtimeAnimatorController = _walkController;
                _stalkerAnimator.speed = 0.42f;
            }
            Sound(_monsterBreathClose, start + Vector3.up * 2f, 0.9f, 3f, 22f);
            _walk = StartCoroutine(Walk());
        }
        float end = Time.time + dark;
        while (Time.time < end) yield return null;
        RestoreTorch();
    }

    // It walks. It never runs, and it has no way of touching anybody.
    private IEnumerator Walk()
    {
        float stride = 0f;
        int step = 0;
        for (int i = 1; i < _stalkerPath.Length; i++)
        {
            Vector3 target = YardPoint(_stalkerPath[i]);
            while (_stalker != null && FlatDistance(_stalker.position, target) > 0.1f
                   && FlatDistance(_stalker.position, _player.position) > 2.2f)
            {
                float dt = Time.deltaTime;
                if (Time.timeScale > 0f && (InControl || HideSpot.IsPlayerHidden))
                {
                    Vector3 before = _stalker.position;
                    _stalker.position = Vector3.MoveTowards(before, target, _stalkerSpeed * dt);
                    Face(_stalker, target - before, 160f * dt);
                    stride += FlatDistance(before, _stalker.position);
                    if (stride >= 0.75f)
                    {
                        stride = 0f;
                        step = step % 3 + 1;
                        AudioClip clip = _stepSnow != null ? _stepSnow : ProceduralAudio.Footstep(FootstepSurface.Snow, step);
                        Sound(clip, _stalker.position + Vector3.up * 0.2f, 1f, 2.5f, 24f);
                    }
                }
                yield return null;
            }
        }
        if (_stalkerAnimator != null) _stalkerAnimator.speed = 0.15f;
        while (_stalker != null)
        {
            Face(_stalker, _player.position - _stalker.position, 40f * Time.deltaTime);
            yield return null;
        }
    }

    private static void Face(Transform figure, Vector3 direction, float maxDegrees)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        figure.rotation = Quaternion.RotateTowards(figure.rotation, Quaternion.LookRotation(direction), maxDegrees);
    }

    private void HideStalker()
    {
        if (_walk != null) StopCoroutine(_walk);
        _walk = null;
        if (_stalker == null) return;
        _stalker = null;
        if (_stalkerAnimator != null)
        {
            _stalkerAnimator.runtimeAnimatorController = _stalkerController;
            _stalkerAnimator.speed = _stalkerAnimatorSpeed;
        }
        if (_actors != null) _actors.Hide(EncounterActorId.Karakoncolos);
    }

    private Vector3 YardPoint(Vector3 plan)
    {
        Vector3 p = HouseMap.ToWorld(plan);
        p.y = Ground(p, p.y + 2f, p.y);
        return p;
    }

    // ------------------------------------------------------------------ the child at the stove

    private Vector3 StovePoint()
    {
        Vector3 p = _stove.transform.position + Vector3.right * _stoveOffset;   // the side StoveSitter uses
        p.y = HouseMap.FloorY(HouseRoom.Living);
        return p;
    }

    private void PlaceChild()
    {
        _childSpot = StovePoint();
        _child = _actors.Show(EncounterActorId.Child, _childSpot, Vector3.left);
        if (_child == null) return;
        _armRaise = 0f;
        _headTurn = 0f;
        _turning = false;
        PoseChild();
    }

    private void PoseChild()
    {
        _child.position = _childSpot + Vector3.down * _crouchDrop;
        // Facing -X, a positive turn about +Z bows the body toward the stove.
        _child.rotation = Quaternion.AngleAxis(_crouchLeanDegrees, Vector3.forward) * Quaternion.LookRotation(Vector3.left);
        _actors.SetAnimationSpeed(EncounterActorId.Child, 0.3f);
        ChildPresence presence = _child.GetComponentInChildren<ChildPresence>(true);
        if (presence == null) return;
        presence.UseRightHand = true;
        presence.HandOut = 1f;
    }

    private void HideChild()
    {
        if (_child == null) return;
        _child.rotation = Quaternion.LookRotation(Vector3.left);
        _child = null;
        _turning = false;
        if (_actors == null) return;
        _actors.SetAnimationSpeed(EncounterActorId.Child, 1f);
        _actors.Hide(EncounterActorId.Child);
    }

    // The other hand, the shiver and the turning head, on top of the pose ChildPresence has just written.
    private void LateUpdate()
    {
        if (_child == null || Time.deltaTime <= 0f) return;
        if (!_child.gameObject.activeSelf)
        {
            // Somebody else cleared the figures away: put it back.
            _child.gameObject.SetActive(true);
            PoseChild();
        }

        Vector3 right = _child.right;
        _armRaise = Mathf.MoveTowards(_armRaise, 1f, 0.8f * Time.deltaTime);
        float k = Mathf.SmoothStep(0f, 1f, _armRaise);
        float shiver = GameSettings.ReducedMotion ? 0f : Mathf.Sin(Time.time * 33f) * 1.3f;
        if (_leftUpperArm != null) _leftUpperArm.rotation = Quaternion.AngleAxis(-96f * k + shiver, right) * _leftUpperArm.rotation;
        if (_leftForeArm != null) _leftForeArm.rotation = Quaternion.AngleAxis(-12f * k, right) * _leftForeArm.rotation;

        if (!_turning || _head == null) return;
        _headTurn = Mathf.MoveTowards(_headTurn, 1f, Time.deltaTime / (GameSettings.ReducedMotion ? 1.1f : 0.7f));
        Vector3 to = _player.position - _head.position;
        to.y = 0f;
        Vector3 forward = _child.forward;
        forward.y = 0f;
        float yaw = Mathf.Clamp(Vector3.SignedAngle(forward, to, Vector3.up), -130f, 130f);
        _head.rotation = Quaternion.AngleAxis(yaw * Mathf.SmoothStep(0f, 1f, _headTurn), Vector3.up) * _head.rotation;
    }

    // ------------------------------------------------------------------ wet prints

    private void LayPrints()
    {
        if (_leftFootMaterial == null && _rightFootMaterial == null) return;
        float floor = HouseMap.FloorY(HouseRoom.Living);

        // All positions first: a new quad's collider lingers until the end of the frame.
        List<Vector3> route = new List<Vector3>(PrintRoute.Length + 1);
        for (int i = 0; i < PrintRoute.Length; i++)
        {
            Vector3 p = HouseMap.ToWorld(PrintRoute[i]);
            p.y = floor;
            route.Add(p);
        }
        Vector3 last = StovePoint();
        Vector3 back = route[route.Count - 1] - last;
        route.Add(last + back.normalized * 0.35f);

        List<Vector3> positions = new List<Vector3>(32);
        List<Vector3> headings = new List<Vector3>(32);
        List<bool> lefts = new List<bool>(32);
        bool left = true;
        float carry = 0f;
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 segment = route[i] - route[i - 1];
            float length = segment.magnitude;
            if (length < 0.01f) continue;
            Vector3 dir = segment / length;
            float d = carry;
            for (; d < length; d += PrintStride)
            {
                Vector3 p = route[i - 1] + dir * d + Vector3.Cross(Vector3.up, dir) * (left ? -PrintStance : PrintStance);
                if (TryFloor(p, floor, out float y))
                {
                    positions.Add(new Vector3(p.x, y + FloorLift + (positions.Count % 8) * 0.0002f, p.z));
                    headings.Add(dir);
                    lefts.Add(left);
                }
                left = !left;
            }
            carry = d - length;
        }

        _block ??= new MaterialPropertyBlock();
        for (int i = 0; i < positions.Count; i++)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "WellPrint";
            Collider c = quad.GetComponent<Collider>();
            c.enabled = false;
            Destroy(c);
            quad.transform.SetPositionAndRotation(positions[i],
                Quaternion.LookRotation(Vector3.down, headings[i]) * Quaternion.Euler(0f, 0f, lefts[i] ? -5f : 5f));
            quad.transform.localScale = new Vector3(PrintWidth, PrintLength, 1f);
            MeshRenderer r = quad.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material own = lefts[i] ? _leftFootMaterial : _rightFootMaterial;
            r.sharedMaterial = own != null ? own : (lefts[i] ? _rightFootMaterial : _leftFootMaterial);
            _prints.Add(quad);
            _printRenderers.Add(r);
        }
        SetPrintAlpha(1f);
    }

    private bool TryFloor(Vector3 at, float floor, out float y)
    {
        y = floor;
        if (!Physics.Raycast(new Vector3(at.x, floor + 0.55f, at.z), Vector3.down, out RaycastHit hit, 1.05f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        if (hit.normal.y < 0.94f || Mathf.Abs(hit.point.y - floor) > 0.08f) return false;
        y = hit.point.y;
        for (int i = 0; i < _rugs.Count; i++)
        {
            Bounds b = _rugs[i];
            if (Mathf.Abs(b.max.y - floor) < 0.25f && at.x > b.min.x && at.x < b.max.x && at.z > b.min.z && at.z < b.max.z)
                y = Mathf.Max(y, b.max.y);
        }
        return true;
    }

    private void SetPrintAlpha(float alpha)
    {
        if (_block == null) return;
        _block.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
        for (int i = 0; i < _printRenderers.Count; i++)
            if (_printRenderers[i] != null) _printRenderers[i].SetPropertyBlock(_block);
    }

    private IEnumerator DryPrints()
    {
        for (float t = 0f; t < DrySeconds; t += Time.deltaTime)
        {
            SetPrintAlpha(1f - Mathf.SmoothStep(0f, 1f, t / DrySeconds));
            yield return null;
        }
        DestroyPrints();
    }

    private void DestroyPrints()
    {
        for (int i = 0; i < _prints.Count; i++)
            if (_prints[i] != null) Destroy(_prints[i]);
        _prints.Clear();
        _printRenderers.Clear();
    }

    // ------------------------------------------------------------------ helpers, directors, end

    private IEnumerator Wait(float seconds)
    {
        float until = _played + seconds;
        while (_played < until) yield return null;
    }

    // Returns how long the dark lasts.
    private float CutTorch(float seconds)
    {
        if (GameSettings.ReducedFlashing) seconds *= 1.5f;
        if (_flashlight != null)
        {
            _torchCut |= _flashlight.IsOn;
            _flashlight.Suppress(seconds);
        }
        return seconds;
    }

    private void RestoreTorch()
    {
        if (!_torchCut) return;
        _torchCut = false;
        if (_flashlight == null || HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return;
        if (_input != null && (_input.HasLock("door_death") || _input.HasLock("hunt_thrown") || _input.HasLock("ending"))) return;
        _flashlight.SetOn(true);
    }

    private void HoldDirectors()
    {
        if (_directorsHeld) return;
        _directorsHeld = true;
        _encountersWereEnabled = _encounters != null && _encounters.enabled;
        _huntWasEnabled = _hunt != null && _hunt.enabled;
        _outdoorStalkerWasEnabled = _outdoorStalker != null && _outdoorStalker.enabled;
        if (_encounters != null) _encounters.enabled = false;   // also cuts short an encounter that is running
        if (_hunt != null) _hunt.enabled = false;
        if (_outdoorStalker != null) _outdoorStalker.enabled = false;
    }

    private void ReleaseDirectors()
    {
        if (!_directorsHeld) return;
        _directorsHeld = false;
        if (_encounters != null) _encounters.enabled = _encountersWereEnabled;
        if (_hunt != null) _hunt.enabled = _huntWasEnabled;
        if (_outdoorStalker != null) _outdoorStalker.enabled = _outdoorStalkerWasEnabled;
    }

    private bool MustAbort() =>
        _player == null || !NightEvents.IsRunning || Flashback1985Director.IsRunning
        || (_input != null && (_input.HasLock("ending") || _input.HasLock("door_death") || _input.HasLock("interrogation")
            || _input.HasLock("flashback_leadin") || _input.HasLock("intro_cinematic")));

    // Undoes everything; safe to call at any point.
    private void End(bool dryPrints)
    {
        if (!_running) return;
        _running = false;
        StopAllCoroutines();
        _walk = null;
        _grave = null;
        _stickArmed = false;
        if (_yardDoor != null)
        {
            _yardDoor.InteractAttempted -= OnYardDoorTried;
            if (_lockedByUs) _yardDoor.Unlock(false);
        }
        _lockedByUs = false;
        if (_input != null) _input.InteractPressed -= OnInteractPressed;
        RestoreCold();
        HideStalker();
        HideChild();
        RestoreTorch();
        ReleaseDirectors();
        NightManager.WellPieceOwnsReturn = false;

        if (dryPrints && isActiveAndEnabled) StartCoroutine(DryPrints());
        else DestroyPrints();
    }

    private float Ground(Vector3 at, float fromY, float fallback)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY, at.z), Vector3.down, _hits, 4f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (_hits[i].normal.y < 0.7f || (_player != null && _hits[i].transform.IsChildOf(_player))) continue;
            if (_hits[i].point.y > best) best = _hits[i].point.y;
        }
        return best > float.MinValue ? best : fallback;
    }

    private bool InView(Vector3 point)
    {
        Vector3 v = _cam.WorldToViewportPoint(point);
        if (v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) return false;
        Vector3 from = _cam.transform.position;
        Vector3 d = point - from;
        float distance = d.magnitude;
        if (distance < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / distance, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!_hits[i].transform.IsChildOf(_player)) return false;
        return true;
    }

    private static void Sound(AudioClip clip, Vector3 where, float volume, float minDistance, float maxDistance)
    {
        clip = SoundVariantBank.Pick(clip);
        if (clip != null) AudioRouting.PlayOneShotAt(clip, where, AudioRouting.Bus.Sfx, volume, minDistance, maxDistance);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x, z = a.z - b.z;
        return Mathf.Sqrt(x * x + z * z);
    }
}
