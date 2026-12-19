using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Subtle top-left mystery lead pill showing the current Act and active investigative objective
/// in Single-Chapter mode. Automatically hides whenever a modal, pause menu, or fade is active,
/// and sits behind Fade/PauseMenu in the HUD canvas so it never overlaps menus.
/// </summary>
public class ObjectiveHudUI : MonoBehaviour
{
    private PlayerInputReader _input;
    private CanvasGroup _group;
    private TextMeshProUGUI _actLabel;
    private TextMeshProUGUI _leadLabel;
    private Image _bg;
    private float _pulseUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindAnyObjectByType<NightManager>() == null) return;
        if (FindAnyObjectByType<ObjectiveHudUI>() != null) return;
        PlayerInputReader input = FindAnyObjectByType<PlayerInputReader>();
        if (input != null) input.gameObject.AddComponent<ObjectiveHudUI>();
    }

    private void Awake()
    {
        _input = GetComponent<PlayerInputReader>();
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
    }

    private void Start()
    {
        BuildWidget();
        NightEvents.ActChanged += OnActOrObjectiveChanged;
        NightEvents.ObjectiveChanged += OnObjectiveChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (_input != null) _input.DeviceChanged += OnDeviceChanged;
        RefreshText();
    }

    private void OnDestroy()
    {
        NightEvents.ActChanged -= OnActOrObjectiveChanged;
        NightEvents.ObjectiveChanged -= OnObjectiveChanged;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (_input != null) _input.DeviceChanged -= OnDeviceChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _) => RefreshText();
    private void OnDeviceChanged(InputDeviceKind _) => RefreshText();

    private void OnActOrObjectiveChanged(int _)
    {
        _pulseUntil = Time.unscaledTime + 2.5f;
        RefreshText();
    }

    private void OnObjectiveChanged(string _)
    {
        _pulseUntil = Time.unscaledTime + 2.5f;
        RefreshText();
    }

    private void RefreshText()
    {
        if (_actLabel == null || _leadLabel == null) return;
        int act = Mathf.Clamp(NightEvents.CurrentAct, 1, 5);
        string journal = _input != null ? _input.JournalGlyph : "[J]";   // was always [J], even on a gamepad
        _actLabel.text = string.Format(Loc.T("#menu.act"), act)
            + (string.IsNullOrEmpty(journal) ? string.Empty : "   \u00B7   " + journal);
        string key = NightEvents.CurrentObjectiveKey;
        _leadLabel.text = string.IsNullOrEmpty(key) ? string.Empty : Loc.T(key);
    }

    private void Update()
    {
        if (_group == null) return;
        bool hasLead = !string.IsNullOrEmpty(NightEvents.CurrentObjectiveKey);
        bool gameplay = (_input == null || _input.GameplayEnabled) && NightEvents.IsRunning && hasLead;
        if (!gameplay)
        {
            _group.alpha = 0f;
            return;
        }
        float target = Time.unscaledTime < _pulseUntil ? 0.96f : 0.78f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, 3.5f * Time.unscaledDeltaTime);
        if (_bg != null && gameplay)
        {
            bool pulse = Time.unscaledTime < _pulseUntil;
            _bg.color = pulse
                ? new Color(0.11f, 0.08f, 0.05f, 0.74f)
                : new Color(0.04f, 0.04f, 0.05f, 0.56f);
        }
    }

    private void BuildWidget()
    {
        Canvas canvas = null;
        GameObject hud = GameObject.Find("HUD");
        if (hud != null) canvas = hud.GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Transform existing = canvas.transform.Find("ObjectiveHud");
        if (existing != null) Destroy(existing.gameObject);

        GameObject root = new GameObject("ObjectiveHud", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        root.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) root.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex()));

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(28f, -24f);
        rt.sizeDelta = new Vector2(520f, 72f);

        _bg = root.GetComponent<Image>();
        _bg.color = new Color(0.04f, 0.04f, 0.05f, 0.56f);
        _bg.raycastTarget = false;

        VerticalLayoutGroup vlg = root.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(16, 16, 10, 10);
        vlg.spacing = 4f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = root.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;

        TMP_FontAsset font = canvas.GetComponentInChildren<TMP_Text>(true)?.font;

        GameObject actGo = new GameObject("ActHeader", typeof(RectTransform));
        actGo.transform.SetParent(root.transform, false);
        _actLabel = actGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _actLabel.font = font;
        _actLabel.fontSize = 15f;
        _actLabel.fontStyle = FontStyles.UpperCase;
        _actLabel.alignment = TextAlignmentOptions.Left;
        _actLabel.color = new Color(0.92f, 0.72f, 0.42f, 0.95f);
        _actLabel.raycastTarget = false;

        GameObject leadGo = new GameObject("LeadText", typeof(RectTransform));
        leadGo.transform.SetParent(root.transform, false);
        _leadLabel = leadGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _leadLabel.font = font;
        _leadLabel.fontSize = 19f;
        _leadLabel.textWrappingMode = TextWrappingModes.Normal;
        _leadLabel.alignment = TextAlignmentOptions.Left;
        _leadLabel.color = new Color(0.93f, 0.91f, 0.86f, 0.95f);
        _leadLabel.raycastTarget = false;
    }
}
