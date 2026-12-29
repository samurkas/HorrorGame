using UnityEngine;

/// <summary>
/// Subtle organic flame flicker for static oil/gas lamps and candles.
/// Intensifies dynamically when <see cref="TensionDirector.Tension"/> is high, and supports
/// temporary snuff-outs driven by <see cref="ScareDirector"/>.
/// </summary>
[RequireComponent(typeof(Light))]
public class OilLampFlicker : MonoBehaviour
{
    [SerializeField, Range(0f, 0.35f)] private float _intensityAmplitude = 0.10f;
    [SerializeField, Range(0f, 0.15f)] private float _rangeAmplitude = 0.04f;
    [SerializeField] private float _speed = 4.2f;
    [SerializeField, Range(0f, 1f)] private float _tensionThreshold = 0.35f;
    [SerializeField, Range(0f, 0.55f)] private float _highTensionExtraAmplitude = 0.34f;
    [SerializeField] private float _highTensionSpeedBoost = 2.4f;

    private Light _light;
    private TensionDirector _tension;
    private float _baseIntensity;
    private float _baseRange;
    private float _seed;
    private float _phase;
    private bool _extinguished;
    private float _scareMultiplier = 1f;
    private float _huntMultiplier = 1f;
    private float _lastFlickerScale = 1f;
    private float _lastRangeScale = 1f;

    public bool IsExtinguished => _extinguished;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _baseIntensity = _light.intensity;
        _baseRange = _light.range;
        _seed = Random.value * 100f;
    }

    private void Start()
    {
        _tension = FindAnyObjectByType<TensionDirector>();
    }

    /// <summary>Snuffs or relights this candle/lamp from scare events without losing its base intensity.</summary>
    public void SetExtinguished(bool extinguished)
    {
        _extinguished = extinguished;
        ApplyLight();
    }

    /// <summary>Temporary multiplier (0..1) driven by ScareDirector and YardDoorWind without fighting Update().</summary>
    public void SetScareMultiplier(float mul)
    {
        _scareMultiplier = Mathf.Clamp01(mul);
        ApplyLight();
    }

    /// <summary>Separate multiplier (0..1) driven by HuntDirector; multiplies with <see cref="SetScareMultiplier"/>.</summary>
    public void SetHuntMultiplier(float mul)
    {
        _huntMultiplier = Mathf.Clamp01(mul);
        ApplyLight();
    }

    private void ApplyLight()
    {
        if (_light == null) return;
        if (_extinguished)
        {
            _light.intensity = 0f;
            return;
        }
        float mul = _scareMultiplier * _huntMultiplier;
        _light.intensity = Mathf.Max(0.05f * mul, _baseIntensity * _lastFlickerScale * mul);
        _light.range = _baseRange * _lastRangeScale * Mathf.Lerp(0.86f, 1f, _huntMultiplier);
    }

    private void Update()
    {
        if (_light == null || !_light.enabled) return;
        if (_extinguished)
        {
            _light.intensity = 0f;
            return;
        }

        float tensionFactor = 0f;
        if (_tension != null && _tension.Tension > _tensionThreshold)
            tensionFactor = Mathf.InverseLerp(_tensionThreshold, 1f, _tension.Tension);

        // Photosensitivity setting: a slower, shallower flame and no sharp draft dips.
        bool calm = GameSettings.ReducedFlashing;
        float speed = _speed * (1f + tensionFactor * _highTensionSpeedBoost) * (calm ? 0.45f : 1f);
        _phase += Time.deltaTime * speed;

        float n = Mathf.PerlinNoise(_seed, _phase) * 0.7f + Mathf.PerlinNoise(_seed + 19.3f, _phase * 2.1f) * 0.3f;
        float delta = (n - 0.5f) * 2f;
        float amp = (_intensityAmplitude + tensionFactor * _highTensionExtraAmplitude) * (calm ? 0.35f : 1f);

        // Under high tension (> 0.65), occasional sharp dip gives an unsettling draft-in-the-room feel.
        float dip = 1f;
        if (!calm && tensionFactor > 0.45f)
        {
            float spike = Mathf.PerlinNoise(_seed + 53.7f, _phase * 3.7f);
            if (spike < 0.16f) dip = Mathf.Lerp(1f, 0.25f, tensionFactor);
        }

        _lastFlickerScale = (1f + delta * amp) * dip;
        _lastRangeScale = 1f + delta * _rangeAmplitude;
        ApplyLight();
    }
}
