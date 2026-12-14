using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc / Cancel pause menu. Opens only while the player has control (not during notes, fades or the
/// interrogation). Freezes time and audio while open.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private const string LockOwner = "pause_menu";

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
        _panel.SetActive(false);
        _resume.onClick.AddListener(Resume);
        _settingsButton.onClick.AddListener(() => { _buttons.SetActive(false); _settings.gameObject.SetActive(true); });
        _settings.Closed += () => _buttons.SetActive(true);
        _mainMenu.onClick.AddListener(ToMenu);
    }

    private void OnEnable() => _input.CancelPressed += OnCancel;
    private void OnDisable() => _input.CancelPressed -= OnCancel;

    private void OnCancel()
    {
        if (_paused) return;
        if (!_input.GameplayEnabled || (_interrogation != null && _interrogation.IsActive)) return;
        Pause();
    }

    private void OnPauseCancel()
    {
        if (!_paused || Time.frameCount == _pausedFrame) return;
        if (_settings.gameObject.activeSelf) _settings.Close();
        else Resume();
    }

    private void Pause()
    {
        _paused = true;
        _pausedFrame = Time.frameCount;
        _panel.SetActive(true);
        _buttons.SetActive(true);
        _settings.gameObject.SetActive(false);
        _input.PushLock(LockOwner, OnPauseCancel);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Resume()
    {
        _paused = false;
        _panel.SetActive(false);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (!Application.isMobilePlatform)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        _input.PopLock(LockOwner);
    }

    private void ToMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        _input.PopLock(LockOwner);
        SceneManager.LoadScene(SaveSystem.MenuScene);
    }
}
