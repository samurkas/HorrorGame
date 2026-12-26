using System;
using UnityEngine;

/// <summary>
/// Hinged door. Put this on the hinge pivot (door mesh + collider as children offset from the pivot).
/// Supports key unlocking with persistent <see cref="GameFlags"/> state and localized HUD feedback.
/// </summary>
public class Door : MonoBehaviour, IInteractable
{
    [SerializeField] private float _openAngle = 100f;
    [SerializeField] private float _speed = 140f;           // degrees per second

    [Header("Lock")]
    [SerializeField] private bool _locked;
    [SerializeField] private ItemData _requiredKey;

    [Header("Prompts")]
    [SerializeField] private string _openPrompt = "#ui.open";
    [SerializeField] private string _closePrompt = "#ui.close";
    [SerializeField] private string _lockedPrompt = "#ui.locked";

    [Header("Audio (optional)")]
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _openClip;
    [SerializeField] private AudioClip _closeClip;
    [SerializeField] private AudioClip _lockedClip;
    [SerializeField] private AudioClip _rattleClip;

    private Quaternion _closedRot;
    private bool _open;
    private float _angle;
    private float _angleVelocity;
    private float _rattleUntil;
    private HudMessages _hud;
    private Inventory _inventory;

    // Opened toward the player, a solid leaf sweeps them into the corner behind it. So while it swings, and after that
    // until they have stepped out of it, it lets them through. Hardly ajar it is still a wall: somebody may be holding it
    // shut from the other side.
    private const float SwingsFrom = 12f;   // degrees
    private Collider[] _leaf;
    private CharacterController _body;
    private bool _letsThrough;

    public bool IsOpen => _open;
    public bool IsLocked => _locked;
    /// <summary>Pose and middle of the closed leaf, also when the save has opened it before anybody's Start.</summary>
    public Quaternion ClosedLocalRotation => _closedRot;
    public Vector3 ClosedCenter { get; private set; }
    /// <summary>The leaf no longer answers to the player's hand (the finale stands in this doorway).</summary>
    public bool HoldOpen { get; set; }
    /// <summary>
    /// The bolt is on, but the player's hand would draw it (a voice is outside). The label then says "open", not
    /// "locked": whoever only wants to check the lock must not die of it.
    /// </summary>
    public bool HandDrawsBolt { get; set; }
    public string UnlockFlag => "unlocked_" + gameObject.name;

    // Opening the front door is an ending or the finale, never a state to come back to.
    private bool RemembersOpen => gameObject.name != "Door_Front";

    public event Action<Door> InteractAttempted;

