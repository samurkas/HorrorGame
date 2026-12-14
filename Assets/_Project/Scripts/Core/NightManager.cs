using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the night structure: picks the current night (saved in PlayerPrefs), broadcasts its settings
/// and lifecycle transitions through <see cref="NightEvents"/>, shows the title card, and when the clock
/// runs out ends the night and moves on to the next one (the same house, changed by the data).
/// </summary>
public class NightManager : MonoBehaviour
{
    public const string NightIndexKey = SaveSystem.NightIndexKey;

    [SerializeField] private List<NightData> _nights = new List<NightData>();
    [SerializeField] private HudMessages _hud;
    [SerializeField] private float _titleSeconds = 4f;

    private NightData _night;
    private float _clock;
    private bool _running;

    public NightData CurrentNight => _night;
    /// <summary>Seconds into the current night (for logging).</summary>
    public float NightSeconds => _clock;
    /// <summary>True once the intro card is over and the night clock runs.</summary>
    public bool IsRunning => _running;
    public float NightProgress => _night != null ? Mathf.Clamp01(_clock / _night.DurationSeconds) : 0f;

    private void Start()
    {
        int index = Mathf.Clamp(PlayerPrefs.GetInt(NightIndexKey, 0), 0, _nights.Count - 1);
        _night = _nights[index];
        // NightOnly objects may start inactive (Awake never runs on them), so find them directly.
        foreach (NightOnly n in FindObjectsByType<NightOnly>(FindObjectsInactive.Include)) n.Apply(_night.NightNumber);
        GameFlags.SnapshotNightStart();
        PlaytestLog.Write("night_start", _night.NightNumber, 0f);
        NightEvents.PublishNightLoaded(_night);
        StartCoroutine(Intro());
    }

    private void OnDestroy()
    {
        NightEvents.ClearState();
    }

    private IEnumerator Intro()
    {
        NightEvents.PublishGameplayEnabled(false);
        _hud.SetFade(1f);
        _hud.SetCard(_night.Title, _night.Subtitle);
        yield return new WaitForSeconds(_titleSeconds);
        _hud.SetCard(string.Empty, string.Empty);
        yield return _hud.FadeTo(0f, 2f);
        NightEvents.PublishGameplayEnabled(true);
        _clock = 0f;
        _running = true;
        NightEvents.PublishNightStarted(_night);
        if (!string.IsNullOrEmpty(_night.ObjectiveHint)) _hud.ShowSubtitle(_night.ObjectiveHint, 8f);
    }

    private void Update()
    {
        if (!_running) return;
        _clock += Time.deltaTime;
        float progress = NightProgress;
        float storm = Mathf.Lerp(_night.StormStart, _night.StormEnd, progress);
        NightEvents.PublishTick(_clock, progress, storm);
        if (_clock >= _night.DurationSeconds)
        {
            _running = false;
            NightEvents.SetRunning(false);
            if (MissingFlag())
            {
                PlaytestLog.Write("night_failed_missing_objective", _night.NightNumber, _clock);
                NightEvents.PublishNightFailed(_night.FailTitle, _night.FailBody);
            }
            else
            {
                StartCoroutine(CompleteNight());
            }
        }
    }

    private IEnumerator CompleteNight()
    {
        NightEvents.PublishNightCompleted(_night);
        NightEvents.PublishGameplayEnabled(false);
        yield return _hud.FadeTo(1f, 2.5f);

        int index = PlayerPrefs.GetInt(NightIndexKey, 0);
        bool last = index >= _nights.Count - 1;
        yield return _hud.ShowCard(Loc.T(_night.Title) + " - " + Loc.T("#ui.survived"), Loc.T(_night.CompletedText) + (last ? "\n\n" + Loc.T("#ui.end_of_content") : string.Empty), 6f);

        SteamService.Unlock("NIGHT_" + _night.NightNumber);
        PlaytestLog.Write("night_complete", _night.NightNumber, _clock);
        PlayerPrefs.SetInt(NightIndexKey, last ? 0 : index + 1);
        PlayerPrefs.Save();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private bool MissingFlag()
    {
        foreach (string f in _night.RequiredFlags)
            if (!GameFlags.Has(f)) return true;
        return false;
    }

    /// <summary>Editor / debug helper: back to the first night.</summary>
    public static void ResetProgress() => SaveSystem.NewGame();
}
