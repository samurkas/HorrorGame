using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the night structure: picks the current night (saved in PlayerPrefs), applies its settings
/// (storm, stove burn, cold), starts its scare events, shows the title card, and when the clock
/// runs out ends the night and moves on to the next one (the same house, changed by the data).
/// </summary>
public class NightManager : MonoBehaviour
{
    private const string NightIndexKey = "zemheri_night_index";

    [SerializeField] private List<NightData> _nights = new List<NightData>();
    [SerializeField] private ScareDirector _director;
    [SerializeField] private Stove _stove;
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private AmbientAudio _ambient;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private float _titleSeconds = 4f;

    private NightData _night;
    private float _clock;
    private bool _running;

    public NightData CurrentNight => _night;
    public float NightProgress => _night != null ? Mathf.Clamp01(_clock / _night.DurationSeconds) : 0f;

    private void Start()
    {
        int index = Mathf.Clamp(PlayerPrefs.GetInt(NightIndexKey, 0), 0, _nights.Count - 1);
        _night = _nights[index];
        _stove.BurnMultiplier = _night.StoveBurnMultiplier;
        _cold.ColdMultiplier = _night.ColdMultiplier;
        _ambient.Storm = _night.StormStart;
        StartCoroutine(Intro());
    }

    private IEnumerator Intro()
    {
        _input.GameplayEnabled = false;
        _hud.SetFade(1f);
        _hud.SetCard(_night.Title, _night.Subtitle);
        yield return new WaitForSeconds(_titleSeconds);
        _hud.SetCard(string.Empty, string.Empty);
        yield return _hud.FadeTo(0f, 2f);
        _input.GameplayEnabled = true;
        _director.Begin(_night);
        _clock = 0f;
        _running = true;
    }

    private void Update()
    {
        if (!_running) return;
        _clock += Time.deltaTime;
        _ambient.Storm = Mathf.Lerp(_night.StormStart, _night.StormEnd, NightProgress);
        if (_clock >= _night.DurationSeconds)
        {
            _running = false;
            StartCoroutine(CompleteNight());
        }
    }

    private IEnumerator CompleteNight()
    {
        _director.Stop();
        _input.GameplayEnabled = false;
        yield return _hud.FadeTo(1f, 2.5f);

        int index = PlayerPrefs.GetInt(NightIndexKey, 0);
        bool last = index >= _nights.Count - 1;
        yield return _hud.ShowCard(_night.Title + " - survived", _night.CompletedText + (last ? "\n\n(End of the current content. More nights are coming.)" : string.Empty), 6f);

        PlayerPrefs.SetInt(NightIndexKey, last ? 0 : index + 1);
        PlayerPrefs.Save();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>Editor / debug helper: back to the first night.</summary>
    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(NightIndexKey);
        PlayerPrefs.Save();
    }
}
