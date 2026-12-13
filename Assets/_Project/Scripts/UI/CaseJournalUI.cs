using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>One line of the case file: shown once its story flag has been set.</summary>
[Serializable]
public class CaseEntry
{
    [Tooltip("q1, q2, q3 (the three big questions) or cards.")] public string Group;
    [Tooltip("GameFlags id that unlocks this entry (note_<asset name>, clue_*, card_*).")] public string Flag;
    [Tooltip("Optional bold title (localization key).")] public string TitleKey;
    [Tooltip("Text (localization key).")] public string BodyKey;
}

/// <summary>
/// The case file ("Dava Defteri"): the three big questions of the mystery and a card collection.
/// J (or gamepad Select) opens it, Left/Right switch tabs. Entries are data (see <see cref="CaseEntry"/>),
/// so new clues need no code. Shows a small toast when a new entry unlocks.
/// </summary>
public class CaseJournalUI : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private GameObject _panel;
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

    private void Awake() => _panel.SetActive(false);

    private void OnEnable() => _input.CancelPressed += OnCancel;
    private void OnDisable() => _input.CancelPressed -= OnCancel;

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool toggle = (kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
        if (toggle)
        {
            if (_open) Close();
            else if (_input.GameplayEnabled) Open();
        }
        if (_open)
        {
            int step = 0;
            if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) step = 1;
            if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) step = -1;
            if (pad != null && pad.dpad.right.wasPressedThisFrame) step = 1;
            if (pad != null && pad.dpad.left.wasPressedThisFrame) step = -1;
            if (step != 0) { _tab = (_tab + step + _groups.Length) % _groups.Length; Refresh(); }
        }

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
        _input.GameplayEnabled = true;
    }

    private int CountKnown()
    {
        int n = 0;
        for (int i = 0; i < _entries.Count; i++) if (GameFlags.Has(_entries[i].Flag)) n++;
        return n;
    }

    private void OnCancel()
    {
        if (_open) Close();
    }

    private void Open()
    {
        _open = true;
        _panel.SetActive(true);
        _input.GameplayEnabled = false;
        Refresh();
    }

    private void Close()
    {
        _open = false;
        _panel.SetActive(false);
        _restorePending = true;
    }

    private void Refresh()
    {
        string group = _groups[_tab];
        _heading.text = Loc.T("#case.tab." + group);
        _sb.Clear();
        int found = 0, total = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            CaseEntry e = _entries[i];
            if (e.Group != group) continue;
            total++;
            if (!GameFlags.Has(e.Flag)) { _sb.Append("<color=#6c6a66>- ? -</color>\n\n"); continue; }
            found++;
            if (!string.IsNullOrEmpty(e.TitleKey)) _sb.Append("<b>").Append(Loc.T(e.TitleKey)).Append("</b>  ");
            _sb.Append(Loc.T(e.BodyKey)).Append("\n\n");
        }
        _sb.Append("<color=#8a867e>").Append(found).Append(" / ").Append(total).Append("</color>");
        _body.text = _sb.ToString();
    }
}
