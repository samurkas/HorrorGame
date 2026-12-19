using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Night 12 finale. The one at the door asks three questions; the player picks answers with
/// Move (up/down) and Interact. Options whose clue flag is missing show as "..." and cannot be chosen
/// (or stay hidden when marked HideWhenLocked). Own name or the brother's name end the game at once;
/// a wrong answer to the 2nd/3rd question is revealed only after all questions (the comb ending).
/// All correct = the good ending (with data-driven variants for mystery mastery and Hüsrev's sealed will).
/// </summary>
[NoAutoStaticsCleanup]
public class InterrogationSystem : MonoBehaviour
{
    public static bool IsDawnPlaying { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => IsDawnPlaying = false;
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

    [Header("Live 3D Finale Audio")]
    [SerializeField] private AudioClip _lungeStingClip;
    [SerializeField] private AudioClip _dawnCalmClip;

    private readonly List<int> _visibleOptionIndices = new List<int>();
    private Transform _figureDoor;
    private Vector3 _figureBasePos;
    private int _questionIndex;
    private int _selection;
    private bool _active;
    private bool _awaitingAnswer;
    private bool _failedLater;
    private float _lastNavTime;
    private float _acceptAfter;

    public bool IsActive => _active;
    public int QuestionIndex => _questionIndex;
    public int VisibleOptionCount => _visibleOptionIndices.Count;

    private bool _buttonsWired;
    private Image[] _optionBgs;

    private void Awake()
    {
        EnsureInteractiveOptions();
        if (_panel != null) _panel.SetActive(false);
    }

    private void EnsureInteractiveOptions()
    {
        if (_buttonsWired || _optionLabels == null || _optionLabels.Length == 0) return;
        _buttonsWired = true;
        _optionBgs = new Image[_optionLabels.Length];

        if (_question != null)
        {
            _question.enableAutoSizing = true;
            _question.fontSizeMin = 22f;
            _question.fontSizeMax = 34f;
            _question.textWrappingMode = TextWrappingModes.Normal;
        }
        if (_hint != null)
        {
            _hint.enableAutoSizing = true;
            _hint.fontSizeMin = 16f;
            _hint.fontSizeMax = 21f;
            _hint.textWrappingMode = TextWrappingModes.Normal;
        }

        for (int i = 0; i < _optionLabels.Length; i++)
        {
            TMP_Text lbl = _optionLabels[i];
            if (lbl == null) continue;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 18f;
            lbl.fontSizeMax = 26f;
            lbl.textWrappingMode = TextWrappingModes.Normal;

            Transform slotRoot = lbl.transform;
            Button btn = slotRoot.GetComponent<Button>();
            if (btn == null && slotRoot.parent != null && slotRoot.parent.GetComponent<Button>() != null)
            {
                slotRoot = slotRoot.parent;
                btn = slotRoot.GetComponent<Button>();
            }

            if (btn == null)
            {
                // Wrap inside a clean clickable row if the scene only has bare TMP_Text labels.
                Image bg = slotRoot.GetComponent<Image>();
                if (bg == null)
                {
                    GameObject row = new GameObject("OptionRow_" + i, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                    RectTransform lblRt = lbl.rectTransform;
                    row.transform.SetParent(lbl.transform.parent, false);
                    row.transform.SetSiblingIndex(lbl.transform.GetSiblingIndex());

                    RectTransform rrt = row.GetComponent<RectTransform>();
                    rrt.anchorMin = lblRt.anchorMin;
                    rrt.anchorMax = lblRt.anchorMax;
                    rrt.pivot = lblRt.pivot;
                    rrt.anchoredPosition = lblRt.anchoredPosition;
                    rrt.sizeDelta = new Vector2(Mathf.Max(lblRt.sizeDelta.x, 820f), Mathf.Max(lblRt.sizeDelta.y, 56f));

                    LayoutElement le = row.GetComponent<LayoutElement>();
                    le.preferredHeight = 58f;
                    le.minHeight = 50f;
                    le.flexibleWidth = 1f;

                    lbl.transform.SetParent(row.transform, false);
                    lblRt.anchorMin = Vector2.zero;
                    lblRt.anchorMax = Vector2.one;
                    lblRt.offsetMin = new Vector2(18f, 4f);
                    lblRt.offsetMax = new Vector2(-18f, -4f);
                    lbl.raycastTarget = false;

                    slotRoot = row.transform;
                    btn = row.GetComponent<Button>();
                }
                else
                {
                    btn = slotRoot.gameObject.AddComponent<Button>();
                }
            }

            Image slotBg = slotRoot.GetComponent<Image>();
            if (slotBg != null)
            {
                slotBg.color = new Color(0.10f, 0.09f, 0.08f, 0.72f);
                _optionBgs[i] = slotBg;
            }

            int capturedSlot = i;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                OnOptionClicked(capturedSlot);
            });

            OptionHover hover = slotRoot.GetComponent<OptionHover>();
            if (hover == null) hover = slotRoot.gameObject.AddComponent<OptionHover>();
            hover.Init(this, capturedSlot);
        }
    }

