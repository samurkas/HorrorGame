using UnityEngine;

/// <summary>
/// Dynamically transitions fog density between cozy indoor visibility and dense outdoor blizzard fog
/// using <see cref="ColdSystem.IsOutdoors"/>, and intensifies frosted window glass across later nights.
/// </summary>
public class AtmosphereZoneController : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private float _indoorFogDensity = 0.017f;
    [SerializeField] private float _outdoorFogDensity = 0.048f;
    [SerializeField] private float _fogLerpSpeed = 1.6f;

    [Header("Window Frost (per night)")]
    [SerializeField] private Material _windowGlassMaterial;
    [SerializeField, Range(0f, 1f)] private float _night1FrostAlpha = 0.36f;
    [SerializeField, Range(0f, 1f)] private float _night12FrostAlpha = 0.62f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private float _baseFrostAlpha = 0.45f;
    private bool _capturedBaseAlpha;

    private void Awake()
    {
        if (_cold == null) _cold = FindAnyObjectByType<ColdSystem>();
        if (_windowGlassMaterial != null && _windowGlassMaterial.HasProperty(BaseColorId))
        {
            _baseFrostAlpha = _windowGlassMaterial.GetColor(BaseColorId).a;
            _capturedBaseAlpha = true;
        }
    }

    private void OnEnable()
    {
        NightEvents.NightLoaded += OnNightLoaded;
        if (NightEvents.CurrentNight != null) OnNightLoaded(NightEvents.CurrentNight);
    }

    private void OnDisable()
    {
        NightEvents.NightLoaded -= OnNightLoaded;
        if (_capturedBaseAlpha && _windowGlassMaterial != null && _windowGlassMaterial.HasProperty(BaseColorId))
        {
            Color c = _windowGlassMaterial.GetColor(BaseColorId);
            c.a = _baseFrostAlpha;
            _windowGlassMaterial.SetColor(BaseColorId, c);
        }
    }

    private void OnNightLoaded(NightData night)
    {
        if (night == null || _windowGlassMaterial == null || !_windowGlassMaterial.HasProperty(BaseColorId)) return;
        float t = Mathf.InverseLerp(1f, 12f, night.NightNumber);
        Color c = _windowGlassMaterial.GetColor(BaseColorId);
        c.a = Mathf.Lerp(_night1FrostAlpha, _night12FrostAlpha, t);
        _windowGlassMaterial.SetColor(BaseColorId, c);
    }

    private void Update()
    {
        if (!RenderSettings.fog) return;
        bool outdoors = _cold != null && _cold.IsOutdoors;
        float target = outdoors ? _outdoorFogDensity : _indoorFogDensity;
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, target, 1f - Mathf.Exp(-_fogLerpSpeed * Time.deltaTime));
    }
}
