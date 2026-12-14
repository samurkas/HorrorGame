using System;
using UnityEngine;

/// <summary>
/// The stove (ocak): the only reliable warmth in the house. Fuel burns down over time;
/// the player feeds it wood. When it dies the house freezes. Light and crackle follow the fuel level.
/// </summary>
public class Stove : MonoBehaviour, IInteractable
{
    [Header("Fuel")]
    [SerializeField, Range(0f, 1f)] private float _fuel = 0.75f;
    [SerializeField] private float _burnSecondsFromFull = 1200f;
    [SerializeField] private float _fuelPerWood = 0.35f;
    [SerializeField] private ItemData _woodItem;

    [Header("Light")]
    [SerializeField] private Light _light;
    [SerializeField] private float _maxIntensity = 2.8f;
    [SerializeField] private float _maxRange = 8.5f;
    [SerializeField] private float _flickerSpeed = 6f;

    [Header("Audio")]
    [SerializeField] private AudioSource _crackle;
    [Tooltip("Optional real fire loop; falls back to the procedural crackle.")]
    [SerializeField] private AudioClip _crackleClip;
    [Tooltip("Optional real firewood thump SFX; falls back to cached procedural thump.")]
    [SerializeField] private AudioClip _logThumpClip;

    [Header("Prompts")]
    [SerializeField] private string _addWoodPrompt = "#ui.add_wood";
    [SerializeField] private string _needWoodPrompt = "#ui.need_wood";
    [SerializeField] private string _fullPrompt = "#ui.stove_full";
    [SerializeField] private string _waitDawnPrompt = "#ui.wait_dawn";

    [Header("Colour & Visuals")]
    [SerializeField] private Color _emberColor = new Color(1f, 0.25f, 0.07f);
    [SerializeField] private Color _flameColor = new Color(1f, 0.58f, 0.22f);
    [SerializeField] private Renderer _emberRenderer;
    [SerializeField] private ParticleSystem _fireParticles;
    [SerializeField] private ParticleSystem _smokeParticles;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock _emberBlock;
    private float _seed;
    private float _flare;            // brief brightness burst after adding wood
    private AudioClip _logThump;
    private Inventory _inventory;
    private float _lastReported = -1f;

    /// <summary>0..1; night data scales how fast it burns (&gt;1 = faster).</summary>
    public float BurnMultiplier { get; set; } = 1f;

    public float Fuel => _fuel;
    public bool IsLit => _fuel > 0.02f;
    public event Action<float> FuelChanged;

    private void Awake()
    {
        _seed = UnityEngine.Random.value * 50f;
        _emberBlock = new MaterialPropertyBlock();
        _inventory = FindAnyObjectByType<Inventory>();
        _logThump = _logThumpClip != null ? _logThumpClip : ProceduralAudio.Thump();
        if (_crackle != null)
        {
            AudioRouting.Route(_crackle, AudioRouting.Bus.Ambience);
            _crackle.clip = _crackleClip != null ? _crackleClip : ProceduralAudio.Crackle();
            _crackle.loop = true;
            _crackle.spatialBlend = 1f;
            _crackle.minDistance = 1.5f;
            _crackle.maxDistance = 9f;
            _crackle.Play();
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
    }

    private void OnNightLoaded(NightData night)
    {
        if (night == null) return;
        // Rebalance effective burn speed per night so Night 1 stays forgiving while Nights 3+ require yard firewood.
        float nightScale = night.NightNumber switch
        {
            1 => 2.4f,
            3 => 4.2f,
            7 => 4.8f,
            11 => 4.5f,
            12 => 3.5f,
            _ => 3.0f
        };
        BurnMultiplier = night.StoveBurnMultiplier * nightScale;
    }

    private bool CanWaitForDawn() => IsLit && _fuel >= 0.25f && NightEvents.IsReadyForDawn;

    public string GetPrompt()
    {
        if (_fuel > 0.95f) return CanWaitForDawn() ? _waitDawnPrompt : _fullPrompt;
        if (_inventory != null && !_inventory.Has(_woodItem)) return CanWaitForDawn() ? _waitDawnPrompt : _needWoodPrompt;
        return _addWoodPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        Inventory inv = interactor.Inventory;
        if (_fuel <= 0.95f && inv != null && inv.Remove(_woodItem))
        {
            _fuel = Mathf.Min(1f, _fuel + _fuelPerWood);
            FuelChanged?.Invoke(_fuel);
            _flare = 1f;
            if (_crackle != null) _crackle.PlayOneShot(_logThump, 0.7f);
            return;
        }

        if (CanWaitForDawn()) NightEvents.PublishDawnRequested();
    }

    /// <summary>Used by hints: prompt when the player has no wood.</summary>
    public string NeedWoodPrompt => _needWoodPrompt;

    // The fire only burns down once the night clock runs (not during the title card).
    private static bool NightRunning() => NightEvents.CurrentNight == null || NightEvents.IsRunning;

    private void Update()
    {
        if (_fuel > 0f && NightRunning())
        {
            float effectiveBurn = BurnMultiplier * NightEvents.OvertimeMultiplier;
            _fuel = Mathf.Max(0f, _fuel - effectiveBurn * Time.deltaTime / _burnSecondsFromFull);
            // Report in small steps instead of every frame.
            if (Mathf.Abs(_fuel - _lastReported) > 0.005f || _fuel <= 0f) { _lastReported = _fuel; FuelChanged?.Invoke(_fuel); }
        }

        float level = Mathf.Clamp01(_fuel * 1.6f);   // dims noticeably once fuel is low
        float noise = Mathf.PerlinNoise(_seed, Time.time * _flickerSpeed);
        _flare = Mathf.MoveTowards(_flare, 0f, Time.deltaTime * 0.8f);
        float pulse = 0.82f + 0.3f * noise + 0.5f * _flare;
        Color fireTint = Color.Lerp(_emberColor, _flameColor, level);

        if (_light != null)
        {
            _light.enabled = _fuel > 0.01f;
            _light.intensity = _maxIntensity * level * pulse;
            _light.range = Mathf.Lerp(3.5f, _maxRange, level);
            _light.color = fireTint;   // dying fire turns deep red
        }

        if (_emberRenderer != null)
        {
            if (_emberBlock == null) _emberBlock = new MaterialPropertyBlock();
            _emberRenderer.GetPropertyBlock(_emberBlock);
            float emitStrength = _fuel > 0.01f ? Mathf.Lerp(0.4f, 3.6f, level) * pulse : 0f;
            _emberBlock.SetColor(EmissionColorId, fireTint * emitStrength);
            _emberRenderer.SetPropertyBlock(_emberBlock);
        }

        if (_fireParticles != null)
        {
            ParticleSystem.EmissionModule em = _fireParticles.emission;
            em.rateOverTime = _fuel > 0.02f ? Mathf.Lerp(2f, 14f, level) * (1f + 0.8f * _flare) : 0f;
        }

        if (_smokeParticles != null)
        {
            ParticleSystem.EmissionModule em = _smokeParticles.emission;
            em.rateOverTime = _fuel > 0.02f ? Mathf.Lerp(1.5f, 5f, level) : 0f;
        }

        if (_crackle != null) _crackle.volume = level * 0.6f * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
    }
}
