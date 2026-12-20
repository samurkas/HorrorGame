using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Top-left lead pill showing the current act and the active objective in single-chapter mode, plus a
/// centred banner that announces each new act ("Bölüm 2 · Taraklar" and its opening line) and each new
/// objective, so the player always knows a chapter turned and what to do next. Everything hides while a
/// modal, pause menu or fade is active, and the banner's timer only runs during gameplay.
/// </summary>
public class ObjectiveHudUI : MonoBehaviour
{
    private PlayerInputReader _input;
    private CanvasGroup _group;
    private TextMeshProUGUI _actLabel;
    private TextMeshProUGUI _leadLabel;
    private Image _bg;
    private float _pulseUntil;

    private CanvasGroup _banner;
    private TextMeshProUGUI _bannerTitle;
    private TextMeshProUGUI _bannerLine;
    private float _bannerLeft;          // seconds of gameplay the banner still stays up
    private bool _bannerIsAct;
    private bool _introduced;           // the first act banner was shown after the opening card
    private int _lastAct;

    private const float ActBannerSeconds = 6.5f;
    private const float ObjectiveBannerSeconds = 5f;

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

    private void OnActOrObjectiveChanged(int act)
    {
        _pulseUntil = Time.unscaledTime + 2.5f;
        RefreshText();
        if (_introduced && act > _lastAct) ShowActBanner(act);
        if (act > _lastAct) _lastAct = act;
    }

    private void OnObjectiveChanged(string key)
    {
        _pulseUntil = Time.unscaledTime + 2.5f;
        RefreshText();
        // A new act already announces itself; otherwise a short "new objective" banner.
        if (_introduced && !string.IsNullOrEmpty(key) && !(_bannerIsAct && _bannerLeft > 0f)) ShowObjectiveBanner(key);
    }

    private void ShowActBanner(int act)
    {
        if (_banner == null) return;
        _bannerTitle.text = string.Format(Loc.T("#menu.act"), act) + "  \u00B7  " + Loc.T(ActInfo.NameKey(act));
        _bannerLine.text = Loc.T(ActInfo.LineKey(act));
        _bannerIsAct = true;
        _bannerLeft = ActBannerSeconds;
    }

    private void ShowObjectiveBanner(string key)
    {
        if (_banner == null) return;
        _bannerTitle.text = Loc.T("#hud.new_objective");
        _bannerLine.text = Loc.T(key);
        _bannerIsAct = false;
        _bannerLeft = ObjectiveBannerSeconds;
    }

    private void RefreshText()
    {
        if (_actLabel == null || _leadLabel == null) return;
        int act = Mathf.Clamp(NightEvents.CurrentAct, 1, 5);
        // The case journal is read at its table by the corridor phone, so no journal button glyph here.
        _actLabel.text = string.Format(Loc.T("#menu.act"), act) + "   \u00B7   " + Loc.T(ActInfo.NameKey(act));
        string key = NightEvents.CurrentObjectiveKey;
        _leadLabel.text = string.IsNullOrEmpty(key) ? string.Empty : Loc.T(key);
    }

