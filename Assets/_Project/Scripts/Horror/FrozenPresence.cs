using UnityEngine;

/// <summary>
/// The body language of the Frozen (forty winters in the snow), layered over whatever the model is doing: a slow
/// breathing sway, a head that turns toward the player late and too far, a shiver that comes in fits, and never a
/// blink. With retargeted clips the legs come from the animator; without them the arms are brought down from the
/// T-pose once and he shuffles by hips and legs. It reads its own movement, so whoever moves him gets the walk.
/// Set up by ActorBuilder.
/// </summary>
public class FrozenPresence : MonoBehaviour
{
    private const int Spine = 0, Chest = 1, Neck = 2, Head = 3, LeftArm = 4, RightArm = 5,
        LeftThigh = 6, LeftCalf = 7, RightThigh = 8, RightCalf = 9, Count = 10;

    private static readonly int PaceId = Animator.StringToHash("Pace");
    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int WalkState = Animator.StringToHash("Walk");

    [Header("Animation (set by ActorBuilder)")]
    [SerializeField] private Animator _animator;
    [SerializeField] private bool _hasClips;
    [SerializeField, Tooltip("Ground speed the walk clip was made for.")] private float _walkClipSpeed = 0.7f;

    [Header("Bones (set by ActorBuilder)")]
    [SerializeField] private Transform _spine;
    [SerializeField] private Transform _chest;
    [SerializeField] private Transform _neck;
    [SerializeField] private Transform _head;
    [SerializeField] private Transform _leftUpperArm;
    [SerializeField] private Transform _leftForeArm;
    [SerializeField] private Transform _leftHand;
    [SerializeField] private Transform _rightUpperArm;
    [SerializeField] private Transform _rightForeArm;
    [SerializeField] private Transform _rightHand;
    [SerializeField] private Transform _leftThigh;
    [SerializeField] private Transform _leftCalf;
    [SerializeField] private Transform _rightThigh;
    [SerializeField] private Transform _rightCalf;

    [Header("Feel")]
    [SerializeField] private float _stoopDegrees = 9f;
    [SerializeField, Tooltip("How far past the player the head goes (1 = exactly at them).")] private float _overTurn = 1.35f;
    [SerializeField] private float _maxHeadYaw = 115f;
    [SerializeField, Tooltip("Within this distance (m) the bowed head comes up, slowly, until he looks the player in the eye.")]
    private float _stareDistance = 5.5f;
    [SerializeField] private float _stareSeconds = 1.8f;
    [SerializeField] private float _shiverDegrees = 1.3f;
    [SerializeField] private float _stride = 0.36f;

    /// <summary>
    /// Set by an encounter that wants the head itself, in degrees from straight ahead: he stops looking for the player.
    /// Cleared every time he is shown.
    /// </summary>
    public float? HeadYaw { get; set; }

    /// <summary>
    /// A point he looks for instead of the player, for instance the player's eyes in a mirror. Cleared every time he is shown.
    /// </summary>
    public System.Func<Vector3> LookAt { get; set; }

    public Transform HeadBone => _head;

    private readonly Transform[] _bones = new Transform[Count];
    private readonly Quaternion[] _base = new Quaternion[Count];
    private readonly Quaternion[] _written = new Quaternion[Count];

    private Transform _viewer;
    private Vector3 _lastPosition;
    private float _speed;
    private float _phase;
    private float _seed;
    private float _wantYaw;
    private float _yaw;
    private float _yawVelocity;
    private float _nextLookAt;
    private bool _walking;
    private Vector3 _faceAxis = Vector3.forward;   // where the face points, in the head bone's own space
    private float _stare;

