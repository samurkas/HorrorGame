using System;
using UnityEngine;

/// <summary>
/// C# event channel for night lifecycle notifications and read-only night clock state.
/// Decouples NightManager from gameplay systems (stove, cold, ambient audio, scare director,
/// endings, input, phone, tension, tutorials, night-only props) so neither side holds direct references.
/// </summary>
public static class NightEvents
{
    /// <summary>Currently active night data (null before NightManager initializes).</summary>
    public static NightData CurrentNight { get; private set; }

    /// <summary>Seconds elapsed since gameplay started this night.</summary>
    public static float NightSeconds { get; private set; }

    /// <summary>Normalized night clock progress (0..1).</summary>
    public static float NightProgress { get; private set; }

    /// <summary>Current interpolated storm intensity (0..1).</summary>
    public static float Storm { get; private set; }

    /// <summary>True once the intro card finishes and the night clock is ticking.</summary>
    public static bool IsRunning { get; private set; }

    /// <summary>Raised at the start of a night once NightData is selected (before intro ends).</summary>
    public static event Action<NightData> NightLoaded;

    /// <summary>Raised when the intro card finishes and gameplay begins.</summary>
    public static event Action<NightData> NightStarted;

    /// <summary>Raised each frame while the night runs with (normalizedProgress, stormStrength).</summary>
    public static event Action<float, float> StormUpdated;

    /// <summary>Raised when the night clock completes cleanly (before fade-out and next scene load).</summary>
    public static event Action<NightData> NightCompleted;

    /// <summary>Raised when the night fails due to missing required flags (failTitleKey, failBodyKey).</summary>
    public static event Action<string, string> NightFailed;

    /// <summary>Raised when the night flow locks or unlocks gameplay input.</summary>
    public static event Action<bool> GameplayEnabledChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        ClearState();
        NightLoaded = null;
        NightStarted = null;
        StormUpdated = null;
        NightCompleted = null;
        NightFailed = null;
        GameplayEnabledChanged = null;
    }

    public static void ClearState()
    {
        CurrentNight = null;
        NightSeconds = 0f;
        NightProgress = 0f;
        Storm = 0f;
        IsRunning = false;
    }

    public static void PublishNightLoaded(NightData night)
    {
        CurrentNight = night;
        NightSeconds = 0f;
        NightProgress = 0f;
        Storm = night != null ? night.StormStart : 0f;
        IsRunning = false;
        NightLoaded?.Invoke(night);
    }

    public static void PublishNightStarted(NightData night)
    {
        NightSeconds = 0f;
        NightProgress = 0f;
        IsRunning = true;
        NightStarted?.Invoke(night);
    }

    public static void PublishTick(float seconds, float progress, float storm)
    {
        NightSeconds = seconds;
        NightProgress = progress;
        Storm = storm;
        StormUpdated?.Invoke(progress, storm);
    }

    public static void SetRunning(bool running)
    {
        IsRunning = running;
    }

    public static void PublishNightCompleted(NightData night)
    {
        IsRunning = false;
        NightCompleted?.Invoke(night);
    }

    public static void PublishNightFailed(string titleKey, string bodyKey)
    {
        IsRunning = false;
        NightFailed?.Invoke(titleKey, bodyKey);
    }

    public static void PublishGameplayEnabled(bool enabled)
    {
        GameplayEnabledChanged?.Invoke(enabled);
    }
}
