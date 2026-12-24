using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// CharacterController based first-person movement: walk, sprint, crouch (with ceiling check).
/// Also moves the camera root between standing and crouching eye height.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _cameraRoot;

    [Header("Speeds (m/s)")]
    [SerializeField] private float _walkSpeed = 2.1f;
    [SerializeField] private float _sprintSpeed = 3.8f;
    [SerializeField] private float _crouchSpeed = 1.1f;
    [SerializeField] private float _acceleration = 10f;

    [Header("Body")]
    [SerializeField] private float _standHeight = 1.7f;
    [SerializeField] private float _crouchHeight = 1.05f;
    [SerializeField] private float _eyeOffsetFromTop = 0.12f;
    [SerializeField] private float _crouchLerp = 10f;
    [SerializeField] private float _gravity = -18f;
    [Header("Camera bob")]
    [SerializeField] private float _bobHeight = 0.014f;
    [SerializeField] private float _bobSway = 0.007f;
    [SerializeField] private float _strideFrequency = 1.7f;   // steps per metre walked
    [SerializeField] private LayerMask _ceilingMask = ~0;
    [Header("Sprint FOV")]
    [SerializeField] private float _sprintFovBoost = 5f;
    [SerializeField] private float _fovLerp = 6f;

    private CharacterController _cc;
    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;
    private bool _crouching;
    private float _bobPhase;
    private Vector3 _bobOffset;
    private CinemachineCamera _vcam;
    private float _baseFov;
    private Vector3 _cameraBaseLocalPos;

    private bool _reducedMotion;

    public bool IsCrouching => _crouching;
    public float CurrentSpeed => _horizontalVelocity.magnitude;
    /// <summary>Additive local camera offset (meters) for visceral hunching/heaving reactions.</summary>
    public Vector3 AdditiveCameraOffset { get; set; }
    /// <summary>Runtime movement speed scale (1 = normal, &lt;1 = stumbling during blood cough).</summary>
    public float SpeedMultiplier { get; set; } = 1f;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _cc.height = _standHeight;
        _cc.center = new Vector3(0f, _standHeight * 0.5f, 0f);
        if (_cameraRoot != null) _cameraBaseLocalPos = _cameraRoot.localPosition;
        _vcam = GetComponentInChildren<CinemachineCamera>();
        if (_vcam != null) _baseFov = _vcam.Lens.FieldOfView;
        ApplySettings();
    }

    private void OnEnable() => GameSettings.SettingsChanged += ApplySettings;

    private void OnDisable()
    {
        GameSettings.SettingsChanged -= ApplySettings;
        // Hiding spots disable this component mid-stride: without a reset, systems that read CurrentSpeed
        // (footsteps, hallucinations) would keep seeing the last walking speed while the player is hidden.
        _horizontalVelocity = Vector3.zero;
        _verticalVelocity = 0f;
    }

    private void ApplySettings()
    {
        _reducedMotion = GameSettings.ReducedMotion;
        if (_vcam != null) _baseFov = GameSettings.FieldOfView;
    }

    private void Update()
    {
        UpdateBob();
        UpdateFov();
        UpdateCrouch();
        UpdateMovement();
    }

    private void UpdateCrouch()
    {
        // Preserve crouch state while reading notes/locks so modals don't force the player to stand up.
        bool wantCrouch = _input != null && _input.GameplayEnabled ? _input.CrouchHeld : _crouching;
        if (!wantCrouch && _crouching && !CanStand()) wantCrouch = true;
        _crouching = wantCrouch;

        float targetHeight = _crouching ? _crouchHeight : _standHeight;
        _cc.height = Mathf.Lerp(_cc.height, targetHeight, 1f - Mathf.Exp(-_crouchLerp * Time.deltaTime));
        _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

        if (_cameraRoot != null)
        {
            Vector3 p = new Vector3(_cameraBaseLocalPos.x, _cc.height - _eyeOffsetFromTop, _cameraBaseLocalPos.z);
            _cameraRoot.localPosition = p + _bobOffset + AdditiveCameraOffset;
        }
    }

    // Subtle head bob: a dip per footstep plus a sideways sway, scaled by how fast we walk.
    private void UpdateBob()
    {
        if (_reducedMotion)
        {
            _bobOffset = Vector3.Lerp(_bobOffset, Vector3.zero, 1f - Mathf.Exp(-14f * Time.deltaTime));
            return;
        }
        float speed = _cc.isGrounded ? _horizontalVelocity.magnitude : 0f;
        float amount = Mathf.Clamp01(speed / _sprintSpeed);
        _bobPhase += speed * _strideFrequency * Mathf.PI * Time.deltaTime;
        Vector3 target = new Vector3(Mathf.Sin(_bobPhase) * _bobSway, -Mathf.Abs(Mathf.Sin(_bobPhase)) * _bobHeight, 0f) * amount;
        _bobOffset = Vector3.Lerp(_bobOffset, target, 1f - Mathf.Exp(-14f * Time.deltaTime));
    }

    // Widen the FOV slightly while actually sprinting; eases back when slowing down.
    private void UpdateFov()
    {
        if (_vcam == null) return;
        bool sprinting = !_reducedMotion && !_crouching && _horizontalVelocity.magnitude > _walkSpeed + 0.4f;
        float target = _baseFov + (sprinting ? _sprintFovBoost : 0f);
        var lens = _vcam.Lens;
        lens.FieldOfView = Mathf.Lerp(lens.FieldOfView, target, 1f - Mathf.Exp(-_fovLerp * Time.deltaTime));
        _vcam.Lens = lens;
    }

    private bool CanStand()
    {
        float radius = _cc.radius * 0.95f;
        Vector3 origin = transform.position + Vector3.up * (_cc.height - radius);
        float clearance = _standHeight - _cc.height + 0.05f;
        return !Physics.SphereCast(origin, radius, Vector3.up, out _, clearance, _ceilingMask, QueryTriggerInteraction.Ignore);
    }

    private void UpdateMovement()
    {
        if (_input == null || !_input.GameplayEnabled)
        {
            _horizontalVelocity = Vector3.zero;
            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            _verticalVelocity += _gravity * Time.deltaTime;
            _cc.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
            return;
        }
        Vector2 move = _input.Move;
        float speed = (_crouching ? _crouchSpeed : (_input.SprintHeld && move.y > 0.1f ? _sprintSpeed : _walkSpeed)) * Mathf.Clamp(SpeedMultiplier, 0.15f, 1.5f);
        Vector3 wish = (transform.right * move.x + transform.forward * move.y);
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish * speed, _acceleration * Time.deltaTime * speed);

        if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
        _verticalVelocity += _gravity * Time.deltaTime;

        Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
        _cc.Move(velocity * Time.deltaTime);
    }
}
