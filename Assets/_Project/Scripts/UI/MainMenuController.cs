using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Main menu: Continue / New Game / Settings / Credits / Quit, its fade in and the fade into a game.</summary>
public class MainMenuController : MonoBehaviour
{
    private const float OverlayDim = 0.9f;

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

    [Header("Presentation (set by Phase4Builder)")]
    [SerializeField] private CanvasGroup _titleGroup;
    [SerializeField] private CanvasGroup _menuGroup;
    [SerializeField] private CanvasGroup[] _itemGroups;
    [SerializeField] private Image _blackout;
    [SerializeField] private MenuDiorama _diorama;

    [Header("Timing (seconds)")]
    [SerializeField] private float _pictureFade = 2f;
    [SerializeField] private float _titleFade = 0.8f;
    [SerializeField] private float _itemFade = 0.4f;
    [SerializeField] private float _itemStagger = 0.14f;
    [SerializeField] private float _leaveFade = 1.2f;

    private ArchiveGalleryUI _archive;
    private bool _confirmPending;
    private Coroutine _intro;
    private bool _introRunning;
    private bool _skipIntro;
    private bool _leaving;
    private ScrollRect _creditsScroll;

    private void Awake()
    {
        if (_creditsPanel != null) _creditsScroll = _creditsPanel.GetComponentInChildren<ScrollRect>(true);
        _archive = GetComponent<ArchiveGalleryUI>();
        if (_archive == null) _archive = gameObject.AddComponent<ArchiveGalleryUI>();
        if (_continue != null) _continue.onClick.AddListener(OnContinue);
        if (_newGame != null) _newGame.onClick.AddListener(OnNewGame);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(() => { if (_mainPanel != null) _mainPanel.SetActive(false); if (_settings != null) _settings.gameObject.SetActive(true); });
        if (_archiveButton != null) _archiveButton.onClick.AddListener(OpenArchive);
        if (_creditsButton != null) _creditsButton.onClick.AddListener(() => { if (_mainPanel != null) _mainPanel.SetActive(false); if (_creditsPanel != null) _creditsPanel.SetActive(true); if (_creditsScroll != null) _creditsScroll.verticalNormalizedPosition = 1f; if (EventSystem.current != null && _creditsBack != null) EventSystem.current.SetSelectedGameObject(_creditsBack.gameObject); });
        if (_creditsBack != null) _creditsBack.onClick.AddListener(() => ShowMain());
        if (_settings != null) _settings.Closed += ShowMain;
        if (_archive != null) _archive.Closed += ShowMain;
        if (_quit != null) _quit.onClick.AddListener(Quit);
    }

