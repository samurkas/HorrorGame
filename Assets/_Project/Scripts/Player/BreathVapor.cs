using UnityEngine;

/// <summary>
/// Puffs of breath in front of the camera. Visible when the player is cold; the colder, the
/// faster and bigger the puffs. Emission is driven here (bursts), not by the particle module rate.
/// </summary>
public class BreathVapor : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private ParticleSystem _particles;
    [SerializeField] private float _warmCutoff = 0.85f;      // no vapor above this warmth
    [SerializeField] private float _slowInterval = 4.2f;
    [SerializeField] private float _fastInterval = 1.8f;

    private float _timer;

    private void Update()
    {
        if (HideSpot.IsHoldingBreath) return;
        float cold = _cold.Coldness;
        if (_cold.Warmth > _warmCutoff) return;

        _timer -= Time.deltaTime;
        if (_timer > 0f) return;

        float t = Mathf.Clamp01(cold);
        _timer = Mathf.Lerp(_slowInterval, _fastInterval, t);
        int count = Mathf.RoundToInt(Mathf.Lerp(4, 11, t));
        _particles.Emit(count);
    }
}
