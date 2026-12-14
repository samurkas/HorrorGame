using UnityEngine;

/// <summary>
/// Hand light (flashlight / oil lamp). Toggle with the Flashlight action; optional flicker.
/// Other systems (scare events) can raise <see cref="FlickerIntensity"/> to make it stutter.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Light _light;
    [SerializeField] private Renderer _lensRenderer;
    [SerializeField] private GameObject _beamObject;
    [SerializeField] private Color _lensEmissionColor = new Color(1f, 0.91f, 0.74f) * 2.4f;
    [SerializeField] private float _baseIntensity = 2.5f;
    [SerializeField, Range(0f, 1f)] private float _idleFlicker = 0.05f;
    [SerializeField] private float _flickerSpeed = 9f;
    [SerializeField] private bool _startOn = true;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock _lensBlock;
    private bool _on;
    private float _seed;
    private float _warmUp = 1f;
    private float _suppressUntil;

    /// <summary>0 = steady, 1 = violent stutter. Scare events can drive this.</summary>
    public float FlickerIntensity { get; set; }

    /// <summary>0..1 flicker from cold (written by ColdSystem).</summary>
    public float ColdFlicker { get; set; }

    public bool IsOn => _on;

    private void Awake()
    {
        _seed = Random.value * 100f;
        _lensBlock = new MaterialPropertyBlock();
        SetOn(_startOn);
    }

    private void OnEnable() => _input.FlashlightPressed += Toggle;
    private void OnDisable() => _input.FlashlightPressed -= Toggle;

    public void Toggle()
    {
        if (Time.time < _suppressUntil) return;
        SetOn(!_on);
    }

    /// <summary>Temporarily kills the light and blocks switching it back on for a few seconds.</summary>
    public void Suppress(float seconds)
    {
        _suppressUntil = Mathf.Max(_suppressUntil, Time.time + Mathf.Max(0f, seconds));
        SetOn(false);
    }

    public void SetOn(bool on)
    {
        _on = on;
        _light.enabled = on;
        _warmUp = 0f;   // each switch-on fades in quickly instead of popping
        if (_beamObject != null) _beamObject.SetActive(on);
        UpdateLensEmission(on ? 0.1f : 0f);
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
        if (!_on) return;
        _warmUp = Mathf.MoveTowards(_warmUp, 1f, Time.deltaTime / 0.18f);
        float scare = Mathf.Clamp01(FlickerIntensity + ColdFlicker);
        float amount = Mathf.Clamp01(_idleFlicker + scare);
        float noise = Mathf.PerlinNoise(_seed, Time.time * _flickerSpeed);
        float dip = scare > 0.6f && noise < 0.25f ? 0f : 1f - amount * (1f - noise);
        float factor = dip * _warmUp;
        _light.intensity = _baseIntensity * factor;
        UpdateLensEmission(factor);
        if (_beamObject != null) _beamObject.SetActive(factor > 0.05f);
    }
}
