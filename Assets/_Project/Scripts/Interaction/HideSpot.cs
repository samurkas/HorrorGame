using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Interactive hiding sanctuary (e.g., Bedroom Wardrobe or Pantry alcove) with Spacebar breath-holding.
/// Stepping inside conceals the player from the indoor hunts, turns off the flashlight automatically,
/// lets the player peek out through slatted doors, and tracks lung breath stamina. The hiding only works while
/// the breath is held when a hunter is close: otherwise HuntDirector walks up and calls <see cref="PullOpen"/>.
/// Running out of breath causes an audible gasp that brings it over.
/// </summary>
[NoAutoStaticsCleanup]
public class HideSpot : MonoBehaviour, IInteractable
{
    private const string LockOwner = "hide_spot";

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
    }

    [Header("Placement (Local Offsets)")]
    [SerializeField] private Vector3 _hideLocalOffset = new Vector3(0f, 0f, 0f);
    [SerializeField] private Vector3 _exitLocalOffset = new Vector3(-1.05f, 0f, 0f);
    [SerializeField] private Vector3 _peekLocalForward = new Vector3(-1f, 0f, 0f);

    [Header("Breath")]
    [SerializeField] private float _maxBreathSeconds = 9.0f;
    [SerializeField] private float _breathRegenRate = 0.42f;
    [SerializeField] private AudioClip _doorCreakClip;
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
    private bool _flashlightWasOn;
    private float _breath = 1f;
    private bool _breathExhausted;
    private float _enteredAt;
    private float _exitedAt = -10f;
    private float _peekYaw;
    private float _peekPitch;

    // Shared lightweight HUD overlay for breath meter & exit hint
    private static GameObject _uiRoot;
    private static Image _breathFill;
    private static TMP_Text _hintText;

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (ActiveSpot == this) ExitHide();
    }

    private void OnDestroy()
    {
        if (ActiveSpot == this) ExitHide();
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (ActiveSpot == this && _hintText != null)
            _hintText.text = Loc.T("#ui.hide_controls");
    }

    public string GetPrompt()
    {
        if (ActiveSpot == this) return "#ui.hide_exit";
        return IsPlayerHidden ? string.Empty : "#ui.hide_enter";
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
        hideWorld.y = _savedWorldPos.y;
        Vector3 peekDir = transform.TransformDirection(_peekLocalForward);
        peekDir.y = 0f;
        if (peekDir.sqrMagnitude < 0.01f) peekDir = -_fpc.transform.forward;

        if (_cc != null) _cc.enabled = false;
        _fpc.enabled = false;
        if (_look != null) _look.enabled = false;

        _fpc.transform.position = hideWorld;
        _fpc.transform.rotation = Quaternion.LookRotation(peekDir.normalized, Vector3.up);
        _peekYaw = 0f;
        _peekPitch = 0f;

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
        _enteredAt = Time.time;
        if (_input != null) _input.PushLock(LockOwner, ExitHide);
        EnsureHud();
        if (_uiRoot != null) _uiRoot.SetActive(true);
        if (_hintText != null) _hintText.text = Loc.T("#ui.hide_controls");
        PlaytestLog.Write("hide_enter", NightEvents.CurrentAct, NightEvents.NightSeconds, name);
    }

    public void ExitHide()
    {
        if (ActiveSpot != this) return;
        Vector3 exitWorld = transform.TransformPoint(_exitLocalOffset);
        exitWorld.y = _savedWorldPos.y;
        // Fallback to saved pos if exit offset would clip a wall
        if (Physics.CheckCapsule(exitWorld + Vector3.up * 0.4f, exitWorld + Vector3.up * 1.5f, 0.25f, ~0, QueryTriggerInteraction.Ignore))
            exitWorld = _savedWorldPos;

        if (_fpc != null)
        {
            _fpc.transform.position = exitWorld;
            _fpc.transform.rotation = _savedWorldRot;
            if (_camRoot != null) _camRoot.localRotation = Quaternion.identity;
        }
        if (_look != null) _look.ResetPitch();
        if (_hands != null) _hands.SetFearSource("breath_hold", 0f);
        if (_cc != null) _cc.enabled = true;
        if (_fpc != null) _fpc.enabled = true;
        if (_look != null) _look.enabled = true;
        if (_flashlight != null && _flashlightWasOn) _flashlight.SetOn(true);
        if (_input != null) _input.PopLock(LockOwner);

        if (_doorCreakClip != null) AudioRouting.PlayOneShotAt(_doorCreakClip, transform.position + Vector3.up, AudioRouting.Bus.Sfx, 0.65f);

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
        AudioClip creak = _doorCreakClip != null ? _doorCreakClip : ProceduralAudio.Creak();
        AudioRouting.PlayOneShotAt(creak, transform.position + Vector3.up, AudioRouting.Bus.Sfx, 1f);
        AudioRouting.PlayOneShotAt(ProceduralAudio.Thump(), transform.position + Vector3.up, AudioRouting.Bus.Sfx, 1f);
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
        if (_uiRoot != null) _uiRoot.SetActive(false);
    }

    private void Update()
    {
        if (ActiveSpot != this) return;
        if (!NightEvents.IsRunning)
        {
            ExitHide();
            return;
        }

        if (Time.timeScale <= 0f) return;

        // Allow subtle peeking left/right/up/down while inside the wardrobe (cursor stays locked)
        if (_input != null)
        {
            Vector2 look = _input.LookDeltaRaw;
            _peekYaw = Mathf.Clamp(_peekYaw + look.x * 0.65f, -34f, 34f);
            _peekPitch = Mathf.Clamp(_peekPitch - look.y * 0.65f, -22f, 22f);
            if (_camRoot != null)
                _camRoot.localRotation = Quaternion.Euler(_peekPitch, _peekYaw, 0f);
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

        // Hold Space (or Gamepad South) to hold breath silently!
        bool wantHold = (Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
            || (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);

        if (wantHold && !_breathExhausted)
        {
            IsHoldingBreath = true;
            _breath = Mathf.Max(0f, _breath - Time.deltaTime / _maxBreathSeconds);
            if (_hands != null) _hands.SetFearSource("breath_hold", (1f - _breath) * 0.5f);
            if (_breath <= 0.001f)
            {
                // Out of air -> loud desperate gasp that can give away your hiding spot!
                _breathExhausted = true;
                IsHoldingBreath = false;
                _gaspNoiseUntil = Time.time + 3.2f;
                if (_gaspClip != null) AudioRouting.PlayOneShotAt(_gaspClip, transform.position + Vector3.up * 1.4f, AudioRouting.Bus.Sfx, 0.95f);
            }
        }
        else
        {
            IsHoldingBreath = false;
            _breath = Mathf.Min(1f, _breath + _breathRegenRate * Time.deltaTime);
            if (_breathExhausted && _breath > 0.38f) _breathExhausted = false;
            if (_hands != null) _hands.SetFearSource("breath_hold", 0f);
        }

        if (_breathFill != null)
        {
            RectTransform rt = _breathFill.rectTransform;
            rt.anchorMax = new Vector2(Mathf.Clamp01(_breath), 1f);
            _breathFill.color = _breathExhausted
                ? new Color(0.85f, 0.22f, 0.16f, 0.92f)
                : (IsHoldingBreath ? new Color(0.55f, 0.80f, 1f, 0.92f) : new Color(0.82f, 0.84f, 0.86f, 0.65f));
        }
    }

    private static void EnsureHud()
    {
        if (_uiRoot != null) return;
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;

        _uiRoot = new GameObject("HideSpotHud", typeof(RectTransform));
        _uiRoot.transform.SetParent(hud.transform, false);
        // Keep below Subtitle / Fade / PauseMenu so pause & ending screens always cover HideSpotHud.
        Transform fade = hud.transform.Find("Fade");
        if (fade != null) _uiRoot.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex() - 1));
        else _uiRoot.transform.SetAsFirstSibling();
        RectTransform rt = _uiRoot.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 36f);
        rt.sizeDelta = new Vector2(540f, 66f);

        GameObject barBg = new GameObject("BreathBg", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(_uiRoot.transform, false);
        RectTransform brt = barBg.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.15f, 0f);
        brt.anchorMax = new Vector2(0.85f, 0f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 4f);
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
    }
}
