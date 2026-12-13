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
    [SerializeField] private float _burnSecondsFromFull = 240f;
    [SerializeField] private float _fuelPerWood = 0.35f;
    [SerializeField] private ItemData _woodItem;

    [Header("Light")]
    [SerializeField] private Light _light;
    [SerializeField] private float _maxIntensity = 2.8f;
    [SerializeField] private float _maxRange = 8.5f;
    [SerializeField] private float _flickerSpeed = 6f;

    [Header("Audio")]
    [SerializeField] private AudioSource _crackle;

    [Header("Prompts")]
    [SerializeField] private string _addWoodPrompt = "Add wood";
    [SerializeField] private string _needWoodPrompt = "The stove needs wood";
    [SerializeField] private string _fullPrompt = "The stove is full";

    private float _seed;

    /// <summary>0..1; night data scales how fast it burns (&gt;1 = faster).</summary>
    public float BurnMultiplier { get; set; } = 1f;

    public float Fuel => _fuel;
    public bool IsLit => _fuel > 0.02f;
    public event Action<float> FuelChanged;

    private void Awake()
    {
        _seed = UnityEngine.Random.value * 50f;
        if (_crackle != null)
        {
            _crackle.clip = ProceduralAudio.Crackle();
            _crackle.loop = true;
            _crackle.spatialBlend = 1f;
            _crackle.minDistance = 1.5f;
            _crackle.maxDistance = 9f;
            _crackle.Play();
        }
    }

    public string GetPrompt()
    {
        if (_fuel > 0.95f) return _fullPrompt;
        return _addWoodPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_fuel > 0.95f) return;
        Inventory inv = interactor.Inventory;
        if (inv == null || !inv.Remove(_woodItem)) return;
        _fuel = Mathf.Min(1f, _fuel + _fuelPerWood);
        FuelChanged?.Invoke(_fuel);
    }

    /// <summary>Used by hints: prompt when the player has no wood.</summary>
    public string NeedWoodPrompt => _needWoodPrompt;

    private void Update()
    {
        if (_fuel > 0f)
        {
            _fuel = Mathf.Max(0f, _fuel - BurnMultiplier * Time.deltaTime / _burnSecondsFromFull);
            FuelChanged?.Invoke(_fuel);
        }

        float level = Mathf.Clamp01(_fuel * 1.6f);   // dims noticeably once fuel is low
        if (_light != null)
        {
            float noise = Mathf.PerlinNoise(_seed, Time.time * _flickerSpeed);
            _light.enabled = _fuel > 0.01f;
            _light.intensity = _maxIntensity * level * (0.82f + 0.3f * noise);
            _light.range = Mathf.Lerp(3.5f, _maxRange, level);
        }
        if (_crackle != null) _crackle.volume = level * 0.6f;
    }
}
