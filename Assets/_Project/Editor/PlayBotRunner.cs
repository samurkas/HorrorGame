using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Starts the play bot in the editor: it plays from the main menu by the plan in Logs/Bot/plan.txt, with a save file of
/// its own. The scene that is open in the editor is left alone. Several plans in a row: one path per line in
/// Logs/Bot/queue.txt. Stopping Play mode by hand drops the rest of the queue.
/// </summary>
[InitializeOnLoad]
public static class PlayBotRunner
{
    private const string PlanPath = "Logs/Bot/plan.txt";
    private const string QueuePath = "Logs/Bot/queue.txt";
    private const string ActiveKey = "Zemheri_PlayBot_Active";
    private const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";

    static PlayBotRunner()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    [MenuItem("Zemheri/Debug/Play Bot")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PlayBot] Stop Play mode first.");
            return;
        }
        string plan = TakeFromQueue() ?? PlanPath;
        if (!File.Exists(plan))
        {
            Debug.LogWarning("[PlayBot] There is no plan at " + plan + ".");
            return;
        }
        File.WriteAllText(PlayBot.RequestFile, Path.GetFullPath(plan));
        SessionState.SetBool(ActiveKey, true);
        // Scripts may be edited while the bot plays; a compile in the middle of the run would end it.
        AssetDatabase.DisallowAutoRefresh();
        EditorApplication.LockReloadAssemblies();
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayMode(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(ActiveKey, false)) return;
        SessionState.SetBool(ActiveKey, false);
        EditorApplication.UnlockReloadAssemblies();
        AssetDatabase.AllowAutoRefresh();
        EditorSceneManager.playModeStartScene = null;
        // Only now: the game still writes its save while play mode shuts down.
        SaveSystem.UseTestFile(null);
        if (File.Exists(PlayBot.RequestFile)) File.Delete(PlayBot.RequestFile);
        string folder = File.Exists(PlayBot.LastRunFile) ? File.ReadAllText(PlayBot.LastRunFile) : "Logs/Bot";
        Debug.Log("[PlayBot] finished, see " + folder);

        if (!File.Exists(QueuePath)) return;
        string log = Path.Combine(folder, "log.txt");
        if (File.Exists(log) && File.ReadAllText(log).Contains("  done: "))
        {
            // Not delayCall: that one waits until somebody clicks on the editor.
            _nextRunAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += RunNext;
            return;
        }
        File.Delete(QueuePath);
        Debug.Log("[PlayBot] stopped by hand, the rest of the queue was dropped");
    }

    private static double _nextRunAt;

    private static void RunNext()
    {
        if (EditorApplication.timeSinceStartup < _nextRunAt) return;
        EditorApplication.update -= RunNext;
        Run();
    }

    private static string TakeFromQueue()
    {
        if (!File.Exists(QueuePath)) return null;
        List<string> plans = new List<string>(File.ReadAllLines(QueuePath));
        plans.RemoveAll(string.IsNullOrWhiteSpace);
        string next = plans.Count > 0 ? plans[0].Trim() : null;
        if (plans.Count > 1) File.WriteAllLines(QueuePath, plans.GetRange(1, plans.Count - 1));
        else File.Delete(QueuePath);
        return next;
    }
}
