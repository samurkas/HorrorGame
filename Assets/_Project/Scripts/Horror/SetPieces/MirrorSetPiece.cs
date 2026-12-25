using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Act 3, the glass that does not lie. The sheet falls, the door of Grandfather's room closes softly behind the
/// player and holds, the writing can be read in the glass, and then the real Hüsrev steps into the frame behind
/// Deniz, only in the mirror. Turning round shows an empty room and the door a hand's width open. His voice is at
/// the front door; when the player walks out the power goes, he stands bodily at the end of the corridor and the hunt
/// starts from where he stands. Plays once a night (setpiece_mirror). When the piece is skipped, cut short or a part
/// of the scene is missing, NightManager's normal course carries act 3.
/// </summary>
public class MirrorSetPiece : MonoBehaviour
{
    private const string PlayedFlag = "setpiece_mirror";
    private const string GrandfatherVoiceFlag = "beat_door_grandfather";
    private const string FrozenEntersFlag = "beat_frozen_enters";
    private const string FlickerId = "setpiece_mirror";
    private const string FearId = "setpiece_mirror";
    private const float NearestToPlayer = 0.85f;   // metres between him and the player's back
    // Corridor spots in plan metres, both ends first.
    private static readonly float[] CorridorX = { 0.8f, 1.6f, 2.6f, 4f, 10.9f, 10f, 9f, 8f };
    private static readonly float[] CorridorZ = { 6f, 5.6f, 6.4f };

    [Header("Scene (found in the scene when left empty)")]
    [SerializeField] private CoveredMirror _coveredMirror;
    [SerializeField] private Door _door;

    [Header("Timing (seconds)")]
    [SerializeField] private float _sheetFallSeconds = 1f;
    [SerializeField, Range(1f, 18f)] private float _doorHoldSeconds = 18f;
    [SerializeField, Tooltip("If the player stays in the room this long after the voice has ended, he comes to them.")]
    private float _corridorWaitSeconds = 30f;
    [SerializeField, Tooltip("How long he stands waiting for a hunt to be allowed.")]
    private float _huntStartPatience = 30f;

    [Header("Look")]
    [SerializeField, Tooltip("How far the door stands open afterwards. Negative: the way Door_Grandfather opens.")]
    private float _ajarDegrees = -8f;
    [SerializeField, Tooltip("Faint light on his face, drawn by the tall mirror only. 0 disables it.")]
    private float _faceLightIntensity = 0.8f;

    [Header("Audio (names follow the files)")]
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _floorCreak;
    [SerializeField] private AudioClip _houseCreak;
    [SerializeField] private AudioClip _doorHandleRattle;

    private Transform _player;
    private Camera _cam;
    private PlayerInputReader _input;
    private Flashlight _flashlight;
    private HandsRig _hands;
    private TensionDirector _tension;
    private AmbientAudio _ambient;
    private DoorVoiceSystem _doorVoice;
    private NightManager _nightManager;
    private EncounterDirector _encounters;
    private HuntDirector _hunt;
    private EncounterActors _actors;
    private Transform _surface;
    private Transform _glass;
    private PlanarMirror _mirror;
    private Camera _mirrorCam;
    private Light _faceLight;
    private Quaternion _doorClosedRotation;
    private Vector3 _doorPoint;

    private readonly RaycastHit[] _hits = new RaycastHit[24];
    private readonly List<Transform> _layered = new List<Transform>(64);
    private readonly List<int> _layers = new List<int>(64);
    private readonly List<Renderer> _shadowed = new List<Renderer>(16);
    private readonly List<ShadowCastingMode> _shadowModes = new List<ShadowCastingMode>(16);

    private bool _running;
    private float _played;          // seconds of the piece with the player in control
    private bool _holdingDoor;
    private float _holdDeadline;
    private bool _doorAjar;
    private float _ajarAmount;
    private bool _figureShown;
    private bool _renderHooked;
    private bool _torchCut;
    private bool _directorsHeld;
    private bool _encountersWereEnabled;
    private bool _huntWasEnabled;

    private Vector3 MirrorNormal
    {
        get
        {
            Vector3 n = -_surface.forward;
            n.y = 0f;
            return n.normalized;
        }
    }

    private bool InControl => _input == null || _input.GameplayEnabled;

