using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Single place that reads the Input System actions and exposes them to gameplay code.
/// Other components never touch InputAction directly, so rebinding / UI locks stay in one spot.
/// </summary>
public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private InputActionAsset _actions;
    [SerializeField] private float _mouseSensitivity = 0.1f;      // degrees per mouse count
    [SerializeField] private float _gamepadLookSpeed = 140f;      // degrees per second at full stick

    private InputAction _move;
    private InputAction _look;
    private InputAction _sprint;
    private InputAction _crouch;
    private InputAction _interact;
    private InputAction _flashlight;
    private InputAction _cancel;
    private InputAction _answer;
    private InputAction _phone;

    /// <summary>When false (e.g. while reading a note) movement and look are zeroed.</summary>
    public bool GameplayEnabled { get; set; } = true;

    private float _sensitivity = 1f;
    /// <summary>Re-reads the saved look sensitivity (called after the settings panel changes it).</summary>
    public void ReloadSettings() => _sensitivity = GameSettings.Sensitivity;

    public Vector2 Move => GameplayEnabled ? _move.ReadValue<Vector2>() : Vector2.zero;
    /// <summary>Move stick/keys ignoring the gameplay lock (menu-style navigation).</summary>
    public Vector2 MoveRaw => _move.ReadValue<Vector2>();
    public bool SprintHeld => GameplayEnabled && _sprint.IsPressed();
    public bool CrouchHeld => GameplayEnabled && _crouch.IsPressed();

    /// <summary>Look delta in degrees for this frame (mouse and gamepad already normalised).</summary>
    public Vector2 LookDelta
    {
        get
        {
            if (!GameplayEnabled) return Vector2.zero;
            Vector2 raw = _look.ReadValue<Vector2>();
            bool gamepad = _look.activeControl != null && _look.activeControl.device is Gamepad;
            return gamepad ? raw * (_gamepadLookSpeed * Time.deltaTime * _sensitivity) : raw * (_mouseSensitivity * _sensitivity);
        }
    }

    public event Action InteractPressed;
    public event Action FlashlightPressed;
    public event Action CancelPressed;
    public event Action AnswerPressed;
    public event Action PhonePressed;

    private void Awake()
    {
        _sensitivity = GameSettings.Sensitivity;
        InputActionMap map = _actions.FindActionMap("Player", true);
        _move = map.FindAction("Move", true);
        _look = map.FindAction("Look", true);
        _sprint = map.FindAction("Sprint", true);
        _crouch = map.FindAction("Crouch", true);
        _interact = map.FindAction("Interact", true);
        _flashlight = map.FindAction("Flashlight", true);
        _cancel = map.FindAction("Cancel", true);
        _answer = map.FindAction("Answer", true);
        _phone = map.FindAction("Phone", true);
    }

    private void OnEnable()
    {
        _interact.performed += OnInteract;
        _flashlight.performed += OnFlashlight;
        _cancel.performed += OnCancel;
        _answer.performed += OnAnswer;
        _phone.performed += OnPhone;
        NightEvents.GameplayEnabledChanged += OnGameplayEnabledChanged;
        _actions.FindActionMap("Player", true).Enable();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnDisable()
    {
        _interact.performed -= OnInteract;
        _flashlight.performed -= OnFlashlight;
        _cancel.performed -= OnCancel;
        _answer.performed -= OnAnswer;
        _phone.performed -= OnPhone;
        NightEvents.GameplayEnabledChanged -= OnGameplayEnabledChanged;
        _actions.FindActionMap("Player", true).Disable();
    }

    private void OnGameplayEnabledChanged(bool enabled) => GameplayEnabled = enabled;

    // Interact / Cancel are always forwarded: the note reader needs them while gameplay is locked.
    private void OnInteract(InputAction.CallbackContext _) => InteractPressed?.Invoke();
    private void OnCancel(InputAction.CallbackContext _) => CancelPressed?.Invoke();
    private void OnAnswer(InputAction.CallbackContext _)
    {
        if (GameplayEnabled) AnswerPressed?.Invoke();
    }
    private void OnPhone(InputAction.CallbackContext _)
    {
        if (GameplayEnabled) PhonePressed?.Invoke();
    }
    private void OnFlashlight(InputAction.CallbackContext _)
    {
        if (GameplayEnabled) FlashlightPressed?.Invoke();
    }
}
