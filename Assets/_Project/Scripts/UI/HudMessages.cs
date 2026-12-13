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

    public void ShowSubtitle(string text, float seconds)
    {
        if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
        _subtitleRoutine = StartCoroutine(SubtitleRoutine(text, seconds));
    }

    private IEnumerator SubtitleRoutine(string text, float seconds)
    {
        _subtitle.text = Loc.T(text);
        yield return new WaitForSeconds(seconds);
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
