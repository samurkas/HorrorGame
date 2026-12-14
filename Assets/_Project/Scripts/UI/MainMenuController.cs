using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Main menu: Continue / New Game / Settings / Credits / Quit.</summary>
public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject _mainPanel;
    [SerializeField] private SettingsPanel _settings;
    [SerializeField] private GameObject _creditsPanel;
    [SerializeField] private Button _continue;
    [SerializeField] private TMP_Text _continueLabel;
    [SerializeField] private Button _newGame;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditsButton;
    [SerializeField] private Button _creditsBack;
    [SerializeField] private Button _quit;
    [SerializeField] private TMP_Text _confirmHint;

    private bool _confirmPending;

    private void Awake()
    {
        _continue.onClick.AddListener(() => LoadGame());
        _newGame.onClick.AddListener(OnNewGame);
        _settingsButton.onClick.AddListener(() => { _mainPanel.SetActive(false); _settings.gameObject.SetActive(true); });
        _creditsButton.onClick.AddListener(() => { _mainPanel.SetActive(false); _creditsPanel.SetActive(true); });
        _creditsBack.onClick.AddListener(() => ShowMain());
        _settings.Closed += ShowMain;
        _quit.onClick.AddListener(Quit);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        GameSettings.Apply();
        MainMenuAtmosphere.EnsureInScene();
        ShowMain();
    }

    private void OnDestroy() { if (_settings != null) _settings.Closed -= ShowMain; }

    private void ShowMain()
    {
        _settings.gameObject.SetActive(false);
        _creditsPanel.SetActive(false);
        _mainPanel.SetActive(true);
        _confirmPending = false;
        _confirmHint.text = string.Empty;
        bool save = SaveSystem.HasSave;
        _continue.gameObject.SetActive(save);
        if (save) _continueLabel.text = Loc.T("#menu.continue") + " - " + string.Format(Loc.T("#menu.night"), SaveSystem.NightNumber());

        // Give gamepad / keyboard navigation a starting point (nothing was selected before).
        UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(save ? _continue.gameObject : _newGame.gameObject);
    }

    private void OnNewGame()
    {
        if (SaveSystem.HasSave && !_confirmPending)
        {
            _confirmPending = true;
            _confirmHint.text = Loc.T("#menu.new_confirm");
            return;
        }
        SaveSystem.NewGame();
        LoadGame();
    }

    private void LoadGame() => SceneManager.LoadScene(SaveSystem.GameScene);

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
