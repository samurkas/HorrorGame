using UnityEngine;

/// <summary>
/// A far-off figure, seen only through the living-room window, digging by lantern light where the village
/// buried Yusuf's empty coffin. It keeps digging while ignored. Stare at it long enough (through the glass)
/// and it stops, straightens and slowly turns to face the house. Look away and it is gone: only the pit and
/// the lantern remain, until it comes back to dig some minutes later. No sound: the house keeps it silent.
/// </summary>
public class WindowGraveDigger : MonoBehaviour
{
    private enum State { Digging, Noticing, Watching, Gone }

    [Header("Rig (set by GraveDiggerBuilder)")]
    [SerializeField] private Transform _figure;      // root of the body; yaw turns it toward the house
    [SerializeField] private Transform _hips;        // bends forward while digging
    [SerializeField] private Transform _arms;        // shoulder pivot holding the shovel
    [SerializeField] private Transform _head;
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
    [SerializeField] private float _digCycle = 2.6f;

    private Camera _cam;
    private TensionDirector _tension;
    private IndoorVolume[] _indoors;
    private State _state = State.Digging;
    private float _stare;
    private float _cycle;
    private float _stateTime;
    private float _lookAwayTime;
    private float _returnAt;
    private float _checkTimer;
    private bool _looking;
    private float _baseYaw;
    private float _homeYaw;
    private float _lanternBase;
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    private void Start()
    {
        _cam = Camera.main;
        _tension = FindAnyObjectByType<TensionDirector>();
        _indoors = FindObjectsByType<IndoorVolume>(FindObjectsSortMode.None);
        if (_figure != null) _baseYaw = _homeYaw = _figure.eulerAngles.y;
        if (_lantern != null) _lanternBase = _lantern.intensity;
        _cycle = Random.value * _digCycle;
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
                AnimateDig();
                _stare = _looking ? _stare + Time.deltaTime : Mathf.Max(0f, _stare - Time.deltaTime * 0.5f);
                if (_stare >= _stareSeconds) Enter(State.Noticing);
                break;

            case State.Noticing:   // straighten, plant the shovel, turn toward the house
                AnimateStraighten(Mathf.Clamp01(_stateTime / 1.2f));
                TurnTowardCamera(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_stateTime - 0.8f) / 2.2f)));
                if (_stateTime > 3f) Enter(State.Watching);
                break;

            case State.Watching:
                TurnTowardCamera(1f);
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

    private void Enter(State next)
    {
        _state = next;
        _stateTime = 0f;
        _lookAwayTime = 0f;
        switch (next)
        {
            case State.Digging:
                _stare = 0f;
                if (_figure != null)
                {
                    _figure.gameObject.SetActive(true);
                    _figure.rotation = Quaternion.Euler(0f, _homeYaw, 0f);
                }
                _baseYaw = _homeYaw;
                break;
            case State.Noticing:
                GameFlags.Set(_seenFlag);
                if (_tension != null) _tension.AddFright(0.18f);
                _baseYaw = _figure != null ? _figure.eulerAngles.y : _homeYaw;
                break;
            case State.Gone:
                if (_figure != null) _figure.gameObject.SetActive(false);
                _returnAt = Time.time + Random.Range(_returnSeconds.x, _returnSeconds.y);
                break;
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

    // ------------------------------------------------------------------ motion

    private void AnimateDig()
    {
        _cycle += Time.deltaTime;
        if (_cycle >= _digCycle)
        {
            _cycle -= _digCycle;
            // Every few strokes it rests a beat, like a tired man would.
            if (Random.value < 0.22f) _cycle -= Random.Range(1.2f, 2.4f);
        }
        float t = Mathf.Clamp01(_cycle / _digCycle);

        // 0-0.35 drive the blade down, 0.35-0.6 lever and lift, 0.6-0.75 toss to the side, rest return.
        float bend, arms, twist;
        if (t < 0.35f) { float k = Smooth(t / 0.35f); bend = Mathf.Lerp(12f, 38f, k); arms = Mathf.Lerp(-20f, 55f, k); twist = 0f; }
        else if (t < 0.6f) { float k = Smooth((t - 0.35f) / 0.25f); bend = Mathf.Lerp(38f, 22f, k); arms = Mathf.Lerp(55f, 15f, k); twist = 0f; }
        else if (t < 0.75f) { float k = Smooth((t - 0.6f) / 0.15f); bend = 22f; arms = Mathf.Lerp(15f, -35f, k); twist = Mathf.Lerp(0f, 55f, k); }
        else { float k = Smooth((t - 0.75f) / 0.25f); bend = Mathf.Lerp(22f, 12f, k); arms = Mathf.Lerp(-35f, -20f, k); twist = Mathf.Lerp(55f, 0f, k); }

        if (_hips != null) _hips.localRotation = Quaternion.Euler(bend, twist, 0f);
        if (_arms != null) _arms.localRotation = Quaternion.Euler(arms, 0f, 0f);
        if (_head != null) _head.localRotation = Quaternion.Euler(10f, 0f, 0f);

        if (_dirt != null && t >= 0.7f && t - Time.deltaTime / _digCycle < 0.7f) _dirt.Emit(14);
    }

    private void AnimateStraighten(float k)
    {
        k = Smooth(k);
        if (_hips != null) _hips.localRotation = Quaternion.Slerp(_hips.localRotation, Quaternion.Euler(2f, 0f, 0f), k);
        if (_arms != null) _arms.localRotation = Quaternion.Slerp(_arms.localRotation, Quaternion.Euler(8f, 0f, 0f), k);
        if (_head != null) _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(-4f, 0f, 0f), k);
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