    private bool VoiceOn => _doorVoice != null && _doorVoice.EncounterActive;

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
        _nightManager = FindAnyObjectByType<NightManager>();
        _encounters = FindAnyObjectByType<EncounterDirector>();
        _hunt = FindAnyObjectByType<HuntDirector>();
        _actors = FindAnyObjectByType<EncounterActors>();
        if (_coveredMirror == null) _coveredMirror = FindAnyObjectByType<CoveredMirror>();
        if (_door == null)
        {
            Door[] doors = FindObjectsByType<Door>(FindObjectsInactive.Include);
            for (int i = 0; i < doors.Length; i++)
                if (doors[i].name == "Door_Grandfather") { _door = doors[i]; break; }
        }
        if (_door != null)
        {
            // Every door starts the scene closed.
            _doorClosedRotation = _door.transform.localRotation;
            Collider leaf = _door.GetComponentInChildren<Collider>();
            _doorPoint = leaf != null ? leaf.bounds.center : _door.transform.position;
        }
    }

    private void OnEnable() => CoveredMirror.Uncovered += OnUncovered;

    private void OnDisable()
    {
        CoveredMirror.Uncovered -= OnUncovered;
        End();
        _doorAjar = false;   // Door.Update puts the leaf back
        NightManager.MirrorPieceOwnsAct3 = false;
    }

    private void Update()
    {
        if (!_running) return;
        if (MustAbort())
        {
            End();
            return;
        }
        if (Time.timeScale > 0f && (InControl || HideSpot.IsPlayerHidden)) _played += Time.deltaTime;
        if (_holdingDoor) KeepDoorShut();
    }

    // Door.Update writes the closed pose every frame; the gap is laid over it until somebody opens the door.
    private void LateUpdate()
    {
        if (!_doorAjar || _door == null) return;
        if (_door.IsOpen) _doorAjar = false;
        else _door.transform.localRotation = _doorClosedRotation * Quaternion.Euler(0f, _ajarDegrees * _ajarAmount, 0f);
    }

    private void OnUncovered(CoveredMirror mirror)
    {
        if (_running || !isActiveAndEnabled || !NightEvents.IsRunning || mirror == null) return;
        if (_coveredMirror != null && mirror != _coveredMirror) return;
        if (GameFlags.Has(PlayedFlag) || GameFlags.Has(GrandfatherVoiceFlag) || GameFlags.Has(FrozenEntersFlag)) return;

        _surface = mirror.transform.Find("TallMirrorSurface");
        _glass = _surface != null ? _surface.Find("MirrorGlass") : null;
        if (_player == null || _cam == null || _nightManager == null || _hunt == null || _door == null || _glass == null
            || _actors == null || !_actors.Has(EncounterActorId.Frozen) || LayerMask.NameToLayer(HandMirror.LayerName) < 0) return;
        if (HuntDirector.IsHunting || HideSpot.IsPlayerHidden || VoiceOn
            || HouseMap.RoomAt(_player.position) != HouseRoom.Grandfather) return;

        _running = true;
        _played = 0f;
        GameFlags.Set(PlayedFlag);
        NightManager.MirrorPieceOwnsAct3 = true;
        HoldDirectors();
        PlaytestLog.Write("setpiece_start", NightEvents.CurrentAct, NightEvents.NightSeconds, "mirror");
        StartCoroutine(Piece());
    }

    // ------------------------------------------------------------------ the piece

    private IEnumerator Piece()
    {
        // 1. The sheet is down; the door closes behind the player.
        yield return Wait(_sheetFallSeconds);
        ShutDoorBehind();

        // 2. Time to read the wall in the glass.
        float until = _played + 6f;
        float looked = 0f;
        while (_played < until && looked < 3f)
        {
            if (LookingAtMirror()) looked += Time.deltaTime;
            yield return null;
        }

        // 3. A breath at the back of the neck.
        if (_ambient != null) _ambient.DuckForScare(6f);
        Vector3 back = _cam.transform.forward;
        back.y = 0f;
        Sound(_breathShiverOld, _cam.transform.position - back.normalized * 0.25f + Vector3.down * 0.12f, 0.8f, 0.5f, 6f);
        if (_hands != null) _hands.SetFearSource(FearId, 0.3f);
        yield return Wait(1.6f);

        // 4. Only in the mirror.
        yield return InTheGlass();

        // 5. The room is empty. If they never turned round he leaves the glass inside a dip of the torch.
        if (_figureShown)
        {
            if (TurnedAway()) HideFigure();
            else yield return Dip(0.3f, true);
        }
        if (_hands != null) _hands.SetFearSource(FearId, 0f);
        yield return CrackDoor();

        // 6. His voice at the front door, while the face is still in mind.
        yield return Wait(1.5f);
        _nightManager.RequestGrandfatherVoice();

        // 7. He is not let in while his voice is still outside.
        until = _played + 4f;
        while (_played < until && !VoiceOn) yield return null;
        until = _played + 90f;
        while (_played < until && VoiceOn) yield return null;

        // 8. Out into the corridor, or not.
        until = _played + _corridorWaitSeconds;
        while (_played < until && HouseMap.RoomAt(_player.position) != HouseRoom.Corridor) yield return null;
        bool walkedOut = HouseMap.RoomAt(_player.position) == HouseRoom.Corridor;
        if (walkedOut) yield return Wait(0.8f);

        _nightManager.RequestPowerCut();
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, GameSettings.ReducedFlashing ? 0.45f : 0.9f);
        yield return Wait(0.9f);
        yield return StandInCorridor(walkedOut);
        End();
    }

    private IEnumerator InTheGlass()
    {
        Vector3 spot = default;
        Vector3 from = default;
        float until = _played + 14f;
        while (!(LookingAtMirror() && TryFindSpot(out spot, out from)))
        {
            if (_played >= until) yield break;
            yield return null;
        }

        // He looks for the eyes in the glass, not for the back of the head.
        Vector3 facing = EyeInTheGlass() - spot;
        facing.y = 0f;
        Transform figure = ShowInGlass(from, spot, facing.normalized);
        if (figure == null) yield break;
        FrozenPresence presence = figure.GetComponentInChildren<FrozenPresence>(true);
        if (presence != null)
        {
            presence.HeadYaw = 0f;   // head low: he does not look for anyone yet
            presence.LookAt = EyeInTheGlass;
        }
        Sound(_floorCreak, spot + Vector3.up * 0.1f, 0.35f, 0.8f, 8f);

        // He steps into the frame.
        const float stepSeconds = 2f;
        for (float t = 0f; t < stepSeconds; t += Time.deltaTime)
        {
            if (LostSightOfRoom(figure)) yield break;
            figure.position = Vector3.Lerp(from, spot, Mathf.SmoothStep(0f, 1f, t / stepSeconds));
            yield return null;
        }
        figure.position = spot;

        until = _played + 1.3f;
        while (_played < until)
        {
            if (LostSightOfRoom(figure)) yield break;
            yield return null;
        }

        // The face comes up to the eyes in the glass (FrozenPresence raises it slowly).
        if (presence != null) presence.HeadYaw = null;
        if (_tension != null) _tension.AddFright(0.45f);
        if (_hands != null) _hands.SetFearSource(FearId, 0.6f);

        until = _played + 4.5f;
        while (_played < until)
        {
            if (LostSightOfRoom(figure)) yield break;
            yield return null;
        }
    }

    // Turned round, or walked into the place where he would be.
    private bool LostSightOfRoom(Transform figure) =>
        TurnedAway() || FlatDistance(_player.position, figure.position) < 0.7f
        || HouseMap.RoomAt(_player.position) != HouseRoom.Grandfather;

    private IEnumerator StandInCorridor(bool walkedOut)
    {
        bool torchWasOn = _flashlight != null && _flashlight.IsOn;
        float dark = GameSettings.ReducedFlashing ? 0.6f : 0.4f;
        if (_flashlight != null) _flashlight.Suppress(dark);
        _torchCut |= torchWasOn;

        if (!TryFarEnd(out Vector3 spot)) yield break;   // NightManager lets him in its own way
        Transform figure = _actors.Show(EncounterActorId.Frozen, spot, _player.position - spot);
        if (figure == null) yield break;
        _figureShown = true;
        _actors.SetAnimationSpeed(EncounterActorId.Frozen, 1f);
        Sound(_floorCreak, spot + Vector3.up * 0.1f, 0.8f, 2f, 22f);

        float end = Time.time + dark;
        while (Time.time < end) yield return null;
        RestoreTorch();
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, 0f);

        if (walkedOut)
        {
            // Let them find him before anything moves.
            float until = _played + 2.5f;
            float seen = 0f;
            while (_played < until && seen < 1f && FlatDistance(_player.position, spot) > 3f)
            {
                if (Sees(spot + Vector3.up * 1.4f)) seen += Time.deltaTime;
                yield return null;
            }
        }

        // If they stayed in the room he comes to them: the gap does not count as open, so the hunter's own slow
        // hand opens the door.
        float patience = _played + _huntStartPatience;
        float nextTry = _played;
        while (_played < patience)
        {
            if (_played >= nextTry)
            {
                nextTry = _played + 0.5f;
                if (TryStartHunt(figure.position))
                {
                    _figureShown = false;   // the body is the hunt's now
                    yield break;
                }
            }
            if (FlatDistance(_player.position, figure.position) < 2.2f) break;
            yield return null;
        }

        // No hunt may start now: he is gone in a blink and comes back when one may.
        yield return Dip(0.35f, true);
        ReleaseDirectors();
        _hunt.RequestHunt(EncounterActorId.Frozen, 10f);
    }

    private bool TryStartHunt(Vector3 where)
    {
        _nightManager.RequestFrozenEntry();   // without this the hunt may not use him
        _hunt.enabled = _huntWasEnabled;
        if (_hunt.StartHuntAt(EncounterActorId.Frozen, where)) return true;
        _hunt.enabled = false;
        return false;
    }

    // ------------------------------------------------------------------ the door

    private void ShutDoorBehind()
    {
        if (FlatDistance(_player.position, _doorPoint) < 1.1f) return;   // standing in its way
        if (_door.IsOpen) _door.SetOpen(false);
        _holdingDoor = true;
        _holdDeadline = Time.time + Mathf.Min(_doorHoldSeconds, 18f);
    }

    private void KeepDoorShut()
    {
        if (Time.time >= _holdDeadline)
        {
            _holdingDoor = false;
            return;
        }
        if (!_door.IsOpen) return;
        // Somebody on the other side pushes it shut again.
        _door.SetOpen(false);
        _door.Rattle(0.6f);
        Sound(_doorHandleRattle, _doorPoint, 0.7f, 1f, 10f);
    }

    private IEnumerator CrackDoor()
    {
        _holdingDoor = false;
        if (_door.IsOpen) yield break;
        Sound(_houseCreak, _doorPoint, 0.55f, 1.5f, 12f);
        _ajarAmount = 0f;
        _doorAjar = true;
        for (float t = 0f; t < 1.1f && _doorAjar; t += Time.deltaTime)
        {
            _ajarAmount = Mathf.SmoothStep(0f, 1f, t / 1.1f);
            yield return null;
        }
        _ajarAmount = 1f;
    }

    // ------------------------------------------------------------------ the figure in the glass

    // The glass always shows some part of the room, wherever the player stands: he takes his place in that part, as close
    // to their back as the furniture allows, beside their own place in the mirror rather than behind it.
    private bool TryFindSpot(out Vector3 spot, out Vector3 from)
    {
        spot = from = Vector3.zero;
        if (_mirror == null) _mirror = _surface.GetComponent<PlanarMirror>();
        if (_mirror == null) return false;

        Vector3 n = MirrorNormal;
        Vector3 side = Vector3.Cross(Vector3.up, n);
        Vector3 eye = _cam.transform.position;
        float floor = HouseMap.FloorY(HouseRoom.Grandfather);
        float eyeOut = Mathf.Max(0.3f, Vector3.Dot(eye - _glass.position, n));
        float eyeAlong = Vector3.Dot(eye - _glass.position, side);
        float best = float.MaxValue;
        for (float away = 0.4f; away <= 3.8f; away += 0.2f)
        {
            for (float along = -2.8f; along <= 2.8f; along += 0.2f)
            {
                Vector3 p = _glass.position + n * away + side * along;
                p.y = floor;
                float near = FlatDistance(p, _player.position);
                if (near < NearestToPlayer || near > 3.5f) continue;
                if (!_mirror.Shows(eye, p + Vector3.up * 1.55f, 0.12f) || !_mirror.Shows(eye, p + Vector3.up * 1.05f, 0.05f)) continue;

                float score = near;
                if (away < eyeOut) score += 1.5f;   // beside them rather than behind
                if (!_mirror.Shows(eye, p + Vector3.up * 1.4f, 0.26f)) score += 1.2f;   // an arm behind the frame
                // Their own place in the glass is straight ahead: a figure within its shoulders would be hidden by it.
                float beside = Mathf.Abs(along - eyeAlong) / (eyeOut + away), shoulders = 0.32f / (2f * eyeOut) + 0.2f / (eyeOut + away);
                if (beside < shoulders) score += 1f;
                if (score >= best || !FitsInRoom(p, HouseRoom.Grandfather)) continue;

                best = score;
                spot = p;
                Vector3 start = p + side * (Mathf.Sign(along - eyeAlong) * 0.55f);
                from = FitsInRoom(start, HouseRoom.Grandfather) ? start : p + n * 0.35f;
                if (!FitsInRoom(from, HouseRoom.Grandfather)) from = p;
            }
        }
        return best < float.MaxValue;
    }

    // Where the player's eyes are in the mirror, as somebody in the room sees them.
    private Vector3 EyeInTheGlass()
    {
        Vector3 eye = _cam.transform.position;
        Vector3 n = MirrorNormal;
        return eye - 2f * Vector3.Dot(eye - _glass.position, n) * n;
    }

    private bool LookingAtMirror()
    {
        if (!InControl) return false;
        Vector3 to = _glass.position - _cam.transform.position;
        return to.magnitude < 5f && Vector3.Dot(MirrorNormal, -to) > 0.1f && Vector3.Angle(_cam.transform.forward, to) < 35f;
    }

    // More than about a hundred degrees away from facing the glass.
    private bool TurnedAway()
    {
        Vector3 look = _cam.transform.forward;
        look.y = 0f;
        return look.sqrMagnitude > 0.01f && Vector3.Dot(look.normalized, MirrorNormal) > 0.2f;
    }

    private Transform ShowInGlass(Vector3 from, Vector3 spot, Vector3 facing)
    {
        GameObject body = _actors.Get(EncounterActorId.Frozen);
        if (body == null) return null;
        // Before it is switched on, so the eye never catches it.
        MoveToMirrorLayer(body, LayerMask.NameToLayer(HandMirror.LayerName));
        Transform figure = _actors.Show(EncounterActorId.Frozen, from, facing);
        if (figure == null)
        {
            RestoreLayers();
            return null;
        }
        _figureShown = true;
        _actors.SetAnimationSpeed(EncounterActorId.Frozen, 1f);

        Transform cam = _surface.Find("MirrorReflectionCam");
        _mirrorCam = cam != null ? cam.GetComponent<Camera>() : null;
        if (_mirrorCam != null && _faceLightIntensity > 0f)
        {
            if (_faceLight == null) _faceLight = BuildFaceLight();
            _faceLight.intensity = _faceLightIntensity;
            _faceLight.transform.position = spot + facing * 0.55f + Vector3.Cross(Vector3.up, facing) * 0.3f + Vector3.up * 1.25f;
            HookRendering(true);
        }
        return figure;
    }

    private Light BuildFaceLight()
    {
        GameObject host = new GameObject("MirrorPieceFaceLight");
        host.transform.SetParent(transform, false);
        Light light = host.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 2f;
        light.color = new Color(0.62f, 0.72f, 0.9f);
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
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
            if (_faceLight != null) _faceLight.enabled = false;
        }
    }

    // The light exists only while the tall mirror renders, so nothing glows in the room itself.
    private void OnBeginCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering == _mirrorCam && _faceLight != null) _faceLight.enabled = true;
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera rendering)
    {
        if (rendering == _mirrorCam && _faceLight != null) _faceLight.enabled = false;
    }

    private void MoveToMirrorLayer(GameObject root, int layer)
    {
        RestoreLayers();
        Transform[] parts = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < parts.Length; i++)
        {
            _layered.Add(parts[i]);
            _layers.Add(parts[i].gameObject.layer);
            parts[i].gameObject.layer = layer;
        }
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            _shadowed.Add(renderers[i]);
            _shadowModes.Add(renderers[i].shadowCastingMode);
            renderers[i].shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private void RestoreLayers()
    {
        for (int i = 0; i < _layered.Count; i++)
            if (_layered[i] != null) _layered[i].gameObject.layer = _layers[i];
        for (int i = 0; i < _shadowed.Count; i++)
            if (_shadowed[i] != null) _shadowed[i].shadowCastingMode = _shadowModes[i];
        _layered.Clear();
        _layers.Clear();
        _shadowed.Clear();
        _shadowModes.Clear();
    }

    private void HideFigure()
    {
        if (_figureShown && _actors != null && !HuntDirector.IsHunting) _actors.Hide(EncounterActorId.Frozen);
        _figureShown = false;
        RestoreLayers();
        HookRendering(false);
    }

    // ------------------------------------------------------------------ the corridor

    private bool TryFarEnd(out Vector3 spot)
    {
        spot = Vector3.zero;
        float best = 0f;
        float floor = HouseMap.FloorY(HouseRoom.Corridor);
        for (int x = 0; x < CorridorX.Length; x++)
        {
            for (int z = 0; z < CorridorZ.Length; z++)
            {
                Vector3 p = HouseMap.ToWorld(new Vector3(CorridorX[x], 0f, CorridorZ[z]));
                p.y = floor;
                float distance = FlatDistance(p, _player.position);
                if (distance < 3f || !FitsInRoom(p, HouseRoom.Corridor)) continue;
                // A spot with a clear line from the player always wins over a hidden one.
                float score = distance + (LineClear(_cam.transform.position, p + Vector3.up * 1.4f) ? 100f : 0f);
                if (score <= best) continue;
                best = score;
                spot = p;
            }
        }
        return best > 0f;
    }

    private static bool FitsInRoom(Vector3 floor, HouseRoom room) =>
        HouseMap.RoomAt(floor + Vector3.up * 0.1f) == room
        && !Physics.CheckCapsule(floor + Vector3.up * 0.4f, floor + Vector3.up * 1.47f, 0.28f, ~0, QueryTriggerInteraction.Ignore);

    private bool Sees(Vector3 point)
    {
        Vector3 v = _cam.WorldToViewportPoint(point);
        return v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f && LineClear(_cam.transform.position, point);
    }

    private bool LineClear(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float distance = d.magnitude;
        if (distance < 0.05f) return true;
        int n = Physics.RaycastNonAlloc(from, d / distance, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!_hits[i].transform.IsChildOf(_player)) return false;
        return true;
    }

    // ------------------------------------------------------------------ light, directors, end

    private IEnumerator Dip(float seconds, bool hideFigure)
    {
        if (GameSettings.ReducedFlashing) seconds *= 1.4f;
        if (_flashlight != null)
        {
            _torchCut |= _flashlight.IsOn;
            _flashlight.Suppress(seconds);
        }
        if (hideFigure) HideFigure();
        float end = Time.time + seconds;
        while (Time.time < end) yield return null;
        RestoreTorch();
    }

    private void RestoreTorch()
    {
        if (!_torchCut) return;
        _torchCut = false;
        if (_flashlight == null || HideSpot.IsPlayerHidden || Flashback1985Director.IsRunning) return;
        if (_input != null && (_input.HasLock("door_death") || _input.HasLock("hunt_thrown") || _input.HasLock("ending"))) return;
        _flashlight.SetOn(true);
    }

    private IEnumerator Wait(float seconds)
    {
        float until = _played + seconds;
        while (_played < until) yield return null;
    }

    private void HoldDirectors()
    {
        if (_directorsHeld) return;
        _directorsHeld = true;
        _encountersWereEnabled = _encounters != null && _encounters.enabled;
        _huntWasEnabled = _hunt != null && _hunt.enabled;
        if (_encounters != null) _encounters.enabled = false;   // also cuts short an encounter that is running
        if (_hunt != null) _hunt.enabled = false;
    }

    private void ReleaseDirectors()
    {
        if (!_directorsHeld) return;
        _directorsHeld = false;
        if (_encounters != null) _encounters.enabled = _encountersWereEnabled;
        if (_hunt != null) _hunt.enabled = _huntWasEnabled;
    }

    private bool MustAbort() =>
        _player == null || !NightEvents.IsRunning || Flashback1985Director.IsRunning
        || (_input != null && (_input.HasLock("ending") || _input.HasLock("door_death") || _input.HasLock("interrogation")
            || _input.HasLock("flashback_leadin") || _input.HasLock("intro_cinematic")));

    // Undoes everything; safe to call at any point.
    private void End()
    {
        if (!_running) return;
        _running = false;
        StopAllCoroutines();
        _holdingDoor = false;   // the gap itself stays until somebody opens the door
        HideFigure();
        RestoreTorch();
        if (_flashlight != null) _flashlight.SetFlickerSource(FlickerId, 0f);
        if (_hands != null) _hands.SetFearSource(FearId, 0f);
        ReleaseDirectors();
        NightManager.MirrorPieceOwnsAct3 = false;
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
