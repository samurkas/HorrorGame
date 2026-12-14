using UnityEngine;

/// <summary>
/// Layered house ambience: a looping storm wind whose volume follows <see cref="Storm"/> (0..1).
/// Uses synthesized placeholder audio until real recordings are assigned.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbientAudio : MonoBehaviour
{
    [SerializeField] private AudioClip _windClip;            // optional override
    [SerializeField] private float _minVolume = 0.12f;
    [SerializeField] private float _maxVolume = 0.75f;
    [SerializeField] private float _smoothing = 0.6f;

    private AudioSource _source;
    private float _volume;

    /// <summary>Storm strength 0..1, set by the night manager.</summary>
    public float Storm { get; set; } = 0.3f;

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        AudioRouting.Route(_source, AudioRouting.Bus.Ambience);
        _source.clip = _windClip != null ? _windClip : ProceduralAudio.Wind();
        _source.loop = true;
        _source.spatialBlend = 0f;
        _source.playOnAwake = false;
        _volume = Mathf.Lerp(_minVolume, _maxVolume, Storm);
        _source.volume = _volume;
        _source.Play();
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
    }

    private void OnNightLoaded(NightData night)
    {
        if (night != null) Storm = night.StormStart;
    }

    private void OnStormUpdated(float progress, float storm) => Storm = storm;

    private void Update()
    {
        float target = Mathf.Lerp(_minVolume, _maxVolume, Mathf.Clamp01(Storm));
        _volume = Mathf.MoveTowards(_volume, target, _smoothing * Time.deltaTime);
        _source.volume = _volume * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
    }
}
