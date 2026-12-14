using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Four-digit code entry routed through <see cref="PlayerInputReader"/> UI events and lock stack.
/// Also exposes public touch-friendly methods for digit entry, stepping, submit, and close.
/// </summary>
public class CodeLockUI : MonoBehaviour
{
    private const string LockOwner = "code_lock";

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

    public bool IsOpen => _open;

    private void Awake() => _panel.SetActive(false);

    private void OnEnable()
    {
        if (_input == null) return;
        _input.UiDigitPressed += OnDigit;
        _input.UiNavigate += OnNavigate;
        _input.UiBackspacePressed += OnBackspace;
        _input.UiSubmitPressed += OnSubmit;
    }

    private void OnDisable()
    {
        if (_input == null) return;
        _input.UiDigitPressed -= OnDigit;
        _input.UiNavigate -= OnNavigate;
        _input.UiBackspacePressed -= OnBackspace;
        _input.UiSubmitPressed -= OnSubmit;
        if (_open) { _open = false; _input.PopLock(LockOwner); }
    }

    public void Open(CodeLock l)
    {
        _lock = l;
        for (int i = 0; i < 4; i++) _d[i] = 0;
        _pos = 0;
        _title.text = Loc.T(l.TitleKey);
        _open = true;
        _openedFrame = Time.frameCount;
        _panel.SetActive(true);
        _input.PushLock(LockOwner, Close);
        Draw();
    }

    public void Close()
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
        _input.PopLock(LockOwner);
    }

    public void EnterDigit(int n)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _d[_pos] = Mathf.Clamp(n, 0, 9);
        _pos = Mathf.Min(3, _pos + 1);
        Draw();
    }

    public void StepCurrentDigit(int delta)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _d[_pos] = (_d[_pos] + delta + 10) % 10;
        Draw();
    }

    public void MoveCursor(int delta)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _pos = Mathf.Clamp(_pos + delta, 0, 3);
        Draw();
    }

    private void OnDigit(int n) => EnterDigit(n);

    private void OnNavigate(Vector2Int dir)
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        if (dir.y != 0) StepCurrentDigit(dir.y > 0 ? 1 : -1);
        else if (dir.x != 0) MoveCursor(dir.x > 0 ? 1 : -1);
    }

    private void OnBackspace() => MoveCursor(-1);

    private void OnSubmit()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        Submit();
    }

    public void Submit()
    {
        if (!_open || _lock == null) return;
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
