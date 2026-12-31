using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The finale. The one at the door asks three questions; the player picks answers with Move (up/down)
/// and Interact. Options whose flag is missing show as "..." and cannot be chosen (or stay hidden when
/// marked HideWhenLocked). Each question presses: the longer the player hesitates, the closer it leans,
/// the darker it gets and the louder it breathes; running out of time on the first question counts as
/// answering "Deniz", on the second or third as a wrong answer. Whoever answered a borrowed voice during the night is
/// told so first and gets less time; whoever never answered it gets more (InterrogationData.KnowsVoice / SilentNight).
/// "Deniz" and "Yusuf" end the questions at once. Otherwise all three are asked: a wrong 2nd or 3rd
/// answer is the comb ending, "Husrev" with both right is the elder brother's, no name with both right
/// is the true one. <see cref="EndingEpilogue"/> plays the closing before the card; "Yusuf" has its own
/// short one here: the door slams, the lights go and the storm rises.
/// </summary>
[NoAutoStaticsCleanup]
public class InterrogationSystem : MonoBehaviour
{
    /// <summary>True while a finale closing owns the fog, the light and the pacing: other systems yield.</summary>
    public static bool IsDawnPlaying { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain() => IsDawnPlaying = false;

    [SerializeField] private InterrogationData _data;
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private ScareDirector _director;
    [SerializeField] private EndingController _ending;
    [SerializeField] private EndingEpilogue _epilogue;

    [Header("UI")]
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _speaker;
    [SerializeField] private TMP_Text _question;
    [SerializeField] private TMP_Text[] _optionLabels;
    [SerializeField] private TMP_Text _hint;
    [SerializeField, Tooltip("Full screen veil behind the text; it thickens while the player hesitates.")] private Image _dim;

    [SerializeField] private Color _normal = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color _selected = new Color(1f, 0.82f, 0.45f, 1f);

    [Header("Pressure")]
    [SerializeField, Tooltip("Used when the data sets no time of its own.")] private float _questionSeconds = 20f;
    [SerializeField, Tooltip("Time for each answer in story mode, times this.")] private float _storyModeTime = 1.6f;
    [SerializeField] private float _leanMetres = 0.7f;
    [SerializeField] private float _leanDegrees = 14f;
    [SerializeField] private Vector2 _dimAlpha = new Vector2(0.24f, 0.72f);

    [Header("Audio (all optional)")]
    [SerializeField] private AudioClip _breathClip;
    [SerializeField] private AudioClip _lungeStingClip;
    [SerializeField] private AudioClip _ironStrikeClip;

    private readonly List<int> _visibleOptionIndices = new List<int>();
    private Transform _figureDoor;
    private Vector3 _figureBasePos;
    private Vector3 _toPlayerDir = Vector3.forward;
    private int _questionIndex;
    private int _selection;
    private bool _active;
    private bool _awaitingAnswer;
    private bool _failedLater;
    private bool _saidHusrev;
    private float _lastNavTime;
    private float _acceptAfter;

    // Pressure state
    private bool _confronting;
    private float _elapsed;
    private float _pressure;
    private float _secondsToAnswer;
    private float _advance;
    private Color _ambientSky;
    private Color _ambientEquator;
    private Color _ambientGround;
    private Flashlight _flashlight;
    private TensionDirector _tension;
    private AudioSource _breathSource;
    private AudioSource _voiceSource;
    private HandsRig _hands;
    private EncounterActors _actors;
    private Vector3 _childPos;
    private Vector3 _childFacing;
    private float _climaxPressure;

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
        ReleasePressure();
        if (_tension != null) _tension.ClearInterrogationPressure();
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
        _saidHusrev = false;
        NightEvents.SetRunning(false);
        if (_input != null) _input.PushLock("interrogation");
        if (_director != null) _director.Stop();
        if (_panel != null) _panel.SetActive(true);
        if (_speaker != null) _speaker.text = Loc.T(_data.SpeakerKey);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        PrepareLiveConfrontation();
        StartPressure();
        UpdateHintText();
        StartCoroutine(Open());
    }

