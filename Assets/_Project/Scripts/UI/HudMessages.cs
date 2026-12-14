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

    private void Awake()
    {
        SetSubtitleText(string.Empty);
        _cardTitle.text = string.Empty;
        _cardBody.text = string.Empty;
        SetFade(1f);   // every scene starts black; NightManager fades in
    }

    private readonly System.Collections.Generic.Queue<(string text, float seconds)> _queue = new System.Collections.Generic.Queue<(string, float)>();
    private bool _urgentShowing;

    /// <summary>
    /// Shows a non-voiced system message or gameplay hint (always displayed regardless of subtitle setting).
    /// Normal ones wait their turn (at most 3 queued, oldest dropped); urgent ones replace immediately.
    /// </summary>
    public void ShowSystemMessage(string text, float seconds, bool urgent = false)
    {
        if (urgent || _subtitleRoutine == null || !isActiveAndEnabled)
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

    private void SetSubtitleText(string value)
    {
        if (_subtitle != null) _subtitle.text = value;
        if (_subtitleBackground != null) _subtitleBackground.SetActive(!string.IsNullOrEmpty(value));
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
