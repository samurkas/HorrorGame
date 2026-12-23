using UnityEngine;

/// <summary>
/// Dynamically transitions fog density and nocturnal horizon mood between claustrophobic indoor haze
/// and dense freezing outdoor blizzard darkness using <see cref="ColdSystem.IsOutdoors"/>,
/// intensifies frosted window glass across acts, and deepens dread when TensionDirector spikes.
/// </summary>
public class AtmosphereZoneController : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private float _indoorFogDensity = 0.020f;
    [SerializeField] private float _outdoorFogDensity = 0.046f;
    [SerializeField] private float _fogLerpSpeed = 0.9f;
    [SerializeField] private Color _indoorFogColor = new Color(0.020f, 0.027f, 0.043f);
    [SerializeField] private Color _outdoorFogColor = new Color(0.030f, 0.042f, 0.070f);

    [Header("Window Frost (per act)")]
    [SerializeField] private Material _windowGlassMaterial;
    [SerializeField, Range(0f, 1f)] private float _night1FrostAlpha = 0.42f;
    [SerializeField, Range(0f, 1f)] private float _night12FrostAlpha = 0.68f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private TensionDirector _tension;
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

    private void Start()
    {
        _tension = FindAnyObjectByType<TensionDirector>();
    }

    private void OnEnable()
    {
        NightEvents.NightLoaded += OnNightLoaded;
        NightEvents.ActChanged += OnActChanged;
        if (NightEvents.CurrentNight != null) OnNightLoaded(NightEvents.CurrentNight);
    }

    private void OnDisable()
    {
        NightEvents.NightLoaded -= OnNightLoaded;
        NightEvents.ActChanged -= OnActChanged;
        if (_capturedBaseAlpha && _windowGlassMaterial != null && _windowGlassMaterial.HasProperty(BaseColorId))
        {
            Color c = _windowGlassMaterial.GetColor(BaseColorId);
            c.a = _baseFrostAlpha;
            _windowGlassMaterial.SetColor(BaseColorId, c);
        }
    }

    private void OnNightLoaded(NightData night) => OnActChanged(NightEvents.CurrentAct);

    private void OnActChanged(int act)
    {
        if (_windowGlassMaterial == null || !_windowGlassMaterial.HasProperty(BaseColorId)) return;
        float t = Mathf.InverseLerp(1f, 5f, act);
        Color c = _windowGlassMaterial.GetColor(BaseColorId);
        c.a = Mathf.Lerp(_night1FrostAlpha, _night12FrostAlpha, t);
        _windowGlassMaterial.SetColor(BaseColorId, c);
    }

    private void Update()
    {
        if (!RenderSettings.fog) return;
        // Yield atmospheric fog control during the 1985 blizzard flashback and the golden sunrise dawn finale.
        if (Flashback1985Director.IsRunning || InterrogationSystem.IsDawnPlaying) return;
        bool outdoors = _cold != null && _cold.IsOutdoors;
        float tensionBoost = _tension != null ? Mathf.InverseLerp(0.55f, 1f, _tension.Tension) * 0.006f : 0f;
        float targetDensity = (outdoors ? _outdoorFogDensity : _indoorFogDensity) + tensionBoost;
        Color targetColor = outdoors ? _outdoorFogColor : _indoorFogColor;
        float k = 1f - Mathf.Exp(-_fogLerpSpeed * Time.deltaTime);
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetDensity, k);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetColor, k);
    }
}
