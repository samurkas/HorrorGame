using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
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
    [SerializeField] private Button _archiveButton;
    [SerializeField] private Button _creditsButton;
    [SerializeField] private Button _creditsBack;
    [SerializeField] private Button _quit;
    [SerializeField] private TMP_Text _confirmHint;

    private ArchiveGalleryUI _archive;
    private bool _confirmPending;

    private void Awake()
    {
        _archive = GetComponent<ArchiveGalleryUI>();
        if (_archive == null) _archive = gameObject.AddComponent<ArchiveGalleryUI>();
        if (_continue != null) _continue.onClick.AddListener(() => LoadGame());
        if (_newGame != null) _newGame.onClick.AddListener(OnNewGame);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(() => { if (_mainPanel != null) _mainPanel.SetActive(false); if (_settings != null) _settings.gameObject.SetActive(true); });
        if (_archiveButton != null) _archiveButton.onClick.AddListener(() => { if (_mainPanel != null) _mainPanel.SetActive(false); _archive.Open(); });
        if (_creditsButton != null) _creditsButton.onClick.AddListener(() => { if (_mainPanel != null) _mainPanel.SetActive(false); if (_creditsPanel != null) _creditsPanel.SetActive(true); if (EventSystem.current != null && _creditsBack != null) EventSystem.current.SetSelectedGameObject(_creditsBack.gameObject); });
        if (_creditsBack != null) _creditsBack.onClick.AddListener(() => ShowMain());
        if (_settings != null) _settings.Closed += ShowMain;
        if (_archive != null) _archive.Closed += ShowMain;
        if (_quit != null) _quit.onClick.AddListener(Quit);
    }

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (_mainPanel != null && _mainPanel.activeSelf && SaveSystem.HasSave && _continueLabel != null)
            _continueLabel.text = Loc.T("#menu.continue") + " — " + string.Format(Loc.T("#menu.act"), SaveSystem.NightNumber());
    }

    private void Update()
    {
        bool cancel = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (!cancel) return;
        if (_settings != null && _settings.gameObject.activeSelf) _settings.Close();
        else if (_archive != null && _archive.IsOpen) _archive.Close();
        else if (_creditsPanel != null && _creditsPanel.activeSelf) ShowMain();
    }

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        GameSettings.Apply();
        MainMenuAtmosphere.EnsureInScene();
        ShowMain();
        // While the one-time notice is up the menu buttons are hidden, then restored.
        FirstRunNotice.ShowIfNeeded(() => { if (_mainPanel != null) _mainPanel.SetActive(false); }, ShowMain);
    }

    private void OnDestroy()
    {
        if (_settings != null) _settings.Closed -= ShowMain;
        if (_archive != null) _archive.Closed -= ShowMain;
    }

    private void ShowMain()
    {
        if (_settings != null) _settings.gameObject.SetActive(false);
        if (_creditsPanel != null) _creditsPanel.SetActive(false);
        if (_archive != null && _archive.IsOpen) _archive.HideSilent();
        if (_mainPanel != null) _mainPanel.SetActive(true);
        _confirmPending = false;
        if (_confirmHint != null) _confirmHint.text = string.Empty;
        bool save = SaveSystem.HasSave;
        if (_continue != null) _continue.gameObject.SetActive(save);
        if (save && _continueLabel != null) _continueLabel.text = Loc.T("#menu.continue") + " — " + string.Format(Loc.T("#menu.act"), SaveSystem.NightNumber());

        // Give gamepad / keyboard navigation a starting point (nothing was selected before).
        EventSystem es = EventSystem.current;
        if (es != null)
        {
            GameObject target = save && _continue != null ? _continue.gameObject : (_newGame != null ? _newGame.gameObject : null);
            es.SetSelectedGameObject(target);
        }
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
