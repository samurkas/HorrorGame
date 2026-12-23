using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hand light (retro metal flashlight). Toggle with the Flashlight action; authentic switch click,
/// dramatic horror flicker (including split-second blackout dips during scares), and lens/beam sync.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Light _light;
    [SerializeField] private Renderer _lensRenderer;
    [SerializeField] private GameObject _beamObject;
    [SerializeField] private Color _lensEmissionColor = new Color(1f, 0.90f, 0.72f) * 2.1f;
    [SerializeField] private float _baseIntensity = 22f;
    [SerializeField, Range(0f, 1f)] private float _idleFlicker = 0.04f;
    [SerializeField] private float _flickerSpeed = 10.5f;
    [SerializeField] private bool _startOn = true;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock _lensBlock;
    private AudioSource _clickSource;
    private AudioClip _clickClip;
    private bool _on;
    private float _seed;
    private float _warmUp = 1f;
    private float _suppressUntil;

    private readonly Dictionary<string, float> _flickerSources = new Dictionary<string, float>();
    private float _cachedFlicker;

    /// <summary>0 = steady, 1 = violent stutter. Prefer <see cref="SetFlickerSource"/> so systems don't clobber each other.</summary>
    public float FlickerIntensity
    {
        get => _cachedFlicker;
        set => SetFlickerSource("default", value);
    }

    public void SetFlickerSource(string sourceId, float intensity)
    {
        if (string.IsNullOrEmpty(sourceId)) sourceId = "default";
        if (intensity <= 0.001f) _flickerSources.Remove(sourceId);
        else _flickerSources[sourceId] = Mathf.Clamp01(intensity);

        float max = 0f;
        foreach (KeyValuePair<string, float> kv in _flickerSources)
            if (kv.Value > max) max = kv.Value;
        _cachedFlicker = max;
    }

    public void ClearAllFlickerSources()
    {
        _flickerSources.Clear();
        _cachedFlicker = 0f;
    }

    /// <summary>0..1 flicker from cold (written by ColdSystem).</summary>
    public float ColdFlicker { get; set; }

    public bool IsOn => _on;

    /// <summary>True while some scare holds the beam down.</summary>
    public bool IsSuppressed => Time.time < _suppressUntil;

    /// <summary>The beam itself (for things that react to being lit, like eyes catching the light).</summary>
    public Light Beam => _light;

    private void Awake()
    {
        _seed = Random.value * 100f;
        _lensBlock = new MaterialPropertyBlock();
        _clickSource = gameObject.AddComponent<AudioSource>();
        _clickSource.playOnAwake = false;
        _clickSource.spatialBlend = 0f;
        AudioRouting.Route(_clickSource, AudioRouting.Bus.Sfx);
        _clickClip = ProceduralAudio.SwitchClick();
        SetOn(_startOn, false);
    }

    private void OnEnable()
    {
        if (_input != null) _input.FlashlightPressed += Toggle;
    }

    private void OnDisable()
    {
        if (_input != null) _input.FlashlightPressed -= Toggle;
        ClearAllFlickerSources();
    }

    public void Toggle()
    {
        if (Time.time < _suppressUntil)
        {
            // Dead click when supernatural cold/entity suppresses the torch
            if (_clickSource != null && _clickClip != null) _clickSource.PlayOneShot(_clickClip, 0.45f);
            return;
        }
        SetOn(!_on, true);
    }

    /// <summary>Temporarily kills the light and blocks switching it back on for a few seconds.</summary>
    public void Suppress(float seconds)
    {
        _suppressUntil = Mathf.Max(_suppressUntil, Time.time + Mathf.Max(0f, seconds));
        SetOn(false, true);
    }

    public void SetOn(bool on) => SetOn(on, false);

    private void SetOn(bool on, bool playClick)
    {
        _on = on;
        if (_light != null) _light.enabled = on;
        _warmUp = 0f;   // tungsten bulb warms up smoothly instead of popping
        if (_beamObject != null) _beamObject.SetActive(on);
        UpdateLensEmission(on ? 0.1f : 0f);
        if (playClick && _clickSource != null && _clickClip != null)
            _clickSource.PlayOneShot(_clickClip, 0.55f);
    }

    private void UpdateLensEmission(float factor)
    {
        if (_lensRenderer == null) return;
        if (_lensBlock == null) _lensBlock = new MaterialPropertyBlock();
        _lensRenderer.GetPropertyBlock(_lensBlock);
        _lensBlock.SetColor(EmissionColorId, _lensEmissionColor * Mathf.Clamp01(factor));
        _lensRenderer.SetPropertyBlock(_lensBlock);
    }

    private void Update()
    {
        if (!_on || _light == null) return;
        _warmUp = Mathf.MoveTowards(_warmUp, 1f, Time.deltaTime / 0.16f);
        // Photosensitivity setting: slower, shallower flicker and no near-blackout dips.
        bool calm = GameSettings.ReducedFlashing;
        float scare = Mathf.Clamp01(FlickerIntensity);
        float cold = Mathf.Clamp01(ColdFlicker);
        float amount = Mathf.Clamp01(_idleFlicker + scare + cold * 0.45f);
        if (calm) amount *= 0.35f;
        float speedScale = calm ? 0.4f : 1f;
        float noise = Mathf.PerlinNoise(_seed, Time.time * _flickerSpeed * speedScale);
        float fastNoise = Mathf.PerlinNoise(_seed + 37.2f, Time.time * (_flickerSpeed * 2.8f) * speedScale);

        // Terrifying split-second bulb blackouts happen ONLY during supernatural scares; cold alone never blinds the player
        float dip;
        if (!calm && scare > 0.60f && fastNoise < 0.24f)
            dip = 0.04f;
        else if (!calm && scare > 0.35f && noise < 0.26f)
            dip = 0.24f;
        else
        {
            float floor = scare > 0.2f ? 0.42f : 0.62f;
            dip = Mathf.Lerp(1f, Mathf.Max(floor, noise), amount);
        }

        float factor = dip * _warmUp;
        _light.intensity = _baseIntensity * factor;
        UpdateLensEmission(factor);
        if (_beamObject != null) _beamObject.SetActive(factor > 0.08f);
    }
}
