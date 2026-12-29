using System.Collections;
using UnityEngine;

/// <summary>
/// The cracked corridor mirror, the one that broke the night Yusuf was taken. Stare into it long enough and the
/// reflection stops moving, and an eye opens in the glass: the mother's eye, the way the thing learned her voice.
/// It looks at the player, follows them, shrinks its pupil in the flashlight, blinks once and whispers in her
/// voice. Look away and it is gone when you look back; keep staring and it lunges at the glass. A door voice,
/// a call or a hunt closes it at once, so two mimicked voices never overlap.
/// </summary>
public class MirrorEye : MonoBehaviour
{
    [SerializeField] private Renderer _eye;
    [SerializeField] private PlanarMirror _mirror;
    [SerializeField, Tooltip("The glass the stare is measured against.")]
    private Transform _glass;
    [SerializeField] private AudioClip _whisper;
    [SerializeField] private AudioClip _breath;
    [SerializeField] private AudioClip _crack;
    [SerializeField] private HudMessages _hud;

    [Header("Stare")]
    [SerializeField] private float _stareSeconds = 5f;
    [SerializeField] private float _maxDistance = 3.4f;
    [SerializeField, Tooltip("Degrees from the centre of view that still count as looking into the mirror.")]
    private float _lookAngle = 14f;
    [SerializeField] private float _cooldown = 80f;
    [SerializeField] private int _lastAct = 4;

    private static readonly int OpenId = Shader.PropertyToID("_Open");
    private static readonly int LookId = Shader.PropertyToID("_Look");
    private static readonly int PupilId = Shader.PropertyToID("_Pupil");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private Material _mat;
    private Camera _cam;
    private Flashlight _flashlight;
    private PlayerInputReader _input;
    private DoorVoiceSystem _doorVoice;
    private PhoneSystem _phone;
    private HouseMutationDirector _mutation;
    private AudioSource _whisperSource;
    private TensionDirector _tension;
    private float _stare;
    private float _readyAt;
    private bool _running;
    private float _open;
    private float _pupil = 0.3f;
    private Vector3 _baseScale;

    private void Start()
    {
        _cam = Camera.main;
        _flashlight = FindAnyObjectByType<Flashlight>();
        _input = FindAnyObjectByType<PlayerInputReader>();
        _doorVoice = FindAnyObjectByType<DoorVoiceSystem>();
        _phone = FindAnyObjectByType<PhoneSystem>();
        _mutation = FindAnyObjectByType<HouseMutationDirector>();
        _tension = FindAnyObjectByType<TensionDirector>();
        if (_hud == null) _hud = FindAnyObjectByType<HudMessages>();
        if (_eye != null)
        {
            _mat = _eye.material;
            _baseScale = _eye.transform.localScale;
            _eye.enabled = false;
        }
        _readyAt = Time.time + 20f;
    }

    private void OnDestroy()
    {
        if (_mat != null) Destroy(_mat);
    }

    private void Update()
    {
        if (_running || _eye == null || _glass == null) return;
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        if (Time.time < _readyAt || NightEvents.CurrentAct > _lastAct) { _stare = 0f; return; }
        if (Interrupted()) { _stare = 0f; return; }

        _stare = Staring(_lookAngle) ? _stare + Time.deltaTime : Mathf.Max(0f, _stare - Time.deltaTime * 2f);
        if (_stare >= _stareSeconds) StartCoroutine(Appear());
    }

    /// <summary>The player is not in control, or something that needs their full attention is happening.</summary>
    private bool Interrupted() =>
        (_input != null && !_input.GameplayEnabled)
        || (_doorVoice != null && _doorVoice.EncounterActive)
        || (_phone != null && _phone.Busy)
        || (_mutation != null && _mutation.IsHunting)
        || EncounterDirector.Busy || HuntDirector.IsHunting || NightManager.StagedScene || CellarChild.IsPresent
        || Flashback1985Director.IsRunning;

    private bool Staring(float angle)
    {
        Vector3 normal = -transform.forward;
        Vector3 toCam = _cam.transform.position - _glass.position;
        if (toCam.sqrMagnitude > _maxDistance * _maxDistance || Vector3.Dot(toCam, normal) < 0.2f) return false;
        return Vector3.Angle(_cam.transform.forward, -toCam) < angle;
    }

