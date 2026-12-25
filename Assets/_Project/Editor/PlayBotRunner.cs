using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Starts the play bot in the editor: it plays from the main menu by the plan in Logs/Bot/plan.txt, with a save file of
/// its own. The scene that is open in the editor is left alone.
/// </summary>
[InitializeOnLoad]
public static class PlayBotRunner
{
    private const string PlanPath = "Logs/Bot/plan.txt";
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
        if (!File.Exists(PlanPath))
        {
            Debug.LogWarning("[PlayBot] There is no plan at " + PlanPath + ".");
            return;
        }
        File.WriteAllText(PlayBot.RequestFile, Path.GetFullPath(PlanPath));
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
        Debug.Log("[PlayBot] finished, see " + (File.Exists(PlayBot.LastRunFile) ? File.ReadAllText(PlayBot.LastRunFile) : "Logs/Bot"));
    }
}
