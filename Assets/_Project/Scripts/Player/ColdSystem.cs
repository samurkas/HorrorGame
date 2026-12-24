using System;
using UnityEngine;

/// <summary>
/// The cold belongs to the house, not to Deniz (who never feels it: that is the secret of the story).
/// <see cref="Warmth"/> is how warm the house is, 0..1. A lit stove holds it up; with the stove dead it falls and
/// frost closes in on the picture (ColdUI). Nothing drains outdoors and nothing there kills. Only a stove left dead
/// for a long time without a break ends the night (OnFrozen): the cold that was waited for never comes.
/// </summary>
public class ColdSystem : MonoBehaviour
{
    [SerializeField] private Stove _stove;
    [SerializeField] private HandsRig _hands;
    [SerializeField] private Flashlight _flashlight;

    [Header("Cooling")]
    [SerializeField, Tooltip("Seconds for a dead stove to take the house from warm to fully frosted. Night multipliers shorten it.")]
    private float _houseCoolSeconds = 200f;
    [SerializeField, Tooltip("Seconds without a break with the stove dead (indoors) before the Frozen ending.")]
    private float _deadStoveSeconds = 210f;

    [Header("Warming")]
    [SerializeField, Tooltip("Seconds for a relit stove to warm the whole house again.")]
    private float _thawSeconds = 18f;
    [SerializeField, Tooltip("Close to the lit stove the frost leaves faster.")]
    private float _warmRadius = 5.2f;
    [SerializeField] private float _warmRate = 0.14f;
    [SerializeField, Tooltip("Seconds for a sudden supernatural chill to pass.")]
    private float _chillFadeSeconds = 12f;
    [SerializeField] private float _healthRegen = 0.025f;

    [SerializeField, Range(0f, 1f)] private float _warmth = 0.95f;

    private float _chill;          // a passing shock on top of the house's own warmth
    private float _deadSeconds;
    private bool _frozen;
    private float _health = 1f;
    private IndoorVolume[] _volumes;
    private PlayerInputReader _input;
    private bool _outdoors;

    /// <summary>Night data scales cooling (&gt;1 = colder nights).</summary>
    public float ColdMultiplier { get; set; } = 1f;

    public float Warmth => Mathf.Clamp01(_warmth - _chill);
    /// <summary>0 (warm) .. 1 (freezing).</summary>
    public float Coldness => 1f - Warmth;
    public event Action OnFrozen;

    public bool IsOutdoors => _outdoors;
    /// <summary>
    /// 1 = unshaken. Only supernatural blows lower it (it feeds the tension), it always comes back and it never kills.
    /// </summary>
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
        if (_hands != null) _hands.Tremble = 0f;   // the cold never shakes these hands
    }

    /// <summary>
    /// A comforting moment (a loved voice on the phone): warms, steadies, and puts the dead stove's clock back by
    /// the same share of its whole length (1 = starts it again).
    /// </summary>
    public void Comfort(float amount)
    {
        if (_frozen) return;
        _warmth = Mathf.Clamp01(_warmth + amount);
        _chill = Mathf.Clamp01(_chill - amount);
        _health = Mathf.Clamp01(_health + amount);
        _deadSeconds = Mathf.Max(0f, _deadSeconds - amount * _deadStoveSeconds);
    }

    /// <summary>Sudden supernatural cold shock (e.g. from OutdoorStalker getting too close). It passes; it never kills.</summary>
    public void ApplyColdShock(float warmthLoss, float healthLoss)
    {
        if (_frozen) return;
        _chill = Mathf.Clamp01(_chill + Mathf.Max(0f, warmthLoss));
        _health = Mathf.Clamp01(_health - Mathf.Max(0f, healthLoss));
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
        // Nothing moves while reading notes, solving puzzles, or playing the 1985 flashback.
        if (Flashback1985Director.IsRunning) return;
        if (_input != null && !_input.GameplayEnabled && !HideSpot.IsPlayerHidden) return;
        float dt = Time.deltaTime;
        _outdoors = ComputeOutdoors();

        _chill = Mathf.MoveTowards(_chill, 0f, dt / Mathf.Max(0.1f, _chillFadeSeconds));
        _health = Mathf.Min(1f, _health + _healthRegen * dt);

        if (_stove == null || _stove.IsLit)
        {
            _deadSeconds = 0f;
            float rate = 1f / Mathf.Max(0.1f, _thawSeconds);
            if (_stove != null)
            {
                float dist = Vector3.Distance(transform.position, _stove.transform.position);
                if (dist < _warmRadius) rate += _warmRate * (1f - dist / _warmRadius);
            }
            _warmth = Mathf.Clamp01(_warmth + rate * dt);
        }
        else if (!_outdoors)
        {
            float effectiveCold = ColdMultiplier * NightEvents.OvertimeMultiplier;
            _warmth = Mathf.Clamp01(_warmth - effectiveCold / Mathf.Max(1f, _houseCoolSeconds) * dt);
            _deadSeconds += dt;
            if (_deadSeconds >= _deadStoveSeconds)
            {
                _frozen = true;
                OnFrozen?.Invoke();
                return;
            }
        }

        float cold = Coldness;
        if (_flashlight != null)
            _flashlight.ColdFlicker = !_outdoors && cold > 0.78f ? Mathf.Clamp01((cold - 0.78f) * 1.45f) * 0.32f : 0f;
    }
}
