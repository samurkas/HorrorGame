using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screen messages: spoken lines and hints at the lower edge, full-screen title cards and the black fade.
/// </summary>
public class HudMessages : MonoBehaviour
{
    [SerializeField] private TMP_Text _subtitle;
    [SerializeField] private GameObject _subtitleBackground;
    [SerializeField] private Image _fade;
    [SerializeField] private TMP_Text _cardTitle;
    [SerializeField] private TMP_Text _cardBody;

    private GameObject _cardShade;
    private Texture2D _cardShadeTexture;

    private Coroutine _subtitleRoutine;
    private PlayerInputReader _input;
    private IntroCinematicPlayer _intro;
    private string _activeSubtitleText = string.Empty;

    private const float SpokenSize = 31f, HintSize = 26f;
    private const float WidestLine = 1040f;
    private const float LowerEdge = 72f;
    private static readonly Vector2 Margin = new Vector2(30f, 13f);
    private static readonly Color SpokenTone = new Color(1f, 0.99f, 0.96f, 0.97f);
    private static readonly Color HintTone = new Color(0.90f, 0.81f, 0.62f, 0.95f);

    private RectTransform _subtitleBgRect;
    private bool _spoken;

    private void OnEnable() => GameSettings.SettingsChanged += FitSubtitle;
    private void OnDisable() => GameSettings.SettingsChanged -= FitSubtitle;

    // The dark strip is as large as its words and grows upwards. Two lines are made about equally long, which reads
    // faster than a long line with one word under it.
    private void FitSubtitle()
    {
        if (_subtitle == null || string.IsNullOrEmpty(_activeSubtitleText)) return;
        _subtitle.color = _spoken ? SpokenTone : HintTone;
        _subtitle.fontSize = (_spoken ? SpokenSize : HintSize) * GameSettings.SubtitleScale;
        float width = WidestLine;
        Vector2 words = _subtitle.GetPreferredValues(_activeSubtitleText, width, 2000f);
        if (words.y > _subtitle.fontSize * 1.8f)
        {
            while (width > 420f && _subtitle.GetPreferredValues(_activeSubtitleText, width - 40f, 2000f).y < words.y + 1f) width -= 40f;
            words.x = width;
        }
        else words.x = Mathf.Min(words.x + 4f, width);
        _subtitle.rectTransform.sizeDelta = words;
        _subtitle.rectTransform.anchoredPosition = new Vector2(0f, LowerEdge + Margin.y + words.y * 0.5f);
        if (_subtitleBgRect == null) return;
        _subtitleBgRect.sizeDelta = words + Margin * 2f;
        _subtitleBgRect.anchoredPosition = new Vector2(0f, LowerEdge + Margin.y + words.y * 0.5f);
    }

    private void Awake()
    {
        _input = FindAnyObjectByType<PlayerInputReader>();
        _intro = FindAnyObjectByType<IntroCinematicPlayer>();
        if (_subtitle != null)
        {
            _subtitle.enableAutoSizing = false;
            _subtitle.textWrappingMode = TextWrappingModes.Normal;
            _subtitle.overflowMode = TextOverflowModes.Overflow;
        }
        if (_subtitleBackground != null) _subtitleBgRect = _subtitleBackground.GetComponent<RectTransform>();
        if (_cardBody != null)
        {
            _cardBody.enableAutoSizing = true;
            _cardBody.fontSizeMin = 20f;
            _cardBody.fontSizeMax = 28f;
            _cardBody.textWrappingMode = TextWrappingModes.Normal;
        }
        SetSubtitleText(string.Empty);
        BuildCardShade();
        _cardTitle.text = string.Empty;
        _cardBody.text = string.Empty;
        SetFade(1f);   // every scene starts black; NightManager fades in
    }

    private readonly System.Collections.Generic.Queue<(string text, float seconds)> _queue = new System.Collections.Generic.Queue<(string, float)>();
    private bool _urgentShowing;

    public bool IsUrgentShowing => _urgentShowing;

    /// <summary>Immediately clears any active or queued subtitle (e.g. when hanging up the landline).</summary>
    public void ClearSubtitle()
    {
        if (_subtitleRoutine != null) { StopCoroutine(_subtitleRoutine); _subtitleRoutine = null; }
        _queue.Clear();
        _urgentShowing = false;
        SetSubtitleText(string.Empty);
    }

    /// <summary>
    /// Shows a non-voiced system message or gameplay hint (always displayed regardless of subtitle setting).
    /// Normal ones wait their turn (at most 3 queued, oldest dropped); urgent ones replace immediately.
    /// </summary>
    public void ShowSystemMessage(string text, float seconds, bool urgent = false) =>
        Show(text, seconds, urgent, text != null && text.StartsWith("#voice."));

    private void Show(string text, float seconds, bool urgent, bool spoken)
    {
        if (!isActiveAndEnabled) return;
        if (urgent || _subtitleRoutine == null)
        {
            if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
            _queue.Clear();
            _subtitleRoutine = StartCoroutine(SubtitleRoutine(text, seconds, urgent, spoken));
            return;
        }
        if (_urgentShowing) return;            // never talk over a spoken line with a hint
        if (_queue.Count >= 3) _queue.Dequeue();
        _queue.Enqueue((text, seconds));
    }

    /// <summary>
    /// Legacy alias for <see cref="ShowSystemMessage"/> so existing system/hint callers stay always visible.
    /// Spoken dialogue lines must call <see cref="ShowVoiceSubtitle"/> instead.
    /// </summary>
    public void ShowSubtitle(string text, float seconds, bool urgent = false) =>
        ShowSystemMessage(text, seconds, urgent);

