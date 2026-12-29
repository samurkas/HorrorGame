using UnityEngine;

/// <summary>
/// What makes the Karakoncolos figure feel wrong rather than merely ugly. Sits on every creature instance
/// (set up by MonsterBuilder) and layers on top of its looping animation:
///  - stutter: the animation freezes for a heartbeat, then snaps forward too fast, like a bad film reel;
///  - twitches: the head jerks sideways and settles, the jaw slowly hangs open further than a jaw should;
///  - eyeshine: the eyes are two dull embers until the flashlight beam crosses them, then they flare red
///    like an animal's at the roadside.
/// Lunge() switches it to the attack used by the door death: no stutter, eyes burning, jaw wide.
/// </summary>
public class MonsterPresence : MonoBehaviour
{
    [Header("Rig (set by MonsterBuilder)")]
    [SerializeField] private Animator _animator;
    [SerializeField] private Transform _skull;
    [SerializeField] private Transform _jaw;
    [SerializeField] private Renderer[] _eyes;

    [Header("Stutter")]
    [SerializeField] private Vector2 _stutterEvery = new Vector2(2.2f, 5.5f);
    [SerializeField] private Vector2 _freezeSeconds = new Vector2(0.12f, 0.5f);
    [SerializeField] private float _snapSpeed = 2.2f;

    [Header("Head")]
    [SerializeField] private Vector2 _twitchEvery = new Vector2(1.4f, 4f);
    [SerializeField] private float _twitchDegrees = 24f;
    [SerializeField, Tooltip("Degrees the jaw hangs open at most, on its own slow cycle.")]
    private float _jawDegrees = 22f;
    [SerializeField] private Vector3 _jawAxis = Vector3.right;

    [Header("Eyes")]
    [SerializeField] private Color _eyeColor = new Color(1f, 0.12f, 0.04f);
    [SerializeField] private float _eyeIdle = 0.18f;
    [SerializeField] private float _eyeLit = 2.4f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static Flashlight _flashlight;
    private MaterialPropertyBlock _block;
    private int _mirrorOnlyLayer = -1;
    private float _nextStutter;
    private float _freezeUntil;
    private float _snapUntil;
    private float _nextTwitch;
    private Quaternion _twitch = Quaternion.identity;
    private float _jawPhase;
    private float _eye;
    private bool _lunging;

    public Transform Skull => _skull;

    private void OnEnable()
    {
        _block ??= new MaterialPropertyBlock();
        _nextStutter = Time.time + Random.Range(_stutterEvery.x, _stutterEvery.y);
        _nextTwitch = Time.time + Random.Range(_twitchEvery.x, _twitchEvery.y);
        _jawPhase = Random.value * 10f;
        _eye = _eyeIdle;
        _lunging = false;
        if (_animator != null) _animator.speed = 1f;
        if (_flashlight == null) _flashlight = FindAnyObjectByType<Flashlight>();
        _mirrorOnlyLayer = LayerMask.NameToLayer(HandMirror.LayerName);
    }

    /// <summary>The attack: steady, fast motion, burning eyes and the jaw dropping open.</summary>
    public void Lunge()
    {
        _lunging = true;
        if (_animator != null) _animator.speed = 1.7f;
        _eye = _eyeLit * 1.2f;
    }

    private void Update()
    {
        float now = Time.time;
        if (!_lunging && _animator != null)
        {
            if (now >= _nextStutter)
            {
                _freezeUntil = now + Random.Range(_freezeSeconds.x, _freezeSeconds.y);
                _snapUntil = _freezeUntil + 0.22f;
                _nextStutter = _snapUntil + Random.Range(_stutterEvery.x, _stutterEvery.y);
            }
            _animator.speed = now < _freezeUntil ? 0f : now < _snapUntil ? _snapSpeed : 1f;
        }

        if (!_lunging && now >= _nextTwitch)
        {
            _nextTwitch = now + Random.Range(_twitchEvery.x, _twitchEvery.y);
            _twitch = Quaternion.Euler(Random.Range(-0.4f, 0.4f) * _twitchDegrees, Random.Range(-1f, 1f) * _twitchDegrees,
                                       Random.Range(-1f, 1f) * _twitchDegrees);
        }
        // A twitch snaps in at once and creeps back out.
        _twitch = Quaternion.Slerp(_twitch, Quaternion.identity, 1f - Mathf.Exp(-2.2f * Time.deltaTime));

        UpdateEyes();
    }

    private void LateUpdate()
    {
        if (_skull != null) _skull.localRotation = _skull.localRotation * _twitch;
        if (_jaw != null)
        {
            _jawPhase += Time.deltaTime * 0.35f;
            float open = _lunging ? 1.25f : Mathf.Pow(Mathf.Clamp01(Mathf.PerlinNoise(_jawPhase, 7.3f) * 1.6f - 0.35f), 2f);
            _jaw.localRotation = _jaw.localRotation * Quaternion.AngleAxis(open * _jawDegrees, _jawAxis);
        }
    }

    private void UpdateEyes()
    {
        if (_eyes == null || _eyes.Length == 0) return;
        float target = _lunging ? _eyeLit * 1.2f : _eyeIdle;
        if (!_lunging)
        {
            if (_flashlight != null && _flashlight.IsOn && _flashlight.Beam != null && _eyes[0] != null)
            {
                Light beam = _flashlight.Beam;
                Vector3 to = _eyes[0].transform.position - beam.transform.position;
                float dist = to.magnitude;
                if (dist < beam.range && Vector3.Angle(beam.transform.forward, to) < beam.spotAngle * 0.5f)
                    target = _eyeLit * Mathf.Lerp(1f, 0.45f, dist / beam.range);
            }

            HandMirror mirror = HandMirror.Instance;
            if (mirror != null && mirror.IsRaised && !IsScriptedMirror(mirror) && TryShowEyesInMirror(mirror, out float mirrorDist))
            {
                float range = _flashlight != null && _flashlight.Beam != null ? _flashlight.Beam.range : 22f;
                if (mirrorDist < range)
                    target = Mathf.Max(target, _eyeLit * Mathf.Lerp(1f, 0.45f, mirrorDist / range));
                mirror.ReportMonsterSeen();
            }
        }
        _eye = Mathf.Lerp(_eye, target, 1f - Mathf.Exp(-Time.deltaTime * (target > _eye ? 14f : 3f)));
        _block.SetColor(BaseColorId, _eyeColor * _eye);
        for (int i = 0; i < _eyes.Length; i++)
            if (_eyes[i] != null) _eyes[i].SetPropertyBlock(_block);
    }

    private bool IsScriptedMirror(HandMirror mirror) =>
        CellarSetPiece.IsLeadingIn
        || NightManager.MirrorPieceOwnsAct3
        || mirror.Level > 0.001f
        || (_mirrorOnlyLayer >= 0 && (gameObject.layer == _mirrorOnlyLayer || (_eyes[0] != null && _eyes[0].gameObject.layer == _mirrorOnlyLayer)));

    private bool TryShowEyesInMirror(HandMirror mirror, out float distance)
    {
        for (int i = 0; i < _eyes.Length; i++)
            if (_eyes[i] != null && mirror.Shows(_eyes[i].transform.position, transform, out distance))
                return true;
        distance = 0f;
        return false;
    }
}
