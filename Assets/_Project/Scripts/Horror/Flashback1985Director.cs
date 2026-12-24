using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// The first memory, played once after the player takes the red mitten out of the cellar lockbox. It waits for the
/// notes to be closed and the fifth rule to be read (or half a minute); in the cellar, <see cref="CellarSetPiece"/>
/// leads into it with the hand mirror.
/// The player is small, stands in deep snow at night and walks to one warm doorway. Something tall keeps
/// pace behind and never attacks; small footprints lead away from the door. An old man with a lamp opens
/// and asks a name. Nothing here can fail: walking forward is enough. The set is built far from the house
/// by Zemheri/Build/Finale and kept inactive until now.
/// The class keeps its old name because many systems yield on <see cref="IsRunning"/>.
/// </summary>
[NoAutoStaticsCleanup]
public class Flashback1985Director : MonoBehaviour
{
    private const string TriggerFlag = "picked_Pickup_Mitten";
    private const string DoneFlag = "first_memory_seen";
    private const string RuleFiveFlag = "read_rule_five";
    private const string TapeFlag = "tape_5";

    public static bool IsRunning { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => IsRunning = false;

    [Header("Set (built by Zemheri/Build/Finale)")]
    [SerializeField, Tooltip("Root of the memory set; its +Z points from the start to the door.")] private Transform _set;
    [SerializeField] private Transform _doorHinge;
    [SerializeField] private GameObject _doorCracks;
    [SerializeField] private GameObject _grandfather;
    [SerializeField] private Transform _watcher;
    [SerializeField] private Transform _snow;
    [SerializeField] private Light[] _lights;

    [Header("Walk (set-local metres)")]
    [SerializeField] private float _eyeHeight = 1f;
    [SerializeField] private float _walkSpeed = 1.05f;
    [SerializeField] private float _doorZ = 27.5f;
    [SerializeField, Tooltip("The door opens this close to it.")] private float _openDistance = 3.4f;
    [SerializeField] private float _doorAngle = -100f;
    [SerializeField, Tooltip("A player who stands still is met anyway.")] private float _patienceSeconds = 60f;

    // NightManager drops a memory that has not started after 45 s of free play with the rule read: keep the sum of
    // the three waits below and the lead-in well under that.
    [Header("Before it starts (seconds)")]
    [SerializeField, Tooltip("After the mitten, the longest wait for the note of the fifth rule.")]
    private float _ruleFiveWait = 30f;
    [SerializeField, Tooltip("Free play needed after the last note is closed.")] private float _settleSeconds = 1.2f;
    [SerializeField, Tooltip("Extra free play while tape 5 still lies in the box.")] private float _tapeGraceSeconds = 5f;
    [SerializeField, Tooltip("The longest wait for a hunt to end.")] private float _huntWaitSeconds = 10f;
    [SerializeField, Tooltip("Optional lead-in in the cellar; found in the scene when left empty.")]
    private CellarSetPiece _leadIn;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioClip _windClip;
    [SerializeField] private AudioClip _doorClip;
    [SerializeField] private AudioClip _stingClip;
    [SerializeField] private AudioClip[] _watcherSteps;
    [SerializeField] private FinaleVoice _grandfatherVoice;

    [Header("Afterwards (built by Zemheri/Build/Fifteen Winters)")]
    [SerializeField, Tooltip("Walked while the screen is still black, before the cellar comes back. Optional.")]
    private WintersCorridor _winters;

    private FirstPersonController _player;
    private CharacterController _cc;
    private PlayerLook _look;
    private PlayerInputReader _input;
    private HudMessages _hud;
    private PhoneSystem _phone;
    private DoorVoiceSystem _doorVoice;
    private Flashlight _flashlight;

    private bool _triggered;
    private bool _inMemory;
    private float _mittenAt = -1f;
    private float _freeSince = -1f;
    private float _huntSince = -1f;
    private AudioSource _wind;
    private AudioSource _voice;
    private AudioSource _steps;
    private float _stepDistance;

    // State to put back
    private Vector3 _savedPosition;
    private Quaternion _savedRotation;
    private bool _savedFog;
    private Color _savedFogColor;
    private float _savedFogDensity;
    private Color _savedSky;
    private Color _savedEquator;
    private Color _savedGround;
    private bool _savedFlashlight;
    private float _savedSpeed;

    private void Start()
    {
        _player = FindAnyObjectByType<FirstPersonController>();
        if (_player != null)
        {
            _cc = _player.GetComponent<CharacterController>();
            _look = _player.GetComponent<PlayerLook>();
        }
        _input = FindAnyObjectByType<PlayerInputReader>();
        _hud = FindAnyObjectByType<HudMessages>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _flashlight = FindAnyObjectByType<Flashlight>();
        if (_leadIn == null) _leadIn = FindAnyObjectByType<CellarSetPiece>();
    }

    private void OnDisable()
    {
        Abort();
        _triggered = false;   // a lead-in cut off here has to be able to start again
    }

    private void OnDestroy() => Abort();

    private void Abort()
    {
        if (_leadIn != null) _leadIn.EndLeadIn();
        if (_input != null) _input.PopLock("flashback_leadin");
        if (_winters != null) _winters.Abort();
        if (_inMemory) Restore();
        IsRunning = false;
    }

    private void Update()
    {
        if (_triggered || IsRunning || !NightEvents.IsRunning) return;
        if (GameFlags.Has(DoneFlag)) { _triggered = true; return; }
        if (!GameFlags.Has(TriggerFlag))
        {
            _mittenAt = -1f;
            return;
        }
        if (_mittenAt < 0f) _mittenAt = Time.time;
        // The mitten and the fifth rule lie in the same box. Whoever takes the mitten first gets time to read the rule
        // (two of the three right answers at the end depend on it), but not for ever. The note stays takeable.
        // Let a note, hiding, a call or a voice at the door finish first.
        if ((!GameFlags.Has(RuleFiveFlag) && Time.time - _mittenAt < _ruleFiveWait)
            || HideSpot.IsPlayerHidden || (_input != null && !_input.GameplayEnabled)
            || (_phone != null && _phone.State == PhoneState.Talking)
            || (_doorVoice != null && _doorVoice.EncounterActive))
        {
            _freeSince = -1f;
            return;
        }
        if (_freeSince < 0f) _freeSince = Time.time;
        float settle = _settleSeconds + (GameFlags.Has(TapeFlag) ? 0f : _tapeGraceSeconds);
        if (Time.time - _freeSince < settle) return;
        if (HuntDirector.IsHunting)
        {
            if (_huntSince < 0f) _huntSince = Time.time;
            if (Time.time - _huntSince < _huntWaitSeconds) return;
        }

        _triggered = true;
        if (_set == null || _player == null || _hud == null)
        {
            Debug.LogError("[Zemheri] The first memory is not wired (run Zemheri/Build/Finale). Skipping it so the story can go on.");
            GameFlags.Set(DoneFlag);
            return;
        }
        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        bool fromDark = false;
        if (_leadIn != null && _leadIn.CanLeadIn())
        {
            yield return _leadIn.LeadIn();
            fromDark = _leadIn.LeadInReachedDark;
            if (!fromDark)
            {
                // Read, hid or climbed out: wait for free play again, then the plain way (the lead-in is spent).
                _triggered = false;
                _freeSince = -1f;
                yield break;
            }
        }
        yield return MemoryRoutine(fromDark);
    }

    private IEnumerator MemoryRoutine(bool fromDark)
    {
        IsRunning = true;
        EndingController.ForceCloseActiveModals();
        if (_input != null) _input.PushLock("flashback_leadin");

        if (!fromDark)
        {
            yield return new WaitForSeconds(1.1f);
            if (!NightEvents.IsRunning) { _triggered = false; Abort(); yield break; }
            if (_stingClip != null) AudioRouting.PlayOneShotAt(_stingClip, _player.transform.position, AudioRouting.Bus.Sfx, 0.6f);
        }
        yield return _hud.FadeTo(1f, 1.2f);
        if (!NightEvents.IsRunning) { _triggered = false; Abort(); yield break; }

        Enter();
        if (fromDark && _leadIn != null)
        {
            if (_leadIn.LeadInCutTorch) _savedFlashlight = true;   // the lead-in killed it: give it back afterwards
            _leadIn.EndLeadIn();                                   // behind the black screen
        }
        yield return _hud.FadeTo(0f, 1.8f);
        if (_input != null) _input.PopLock("flashback_leadin");

        // ---------- Walk ----------
        float waited = 0f;
        while (NightEvents.IsRunning && waited < _patienceSeconds)
        {
            waited += Time.deltaTime;
            Hold(_input != null && _input.SprintHeld ? 0.28f : _walkSpeed / 2.1f);
            if (_doorZ - _set.InverseTransformPoint(_player.transform.position).z <= _openDistance) break;
            yield return null;
        }

        // ---------- The door ----------
        if (NightEvents.IsRunning)
        {
            if (_doorCracks != null) _doorCracks.SetActive(false);
            if (_grandfather != null) _grandfather.SetActive(true);
            if (_doorClip != null && _doorHinge != null)
                AudioRouting.PlayOneShotAt(_doorClip, _doorHinge.position + Vector3.up, AudioRouting.Bus.Sfx, 1f);
            for (float t = 0f; t < 2.4f; t += Time.deltaTime)
            {
                Hold(0.15f);
                if (_doorHinge != null)
                    _doorHinge.localRotation = Quaternion.Euler(0f, _doorAngle * Mathf.SmoothStep(0f, 1f, t / 2.4f), 0f);
                yield return null;
            }
            if (_doorHinge != null) _doorHinge.localRotation = Quaternion.Euler(0f, _doorAngle, 0f);
            yield return HoldFor(1f);

            string locale = string.Empty;
            AudioClip clip = _grandfatherVoice != null ? _grandfatherVoice.Resolve(out locale) : null;
            float seconds = clip != null ? clip.length : 4f;
            if (clip != null)
            {
                _voice.transform.position = _grandfather != null
                    ? _grandfather.transform.position + Vector3.up * 1.6f
                    : _set.TransformPoint(0f, 1.6f, _doorZ);
                _voice.PlayOneShot(clip);
            }
            _hud.ShowVoiceSubtitle("#voice.FB_GRANDFATHER_01", seconds, locale, clip != null);
            yield return HoldFor(seconds + 1.4f);

            // The answer. One line, no voice.
            _hud.ShowSystemMessage("#voice.FB_ANSWER", 3.5f, true);
            yield return HoldFor(3f);
        }

        // ---------- Back to the cellar ----------
        bool completed = NightEvents.IsRunning;
        if (completed) yield return _hud.FadeTo(1f, 2f);

        // He lets it in: fifteen winters pass before the cellar. The memory's set goes first and Hold() is not called again.
        if (completed && _winters != null && NightEvents.IsRunning)
        {
            _hud.ClearSubtitle();
            CloseSet();
            yield return _winters.Play(_player, _cc, _look, _input, _hud, _flashlight);
            completed = NightEvents.IsRunning;
        }
        _hud.ClearSubtitle();
        Restore();

        // Never lift the black if an ending card took over in the middle of the memory.
        if (completed && NightEvents.IsRunning)
        {
            GameFlags.Set(DoneFlag);
            PlaytestLog.Write("first_memory_completed", NightEvents.CurrentAct, NightEvents.NightSeconds);
            yield return _hud.FadeTo(0f, 1.6f);
        }
        else
        {
            _triggered = false;   // cut short: play it again once the night is running
        }
        IsRunning = false;
    }

    private void Enter()
    {
        _inMemory = true;
        Transform player = _player.transform;
        _savedPosition = player.position;
        _savedRotation = player.rotation;
        _savedFog = RenderSettings.fog;
        _savedFogColor = RenderSettings.fogColor;
        _savedFogDensity = RenderSettings.fogDensity;
        _savedSky = RenderSettings.ambientSkyColor;
        _savedEquator = RenderSettings.ambientEquatorColor;
        _savedGround = RenderSettings.ambientGroundColor;
        _savedFlashlight = _flashlight != null && _flashlight.IsOn;
        _savedSpeed = _player.SpeedMultiplier;

        // Later house builds may have swept the set under the scaled HouseRoot; it is authored at scale 1.
        if (_set.parent != null) _set.SetParent(null, false);
        _set.localScale = Vector3.one;
        _set.gameObject.SetActive(true);
        if (_grandfather != null) _grandfather.SetActive(false);
        if (_doorCracks != null) _doorCracks.SetActive(true);
        if (_doorHinge != null) _doorHinge.localRotation = Quaternion.identity;
        Physics.SyncTransforms();

        if (_voice == null) _voice = FinaleAudio.CreateSource(transform, "MemoryVoice", AudioRouting.Bus.Voice, 1f, 1f);
        if (_wind == null) _wind = FinaleAudio.CreateSource(transform, "MemoryWind", AudioRouting.Bus.Ambience, 0f, 0.55f);
        _wind.clip = _windClip != null ? _windClip : ProceduralAudio.Wind();
        _wind.loop = true;
        _wind.Play();
        if (_watcher != null && _steps == null)
        {
            _steps = FinaleAudio.CreateSource(_watcher, "MemoryWatcherSteps", AudioRouting.Bus.Sfx, 1f, 0.7f);
            _steps.pitch = 0.55f;   // the same snow, under something much heavier
        }

        if (_cc != null) _cc.enabled = false;
        player.position = _set.TransformPoint(0f, 0.08f, 0f);
        player.rotation = Quaternion.LookRotation(_set.forward, Vector3.up);
        if (_cc != null) _cc.enabled = true;
        if (_look != null) _look.ResetPitch();
        if (_watcher != null) _watcher.localPosition = new Vector3(-6f, 0f, -4f);

        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.11f);
        RenderSettings.fogDensity = 0.052f;
        RenderSettings.ambientSkyColor = new Color(0.115f, 0.13f, 0.165f);
        RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.115f);
        RenderSettings.ambientGroundColor = new Color(0.055f, 0.06f, 0.075f);

