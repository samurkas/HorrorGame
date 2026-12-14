using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>
/// Asynchronous playtest telemetry logger writing CSV lines to
/// <c>Application.persistentDataPath/playtest_log.csv</c> on a background worker so file I/O never
/// causes frame hitches on PC or Android storage. Enabled by default in development/editor builds and
/// optionally toggleable in release builds via <see cref="Enabled"/>.
/// </summary>
[NoAutoStaticsCleanup]
public static class PlaytestLog
{
    private const string FileName = "playtest_log.csv";
    private const string TelemetryPrefKey = "zemheri_playtest_log";

    private static readonly ConcurrentQueue<string> Queue = new ConcurrentQueue<string>();
    private static int _draining;
    private static string _cachedPath;
    private static bool _initialized;

    /// <summary>Enabled automatically in Editor/Development builds; optional in Release builds.</summary>
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(TelemetryPrefKey, Debug.isDebugBuild ? 1 : 0) == 1;
        set => PlayerPrefs.SetInt(TelemetryPrefKey, value ? 1 : 0);
    }

    public static string FilePath
    {
        get
        {
            if (string.IsNullOrEmpty(_cachedPath))
                _cachedPath = Path.Combine(Application.persistentDataPath, FileName);
            return _cachedPath;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        _cachedPath = null;
        _initialized = false;
        while (Queue.TryDequeue(out _)) { }
        Interlocked.Exchange(ref _draining, 0);
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        _cachedPath = Path.Combine(Application.persistentDataPath, FileName);
        Application.quitting -= FlushSync;
        Application.quitting += FlushSync;
    }

    public static void Write(string eventName, int night, float nightSeconds, string detail = "")
    {
        EnsureInitialized();
        if (!Enabled) return;

        string line = string.Join(",",
            DateTime.UtcNow.ToString("o"),
            night,
            nightSeconds.ToString("F0"),
            eventName,
            "\"" + (detail ?? string.Empty).Replace("\"", "'") + "\"");

        Queue.Enqueue(line);
        ScheduleDrain();
    }

    private static void ScheduleDrain()
    {
        if (Interlocked.CompareExchange(ref _draining, 1, 0) != 0) return;
        string targetPath = FilePath;
        Task.Run(() => DrainQueue(targetPath));
    }

    private static void DrainQueue(string targetPath)
    {
        try
        {
            StringBuilder batch = new StringBuilder();
            while (Queue.TryDequeue(out string line))
                batch.Append(line).Append('\n');

            if (batch.Length > 0)
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (!File.Exists(targetPath))
                    File.WriteAllText(targetPath, "utc,night,night_seconds,event,detail\n");
                File.AppendAllText(targetPath, batch.ToString());
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlaytestLog] " + e.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _draining, 0);
            if (!Queue.IsEmpty) ScheduleDrain();
        }
    }

    /// <summary>Flushes any queued log lines synchronously on application quit.</summary>
    public static void FlushSync()
    {
        if (Queue.IsEmpty || string.IsNullOrEmpty(_cachedPath)) return;
        DrainQueue(_cachedPath);
    }
}
