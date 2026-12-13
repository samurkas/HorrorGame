using TMPro;
using UnityEngine;

/// <summary>
/// Full-screen note reader. While open, player movement is locked; Interact or Cancel closes it.
/// Gameplay is re-enabled one frame after closing so the same key press cannot re-open the note.
/// </summary>
public class NoteReaderUI : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _body;
    [SerializeField] private TMP_Text _closeHint;

    private bool _open;
    private int _openedFrame;
    private bool _restorePending;

    public bool IsOpen => _open;

    private void Awake() => _panel.SetActive(false);

    private void OnEnable()
    {
        _input.InteractPressed += TryClose;
        _input.CancelPressed += TryClose;
    }

    private void OnDisable()
    {
        _input.InteractPressed -= TryClose;
        _input.CancelPressed -= TryClose;
    }

    public void Show(NoteData note)
    {
        _title.text = Loc.T(note.Title);
        _body.text = Loc.T(note.Body);
        if (_closeHint != null) _closeHint.text = "[E] " + Loc.T("#ui.close");
        _panel.SetActive(true);
        _open = true;
        _openedFrame = Time.frameCount;
        _input.GameplayEnabled = false;
    }

    private void TryClose()
    {
        if (!_open || Time.frameCount == _openedFrame) return;
        _open = false;
        _panel.SetActive(false);
        _restorePending = true;
    }

    private void LateUpdate()
    {
        if (!_restorePending) return;
        _restorePending = false;
        _input.GameplayEnabled = true;
    }
}
