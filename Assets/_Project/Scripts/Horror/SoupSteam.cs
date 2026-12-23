using UnityEngine;

/// <summary>The two soups on the kitchen table steam during act 1 and have gone cold once the story moves on.</summary>
public class SoupSteam : MonoBehaviour
{
    private const string ActTwoFlag = "unlocked_Door_Pantry";

    [SerializeField] private ParticleSystem[] _steam;

    private void OnEnable() => NightEvents.ActChanged += OnActChanged;

    private void OnDisable() => NightEvents.ActChanged -= OnActChanged;

    private void Start()
    {
        // A loaded game that is already past act 1 starts with cold bowls, without a leftover puff.
        if (NightEvents.CurrentAct > 1 || GameFlags.Has(ActTwoFlag)) Cool(ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnActChanged(int act)
    {
        if (act > 1) Cool(ParticleSystemStopBehavior.StopEmitting);
    }

    private void Cool(ParticleSystemStopBehavior behaviour)
    {
        if (_steam == null) return;
        for (int i = 0; i < _steam.Length; i++)
            if (_steam[i] != null) _steam[i].Stop(true, behaviour);
    }
}
