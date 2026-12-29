using UnityEngine;

/// <summary>
/// The creature seen from the yard. A few seconds after the player steps outside, it appears far off in
/// the dark and walks toward the house. Direct flashlight beams slow it at a distance, while letting it
/// close in snuffs the light and deals a heavy cold/health shock. Leaving the front door open while
/// retreating brings a scratching sound at the threshold. No on-screen text explains any of it.
/// </summary>
public class OutdoorStalker : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private Transform _player;
    [SerializeField] private Transform _figure;
    [Tooltip("What it walks toward (a point inside the house, e.g. the stove).")]
    [SerializeField] private Transform _houseCenter;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private TensionDirector _tension;
    [SerializeField] private Flashlight _flashlight;
    [SerializeField] private Door _frontDoor;

    [Header("Behaviour")]
    [SerializeField] private float _delayOutdoors = 5.0f;
    [SerializeField] private float _spawnDistance = 15.5f;
    [SerializeField] private float _speedUnseen = 2.1f;
    [SerializeField] private float _speedSeen = 1.4f;
    [SerializeField] private float _speedFlashlit = 0.7f;
    [SerializeField] private float _vanishDistance = 8.5f;
    [SerializeField] private float _strikeDistance = 4.2f;
    [SerializeField] private float _flashlightSuppressSeconds = 2.4f;
    [SerializeField] private float _strikeWarmthLoss = 0.32f;
    [SerializeField] private float _strikeHealthLoss = 0.25f;
    [SerializeField] private float _cooldownSeconds = 18f;
    [Range(0f, 1f)] [SerializeField] private float _repeatChance = 0.85f;

    [Header("Audio")]
    [SerializeField] private AudioClip[] _snowStepClips;
    [SerializeField] private AudioClip _breathClipAsset;
    [SerializeField] private AudioClip _stingClipAsset;
    [SerializeField] private AudioClip _scratchClipAsset;

    private bool _active;
    private float _outdoorTime;
    private float _cooldown;
    private int _appearances;
    private Camera _cam;
    private AudioSource _sfx;
    private AudioClip _shockClip;
    private AudioClip _scratchClip;
    private AudioClip _breathClip;
    private float _stepTimer;
    private int _stepIndex;
    private float _openDoorCheckTimer;
    private bool _pendingDoorCheck;
    private Door _yardDoor;
    private PlayerInputReader _input;

    public bool IsVisible => _active;

    private void Awake()
    {
        _cam = Camera.main;
        _input = FindAnyObjectByType<PlayerInputReader>();
        if (_figure != null) _figure.gameObject.SetActive(false);
        if (_flashlight == null && _player != null) _flashlight = _player.GetComponentInChildren<Flashlight>(true);
        Door[] doors = FindObjectsByType<Door>();
        for (int i = 0; i < doors.Length; i++)
        {
            if (_frontDoor == null && doors[i].name == "Door_Front") _frontDoor = doors[i];
            if (_yardDoor == null && doors[i].name == "Door_Yard") _yardDoor = doors[i];
        }
        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;
        AudioRouting.Route(_sfx, AudioRouting.Bus.Sfx);
        _shockClip = _stingClipAsset != null ? _stingClipAsset : ProceduralAudio.HorrorSting();
        _scratchClip = _scratchClipAsset != null ? _scratchClipAsset : ProceduralAudio.Scratch();
        _breathClip = _breathClipAsset != null ? _breathClipAsset : ProceduralAudio.CloseBreath();
        if (GetComponent<YardDoorWind>() == null)
            gameObject.AddComponent<YardDoorWind>().Configure(_yardDoor, _player, _figure);
    }

    private void OnDisable() => Vanish();

    private bool HasOpenExteriorDoor() =>
        (_frontDoor != null && _frontDoor.IsOpen) || (_yardDoor != null && _yardDoor.IsOpen);

    private void Update()
    {
        // Yield Figure_Stalker completely during the 1985 Flashback, Interrogation, Ending, or open Note/UI modals!
        if (Flashback1985Director.IsRunning || !NightEvents.IsRunning)
        {
            if (_active)
            {
                _active = false;
                if (_hands != null) _hands.SetFearSource("stalker", 0f);
                if (!Flashback1985Director.IsRunning && _figure != null) _figure.gameObject.SetActive(false);
            }
            _outdoorTime = 0f;
            return;
        }
        if (_input != null && !_input.GameplayEnabled) return;

        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        if (_cam == null) _cam = Camera.main;

        if (_pendingDoorCheck)
        {
            _openDoorCheckTimer -= Time.deltaTime;
            if (!HasOpenExteriorDoor())
            {
                _pendingDoorCheck = false;
            }
            else if (_openDoorCheckTimer <= 0f)
            {
                _pendingDoorCheck = false;
                TriggerOpenDoorWarning();
            }
        }

        if (!_cold.IsOutdoors)
        {
            _outdoorTime = 0f;
            if (_active)
            {
                bool doorLeftOpen = HasOpenExteriorDoor();
                Vanish();
                if (doorLeftOpen)
                {
                    _pendingDoorCheck = true;
                    _openDoorCheckTimer = 2.2f;
                }
            }
            return;
        }

        _outdoorTime += Time.deltaTime;
        if (!_active)
        {
            if (_outdoorTime >= _delayOutdoors && _cooldown <= 0f) TrySpawn();
            return;
        }
        // It stands and waits while the player leans over the well: no blow during a scene that holds them there.
        if (!WellInteractable.AnyBusy) Walk();
    }

    private void TrySpawn()
    {
        _cooldown = _cooldownSeconds;
        if (_appearances > 0 && Random.value > _repeatChance) return;
        if (_figure == null || _houseCenter == null || _cam == null) return;

        // Out beyond the player, away from the house, somewhere in the half of the view that faces outward.
        Vector3 outward = _player.position - _houseCenter.position; outward.y = 0f;
        if (outward.sqrMagnitude < 0.5f) outward = -_cam.transform.forward;
        outward.Normalize();
        // Lean toward where the player is looking, as long as that is not back at the house.
        Vector3 look = _cam.transform.forward; look.y = 0f;
        if (look.sqrMagnitude > 0.01f && Vector3.Dot(look.normalized, outward) > -0.2f) outward = Vector3.Slerp(outward, look.normalized, 0.65f).normalized;
        // Try a few bearings; reject spots where something tall (tree, wall, prop) stands.
        Vector3 pos = _player.position;
        bool found = false;
        for (int attempt = 0; attempt < 8 && !found; attempt++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * outward;
            pos = _player.position + dir * _spawnDistance;
            bool ground = Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore);
            if (ground && hit.point.y < _player.position.y + 0.6f
                && !Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.9f, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            { pos.y = hit.point.y; found = true; }
        }
        if (!found) return;

        _figure.position = pos;
        FaceTarget();
        _figure.gameObject.SetActive(true);
        _active = true;
        _appearances++;
        if (_tension != null) _tension.AddFright(0.25f);
        PlaytestLog.Write("stalker_appeared", 0, Time.time, "dist=" + _spawnDistance.ToString("0"));
    }

    private void FaceTarget()
    {
        Vector3 targetPos = _player != null ? _player.position : (_houseCenter != null ? _houseCenter.position : _figure.position);
        Vector3 to = targetPos - _figure.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f) _figure.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
    }

    private void Walk()
    {
        if (_cam == null || _player == null || _figure == null) return;
        Vector3 head = _figure.position + Vector3.up * 1.6f;
        Vector3 toFig = (head - _cam.transform.position).normalized;
        float dist = Vector3.Distance(_figure.position, _player.position);
        bool watched = Vector3.Dot(_cam.transform.forward, toFig) > 0.82f;
        bool flashlit = watched && _flashlight != null && _flashlight.IsOn && dist < 18f;
        float speed = flashlit ? _speedFlashlit : (watched ? _speedSeen : _speedUnseen);

        FaceTarget();
        // Walk around obstacles instead of through them: if something blocks the way, sidestep along it.
        Vector3 waist = _figure.position + Vector3.up * 1f;
        Vector3 step = _figure.forward;
        if (Physics.SphereCast(waist, 0.35f, _figure.forward, out RaycastHit block, 1.2f, ~0, QueryTriggerInteraction.Ignore)
            && block.collider.transform != _player && !block.collider.transform.IsChildOf(_figure))
        {
            Vector3 slide = Vector3.ProjectOnPlane(_figure.forward, block.normal);
            step = slide.sqrMagnitude > 0.01f ? slide.normalized : _figure.right;
        }
        _figure.position += step * (speed * Time.deltaTime);
        // Heavy, uneven gait: a slow sway so it does not glide.
        _figure.position += _figure.right * (Mathf.Sin(Time.time * 2.2f) * 0.25f * Time.deltaTime);

        // Heavy crunching snow footsteps + cold rasp as Karakoncolos stalks closer through the dark blizzard
        _stepTimer -= Time.deltaTime;
        if (_stepTimer <= 0f)
        {
            _stepTimer = Mathf.Lerp(0.48f, 0.95f, Mathf.Clamp01((dist - 4f) / 14f));
            AudioClip stepClip = (_snowStepClips != null && _snowStepClips.Length > 0)
                ? _snowStepClips[_stepIndex++ % _snowStepClips.Length]
                : ProceduralAudio.Footstep(FootstepSurface.Snow, (_stepIndex++ % 4) + 1);
            float vol = Mathf.Lerp(0.88f, 0.22f, Mathf.Clamp01((dist - 4f) / 16f));
            AudioRouting.PlayOneShotAt(stepClip, _figure.position + Vector3.up * 0.2f, AudioRouting.Bus.Sfx, vol);
            if (dist < 10f && _stepIndex % 4 == 0 && _breathClip != null)
                AudioRouting.PlayOneShotAt(_breathClip, _figure.position + Vector3.up * 1.6f, AudioRouting.Bus.Sfx, 0.65f);
        }

        if (_hands != null) _hands.SetFearSource("stalker", watched ? 0.50f : 0.22f);

        Vector3 flat = _figure.position - _player.position; flat.y = 0f;
        float closeDist = Mathf.Min(_strikeDistance, _vanishDistance * 0.55f);
        if (flat.magnitude < closeDist) StrikeAndVanish();
    }

    private void StrikeAndVanish()
    {
        if (_flashlight != null) _flashlight.Suppress(_flashlightSuppressSeconds);
        if (_cold != null) _cold.ApplyColdShock(_strikeWarmthLoss, _strikeHealthLoss);
        if (_tension != null) _tension.AddFright(0.55f);
        if (_sfx != null && _shockClip != null) _sfx.PlayOneShot(_shockClip, 0.9f);
        PlaytestLog.Write("stalker_strike", 0, Time.time);
        Vanish();
    }

    private void TriggerOpenDoorWarning()
    {
        if (!HasOpenExteriorDoor()) return;
        if (_sfx != null && _scratchClip != null) _sfx.PlayOneShot(_scratchClip, 0.85f);
        if (_cold != null) _cold.ApplyColdShock(0.10f, 0f);
        if (_tension != null) _tension.AddFright(0.3f);
        PlaytestLog.Write("stalker_open_door", 0, Time.time);
    }

    private void Vanish()
    {
        _active = false;
        if (_figure != null) _figure.gameObject.SetActive(false);
        if (_hands != null) _hands.SetFearSource("stalker", 0f);
    }
}
