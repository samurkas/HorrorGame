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
    [SerializeField] private Image _fade;
    [SerializeField] private TMP_Text _cardTitle;
    [SerializeField] private TMP_Text _cardBody;

    private Coroutine _subtitleRoutine;

    private void Awake()
    {
        _subtitle.text = string.Empty;
        _cardTitle.text = string.Empty;
        _cardBody.text = string.Empty;
        SetFade(1f);   // every scene starts black; NightManager fades in
    }

    private readonly System.Collections.Generic.Queue<(string text, float seconds)> _queue = new System.Collections.Generic.Queue<(string, float)>();
    private bool _urgentShowing;

    /// <summary>
    /// Shows a subtitle. Normal ones wait their turn (at most 3 queued, oldest dropped) instead of cutting
    /// the current one off; urgent ones (spoken lines, door voices) replace it at once.
    /// </summary>
    public void ShowSubtitle(string text, float seconds, bool urgent = false)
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

    private IEnumerator SubtitleRoutine(string text, float seconds, bool urgent)
    {
        _urgentShowing = urgent;
        _subtitle.text = Loc.T(text);
        yield return new WaitForSeconds(seconds);
        while (_queue.Count > 0)
        {
            _urgentShowing = false;
            var next = _queue.Dequeue();
            _subtitle.text = Loc.T(next.text);
            yield return new WaitForSeconds(next.seconds);
        }
        _urgentShowing = false;
        _subtitle.text = string.Empty;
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
