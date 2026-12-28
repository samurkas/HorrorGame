using System;
using UnityEngine;

/// <summary>
/// The stove (ocak): the hearth of the house. Fuel burns down steadily over the continuous night;
/// feeding it firewood keeps warmth, firelight, and sanity alive. When it dies, cold and dread spike.
/// </summary>
public class Stove : MonoBehaviour, IInteractable
{
    [Header("Fuel")]
    [SerializeField, Range(0f, 1f)] private float _fuel = 0.82f;
    [SerializeField] private float _burnSecondsFromFull = 1400f;
    [SerializeField] private float _fuelPerWood = 0.38f;
    [SerializeField] private ItemData _woodItem;
    [SerializeField, Range(0.2f, 1f), Tooltip("How fast it burns in story mode.")] private float _storyModeBurn = 0.55f;

    [Header("Light")]
    [SerializeField] private Light _light;
    [SerializeField] private float _maxIntensity = 2.8f;
    [SerializeField] private float _maxRange = 7.8f;
    [SerializeField] private float _flickerSpeed = 6.2f;

    [Header("Audio")]
    [SerializeField] private AudioSource _crackle;
    [SerializeField] private AudioClip _crackleClip;
    [SerializeField] private AudioClip _logThumpClip;

    [Header("Prompts")]
    [SerializeField] private string _addWoodPrompt = "#ui.add_wood";
    [SerializeField] private string _needWoodPrompt = "#ui.need_wood";
    [SerializeField] private string _fullPrompt = "#ui.stove_full";

    [Header("Colour & Visuals")]
    [SerializeField] private Color _emberColor = new Color(1f, 0.28f, 0.08f);
    [SerializeField] private Color _flameColor = new Color(1f, 0.62f, 0.26f);
    [SerializeField] private Renderer _emberRenderer;
    [SerializeField] private ParticleSystem _fireParticles;
    [SerializeField] private ParticleSystem _sparkParticles;
    [SerializeField] private ParticleSystem _smokeParticles;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly Color EmberHot = new Color(1f, 0.36f, 0.09f);
    private MaterialPropertyBlock _emberBlock;
    private float _seed;
    private float _flare;
    private AudioClip _logThump;
    private Inventory _inventory;
    private float _lastReported = -1f;
    private float _lastSaved = -1f;

    public float BurnMultiplier { get; set; } = 1.6f;
    public float Fuel => _fuel;
    public bool IsLit => _fuel > 0.02f;
    public string NeedWoodPrompt => _needWoodPrompt;
    /// <summary>The fire's light. It is not a child of the stove, so do not look for it there.</summary>
    public Light FireLight => _light;
    public AudioSource Crackle => _crackle;
    public event Action<float> FuelChanged;

    private void Awake()
    {
        _seed = UnityEngine.Random.value * 50f;
        _emberBlock = new MaterialPropertyBlock();
        if (_emberRenderer != null && _emberRenderer.sharedMaterial != null)
            _emberRenderer.sharedMaterial.EnableKeyword("_EMISSION");
        _fuel = SaveSystem.StoveFuel(_fuel);
        _inventory = FindAnyObjectByType<Inventory>();
        _input = FindAnyObjectByType<PlayerInputReader>();
        _logThump = _logThumpClip != null ? _logThumpClip : FoleyBank.Get(Foley.LogOnFire);
        if (_logThump == null) _logThump = ProceduralAudio.Thump();
        if (_crackle != null)
        {
            AudioRouting.Route(_crackle, AudioRouting.Bus.Ambience);
            _crackle.clip = _crackleClip != null ? _crackleClip : ProceduralAudio.Crackle();
            _crackle.loop = true;
            _crackle.spatialBlend = 1f;
            _crackle.minDistance = 1.5f;
            _crackle.maxDistance = 10f;
            _crackle.Play();
        }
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
    }

    private void OnNightLoaded(NightData night)
    {
        OnActChanged(NightEvents.CurrentAct);
    }

    private void OnActChanged(int act)
    {
        // Escalates gradually as the storm deepens across the 5 acts of the single night
        BurnMultiplier = act switch
        {
            1 => 1.5f,
            2 => 1.85f,
            3 => 2.25f,
            4 => 2.5f,
            _ => 2.0f
        };
    }

    /// <summary>
    /// Supernatural draft/punishment reduces stove fuel (e.g. answering a door voice). A drain leaves a last faint
    /// ember behind, but never raises the fuel: a stove that is already out stays out.
    /// </summary>
    public void DrainFuel(float amount)
    {
        _fuel = Mathf.Min(_fuel, Mathf.Max(0.05f, _fuel - Mathf.Max(0f, amount)));
        FuelChanged?.Invoke(_fuel);
    }

