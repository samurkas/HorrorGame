using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Interactive hiding sanctuary (e.g., Bedroom Wardrobe or Pantry alcove) with breath-holding (Spacebar,
/// gamepad South, or an on-screen button on touch screens).
/// Stepping inside conceals the player from the indoor hunts, turns off the flashlight automatically,
/// lets the player peek out through slatted doors, and tracks lung breath stamina. The hiding only works while
/// the breath is held when a hunter is close: otherwise HuntDirector walks up and calls <see cref="PullOpen"/>.
/// Running out of breath causes an audible gasp that brings it over.
/// </summary>
[NoAutoStaticsCleanup]
public class HideSpot : MonoBehaviour, IInteractable, IBackgroundTarget
{
    private const string LockOwner = "hide_spot";
    private const float SlideDuration = 0.42f;
    private const float CrouchHeight = 1.05f;
    private const float CrouchCenterY = 0.525f;
    private const float CrouchEyeHeight = 0.90f;
    private const float LowBreathThreshold = 0.35f;
    private const float HunterNearRadius = 4.5f;
    private const float BreathInhaleStopTime = 0.74f;
    private const float BreathExhaleStartTime = 0.84f;

    public static bool IsPlayerHidden { get; private set; }
    public static bool IsHoldingBreath { get; private set; }
    public static bool JustGaspedLoudly => Time.time < _gaspNoiseUntil;
    public static HideSpot ActiveSpot { get; private set; }

    private static float _gaspNoiseUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        IsPlayerHidden = false;
        IsHoldingBreath = false;
        ActiveSpot = null;
        _gaspNoiseUntil = 0f;
        _uiRoot = null;
        _breathFill = null;
        _hintText = null;
        _touchRoot = null;
        _holdLabel = null;
        _exitLabel = null;
        _touchHoldBreath = false;
    }

    [Header("Placement (Local Offsets)")]
    [SerializeField] private Vector3 _hideLocalOffset = new Vector3(0f, 0f, 0f);
    [SerializeField] private Vector3 _exitLocalOffset = new Vector3(-1.05f, 0f, 0f);
    [SerializeField] private Vector3 _peekLocalForward = new Vector3(-1f, 0f, 0f);

    [Header("View")]
    [SerializeField] private float _eyeHeight;
    [SerializeField] private float _peekYawLimit = 34f;
    [SerializeField] private float _peekPitchMin = -22f;
    [SerializeField] private float _peekPitchMax = 22f;

    [Header("Prompts")]
    [SerializeField] private string _enterKey = "#ui.hide_enter";
    [SerializeField] private string _exitKey = "#ui.hide_exit";

    [Header("Cloth (Optional)")]
    [SerializeField] private GameObject _clothDown;
    [SerializeField] private GameObject _clothUp;

    [Header("Breath")]
    [SerializeField] private float _maxBreathSeconds = 9.0f;
    [SerializeField] private float _breathRegenRate = 0.42f;
    [SerializeField] private AudioClip _doorCreakClip;
    [SerializeField] private AudioClip _exitClip;
    [SerializeField] private AudioClip _tornClip;
    [SerializeField] private AudioClip _gaspClip;

    private FirstPersonController _fpc;
    private CharacterController _cc;
    private PlayerLook _look;
    private PlayerInputReader _input;
    private Flashlight _flashlight;
    private HandsRig _hands;
    private Transform _camRoot;

    private Vector3 _savedWorldPos;
    private Quaternion _savedWorldRot;
    private Vector3 _savedCamLocalPos;
    private bool _flashlightWasOn;
    private float _breath = 1f;
    private bool _breathExhausted;
    private float _enteredAt;
    private float _exitedAt = -10f;
    private float _peekYaw;
    private float _peekPitch;

    // Low-spot crawl-in animation: drops down first so the camera never clips through the frame.
    private bool _sliding;
    private float _slideTime;
    private Vector3 _slideStartPos;
    private Vector3 _slideEndPos;
    private Quaternion _slideStartBodyRot;
    private Quaternion _slideEndBodyRot;
    private float _slideStartEyeY;
    private float _slideStartPitch;

    private bool _hasDoors;
    private bool _doorsChecked;

    // Breath cues, low-breath heartbeat and close-hunter tremor/haptic feedback.
    private AudioSource _breathAudio;
    private AudioSource _heartAudio;
    private AudioClip _breathClip;
    private AudioClip _heartClip;
    private bool _wasHoldingBreath;
    private float _breathStopAt;
    private float _nextBreathSoundAt;
    private float _heartTimer;
    private float _hunterProximity;
    private float _hunterHapticTimer;

    /// <summary>True for wardrobes with swinging leaves; cached so encounters never call Find in Update.</summary>
    public bool HasDoors
    {
        get
        {
            if (!_doorsChecked) CacheDoors();
            return _hasDoors;
        }
    }

    // Shared lightweight HUD overlay for breath meter & exit hint
    private static GameObject _uiRoot;
    private static Image _breathFill;
    private static TMP_Text _hintText;

    // Touch buttons: the touch overlay is hidden while this lock is held, so hiding brings its own.
    private static GameObject _touchRoot;
    private static TMP_Text _holdLabel;
    private static TMP_Text _exitLabel;
    private static bool _touchHoldBreath;
    private InputDeviceKind _textDevice;

    private static bool UsesTouch => Application.isMobilePlatform || PlayerInputReader.CurrentDevice == InputDeviceKind.Touch;

    private void Awake() => CacheDoors();

    private void CacheDoors()
    {
        _doorsChecked = true;
        _hasDoors = transform.Find("W_DoorL") != null || transform.Find("W_DoorR") != null;
    }

    private void SetClothLifted(bool lifted)
    {
        if (_clothDown != null && _clothDown.activeSelf == lifted) _clothDown.SetActive(!lifted);
        if (_clothUp != null && _clothUp.activeSelf != lifted) _clothUp.SetActive(lifted);
    }

    private string EnterPromptKey => string.IsNullOrEmpty(_enterKey) ? "#ui.hide_enter" : _enterKey;
    private string ExitPromptKey => string.IsNullOrEmpty(_exitKey) ? "#ui.hide_exit" : _exitKey;

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (ActiveSpot == this) ExitHideInternal(false);
        else SetClothLifted(false);
    }

    private void OnDestroy()
    {
        if (ActiveSpot == this) ExitHideInternal(false);
        else SetClothLifted(false);
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (ActiveSpot == this) RefreshTexts();
    }

    private void RefreshTexts()
    {
        _textDevice = PlayerInputReader.CurrentDevice;
        if (_hintText != null) _hintText.text = Loc.T(Loc.ForDevice("#ui.hide_controls"));
        if (_holdLabel != null) _holdLabel.text = Loc.T("#touch.hold_breath");
        if (_exitLabel != null) _exitLabel.text = Loc.T(ExitPromptKey);
    }

    public string GetPrompt()
    {
        if (ActiveSpot == this) return ExitPromptKey;
        return IsPlayerHidden ? string.Empty : EnterPromptKey;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (ActiveSpot == this)
        {
            ExitHide();
            return;
        }
        if (IsPlayerHidden || Time.time - _exitedAt < 0.45f) return;
        EnterHide();
    }

    private void EnterHide()
    {
        _fpc = FindAnyObjectByType<FirstPersonController>();
        if (_fpc == null) return;
        _cc = _fpc.GetComponent<CharacterController>();
        _look = _fpc.GetComponent<PlayerLook>();
        _input = _fpc.GetComponent<PlayerInputReader>();
        _flashlight = _fpc.GetComponentInChildren<Flashlight>(true);
        _hands = _fpc.GetComponent<HandsRig>();
        _camRoot = _fpc.transform.Find("CameraRoot"); // cached: Update() peeks with it every frame

        _savedWorldPos = _fpc.transform.position;
        _savedWorldRot = _fpc.transform.rotation;

        Vector3 hideWorld = transform.TransformPoint(_hideLocalOffset);
        if (_eyeHeight <= 0f) hideWorld.y = _savedWorldPos.y;
        Vector3 peekDir = transform.TransformDirection(_peekLocalForward);
        peekDir.y = 0f;
        if (peekDir.sqrMagnitude < 0.01f) peekDir = -_fpc.transform.forward;
        Quaternion targetBodyRot = Quaternion.LookRotation(peekDir.normalized, Vector3.up);

        if (_cc != null) _cc.enabled = false;
        _fpc.enabled = false;
        if (_look != null) _look.enabled = false;

        _savedCamLocalPos = _camRoot != null ? _camRoot.localPosition : Vector3.zero;
        _peekYaw = 0f;
        _peekPitch = 0f;

        if (_eyeHeight > 0f)
        {
            // Keep world eye position seamless on frame 0 while re-basing the body onto the floor height.
            float currentCamWorldY = _camRoot != null ? _camRoot.position.y : _savedWorldPos.y + 1.55f;
            _slideStartPos = new Vector3(_savedWorldPos.x, hideWorld.y, _savedWorldPos.z);
            _slideEndPos = hideWorld;
            _slideStartBodyRot = _savedWorldRot;
            _slideEndBodyRot = targetBodyRot;
            _slideStartEyeY = currentCamWorldY - hideWorld.y;
            float startPitch = _camRoot != null ? _camRoot.localEulerAngles.x : 0f;
            if (startPitch > 180f) startPitch -= 360f;
            _slideStartPitch = startPitch;
            _slideTime = 0f;
            _sliding = true;

            _fpc.transform.position = _slideStartPos;
            if (_camRoot != null)
                _camRoot.localPosition = new Vector3(_savedCamLocalPos.x, _slideStartEyeY, _savedCamLocalPos.z);
        }
        else
        {
            _sliding = false;
            _fpc.transform.position = hideWorld;
            _fpc.transform.rotation = targetBodyRot;
        }

        SetClothLifted(true);

        if (_flashlight != null)
        {
            _flashlightWasOn = _flashlight.IsOn;
            if (_flashlightWasOn) _flashlight.SetOn(false);
        }

        if (_doorCreakClip != null) AudioRouting.PlayOneShotAt(_doorCreakClip, transform.position + Vector3.up, AudioRouting.Bus.Sfx, 0.72f);
        else AudioRouting.PlayOneShotAt(ProceduralAudio.Creak(), transform.position + Vector3.up, AudioRouting.Bus.Sfx, 0.55f);

        IsPlayerHidden = true;
        IsHoldingBreath = false;
        ActiveSpot = this;
        _breath = 1f;
        _breathExhausted = false;
        _wasHoldingBreath = false;
        _breathStopAt = 0f;
        _nextBreathSoundAt = 0f;
        _heartTimer = 0f;
        _hunterProximity = 0f;
        _hunterHapticTimer = 0f;
        _enteredAt = Time.time;
        EnsureHideAudio();
        if (_input != null) _input.PushLock(LockOwner, ExitHide);
        EnsureHud();
        if (_uiRoot != null) _uiRoot.SetActive(true);
        if (_touchRoot != null) _touchRoot.SetActive(UsesTouch);
        RefreshTexts();
        PlaytestLog.Write("hide_enter", NightEvents.CurrentAct, NightEvents.NightSeconds, name);
    }

    public void ExitHide() => ExitHideInternal(true);

    private void ExitHideInternal(bool playSound)
    {
        if (ActiveSpot != this) return;
        _sliding = false;
        SetClothLifted(false);

        Vector3 exitWorld = transform.TransformPoint(_exitLocalOffset);
        if (_eyeHeight > 0f) exitWorld.y += _cc != null ? _cc.skinWidth : 0.05f;
        else exitWorld.y = _savedWorldPos.y;
        // Fallback to saved pos if exit offset would clip a wall
        if (Physics.CheckCapsule(exitWorld + Vector3.up * 0.4f, exitWorld + Vector3.up * 1.5f, 0.25f, ~0, QueryTriggerInteraction.Ignore))
            exitWorld = _savedWorldPos;

        if (_fpc != null)
        {
            _fpc.transform.position = exitWorld;
            _fpc.transform.rotation = _savedWorldRot;
            if (_camRoot != null)
            {
                if (_eyeHeight > 0f)
                    _camRoot.localPosition = new Vector3(_savedCamLocalPos.x, CrouchEyeHeight, _savedCamLocalPos.z);
                _camRoot.localRotation = Quaternion.identity;
            }
        }
        if (_look != null) _look.ResetPitch();
        if (_hands != null)
        {
            _hands.SetFearSource("breath_hold", 0f);
            _hands.SetFearSource("hide_hunter", 0f);
        }
        StopHideFeedback();
        if (_cc != null)
        {
            // Restore crawl-out at crouch height so FirstPersonController raises the camera smoothly.
            if (_eyeHeight > 0f)
            {
                _cc.height = CrouchHeight;
                _cc.center = new Vector3(0f, CrouchCenterY, 0f);
            }
            _cc.enabled = true;
        }
        if (_fpc != null) _fpc.enabled = true;
        if (_look != null) _look.enabled = true;
        if (_flashlight != null && _flashlightWasOn) _flashlight.SetOn(true);
        if (_input != null) _input.PopLock(LockOwner);

        if (playSound)
        {
            AudioClip exitClip = _exitClip != null ? _exitClip : _doorCreakClip;
            if (exitClip != null) AudioRouting.PlayOneShotAt(exitClip, transform.position + Vector3.up, AudioRouting.Bus.Sfx, 0.65f);
        }

        _exitedAt = Time.time;
        ClearStaticState();
        PlaytestLog.Write("hide_exit", NightEvents.CurrentAct, NightEvents.NightSeconds, name);
    }

    /// <summary>The floor point just outside the doors, where a hunter stands to listen or to open them.</summary>
    public Vector3 FrontPoint => transform.TransformPoint(_exitLocalOffset);

    /// <summary>The doors are torn open from outside and the player is dragged out.</summary>
    public void PullOpen()
    {
        if (ActiveSpot != this) return;
        if (_tornClip != null)
            AudioRouting.PlayOneShotAt(_tornClip, transform.position + Vector3.up, AudioRouting.Bus.Sfx, 1f);
        else
        {
            AudioClip creak = _doorCreakClip != null ? _doorCreakClip : ProceduralAudio.Creak();
            FoleyBank.Play(Foley.WardrobeTornOpen, transform.position + Vector3.up, 1f, creak);
        }
        ExitHide();
    }

    public static void ForceExit()
    {
        if (ActiveSpot != null)
        {
            ActiveSpot.ExitHide();
            return;
        }
        ClearStaticState();
    }

    private static void ClearStaticState()
    {
        IsPlayerHidden = false;
        IsHoldingBreath = false;
        ActiveSpot = null;
        _touchHoldBreath = false;
        if (_uiRoot != null) _uiRoot.SetActive(false);
        if (_touchRoot != null) _touchRoot.SetActive(false);
    }

    private void Update()
    {
        if (ActiveSpot != this) return;
        if (!NightEvents.IsRunning)
        {
            ExitHide();
            return;
        }

        if (_breathStopAt > 0f && _breathAudio != null && _breathAudio.isPlaying && _breathAudio.time >= _breathStopAt)
        {
            _breathAudio.Stop();
            _breathStopAt = 0f;
        }

        if (Time.timeScale <= 0f) return;

        if (_touchRoot != null && _touchRoot.activeSelf != UsesTouch) _touchRoot.SetActive(UsesTouch);
        if (_textDevice != PlayerInputReader.CurrentDevice) RefreshTexts();

        UpdateHunterProximity();

        if (_sliding)
        {
            UpdateSlide();
        }
        else if (_input != null)
        {
            // Allow subtle peeking left/right/up/down while inside the hiding place (cursor stays locked)
            Vector2 look = _input.LookDeltaRaw;
            _peekYaw = Mathf.Clamp(_peekYaw + look.x * 0.65f, -_peekYawLimit, _peekYawLimit);
            _peekPitch = Mathf.Clamp(_peekPitch - look.y * 0.65f, _peekPitchMin, _peekPitchMax);
            if (_camRoot != null)
            {
                if (_hunterProximity > 0.001f)
                {
                    float amp = _hunterProximity * (GameSettings.ReducedMotion ? 0.2f : 1f);
                    float t = Time.time * 13f;
                    float tx = (Mathf.PerlinNoise(t, 1.7f) - 0.5f) * 2f * 0.45f * amp;
                    float ty = (Mathf.PerlinNoise(4.3f, t) - 0.5f) * 2f * 0.45f * amp;
                    float tz = (Mathf.PerlinNoise(t * 0.8f, 9.1f) - 0.5f) * 2f * 0.35f * amp;
                    _camRoot.localRotation = Quaternion.Euler(_peekPitch + tx, _peekYaw + ty, tz);
                }
                else
                {
                    _camRoot.localRotation = Quaternion.Euler(_peekPitch, _peekYaw, 0f);
                }
            }
        }

        // Exit on E or Gamepad East (Escape is handled cleanly by PlayerInputReader's Cancel callback -> ExitHide)
        bool exitKey = Time.time - _enteredAt > 0.35f
            && ((Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame));
        if (exitKey)
        {
            ExitHide();
            return;
        }

        // Hold Space, Gamepad South or the touch button to hold breath silently!
        bool wantHold = _touchHoldBreath
            || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);

        if (wantHold && !_breathExhausted)
        {
            IsHoldingBreath = true;
            if (!_wasHoldingBreath) PlayBreathCue(true);
            _breath = Mathf.Max(0f, _breath - Time.deltaTime / _maxBreathSeconds);
            if (_hands != null) _hands.SetFearSource("breath_hold", (1f - _breath) * 0.5f);
            if (_breath <= 0.001f)
            {
                // Out of air -> loud desperate gasp that can give away your hiding spot!
                _breathExhausted = true;
                IsHoldingBreath = false;
                if (_breathAudio != null && _breathAudio.isPlaying) _breathAudio.Stop();
                _breathStopAt = 0f;
                _gaspNoiseUntil = Time.time + 3.2f;
                float gaspY = _eyeHeight > 0f ? _eyeHeight : 1.4f;
                if (_gaspClip != null) AudioRouting.PlayOneShotAt(_gaspClip, transform.position + Vector3.up * gaspY, AudioRouting.Bus.Sfx, 0.95f);
            }
        }
        else
        {
            if (_wasHoldingBreath && !_breathExhausted) PlayBreathCue(false);
            IsHoldingBreath = false;
            _breath = Mathf.Min(1f, _breath + _breathRegenRate * Time.deltaTime);
            if (_breathExhausted && _breath > 0.38f) _breathExhausted = false;
            if (_hands != null) _hands.SetFearSource("breath_hold", 0f);
        }
        _wasHoldingBreath = IsHoldingBreath;

        UpdateLowBreathHeartbeat();

        if (_breathFill != null)
        {
            RectTransform rt = _breathFill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(_breath), 1f);
            _breathFill.color = _breathExhausted
                ? new Color(0.85f, 0.22f, 0.16f, 0.92f)
                : (IsHoldingBreath ? new Color(0.55f, 0.80f, 1f, 0.92f) : new Color(0.82f, 0.84f, 0.86f, 0.65f));
        }
    }

    private void UpdateSlide()
    {
        if (_fpc == null) { _sliding = false; return; }
        _slideTime += Time.deltaTime;
        float u = Mathf.Clamp01(_slideTime / SlideDuration);

        // Drop height quickly in the first half so the view clears the frame before sliding under.
        float h = Mathf.Clamp01(u / 0.55f);
        float invH = 1f - h;
        float dropT = 1f - invH * invH * invH;
        float m = Mathf.Clamp01((u - 0.35f) / 0.65f);
        float moveT = m * m * (3f - 2f * m);
        float rotT = Mathf.SmoothStep(0f, 1f, u);

        _fpc.transform.position = Vector3.Lerp(_slideStartPos, _slideEndPos, moveT);
        _fpc.transform.rotation = Quaternion.Slerp(_slideStartBodyRot, _slideEndBodyRot, rotT);
        if (_camRoot != null)
        {
            float eyeY = Mathf.Lerp(_slideStartEyeY, _eyeHeight, dropT);
            _camRoot.localPosition = new Vector3(_savedCamLocalPos.x, eyeY, _savedCamLocalPos.z);
            _camRoot.localRotation = Quaternion.Euler(Mathf.Lerp(_slideStartPitch, 0f, rotT), 0f, 0f);
        }

        if (u >= 1f) _sliding = false;
    }

    private void EnsureHideAudio()
    {
        if (_breathClip == null) _breathClip = ProceduralAudio.CloseBreath();
        if (_heartClip == null) _heartClip = ProceduralAudio.Heartbeat();
        if (_breathAudio == null)
        {
            _breathAudio = gameObject.AddComponent<AudioSource>();
            _breathAudio.playOnAwake = false;
            _breathAudio.spatialBlend = 0f;
            AudioRouting.Route(_breathAudio, AudioRouting.Bus.Sfx);
        }
        if (_heartAudio == null)
        {
            _heartAudio = gameObject.AddComponent<AudioSource>();
            _heartAudio.playOnAwake = false;
            _heartAudio.spatialBlend = 0f;
            AudioRouting.Route(_heartAudio, AudioRouting.Bus.Sfx);
        }
    }

    private void StopHideFeedback()
    {
        if (_breathAudio != null) _breathAudio.Stop();
        if (_heartAudio != null) _heartAudio.Stop();
        _wasHoldingBreath = false;
        _breathStopAt = 0f;
        _heartTimer = 0f;
        _hunterProximity = 0f;
        _hunterHapticTimer = 0f;
    }

    // Reuses ProceduralAudio.CloseBreath(): 0..0.72 s is the inhale, 0.72..0.84 s is silence, 0.84..2.12 s is the exhale.
    private void PlayBreathCue(bool inhale)
    {
        if (_breathAudio == null || _breathClip == null) return;
        if (inhale && Time.time < _nextBreathSoundAt) return;
        _nextBreathSoundAt = Time.time + 0.22f;

        float bus = AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
        _breathAudio.Stop();
        _breathAudio.clip = _breathClip;
        if (inhale)
        {
            _breathAudio.time = 0f;
            _breathAudio.pitch = Random.Range(1.06f, 1.14f);
            _breathAudio.volume = 0.26f * bus;
            _breathStopAt = BreathInhaleStopTime;
        }
        else
        {
            _breathAudio.time = BreathExhaleStartTime;
            _breathAudio.pitch = Random.Range(0.92f, 1.0f);
            _breathAudio.volume = Mathf.Lerp(0.16f, 0.30f, 1f - _breath) * bus;
            _breathStopAt = 0f;
        }
        _breathAudio.Play();
    }

    private void UpdateLowBreathHeartbeat()
    {
        if (_breath >= LowBreathThreshold)
        {
            _heartTimer = 0f;
            return;
        }

        float low = Mathf.Clamp01(1f - _breath / LowBreathThreshold);
        _heartTimer -= Time.deltaTime;
        if (_heartTimer > 0f) return;

        if (_heartAudio != null && _heartClip != null)
        {
            _heartAudio.volume = AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
            _heartAudio.pitch = Mathf.Lerp(0.96f, 1.18f, low);
            _heartAudio.PlayOneShot(_heartClip, Mathf.Lerp(0.22f, 0.82f, low));
        }
        HapticsService.Heartbeat(Mathf.Lerp(0.2f, 0.85f, low));
        _heartTimer = Mathf.Lerp(0.95f, 0.42f, low);
    }

    private void UpdateHunterProximity()
    {
        float targetProx = 0f;
        HuntDirector hunt = HuntDirector.Instance;
        if (hunt != null && hunt.TryGetActiveHunterPosition(out Vector3 hunterPos))
        {
            Vector3 refPos = _fpc != null ? _fpc.transform.position : transform.position;
            if (Mathf.Abs(hunterPos.y - refPos.y) < 2.5f)
            {
                float dx = hunterPos.x - refPos.x;
                float dz = hunterPos.z - refPos.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < HunterNearRadius) targetProx = 1f - dist / HunterNearRadius;
            }
        }

        _hunterProximity = Mathf.MoveTowards(_hunterProximity, targetProx, Time.deltaTime * 2.5f);
        if (_hands != null) _hands.SetFearSource("hide_hunter", _hunterProximity * 0.55f);

        if (targetProx > 0f)
        {
            _hunterHapticTimer -= Time.deltaTime;
            if (_hunterHapticTimer <= 0f)
            {
                HapticsService.Pulse(Mathf.Lerp(0.08f, 0.28f, targetProx), Mathf.Lerp(0.02f, 0.12f, targetProx), 0.18f);
                _hunterHapticTimer = 0.22f;
            }
        }
        else
        {
            _hunterHapticTimer = 0f;
        }
    }

    private static void EnsureHud()
    {
        if (_uiRoot != null) return;
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;

        // A dark plate, for the torch may lie on a pale floor right behind the words; low enough to end below the subtitles.
        _uiRoot = new GameObject("HideSpotHud", typeof(RectTransform), typeof(Image));
        Image plate = _uiRoot.GetComponent<Image>();
        plate.color = new Color(0.012f, 0.014f, 0.02f, 0.6f);
        plate.raycastTarget = false;
        _uiRoot.transform.SetParent(hud.transform, false);
        // Keep below Subtitle / Fade / PauseMenu so pause & ending screens always cover HideSpotHud.
        Transform fade = hud.transform.Find("Fade");
        if (fade != null) _uiRoot.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex() - 1));
        else _uiRoot.transform.SetAsFirstSibling();
        RectTransform rt = _uiRoot.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 10f);
        rt.sizeDelta = new Vector2(540f, 60f);

        GameObject barBg = new GameObject("BreathBg", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(_uiRoot.transform, false);
        RectTransform brt = barBg.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.15f, 0f);
        brt.anchorMax = new Vector2(0.85f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 9f);
        brt.sizeDelta = new Vector2(0f, 12f);
        barBg.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.72f);

        GameObject fill = new GameObject("BreathFill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(barBg.transform, false);
        RectTransform frt = fill.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(2f, 2f);
        frt.offsetMax = new Vector2(-2f, -2f);
        _breathFill = fill.GetComponent<Image>();
        _breathFill.color = new Color(0.65f, 0.82f, 0.98f, 0.85f);

        GameObject txtGo = new GameObject("HideHint", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(_uiRoot.transform, false);
        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0f);
        trt.anchorMax = new Vector2(1f, 0f);
        trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0f, 24f);
        trt.sizeDelta = new Vector2(0f, 36f);
        _hintText = txtGo.GetComponent<TextMeshProUGUI>();
        _hintText.fontSize = 22f;
        _hintText.alignment = TextAlignmentOptions.Center;
        _hintText.color = new Color(0.95f, 0.90f, 0.80f, 0.90f);
        _hintText.raycastTarget = false;

        // Inherit font from Subtitle if present so Turkish glyphs render cleanly
        TMP_Text refTxt = hud.GetComponentInChildren<TMP_Text>(true);
        if (refTxt != null && refTxt.font != null) _hintText.font = refTxt.font;

        _uiRoot.SetActive(false);
        BuildTouchControls(hud.transform, _hintText.font);
    }

    // Full-screen holder (inside the safe area) for the two thumb buttons: breath on the right, exit on the left.
    private static void BuildTouchControls(Transform hud, TMP_FontAsset font)
    {
        _touchRoot = new GameObject("HideSpotTouch", typeof(RectTransform), typeof(SafeAreaFitter));
        _touchRoot.transform.SetParent(hud, false);   // SafeAreaFitter has already set the anchors
        _touchRoot.transform.SetSiblingIndex(_uiRoot.transform.GetSiblingIndex() + 1);

        GameObject hold = CreateTouchButton("BtnHoldBreath", new Vector2(1f, 0f), new Vector2(-180f, 210f), new Vector2(260f, 140f), font, out _holdLabel);
        hold.AddComponent<BreathHoldPad>();

        GameObject exit = CreateTouchButton("BtnHideExit", new Vector2(0f, 0f), new Vector2(180f, 210f), new Vector2(260f, 96f), font, out _exitLabel);
        exit.AddComponent<Button>().onClick.AddListener(OnTouchExit);

        _touchRoot.SetActive(false);
    }

    private static GameObject CreateTouchButton(string name, Vector2 anchor, Vector2 position, Vector2 size, TMP_FontAsset font, out TMP_Text label)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(_touchRoot.transform, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.55f);

        GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(go.transform, false);
        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
        tmp.fontSizeMax = 24f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        RectTransform trt = tmp.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(8f, 4f);
        trt.offsetMax = new Vector2(-8f, -4f);

        label = tmp;
        return go;
    }

    private static void OnTouchExit()
    {
        if (ActiveSpot != null && Time.time - ActiveSpot._enteredAt > 0.35f) ActiveSpot.ExitHide();
    }

    /// <summary>Breath is held for as long as the finger stays on the button.</summary>
    private class BreathHoldPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public void OnPointerDown(PointerEventData eventData) => _touchHoldBreath = true;

        public void OnPointerUp(PointerEventData eventData) => _touchHoldBreath = false;

        private void OnDisable() => _touchHoldBreath = false;
    }
}
