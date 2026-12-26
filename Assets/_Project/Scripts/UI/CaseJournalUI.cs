using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>One line of the case file: shown once its story flag has been set.</summary>
[Serializable]
public class CaseEntry
{
    [Tooltip("q1, q2, q3 (the three big questions) or cards.")] public string Group;
    [Tooltip("GameFlags id that unlocks this entry (note_<asset name>, clue_*, card_*).")] public string Flag;
    [Tooltip("Optional bold title (localization key).")] public string TitleKey;
    [Tooltip("Text (localization key).")] public string BodyKey;
    [Tooltip("Optional spoiler-free hint localization key shown while this entry is still locked.")] public string HintKey;
    [Tooltip("First act in which the hint may be read. Earlier the entry is only a question mark.")] public int HintFromAct;
}

/// <summary>
/// The case file ("Dava Defteri"): clickable tab bar, scrollable entry list (zero overflow/overlap),
/// and spoiler-free mystery hints.
/// </summary>
public class CaseJournalUI : MonoBehaviour
{
    private const string LockOwner = "case_journal";

    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _tabBar;
    [SerializeField] private TMP_Text _heading;
    [SerializeField] private TMP_Text _body;
    [SerializeField] private string[] _groups = { "q1", "q2", "q3", "cards" };
    [SerializeField] private List<CaseEntry> _entries = new List<CaseEntry>();

    private readonly StringBuilder _sb = new StringBuilder();
    private readonly List<Button> _tabButtons = new List<Button>();
    private readonly List<TMP_Text> _tabButtonLabels = new List<TMP_Text>();
    private ScrollRect _scrollRect;
    private TMP_Text _closeBtnLabel;
    private LocText _footer;
    private bool _open;
    private int _tab;
    private int _known = -1;
    private int _toldInAct = -1;
    private float _pollTimer;
    private bool _restorePending;

    public bool IsOpen => _open;

    private void Awake()
    {
        EnsureCleanScrollAndTabs();
        if (_panel != null) _panel.SetActive(false);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (_input == null) return;
        _input.JournalPressed += OnJournalToggle;
        _input.UiNavigate += OnNavigate;
        _input.UiDigitPressed += OnDigitTab;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (_input == null) return;
        _input.JournalPressed -= OnJournalToggle;
        _input.UiNavigate -= OnNavigate;
        _input.UiDigitPressed -= OnDigitTab;
        if (_open || _restorePending) { _open = false; _restorePending = false; _input.PopLock(LockOwner); }
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _)
    {
        if (_closeBtnLabel != null) _closeBtnLabel.text = Loc.T("#ui.close");
        if (_open) Refresh();
    }

    private void OnDigitTab(int digit)
    {
        if (!_open) return;
        int idx = digit - 1;
        if (idx >= 0 && idx < _groups.Length) SetTab(idx);
    }

    private void Update()
    {
        // Vertical only: left and right stay with the page tabs.
        if (_open && (_input == null || !_input.HasLock(PauseMenu.LockOwner))) NoteReaderUI.ScrollWithPad(_scrollRect);

        _pollTimer -= Time.unscaledDeltaTime;
        if (_pollTimer <= 0f)
        {
            _pollTimer = 0.5f;
            int count = CountKnown();
            if (_known >= 0 && count > _known)
            {
                if (CaseJournalStation.Instance != null) CaseJournalStation.Instance.MarkUnread();
                FoleyBank.PlayInHands(Foley.PageTurn, 0.35f);
                // In words once an act; after that the sound and the lit journal say it.
                if (_hud != null && _toldInAct != NightEvents.CurrentAct)
                {
                    _toldInAct = NightEvents.CurrentAct;
                    _hud.ShowSubtitle(OpenAnywhere ? "#ui.journal_updated" : "#ui.journal_updated_station", 3.5f);
                }
            }
            _known = count;
        }
    }

    private void LateUpdate()
    {
        if (!_restorePending) return;
        _restorePending = false;
        if (_input != null) _input.PopLock(LockOwner);
    }

    private int CountKnown()
    {
        int n = 0;
        for (int i = 0; i < _entries.Count; i++) if (GameFlags.Has(_entries[i].Flag)) n++;
        return n;
    }

    /// <summary>
    /// False (the default when a <see cref="CaseJournalStation"/> exists): the journal is read at its table by
    /// the corridor phone, and the journal button only closes it or reminds the player where it is.
    /// </summary>
    private static bool OpenAnywhere => CaseJournalStation.Instance == null;