    private IEnumerator Appear()
    {
        _running = true;
        _stare = 0f;
        if (_mirror != null) _mirror.TriggerGlitch(2.5f);   // the reflection stops following you first
        Play(_breath, 0.5f, 1f);
        _eye.enabled = true;
        _eye.transform.localScale = _baseScale;
        _open = 0f;
        _pupil = 0.34f;
        Apply(0f);

        float t = 0f;
        bool whispered = false, blinked = false, lookedAway = false, interrupted = false;
        float awayFor = 0f;
        while (t < 8f)
        {
            if (Interrupted()) { interrupted = true; break; }
            t += Time.deltaTime;
            float fade = Mathf.Clamp01(t / 1.4f);
            // Lid: closed while it surfaces, then opening slowly; one slow blink; squints in the light.
            bool lit = LitByFlashlight();
            float wantOpen = t < 1.5f ? 0f : Mathf.Lerp(0f, lit ? 0.55f : 0.9f, Mathf.Clamp01((t - 1.5f) / 1.3f));
            if (t > 4.6f && t < 4.95f) { wantOpen = 0f; blinked = true; }
            _open = Mathf.MoveTowards(_open, wantOpen, Time.deltaTime * (blinked && t < 5.2f ? 6f : 1.4f));
            _pupil = Mathf.MoveTowards(_pupil, lit ? 0.13f : 0.34f, Time.deltaTime * (lit ? 1.2f : 0.25f));
            Apply(fade);

            if (!whispered && t > 3f)
            {
                whispered = true;
                _whisperSource = Play(_whisper, 0.55f, 0.93f);
                LocalizedAudio.Resolve(_whisper, null, out string locale);
                if (_hud != null) _hud.ShowVoiceSubtitle("#voice.N01_DOOR_MOTHER_03", 3.2f, locale, _whisper != null);
                if (_tension != null) _tension.AddFright(0.15f);
            }
            // Look away and it is gone when you look back.
            if (t > 2f && !Staring(40f)) { awayFor += Time.deltaTime; if (awayFor > 0.35f) { lookedAway = true; break; } }
            else awayFor = 0f;
            yield return null;
        }

        if (interrupted && _whisperSource != null) _whisperSource.Stop();
        if (!lookedAway && !interrupted)
        {
            // Still staring: it comes at the glass.
            Play(_crack, 1f, 1f);
            if (_tension != null) _tension.AddFright(0.3f);
            HapticsService.Pulse(0.7f, 0.9f, 0.3f);
            _pupil = 0.42f;
            for (float k = 0f; k < 0.22f; k += Time.deltaTime)
            {
                _open = 1.15f;
                _eye.transform.localScale = _baseScale * Mathf.Lerp(1f, 1.9f, k / 0.22f);
                Apply(1f);
                yield return null;
            }
        }
        _eye.enabled = false;
        _eye.transform.localScale = _baseScale;
        _readyAt = Time.time + _cooldown;
        _running = false;
    }

    private void Apply(float fade)
    {
        if (_mat == null) return;
        // The pupil follows the player's head across the glass.
        Vector3 local = _eye.transform.InverseTransformPoint(_cam.transform.position);
        Vector2 look = new Vector2(Mathf.Clamp(-local.x * 0.9f, -1f, 1f), Mathf.Clamp(local.y * 1.2f, -1f, 1f));
        _mat.SetFloat(OpenId, _open);
        _mat.SetVector(LookId, new Vector4(look.x, look.y, 0f, 0f));
        _mat.SetFloat(PupilId, _pupil);
        _mat.SetFloat(FadeId, fade);
    }

    private bool LitByFlashlight()
    {
        if (_flashlight == null || _flashlight.Beam == null || !_flashlight.Beam.enabled) return false;
        Light beam = _flashlight.Beam;
        Vector3 to = _glass.position - beam.transform.position;
        return to.magnitude < beam.range && Vector3.Angle(beam.transform.forward, to) < beam.spotAngle * 0.5f;
    }

    private AudioSource Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || _glass == null) return null;
        GameObject go = new GameObject("MirrorEyeAudio");
        go.transform.position = _glass.position;
        AudioSource a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volume;
        a.pitch = pitch;
        a.spatialBlend = 1f;
        a.minDistance = 1f;
        a.maxDistance = 10f;
        AudioRouting.Route(a, clip == _whisper ? AudioRouting.Bus.Voice : AudioRouting.Bus.Sfx);
        a.Play();
        Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        return a;
    }
}