    private void Awake()
    {
        _seed = Random.value * 100f;
        if (_head != null) _faceAxis = Quaternion.Inverse(_head.rotation) * transform.forward;   // the bind pose looks straight ahead
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!_hasClips) _animator.enabled = false;
        }
        if (!_hasClips)
        {
            LowerArm(_leftUpperArm, _leftForeArm, _leftHand);
            LowerArm(_rightUpperArm, _rightForeArm, _rightHand);
        }

        _bones[Spine] = _spine;
        _bones[Chest] = _chest;
        _bones[Neck] = _neck;
        _bones[Head] = _head;
        _bones[LeftArm] = _leftUpperArm;
        _bones[RightArm] = _rightUpperArm;
        _bones[LeftThigh] = _leftThigh;
        _bones[LeftCalf] = _leftCalf;
        _bones[RightThigh] = _rightThigh;
        _bones[RightCalf] = _rightCalf;
        for (int i = 0; i < Count; i++)
            if (_bones[i] != null) _base[i] = _written[i] = _bones[i].localRotation;
    }

    private void OnEnable()
    {
        Camera cam = Camera.main;
        _viewer = cam != null ? cam.transform : null;
        _lastPosition = transform.position;
        _speed = 0f;
        _wantYaw = 0f;
        _yaw = 0f;
        _yawVelocity = 0f;
        _walking = false;
        _stare = 0f;
        _nextLookAt = Time.time + Random.Range(1.2f, 2.8f);
        HeadYaw = null;
        LookAt = null;
    }

    // Arms hang from a T-pose: aim each segment, whatever axes the bones happen to have.
    private void LowerArm(Transform upper, Transform fore, Transform hand)
    {
        if (upper == null || fore == null) return;
        float side = Vector3.Dot(upper.position - transform.position, transform.right) < 0f ? -1f : 1f;
        Aim(upper, fore, transform.right * (side * 0.15f) + Vector3.down + transform.forward * 0.04f);
        if (hand != null) Aim(fore, hand, transform.right * (side * 0.04f) + Vector3.down + transform.forward * 0.24f);
    }

    private static void Aim(Transform bone, Transform child, Vector3 direction) =>
        bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        float now = Time.time;

        Vector3 moved = transform.position - _lastPosition;
        moved.y = 0f;
        _lastPosition = transform.position;
        float speed = moved.magnitude / dt;
        if (speed > 4f) speed = 0f;   // put somewhere else, not walking
        _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-8f * dt));

        if (_hasClips && _animator != null)
        {
            bool walking = _speed > 0.08f;
            if (walking != _walking)
            {
                _walking = walking;
                _animator.CrossFadeInFixedTime(walking ? WalkState : IdleState, 0.45f);
            }
            _animator.SetFloat(PaceId, Mathf.Clamp(_speed / Mathf.Max(0.1f, _walkClipSpeed), 0.35f, 1.6f));
        }

        // Back to the unlayered pose: either the animator has just written a new one, or ours is still there.
        for (int i = 0; i < Count; i++)
        {
            Transform bone = _bones[i];
            if (bone == null) continue;
            if (bone.localRotation == _written[i]) bone.localRotation = _base[i];
            else _base[i] = bone.localRotation;
        }

        Vector3 right = transform.right;
        Vector3 forward = transform.forward;

        // Breathing and a slow sway, stooped.
        float breath = Mathf.Sin(now * 0.95f + _seed);
        float sway = Mathf.Sin(now * 0.55f + _seed * 2f);
        Turn(Spine, _stoopDegrees + breath * 0.8f, right);
        Turn(Spine, sway * 1.8f, forward);
        Turn(Chest, breath * 1.6f, right);

        if (!_hasClips) Shuffle(dt, right, forward);

        Vector3 lookAt = LookAt != null ? LookAt() : _viewer != null ? _viewer.position : Vector3.zero;

        // Late, and too far.
        if (now >= _nextLookAt && _viewer != null && _head != null)
        {
            _nextLookAt = now + Random.Range(1.2f, 3.2f);
            Vector3 to = lookAt - _head.position;
            to.y = 0f;
            _wantYaw = Mathf.Clamp(Vector3.SignedAngle(forward, to, Vector3.up) * _overTurn, -_maxHeadYaw, _maxHeadYaw);
        }
        if (HeadYaw.HasValue) _yaw = _wantYaw = HeadYaw.Value;
        else _yaw = Mathf.SmoothDamp(_yaw, _wantYaw, ref _yawVelocity, 0.32f);
        Turn(Neck, -5f, right);
        Turn(Neck, _yaw * 0.4f, Vector3.up);
        Turn(Head, _yaw * 0.6f, Vector3.up);
        Turn(Head, _yaw * 0.07f, forward);

        // The animation keeps his chin on his chest. Close by, the face comes up.
        if (_viewer != null && _head != null)
        {
            Vector3 toEyes = lookAt - _head.position;
            bool staring = !HeadYaw.HasValue && toEyes.magnitude < _stareDistance && Vector3.Angle(forward, toEyes) < 100f;
            _stare = Mathf.MoveTowards(_stare, staring ? 1f : 0f, dt / Mathf.Max(0.1f, _stareSeconds));
            if (_stare > 0f)
            {
                float amount = Mathf.SmoothStep(0f, 1f, _stare);
                for (int pass = 0; pass < 2; pass++)
                {
                    Transform bone = pass == 0 ? _neck : _head;
                    if (bone == null) continue;
                    Quaternion full = Quaternion.FromToRotation(_head.rotation * _faceAxis, toEyes);
                    full.ToAngleAxis(out float angle, out Vector3 axis);
                    if (angle > 180f) angle -= 360f;
                    float share = pass == 0 ? 0.45f : 1f;
                    bone.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle * share, -62f, 62f) * amount, axis) * bone.rotation;
                }
            }
        }

        // The shiver comes in fits.
        float fit = Mathf.Clamp01(Mathf.PerlinNoise(_seed, now * 0.4f) * 2.6f - 1.2f);
        if (fit > 0f)
        {
            float tremor = Mathf.Sin(now * 47f) * _shiverDegrees * fit;
            Turn(Chest, tremor, forward);
            Turn(Head, -tremor * 1.4f, forward);
            Turn(LeftArm, tremor * 1.6f, right);
            Turn(RightArm, -tremor * 1.6f, right);
        }

        for (int i = 0; i < Count; i++)
            if (_bones[i] != null) _written[i] = _bones[i].localRotation;
    }

    // A dragging, short-stepped walk. Positive angles about "right" carry a hanging limb backwards.
    private void Shuffle(float dt, Vector3 right, Vector3 forward)
    {
        float weight = Mathf.Clamp01(_speed / 0.3f);
        _phase += _speed * dt * Mathf.PI / Mathf.Max(0.1f, _stride);
        float swing = Mathf.Sin(_phase);
        float lift = Mathf.Cos(_phase);

        Turn(LeftThigh, -swing * 17f * weight, right);
        Turn(RightThigh, swing * 17f * weight, right);
        // The knee bends only while its leg is coming forward.
        Turn(LeftCalf, Mathf.Max(0f, lift) * 22f * weight, right);
        Turn(RightCalf, Mathf.Max(0f, -lift) * 14f * weight, right);
        Turn(Spine, swing * 3f * weight, forward);
        Turn(LeftArm, swing * 5f * weight, right);
        Turn(RightArm, -swing * 3f * weight, right);
    }

    private void Turn(int index, float degrees, Vector3 axis)
    {
        Transform bone = _bones[index];
        if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }
}
