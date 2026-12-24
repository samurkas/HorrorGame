using UnityEngine;

/// <summary>
/// A readable note / notebook page. Text lives in the asset, not in code.
/// Phase 3 moves these strings into Unity Localization tables.
/// </summary>
[CreateAssetMenu(menuName = "Zemheri/Note", fileName = "Note_")]
public class NoteData : ScriptableObject
{
    [SerializeField] private string _title;
    [SerializeField, TextArea(6, 20)] private string _body;
    // Optional picture shown above the text; the uv rect picks the part of the texture to show.
    [SerializeField] private Texture2D _picture;
    [SerializeField] private Rect _pictureUv = new Rect(0f, 0f, 1f, 1f);

    public string Title => _title;
    public string Body => _body;
    public Texture2D Picture => _picture;
    public Rect PictureUv => _pictureUv;
}
