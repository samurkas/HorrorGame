using UnityEngine;

/// <summary>
/// Something readable: a page, a card, a cassette's label, a coat. The texts are localization keys; what it is made of and
/// whose hand it is in are filled in by NoteStyleBuilder.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Note", fileName = "Note_")]
public class NoteData : ScriptableObject
{
    [SerializeField] private string _title;
    [SerializeField, TextArea(6, 20)] private string _body;
    [SerializeField] private NoteSheet _sheet;
    [SerializeField] private NoteHand _hand;
    [Tooltip("Something drawn on the sheet above the writing.")]
    [SerializeField] private Texture2D _mark;
    // The picture of a photograph, drawing or card; the uv rect picks the part of the texture to show.
    [SerializeField] private Texture2D _picture;
    [SerializeField] private Rect _pictureUv = new Rect(0f, 0f, 1f, 1f);

    public string Title => _title;
    public string Body => _body;
    public NoteSheet Sheet => _sheet;
    public NoteHand Hand => _hand;
    public Texture2D Mark => _mark;
    public Texture2D Picture => _picture;
    public Rect PictureUv => _pictureUv;
}
