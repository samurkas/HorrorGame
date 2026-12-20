using UnityEngine;

/// <summary>
/// A far-off man, seen only through the living-room window, breaking the frozen ground with a pickaxe by
/// lantern light where the village buried Yusuf's empty coffin. It keeps digging while ignored. Stare at it
/// long enough (through the glass) and it stops, plants the pickaxe, turns its head to the house - further than
/// a neck should - and only then the body follows. Look away and it is gone: only the pit and the lantern
/// remain, until it comes back to dig some minutes later. No sound: the house keeps it silent.
/// The body is a skinned character driven by an Animator (Dig / Rest / Stand); this script layers the
/// forward bend of the strike, the pickaxe between the hands and the head turn on top in LateUpdate.
/// </summary>
public class WindowGraveDigger : MonoBehaviour
{
    private enum State { Digging, Noticing, Watching, Gone }

    [Header("Rig (set by GraveDiggerBuilder)")]
    [SerializeField] private Transform _figure;      // holder; its forward is the way the man faces, yaw turns it
    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _spine1;
    [SerializeField] private Transform _spine2;
    [SerializeField] private Transform _neck;
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _handL;
    [SerializeField] private Transform _handR;
    [SerializeField] private Transform _tool;        // pickaxe pivot at the grip, +Y along the handle, +Z along the head
    [SerializeField] private Transform _toolTip;     // where the blade bites, for the chips of frozen earth
    [SerializeField] private GameObject _eyeGlints;
    [SerializeField] private Transform _lookTarget;  // chest height point used for the stare test
    [SerializeField] private ParticleSystem _dirt;
    [SerializeField] private Light _lantern;

    [Header("Stare")]
    [SerializeField, Tooltip("Seconds of looking at it (through a window) before it notices.")]
    private float _stareSeconds = 6f;
    [SerializeField, Tooltip("How close to the centre of view counts as looking at it, in degrees.")]
    private float _lookAngle = 5f;
    [SerializeField] private float _maxDistance = 45f;
    [SerializeField, Tooltip("Seconds it keeps watching after the player looks away, before it vanishes.")]
    private float _vanishAfterLookAway = 1.4f;
    [SerializeField] private Vector2 _returnSeconds = new Vector2(150f, 260f);
    [SerializeField, Tooltip("Acts in which it appears (story nights 1-11; gone for the final questioning).")]
    private int _lastAct = 4;
    [SerializeField] private string _seenFlag = "seen_grave_digger";

    [Header("Motion")]
    [SerializeField, Tooltip("Extra forward bend at the bottom of each stroke, degrees, so the swing bites the ground.")]
    private float _strikeBend = 52f;
    [SerializeField] private float _restBend = 12f;
    [SerializeField, Range(0f, 1f), Tooltip("Normalized time in the dig clip where the blade hits.")]
    private float _impactPhase = 0.32f;
    [SerializeField, Range(0f, 1f), Tooltip("Chance after each stroke to stop and clear the pit by hand.")]
    private float _restChance = 0.22f;
    [SerializeField, Tooltip("How far the head alone turns before the body follows, degrees. Past what a neck should.")]
    private float _maxHeadYaw = 105f;

    private static readonly int DigHash = Animator.StringToHash("Dig");
    private static readonly int RestHash = Animator.StringToHash("Rest");
    private static readonly int StandHash = Animator.StringToHash("Stand");

    private Camera _cam;
    private TensionDirector _tension;
    private IndoorVolume[] _indoors;
    private State _state = State.Digging;
    private float _stare;
    private float _stateTime;
    private float _lookAwayTime;
    private float _returnAt;
    private float _checkTimer;
    private bool _looking;
    private float _baseYaw;
    private float _homeYaw;
    private float _lanternBase;
    private float _lastPhase;
    private float _bendWeight = 1f;   // 1 while digging, eases to 0 when it straightens
    private float _headWeight;        // 0 = animated head, 1 = locked on the house
    private float _tilt;              // slow sideways tilt of the head while it watches
    private float _toolPlanted;       // 0 = swung between both hands, 1 = leaning on it, blade down
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    private void Start()
    {
        _cam = Camera.main;
        _tension = FindAnyObjectByType<TensionDirector>();
        _indoors = FindObjectsByType<IndoorVolume>(FindObjectsSortMode.None);
        if (_figure != null) _baseYaw = _homeYaw = _figure.eulerAngles.y;
        if (_lantern != null) _lanternBase = _lantern.intensity;
        if (_eyeGlints != null) _eyeGlints.SetActive(false);
        if (_animator != null)
        {
            _animator.Play(DigHash, 0, Random.value);
            _animator.applyRootMotion = false;
        }
    }

