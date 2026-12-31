using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Active input device category used for dynamic on-screen prompts.</summary>
public enum InputDeviceKind
{
    KeyboardMouse,
    Gamepad,
    Touch
}

/// <summary>
/// Single place that reads the Input System actions (Player + programmatic UI map) and exposes them
/// to gameplay and UI code. Manages a reference-counted gameplay lock stack (<see cref="PushLock"/> /
/// <see cref="PopLock"/>) so stacked overlays never overwrite each other's locks or collide on Cancel.
/// </summary>
[NoAutoStaticsCleanup]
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
    private InputAction _mirror;

    // Programmatic UI action map (keeps UI navigation inside Input System without editing .inputactions).
    private InputActionMap _uiMap;
    private InputAction _uiJournal;
    private InputAction _uiInventory;
    private InputAction _uiNavUp;
    private InputAction _uiNavDown;
    private InputAction _uiNavLeft;
    private InputAction _uiNavRight;
    private InputAction _uiSubmit;
    private InputAction _uiBackspace;
    private InputAction _uiBack;
    private InputAction _uiReplay;
    private InputAction[] _uiDigits;

    private struct LockEntry
    {
        public string Owner;
        public Action OnCancel;
    }

    private readonly List<LockEntry> _lockStack = new List<LockEntry>();
    private float _sensitivity = 1f;
    private bool _invertY;
    private InputDeviceKind _activeDevice;

    // Virtual touch overrides (driven by TouchControlsUI on mobile / touch devices).
    private Vector2 _touchMove;
    private Vector2 _touchLookDelta;
    private Vector2 _frameTouchLookDelta;
    private int _touchLookLatchedFrame = -1;
    private bool _touchSprint;
    private bool _touchCrouch;
    private bool _touchMirror;

    // "Toggle instead of hold" accessibility options (cached from GameSettings).
    private bool _toggleSprint;
    private bool _toggleCrouch;
    private bool _sprintToggled;
    private bool _crouchToggled;
    private bool _crouchSpent;
    private int _sprintToggleFrame = -1;
    private int _crouchToggleFrame = -1;

    /// <summary>True when no system or UI overlay currently holds a gameplay lock.</summary>
    public bool GameplayEnabled
    {
        get => _lockStack.Count == 0;
        set
        {
            if (value) PopLock("legacy");
            else PushLock("legacy");
        }
    }

    /// <summary>Most recently used input device type.</summary>
    public InputDeviceKind ActiveDevice => _activeDevice;

    /// <summary>
    /// Same as <see cref="ActiveDevice"/>, for code without a reader reference (e.g. <see cref="Loc.ForDevice(string)"/>
    /// picking the gamepad or touch wording of a hint).
    /// </summary>
    public static InputDeviceKind CurrentDevice { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => CurrentDevice = InputDeviceKind.KeyboardMouse;

    /// <summary>
    /// The menu has no reader: it tells what the game was started with, so that the very first hint in the house names
    /// the right buttons.
    /// </summary>
    public static void StartedWith(bool gamepad)
    {
        if (gamepad) CurrentDevice = InputDeviceKind.Gamepad;
        else if (CurrentDevice == InputDeviceKind.Gamepad) CurrentDevice = InputDeviceKind.KeyboardMouse;
    }

    /// <summary>Re-reads saved sensitivity and invert-Y preferences.</summary>
    public void ReloadSettings()
    {
        _sensitivity = GameSettings.Sensitivity;
        _invertY = GameSettings.InvertY;
        _toggleSprint = GameSettings.ToggleSprint;
        _toggleCrouch = GameSettings.ToggleCrouch;
        if (!_toggleSprint) _sprintToggled = false;
        if (!_toggleCrouch) _crouchToggled = false;
    }

    /// <summary>
    /// Locks gameplay under an owner key. Optional <paramref name="onCancel"/> is invoked when Cancel
    /// is pressed while this owner is the topmost modal on the stack.
    /// </summary>
    public void PushLock(string owner, Action onCancel = null)
    {
        if (string.IsNullOrEmpty(owner)) owner = "default";
        for (int i = 0; i < _lockStack.Count; i++)
        {
            if (_lockStack[i].Owner == owner)
            {
                _lockStack[i] = new LockEntry { Owner = owner, OnCancel = onCancel };
                return;
            }
        }
        _lockStack.Add(new LockEntry { Owner = owner, OnCancel = onCancel });
        // Prevent stuck virtual touch stick when a modal or cutscene opens mid-drag.
        _touchMove = Vector2.zero;
        _touchSprint = false;
        _touchMirror = false;
        UpdateCursorForLockState();
    }

    /// <summary>Releases a previously pushed gameplay lock for <paramref name="owner"/>.</summary>
    public void PopLock(string owner)
    {
        if (string.IsNullOrEmpty(owner)) owner = "default";
        for (int i = _lockStack.Count - 1; i >= 0; i--)
        {
            if (_lockStack[i].Owner == owner)
            {
                _lockStack.RemoveAt(i);
                UpdateCursorForLockState();
                return;
            }
        }
    }

    private static bool IsNoCursorLock(string owner)
    {
        return owner == "night_flow"
            || owner == "ending"
            || owner == "intro_cinematic"
            || owner == "attic_ladder"
            || owner == "hide_spot"
            || owner == "flashback_leadin"
            || owner == "hunt_thrown"
            || owner == "door_death";
    }

    private void UpdateCursorForLockState()
    {
        if (Application.isMobilePlatform) return;
        bool needsCursor = false;
        for (int i = 0; i < _lockStack.Count; i++)
        {
            if (!IsNoCursorLock(_lockStack[i].Owner)) { needsCursor = true; break; }
        }
        if (needsCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    /// <summary>Returns true if the named owner currently holds a lock.</summary>
    public bool HasLock(string owner)
    {
        for (int i = 0; i < _lockStack.Count; i++)
            if (_lockStack[i].Owner == owner) return true;
        return false;
    }

    public Vector2 Move
    {
        get
        {
            if (!GameplayEnabled) return Vector2.zero;
            Vector2 v = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            if (_touchMove.sqrMagnitude > v.sqrMagnitude) v = _touchMove;
            return Vector2.ClampMagnitude(v, 1f);
        }
    }

    /// <summary>Move stick/keys ignoring the gameplay lock (menu-style navigation); zero while paused.</summary>
    public Vector2 MoveRaw => _move != null && !Paused ? _move.ReadValue<Vector2>() : Vector2.zero;

    // While the pause menu is up, whatever it covers (a note, a lock, the questions) must not hear input.
    private bool Paused => HasLock(PauseMenu.LockOwner);

    public bool SprintHeld
    {
        get
        {
            if (!GameplayEnabled) return false;
            if (!_toggleSprint) return (_sprint != null && _sprint.IsPressed()) || _touchSprint;

            ApplyToggle(_sprint, ref _sprintToggled, ref _sprintToggleFrame);
            // Toggled running ends as soon as the player stops pushing forward, like most first-person games.
            if (_sprintToggled && Move.y <= 0.1f) _sprintToggled = false;
            return _sprintToggled || _touchSprint;
        }
    }

    public bool CrouchHeld
    {
        get
        {
            if (!GameplayEnabled) return false;
            // The press that closed a panel is not also a crouch.
            if (_crouchSpent)
            {
                if (_crouch != null && _crouch.IsPressed()) return (_toggleCrouch && _crouchToggled) || _touchCrouch;
                _crouchSpent = false;
            }
            if (!_toggleCrouch) return (_crouch != null && _crouch.IsPressed()) || _touchCrouch;

            ApplyToggle(_crouch, ref _crouchToggled, ref _crouchToggleFrame);
            return _crouchToggled || _touchCrouch;
        }
    }

    /// <summary>The hand mirror button is held (right mouse, left trigger or the touch button).</summary>
    public bool MirrorHeld => GameplayEnabled && ((_mirror != null && _mirror.IsPressed()) || _touchMirror);

    /// <summary>Flips <paramref name="state"/> once per frame when <paramref name="action"/> was pressed this frame.</summary>
    private static void ApplyToggle(InputAction action, ref bool state, ref int frame)
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        if (action != null && action.WasPressedThisFrame()) state = !state;
    }

    /// <summary>Look delta in degrees for this frame (mouse, gamepad, or touch already normalized).</summary>
    public Vector2 LookDelta => GameplayEnabled ? ReadLookDeltaUnchecked() : Vector2.zero;

    /// <summary>Look delta ignoring gameplay lock (used for subtle peeking inside a HideSpot while not paused).</summary>
    public Vector2 LookDeltaRaw => Time.timeScale > 0f ? ReadLookDeltaUnchecked() : Vector2.zero;

    private Vector2 ReadLookDeltaUnchecked()
    {
        if (_touchLookLatchedFrame != Time.frameCount)
        {
            _touchLookLatchedFrame = Time.frameCount;
            _frameTouchLookDelta = _touchLookDelta;
            _touchLookDelta = Vector2.zero;
        }

        Vector2 delta = Vector2.zero;
        if (_look != null)
        {
            Vector2 raw = _look.ReadValue<Vector2>();
            bool gamepad = _look.activeControl != null && _look.activeControl.device is Gamepad;
            if (raw.sqrMagnitude > 0.0001f) UpdateDeviceFromControl(_look.activeControl);
            delta = gamepad
                ? raw * (_gamepadLookSpeed * Time.deltaTime * _sensitivity)
                : raw * (_mouseSensitivity * _sensitivity);
        }

        if (_frameTouchLookDelta.sqrMagnitude > 0f)
            delta += _frameTouchLookDelta * _sensitivity;

        if (_invertY) delta.y = -delta.y;
        return delta;
    }

    public event Action InteractPressed;
    public event Action FlashlightPressed;
    public event Action CancelPressed;
    public event Action AnswerPressed;
    public event Action JournalPressed;
    public event Action InventoryPressed;
    public event Action<Vector2Int> UiNavigate;
    public event Action UiSubmitPressed;
    public event Action UiBackspacePressed;
    public event Action UiReplayPressed;
    public event Action<int> UiDigitPressed;
    public event Action<InputDeviceKind> DeviceChanged;

    // ---------- Virtual touch feeders (used by TouchControlsUI on mobile) ----------

    public void SetTouchMove(Vector2 move, bool sprint = false)
    {
        SetActiveDevice(InputDeviceKind.Touch);
        _touchMove = Vector2.ClampMagnitude(move, 1f);
        _touchSprint = sprint;
    }

    public void AddTouchLook(Vector2 degreesDelta)
    {
        SetActiveDevice(InputDeviceKind.Touch);
        _touchLookDelta += degreesDelta;
    }

    public void SetTouchCrouch(bool crouch)
    {
        SetActiveDevice(InputDeviceKind.Touch);
        _touchCrouch = crouch;
    }

    public void SetTouchMirror(bool held)
    {
        SetActiveDevice(InputDeviceKind.Touch);
        _touchMirror = held;
    }

    public void TriggerTouchInteract()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (!Paused) InteractPressed?.Invoke();
    }

    public void TriggerTouchFlashlight()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (GameplayEnabled) FlashlightPressed?.Invoke();
    }

    public void TriggerTouchAnswer()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (GameplayEnabled) AnswerPressed?.Invoke();
    }

    public void TriggerTouchJournal()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (!Paused) JournalPressed?.Invoke();
    }

    public void TriggerTouchInventory()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (GameplayEnabled || IsTopLock(InventoryWheelUI.LockOwner)) InventoryPressed?.Invoke();
    }

    /// <summary>True when <paramref name="owner"/> is the topmost lock, so its own toggle button can close it.</summary>
    private bool IsTopLock(string owner) => _lockStack.Count > 0 && _lockStack[_lockStack.Count - 1].Owner == owner;

    public void TriggerTouchReplay()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        if (!Paused) UiReplayPressed?.Invoke();
    }

    public void TriggerTouchCancel()
    {
        SetActiveDevice(InputDeviceKind.Touch);
        DispatchCancel();
    }

    /// <summary>Formats an interaction prompt with a device-appropriate glyph prefix.</summary>
    /// <summary>Case journal button for the active device; empty on touch, which has its own Notes button.</summary>
    public string JournalGlyph
    {
        get
        {
            switch (_activeDevice)
            {
                case InputDeviceKind.Gamepad: return "[View / Share]";
                case InputDeviceKind.Touch: return string.Empty;
                default: return "[" + KeyBindings.Label(GameKey.Journal) + "]";
            }
        }
    }

    public string FormatInteractPrompt(string localizedAction)
    {
        if (string.IsNullOrEmpty(localizedAction)) return string.Empty;
        switch (_activeDevice)
        {
            // \u00D7 (multiplication sign), not \u2715: Inter has no \u2715 and TMP swapped it for \u25A1, so the
            // prompt read "[A / \u25A1]" and sent PlayStation players to Square (the flashlight).
            case InputDeviceKind.Gamepad: return "[A / \u00D7] " + localizedAction;
            case InputDeviceKind.Touch: return localizedAction;
            default: return "[" + KeyBindings.Label(GameKey.Use) + "] " + localizedAction;
        }
    }

    private void Awake()
    {
        // Kept from the menu, or from before a death reloaded the night: it is the same player at the same controls.
        if (Application.isMobilePlatform) CurrentDevice = InputDeviceKind.Touch;
        _activeDevice = CurrentDevice;
        ReloadSettings();

        InputActionMap map = _actions.FindActionMap("Player", true);
        _move = map.FindAction("Move", true);
        _look = map.FindAction("Look", true);
        _sprint = map.FindAction("Sprint", true);
        _crouch = map.FindAction("Crouch", true);
        _interact = map.FindAction("Interact", true);
        _flashlight = map.FindAction("Flashlight", true);
        _cancel = map.FindAction("Cancel", true);
        _answer = map.FindAction("Answer", true);
        _mirror = map.FindAction("Mirror", true);

        BuildUiActionMap();
        ApplyKeys();
    }

    private void ApplyKeys() => KeyBindings.ApplyTo(_actions.FindActionMap("Player", true), _uiMap);

    private void BuildUiActionMap()
    {
        _uiMap = new InputActionMap("ZemheriUI");

        _uiJournal = _uiMap.AddAction("Journal", InputActionType.Button);
        _uiJournal.AddBinding("<Keyboard>/j");
        _uiJournal.AddBinding("<Gamepad>/select");

        _uiInventory = _uiMap.AddAction("Inventory", InputActionType.Button);
        _uiInventory.AddBinding("<Keyboard>/tab");
        _uiInventory.AddBinding("<Keyboard>/i");
        _uiInventory.AddBinding("<Gamepad>/leftShoulder");   // not buttonNorth: that is Cancel, so Y opened the pause menu instead

        _uiNavUp = _uiMap.AddAction("NavUp", InputActionType.Button);
        _uiNavUp.AddBinding("<Keyboard>/upArrow");
        _uiNavUp.AddBinding("<Keyboard>/w");
        _uiNavUp.AddBinding("<Gamepad>/dpad/up");

        _uiNavDown = _uiMap.AddAction("NavDown", InputActionType.Button);
        _uiNavDown.AddBinding("<Keyboard>/downArrow");
        _uiNavDown.AddBinding("<Keyboard>/s");
        _uiNavDown.AddBinding("<Gamepad>/dpad/down");

        _uiNavLeft = _uiMap.AddAction("NavLeft", InputActionType.Button);
        _uiNavLeft.AddBinding("<Keyboard>/leftArrow");
        _uiNavLeft.AddBinding("<Keyboard>/a");
        _uiNavLeft.AddBinding("<Gamepad>/dpad/left");

        _uiNavRight = _uiMap.AddAction("NavRight", InputActionType.Button);
        _uiNavRight.AddBinding("<Keyboard>/rightArrow");
        _uiNavRight.AddBinding("<Keyboard>/d");
        _uiNavRight.AddBinding("<Gamepad>/dpad/right");

        _uiSubmit = _uiMap.AddAction("Submit", InputActionType.Button);
        _uiSubmit.AddBinding("<Keyboard>/enter");
        _uiSubmit.AddBinding("<Keyboard>/numpadEnter");
        _uiSubmit.AddBinding("<Gamepad>/buttonSouth");

        _uiBackspace = _uiMap.AddAction("Backspace", InputActionType.Button);
        _uiBackspace.AddBinding("<Keyboard>/backspace");
        _uiBackspace.AddBinding("<Gamepad>/buttonWest");   // shared with Replay, which only the questions use

        _uiBack = _uiMap.AddAction("Back", InputActionType.Button);
        _uiBack.AddBinding("<Gamepad>/buttonEast");

        _uiReplay = _uiMap.AddAction("Replay", InputActionType.Button);
        _uiReplay.AddBinding("<Keyboard>/r");
        _uiReplay.AddBinding("<Gamepad>/buttonWest");

        _uiDigits = new InputAction[10];
        for (int n = 0; n < 10; n++)
        {
            int digit = n;
            InputAction a = _uiMap.AddAction("Digit" + digit, InputActionType.Button);
            a.AddBinding("<Keyboard>/" + digit);
            a.AddBinding("<Keyboard>/numpad" + digit);
            a.performed += ctx => { UpdateDeviceFromControl(ctx.control); if (!Paused) UiDigitPressed?.Invoke(digit); };
            _uiDigits[digit] = a;
        }
    }

    private void OnEnable()
    {
        _move.performed += OnAnalogInput;
        _look.performed += OnAnalogInput;
        _interact.performed += OnInteract;
        _flashlight.performed += OnFlashlight;
        _cancel.performed += OnCancel;
        _answer.performed += OnAnswer;
        _mirror.performed += OnAnalogInput;   // polled through MirrorHeld; this only tracks the device

        _uiJournal.performed += OnJournal;
        _uiInventory.performed += OnInventory;
        _uiNavUp.performed += OnNavUp;
        _uiNavDown.performed += OnNavDown;
        _uiNavLeft.performed += OnNavLeft;
        _uiNavRight.performed += OnNavRight;
        _uiSubmit.performed += OnUiSubmit;
        _uiBackspace.performed += OnUiBackspace;
        _uiBack.performed += OnUiBack;
        _uiReplay.performed += OnUiReplay;

        NightEvents.GameplayEnabledChanged += OnGameplayEnabledChanged;
        GameSettings.SettingsChanged += ReloadSettings;
        KeyBindings.Changed += ApplyKeys;
        ApplyKeys();   // they may have changed while this reader was off
        _actions.FindActionMap("Player", true).Enable();
        _uiMap.Enable();

        if (!Application.isMobilePlatform)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnDisable()
    {
        _move.performed -= OnAnalogInput;
        _look.performed -= OnAnalogInput;
        _interact.performed -= OnInteract;
        _flashlight.performed -= OnFlashlight;
        _cancel.performed -= OnCancel;
        _answer.performed -= OnAnswer;
        _mirror.performed -= OnAnalogInput;

        _uiJournal.performed -= OnJournal;
        _uiInventory.performed -= OnInventory;
        _uiNavUp.performed -= OnNavUp;
        _uiNavDown.performed -= OnNavDown;
        _uiNavLeft.performed -= OnNavLeft;
        _uiNavRight.performed -= OnNavRight;
        _uiSubmit.performed -= OnUiSubmit;
        _uiBackspace.performed -= OnUiBackspace;
        _uiBack.performed -= OnUiBack;
        _uiReplay.performed -= OnUiReplay;
        GameSettings.SettingsChanged -= ReloadSettings;
        KeyBindings.Changed -= ApplyKeys;

        NightEvents.GameplayEnabledChanged -= OnGameplayEnabledChanged;
        _actions.FindActionMap("Player", true).Disable();
        _uiMap.Disable();
    }

    private void OnDestroy()
    {
        _uiMap?.Dispose();
    }

    private void OnGameplayEnabledChanged(bool enabled)
    {
        if (enabled) PopLock("night_flow");
        else PushLock("night_flow");
    }

    private void UpdateDeviceFromControl(InputControl control)
    {
        if (control == null || control.device == null) return;
        InputDevice dev = control.device;
        if (dev is Gamepad) SetActiveDevice(InputDeviceKind.Gamepad);
        else if (dev is Touchscreen) SetActiveDevice(InputDeviceKind.Touch);
        else if (dev is Keyboard || dev is Mouse) SetActiveDevice(InputDeviceKind.KeyboardMouse);
    }

    private void SetActiveDevice(InputDeviceKind kind)
    {
        if (_activeDevice == kind) return;
        _activeDevice = kind;
        CurrentDevice = kind;
        DeviceChanged?.Invoke(_activeDevice);
    }

    private void DispatchCancel()
    {
        if (_lockStack.Count > 0)
        {
            LockEntry top = _lockStack[_lockStack.Count - 1];
            top.OnCancel?.Invoke();
            return;
        }
        CancelPressed?.Invoke();
    }

    // Move and Look are polled, so without this a gamepad player who only uses the sticks stayed on
    // keyboard hints until they pressed a button.
    private void OnAnalogInput(InputAction.CallbackContext ctx) => UpdateDeviceFromControl(ctx.control);

    private void OnInteract(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (!Paused) InteractPressed?.Invoke(); }
    private void OnCancel(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); DispatchCancel(); }
    private void OnAnswer(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (GameplayEnabled) AnswerPressed?.Invoke(); }
    private void OnFlashlight(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (GameplayEnabled) FlashlightPressed?.Invoke(); }
    private void OnJournal(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (!Paused) JournalPressed?.Invoke(); }
    private void OnInventory(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (GameplayEnabled || IsTopLock(InventoryWheelUI.LockOwner)) InventoryPressed?.Invoke(); }
    private void OnNavUp(InputAction.CallbackContext ctx) => Navigate(ctx.control, Vector2Int.up);
    private void OnNavDown(InputAction.CallbackContext ctx) => Navigate(ctx.control, Vector2Int.down);
    private void OnNavLeft(InputAction.CallbackContext ctx) => Navigate(ctx.control, Vector2Int.left);
    private void OnNavRight(InputAction.CallbackContext ctx) => Navigate(ctx.control, Vector2Int.right);
    private void OnUiSubmit(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (!Paused) UiSubmitPressed?.Invoke(); }
    private void OnUiBackspace(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (!Paused) UiBackspacePressed?.Invoke(); }

    // Gamepad B steps back out of whatever panel is on top, as Cancel does. With nothing open it is Crouch, and a
    // hiding place listens for it by itself.
    private void OnUiBack(InputAction.CallbackContext ctx)
    {
        UpdateDeviceFromControl(ctx.control);
        if (_lockStack.Count == 0 || IsTopLock("hide_spot")) return;
        _crouchSpent = true;
        DispatchCancel();
    }

    private bool IsWalkingKey(InputControl control)
    {
        foreach (InputControl walking in _move.controls)
            if (walking == control) return true;
        return false;
    }

    private void OnUiReplay(InputAction.CallbackContext ctx) { UpdateDeviceFromControl(ctx.control); if (!Paused) UiReplayPressed?.Invoke(); }

    private void Navigate(InputControl control, Vector2Int direction)
    {
        UpdateDeviceFromControl(control);
        if (Paused) return;
        // The timed questions already read the walking keys through MoveRaw; passing them on as well would step twice.
        if (control.device is Keyboard && HasLock("interrogation") && IsWalkingKey(control)) return;
        UiNavigate?.Invoke(direction);
    }
}