    private void Awake()
    {
        _closedRot = transform.localRotation;
        _leaf = GetComponentsInChildren<Collider>();
        ClosedCenter = _leaf.Length > 0 ? _leaf[0].bounds.center : transform.position + Vector3.up;
        // Before any Start, so that nobody who reads the doors there takes this for a door that has just moved.
        if (_locked && GameFlags.Has(UnlockFlag)) _locked = false;
        if (!_locked && RemembersOpen && SaveSystem.IsDoorOpen(gameObject.name))
        {
            _open = true;
            _angle = _openAngle;
            transform.localRotation = _closedRot * Quaternion.Euler(0f, _angle, 0f);
        }
        if (_audio == null)
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 1.5f;
            _audio.maxDistance = 18f;
        }
        // Route inspector-assigned sources too, or they would ignore the SFX volume slider.
        AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
    }

    private void Start()
    {
        _hud = FindAnyObjectByType<HudMessages>();
        _inventory = FindAnyObjectByType<Inventory>();
        FirstPersonController player = FindAnyObjectByType<FirstPersonController>();
        if (player != null) _body = player.GetComponent<CharacterController>();
    }

    private void Remember()
    {
        if (RemembersOpen && NightEvents.IsRunning) SaveSystem.SetDoorOpen(gameObject.name, _open);
    }

    public string GetPrompt()
    {
        if (HoldOpen && _open) return string.Empty;
        if (_locked && !HandDrawsBolt)
        {
            if (_requiredKey != null && _inventory != null && _inventory.Has(_requiredKey))
                return Loc.T("#ui.unlock_with") + " (" + Loc.T(_requiredKey.DisplayName) + ")";
            return _lockedPrompt;
        }
        return _open ? _closePrompt : _openPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (HoldOpen && _open) return;
        InteractAttempted?.Invoke(this);
        if (_locked)
        {
            Inventory inv = interactor != null ? interactor.Inventory : _inventory;
            if (_requiredKey != null && inv != null && inv.Has(_requiredKey))
            {
                _locked = false;
                GameFlags.Set(UnlockFlag);
                if (_hud != null)
                    _hud.ShowSystemMessage(Loc.T("#ui.door_unlocked") + " (" + Loc.T(_requiredKey.DisplayName) + ")", 3.5f, true);
            }
            else
            {
                Play(_lockedClip != null ? _lockedClip : ProceduralAudio.Knock(1, 0.2f));
                if (_hud != null && _requiredKey != null)
                    _hud.ShowSystemMessage(Loc.T("#ui.need_key_prefix") + " " + Loc.T(_requiredKey.DisplayName), 3.2f, true);
                return;
            }
        }
        _open = !_open;
        Remember();
        Play(_open ? _openClip : _closeClip);
    }

    /// <summary>Open or close from code (scare events). Plays the matching sound.</summary>
    public void SetOpen(bool open)
    {
        if (_open == open) return;
        _open = open;
        Remember();
        Play(_open ? _openClip : _closeClip);
    }

    /// <summary>Thrown shut by something else: the leaf hits the frame at once, with the hard part of the sound.</summary>
    public void SlamShut(float violence = 6f)
    {
        if (!_open) return;
        _open = false;
        Remember();
        _angleVelocity = -Mathf.Sign(_openAngle) * _speed * Mathf.Max(1f, violence);
        AudioClip slam = FoleyBank.Get(Foley.DoorSlam);
        Play(slam != null ? slam : _closeClip);
    }

    /// <summary>
    /// Torn open from the other side: lock ignored, the leaf flung to its stop much faster than a hand opens it.
    /// </summary>
    public void ForceOpen(float violence = 4f)
    {
        _locked = false;
        _rattleUntil = 0f;
        if (!_open) Play(_openClip);
        _open = true;
        Remember();
        _angleVelocity = Mathf.Sign(_openAngle) * _speed * Mathf.Max(1f, violence);
    }

    /// <summary>Opens the lock from code. Without remember it is locked again after a reload.</summary>
    public void Unlock(bool remember = true)
    {
        _locked = false;
        if (remember) GameFlags.Set(UnlockFlag);
    }

    public void Lock() => _locked = true;

    /// <summary>Violently shudders a closed/locked door as if someone is trying the latch from outside.</summary>
    public void Rattle(float duration = 1.25f)
    {
        if (_open) return;
        _rattleUntil = Mathf.Max(_rattleUntil, Time.time + Mathf.Max(0.2f, duration));
        Play(_rattleClip != null ? _rattleClip : _lockedClip);
    }

    private void Update()
    {
        if (!_open && Time.time < _rattleUntil)
        {
            float shake = Mathf.Sin(Time.time * 52f) * 2.2f + Mathf.Cos(Time.time * 37f) * 1.1f;
            transform.localRotation = _closedRot * Quaternion.Euler(0f, shake, 0f);
            if (_letsThrough && !PlayerInLeaf()) LetThrough(false);   // nobody walks through a leaf that is being shaken
            return;
        }
        float target = _open ? _openAngle : 0f;
        if (Mathf.Approximately(_angle, target) && Mathf.Abs(_angleVelocity) < 0.01f)
        {
            transform.localRotation = _closedRot * Quaternion.Euler(0f, _angle, 0f);
            if (_letsThrough && !PlayerInLeaf()) LetThrough(false);
            return;
        }
        bool swings = Mathf.Abs(_angle) > SwingsFrom;
        if (swings && !_letsThrough) LetThrough(true);
        else if (!swings && _letsThrough && !PlayerInLeaf()) LetThrough(false);
        _angle = Mathf.SmoothDamp(_angle, target, ref _angleVelocity, _open ? 0.38f : 0.3f, _speed * 2f);
        if (Mathf.Abs(_angle - target) < 0.05f && Mathf.Abs(_angleVelocity) < 0.5f) { _angle = target; _angleVelocity = 0f; }
        transform.localRotation = _closedRot * Quaternion.Euler(0f, _angle, 0f);
    }

    private void LetThrough(bool on)
    {
        if (_body == null) return;
        _letsThrough = on;
        for (int i = 0; i < _leaf.Length; i++)
            if (_leaf[i] != null) Physics.IgnoreCollision(_leaf[i], _body, on);
    }

    private bool PlayerInLeaf()
    {
        Vector3 middle = _body.transform.TransformPoint(_body.center);
        float reach = _body.radius + _body.skinWidth;
        for (int i = 0; i < _leaf.Length; i++)
        {
            if (_leaf[i] == null) continue;
            Vector3 gap = _leaf[i].ClosestPoint(middle) - middle;
            gap.y = 0f;
            if (gap.sqrMagnitude < reach * reach) return true;
        }
        return false;
    }

    private void Play(AudioClip clip)
    {
        if (_audio != null && clip != null) _audio.PlayOneShot(clip);
    }
}