    private void Update()
    {
        bool allowed = NightEvents.CurrentAct <= _lastAct;
        if (!allowed)
        {
            if (_figure != null && _figure.gameObject.activeSelf) _figure.gameObject.SetActive(false);
            return;
        }

        _checkTimer -= Time.deltaTime;
        if (_checkTimer <= 0f)
        {
            _checkTimer = 0.1f;
            // It belongs to the view from inside. Step out into the yard and there is nobody out there.
            if (_state != State.Gone && !CameraIndoors()) { Enter(State.Gone); _returnAt = Time.time + 4f; }
            _looking = _state != State.Gone && IsWatchedThroughWindow();
        }

        _stateTime += Time.deltaTime;
        switch (_state)
        {
            case State.Digging:
                TickDigging();
                _stare = _looking ? _stare + Time.deltaTime : Mathf.Max(0f, _stare - Time.deltaTime * 0.5f);
                if (_stare >= _stareSeconds) Enter(State.Noticing);
                break;

            case State.Noticing:
                // Straighten and lean on the pickaxe; the head comes round first, the body only after.
                _bendWeight = Mathf.MoveTowards(_bendWeight, 0f, Time.deltaTime * 1.6f);
                _toolPlanted = Mathf.MoveTowards(_toolPlanted, 1f, Time.deltaTime * 1.4f);
                _headWeight = Smooth((_stateTime - 0.5f) / 1.6f);
                TurnTowardCamera(Smooth((_stateTime - 2.6f) / 2.2f));
                if (_stateTime > 5f) Enter(State.Watching);
                break;

            case State.Watching:
                TurnTowardCamera(1f);
                _headWeight = 1f;
                _tilt = Mathf.MoveTowards(_tilt, 1f, Time.deltaTime * 0.25f);
                _lookAwayTime = _looking ? 0f : _lookAwayTime + Time.deltaTime;
                if (_lookAwayTime > _vanishAfterLookAway) Enter(State.Gone);
                break;

            case State.Gone:
                if (_lantern != null) _lantern.intensity = Mathf.MoveTowards(_lantern.intensity, _lanternBase * 0.55f, Time.deltaTime * 0.4f);
                // Come back only while the player is inside and nobody is watching the spot.
                if (Time.time >= _returnAt && CameraIndoors() && !IsWatchedThroughWindow()) Enter(State.Digging);
                break;
        }
        if (_lantern != null && _state != State.Gone)
            _lantern.intensity = _lanternBase * (0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 1.7f, 3.1f));
    }

    private void TickDigging()
    {
        _bendWeight = Mathf.MoveTowards(_bendWeight, 1f, Time.deltaTime);
        _toolPlanted = Mathf.MoveTowards(_toolPlanted, 0f, Time.deltaTime * 2f);
        _headWeight = Mathf.MoveTowards(_headWeight, 0f, Time.deltaTime);
        if (_animator == null) return;

        AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
        if (_animator.IsInTransition(0)) { _lastPhase = 0f; return; }
        if (info.shortNameHash == DigHash)
        {
            float phase = Mathf.Repeat(info.normalizedTime, 1f);
            if (_lastPhase < _impactPhase && phase >= _impactPhase) Bite();
            // End of a stroke: now and then it stops to clear the pit by hand, like a tired man would.
            if (phase < _lastPhase && Random.value < _restChance) _animator.CrossFadeInFixedTime(RestHash, 0.35f);
            _lastPhase = phase;
        }
        else if (info.shortNameHash == RestHash && info.normalizedTime >= 0.95f)
        {
            _animator.CrossFadeInFixedTime(DigHash, 0.4f);
            _lastPhase = 0f;
        }
        else if (info.shortNameHash == StandHash)
        {
            _animator.CrossFadeInFixedTime(DigHash, 0.5f);
            _lastPhase = 0f;
        }
    }

    private void Bite()
    {
        if (_dirt == null) return;
        if (_toolTip != null) _dirt.transform.position = _toolTip.position;
        _dirt.Emit(12);
    }

    private void Enter(State next)
    {
        _state = next;
        _stateTime = 0f;
        _lookAwayTime = 0f;
        switch (next)
        {
            case State.Digging:
                _stare = 0f;
                _tilt = 0f;
                _headWeight = 0f;
                if (_figure != null)
                {
                    _figure.gameObject.SetActive(true);
                    _figure.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
                }
                _baseYaw = _homeYaw;
                if (_animator != null) _animator.Play(DigHash, 0, Random.value);
                if (_eyeGlints != null) _eyeGlints.SetActive(false);
                break;
            case State.Noticing:
                GameFlags.Set(_seenFlag);
                if (_tension != null) _tension.AddFright(0.18f);
                _baseYaw = _figure != null ? _figure.eulerAngles.y : _homeYaw;
                if (_animator != null) _animator.CrossFadeInFixedTime(StandHash, 0.6f);
                break;
            case State.Watching:
                if (_eyeGlints != null) _eyeGlints.SetActive(true);   // the lantern catches its eyes
                break;
            case State.Gone:
                if (_figure != null) _figure.gameObject.SetActive(false);
                if (_eyeGlints != null) _eyeGlints.SetActive(false);
                _returnAt = Time.time + Random.Range(_returnSeconds.x, _returnSeconds.y);
                break;
        }
    }

    // ------------------------------------------------------------------ pose layers (after the Animator)

    private void LateUpdate()
    {
        if (_figure == null || !_figure.gameObject.activeInHierarchy) return;
        Vector3 right = _figure.right;

        // 1) Bend into the stroke: the library swing is a level chop; tipping the spine forward at the
        //    bottom of the swing drives the blade into the pit instead of a tree.
        float bend = _restBend;
        if (_animator != null && !_animator.IsInTransition(0))
        {
            AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == DigHash)
            {
                float x = Mathf.Repeat(info.normalizedTime - _impactPhase + 0.5f, 1f) - 0.5f;
                bend = Mathf.Lerp(_restBend, _strikeBend, Mathf.Exp(-(x * x) / (2f * 0.13f * 0.13f)));
            }
        }
        bend *= _bendWeight;
        if (_spine1 != null) _spine1.rotation = Quaternion.AngleAxis(bend * 0.55f, right) * _spine1.rotation;
        if (_spine2 != null) _spine2.rotation = Quaternion.AngleAxis(bend * 0.45f, right) * _spine2.rotation;

        // 2) Head toward the house, relative to where the body faces, so the neck does the turning first.
        if (_headWeight > 0.001f && _cam != null && _head != null)
        {
            Vector3 to = _cam.transform.position - _head.position;
            to.y = 0f;
            Vector3 fwd = _figure.forward;
            fwd.y = 0f;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(fwd, to, Vector3.up), -_maxHeadYaw, _maxHeadYaw) * _headWeight;
            if (_neck != null) _neck.rotation = Quaternion.AngleAxis(yaw * 0.35f, Vector3.up) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(yaw * (_neck != null ? 0.65f : 1f), Vector3.up) * _head.rotation;
            if (_tilt > 0f)
            {
                Vector3 look = Quaternion.AngleAxis(yaw, Vector3.up) * fwd;
                _head.rotation = Quaternion.AngleAxis(14f * Smooth(_tilt), look) * _head.rotation;
            }
        }

        // 3) The pickaxe: swung between both hands, or leaned on, blade on the ground, by the right hand.
        if (_tool != null && _handL != null && _handR != null)
        {
            Vector3 hl = _handL.position, hr = _handR.position;
            Vector3 swingDir = (hr - hl).sqrMagnitude > 1e-4f ? (hr - hl).normalized : Vector3.up;
            Vector3 swingGrip = hl - swingDir * 0.06f;
            // Leaning: handle from the right hand straight down to the ground, blade at the bottom.
            Vector3 plantDir = Vector3.down;
            Vector3 plantGrip = hr + Vector3.up * 0.04f;
            float k = Smooth(_toolPlanted);
            Vector3 dir = Vector3.Slerp(swingDir, plantDir, k).normalized;
            Vector3 grip = Vector3.Lerp(swingGrip, plantGrip, k);
            Vector3 side = Vector3.Cross(dir, right);
            if (side.sqrMagnitude < 1e-4f) side = _figure.forward;
            _tool.SetPositionAndRotation(grip, Quaternion.LookRotation(side.normalized, dir));
        }
    }

    // ------------------------------------------------------------------ looking

    private bool CameraIndoors()
    {
        if (_cam == null || _indoors == null || _indoors.Length == 0) return true;
        Vector3 p = _cam.transform.position;
        for (int i = 0; i < _indoors.Length; i++)
            if (_indoors[i] != null && _indoors[i].Contains(p)) return true;
        return false;
    }

    /// <summary>
    /// True when the camera looks almost straight at the figure with nothing solid and visible in between:
    /// from inside the house that only happens through the opened living-room window (the pane itself is
    /// too thin for a raycast to hit, its bars are thin enough to ignore).
    /// </summary>
    private bool IsWatchedThroughWindow()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return false; }
        Transform target = _lookTarget != null ? _lookTarget : transform;
        Vector3 eye = _cam.transform.position;
        Vector3 to = target.position - eye;
        float dist = to.magnitude;
        if (dist > _maxDistance || dist < 1f) return false;
        if (Vector3.Angle(_cam.transform.forward, to) > _lookAngle) return false;

        int n = Physics.RaycastNonAlloc(eye, to / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (c.transform.IsChildOf(transform)) continue;
            Renderer r = c.GetComponent<Renderer>();
            if (r == null || !r.enabled) continue;          // invisible boundaries do not block sight
            string name = c.name;
            if (name == "Glass" || name == "BarV" || name == "BarH") continue;
            return false;                                    // a wall, a door, the player's own hands...
        }
        return true;
    }

    private void TurnTowardCamera(float k)
    {
        if (_figure == null || _cam == null) return;
        Vector3 d = _cam.transform.position - _figure.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        float face = Quaternion.LookRotation(d).eulerAngles.y;
        _figure.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_baseYaw, face, k), 0f);
    }

    private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
