using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Handles the end of a run: black fade, a title card, then the night restarts.
/// (Final endings from the story bible arrive in Phase 3; this covers the death endings so far.)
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
    }

    private void OnDisable()
    {
        if (_cold != null) _cold.OnFrozen -= OnFrozen;
    }

    private void OnFrozen() => Trigger(_frozenTitle, _frozenBody);

    public void Trigger(string title, string body, bool resetProgress = false)
    {
        if (_running) return;
        NightManager nm = FindAnyObjectByType<NightManager>();
        PlaytestLog.Write("ending", nm != null && nm.CurrentNight != null ? nm.CurrentNight.NightNumber : 0, nm != null ? nm.NightSeconds : 0f, title);
        _running = true;
        StartCoroutine(Run(title, body, resetProgress));
    }

    private IEnumerator Run(string title, string body, bool resetProgress)
    {
        _input.GameplayEnabled = false;
        if (_director != null) _director.Stop();
        yield return _hud.FadeTo(1f, 1.6f);
        yield return _hud.ShowCard(title, body, _cardSeconds);
        if (resetProgress) NightManager.ResetProgress();
        else GameFlags.RestoreNightStart();   // retrying the night: undo what this attempt changed
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