    private void OnOptionHovered(int slot)
    {
        if (!_active || !_awaitingAnswer || slot < 0 || slot >= _visibleOptionIndices.Count) return;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        if (!IsAvailable(q.Options[_visibleOptionIndices[slot]])) return;
        if (_selection != slot)
        {
            _selection = slot;
            Refresh();
        }
    }

    private void OnOptionClicked(int slot)
    {
        if (!_active || !_awaitingAnswer || slot < 0 || slot >= _visibleOptionIndices.Count) return;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        if (!IsAvailable(q.Options[_visibleOptionIndices[slot]])) return;
        _selection = slot;
        Refresh();
        if (Time.unscaledTime < _acceptAfter) return;
        OnConfirm();
    }

    private sealed class OptionHover : MonoBehaviour, IPointerEnterHandler
    {
        private InterrogationSystem _owner;
        private int _slot;
        public void Init(InterrogationSystem owner, int slot) { _owner = owner; _slot = slot; }
        public void OnPointerEnter(PointerEventData eventData) => _owner?.OnOptionHovered(_slot);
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
        IsDawnPlaying = false;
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
        if (_active || _data == null || _data.Questions == null || _data.Questions.Count == 0) return;
        EndingController.ForceCloseActiveModals();
        _active = true;
        _questionIndex = 0;
        _failedLater = false;
        NightEvents.SetRunning(false);
        if (_input != null) _input.PushLock("interrogation");
        if (_director != null) _director.Stop();
        if (_panel != null) _panel.SetActive(true);
        if (_speaker != null) _speaker.text = Loc.T(_data.SpeakerKey);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        PrepareLiveConfrontation();
        UpdateHintText();
        ShowQuestion();
    }

    private void PrepareLiveConfrontation()
    {
        if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == "Figure_Door" && t.gameObject.scene.IsValid()) { _figureDoor = t; break; }

