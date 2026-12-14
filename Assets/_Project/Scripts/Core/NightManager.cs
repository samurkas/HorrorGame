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
    [SerializeField] private IntroCinematicPlayer _introCinematic;
    [SerializeField] private float _titleSeconds = 4f;

    private NightData _night;
    private float _clock;
    private bool _running;
    private bool _overtime;
    private float _overtimeSeconds;
    private bool _dawnHintShown;
    private bool _nightHasDoorEvent;

    public NightData CurrentNight => _night;
    /// <summary>Seconds into the current night (for logging).</summary>
    public float NightSeconds => _clock;
    /// <summary>True once the intro card is over and the night clock runs.</summary>
    public bool IsRunning => _running;
    public float NightProgress => _night != null ? Mathf.Clamp01(_clock / _night.DurationSeconds) : 0f;

    private void OnEnable()
    {
        NightEvents.DawnRequested += OnDawnRequested;
    }

    private void OnDisable()
    {
        NightEvents.DawnRequested -= OnDawnRequested;
    }

    private void Start()
    {
        GameSettings.Apply();
        SaveSystem.RegisterNightNumbers(_nights);
        int index = Mathf.Clamp(SaveSystem.NightIndex, 0, _nights.Count - 1);
        _night = _nights[index];
        _nightHasDoorEvent = HasDoorVoiceEvent(_night);
        // NightOnly objects may start inactive (Awake never runs on them), so find them directly.
        foreach (NightOnly n in FindObjectsByType<NightOnly>(FindObjectsInactive.Include)) n.Apply(_night.NightNumber);
        GameFlags.SnapshotNightStart();
        PlaytestLog.Write("night_start", _night.NightNumber, 0f);
        SteamService.SetRichPresence(Loc.T(_night.Title) + " - " + Loc.T(_night.Subtitle));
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

        bool playedIntro = false;
        if (_introCinematic != null && _introCinematic.ShouldPlay())
        {
            playedIntro = true;
            yield return StartCoroutine(_introCinematic.Play());
        }

        _hud.SetCard(_night.Title, _night.Subtitle);
        yield return new WaitForSeconds(playedIntro ? Mathf.Min(2.4f, _titleSeconds) : _titleSeconds);
        _hud.SetCard(string.Empty, string.Empty);
        yield return _hud.FadeTo(0f, 2f);
        NightEvents.PublishGameplayEnabled(true);
        _clock = 0f;
        _overtime = false;
        _overtimeSeconds = 0f;
        _dawnHintShown = false;
        _running = true;
        NightEvents.PublishNightStarted(_night);
        if (!string.IsNullOrEmpty(_night.ObjectiveHint)) _hud.ShowSubtitle(_night.ObjectiveHint, 8f);
    }

    private void Update()
    {
        if (!_running || !NightEvents.IsRunning) return;
        _clock += Time.deltaTime;
        float progress = NightProgress;
        float storm = _overtime ? 1f : Mathf.Lerp(_night.StormStart, _night.StormEnd, progress);
        NightEvents.PublishTick(_clock, progress, storm);

        bool readyForDawn = CanEndNightEarly();
        if (readyForDawn != NightEvents.IsReadyForDawn)
        {
            NightEvents.SetReadyForDawn(readyForDawn);
            if (readyForDawn && !_dawnHintShown && _hud != null)
            {
                _dawnHintShown = true;
                _hud.ShowSubtitle("#ui.dawn_ready", 7f);
            }
        }

        if (_clock >= _night.DurationSeconds)
        {
            if (!MissingFlag())
            {
                BeginNightCompletion();
                return;
            }

            // Escalate storm and cold instead of cutting off the player mid-task.
            if (!_overtime)
            {
                _overtime = true;
                _overtimeSeconds = 0f;
                PlaytestLog.Write("night_overtime", _night.NightNumber, _clock);
                if (_hud != null) _hud.ShowSubtitle("#sys.overtime_storm", 7f, true);
            }

            _overtimeSeconds += Time.deltaTime;
            float escalation = Mathf.Lerp(1f, 2.2f, Mathf.Clamp01(_overtimeSeconds / 90f));
            NightEvents.PublishOvertime(escalation);

            if (_overtimeSeconds >= _night.OvertimeMaxSeconds)
            {
                _running = false;
                NightEvents.SetRunning(false);
                NightEvents.SetReadyForDawn(false);
                PlaytestLog.Write("night_failed_missing_objective", _night.NightNumber, _clock);
                NightEvents.PublishNightFailed(_night.FailTitle, _night.FailBody);
            }
        }
    }

    private void OnDawnRequested()
    {
        if (!_running || !CanEndNightEarly()) return;
        PlaytestLog.Write("night_early_dawn", _night.NightNumber, _clock);
        BeginNightCompletion();
    }

    private void BeginNightCompletion()
    {
        _running = false;
        NightEvents.SetRunning(false);
        NightEvents.SetReadyForDawn(false);
        StartCoroutine(CompleteNight());
    }

    private bool CanEndNightEarly()
    {
        if (_night == null || !_night.AllowEarlyDawn || _night.NightNumber >= 12) return false;
        if (MissingFlag()) return false;
        if (NightEvents.DoorEncounterActive) return false;
        if (_clock < _night.MinEarlyDawnSeconds) return false;
        // On nights with a scripted door encounter, wait for it to finish (or late night fallback).
        if (_nightHasDoorEvent && !NightEvents.DoorEncounterResolved && _clock < _night.DurationSeconds * 0.72f) return false;
        return true;
    }

    private static bool HasDoorVoiceEvent(NightData night)
    {
        if (night == null || night.Events == null) return false;
        for (int i = 0; i < night.Events.Count; i++)
        {
            ScareEventData ev = night.Events[i];
            if (ev == null || ev.Actions == null) continue;
            for (int j = 0; j < ev.Actions.Count; j++)
                if (ev.Actions[j].Type == ScareActionType.StartDoorVoice) return true;
        }
        return false;
    }

    private IEnumerator CompleteNight()
    {
        NightEvents.PublishNightCompleted(_night);
        NightEvents.PublishGameplayEnabled(false);
        yield return _hud.FadeTo(1f, 2.5f);

        int index = SaveSystem.NightIndex;
        bool last = index >= _nights.Count - 1;
        yield return _hud.ShowCard(Loc.T(_night.Title) + " - " + Loc.T("#ui.survived"), Loc.T(_night.CompletedText) + (last ? "\n\n" + Loc.T("#ui.end_of_content") : string.Empty), 6f);

        SteamService.Unlock("NIGHT_" + _night.NightNumber);
        PlaytestLog.Write("night_complete", _night.NightNumber, _clock);
        SaveSystem.SetNightIndex(last ? 0 : index + 1);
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