    private void OnJournalToggle()
    {
        if (_open) { Close(); return; }
        if (!_input.GameplayEnabled) return;
        if (OpenAnywhere) Open();
        else if (_hud != null) _hud.ShowSystemMessage("#ui.journal_at_phone", 3.5f);
    }

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || dir.x == 0) return;
        StepTab(dir.x > 0 ? 1 : -1);
    }

    public void StepTab(int step)
    {
        if (!_open || _groups == null || _groups.Length == 0) return;
        SetTab((_tab + step + _groups.Length) % _groups.Length);
    }

    public void SetTab(int index)
    {
        if (_groups == null || _groups.Length == 0) return;
        int tab = Mathf.Clamp(index, 0, _groups.Length - 1);
        if (_open && tab != _tab) FoleyBank.PlayInHands(Foley.PageTurn, 0.6f);
        _tab = tab;
        Refresh();
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
    }

    public void Open()
    {
        if (_open || _panel == null) return;
        _open = true;
        _restorePending = false;
        FoleyBank.PlayInHands(Foley.BookOpen, 0.8f);
        _panel.SetActive(true);
        if (_input != null) _input.PushLock(LockOwner, Close);
        if (_input != null && _footer != null) _footer.SetKey(Loc.ForDevice("#case.footer", _input.ActiveDevice));
        if (_closeBtnLabel != null) _closeBtnLabel.text = Loc.T("#ui.close");
        Refresh();
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;
        FoleyBank.PlayInHands(Foley.BookClose, 0.7f);
        if (_panel != null) _panel.SetActive(false);
        _restorePending = true;
    }

    public void ForceClose()
    {
        if (!_open && !_restorePending) return;
        _open = false;
        _restorePending = false;
        if (_panel != null) _panel.SetActive(false);
        if (_input != null) _input.PopLock(LockOwner);
    }

    private void EnsureCleanScrollAndTabs()
    {
        if (_panel == null || _body == null) return;
        TMP_FontAsset font = _body.font;

        // Clean centered dark frame
        Transform panelTr = _panel.transform;
        if (_tabBar != null) _tabBar.gameObject.SetActive(false);

        // 1. Clickable Tab Bar at top (y = -58 from top)
        if (_panel.transform.Find("TabButtonsRow") == null)
        {
            GameObject row = new GameObject("TabButtonsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(panelTr, false);
            RectTransform rrt = row.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.12f, 1f);
            rrt.anchorMax = new Vector2(0.88f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0f, -34f);
            rrt.sizeDelta = new Vector2(0f, 52f);
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int t = 0; t < _groups.Length; t++)
            {
                int idx = t;
                GameObject btnGo = new GameObject("Tab_" + _groups[t], typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(row.transform, false);
                btnGo.GetComponent<Image>().color = new Color(0.12f, 0.11f, 0.10f, 0.92f);
                Button b = btnGo.GetComponent<Button>();
                // Left / right already arrive through UiNavigate; EventSystem navigation would act on them too.
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => { SetTab(idx); ClearSelection(); });
                _tabButtons.Add(b);

                GameObject txtGo = new GameObject("Label", typeof(RectTransform));
                txtGo.transform.SetParent(btnGo.transform, false);
                TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.fontSize = 22f;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 15f;
                tmp.fontSizeMax = 22f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
                RectTransform lrt = tmp.rectTransform;
                lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(8f, 4f); lrt.offsetMax = new Vector2(-8f, -4f);
                _tabButtonLabels.Add(tmp);
            }
        }

        // 2. Heading pinned cleanly below TabBar (zero overlap!)
        if (_heading != null)
        {
            RectTransform hrt = _heading.rectTransform;
            hrt.anchorMin = new Vector2(0.12f, 1f);
            hrt.anchorMax = new Vector2(0.88f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -104f);
            hrt.sizeDelta = new Vector2(0f, 58f);
            _heading.fontSize = 32f;
            _heading.enableAutoSizing = true;
            _heading.fontSizeMin = 20f;
            _heading.fontSizeMax = 34f;
        }

        // 3. Scrollable viewport cleanly between Heading (-176) and Footer (+96)
        if (_body.GetComponentInParent<ScrollRect>() == null)
        {
            GameObject scrollGo = new GameObject("BodyScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(panelTr, false);
            RectTransform srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.12f, 0f);
            srt.anchorMax = new Vector2(0.88f, 1f);
            srt.offsetMin = new Vector2(0f, 96f);
            srt.offsetMax = new Vector2(0f, -176f);
            scrollGo.GetComponent<Image>().color = new Color(0.08f, 0.072f, 0.064f, 0.62f);

            GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            RectTransform crt = contentGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 20, 24);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _body.transform.SetParent(contentGo.transform, false);
            _body.enableAutoSizing = false;
            _body.fontSize = 25f;
            _body.lineSpacing = 8f;
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.overflowMode = TextOverflowModes.Overflow;
            ContentSizeFitter bsf = _body.gameObject.GetComponent<ContentSizeFitter>() ?? _body.gameObject.AddComponent<ContentSizeFitter>();
            bsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = srt;
            _scrollRect.content = crt;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 36f;
        }
        else
        {
            _scrollRect = _body.GetComponentInParent<ScrollRect>();
        }

        // 4. Footer cleanly pinned at bottom + clickable Close button on right
        Transform footerTr = panelTr.Find("Footer");
        if (footerTr != null)
        {
            RectTransform frt = footerTr.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(-100f, 28f);
            frt.sizeDelta = new Vector2(1100f, 48f);
            _footer = footerTr.GetComponent<LocText>();
        }

        if (panelTr.Find("CloseButton") == null)
        {
            GameObject closeGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(panelTr, false);
            RectTransform crt = closeGo.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.88f, 0f);
            crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(0f, 24f);
            crt.sizeDelta = new Vector2(180f, 52f);
            closeGo.GetComponent<Image>().color = new Color(0.18f, 0.14f, 0.11f, 0.95f);
            Button close = closeGo.GetComponent<Button>();
            close.navigation = new Navigation { mode = Navigation.Mode.None };
            close.onClick.AddListener(() => { Close(); ClearSelection(); });

            GameObject txtGo = new GameObject("Label", typeof(RectTransform));
            txtGo.transform.SetParent(closeGo.transform, false);
            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = Loc.T("#ui.close");
            _closeBtnLabel = tmp;
            tmp.fontSize = 22f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.88f, 0.72f);
            tmp.raycastTarget = false;
            RectTransform trt = tmp.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        }
    }

    private static void ClearSelection()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Refresh()
    {
        string group = _groups[_tab];
        for (int t = 0; t < _tabButtonLabels.Count && t < _groups.Length; t++)
        {
            bool active = t == _tab;
            string label = Loc.T("#case.short." + _groups[t]);
            _tabButtonLabels[t].text = "[" + (t + 1) + "] " + label;
            _tabButtonLabels[t].color = active ? new Color(0.96f, 0.78f, 0.44f) : new Color(0.70f, 0.67f, 0.62f);
            Image img = _tabButtons[t].GetComponent<Image>();
            if (img != null) img.color = active ? new Color(0.24f, 0.18f, 0.12f, 0.98f) : new Color(0.11f, 0.10f, 0.10f, 0.85f);
        }

        if (_heading != null) _heading.text = Loc.T("#case.tab." + group);
        _sb.Clear();
        int found = 0, total = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            CaseEntry e = _entries[i];
            if (e.Group != group) continue;
            total++;
            if (!GameFlags.Has(e.Flag))
            {
                if (!string.IsNullOrEmpty(e.HintKey) && NightEvents.CurrentAct >= e.HintFromAct)
                    _sb.Append("<color=#9C927E>• ? — <i>").Append(Loc.T(e.HintKey)).Append("</i></color>\n\n");
                else
                    _sb.Append("<color=#6c6a66>• ?</color>\n\n");
                continue;
            }
            found++;
            if (!string.IsNullOrEmpty(e.TitleKey)) _sb.Append("<color=#E6C580><b>").Append(Loc.T(e.TitleKey)).Append("</b></color>\n");
            _sb.Append(Loc.T(e.BodyKey)).Append("\n\n");
        }
        _sb.Append("<color=#8a867e>").Append(found).Append(" / ").Append(total).Append("</color>");
        if (_body != null) _body.text = _sb.ToString();
        if (_scrollRect != null && _scrollRect.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollRect.content);
        else if (_body != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_body.rectTransform);
    }
}