        Hold(_walkSpeed / 2.1f);
    }

    // Everything that has to be re-applied each frame of the memory, because other systems write it too.
    private void Hold(float speedMultiplier)
    {
        float standingEye = (_cc != null ? _cc.height : 1.7f) - 0.12f;
        _player.AdditiveCameraOffset = new Vector3(0f, Mathf.Min(0f, _eyeHeight - standingEye), 0f);
        _player.SpeedMultiplier = speedMultiplier;
        if (_flashlight != null && _flashlight.IsOn) _flashlight.SetOn(false);   // a small child carries no torch
        if (_lights != null)
        {
            // RoomLightBudget culls by distance to the player and may have switched these off.
            for (int i = 0; i < _lights.Length; i++)
                if (_lights[i] != null) _lights[i].enabled = true;
        }
        Vector3 local = _set.InverseTransformPoint(_player.transform.position);
        if (_snow != null) _snow.localPosition = local + Vector3.up * 3f;
        MoveWatcher(local);
    }

    // It stays behind and to the side, matches the pace and never comes closer.
    private void MoveWatcher(Vector3 playerLocal)
    {
        if (_watcher == null) return;
        Vector3 target = new Vector3(Mathf.Min(-6f, playerLocal.x - 4.5f), 0f, playerLocal.z - 4f);
        Vector3 before = _watcher.localPosition;
        _watcher.localPosition = Vector3.MoveTowards(before, target, 1.8f * Time.deltaTime);
        _stepDistance += (_watcher.localPosition - before).magnitude;
        if (_stepDistance < 0.95f) return;
        _stepDistance = 0f;
        if (_steps == null || _watcherSteps == null || _watcherSteps.Length == 0) return;
        AudioClip clip = _watcherSteps[Random.Range(0, _watcherSteps.Length)];
        if (clip != null) _steps.PlayOneShot(clip);
    }

    private IEnumerator HoldFor(float seconds)
    {
        for (float t = 0f; t < seconds && NightEvents.IsRunning; t += Time.deltaTime)
        {
            Hold(0.15f);
            yield return null;
        }
    }

    private void CloseSet()
    {
        if (_wind != null) _wind.Stop();
        if (_voice != null) _voice.Stop();
        if (_set != null) _set.gameObject.SetActive(false);
    }

    private void Restore()
    {
        _inMemory = false;
        CloseSet();

        if (_player != null)
        {
            _player.AdditiveCameraOffset = Vector3.zero;
            _player.SpeedMultiplier = _savedSpeed;
            if (_cc != null) _cc.enabled = false;
            _player.transform.SetPositionAndRotation(_savedPosition, _savedRotation);
            if (_cc != null) _cc.enabled = true;
        }
        if (_look != null) _look.ResetPitch();
        if (_flashlight != null) _flashlight.SetOn(_savedFlashlight);

        RenderSettings.fog = _savedFog;
        RenderSettings.fogColor = _savedFogColor;
        RenderSettings.fogDensity = _savedFogDensity;
        RenderSettings.ambientSkyColor = _savedSky;
        RenderSettings.ambientEquatorColor = _savedEquator;
        RenderSettings.ambientGroundColor = _savedGround;
    }
}
