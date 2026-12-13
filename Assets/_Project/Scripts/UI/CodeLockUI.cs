using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Four-digit code entry. Type digits, or Up/Down change the selected digit and Left/Right move;
/// Enter (gamepad A) confirms, Cancel closes. Locks player control while open.
/// </summary>
public class CodeLockUI : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _digits;

    private readonly int[] _d = new int[4];
    private readonly StringBuilder _sb = new StringBuilder();
    private CodeLock _lock;
    private int _pos;
    private bool _open, _restore;
    private int _openedFrame;

    private void Awake() => _panel.SetActive(false);
    private void OnEnable() => _input.CancelPressed += Close;
    private void OnDisable() => _input.CancelPressed -= Close;

    public void Open(CodeLock l)
    {
        _lock = l;
        for (int i = 0; i < 4; i++) _d[i] = 0;
        _pos = 0;
        _title.text = Loc.T(l.TitleKey);
        _open = true;
        _openedFrame = Time.frameCount;
        _panel.SetActive(true);
        _input.GameplayEnabled = false;
        Draw();
    }

    private void Close()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _open = false;
        _panel.SetActive(false);
        _restore = true;
    }

    private void LateUpdate()
    {
        if (!_restore) return;
        _restore = false;
        _input.GameplayEnabled = true;
    }

    private void Update()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool changed = false;
        if (kb != null)
        {
            for (int n = 0; n < 10; n++)
            {
                if (kb[(Key)((int)Key.Digit0 + n)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad0 + n)].wasPressedThisFrame)
                {
                    _d[_pos] = n; _pos = Mathf.Min(3, _pos + 1); changed = true;
                }
            }
            if (kb.upArrowKey.wasPressedThisFrame) { _d[_pos] = (_d[_pos] + 1) % 10; changed = true; }
            if (kb.downArrowKey.wasPressedThisFrame) { _d[_pos] = (_d[_pos] + 9) % 10; changed = true; }
            if (kb.rightArrowKey.wasPressedThisFrame) { _pos = Mathf.Min(3, _pos + 1); changed = true; }
            if (kb.leftArrowKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { _pos = Mathf.Max(0, _pos - 1); changed = true; }
        }
        if (pad != null)
        {
            if (pad.dpad.up.wasPressedThisFrame) { _d[_pos] = (_d[_pos] + 1) % 10; changed = true; }
            if (pad.dpad.down.wasPressedThisFrame) { _d[_pos] = (_d[_pos] + 9) % 10; changed = true; }
            if (pad.dpad.right.wasPressedThisFrame) { _pos = Mathf.Min(3, _pos + 1); changed = true; }
            if (pad.dpad.left.wasPressedThisFrame) { _pos = Mathf.Max(0, _pos - 1); changed = true; }
        }
        if (changed) Draw();
        bool submit = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (submit) Submit();
    }

    private void Submit()
    {
        string entered = string.Concat(_d[0], _d[1], _d[2], _d[3]);
        if (entered == _lock.Code)
        {
            _lock.Solved();
            Close();
            if (_hud != null) _hud.ShowSubtitle("#ui.code_ok", 3f, true);
        }
        else
        {
            if (_hud != null) _hud.ShowSubtitle("#ui.code_wrong", 2.2f, true);
            for (int i = 0; i < 4; i++) _d[i] = 0;
            _pos = 0;
            Draw();
        }
    }

    private void Draw()
    {
        _sb.Clear();
        for (int i = 0; i < 4; i++)
        {
            if (i == _pos) _sb.Append("<color=#e6c870>[").Append(_d[i]).Append("]</color> ");
            else _sb.Append(" ").Append(_d[i]).Append("  ");
        }
        _digits.text = _sb.ToString();
    }
}
