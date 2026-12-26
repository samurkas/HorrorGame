using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc / Cancel pause menu. Cancel opens it only while the player has control (not during notes, fades or the
/// interrogation); losing focus opens it on top of those as well. Freezes time and audio while open.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public const string LockOwner = "pause_menu";

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private InterrogationSystem _interrogation;
    [SerializeField] private GameObject _panel;
    [SerializeField] private GameObject _buttons;
    [SerializeField] private SettingsPanel _settings;
    [SerializeField] private Button _resume;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _mainMenu;

    private bool _paused;
    private int _pausedFrame;

    private void Awake()
    {
        if (_panel != null) _panel.SetActive(false);
        if (_resume != null) _resume.onClick.AddListener(Resume);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(() => { if (_buttons != null) _buttons.SetActive(false); if (_settings != null) _settings.gameObject.SetActive(true); });
        if (_settings != null) _settings.Closed += OnSettingsClosed;
        if (_mainMenu != null) _mainMenu.onClick.AddListener(ToMenu);
    }

    private void OnEnable() { if (_input != null) _input.CancelPressed += OnCancel; }

    private void OnDisable()
    {
        if (_input != null) _input.CancelPressed -= OnCancel;
        if (_paused)
        {
            _paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (_input != null) _input.PopLock(LockOwner);
        }
    }

    private void OnDestroy()
    {
        if (_settings != null) _settings.Closed -= OnSettingsClosed;
        if (_paused)
        {
            _paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    private void OnSettingsClosed()
    {
        if (_buttons != null) _buttons.SetActive(true);
        if (EventSystem.current != null && _resume != null)
            EventSystem.current.SetSelectedGameObject(_resume.gameObject);
    }

    /// <summary>For the test bot: whoever works at the computer meanwhile takes the focus away from it.</summary>
    public static bool StayWithoutFocus { get; set; }

    // Player Settings keep "Run In Background" on, so without this an Alt-Tab (or a phone call on
    // Android) leaves the night running: the stove burns down, cold and hunts carry on unattended.
    // Skipped in the Editor, where clicking the Inspector or Console would pause every Play session.
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && !Application.isEditor && !StayWithoutFocus) PauseOnFocusLoss();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && !Application.isEditor) PauseOnFocusLoss();
    }

    // Unlike Cancel, this also freezes states that hold a lock of their own (hiding, a note, a code lock,
    // the timed questions). Resume pops only the pause lock, so they carry on where they were.
    private void PauseOnFocusLoss()
    {
        if (_paused || _input == null || !isActiveAndEnabled) return;
        if (_input.HasLock("intro_cinematic") || _input.HasLock("ending")) return;
        if (!NightEvents.IsRunning && !_input.HasLock("interrogation")) return;
        Pause();
    }

    private void OnCancel()
    {
        if (_paused || _input == null) return;
        if (!_input.GameplayEnabled || (_interrogation != null && _interrogation.IsActive)) return;
        Pause();
    }

    private void OnPauseCancel()
    {
        if (!_paused || Time.frameCount == _pausedFrame) return;
        if (_settings != null && _settings.gameObject.activeSelf) _settings.Close();
        else Resume();
    }

    private void Pause()
    {
        _paused = true;
        _pausedFrame = Time.frameCount;
        transform.SetAsLastSibling();   // overlays built at runtime may sit above this menu
        if (_panel != null) _panel.SetActive(true);
        if (_buttons != null) _buttons.SetActive(true);
        if (_settings != null) _settings.gameObject.SetActive(false);
        if (_input != null) _input.PushLock(LockOwner, OnPauseCancel);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (EventSystem.current != null && _resume != null)
            EventSystem.current.SetSelectedGameObject(_resume.gameObject);
    }

    private void Resume()
    {
        _paused = false;
        if (_panel != null) _panel.SetActive(false);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PopLock(LockOwner);
        if (!Application.isMobilePlatform && (_input == null || _input.GameplayEnabled))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void ToMenu()
    {
        _paused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (_input != null) _input.PopLock(LockOwner);
        SceneManager.LoadScene(SaveSystem.MenuScene);
    }
}
