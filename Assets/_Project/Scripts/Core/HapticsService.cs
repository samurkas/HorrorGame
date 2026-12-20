using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gamepad rumble for heartbeat, door knocks and scares. Silent unless a gamepad is connected, the player
/// last used it, and the Haptics setting is on. Motors are always released when the game pauses, loses
/// focus or the setting is turned off, so a pad can never be left vibrating.
/// </summary>
[NoAutoStaticsCleanup]
public static class HapticsService
{
    private static HapticsRunner _runner;
    private static float _low;
    private static float _high;
    private static float _until;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        _runner = null;
        _low = _high = _until = 0f;
    }

    /// <summary>Rumbles for <paramref name="seconds"/> (low = heavy motor, high = light motor, both 0..1).</summary>
    public static void Pulse(float low, float high, float seconds)
    {
        if (!GameSettings.Haptics || PlayerInputReader.CurrentDevice != InputDeviceKind.Gamepad) return;
        Gamepad pad = Gamepad.current;
        if (pad == null || Time.timeScale <= 0f) return;

        float now = Time.unscaledTime;
        // A stronger rumble already playing wins; otherwise the newest pulse replaces it.
        if (now < _until)
        {
            _low = Mathf.Max(_low, low);
            _high = Mathf.Max(_high, high);
            _until = Mathf.Max(_until, now + seconds);
        }
        else
        {
            _low = low;
            _high = high;
            _until = now + seconds;
        }

        EnsureRunner();
        pad.SetMotorSpeeds(Mathf.Clamp01(_low), Mathf.Clamp01(_high));
    }

    /// <summary>Two soft beats, scaled by <paramref name="intensity"/> (0..1).</summary>
    public static void Heartbeat(float intensity)
    {
        float i = Mathf.Clamp01(intensity);
        if (i <= 0.05f) return;
        Pulse(0.15f + 0.5f * i, 0f, 0.12f);
    }

    /// <summary>A run of <paramref name="count"/> short thumps, one per door knock.</summary>
    public static void Knocks(int count, float interval, float strength)
    {
        if (!GameSettings.Haptics || PlayerInputReader.CurrentDevice != InputDeviceKind.Gamepad || Gamepad.current == null) return;
        EnsureRunner();
        _runner.StartCoroutine(KnockRoutine(Mathf.Max(1, count), Mathf.Max(0.1f, interval), Mathf.Clamp01(strength)));
    }

    private static IEnumerator KnockRoutine(int count, float interval, float strength)
    {
        for (int i = 0; i < count; i++)
        {
            Pulse(strength, strength * 0.5f, 0.09f);
            yield return new WaitForSecondsRealtime(interval);
        }
    }

    /// <summary>Releases both motors immediately.</summary>
    public static void Stop()
    {
        _low = _high = 0f;
        _until = 0f;
        Gamepad pad = Gamepad.current;
        if (pad != null) pad.SetMotorSpeeds(0f, 0f);
    }

    internal static void Tick()
    {
        if (_until <= 0f) return;
        if (Time.unscaledTime >= _until || Time.timeScale <= 0f) Stop();
    }

    private static void EnsureRunner()
    {
        if (_runner != null) return;
        GameObject go = new GameObject("HapticsRunner") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<HapticsRunner>();
    }

    private sealed class HapticsRunner : MonoBehaviour
    {
        private void Update() => Tick();
        private void OnDisable() => Stop();
        private void OnApplicationFocus(bool focus) { if (!focus) Stop(); }
        private void OnApplicationQuit() => Stop();
    }
}
