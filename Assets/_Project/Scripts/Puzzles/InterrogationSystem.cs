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

    private void OnEnable()
    {
        if (_input == null) return;
        _input.InteractPressed += OnConfirm;
        _input.UiSubmitPressed += OnConfirm;
        _input.UiNavigate += OnUiNavigate;
        _input.UiReplayPressed += OnReplayQuestion;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.InteractPressed -= OnConfirm;
        _input.UiSubmitPressed -= OnConfirm;
        _input.UiNavigate -= OnUiNavigate;
        _input.UiReplayPressed -= OnReplayQuestion;
        if (_active)
        {
            _active = false;
            _input.PopLock("interrogation");
        }
    }

    public void Begin()
    {
        if (_active || _data == null) return;
        _active = true;
        _questionIndex = 0;
        _failedLater = false;
        NightEvents.SetRunning(false);
        _input.PushLock("interrogation");
        if (_director != null) _director.Stop();
        _panel.SetActive(true);
        _speaker.text = Loc.T(_data.SpeakerKey);
        UpdateHintText();
        ShowQuestion();
    }

    private void UpdateHintText()
    {
        if (_hint == null) return;
        string baseHint = Loc.T("#ui.choose") + "   " + Loc.T("#ui.interrogation_replay");
        _hint.text = HasMysteryMastery() ? Loc.T("#karakoncolos.mystery_ack") + "\n" + baseHint : baseHint;
    }

    private void OnReplayQuestion()
    {
        if (!_active || !_awaitingAnswer || _data == null || _questionIndex >= _data.Questions.Count) return;
        AudioClip voiceClip = _data.Questions[_questionIndex].ResolveVoice(out _);
        if (voiceClip != null && _director != null) _director.PlayAt("Door_Front", voiceClip, ProceduralSound.None, 1f);
    }

    private void ShowQuestion()
    {
        InterrogationQuestion q = _data.Questions[_questionIndex];
        AudioClip voiceClip = q.ResolveVoice(out string voiceLocale);
        bool showQuestionText = LocalizedAudio.ShouldShowVoiceSubtitle(voiceLocale, voiceClip != null);
        _question.gameObject.SetActive(showQuestionText);
        _question.text = showQuestionText ? Loc.T(q.PromptKey) : string.Empty;
        if (voiceClip != null && _director != null) _director.PlayAt("Door_Front", voiceClip, ProceduralSound.None, 1f);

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

    private static bool IsAvailable(InterrogationOption o)
    {
        if (string.IsNullOrEmpty(o.RequiredFlag)) return true;
        if (GameFlags.Has(o.RequiredFlag)) return true;

        // Mystery puzzles across earlier nights also unlock the final interrogation answers.
        switch (o.RequiredFlag)
        {
            case "clue_name":
                return GameFlags.Has("chest_open") && GameFlags.Has("tapes_played");
            case "clue_from":
                return GameFlags.Has("photo_complete");
            case "clue_to":
                return GameFlags.Has("clock_solved") && GameFlags.Has("note_Note_Well");
            default:
                return false;
        }
    }

    private static bool HasMysteryMastery() =>
        GameFlags.Has("mystery_mastered")
        || GameFlags.Has("all_cards_collected")
        || (GameFlags.Has("tapes_played") && GameFlags.Has("photo_complete"));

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

    private void OnUiNavigate(Vector2Int dir)
    {
        if (!_active || !_awaitingAnswer || dir.y == 0) return;
        StepSelection(dir.y < 0 ? 1 : -1);
    }

    private void StepSelection(int step)
    {
        InterrogationQuestion q = _data.Questions[_questionIndex];
        _selection = FirstAvailable(q, _selection + step, step);
        Refresh();
    }

    private void Update()
    {
        if (!_active || !_awaitingAnswer) return;
        float y = _input.MoveRaw.y;
        if (Mathf.Abs(y) < 0.6f || Time.unscaledTime - _lastNavTime < 0.25f) return;
        _lastNavTime = Time.unscaledTime;
        StepSelection(y < 0f ? 1 : -1);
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
            case AnswerOutcome.Self:
                Finish(_data.Self.TitleKey, _data.Self.BodyKey, true, "ENDING_DENIZ");
                yield break;
            case AnswerOutcome.Brother:
                if (HasMysteryMastery())
                    Finish("#end.yusuf_truth.title", "#end.yusuf_truth.body", true, "ENDING_YUSUF");
                else
                    Finish(_data.Brother.TitleKey, _data.Brother.BodyKey, true, "ENDING_YUSUF");
                yield break;
            case AnswerOutcome.Wrong:
                _failedLater = true;
                break;
        }

        _questionIndex++;
        if (_questionIndex < _data.Questions.Count) ShowQuestion();
        else if (_failedLater) Finish(_data.Comb.TitleKey, _data.Comb.BodyKey, false, "ENDING_COMB");
        else
        {
            if (!GameFlags.Has("answered_door_any")) SteamService.Unlock("SILENT_HOUSE");
            if (HasMysteryMastery())
                Finish("#end.good_true.title", "#end.good_true.body", true, "ENDING_GOOD");
            else
                Finish(_data.Good.TitleKey, _data.Good.BodyKey, true, "ENDING_GOOD");
        }
    }

    private void Finish(string titleKey, string bodyKey, bool resetProgress, string achievement)
    {
        SteamService.Unlock(achievement);
        _active = false;
        _panel.SetActive(false);
        _input.PopLock("interrogation");
        _ending.Trigger(titleKey, bodyKey, resetProgress);
    }
}
