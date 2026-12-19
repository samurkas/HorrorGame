using System;
using UnityEngine;

/// <summary>
/// Body warmth 0..1. Near a lit stove the player warms up; away from it (or with the stove dead)
/// they cool down. Cold shakes the hands, stutters the flashlight and drives the frost UI.
/// Staying at zero warmth for too long freezes the player to death (OnFrozen).
/// </summary>
public class ColdSystem : MonoBehaviour
{
    [SerializeField] private Stove _stove;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private Flashlight _flashlight;

    [Header("Rates (per second)")]
    [SerializeField] private float _warmRadius = 5.2f;
    [SerializeField] private float _warmRate = 0.14f;
    [SerializeField] private float _coolRate = 0.0014f;          // away from a lit stove
    [SerializeField] private float _stoveOutCoolRate = 0.0032f;  // stove dead: the whole house is cold
    [SerializeField] private float _freezeGraceSeconds = 22f;
    [SerializeField] private float _outdoorCoolRate = 0.015f;    // out in the yard (~65s before freezing)
    [Header("Health")]
    [SerializeField] private float _outdoorHealthDrain = 0.0075f;  // per second outside
    [SerializeField] private float _coldHealthDrain = 0.0045f;     // per second when nearly frozen anywhere
    [SerializeField] private float _healthRegen = 0.025f;          // per second indoors and warm

    [SerializeField, Range(0f, 1f)] private float _warmth = 0.95f;

    private float _timeAtZero;
    private bool _frozen;
    private float _health = 1f;
    private IndoorVolume[] _volumes;
    private PlayerInputReader _input;
    private bool _outdoors;

    /// <summary>Night data scales cooling (&gt;1 = colder nights).</summary>
    public float ColdMultiplier { get; set; } = 1f;

    public float Warmth => _warmth;
    /// <summary>0 (warm) .. 1 (freezing).</summary>
    public float Coldness => 1f - _warmth;
    public event Action OnFrozen;

    public bool IsOutdoors => _outdoors;
    /// <summary>0 (dead) .. 1 (healthy). Drains in the yard and when freezing, regenerates by the fire.</summary>
    public float Health => _health;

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
        ColdMultiplier = act switch
        {
            1 => 0.95f,
            2 => 1.1f,
            3 => 1.25f,
            4 => 1.35f,
            _ => 1.4f
        };
    }

    private void Start()
    {
        _volumes = FindObjectsByType<IndoorVolume>();
        _input = GetComponent<PlayerInputReader>();
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
    }

    /// <summary>A comforting moment (a loved voice on the phone): warms the player and restores some health.</summary>
    public void Comfort(float amount)
    {
        if (_frozen) return;
        _warmth = Mathf.Clamp01(_warmth + amount);
        _health = Mathf.Clamp01(_health + amount);
    }

    /// <summary>Sudden supernatural cold shock (e.g. from OutdoorStalker getting too close).</summary>
    public void ApplyColdShock(float warmthLoss, float healthLoss)
    {
        if (_frozen) return;
        _warmth = Mathf.Clamp01(_warmth - Mathf.Max(0f, warmthLoss));
        _health = Mathf.Clamp01(_health - Mathf.Max(0f, healthLoss));
        if (_health <= 0f)
        {
            _health = 0f;
            _frozen = true;
            OnFrozen?.Invoke();
        }
    }

    private bool ComputeOutdoors()
    {
        if (_volumes == null || _volumes.Length == 0) return false;
        Vector3 p = transform.position + Vector3.up;
        for (int i = 0; i < _volumes.Length; i++)
            if (_volumes[i].Contains(p)) return false;
        return true;
    }

    private static bool NightRunning() => NightEvents.CurrentNight == null || NightEvents.IsRunning;

    private void Update()
    {
        if (_frozen || !NightRunning()) return;
        // Never freeze/drain health while reading notes, solving puzzles, or playing the 1985 flashback.
        if (Flashback1985Director.IsRunning) return;
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return;
        float dt = Time.deltaTime;
        _outdoors = ComputeOutdoors();

        float effectiveCold = ColdMultiplier * NightEvents.OvertimeMultiplier;
        float rate;
        if (IsOutdoors)
        {
            rate = -_outdoorCoolRate * effectiveCold;
        }
        else if (_stove != null && _stove.IsLit)
        {
            float dist = Vector3.Distance(transform.position, _stove.transform.position);
            float reach = Mathf.Lerp(2f, _warmRadius, Mathf.Clamp01(_stove.Fuel * 1.6f));
            if (dist < reach) rate = _warmRate * (1f - dist / reach + 0.15f);
            else rate = -_coolRate * effectiveCold;
        }
        else
        {
            rate = -_stoveOutCoolRate * effectiveCold;
        }
        _warmth = Mathf.Clamp01(_warmth + rate * dt);

        bool stoveLit = _stove != null && _stove.IsLit;
        if (_outdoors) _health -= _outdoorHealthDrain * effectiveCold * (1f + Coldness) * dt;
        else if (_warmth < 0.2f && !stoveLit) _health -= _coldHealthDrain * dt;   // only a dead stove makes the house itself deadly
        else
        {
            // Back indoors with the fire burning: health always recovers, faster the warmer you are.
            float k = Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(0.2f, 0.5f, _warmth));
            _health = Mathf.Min(1f, _health + _healthRegen * k * dt);
        }
        if (_health <= 0f)
        {
            _health = 0f;
            _frozen = true;
            OnFrozen?.Invoke();
            return;
        }

        if (_warmth <= 0.001f)
        {
            _timeAtZero += dt;
            if (_timeAtZero >= _freezeGraceSeconds)
            {
                _frozen = true;
                OnFrozen?.Invoke();
            }
        }
        else
        {
            _timeAtZero = 0f;
        }

        float cold = Coldness;
        if (_hands != null) _hands.Tremble = Mathf.Pow(cold, 1.8f) * 0.78f;
        if (_flashlight != null && cold > 0.78f) _flashlight.ColdFlicker = Mathf.Clamp01((cold - 0.78f) * 1.45f) * 0.32f;
        else if (_flashlight != null) _flashlight.ColdFlicker = 0f;
    }
}
