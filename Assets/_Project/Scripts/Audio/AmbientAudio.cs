using UnityEngine;

/// <summary>
/// Layered horror house ambience:
/// 1) Winter storm wind (muffled via low-pass indoors, roaring open blizzard outdoors).
/// 2) Deep oppressive sub-bass dread drone that swells with tension, darkness, and cellar depth.
/// 3) Supports sudden uncanny silence dips right before behind-the-player scares.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbientAudio : MonoBehaviour
{
    [SerializeField] private AudioClip _windClip;            // optional override
    [SerializeField] private float _minVolume = 0.14f;
    [SerializeField] private float _maxVolume = 0.72f;
    [SerializeField] private float _smoothing = 0.8f;

    private AudioSource _source;
    private AudioSource _droneSource;
    private AudioLowPassFilter _windFilter;
    private ColdSystem _cold;
    private TensionDirector _tension;
    private Stove _stove;
    private IntroCinematicPlayer _intro;
    private float _volume;
    private float _droneVolume;
    private float _duckUntil;
    private bool _windHeld;
    private float _windHoldFactor = 1f;
    private float _windReleaseSeconds = 3f;

    /// <summary>Storm strength 0..1, set by the night manager.</summary>
    public float Storm { get; set; } = 0.35f;

    /// <summary>Briefly drops ambience into unnatural dead silence right before a close scare.</summary>
    public void DuckForScare(float seconds)
    {
        _duckUntil = Mathf.Max(_duckUntil, Time.time + Mathf.Max(0.2f, seconds));
    }

    /// <summary>
    /// Sinks the storm wind away while a quiet moment (such as a voice at the door) lasts, then brings
    /// it back smoothly over <paramref name="releaseSeconds"/> once released.
    /// </summary>
    public void SetWindDuck(bool duck, float releaseSeconds = 3f)
    {
        _windHeld = duck;
        if (!duck && releaseSeconds > 0f) _windReleaseSeconds = releaseSeconds;
    }

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.clip = _windClip != null ? _windClip : ProceduralAudio.Wind();
        _source.loop = true;
        _source.spatialBlend = 0f;
        _source.playOnAwake = false;
        _volume = Mathf.Lerp(_minVolume, _maxVolume, Storm);
        _source.volume = _volume;
        AudioRouting.Route(_source, AudioRouting.Bus.Ambience);

        _windFilter = GetComponent<AudioLowPassFilter>();
        if (_windFilter == null) _windFilter = gameObject.AddComponent<AudioLowPassFilter>();
        _windFilter.cutoffFrequency = 1150f;
        _source.Play();

        // Oppressive low sub-bass dread drone layer
        GameObject droneGo = new GameObject("DreadDrone");
        droneGo.transform.SetParent(transform, false);
        _droneSource = droneGo.AddComponent<AudioSource>();
        _droneSource.clip = ProceduralAudio.DreadDrone();
        _droneSource.loop = true;
        _droneSource.spatialBlend = 0f;
        _droneSource.playOnAwake = false;
        _droneSource.volume = 0.08f;
        AudioRouting.Route(_droneSource, AudioRouting.Bus.Ambience);
        _droneSource.Play();
    }

    private void Start()
    {
        _cold = FindAnyObjectByType<ColdSystem>();
        _tension = FindAnyObjectByType<TensionDirector>();
        _stove = FindAnyObjectByType<Stove>();
        _intro = FindAnyObjectByType<IntroCinematicPlayer>();
    }

    private void OnEnable()
    {
        NightEvents.NightLoaded += OnNightLoaded;
        NightEvents.StormUpdated += OnStormUpdated;
        if (NightEvents.CurrentNight != null) Storm = NightEvents.Storm;
    }

    private void OnDisable()
    {
        NightEvents.NightLoaded -= OnNightLoaded;
        NightEvents.StormUpdated -= OnStormUpdated;
        _windHeld = false;
        _windHoldFactor = 1f;
    }

    private void OnNightLoaded(NightData night)
    {
        if (night != null) Storm = night.StormStart;
    }

    private void OnStormUpdated(float progress, float storm) => Storm = storm;

    private void Update()
    {
        bool introPlaying = _intro != null && _intro.IsPlaying;
        bool outdoors = _cold != null && _cold.IsOutdoors;
        bool ducking = Time.time < _duckUntil;
        float bus = AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);

        // Mute house wind during New Game Intro cinematic (IntroCinematicPlayer plays its own wind track).
        float windTarget = introPlaying ? 0f : Mathf.Lerp(_minVolume, _maxVolume, Mathf.Clamp01(Storm)) * (outdoors ? 1.35f : 0.78f);
        float holdRate = _windHeld ? (1f / 1.2f) : (1f / Mathf.Max(0.1f, _windReleaseSeconds));
        _windHoldFactor = Mathf.MoveTowards(_windHoldFactor, _windHeld ? 0f : 1f, holdRate * Time.deltaTime);
        float windDuck = Mathf.SmoothStep(0.12f, 1f, _windHoldFactor);
        if (ducking) windDuck = Mathf.Min(windDuck, 0.12f);
        windTarget *= windDuck;
        bool hush = _tension != null && _tension.IsHush && !outdoors;
        if (hush) windTarget *= 0.55f;
        _volume = Mathf.MoveTowards(_volume, windTarget, (introPlaying || ducking ? 3.0f : _smoothing) * Time.deltaTime);
        _source.volume = Mathf.Clamp01(_volume) * bus;

        if (_windFilter != null)
        {
            float targetCutoff = outdoors ? 18000f : 1150f;
            _windFilter.cutoffFrequency = Mathf.Lerp(_windFilter.cutoffFrequency, targetCutoff, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
        }

        if (_droneSource != null)
        {
            float tension = _tension != null ? _tension.Tension : 0.2f;
            bool darkBonus = (_stove != null && !_stove.IsLit) || (_cold != null && _cold.transform.position.y < -1.1f);
            float droneTarget = introPlaying ? 0f : Mathf.Lerp(0.05f, 0.28f, tension) + (darkBonus ? 0.08f : 0f);
            if (ducking) droneTarget *= 0.18f;
            if (hush) droneTarget *= 0.3f;
            _droneVolume = Mathf.MoveTowards(_droneVolume, droneTarget, 0.5f * Time.deltaTime);
            _droneSource.volume = Mathf.Clamp01(_droneVolume) * bus;
        }
    }
}
