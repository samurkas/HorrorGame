using UnityEngine;

/// <summary>
/// Subtle organic flame flicker for static oil/gas lamps.
/// Modulates intensity (and slight range sway) via Perlin noise without allocating.
/// </summary>
[RequireComponent(typeof(Light))]
public class OilLampFlicker : MonoBehaviour
{
    [SerializeField, Range(0f, 0.35f)] private float _intensityAmplitude = 0.10f;
    [SerializeField, Range(0f, 0.15f)] private float _rangeAmplitude = 0.04f;
    [SerializeField] private float _speed = 4.2f;

    private Light _light;
    private float _baseIntensity;
    private float _baseRange;
    private float _seed;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _baseIntensity = _light.intensity;
        _baseRange = _light.range;
        _seed = Random.value * 100f;
    }

    private void Update()
    {
        if (_light == null || !_light.enabled) return;
        float t = Time.time * _speed;
        float n = Mathf.PerlinNoise(_seed, t) * 0.7f + Mathf.PerlinNoise(_seed + 19.3f, t * 2.1f) * 0.3f;
        float delta = (n - 0.5f) * 2f;
        _light.intensity = _baseIntensity * (1f + delta * _intensityAmplitude);
        _light.range = _baseRange * (1f + delta * _rangeAmplitude);
    }
}
