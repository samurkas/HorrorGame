using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles the end of a run: black fade, a title card, then returns to the main menu on final
/// endings (resetProgress = true) or reloads the current night on death/retry endings.
/// </summary>
public class EndingController : MonoBehaviour
{
    [SerializeField] private HudMessages _hud;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private string _frozenTitle = "#end.frozen.title";
    [SerializeField, TextArea] private string _frozenBody = "#end.frozen.body";
    [SerializeField] private float _cardSeconds = 5.5f;

    private bool _running;

    private void OnEnable()
    {
        if (_cold != null) _cold.OnFrozen += OnFrozen;
        NightEvents.NightFailed += OnNightFailed;
    }

    private void OnDisable()
    {
        if (_cold != null) _cold.OnFrozen -= OnFrozen;
        NightEvents.NightFailed -= OnNightFailed;
    }

    private void OnFrozen()
    {
        SteamService.Unlock("ENDING_FROZEN");
        Trigger(_frozenTitle, _frozenBody);
    }

    private void OnNightFailed(string title, string body) => Trigger(title, body);

    public void Trigger(string title, string body, bool resetProgress = false)
    {
        if (_running) return;
        NightData night = NightEvents.CurrentNight;
        NightEvents.SetRunning(false);
        SaveSystem.RecordEnding(title);
        PlaytestLog.Write("ending", night != null ? night.NightNumber : 0, NightEvents.NightSeconds, title);
        _running = true;
        MusicPlayer.PlayEnding(title, resetProgress);
        Unwind(resetProgress);   // now, so that closing the game on the ending card cannot keep the failed attempt
        StartCoroutine(Run(title, body, resetProgress));
    }

    /// <summary>Immediately closes all interactive UI modals and exits any HideSpot before cutscenes/endings.</summary>
    public static void ForceCloseActiveModals()
    {
        if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
        NoteReaderUI note = FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        if (note != null) note.ForceClose();
        CaseJournalUI journal = FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include);
        if (journal != null) journal.ForceClose();
        CodeLockUI codeLock = FindAnyObjectByType<CodeLockUI>(FindObjectsInactive.Include);
        if (codeLock != null) codeLock.ForceClose();
        ClockDialUI clock = FindAnyObjectByType<ClockDialUI>(FindObjectsInactive.Include);
        if (clock != null) clock.ForceClose();
        PhotoBoardUI board = FindAnyObjectByType<PhotoBoardUI>(FindObjectsInactive.Include);
        if (board != null) board.ForceClose();
        InventoryWheelUI wheel = FindAnyObjectByType<InventoryWheelUI>(FindObjectsInactive.Include);
        if (wheel != null) wheel.Close();
    }

    private IEnumerator Run(string title, string body, bool resetProgress)
    {
        ForceCloseActiveModals();
        if (_input != null) _input.PushLock("ending");
        if (_director != null) _director.Stop();
        if (_hud != null)
        {
            _hud.ClearSubtitle();
            yield return _hud.FadeTo(1f, 1.6f);
            yield return _hud.ShowCard(title, body, _cardSeconds);
        }
        Unwind(resetProgress);       // again: something may have set a flag while the card was up
        if (resetProgress) SceneManager.LoadScene(SaveSystem.MenuScene);
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // A final ending clears the run; a death puts everything back to the start of the act.
    private static void Unwind(bool resetProgress)
    {
        if (resetProgress) SaveSystem.NewGame();
        else GameFlags.RestoreNightStart();
    }
}