    // It has listened at the door all night. What it heard there decides how it begins.
    private IEnumerator Open()
    {
        InterrogationOpening opening = DoorVoiceSystem.ImitationKnowsVoice ? _data.KnowsVoice : _data.SilentNight;
        _secondsToAnswer = opening != null && opening.QuestionSeconds > 0f ? opening.QuestionSeconds : _questionSeconds;
        if (GameSettings.StoryMode) _secondsToAnswer *= _storyModeTime;
        if (opening != null && !string.IsNullOrEmpty(opening.LineKey))
        {
            _question.text = string.Empty;
            HideOptions();
            yield return new WaitForSeconds(0.9f);
            yield return SpeakLine(opening.LineKey, opening.Voice);
        }
        ShowQuestion();
    }

    private void PrepareLiveConfrontation()
    {
        if (HideSpot.IsPlayerHidden) HideSpot.ForceExit();
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.name == "Figure_Door" && t.gameObject.scene.IsValid()) { _figureDoor = t; break; }
        _actors = FindAnyObjectByType<EncounterActors>(FindObjectsInactive.Include);
        if (_figureDoor == null) return;

        _figureDoor.gameObject.SetActive(true);
        _figureBasePos = _figureDoor.position;

        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc == null) return;
        StepIntoView(fpc);

        // Aim the player at the open front door and the thing standing in the snow.
        Vector3 toFig = _figureBasePos - fpc.transform.position;
        toFig.y = 0f;
        if (toFig.sqrMagnitude > 0.01f)
        {
            fpc.transform.rotation = Quaternion.LookRotation(toFig.normalized, Vector3.up);
            _toPlayerDir = -toFig.normalized;
        }
        PlayerLook look = fpc.GetComponent<PlayerLook>();
        if (look != null) look.SetPitch(0f);

        // The child waits behind it, a step to the side so it can be seen.
        Vector3 back = -_toPlayerDir;
        _childPos = _figureBasePos + back * 1.7f + Vector3.Cross(Vector3.up, back) * 0.85f;
        _childFacing = fpc.transform.position - _childPos;
    }

    // The questions can start anywhere near the door: if a wall is in the way, stand the player in front of it.
    private void StepIntoView(FirstPersonController fpc)
    {
        Vector3 eye = fpc.transform.position + Vector3.up * 1.5f;
        Vector3 chest = _figureBasePos + Vector3.up * 1.4f;
        if (!Physics.Linecast(eye, chest, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)) return;
        if (hit.transform.IsChildOf(_figureDoor) || hit.transform.IsChildOf(fpc.transform)) return;

        CharacterController cc = fpc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        fpc.transform.position = HouseMap.ToWorld(new Vector3(3f, 0f, 1.6f)) + Vector3.up * 0.05f;
        if (cc != null) cc.enabled = true;
    }

    private void StartPressure()
    {
        _pressure = 0f;
        _advance = 0f;
        _climaxPressure = 0f;
        _ambientSky = RenderSettings.ambientSkyColor;
        _ambientEquator = RenderSettings.ambientEquatorColor;
        _ambientGround = RenderSettings.ambientGroundColor;
        _flashlight = FindAnyObjectByType<Flashlight>();
        _hands = FindAnyObjectByType<HandsRig>();
        if (_tension == null) _tension = FindAnyObjectByType<TensionDirector>();

        if (_breathSource == null) _breathSource = FinaleAudio.CreateSource(transform, "FinaleBreath", AudioRouting.Bus.Sfx, 1f, 0f);
        if (_voiceSource == null) _voiceSource = FinaleAudio.CreateSource(transform, "FinaleVoice", AudioRouting.Bus.Voice, 1f, 1f);
        _breathSource.clip = _breathClip != null ? _breathClip : ProceduralAudio.CloseBreath();
        _breathSource.loop = true;
        _breathSource.volume = 0f;
        _breathSource.Play();
        _confronting = true;
        if (_tension != null) _tension.SetInterrogationPressure(0f);
    }

    private void ReleasePressure()
    {
        if (!_confronting) return;
        _confronting = false;
        _climaxPressure = 0f;
        RenderSettings.ambientSkyColor = _ambientSky;
        RenderSettings.ambientEquatorColor = _ambientEquator;
        RenderSettings.ambientGroundColor = _ambientGround;
        if (_flashlight != null) _flashlight.SetFlickerSource("interrogation", 0f);
        if (_hands != null) _hands.SetFearSource("interrogation", 0f);
        if (_tension != null) _tension.ClearInterrogationPressure();
        if (_breathSource != null) _breathSource.Stop();
        SetDim(0f);
    }

    private void SetDim(float pressure)
    {
        if (_dim == null) return;
        Color c = _dim.color;
        c.a = Mathf.Lerp(_dimAlpha.x, _dimAlpha.y, pressure);
        _dim.color = c;
    }

    private void LateUpdate()
    {
        if (!_confronting) return;

        float target = Mathf.Min(_questionIndex * 0.4f, 0.8f);
        _advance = Mathf.MoveTowards(_advance, target, 0.6f * Time.deltaTime);
        if (_figureDoor != null)
        {
            Vector3 pos = _figureBasePos + _toPlayerDir * (_advance + _pressure * _leanMetres);
            _figureDoor.SetPositionAndRotation(pos,
                Quaternion.LookRotation(_toPlayerDir, Vector3.up) * Quaternion.Euler(_pressure * _leanDegrees, 0f, 0f));
            _breathSource.transform.position = pos + Vector3.up * 1.7f;
            _voiceSource.transform.position = pos + Vector3.up * 1.7f;
        }

        float light = Mathf.Lerp(1f, 0.35f, _pressure);
        RenderSettings.ambientSkyColor = _ambientSky * light;
        RenderSettings.ambientEquatorColor = _ambientEquator * light;
        RenderSettings.ambientGroundColor = _ambientGround * light;
        if (_flashlight != null) _flashlight.SetFlickerSource("interrogation", _pressure * 0.7f);
        if (_hands != null) _hands.SetFearSource("interrogation", Mathf.Lerp(0.35f, 0.9f, _pressure));
        SetDim(_pressure);
        if (_tension != null)
        {
            int count = _data != null && _data.Questions != null ? Mathf.Max(1, _data.Questions.Count) : 3;
            float questionStep = count > 1 ? Mathf.Clamp01((float)_questionIndex / (count - 1)) : 1f;
            float floor = Mathf.Lerp(0.44f, 0.80f, questionStep);
            float ceiling = Mathf.Lerp(0.74f, 1f, questionStep);
            float targetClimax = Mathf.Lerp(floor, ceiling, Mathf.SmoothStep(0f, 1f, _pressure));
            float rate = targetClimax > _climaxPressure ? 0.35f : 0.45f;
            _climaxPressure = Mathf.MoveTowards(_climaxPressure, targetClimax, rate * Time.deltaTime);
            _tension.SetInterrogationPressure(_climaxPressure);
        }
        _breathSource.volume = Mathf.Lerp(0.08f, 1f, _pressure) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
        _breathSource.pitch = Mathf.Lerp(0.9f, 1.15f, _pressure);

        // Kept up here because a stopping encounter hides every figure a frame after the questions start.
        if (_figureDoor != null && _actors != null && _actors.Has(EncounterActorId.Child) && !_actors.Get(EncounterActorId.Child).activeSelf)
            _actors.Show(EncounterActorId.Child, _childPos, _childFacing);
    }

    private void UpdateHintText()
    {
        if (_hint == null) return;
        string hint = Loc.T(Loc.ForDevice("#ui.choose"));
        if (PlayerInputReader.CurrentDevice != InputDeviceKind.Touch)   // touch answers are tapped; there is no replay control
            hint += "   " + Loc.T(Loc.ForDevice("#ui.interrogation_replay"));
        _hint.text = hint;
    }

    private void OnReplayQuestion()
    {
        if (!_active || !_awaitingAnswer || _data == null || _questionIndex >= _data.Questions.Count) return;
        SpeakQuestion(_data.Questions[_questionIndex].ResolveVoice(out _));
    }

    // Out of its own mouth, on the voice bus: the door is open, and turning effects down must not mute the questions.
    private void SpeakQuestion(AudioClip clip)
    {
        if (clip == null || _voiceSource == null) return;
        _voiceSource.Stop();
        _voiceSource.PlayOneShot(clip);
    }

    private void ShowQuestion()
    {
        InterrogationQuestion q = _data.Questions[_questionIndex];
        AudioClip voiceClip = q.ResolveVoice(out string voiceLocale);
        bool showQuestionText = LocalizedAudio.ShouldShowVoiceSubtitle(voiceLocale, voiceClip != null);
        _question.gameObject.SetActive(showQuestionText);
        _question.text = showQuestionText ? Loc.T(q.PromptKey) : string.Empty;
        SpeakQuestion(voiceClip);
        if (_hint != null) _hint.gameObject.SetActive(true);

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
        _selection = -1;   // nothing is pre-chosen: every answer here is final
        _elapsed = 0f;
        _acceptAfter = Time.unscaledTime + 0.85f;   // no accidental confirm from a leftover key press
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Refresh();
        _awaitingAnswer = true;
    }

    private void HideOptions()
    {
        for (int i = 0; i < _optionLabels.Length; i++)
        {
            GameObject slotGo = GetOptionSlotObject(i);
            if (slotGo != null) slotGo.SetActive(false);
        }
        if (_hint != null) _hint.gameObject.SetActive(false);
    }

    private GameObject GetOptionSlotObject(int slot)
    {
        if (_optionLabels == null || slot < 0 || slot >= _optionLabels.Length || _optionLabels[slot] == null) return null;
        Transform t = _optionLabels[slot].transform;
        if (t.parent != null && t.parent.GetComponent<Button>() != null) return t.parent.gameObject;
        return t.gameObject;
    }

    private static bool IsAvailable(InterrogationOption o) =>
        string.IsNullOrEmpty(o.RequiredFlag) || GameFlags.Has(o.RequiredFlag);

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
        int from = _selection < 0 ? (step > 0 ? 0 : _visibleOptionIndices.Count - 1) : _selection + step;
        _selection = FirstAvailable(q, from, step);
        Refresh();
    }

    private void Update()
    {
        if (!_confronting) return;
        float target = 0f;
        if (_awaitingAnswer && Time.unscaledTime >= _acceptAfter)
        {
            _elapsed += Time.deltaTime;
            target = Mathf.Clamp01(_elapsed / Mathf.Max(1f, _secondsToAnswer));
            if (_elapsed >= _secondsToAnswer)
            {
                _awaitingAnswer = false;
                StartCoroutine(Resolve(null));
                return;
            }
        }
        _pressure = Mathf.MoveTowards(_pressure, target, (target > _pressure ? 0.2f : 0.5f) * Time.deltaTime);

        if (!_awaitingAnswer || _input == null) return;
        float y = _input.MoveRaw.y;
        if (Mathf.Abs(y) < 0.6f || Time.unscaledTime - _lastNavTime < 0.25f) return;
        _lastNavTime = Time.unscaledTime;
        StepSelection(y < 0f ? 1 : -1);
    }

    private void OnConfirm()
    {
        if (!_active || !_awaitingAnswer || Time.unscaledTime < _acceptAfter) return;
        if (_selection < 0 || _selection >= _visibleOptionIndices.Count) return;
        InterrogationQuestion q = _data.Questions[_questionIndex];
        InterrogationOption chosen = q.Options[_visibleOptionIndices[_selection]];
        if (!IsAvailable(chosen)) return;
        _awaitingAnswer = false;
        StartCoroutine(Resolve(chosen));
    }

    /// <param name="chosen">Null when the time ran out.</param>
    private IEnumerator Resolve(InterrogationOption chosen)
    {
        AnswerOutcome outcome;
        if (chosen == null)
        {
            // Silence to the first question is heard as your own name; later it is simply a wrong answer.
            if (_questionIndex == 0) chosen = FindOption(AnswerOutcome.Self);
            outcome = _questionIndex == 0 ? AnswerOutcome.Self : AnswerOutcome.Wrong;
            PlaytestLog.Write("interrogation_timeout", NightEvents.CurrentAct, NightEvents.NightSeconds);
        }
        else outcome = chosen.Outcome;
        if (chosen != null && !string.IsNullOrEmpty(chosen.FlagOnChoose)) GameFlags.Set(chosen.FlagOnChoose);

        yield return Speak(chosen);

        switch (outcome)
        {
            case AnswerOutcome.Self:
                yield return Close(EpilogueKind.Stay);
                Finish(_data.Stay, true, "ENDING_DENIZ");
                yield break;
            case AnswerOutcome.Yusuf:
                yield return StormBreaks();
                Finish(_data.Yusuf, true, "ENDING_YUSUF");
                yield break;
            case AnswerOutcome.Husrev:
                _saidHusrev = true;
                break;
            case AnswerOutcome.Wrong:
                _failedLater = true;
                break;
        }

        _questionIndex++;
        if (_questionIndex < _data.Questions.Count)
        {
            ShowQuestion();
        }
        else if (_failedLater)
        {
            yield return PlayLungeAttackRoutine();
            Finish(_data.Comb, false, "ENDING_COMB");
        }
        else if (_saidHusrev)
        {
            yield return Close(EpilogueKind.Brother);
            Finish(_data.Brother, true, "ENDING_BROTHER");
        }
        else
        {
            if (!GameFlags.Has("answered_door_any")) SteamService.Unlock("SILENT_HOUSE");
            yield return Close(EpilogueKind.Kara);
            Finish(_data.Kara, true, "ENDING_GOOD");
        }
    }

    private InterrogationOption FindOption(AnswerOutcome outcome)
    {
        foreach (InterrogationQuestion q in _data.Questions)
            foreach (InterrogationOption o in q.Options)
                if (o.Outcome == outcome) return o;
        return null;
    }

    private IEnumerator Speak(InterrogationOption option)
    {
        HideOptions();
        if (option == null || string.IsNullOrEmpty(option.ReactionLineKey))
        {
            yield return new WaitForSeconds(0.6f);
            yield break;
        }

        yield return SpeakLine(option.ReactionLineKey, option.ReactionVoice);
    }

    private IEnumerator SpeakLine(string lineKey, FinaleVoice voice)
    {
        string locale = string.Empty;
        AudioClip clip = voice != null ? voice.Resolve(out locale) : null;
        bool show = LocalizedAudio.ShouldShowVoiceSubtitle(locale, clip != null);
        _question.gameObject.SetActive(show);
        _question.text = show ? Loc.T(lineKey) : string.Empty;
        if (clip != null && _voiceSource != null) _voiceSource.PlayOneShot(clip);
        yield return new WaitForSeconds(clip != null ? clip.length + 0.6f : 2.6f);
    }

    private IEnumerator Close(EpilogueKind kind)
    {
        ReleasePressure();
        if (_panel != null) _panel.SetActive(false);
        if (_epilogue == null) _epilogue = FindAnyObjectByType<EndingEpilogue>();
        if (_epilogue == null) yield break;

        IsDawnPlaying = true;
        if (_input != null)
        {
            _input.PushLock("ending");
            _input.PopLock("interrogation");
        }
        yield return _epilogue.Play(kind, _figureDoor != null ? _figureDoor.gameObject : null);
    }

    // "Yusuf": about three seconds of the house answering before the card. Nothing is restored: a reload follows.
    private IEnumerator StormBreaks()
    {
        ReleasePressure();
        if (_panel != null) _panel.SetActive(false);
        IsDawnPlaying = true;   // fog and light are this scene's now
        if (_input != null)
        {
            _input.PushLock("ending");
            _input.PopLock("interrogation");
        }

        Door front = null;
        foreach (Door door in FindObjectsByType<Door>(FindObjectsInactive.Include))
            if (door.name == "Door_Front") { front = door; break; }
        Vector3 at = front != null ? front.transform.position + Vector3.up : transform.position;
        if (front != null)
        {
            front.HoldOpen = false;
            front.SlamShut(9f);
        }
        AudioRouting.PlayOneShotAt(ProceduralAudio.Thump(), at, AudioRouting.Bus.Sfx, 1f, 3f, 30f);
        yield return new WaitForSeconds(0.45f);

        // Every lamp and the torch. The stove redraws its own light each frame: that fire stays.
        foreach (Light lamp in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (lamp.type == LightType.Directional) continue;
            if (lamp.TryGetComponent(out OilLampFlicker flicker)) flicker.SetExtinguished(true);
            lamp.intensity = 0f;
        }
        if (_flashlight != null) _flashlight.Suppress(10f);

        AmbientAudio ambient = FindAnyObjectByType<AmbientAudio>();
        if (ambient != null) ambient.Storm = 1f;
        AudioSource gale = FinaleAudio.CreateSource(transform, "FinaleGale", AudioRouting.Bus.Ambience, 0f, 1f);
        gale.clip = ProceduralAudio.Wind();
        gale.loop = true;
        gale.volume = 0f;
        gale.Play();

        Color sky = RenderSettings.ambientSkyColor;
        Color equator = RenderSettings.ambientEquatorColor;
        Color ground = RenderSettings.ambientGroundColor;
        float bus = AudioRouting.GetBusVolume(AudioRouting.Bus.Ambience);
        const float seconds = 3f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            gale.volume = Mathf.Lerp(0.15f, 1f, k) * bus;
            float light = Mathf.Lerp(0.4f, 0.08f, k);
            RenderSettings.ambientSkyColor = sky * light;
            RenderSettings.ambientEquatorColor = equator * light;
            RenderSettings.ambientGroundColor = ground * light;
            yield return null;
        }
    }

    private IEnumerator PlayLungeAttackRoutine()
    {
        ReleasePressure();
        if (_panel != null) _panel.SetActive(false);
        AudioClip st = _lungeStingClip != null ? _lungeStingClip : ProceduralAudio.HorrorSting();
        Camera cam = Camera.main;
        Vector3 at = cam != null ? cam.transform.position : transform.position;
        AudioRouting.PlayOneShotAt(st, at, AudioRouting.Bus.Sfx, 1.0f);
        Flashlight fl = FindAnyObjectByType<Flashlight>();
        if (fl != null) fl.FlickerIntensity = 1.0f;

        if (_figureDoor != null && cam != null)
        {
            MonsterPresence presence = _figureDoor.GetComponentInChildren<MonsterPresence>();
            if (presence != null) presence.Lunge();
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
        if (_ironStrikeClip != null) AudioRouting.PlayOneShotAt(_ironStrikeClip, at, AudioRouting.Bus.Sfx, 1.0f);
        if (fl != null) fl.Suppress(2.0f);
    }

    private void Finish(InterrogationEndingText ending, bool resetProgress, string achievement)
    {
        ReleasePressure();
        if (!string.IsNullOrEmpty(achievement)) SteamService.Unlock(achievement);
        _active = false;
        // IsDawnPlaying stays set after a closing, so fog and light do not snap back under the card;
        // the scene reload clears it (OnDisable).
        if (_panel != null) _panel.SetActive(false);
        if (_input != null) _input.PopLock("interrogation");
        if (_ending != null && ending != null) _ending.Trigger(ending.TitleKey, ending.BodyKey, resetProgress);
    }
}
