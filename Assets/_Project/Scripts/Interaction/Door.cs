using System;
using UnityEngine;

/// <summary>
/// Hinged door. Put this on the hinge pivot (door mesh + collider as children offset from the pivot).
/// Can require a key item; all prompt texts are serialized so they can be swapped for localized ones.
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

    private Quaternion _closedRot;
    private bool _open;
    private float _angle;           // current swing angle in degrees (0 = closed)
    private float _angleVelocity;

    public bool IsOpen => _open;
    public bool IsLocked => _locked;

    /// <summary>Raised on every Interact attempt, before lock handling (used by the door-voice system).</summary>
    public event Action<Door> InteractAttempted;

    private void Awake()
    {
        _closedRot = transform.localRotation;
        if (_audio == null)
        {
            // Own 3D source so a door never depends on scene wiring to be audible.
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 1.5f;
            _audio.maxDistance = 18f;
            AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
        }
    }

    public string GetPrompt() => _locked ? _lockedPrompt : (_open ? _closePrompt : _openPrompt);

    public void Interact(PlayerInteractor interactor)
    {
        InteractAttempted?.Invoke(this);
        if (_locked)
        {
            if (_requiredKey != null && interactor.Inventory != null && interactor.Inventory.Has(_requiredKey))
            {
                _locked = false;
            }
            else
            {
                Play(_lockedClip);
                return;
            }
        }
        _open = !_open;
        Play(_open ? _openClip : _closeClip);
    }

    /// <summary>Open or close from code (scare events). Plays the matching sound.</summary>
    public void SetOpen(bool open)
    {
        if (_open == open) return;
        _open = open;
        Play(_open ? _openClip : _closeClip);
    }

    public void Unlock() => _locked = false;
    public void Lock() => _locked = true;

    private void Update()
    {
        // Eased swing: slow start (heavy old door), fast middle, soft settle (SmoothDamp instead of a constant turn rate).
        float target = _open ? _openAngle : 0f;
        if (Mathf.Approximately(_angle, target) && Mathf.Abs(_angleVelocity) < 0.01f) return;
        _angle = Mathf.SmoothDamp(_angle, target, ref _angleVelocity, _open ? 0.38f : 0.3f, _speed * 2f);
        if (Mathf.Abs(_angle - target) < 0.05f && Mathf.Abs(_angleVelocity) < 0.5f) { _angle = target; _angleVelocity = 0f; }
        transform.localRotation = _closedRot * Quaternion.Euler(0f, _angle, 0f);
    }

    private void Play(AudioClip clip)
    {
        if (_audio != null && clip != null) _audio.PlayOneShot(clip);
    }
}