        if (_figureDoor != null)
        {
            _figureDoor.gameObject.SetActive(true);
            _figureBasePos = _figureDoor.position;
            FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null)
            {
                // Aim player toward the open front door & lurking Karakoncolos silhouette in the snow
                Vector3 toFig = _figureDoor.position - fpc.transform.position;
                toFig.y = 0f;
                if (toFig.sqrMagnitude > 0.01f)
                    fpc.transform.rotation = Quaternion.LookRotation(toFig.normalized, Vector3.up);
                PlayerLook look = fpc.GetComponent<PlayerLook>();
                if (look != null) look.SetPitch(0f);
                Vector3 toPlayer = fpc.transform.position - _figureDoor.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                    _figureDoor.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
        }
    }

    private void AdvanceFigureForQuestion(int qIdx)
    {
        if (_figureDoor == null) return;
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc == null) return;
        Vector3 dir = fpc.transform.position - _figureBasePos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        float advance = Mathf.Clamp(qIdx * 0.55f, 0f, 1.35f);
        _figureDoor.position = _figureBasePos + dir.normalized * advance;
    }

    private void UpdateHintText()
    {
        if (_hint == null) return;
        string baseHint = Loc.T(Loc.ForDevice("#ui.choose"));
        if (PlayerInputReader.CurrentDevice != InputDeviceKind.Touch)   // touch answers are tapped; there is no replay control
            baseHint += "   " + Loc.T(Loc.ForDevice("#ui.interrogation_replay"));
        string ackKey = string.Empty;
        if (HasWillAndTag() && !string.IsNullOrEmpty(_data.WillAckKey))
            ackKey = _data.WillAckKey;
        else if (HasMysteryMastery() && !string.IsNullOrEmpty(_data.MysteryAckKey))
            ackKey = _data.MysteryAckKey;

        // Text-only creature lines (no audio clip) always display per LocalizedAudio rule.
        bool showAck = !string.IsNullOrEmpty(ackKey) && LocalizedAudio.ShouldShowVoiceSubtitle(string.Empty, false);
        _hint.text = showAck ? Loc.T(ackKey) + "\n" + baseHint : baseHint;
    }

    private void OnReplayQuestion()
    {
        if (!_active || !_awaitingAnswer || _data == null || _questionIndex >= _data.Questions.Count) return;
        AudioClip voiceClip = _data.Questions[_questionIndex].ResolveVoice(out _);
        if (voiceClip != null && _director != null) _director.PlayAt("Door_Front", voiceClip, ProceduralSound.None, 1f);
    }

    private void ShowQuestion()
    {
        AdvanceFigureForQuestion(_questionIndex);
        InterrogationQuestion q = _data.Questions[_questionIndex];
        AudioClip voiceClip = q.ResolveVoice(out string voiceLocale);
        bool showQuestionText = LocalizedAudio.ShouldShowVoiceSubtitle(voiceLocale, voiceClip != null);
        _question.gameObject.SetActive(showQuestionText);
        _question.text = showQuestionText ? Loc.T(q.PromptKey) : string.Empty;
        if (voiceClip != null && _director != null) _director.PlayAt("Door_Front", voiceClip, ProceduralSound.None, 1f);

        _visibleOptionIndices.Clear();
        for (int i = 0; i < q.Options.Count; i++)
        {
            InterrogationOption opt = q.Options[i];
            if (opt.HideWhenLocked && !IsAvailable(opt)) continue;
            if (_visibleOptionIndices.Count < _optionLabels.Length) _visibleOptionIndices.Add(i);
        }

        for (int slot = 0; slot < _optionLabels.Length; slot++)
        {
            bool has = slot < _visibleOptionIndices.Count;
            GameObject slotGo = GetOptionSlotObject(slot);
            if (slotGo != null) slotGo.SetActive(has);
            if (has)
            {
                InterrogationOption opt = q.Options[_visibleOptionIndices[slot]];
                bool avail = IsAvailable(opt);
                _optionLabels[slot].text = avail ? Loc.T(opt.TextKey) : Loc.T("#answer.locked");
                Button btn = slotGo != null ? slotGo.GetComponent<Button>() : null;
                if (btn != null) btn.interactable = avail;
            }
        }
        _selection = FirstAvailable(q, 0, 1);
        _acceptAfter = Time.unscaledTime + 0.85f;   // no accidental confirm from a leftover key press
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Refresh();
        _awaitingAnswer = true;
    }

    private GameObject GetOptionSlotObject(int slot)
    {
        if (_optionLabels == null || slot < 0 || slot >= _optionLabels.Length || _optionLabels[slot] == null) return null;
        Transform t = _optionLabels[slot].transform;
        if (t.parent != null && t.parent.GetComponent<Button>() != null) return t.parent.gameObject;
        return t.gameObject;
    }

    private bool IsAvailable(InterrogationOption o)
    {
        if (string.IsNullOrEmpty(o.RequiredFlag)) return true;
        if (GameFlags.Has(o.RequiredFlag)) return true;

        // Mystery puzzles, sealed notes, and burning the 7th comb also unlock final interrogation answers.
        switch (o.RequiredFlag)
        {
            case "clue_name":
                return (GameFlags.Has("chest_open") && GameFlags.Has("tapes_played")) || HasReadWill();
            case "clue_from":
                return GameFlags.Has("photo_complete") || GameFlags.Has("seventh_seal_broken");
            case "clue_to":
                return (GameFlags.Has("clock_solved") && GameFlags.Has("note_Note_Well")) || GameFlags.Has("seventh_seal_broken");
            case "read_last_will":
                return GameFlags.Has("note_Note_LastWill") || GameFlags.Has("seventh_seal_broken");
            case "read_yusuf_tag":
                return GameFlags.Has("note_Note_YusufNameTag") || GameFlags.Has("seventh_seal_broken");
            case "read_mirror_secret":
                return GameFlags.Has("note_Note_MirrorSecret");
            default:
                return false;
        }
    }

    private bool HasReadWill()
    {
        string flag = _data != null ? _data.WillRequiredFlag : string.Empty;
        return (!string.IsNullOrEmpty(flag) && GameFlags.Has(flag))
            || GameFlags.Has("note_Note_LastWill")
            || GameFlags.Has("seventh_seal_broken");
    }

    private static bool HasReadYusufTag() =>
        GameFlags.Has("read_yusuf_tag")
        || GameFlags.Has("note_Note_YusufNameTag")
        || GameFlags.Has("seventh_seal_broken");

    private bool HasWillAndTag() => (HasReadWill() && HasReadYusufTag()) || GameFlags.Has("seventh_seal_broken");

    private bool HasMysteryMastery() =>
        GameFlags.Has("mystery_mastered")
        || GameFlags.Has("all_cards_collected")
        || GameFlags.Has("sealed_truth_found")
        || GameFlags.Has("seventh_seal_broken")
        || (GameFlags.Has("combs_locked") && GameFlags.Has("kuymak_left"))
        || (GameFlags.Has("tapes_played") && GameFlags.Has("photo_complete"))
        || HasWillAndTag();

    private int FirstAvailable(InterrogationQuestion q, int from, int step)
    {
        int n = _visibleOptionIndices.Count;
        if (n == 0) return 0;
        for (int k = 0; k < n; k++)
        {
            int slot = ((from + k * step) % n + n) % n;
            if (IsAvailable(q.Options[_visibleOptionIndices[slot]])) return slot;
        }
        return 0;
    }

    private void Refresh()
    {
        for (int slot = 0; slot < _optionLabels.Length; slot++)
        {
            if (slot >= _visibleOptionIndices.Count) continue;
            bool sel = slot == _selection;
            _optionLabels[slot].color = sel ? _selected : _normal;
            if (_optionBgs != null && slot < _optionBgs.Length && _optionBgs[slot] != null)
            {
                _optionBgs[slot].color = sel
                    ? new Color(0.24f, 0.17f, 0.09f, 0.88f)
                    : new Color(0.09f, 0.08f, 0.08f, 0.68f);
            }
            string t = _optionLabels[slot].text;
            if (t.StartsWith("> ")) t = t.Substring(2);
            _optionLabels[slot].text = sel ? "> " + t : t;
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
        if (!_active || !_awaitingAnswer || _input == null) return;
        float y = _input.MoveRaw.y;
        if (Mathf.Abs(y) < 0.6f || Time.unscaledTime - _lastNavTime < 0.25f) return;
        _lastNavTime = Time.unscaledTime;
        StepSelection(y < 0f ? 1 : -1);
    }

    private void OnConfirm()
    {
        if (!_active || !_awaitingAnswer || Time.unscaledTime < _acceptAfter) return;
        if (_visibleOptionIndices.Count == 0 || _selection >= _visibleOptionIndices.Count) return;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        InterrogationOption chosen = q.Options[_visibleOptionIndices[_selection]];
        if (!IsAvailable(chosen)) return;
        _awaitingAnswer = false;
        StartCoroutine(Resolve(chosen));
    }

    private IEnumerator Resolve(InterrogationOption chosen)
    {
        if (!string.IsNullOrEmpty(chosen.FlagOnChoose))
            GameFlags.Set(chosen.FlagOnChoose);

        // Unvoiced reaction line always displays as text per LocalizedAudio subtitle rules.
        if (!string.IsNullOrEmpty(chosen.ReactionLineKey) && LocalizedAudio.ShouldShowVoiceSubtitle(string.Empty, false))
        {
            for (int i = 0; i < _optionLabels.Length; i++)
            {
                GameObject slotGo = GetOptionSlotObject(i);
                if (slotGo != null) slotGo.SetActive(false);
            }
            _question.gameObject.SetActive(true);
            _question.text = Loc.T(chosen.ReactionLineKey);
            yield return new WaitForSeconds(2.4f);
        }
        else
        {
            yield return new WaitForSeconds(0.6f);
        }

        switch (chosen.Outcome)
        {
            case AnswerOutcome.Self:
                yield return StartCoroutine(PlayLungeAttackRoutine());
                Finish(_data.Self.TitleKey, _data.Self.BodyKey, true, "ENDING_DENIZ");
                yield break;
            case AnswerOutcome.Brother:
                yield return StartCoroutine(PlayLungeAttackRoutine());
                if ((HasMysteryMastery() || HasWillAndTag()) && HasText(_data.BrotherTruth))
                    Finish(_data.BrotherTruth.TitleKey, _data.BrotherTruth.BodyKey, true, "ENDING_YUSUF");
                else
                    Finish(_data.Brother.TitleKey, _data.Brother.BodyKey, true, "ENDING_YUSUF");
                yield break;
            case AnswerOutcome.Wrong:
                _failedLater = true;
                break;
        }

        _questionIndex++;
        if (_questionIndex < _data.Questions.Count) ShowQuestion();
        else if (_failedLater)
        {
            yield return StartCoroutine(PlayLungeAttackRoutine());
            Finish(_data.Comb.TitleKey, _data.Comb.BodyKey, false, "ENDING_COMB");
        }
        else
        {
            if (!GameFlags.Has("answered_door_any")) SteamService.Unlock("SILENT_HOUSE");
            yield return StartCoroutine(PlayLiveDawnRoutine());
            if (HasWillAndTag() && HasText(_data.GoodWill))
            {
                SteamService.Unlock("ENDING_GOOD");
                Finish(_data.GoodWill.TitleKey, _data.GoodWill.BodyKey, true, "ENDING_GOOD_WILL");
            }
            else if (HasMysteryMastery() && HasText(_data.GoodTrue))
            {
                Finish(_data.GoodTrue.TitleKey, _data.GoodTrue.BodyKey, true, "ENDING_GOOD");
            }
            else
            {
                Finish(_data.Good.TitleKey, _data.Good.BodyKey, true, "ENDING_GOOD");
            }
        }
    }

    private IEnumerator PlayLungeAttackRoutine()
    {
        if (_panel != null) _panel.SetActive(false);
        AudioClip st = _lungeStingClip != null ? _lungeStingClip : ProceduralAudio.HorrorSting();
        Camera cam = Camera.main;
        if (st != null) AudioRouting.PlayOneShotAt(st, cam != null ? cam.transform.position : transform.position, AudioRouting.Bus.Sfx, 1.0f);
        Flashlight fl = FindAnyObjectByType<Flashlight>();
        if (fl != null) fl.FlickerIntensity = 1.0f;

        if (_figureDoor != null && cam != null)
        {
            Vector3 start = _figureDoor.position;
            Vector3 target = cam.transform.position - cam.transform.forward * 0.25f;
            target.y = start.y;
            float dur = 0.52f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                _figureDoor.position = Vector3.Lerp(start, target, k * k);
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
        }
        if (fl != null) fl.Suppress(2.0f);
    }

    private IEnumerator PlayLiveDawnRoutine()
    {
        IsDawnPlaying = true;
        if (_panel != null) _panel.SetActive(false);
        if (_dawnCalmClip != null)
            AudioRouting.PlayOneShotAt(_dawnCalmClip, Camera.main != null ? Camera.main.transform.position : transform.position, AudioRouting.Bus.Ambience, 0.92f);

        AmbientAudio amb = FindAnyObjectByType<AmbientAudio>();
        if (amb != null) amb.DuckForScare(8f);

        // Banish Karakoncolos back into the thawing snow & smoothly lift night into golden winter dawn!
        Vector3 figStart = _figureDoor != null ? _figureDoor.position : Vector3.zero;
        Vector3 figRetreat = figStart - (_figureDoor != null ? _figureDoor.forward * 7f : Vector3.forward * 7f);

        Light sun = RenderSettings.sun;
        Color startSunCol = sun != null ? sun.color : new Color(0.36f, 0.48f, 0.76f);
        float startSunInt = sun != null ? sun.intensity : 0.085f;
        Color startSky = RenderSettings.ambientSkyColor;
        Color startEq = RenderSettings.ambientEquatorColor;
        Color startFogCol = RenderSettings.fogColor;
        float startFogDens = RenderSettings.fogDensity;

        Color dawnSunCol = new Color(1.0f, 0.78f, 0.54f);
        Color dawnSky = new Color(0.42f, 0.48f, 0.62f);
        Color dawnEq = new Color(0.54f, 0.44f, 0.36f);
        Color dawnFog = new Color(0.46f, 0.42f, 0.44f);

        float dur = 5.0f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur);
            if (_figureDoor != null)
            {
                _figureDoor.position = Vector3.Lerp(figStart, figRetreat, k);
                if (k > 0.55f && _figureDoor.gameObject.activeSelf) _figureDoor.gameObject.SetActive(false);
            }
            if (sun != null)
            {
                sun.color = Color.Lerp(startSunCol, dawnSunCol, k);
                sun.intensity = Mathf.Lerp(startSunInt, 1.25f, k);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(startSky, dawnSky, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(startEq, dawnEq, k);
            RenderSettings.fogColor = Color.Lerp(startFogCol, dawnFog, k);
            RenderSettings.fogDensity = Mathf.Lerp(startFogDens, 0.008f, k);
            yield return null;
        }
    }

    private static bool HasText(InterrogationEndingText e) =>
        e != null && !string.IsNullOrEmpty(e.TitleKey) && !string.IsNullOrEmpty(e.BodyKey);

    private void Finish(string titleKey, string bodyKey, bool resetProgress, string achievement)
    {
        SteamService.Unlock(achievement);
        _active = false;
        IsDawnPlaying = false;
        if (_panel != null) _panel.SetActive(false);
        if (_input != null) _input.PopLock("interrogation");
        if (_ending != null) _ending.Trigger(titleKey, bodyKey, resetProgress);
    }
}
