using UnityEngine;

/// <summary>
/// Sliding drawer (or a chest lid when <c>_rotate</c> is used). Put on the moving part; it moves
/// by <c>_openOffset</c> in local space, or rotates by <c>_openEuler</c> if <c>_rotate</c> is true.
/// </summary>
public class Drawer : MonoBehaviour, IInteractable
{
    [SerializeField] private bool _rotate;
    [SerializeField] private Vector3 _openOffset = new Vector3(0f, 0f, 0.4f);
    [SerializeField] private Vector3 _openEuler = new Vector3(-100f, 0f, 0f);
    [SerializeField] private float _speed = 4f;

    [Header("Lock")]
    [SerializeField] private bool _locked;
    [SerializeField] private ItemData _requiredKey;

    [Header("Prompts")]
    [SerializeField] private string _openPrompt = "#ui.open";
    [SerializeField] private string _closePrompt = "#ui.close";
    [SerializeField] private string _lockedPrompt = "#ui.locked";

    [Header("Audio")]
    [SerializeField, Range(0f, 1f)] private float _creakVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _slamVolume = 0.35f;
    [Tooltip("Optional real drawer slide/creak SFX; falls back to cached procedural creak.")]
    [SerializeField] private AudioClip _creakClip;
    [Tooltip("Optional real drawer settle/thump SFX; falls back to cached procedural thump.")]
    [SerializeField] private AudioClip _slamClip;

    private Vector3 _closedPos;
    private Quaternion _closedRot;
    private bool _open;
    private bool _settledSoundPending;
    private AudioSource _audio;
    private AudioClip _creak;
    private AudioClip _thump;
    private AudioClip _recordedCreak;
    private AudioClip _recordedThump;
    private Inventory _inventory;

    public bool IsOpen => _open;

    private void Awake()
    {
        _closedPos = transform.localPosition;
        _closedRot = transform.localRotation;

        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 1f;
        _audio.minDistance = 1f;
        _audio.maxDistance = 8f;
        AudioRouting.Route(_audio, AudioRouting.Bus.Sfx);
        _recordedCreak = _creakClip != null ? _creakClip : FoleyBank.Get(Foley.DrawerOpen);
        _recordedThump = _slamClip != null ? _slamClip : FoleyBank.Get(Foley.DrawerShut);
        _creak = _recordedCreak != null ? _recordedCreak : ProceduralAudio.Creak();
        _thump = _recordedThump != null ? _recordedThump : ProceduralAudio.Thump();
    }

    private string UnlockFlag => "unlocked_drawer_" + gameObject.name;

    private void Start()
    {
        if (_locked && GameFlags.Has(UnlockFlag)) _locked = false;
    }

    public string GetPrompt()
    {
        if (!_locked) return _open ? _closePrompt : _openPrompt;
        if (_requiredKey != null)
        {
            // GetPrompt runs every frame while the drawer is looked at: find the inventory once.
            if (_inventory == null) _inventory = FindAnyObjectByType<Inventory>();
            // Same wording as Door ("#ui.unlock" never existed in the string table and showed as a raw key).
            if (_inventory != null && _inventory.Has(_requiredKey))
                return Loc.T("#ui.unlock_with") + " (" + Loc.T(_requiredKey.DisplayName) + ")";
        }
        return _lockedPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_locked)
        {
            if (_requiredKey != null && interactor != null && interactor.Inventory != null && interactor.Inventory.Has(_requiredKey))
            {
                _locked = false;
                GameFlags.Set(UnlockFlag);
            }
            else
            {
                _audio.pitch = 0.85f;
                _audio.PlayOneShot(_thump, 0.45f);
                HudMessages hud = FindAnyObjectByType<HudMessages>();
                if (hud != null) hud.ShowSubtitle(_lockedPrompt, 2.2f, true);
                return;
            }
        }
        _open = !_open;
        _audio.pitch = _open ? Random.Range(0.9f, 1.05f) : Random.Range(1.0f, 1.15f);
        _audio.PlayOneShot(_creak, _creakVolume);
        _settledSoundPending = !_open;   // closing ends with a soft knock when it meets the frame
    }

    private void Update()
    {
        float t = 1f - Mathf.Exp(-_speed * Time.deltaTime);
        bool arrived;
        if (_rotate)
        {
            Quaternion target = _open ? _closedRot * Quaternion.Euler(_openEuler) : _closedRot;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, t);
            arrived = Quaternion.Angle(transform.localRotation, target) < 1.5f;
        }
        else
        {
            Vector3 target = _open ? _closedPos + _openOffset : _closedPos;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, t);
            arrived = (transform.localPosition - target).sqrMagnitude < 0.0004f;
        }

        if (_settledSoundPending && arrived)
        {
            _settledSoundPending = false;
            // The synthetic thump is far too low for a drawer; the recording is already right.
            _audio.pitch = _recordedThump != null ? Random.Range(0.94f, 1.06f) : Random.Range(1.5f, 1.8f);
            _audio.PlayOneShot(_thump, _slamVolume);
        }
    }
}
