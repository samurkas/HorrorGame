using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Night 12 finale. The one at the door asks three questions; the player picks answers with
/// Move (up/down) and Interact. Options whose clue flag is missing show as "..." and cannot be chosen.
/// Own name or the brother's name end the game at once; a wrong answer to the 2nd/3rd question
/// is revealed only after all questions (the comb ending). All correct = the good ending.
/// </summary>
public class InterrogationSystem : MonoBehaviour
{
    [SerializeField] private InterrogationData _data;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private EndingController _ending;

    [Header("UI")]
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _speaker;
    [SerializeField] private TMP_Text _question;
    [SerializeField] private TMP_Text[] _optionLabels;
    [SerializeField] private TMP_Text _hint;

    [SerializeField] private Color _normal = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color _selected = new Color(1f, 0.82f, 0.45f, 1f);

    private int _questionIndex;
    private int _selection;
    private bool _active;
    private bool _awaitingAnswer;
    private bool _failedLater;
    private float _lastNavTime;
    private float _acceptAfter;

    public bool IsActive => _active;

    private void Awake()
    {
        if (_panel != null) _panel.SetActive(false);
    }

    private void OnEnable() => _input.InteractPressed += OnConfirm;
    private void OnDisable() => _input.InteractPressed -= OnConfirm;

    public void Begin()
    {
        if (_active || _data == null) return;
        _active = true;
        _questionIndex = 0;
        _failedLater = false;
        _input.GameplayEnabled = false;
        if (_director != null) _director.Stop();
        _panel.SetActive(true);
        _speaker.text = Loc.T(_data.SpeakerKey);
        _hint.text = Loc.T("#ui.choose");
        ShowQuestion();
    }

    private void ShowQuestion()
    {
        InterrogationQuestion q = _data.Questions[_questionIndex];
        _question.text = Loc.T(q.PromptKey);
        if (q.Voice != null && _director != null) _director.PlayAt("Door_Front", q.Voice, ProceduralSound.None, 1f);

        for (int i = 0; i < _optionLabels.Length; i++)
        {
            bool has = i < q.Options.Count;
            _optionLabels[i].gameObject.SetActive(has);
            if (has) _optionLabels[i].text = IsAvailable(q.Options[i]) ? Loc.T(q.Options[i].TextKey) : Loc.T("#answer.locked");
        }
        _selection = FirstAvailable(q, 0, 1);
        _acceptAfter = Time.unscaledTime + 1.2f;   // no accidental confirm from a leftover key press
        Refresh();
        _awaitingAnswer = true;
    }

    private static bool IsAvailable(InterrogationOption o) => GameFlags.Has(o.RequiredFlag);

    private int FirstAvailable(InterrogationQuestion q, int from, int step)
    {
        int n = q.Options.Count;
        for (int k = 0; k < n; k++)
        {
            int i = ((from + k * step) % n + n) % n;
            if (IsAvailable(q.Options[i])) return i;
        }
        return 0;
    }

    private void Refresh()
    {
        for (int i = 0; i < _optionLabels.Length; i++)
        {
            bool sel = i == _selection;
            _optionLabels[i].color = sel ? _selected : _normal;
            string t = _optionLabels[i].text;
            if (t.StartsWith("> ")) t = t.Substring(2);
            _optionLabels[i].text = sel ? "> " + t : t;
        }
    }

    private void Update()
    {
        if (!_active || !_awaitingAnswer) return;
        float y = _input.MoveRaw.y;
        if (Mathf.Abs(y) < 0.6f || Time.unscaledTime - _lastNavTime < 0.25f) return;
        _lastNavTime = Time.unscaledTime;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        _selection = FirstAvailable(q, _selection + (y < 0f ? 1 : -1), y < 0f ? 1 : -1);
        Refresh();
    }

    private void OnConfirm()
    {
        if (!_active || !_awaitingAnswer || Time.unscaledTime < _acceptAfter) return;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        InterrogationOption chosen = q.Options[_selection];
        if (!IsAvailable(chosen)) return;
        _awaitingAnswer = false;
        StartCoroutine(Resolve(chosen));
    }

    private IEnumerator Resolve(InterrogationOption chosen)
    {
        yield return new WaitForSeconds(0.6f);
        switch (chosen.Outcome)
        {
            case AnswerOutcome.Self: Finish(_data.Self, true, "ENDING_DENIZ"); yield break;
            case AnswerOutcome.Brother: Finish(_data.Brother, true, "ENDING_YUSUF"); yield break;
            case AnswerOutcome.Wrong: _failedLater = true; break;
        }

        _questionIndex++;
        if (_questionIndex < _data.Questions.Count) ShowQuestion();
        else if (_failedLater) Finish(_data.Comb, false, "ENDING_COMB");
        else Finish(_data.Good, true, "ENDING_GOOD");
    }

    private void Finish(InterrogationEndingText ending, bool resetProgress, string achievement)
    {
        SteamService.Unlock(achievement);
        _active = false;
        _panel.SetActive(false);
        _ending.Trigger(ending.TitleKey, ending.BodyKey, resetProgress);
    }
}
