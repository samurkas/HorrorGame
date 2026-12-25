using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Interactive antique living-room wall clock (replaces plain keypad for WallClock!):
/// - Ticks steadily in 3D space until stopped at 03:00, then goes dead silent!
/// - Opens a real rotating hour/minute hand dial UI (mouse buttons + arrow/WASD keys).
/// - Setting 03:00 chimes 3 deep mechanical gongs, sets "clock_solved", and reveals the hidden crowbar!
/// </summary>
public class ClockDialUI : MonoBehaviour, IInteractable
{
    private const string LockOwner = "clock_dial";
    private const string TriedFlag = "lock_tried_clock";   // set after a wrong hour: only then is the riddle shown

    [SerializeField] private string _solvedFlag = "clock_solved";
    [SerializeField] private GameObject[] _reveal;
    [SerializeField] private AudioClip _tickLoopClip;
    [SerializeField] private AudioClip _gongClip;

    private AudioSource _tickSource;
    private PlayerInputReader _input;
    private HudMessages _hud;

    private GameObject _panel;
    private RectTransform _hourHand;
    private RectTransform _minuteHand;
    private TMP_Text _digitalReadout;
    private TMP_Text _titleLabel;
    private TMP_Text _hintLabel;
    private TMP_Text _btnHMinus, _btnHPlus, _btnMMinus, _btnMPlus, _btnStop, _btnClose;
    private bool _inputSubscribed;
    private float _lastClickSfxTime = -10f;

    private int _hour = 11;
    private int _minute = 30;
    private bool _open;
    private bool _restore;
    private int _openedFrame;

    private void Awake()
    {
        _tickSource = gameObject.AddComponent<AudioSource>();
        _tickSource.playOnAwake = false;
        _tickSource.loop = true;
        _tickSource.spatialBlend = 1f;
        _tickSource.minDistance = 1.2f;
        _tickSource.maxDistance = 11f;
        _tickSource.volume = 0.34f;
        AudioRouting.Route(_tickSource, AudioRouting.Bus.Sfx);
    }

    private void Start()
    {
        _input = FindAnyObjectByType<PlayerInputReader>();
        _hud = FindAnyObjectByType<HudMessages>();
        if (GameFlags.Has(_solvedFlag))
        {
            Reveal();
        }
        else if (_tickLoopClip != null)
        {
            _tickSource.clip = _tickLoopClip;
            _tickSource.Play();
        }
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        EnsureInputSubscribed();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (_input != null && _inputSubscribed)
        {
            _input.UiNavigate -= OnNavigate;
            _input.UiSubmitPressed -= OnSubmit;
            _inputSubscribed = false;
        }
        if (_input != null && (_open || _restore))
        {
            _open = false;
            _restore = false;
            _input.PopLock(LockOwner);
        }
    }

    private void EnsureInputSubscribed()
    {
        if (_input == null) _input = FindAnyObjectByType<PlayerInputReader>();
        if (_input == null || _inputSubscribed) return;
        _input.UiNavigate += OnNavigate;
        _input.UiSubmitPressed += OnSubmit;
        _inputSubscribed = true;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _) => RefreshLocalizedLabels();

    private void RefreshLocalizedLabels()
    {
        if (_titleLabel != null) _titleLabel.text = Loc.T("#lock.clock");
        if (_hintLabel != null) _hintLabel.text = GameFlags.Has(TriedFlag) ? Loc.T("#lock.hint.clock") : string.Empty;
        if (_btnHMinus != null) _btnHMinus.text = Loc.T("#ui.clock_h_minus");
        if (_btnHPlus != null) _btnHPlus.text = Loc.T("#ui.clock_h_plus");
        if (_btnMMinus != null) _btnMMinus.text = Loc.T("#ui.clock_m_minus");
        if (_btnMPlus != null) _btnMPlus.text = Loc.T("#ui.clock_m_plus");
        if (_btnStop != null) _btnStop.text = Loc.T("#ui.clock_stop_btn");
        if (_btnClose != null) _btnClose.text = Loc.T("#ui.close");
    }

    public string GetPrompt() => GameFlags.Has(_solvedFlag) ? string.Empty : "#lock.clock";

    public void Interact(PlayerInteractor interactor)
    {
        if (GameFlags.Has(_solvedFlag) || _open) return;
        // The hour is written in the pantry, and what lies behind the clock belongs to the barn: not in the first act.
        if (NightEvents.CurrentAct < 2)
        {
            FoleyBank.Play(Foley.ClockHand, transform.position, 0.7f, ProceduralAudio.SwitchClick());
            if (_hud != null) _hud.ShowSystemMessage("#lock.clock_early", 4.5f, true);
            return;
        }
        EnsureInputSubscribed();
        EnsureUi();
        if (_panel == null) return;

        _open = true;
        _restore = false;
        _openedFrame = Time.frameCount;
        _panel.SetActive(true);
        RefreshLocalizedLabels();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PushLock(LockOwner, Close);
        UpdateHands();
    }

