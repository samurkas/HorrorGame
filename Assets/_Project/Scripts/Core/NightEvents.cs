using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// C# event channel for chapter/night lifecycle notifications, act progression, objective leads,
/// and read-only atmosphere clock state.
/// </summary>
[NoAutoStaticsCleanup]
public static class NightEvents
{
    /// <summary>Currently active chapter/night data (null before NightManager initializes).</summary>
    public static NightData CurrentNight { get; private set; }

    /// <summary>Current investigation act in single-chapter mode (1..5).</summary>
    public static int CurrentAct { get; private set; } = 1;

    /// <summary>Current subtle objective / investigation lead localization key.</summary>
    public static string CurrentObjectiveKey { get; private set; } = string.Empty;

    /// <summary>Seconds elapsed since gameplay started.</summary>
    public static float NightSeconds { get; private set; }

    /// <summary>Normalized night atmosphere progress (0..1; drives clock 23:00 -> 03:00 and storm).</summary>
    public static float NightProgress { get; private set; }

    /// <summary>Current interpolated storm intensity (0..1).</summary>
    public static float Storm { get; private set; }

    /// <summary>True once the intro card finishes and gameplay is running.</summary>
    public static bool IsRunning { get; private set; }

    /// <summary>Legacy dawn flag (false in continuous single-chapter mode).</summary>
    public static bool IsReadyForDawn { get; private set; }

    /// <summary>Escalation multiplier (1..2.2).</summary>
    public static float OvertimeMultiplier { get; private set; } = 1f;

    /// <summary>True while a door-voice encounter is actively playing.</summary>
    public static bool DoorEncounterActive { get; private set; }

    /// <summary>True once at least one door-voice encounter has finished.</summary>
    public static bool DoorEncounterResolved { get; private set; }

    public static event Action<NightData> NightLoaded;
    public static event Action<NightData> NightStarted;
    public static event Action<float, float> StormUpdated;
    public static event Action<NightData> NightCompleted;
    public static event Action<string, string> NightFailed;
    public static event Action<bool> GameplayEnabledChanged;
    public static event Action DawnRequested;
    public static event Action<int> ActChanged;
    public static event Action<string> ObjectiveChanged;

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
        DawnRequested = null;
        ActChanged = null;
        ObjectiveChanged = null;
    }

    public static void ClearState()
    {
        CurrentNight = null;
        CurrentAct = 1;
        CurrentObjectiveKey = string.Empty;
        NightSeconds = 0f;
        NightProgress = 0f;
        Storm = 0f;
        IsRunning = false;
        IsReadyForDawn = false;
        OvertimeMultiplier = 1f;
        DoorEncounterActive = false;
        DoorEncounterResolved = false;
    }

    public static void PublishNightLoaded(NightData night)
    {
        CurrentNight = night;
        CurrentAct = 1;
        CurrentObjectiveKey = string.Empty;
        NightSeconds = 0f;
        NightProgress = 0f;
        Storm = night != null ? night.StormStart : 0.35f;
        IsRunning = false;
        IsReadyForDawn = false;
        OvertimeMultiplier = 1f;
        DoorEncounterActive = false;
        DoorEncounterResolved = false;
        NightLoaded?.Invoke(night);
    }

    public static void PublishNightStarted(NightData night)
    {
        NightSeconds = 0f;
        IsRunning = true;
        NightStarted?.Invoke(night);
    }

    public static void PublishActChanged(int act)
    {
        int clamped = Mathf.Clamp(act, 1, 5);
        if (CurrentAct == clamped) return;
        CurrentAct = clamped;
        ActChanged?.Invoke(CurrentAct);
    }

    public static void PublishObjective(string key)
    {
        if (CurrentObjectiveKey == key) return;
        CurrentObjectiveKey = key ?? string.Empty;
        ObjectiveChanged?.Invoke(CurrentObjectiveKey);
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

    public static void SetReadyForDawn(bool ready)
    {
        IsReadyForDawn = ready;
    }

    public static void PublishOvertime(float multiplier)
    {
        OvertimeMultiplier = Mathf.Max(1f, multiplier);
    }

    public static void SetDoorEncounterState(bool active, bool resolved = false)
    {
        DoorEncounterActive = active;
        if (resolved) DoorEncounterResolved = true;
    }

    public static void PublishDawnRequested()
    {
        DawnRequested?.Invoke();
    }
}