    private void OnEnable() => LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (_mainPanel != null && _mainPanel.activeSelf) LabelContinue();
    }

    // After an ending there is no run to continue, but its last act can be played again for another ending.
    private static bool CanContinue => SaveSystem.HasSave || SaveSystem.CanReturnToLastAct;

    private void LabelContinue()
    {
        if (_continueLabel == null || !CanContinue) return;
        _continueLabel.text = SaveSystem.HasSave
            ? Loc.T("#menu.continue") + " — " + string.Format(Loc.T("#menu.act"), SaveSystem.NightNumber())
            : Loc.T("#menu.last_act");
    }

    private void Update()
    {
        if (_leaving) return;
        if (_introRunning && SkipPressed()) _skipIntro = true;
        if (_creditsPanel != null && _creditsPanel.activeSelf) NoteReaderUI.ScrollWithPad(_creditsScroll);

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
        MusicPlayer.PlayMenu();
        ShowMain();
        // While the one-time notice is up the menu buttons are hidden, then restored.
        FirstRunNotice.ShowIfNeeded(() => { if (_mainPanel != null) _mainPanel.SetActive(false); }, ShowMain);
        _intro = StartCoroutine(Intro());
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
        if (_continue != null) _continue.gameObject.SetActive(CanContinue);
        LabelContinue();

        SelectFirstItem();
    }

    // Give gamepad / keyboard navigation a starting point (nothing was selected before).
    private void SelectFirstItem()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;
        GameObject target = CanContinue && _continue != null ? _continue.gameObject : (_newGame != null ? _newGame.gameObject : null);
        es.SetSelectedGameObject(target);
    }

    private void OpenArchive()
    {
        if (_mainPanel != null) _mainPanel.SetActive(false);
        _archive.Open();

        // The archive builds its own dim layer; let the picture show through it like the other screens.
        if (_mainPanel == null) return;
        Transform panel = _mainPanel.transform.parent.Find("ArchivePanel");
        if (panel == null || !panel.TryGetComponent(out Image dim)) return;
        Color c = dim.color;
        c.a = OverlayDim;
        dim.color = c;
    }

    // ---------- Fade in ----------

    // Black, then the picture, the title and the items one after another. Any key or click jumps to the end.
    private IEnumerator Intro()
    {
        _introRunning = true;
        SetMenuInput(false);
        ApplyIntro(0f);
        yield return null;   // the loading hitch is not part of the fade

        int items = _itemGroups != null ? _itemGroups.Length : 0;
        float total = _pictureFade + _titleFade + _itemStagger * Mathf.Max(0, items - 1) + _itemFade;
        for (float t = 0f; t < total && !_skipIntro; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            ApplyIntro(t);
            yield return null;
        }
        ApplyIntro(total);

        yield return null;   // the key or click that skipped must not press a button as well
        SetMenuInput(true);
        _introRunning = false;
        if (_mainPanel != null && _mainPanel.activeSelf && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            SelectFirstItem();
    }

    private void ApplyIntro(float t)
    {
        SetBlackout(1f - Mathf.SmoothStep(0f, 1f, t / _pictureFade));
        float start = _pictureFade;
        if (_titleGroup != null) _titleGroup.alpha = Mathf.Clamp01((t - start) / _titleFade);
        start += _titleFade;
        if (_itemGroups == null) return;
        for (int i = 0; i < _itemGroups.Length; i++)
        {
            CanvasGroup item = _itemGroups[i];
            if (item == null) continue;
            item.alpha = Mathf.Clamp01((t - start) / _itemFade);
            if (item.gameObject.activeSelf) start += _itemStagger;   // a hidden Continue takes no turn
        }
    }

    private static bool SkipPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;
        Touchscreen touch = Touchscreen.current;
        return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame
                || pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
            || (touch != null && touch.primaryTouch.press.wasPressedThisFrame);
    }

    private void SetMenuInput(bool on)
    {
        if (_menuGroup == null) return;
        _menuGroup.interactable = on;
        _menuGroup.blocksRaycasts = on;
    }

    private void SetBlackout(float alpha)
    {
        if (_blackout == null) return;
        _blackout.color = new Color(0f, 0f, 0f, alpha);
        _blackout.enabled = alpha > 0f;
    }

    // ---------- Into the game ----------

    private void OnContinue()
    {
        if (_leaving) return;
        SaveSystem.ReturnToLastAct();   // does nothing while there is a run to continue
        LoadGame();
    }

    private void OnNewGame()
    {
        if (_leaving) return;
        if (SaveSystem.HasSave && !_confirmPending)
        {
            _confirmPending = true;
            _confirmHint.text = Loc.T("#menu.new_confirm");
            return;
        }
        SaveSystem.NewGame();
        LoadGame();
    }

    private void LoadGame()
    {
        if (_leaving) return;
        _leaving = true;
        PlayerInputReader.StartedWith(Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
        // A game can be started by script while the menu is still fading in; the two fades must not fight.
        if (_introRunning && _intro != null) StopCoroutine(_intro);
        _introRunning = false;
        StartCoroutine(LeaveAndLoad());
    }

    // The candle goes out, the screen goes black, then the house loads.
    private IEnumerator LeaveAndLoad()
    {
        SetMenuInput(false);
        if (_blackout != null)
        {
            _blackout.transform.SetAsLastSibling();
            _blackout.raycastTarget = true;
        }
        if (_diorama != null) _diorama.Extinguish(_leaveFade * 0.75f);
        MusicPlayer.FadeOut(_leaveFade);
        for (float t = 0f; t < _leaveFade; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            SetBlackout(Mathf.SmoothStep(0f, 1f, t / _leaveFade));
            yield return null;
        }
        SetBlackout(1f);
        yield return null;
        // In the background: on a slow disk the window would otherwise stand still long enough for Windows to call it
        // "not responding", and the wind would stutter. The screen is black, so the load may take most of every frame;
        // by default it gets 4 ms, and the wait is many times longer.
        ThreadPriority usual = Application.backgroundLoadingPriority;
        Application.backgroundLoadingPriority = ThreadPriority.High;
        AsyncOperation load = SceneManager.LoadSceneAsync(SaveSystem.GameScene);
        if (load != null) load.completed += _ => Application.backgroundLoadingPriority = usual;   // this object is gone by then
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
