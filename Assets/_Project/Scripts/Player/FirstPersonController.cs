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
    [SerializeField] private float _walkSpeed = 1.9f;
    [SerializeField] private float _sprintSpeed = 3.5f;
    [SerializeField] private float _crouchSpeed = 1.0f;
    [SerializeField] private float _acceleration = 10f;

    [Header("Body")]
    [SerializeField] private float _standHeight = 1.55f;
    [SerializeField] private float _crouchHeight = 0.95f;
    [SerializeField] private float _eyeOffsetFromTop = 0.12f;
    [SerializeField] private float _crouchLerp = 10f;
    [SerializeField] private float _gravity = -18f;
    [SerializeField] private LayerMask _ceilingMask = ~0;

    private CharacterController _cc;
    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;
    private bool _crouching;

    public bool IsCrouching => _crouching;
    public float CurrentSpeed => _horizontalVelocity.magnitude;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _cc.height = _standHeight;
        _cc.center = new Vector3(0f, _standHeight * 0.5f, 0f);
    }

    private void Update()
    {
        UpdateCrouch();
        UpdateMovement();
    }

    private void UpdateCrouch()
    {
        bool wantCrouch = _input.CrouchHeld;
        if (!wantCrouch && _crouching && !CanStand()) wantCrouch = true;
        _crouching = wantCrouch;

        float targetHeight = _crouching ? _crouchHeight : _standHeight;
        _cc.height = Mathf.Lerp(_cc.height, targetHeight, _crouchLerp * Time.deltaTime);
        _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

        if (_cameraRoot != null)
        {
            Vector3 p = _cameraRoot.localPosition;
            p.y = _cc.height - _eyeOffsetFromTop;
            _cameraRoot.localPosition = p;
        }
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
        Vector2 move = _input.Move;
        float speed = _crouching ? _crouchSpeed : (_input.SprintHeld && move.y > 0.1f ? _sprintSpeed : _walkSpeed);
        Vector3 wish = (transform.right * move.x + transform.forward * move.y);
        if (wish.sqrMagnitude > 1f) wish.Normalize();
        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish * speed, _acceleration * Time.deltaTime * speed);

        if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
        _verticalVelocity += _gravity * Time.deltaTime;

        Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
        _cc.Move(velocity * Time.deltaTime);
    }
}