    public string GetPrompt()
    {
        if (_fuel > 0.94f) return _fullPrompt;
        if (_inventory != null && !_inventory.Has(_woodItem)) return _needWoodPrompt;
        return _addWoodPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        Inventory inv = interactor != null ? interactor.Inventory : _inventory;
        if (_fuel <= 0.94f && inv != null && inv.Remove(_woodItem))
        {
            bool wasOut = _fuel <= 0.01f;
            _fuel = Mathf.Min(1f, _fuel + _fuelPerWood);
            FuelChanged?.Invoke(_fuel);
            _flare = 1f;
            // The log has already left the saved inventory, so the fire it made is saved with it.
            _lastSaved = _fuel;
            SaveSystem.SetStoveFuel(_fuel);
            // Through the bank and not through the fire's own source: that one is silent while the stove is out.
            AudioRouting.PlayOneShotAt(_logThump, transform.position + Vector3.up * 0.5f, AudioRouting.Bus.Sfx, 0.75f);
            if (wasOut) FoleyBank.Play(Foley.MatchLight, transform.position + Vector3.up * 0.5f, 0.9f);
        }
    }

    private PlayerInputReader _input;

    // The fire stands still whenever the cold does: over a letter, a lock, or the memory.
    private bool Paused => Flashback1985Director.IsRunning
        || (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden);

    private static bool NightRunning() => NightEvents.CurrentNight == null || NightEvents.IsRunning;

    private void Update()
    {
        // Being blown out is a story beat and does not wait.
        if (_fuel > 0f && NightRunning() && (BurnMultiplier >= 50f || !Paused))
        {
            float effectiveBurn = BurnMultiplier * NightEvents.OvertimeMultiplier;
            if (GameSettings.StoryMode && BurnMultiplier < 50f) effectiveBurn *= _storyModeBurn;
            _fuel = Mathf.Max(0f, _fuel - effectiveBurn * Time.deltaTime / _burnSecondsFromFull);
            // Blown out (NightManager burns the last ember away in a moment) it has a sound of its own.
            if (_fuel <= 0f && BurnMultiplier < 50f) FoleyBank.Play(Foley.StoveDies, transform.position + Vector3.up * 0.5f, 0.9f, null, 16f);
            if (Mathf.Abs(_fuel - _lastReported) > 0.005f || _fuel <= 0f) { _lastReported = _fuel; FuelChanged?.Invoke(_fuel); }
        }
        // In steps: each one writes the save file.
        if (NightEvents.IsRunning && (Mathf.Abs(_fuel - _lastSaved) > 0.05f || (_fuel <= 0f && _lastSaved > 0f)))
        {
            _lastSaved = _fuel;
            SaveSystem.SetStoveFuel(_fuel);
        }

        float level = Mathf.Clamp01(_fuel * 1.5f);
        float noise = Mathf.PerlinNoise(_seed, Time.time * _flickerSpeed);
        _flare = Mathf.MoveTowards(_flare, 0f, Time.deltaTime * 0.8f);
        float pulse = 0.86f + 0.24f * noise + 0.45f * _flare;
        Color fireTint = Color.Lerp(_emberColor, _flameColor, level);

        if (_light != null)
        {
            _light.enabled = _fuel > 0.01f;
            _light.intensity = _maxIntensity * level * pulse;
            _light.range = Mathf.Lerp(3.2f, _maxRange, level);
            _light.color = fireTint;
        }

        if (_emberRenderer != null)
        {
            if (_emberBlock == null) _emberBlock = new MaterialPropertyBlock();
            _emberRenderer.GetPropertyBlock(_emberBlock);
            float emitStrength = _fuel > 0.01f ? Mathf.Lerp(0.45f, 1.9f, level) * pulse : 0f;
            // Kept well below the light's own colour: brighter or paler and the bed burns out to a white rectangle.
            _emberBlock.SetColor(EmissionColorId, Color.Lerp(_emberColor, EmberHot, level) * emitStrength);
            _emberRenderer.SetPropertyBlock(_emberBlock);
        }

        if (_fireParticles != null)
        {
            ParticleSystem.EmissionModule em = _fireParticles.emission;
            em.rateOverTime = _fuel > 0.02f ? Mathf.Lerp(6f, 34f, level) * (1f + 0.9f * _flare) : 0f;
        }

        if (_sparkParticles != null)
        {
            ParticleSystem.EmissionModule em = _sparkParticles.emission;
            em.rateOverTime = _fuel > 0.02f ? Mathf.Lerp(2f, 14f, level) * (1f + 1.4f * _flare) : 0f;
        }

        if (_smokeParticles != null)
        {
            ParticleSystem.EmissionModule em = _smokeParticles.emission;
            em.rateOverTime = _fuel > 0.02f ? Mathf.Lerp(1.5f, 5.5f, level) : 0f;
        }

        if (_crackle != null) _crackle.volume = level * 0.6f * AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
    }
}
