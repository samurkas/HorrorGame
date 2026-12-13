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
    [SerializeField] private float _warmRadius = 4.5f;
    [SerializeField] private float _warmRate = 0.12f;
    [SerializeField] private float _coolRate = 0.010f;          // away from a lit stove
    [SerializeField] private float _stoveOutCoolRate = 0.022f;  // stove dead: the whole house is cold
    [SerializeField] private float _freezeGraceSeconds = 18f;

    [SerializeField, Range(0f, 1f)] private float _warmth = 0.95f;

    private float _timeAtZero;
    private bool _frozen;

    /// <summary>Night data scales cooling (&gt;1 = colder nights).</summary>
    public float ColdMultiplier { get; set; } = 1f;

    public float Warmth => _warmth;
    /// <summary>0 (warm) .. 1 (freezing).</summary>
    public float Coldness => 1f - _warmth;
    public event Action OnFrozen;

    private void Update()
    {
        if (_frozen) return;
        float dt = Time.deltaTime;

        float rate;
        if (_stove != null && _stove.IsLit)
        {
            float dist = Vector3.Distance(transform.position, _stove.transform.position);
            float reach = Mathf.Lerp(2f, _warmRadius, Mathf.Clamp01(_stove.Fuel * 1.6f));
            if (dist < reach) rate = _warmRate * (1f - dist / reach + 0.15f);
            else rate = -_coolRate * ColdMultiplier;
        }
        else
        {
            rate = -_stoveOutCoolRate * ColdMultiplier;
        }
        _warmth = Mathf.Clamp01(_warmth + rate * dt);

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
        if (_hands != null) _hands.Tremble = Mathf.Pow(cold, 1.6f) * 0.9f;
        if (_flashlight != null && cold > 0.6f) _flashlight.ColdFlicker = (cold - 0.6f) * 1.2f;
        else if (_flashlight != null) _flashlight.ColdFlicker = 0f;
    }
}
