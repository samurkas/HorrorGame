using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Screen messages: subtitles, full-screen title cards and the black fade.
/// Texts arrive from data assets; Phase 3 routes them through Localization.
/// </summary>
public class HudMessages : MonoBehaviour
{
    [SerializeField] private TMP_Text _subtitle;
    [SerializeField] private GameObject _subtitleBackground;
    [SerializeField] private Image _fade;
    [SerializeField] private TMP_Text _cardTitle;
    [SerializeField] private TMP_Text _cardBody;

    private Coroutine _subtitleRoutine;
    private PlayerInputReader _input;
    private IntroCinematicPlayer _intro;
    private string _activeSubtitleText = string.Empty;

    private const float BaseSubtitleMin = 18f;
    private const float BaseSubtitleMax = 27f;
    private RectTransform _subtitleRect;
    private RectTransform _subtitleBgRect;
    private float _subtitleBaseHeight;
    private float _subtitleBgBaseHeight;
    private float _subtitleBgBaseY;

    private void OnEnable() => GameSettings.SettingsChanged += ApplySubtitleSize;
    private void OnDisable() => GameSettings.SettingsChanged -= ApplySubtitleSize;

    /// <summary>Applies the player's subtitle size step to the font range and the text/background boxes.</summary>
    private void ApplySubtitleSize()
    {
        if (_subtitle == null) return;
        float scale = GameSettings.SubtitleScale;
        _subtitle.fontSizeMin = BaseSubtitleMin * scale;
        _subtitle.fontSizeMax = BaseSubtitleMax * scale;
        if (_subtitleRect != null)
            _subtitleRect.sizeDelta = new Vector2(_subtitleRect.sizeDelta.x, _subtitleBaseHeight * scale);
        if (_subtitleBgRect != null)
        {
            // Grow the dark backdrop upwards with the text so large subtitles stay readable over bright scenes.
            _subtitleBgRect.sizeDelta = new Vector2(_subtitleBgRect.sizeDelta.x, _subtitleBgBaseHeight * scale);
            _subtitleBgRect.anchoredPosition = new Vector2(
                _subtitleBgRect.anchoredPosition.x,
                _subtitleBgBaseY + (scale - 1f) * _subtitleBaseHeight * 0.5f);
        }
    }

    private void Awake()
    {
        _input = FindAnyObjectByType<PlayerInputReader>();
        _intro = FindAnyObjectByType<IntroCinematicPlayer>();
        if (_subtitle != null)
        {
            _subtitle.enableAutoSizing = true;
            _subtitle.fontSizeMin = BaseSubtitleMin;
            _subtitle.fontSizeMax = BaseSubtitleMax;
            _subtitle.textWrappingMode = TextWrappingModes.Normal;
            _subtitleRect = _subtitle.rectTransform;
            _subtitleBaseHeight = _subtitleRect.sizeDelta.y;
        }
        if (_subtitleBackground != null)
        {
            _subtitleBgRect = _subtitleBackground.GetComponent<RectTransform>();
            if (_subtitleBgRect != null)
            {
                _subtitleBgBaseHeight = _subtitleBgRect.sizeDelta.y;
                _subtitleBgBaseY = _subtitleBgRect.anchoredPosition.y;
            }
        }
        ApplySubtitleSize();
        if (_cardBody != null)
        {
            _cardBody.enableAutoSizing = true;
            _cardBody.fontSizeMin = 20f;
            _cardBody.fontSizeMax = 28f;
            _cardBody.textWrappingMode = TextWrappingModes.Normal;
        }
        SetSubtitleText(string.Empty);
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
    public void ShowSystemMessage(string text, float seconds, bool urgent = false)
    {
        if (!isActiveAndEnabled) return;
        if (urgent || _subtitleRoutine == null)
        {
            if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
            _queue.Clear();
            _subtitleRoutine = StartCoroutine(SubtitleRoutine(text, seconds, urgent));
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
            ShowSystemMessage(text, seconds, true);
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
        bool visible = !ShouldSuppressSubtitle() && !string.IsNullOrEmpty(_activeSubtitleText);
        if (_subtitle != null) _subtitle.gameObject.SetActive(visible);
        if (_subtitleBackground != null) _subtitleBackground.SetActive(visible);
    }

    private IEnumerator SuppressHintsRoutine(float seconds)
    {
        _urgentShowing = true;
        SetSubtitleText(string.Empty);
        yield return new WaitForSeconds(seconds);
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

    private IEnumerator SubtitleRoutine(string text, float seconds, bool urgent)
    {
        _urgentShowing = urgent;
        SetSubtitleText(Loc.T(text));
        yield return new WaitForSeconds(seconds);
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
    }

    public IEnumerator ShowCard(string title, string body, float hold)
    {
        SetCard(title, body);
        yield return new WaitForSeconds(hold);
        SetCard(string.Empty, string.Empty);
    }
}