    public void Close()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        CloseInternal();
    }

    private void CloseInternal()
    {
        if (!_open) return;
        _open = false;
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _restore = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restore) return;
        _open = false;
        _restore = false;
        if (_panel != null) _panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void LateUpdate()
    {
        if (!_restore) return;
        _restore = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        if (dir.x != 0) StepHour(dir.x > 0 ? 1 : -1);
        else if (dir.y != 0) StepMinute(dir.y > 0 ? 15 : -15);
    }

    private void OnSubmit()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        ConfirmTime();
    }

    public void StepHour(int delta)
    {
        _hour = (_hour + delta + 12) % 12;
        PlayDialClick(0.55f);
        UpdateHands();
    }

    public void StepMinute(int delta)
    {
        _minute = (_minute + delta + 60) % 60;
        PlayDialClick(0.45f);
        UpdateHands();
    }

    private void PlayDialClick(float vol)
    {
        if (Time.unscaledTime - _lastClickSfxTime < 0.08f) return;
        _lastClickSfxTime = Time.unscaledTime;
        FoleyBank.Play(Foley.ClockHand, transform.position, vol * 1.6f, ProceduralAudio.SwitchClick());
    }

    public void ConfirmTime()
    {
        if (!_open) return;
        // 03:00 (accepts 3:00 AM/PM)
        if ((_hour == 3) && _minute == 0)
        {
            GameFlags.Set(_solvedFlag);
            if (_tickSource != null && _tickSource.isPlaying) _tickSource.Stop();
            if (_gongClip != null) AudioRouting.PlayOneShotAt(_gongClip, transform.position, AudioRouting.Bus.Sfx, 0.96f);
            Reveal();
            CloseInternal();
            if (_hud != null) _hud.ShowSystemMessage("#sys.clock_stopped", 4.8f, true);
        }
        else
        {
            FoleyBank.Play(Foley.WoodKnockInside, transform.position, 0.55f, ProceduralAudio.Knock(1, 0.15f));
            if (_hud != null) _hud.ShowSubtitle("#ui.code_wrong", 2.2f, true);
            GameFlags.Set(TriedFlag);
            RefreshLocalizedLabels();
        }
    }

    private void UpdateHands()
    {
        if (_hourHand != null)
        {
            float hAngle = -((_hour % 12) * 30f + (_minute / 60f) * 30f);
            _hourHand.localRotation = Quaternion.Euler(0f, 0f, hAngle);
        }
        if (_minuteHand != null)
        {
            float mAngle = -(_minute * 6f);
            _minuteHand.localRotation = Quaternion.Euler(0f, 0f, mAngle);
        }
        if (_digitalReadout != null)
            // Analog dial: hour index 0 is the 12 o'clock position, so read it as 12, not 00.
            _digitalReadout.text = $"{(_hour == 0 ? 12 : _hour):00}:{_minute:00}";
    }

    private void Reveal()
    {
        if (_reveal == null) return;
        for (int i = 0; i < _reveal.Length; i++)
        {
            if (_reveal[i] == null) continue;
            PickupItem pick = _reveal[i].GetComponent<PickupItem>();
            if (pick != null && pick.AlreadyTakenInSave()) continue;
            _reveal[i].SetActive(true);
        }
    }

    private void EnsureUi()
    {
        if (_panel != null) return;
        GameObject hud = GameObject.Find("HUD");
        if (hud == null) return;
        TMP_FontAsset font = hud.GetComponentInChildren<TMP_Text>(true)?.font;

        _panel = new GameObject("ClockDialPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(hud.transform, false);
        // Keep modal below Subtitle / Fade / PauseMenu so feedback & endings stay visible above it.
        Transform subBg = hud.transform.Find("SubtitleBg");
        Transform fade = hud.transform.Find("Fade");
        if (subBg != null) _panel.transform.SetSiblingIndex(subBg.GetSiblingIndex());
        else if (fade != null) _panel.transform.SetSiblingIndex(fade.GetSiblingIndex());
        RectTransform prt = _panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
        _panel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.025f, 0.90f);

        GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(_panel.transform, false);
        RectTransform crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(680f, 700f);
        card.GetComponent<Image>().color = new Color(0.09f, 0.078f, 0.064f, 0.98f);
        card.GetComponent<Outline>().effectColor = new Color(0.65f, 0.50f, 0.28f, 0.7f);

        _titleLabel = MakeLabel(card.transform, "Title", font, 32f, new Vector2(0f, 295f), new Vector2(620f, 52f), new Color(0.95f, 0.84f, 0.58f));
        _hintLabel = MakeLabel(card.transform, "Hint", font, 20f, new Vector2(0f, 245f), new Vector2(620f, 44f), new Color(0.82f, 0.78f, 0.70f, 0.85f));

        // Vintage circular dial backdrop
        GameObject dial = new GameObject("DialFace", typeof(RectTransform), typeof(Image), typeof(Outline));
        dial.transform.SetParent(card.transform, false);
        RectTransform drt = dial.GetComponent<RectTransform>();
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
        drt.anchoredPosition = new Vector2(0f, 25f);
        drt.sizeDelta = new Vector2(310f, 310f);
        dial.GetComponent<Image>().color = new Color(0.84f, 0.79f, 0.68f, 1f);
        dial.GetComponent<Outline>().effectColor = new Color(0.26f, 0.17f, 0.09f, 1f);
        dial.GetComponent<Outline>().effectDistance = new Vector2(6f, -6f);

        // 12 hour markers
        string[] nums = { "12", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11" };
        for (int i = 0; i < 12; i++)
        {
            float ang = (90f - i * 30f) * Mathf.Deg2Rad;
            Vector2 p = new Vector2(Mathf.Cos(ang) * 124f, Mathf.Sin(ang) * 124f);
            TMP_Text nt = MakeLabel(dial.transform, "N_" + i, font, (i % 3 == 0) ? 26f : 18f, p, new Vector2(44f, 36f), new Color(0.12f, 0.09f, 0.07f));
            nt.text = nums[i];
        }

        // Hour & Minute rotating hands
        _hourHand = MakeHand(dial.transform, "HourHand", 10f, 88f, new Color(0.10f, 0.07f, 0.05f));
        _minuteHand = MakeHand(dial.transform, "MinuteHand", 6f, 122f, new Color(0.24f, 0.14f, 0.08f));
        GameObject pin = new GameObject("Pin", typeof(RectTransform), typeof(Image));
        pin.transform.SetParent(dial.transform, false);
        pin.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 18f);
        pin.GetComponent<Image>().color = new Color(0.65f, 0.48f, 0.20f);

        _digitalReadout = MakeLabel(card.transform, "Readout", font, 34f, new Vector2(0f, -162f), new Vector2(220f, 44f), new Color(0.96f, 0.86f, 0.60f));

        // Controls row
        _btnHMinus = MakeButton(card.transform, "HMinus", Loc.T("#ui.clock_h_minus"), font, new Vector2(-210f, -222f), new Vector2(126f, 46f), () => StepHour(-1));
        _btnHPlus = MakeButton(card.transform, "HPlus", Loc.T("#ui.clock_h_plus"), font, new Vector2(-72f, -222f), new Vector2(126f, 46f), () => StepHour(1));
        _btnMMinus = MakeButton(card.transform, "MMinus", Loc.T("#ui.clock_m_minus"), font, new Vector2(72f, -222f), new Vector2(126f, 46f), () => StepMinute(-15));
        _btnMPlus = MakeButton(card.transform, "MPlus", Loc.T("#ui.clock_m_plus"), font, new Vector2(210f, -222f), new Vector2(126f, 46f), () => StepMinute(15));

        _btnStop = MakeButton(card.transform, "Stop", Loc.T("#ui.clock_stop_btn"), font, new Vector2(-95f, -288f), new Vector2(210f, 50f), ConfirmTime);
        _btnClose = MakeButton(card.transform, "Close", Loc.T("#ui.close"), font, new Vector2(125f, -288f), new Vector2(150f, 50f), CloseInternal);

        _panel.SetActive(false);
    }

    private static RectTransform MakeHand(Transform parent, string name, float width, float height, Color col)
    {
        GameObject pivot = new GameObject(name, typeof(RectTransform));
        pivot.transform.SetParent(parent, false);
        RectTransform prt = pivot.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = Vector2.zero;

        GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(pivot.transform, false);
        RectTransform brt = bar.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.pivot = new Vector2(0.5f, 0.1f);
        brt.anchoredPosition = Vector2.zero;
        brt.sizeDelta = new Vector2(width, height);
        bar.GetComponent<Image>().color = col;
        return prt;
    }

    private static TMP_Text MakeLabel(Transform parent, string name, TMP_FontAsset font, float size, Vector2 pos, Vector2 sz, Color col)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        TMP_Text t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.color = col; t.raycastTarget = false;
        return t;
    }

    private static TMP_Text MakeButton(Transform parent, string id, string label, TMP_FontAsset font, Vector2 pos, Vector2 sz, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject("Btn_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = sz;
        go.GetComponent<Image>().color = new Color(0.22f, 0.17f, 0.12f, 0.96f);
        Button btn = go.GetComponent<Button>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() =>
        {
            onClick?.Invoke();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        });
        TMP_Text t = MakeLabel(go.transform, "Text", font, 21f, Vector2.zero, sz, new Color(0.96f, 0.90f, 0.78f));
        t.text = label;
        return t;
    }
}