    /// <summary>
    /// Shows a spoken dialogue subtitle only when required by language/accessibility rules.
    /// When suppressed (Turkish voice with subtitles OFF), still reserves the channel so hints do not interrupt speech.
    /// </summary>
    public void ShowVoiceSubtitle(string text, float seconds, string resolvedVoiceLocale, bool hasAudioClip)
    {
        if (LocalizedAudio.ShouldShowVoiceSubtitle(resolvedVoiceLocale, hasAudioClip))
        {
            Show(text, seconds, true, true);
            return;
        }

        if (!isActiveAndEnabled) return;
        if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
        _queue.Clear();
        _subtitleRoutine = StartCoroutine(SuppressHintsRoutine(seconds));
    }

    private bool ShouldSuppressSubtitle()
    {
        if (Time.timeScale <= 0f) return true;
        if (_input == null || _input.GameplayEnabled) return false;
        if (_intro != null && _intro.IsPlaying) return false;
        if (_input.HasLock("ending") || _input.HasLock("pause_menu") || _input.HasLock("interrogation")) return true;
        // Allow urgent feedback (wrong code, missing photo piece, journal update) to remain visible over puzzle modals!
        return !_urgentShowing;
    }

    private void LateUpdate()
    {
        bool visible = !ShouldSuppressSubtitle() && !string.IsNullOrEmpty(_activeSubtitleText);
        if (_subtitle != null && _subtitle.gameObject.activeSelf != visible) _subtitle.gameObject.SetActive(visible);
        if (_subtitleBackground != null && _subtitleBackground.activeSelf != visible) _subtitleBackground.SetActive(visible);
    }

    private void SetSubtitleText(string value)
    {
        _activeSubtitleText = value ?? string.Empty;
        if (_subtitle != null) _subtitle.text = _activeSubtitleText;
        FitSubtitle();
        bool visible = !ShouldSuppressSubtitle() && !string.IsNullOrEmpty(_activeSubtitleText);
        if (_subtitle != null) _subtitle.gameObject.SetActive(visible);
        if (_subtitleBackground != null) _subtitleBackground.SetActive(visible);
    }

    private IEnumerator SuppressHintsRoutine(float seconds)
    {
        _urgentShowing = true;
        SetSubtitleText(string.Empty);
        yield return new WaitForSeconds(seconds);
        _spoken = false;
        while (_queue.Count > 0)
        {
            _urgentShowing = false;
            var next = _queue.Dequeue();
            SetSubtitleText(Loc.T(next.text));
            yield return new WaitForSeconds(next.seconds);
        }
        _urgentShowing = false;
        SetSubtitleText(string.Empty);
        _subtitleRoutine = null;
    }

    private IEnumerator SubtitleRoutine(string text, float seconds, bool urgent, bool spoken)
    {
        _urgentShowing = urgent;
        _spoken = spoken;
        SetSubtitleText(Loc.T(text));
        yield return new WaitForSeconds(seconds);
        _spoken = false;
        while (_queue.Count > 0)
        {
            _urgentShowing = false;
            var next = _queue.Dequeue();
            SetSubtitleText(Loc.T(next.text));
            yield return new WaitForSeconds(next.seconds);
        }
        _urgentShowing = false;
        SetSubtitleText(string.Empty);
        _subtitleRoutine = null;
    }

    public void SetFade(float alpha)
    {
        Color c = _fade.color;
        c.a = alpha;
        _fade.color = c;
    }

    public IEnumerator FadeTo(float target, float seconds)
    {
        float start = _fade.color.a;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(start, target, t / seconds));
            yield return null;
        }
        SetFade(target);
    }

    public void SetCard(string title, string body)
    {
        _cardTitle.text = Loc.T(title);
        _cardBody.text = Loc.T(body);
        if (_cardShade != null) _cardShade.SetActive(_cardTitle.text.Length > 0 || _cardBody.text.Length > 0);
    }

    // A soft dark patch behind the cards: the opening shows them over lit walls and snow. On the black of the endings it is unseen.
    private void BuildCardShade()
    {
        const int width = 128, height = 64;
        _cardShadeTexture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CardShade" };
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = (x + 0.5f) / width * 2f - 1f, v = (y + 0.5f) / height * 2f - 1f;
            float away = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, Mathf.Sqrt(u * u + v * v)));
            pixels[y * width + x] = new Color32(0, 0, 0, (byte)(away * 255f));
        }
        _cardShadeTexture.SetPixels32(pixels);
        _cardShadeTexture.Apply(false, true);

        _cardShade = new GameObject("CardShade", typeof(RectTransform), typeof(RawImage));
        RectTransform rt = (RectTransform)_cardShade.transform;
        rt.SetParent(_cardTitle.transform.parent, false);
        rt.SetSiblingIndex(_cardTitle.transform.GetSiblingIndex());
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(1700f, 520f);
        RawImage image = _cardShade.GetComponent<RawImage>();
        image.texture = _cardShadeTexture;
        image.color = new Color(1f, 1f, 1f, 0.62f);
        image.raycastTarget = false;
        _cardShade.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_cardShadeTexture != null) Destroy(_cardShadeTexture);
    }

    public IEnumerator ShowCard(string title, string body, float hold)
    {
        SetCard(title, body);
        yield return new WaitForSeconds(hold);
        SetCard(string.Empty, string.Empty);
    }
}
