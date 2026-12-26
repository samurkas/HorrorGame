using System.Collections;
using UnityEngine;

/// <summary>How hard an encounter hits. The director spaces the loud ones out and lets quiet ones pile up.</summary>
public enum EncounterWeight { Doubt = 0, Presence = 1, Strike = 2 }

/// <summary>
/// One way the house can frighten the player. Subclasses live in Encounters/Library, one file each, and are added
/// to the EncounterDirector object by EncounterBuilder.
///
/// Rules every encounter follows:
///  - It never explains itself on screen. No HUD text.
///  - Run() must always end by itself, and Cleanup() must undo everything it changed (figures, lights, sounds, doors),
///    because the director calls Cleanup() when a run is cut short by a phone call, a hunt or an ending.
///  - Put a figure down only where the player cannot see that spot at that moment (ctx.CanSee / ctx.CanSeeFigure).
///  - Whatever is random must stay random: position, delay and side, so it never plays the same way twice.
/// </summary>
public abstract class Encounter : MonoBehaviour
{
    [Header("When")]
    [SerializeField, Range(1, 5)] private int _minAct = 1;
    [SerializeField, Range(1, 5)] private int _maxAct = 4;
    [SerializeField, Tooltip("How many times it may come before it has to stay away for a long while (see the director). 1 means once a night.")] private int _maxRuns = 3;
    [SerializeField, Tooltip("Seconds before the same encounter may come back.")] private float _cooldown = 150f;
    [SerializeField, Tooltip("Relative chance among the encounters that fit the moment.")] private float _chance = 1f;

    public int MinAct => _minAct;
    public int MaxAct => _maxAct;
    public int MaxRuns => _maxRuns;
    public float Cooldown => _cooldown;
    public float Chance => _chance;

    /// <summary>How many times it has run, and when it last ended (Time.time). Written by the director.</summary>
    public int Runs { get; set; }
    public float LastEnded { get; set; } = -9999f;

    /// <summary>What can set it off. Combine flags; include Timer if it may also come out of nowhere.</summary>
    public abstract EncounterTrigger Triggers { get; }

    public abstract EncounterWeight Weight { get; }

    /// <summary>Is this the right place and moment? Cheap checks only; called for every encounter when one is due.</summary>
    public abstract bool CanRun(EncounterContext ctx);

    /// <summary>The encounter itself.</summary>
    public abstract IEnumerator Run(EncounterContext ctx);

    /// <summary>Undo everything. Called after every run, finished or interrupted.</summary>
    public virtual void Cleanup(EncounterContext ctx) { }

    protected void Configure(int minAct, int maxAct, int maxRuns, float cooldown, float chance)
    {
        _minAct = minAct;
        _maxAct = maxAct;
        _maxRuns = maxRuns;
        _cooldown = cooldown;
        _chance = chance;
    }

    /// <summary>Plays a clip (or another take of it) in the world on the SFX bus. Silently does nothing without a clip.</summary>
    protected static void Sound(AudioClip clip, Vector3 where, float volume = 1f, float minDistance = 1.2f, float maxDistance = 20f)
    {
        clip = SoundVariantBank.Pick(clip);
        if (clip != null) AudioRouting.PlayOneShotAt(clip, where, AudioRouting.Bus.Sfx, volume, minDistance, maxDistance);
    }
}
