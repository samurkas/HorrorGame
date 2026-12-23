using UnityEngine;

/// <summary>
/// The player's breath. Deliberately never visible, however cold it gets: the story's fifth rule is that what
/// shows no vapour is the thing inside the house, and the game never says so out loud. The class and its
/// references stay so the builder and the scene keep working.
/// </summary>
public class BreathVapor : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private ParticleSystem _particles;

    private void Start()
    {
        if (_particles == null) return;
        ParticleSystem.EmissionModule emission = _particles.emission;
        emission.enabled = false;
        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
