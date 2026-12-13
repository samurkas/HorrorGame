using UnityEngine;

/// <summary>A note / notebook page lying in the world. Opens the reader panel when used.</summary>
public class NoteInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private NoteData _note;
    [SerializeField] private NoteReaderUI _reader;
    [SerializeField] private string _prompt = "#ui.read";

    public string GetPrompt() => _prompt;

    public void Interact(PlayerInteractor interactor)
    {
        if (_note != null && _reader != null) _reader.Show(_note);
    }
}
