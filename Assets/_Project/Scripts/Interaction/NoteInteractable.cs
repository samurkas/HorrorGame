using UnityEngine;

/// <summary>A note / notebook page lying in the world. Opens the reader panel when used.</summary>
public class NoteInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private NoteData _note;
    [SerializeField] private NoteReaderUI _reader;
    [SerializeField] private string _prompt = "#ui.read";
    [Tooltip("Story flag set the first time the note is read (clues for the final questions).")]
    [SerializeField] private string _flagOnRead;

    public string GetPrompt() => _prompt;

    public void Interact(PlayerInteractor interactor)
    {
        FoleyBank.PlayInHands(Foley.PaperOpen, 0.8f, ProceduralAudio.PaperTurn());
        if (_reader == null) _reader = FindAnyObjectByType<NoteReaderUI>(FindObjectsInactive.Include);
        if (_note != null && _reader != null) _reader.Show(_note);
        if (_note != null) GameFlags.Set("note_" + _note.name);   // feeds the case file
        GameFlags.Set(_flagOnRead);
    }
}