    private void Update()
    {
        if (_group == null) return;
        bool playing = (_input == null || _input.GameplayEnabled) && NightEvents.IsRunning;
        UpdateBanner(playing);
        bool hasLead = !string.IsNullOrEmpty(NightEvents.CurrentObjectiveKey);
        bool gameplay = playing && hasLead;
        if (!gameplay)
        {
            _group.alpha = 0f;
            return;
        }
        float target = Time.unscaledTime < _pulseUntil ? 1f : 0.9f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, 3.5f * Time.unscaledDeltaTime);
        if (_bg != null && gameplay)
        {
            bool pulse = Time.unscaledTime < _pulseUntil;
            _bg.color = pulse
                ? new Color(0.11f, 0.08f, 0.05f, 0.74f)
                : new Color(0.04f, 0.04f, 0.05f, 0.56f);
        }
    }

    private void UpdateBanner(bool playing)
    {
        if (_banner == null) return;
        // Right after the opening title card, name the act the player is in (new game or a loaded save).
        if (!_introduced && playing)
        {
            _introduced = true;
            _lastAct = Mathf.Clamp(NightEvents.CurrentAct, ActInfo.FirstAct, ActInfo.LastAct);
            ShowActBanner(_lastAct);
        }
        if (playing && _bannerLeft > 0f) _bannerLeft -= Time.deltaTime;
        float target = 0f;
        if (playing && _bannerLeft > 0f)
            target = Mathf.Clamp01(_bannerLeft / 1.2f);   // fades out over the last 1.2 s
        float total = _bannerIsAct ? ActBannerSeconds : ObjectiveBannerSeconds;
        if (playing && _bannerLeft > total - 0.6f) target = Mathf.Clamp01((total - _bannerLeft) / 0.6f);   // fade in
        _banner.alpha = playing ? Mathf.MoveTowards(_banner.alpha, target, 4f * Time.unscaledDeltaTime) : 0f;
    }

    private void BuildBanner(Canvas canvas, TMP_FontAsset font)
    {
        Transform existing = canvas.transform.Find("ChapterBanner");
        if (existing != null) Destroy(existing.gameObject);

        GameObject root = new GameObject("ChapterBanner", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        root.transform.SetParent(canvas.transform, false);
        Transform fade = canvas.transform.Find("Fade");
        if (fade != null) root.transform.SetSiblingIndex(Mathf.Max(0, fade.GetSiblingIndex()));
        RectTransform rt = (RectTransform)root.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -96f);
        rt.sizeDelta = new Vector2(1000f, 118f);
        Image bg = root.GetComponent<Image>();
        bg.color = new Color(0.02f, 0.02f, 0.03f, 0.62f);
        bg.raycastTarget = false;
        _banner = root.GetComponent<CanvasGroup>();
        _banner.alpha = 0f;
        _banner.blocksRaycasts = false;
        _banner.interactable = false;

        _bannerTitle = MakeBannerText(root.transform, "Title", font, 34f, new Color(0.95f, 0.78f, 0.48f, 1f), new Vector2(0f, -14f), 48f);
        _bannerTitle.fontStyle = FontStyles.UpperCase;
        _bannerTitle.characterSpacing = 6f;
        _bannerLine = MakeBannerText(root.transform, "Line", font, 22f, new Color(0.93f, 0.91f, 0.86f, 1f), new Vector2(0f, -64f), 44f);
        _bannerLine.enableAutoSizing = true;
        _bannerLine.fontSizeMin = 16f;
        _bannerLine.fontSizeMax = 22f;
    }

    private static TextMeshProUGUI MakeBannerText(Transform parent, string name, TMP_FontAsset font, float size, Color color, Vector2 pos, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(-40f, height);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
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
        rt.sizeDelta = new Vector2(560f, 72f);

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
        _actLabel.fontSize = 16f;
        _actLabel.fontStyle = FontStyles.UpperCase;
        _actLabel.alignment = TextAlignmentOptions.Left;
        _actLabel.color = new Color(0.92f, 0.72f, 0.42f, 0.95f);
        _actLabel.raycastTarget = false;

        GameObject leadGo = new GameObject("LeadText", typeof(RectTransform));
        leadGo.transform.SetParent(root.transform, false);
        _leadLabel = leadGo.AddComponent<TextMeshProUGUI>();
        if (font != null) _leadLabel.font = font;
        _leadLabel.fontSize = 21f;
        _leadLabel.textWrappingMode = TextWrappingModes.Normal;
        _leadLabel.alignment = TextAlignmentOptions.Left;
        _leadLabel.color = new Color(0.93f, 0.91f, 0.86f, 0.95f);
        _leadLabel.raycastTarget = false;

        BuildBanner(canvas, font);
    }
}
