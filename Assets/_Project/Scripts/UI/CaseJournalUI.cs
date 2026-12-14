using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>One line of the case file: shown once its story flag has been set.</summary>
[Serializable]
public class CaseEntry
{
    [Tooltip("q1, q2, q3 (the three big questions) or cards.")] public string Group;
    [Tooltip("GameFlags id that unlocks this entry (note_<asset name>, clue_*, card_*).")] public string Flag;
    [Tooltip("Optional bold title (localization key).")] public string TitleKey;
    [Tooltip("Text (localization key).")] public string BodyKey;
    [Tooltip("Optional spoiler-free hint localization key shown while this entry is still locked.")] public string HintKey;
}

/// <summary>
/// The case file ("Dava Defteri"): the three big questions of the mystery and a card collection.
/// Uses centralized <see cref="PlayerInputReader"/> UI events and lock stack.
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
    private bool _open;
    private int _tab;
    private int _known = -1;
    private float _pollTimer;
    private bool _restorePending;

    public bool IsOpen => _open;

    private void Awake() => _panel.SetActive(false);

    private void OnEnable()
    {
        if (_input == null) return;
        _input.JournalPressed += OnJournalToggle;
        _input.UiNavigate += OnNavigate;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.JournalPressed -= OnJournalToggle;
        _input.UiNavigate -= OnNavigate;
        if (_open) { _open = false; _input.PopLock(LockOwner); }
    }

    private void Update()
    {
        _pollTimer -= Time.unscaledDeltaTime;
        if (_pollTimer <= 0f)
        {
            _pollTimer = 0.5f;
            int count = CountKnown();
            if (_known >= 0 && count > _known && _hud != null) _hud.ShowSubtitle("#ui.journal_updated", 3.5f);
            _known = count;
        }
    }

    private void LateUpdate()
    {
        if (!_restorePending) return;
        _restorePending = false;
        _input.PopLock(LockOwner);
    }

    private int CountKnown()
    {
        int n = 0;
        for (int i = 0; i < _entries.Count; i++) if (GameFlags.Has(_entries[i].Flag)) n++;
        return n;
    }

    private void OnJournalToggle()
    {
        if (_open) Close();
        else if (_input.GameplayEnabled) Open();
    }

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || dir.x == 0) return;
        StepTab(dir.x > 0 ? 1 : -1);
    }

    /// <summary>Switches journal tab by <paramref name="step"/> (also callable by touch UI buttons).</summary>
    public void StepTab(int step)
    {
        if (!_open || _groups == null || _groups.Length == 0) return;
        _tab = (_tab + step + _groups.Length) % _groups.Length;
        Refresh();
    }

    public void Open()
    {
        if (_open) return;
        _open = true;
        _panel.SetActive(true);
        _input.PushLock(LockOwner, Close);
        Refresh();
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;
        _panel.SetActive(false);
        _restorePending = true;
    }

    private void Refresh()
    {
        string group = _groups[_tab];
        if (_tabBar != null)
        {
            _sb.Clear();
            for (int t = 0; t < _groups.Length; t++)
            {
                if (t > 0) _sb.Append("   <color=#5A554E>\u00B7</color>   ");
                string label = Loc.T("#case.short." + _groups[t]);
                if (t == _tab) _sb.Append("<color=#E6B86A><b>[").Append(t + 1).Append("] ").Append(label).Append("</b></color>");
                else _sb.Append("<color=#8A867E>[").Append(t + 1).Append("] ").Append(label).Append("</color>");
            }
            _tabBar.text = _sb.ToString();
        }
        _heading.text = Loc.T("#case.tab." + group);
        _sb.Clear();
        int found = 0, total = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            CaseEntry e = _entries[i];
            if (e.Group != group) continue;
            total++;
            if (!GameFlags.Has(e.Flag))
            {
                if (!string.IsNullOrEmpty(e.HintKey))
                    _sb.Append("<color=#9C927E>- ? -  <i>").Append(Loc.T(e.HintKey)).Append("</i></color>\n");
                else
                    _sb.Append("<color=#6c6a66>- ? -</color>\n");
                continue;
            }
            found++;
            if (!string.IsNullOrEmpty(e.TitleKey)) _sb.Append("<b>").Append(Loc.T(e.TitleKey)).Append("</b>  ");
            _sb.Append(Loc.T(e.BodyKey)).Append("\n\n");
        }
        _sb.Append("\n<color=#8a867e>").Append(found).Append(" / ").Append(total).Append("</color>");
        _body.text = _sb.ToString();
    }
}
