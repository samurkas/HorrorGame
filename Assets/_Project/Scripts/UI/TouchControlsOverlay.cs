using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Mobile / Android touch control infrastructure feeding <see cref="PlayerInputReader"/>:
/// - Left virtual thumbstick (move + outer-ring sprint)
/// - Right-half swipe-to-look pad
/// - Contextual Interact button (visible when a target prompt is active)
/// - Contextual Answer Door button (visible only during door encounters)
/// - Press-and-hold Mirror button (visible once the player owns the hand mirror)
/// - Flashlight, Crouch (toggle), Journal, and Pause buttons inside a SafeArea container.
/// Dormant on desktop unless <see cref="_forceEnableOnDesktop"/> is toggled for testing.
/// </summary>
public class TouchControlsOverlay : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private bool _forceEnableOnDesktop;
    [SerializeField] private float _lookDegreesPerPixel = 0.22f;

    private GameObject _root;
    private GameObject _interactButtonGo;
    private TMP_Text _interactLabel;
    private GameObject _answerButtonGo;
    private GameObject _mirrorButtonGo;
    private TMP_Text _crouchLabel;
    private bool _crouchToggled;
    private bool _hasPrompt;
    private GameObject _replayButtonGo;
    private InterrogationSystem _interrogation;
    private TMP_FontAsset _font;   // the HUD's own: TextMeshPro's default has no Turkish letters
    private readonly Dictionary<TMP_Text, string> _labels = new Dictionary<TMP_Text, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BootstrapOnMobile();
    }

    private static void BootstrapOnMobile()
    {
        if (!Application.isMobilePlatform) return;
        PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
        if (input == null || FindAnyObjectByType<TouchControlsOverlay>() != null) return;
        TouchControlsOverlay overlay = input.gameObject.AddComponent<TouchControlsOverlay>();
        overlay._input = input;
        overlay._interactor = input.GetComponent<PlayerInteractor>();
    }

    private void Start()
    {
        if (!Application.isMobilePlatform && !_forceEnableOnDesktop)
        {
            enabled = false;
            return;
        }
        if (_input == null) _input = GetComponent<PlayerInputReader>();
        if (_interactor == null) _interactor = GetComponent<PlayerInteractor>();
        if (_input == null) return;

        BuildTouchCanvas();
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (_interactor != null) _interactor.PromptChanged += OnPromptChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        foreach (KeyValuePair<TMP_Text, string> pair in _labels)
            if (pair.Key != null) pair.Key.text = Loc.T(pair.Value);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (_replayButtonGo != null) Destroy(_replayButtonGo);
        if (_interactor != null) _interactor.PromptChanged -= OnPromptChanged;
        if (_root != null) Destroy(_root);
    }

    private void OnPromptChanged(string prompt)
    {
        _hasPrompt = !string.IsNullOrEmpty(prompt);
        if (_interactLabel != null)
            _interactLabel.text = _hasPrompt ? Loc.T(prompt) : Loc.T("#touch.interact");
    }

    private void Update()
    {
        if (_root == null || _input == null) return;
        // Replay lives outside _root, which is hidden while the interrogation locks gameplay.
        bool quizOpen = _interrogation != null && _interrogation.IsActive;
        if (_replayButtonGo != null && _replayButtonGo.activeSelf != quizOpen) _replayButtonGo.SetActive(quizOpen);

        bool gameplay = _input.GameplayEnabled;
        if (_root.activeSelf != gameplay) _root.SetActive(gameplay);
        if (!gameplay) return;

        if (_interactButtonGo != null && _interactButtonGo.activeSelf != _hasPrompt)
            _interactButtonGo.SetActive(_hasPrompt);

        bool doorActive = NightEvents.DoorEncounterActive;
        if (_answerButtonGo != null && _answerButtonGo.activeSelf != doorActive)
            _answerButtonGo.SetActive(doorActive);

        bool mirrorOwned = HandMirror.Owned;
        if (_mirrorButtonGo != null && _mirrorButtonGo.activeSelf != mirrorOwned)
            _mirrorButtonGo.SetActive(mirrorOwned);
    }

    private void BuildTouchCanvas()
    {
        Canvas canvas = null;
        GameObject hud = GameObject.Find("HUD");
        if (hud != null) canvas = hud.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;
        TMP_Text sample = canvas.GetComponentInChildren<TMP_Text>(true);
        if (sample != null) _font = sample.font;

        _root = new GameObject("TouchControlsOverlay", typeof(RectTransform), typeof(SafeAreaFitter));
        _root.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) _root.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex()));
        RectTransform rrt = _root.GetComponent<RectTransform>();
        rrt.anchorMin = Vector2.zero;
        rrt.anchorMax = Vector2.one;
        rrt.offsetMin = Vector2.zero;
        rrt.offsetMax = Vector2.zero;

        // Right-half drag look surface (placed behind buttons)
        GameObject lookGo = new GameObject("TouchLookPad", typeof(RectTransform), typeof(Image));
        lookGo.transform.SetParent(_root.transform, false);
        RectTransform lrt = lookGo.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0.45f, 0f);
        lrt.anchorMax = new Vector2(1f, 1f);
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;
        lookGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        TouchLookPad lookPad = lookGo.AddComponent<TouchLookPad>();
        lookPad.Init(_input, _lookDegreesPerPixel);

        // Left-bottom virtual stick
        GameObject stickBg = new GameObject("TouchMoveStick", typeof(RectTransform), typeof(Image));
        stickBg.transform.SetParent(_root.transform, false);
        RectTransform srt = stickBg.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(0f, 0f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = new Vector2(145f, 195f);
        srt.sizeDelta = new Vector2(180f, 180f);
        stickBg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);

        GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(stickBg.transform, false);
        RectTransform hrt = handle.GetComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(74f, 74f);
        handle.GetComponent<Image>().color = new Color(0.9f, 0.85f, 0.72f, 0.45f);
        TouchStick stick = stickBg.AddComponent<TouchStick>();
        stick.Init(_input, hrt, 75f);

        // Action buttons (bottom-right & top-right, clear of SubtitleBg, HealthBar, InventoryHudStrip, PhonePanel)
        _interactButtonGo = CreateTouchButton(_root.transform, "BtnInteract", "#touch.interact", new Vector2(1f, 0f), new Vector2(-140f, 240f), new Vector2(190f, 72f),
            () => _input.TriggerTouchInteract(), out _interactLabel);
        _interactButtonGo.SetActive(false);

        _answerButtonGo = CreateTouchButton(_root.transform, "BtnAnswer", "#touch.answer", new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(220f, 64f),
            () => _input.TriggerTouchAnswer(), out _);
        _answerButtonGo.SetActive(false);

        // Press and hold, above the Use button; the same thumb can keep turning while it holds.
        _mirrorButtonGo = CreateTouchButton(_root.transform, "BtnMirror", "#touch.mirror", new Vector2(1f, 0f), new Vector2(-140f, 345f), new Vector2(160f, 92f),
            () => { }, out _);
        _mirrorButtonGo.AddComponent<TouchMirrorHold>().Init(_input, _lookDegreesPerPixel);
        _mirrorButtonGo.SetActive(false);

        CreateTouchButton(_root.transform, "BtnFlashlight", "#touch.flashlight", new Vector2(1f, 0f), new Vector2(-100f, 130f), new Vector2(124f, 60f),
            () => _input.TriggerTouchFlashlight(), out _);

        CreateTouchButton(_root.transform, "BtnCrouch", "#touch.crouch", new Vector2(1f, 0f), new Vector2(-240f, 130f), new Vector2(124f, 60f),
            ToggleCrouch, out _crouchLabel);

        CreateTouchButton(_root.transform, "BtnJournal", "#touch.journal", new Vector2(1f, 1f), new Vector2(-190f, -55f), new Vector2(115f, 52f),
            () => _input.TriggerTouchJournal(), out _);

        CreateTouchButton(_root.transform, "BtnInventory", "#touch.inventory", new Vector2(1f, 1f), new Vector2(-315f, -55f), new Vector2(115f, 52f),
            () => _input.TriggerTouchInventory(), out _);

        CreateTouchButton(_root.transform, "BtnPause", "#touch.pause", new Vector2(1f, 1f), new Vector2(-65f, -55f), new Vector2(95f, 52f),
            () => _input.TriggerTouchCancel(), out _);

        // On the canvas, not under _root (see Update). Hidden until an interrogation is open.
        _interrogation = FindAnyObjectByType<InterrogationSystem>();
        _replayButtonGo = CreateTouchButton(canvas.transform, "BtnReplay", "#touch.replay", new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(240f, 56f),
            () => _input.TriggerTouchReplay(), out _);
        _replayButtonGo.SetActive(false);
    }

    private void ToggleCrouch()
    {
        _crouchToggled = !_crouchToggled;
        _input.SetTouchCrouch(_crouchToggled);
        if (_crouchLabel != null)
            _crouchLabel.color = _crouchToggled ? new Color(1f, 0.85f, 0.45f) : Color.white;
    }

    private GameObject CreateTouchButton(Transform parent, string name, string labelKey, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out TMP_Text label)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.55f);

        Button btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
        if (_font != null) tmp.font = _font;
        tmp.text = Loc.T(labelKey);
        _labels[tmp] = labelKey;
        tmp.fontSize = 20f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 13f;
        tmp.fontSizeMax = 21f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        RectTransform trt = tmp.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(6f, 4f);
        trt.offsetMax = new Vector2(-6f, -4f);

        label = tmp;
        return go;
    }

    private class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private PlayerInputReader _input;
        private RectTransform _bg;
        private RectTransform _handle;
        private float _radius;

        public void Init(PlayerInputReader input, RectTransform handle, float radius)
        {
            _input = input;
            _bg = GetComponent<RectTransform>();
            _handle = handle;
            _radius = Mathf.Max(20f, radius);
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (_input == null || _bg == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 local);
            Vector2 clamped = Vector2.ClampMagnitude(local, _radius);
            if (_handle != null) _handle.anchoredPosition = clamped;
            Vector2 norm = clamped / _radius;
            bool sprint = norm.y > 0.85f && norm.magnitude > 0.88f;
            _input.SetTouchMove(norm, sprint);
        }

        public void OnPointerUp(PointerEventData eventData) => ResetStick();

        private void OnDisable() => ResetStick();

        private void ResetStick()
        {
            if (_handle != null) _handle.anchoredPosition = Vector2.zero;
            if (_input != null) _input.SetTouchMove(Vector2.zero, false);
        }
    }

    private class TouchMirrorHold : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private PlayerInputReader _input;
        private float _degPerPixel;
        private bool _held;

        public void Init(PlayerInputReader input, float degPerPixel)
        {
            _input = input;
            _degPerPixel = degPerPixel;
        }

        public void OnPointerDown(PointerEventData eventData) => SetHeld(true);

        public void OnDrag(PointerEventData eventData)
        {
            if (_input != null) _input.AddTouchLook(eventData.delta * _degPerPixel);
        }

        public void OnPointerUp(PointerEventData eventData) => SetHeld(false);

        // The overlay hides when a note or menu opens, and no pointer-up arrives then.
        private void OnDisable() => SetHeld(false);

        private void SetHeld(bool held)
        {
            if (held == _held || _input == null) return;
            _held = held;
            _input.SetTouchMirror(held);
        }
    }

    private class TouchLookPad : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private PlayerInputReader _input;
        private float _degPerPixel;

        public void Init(PlayerInputReader input, float degPerPixel)
        {
            _input = input;
            _degPerPixel = degPerPixel;
        }

        public void OnPointerDown(PointerEventData eventData) { }

        public void OnDrag(PointerEventData eventData)
        {
            if (_input == null) return;
            _input.AddTouchLook(eventData.delta * _degPerPixel);
        }
    }
}
