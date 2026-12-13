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

    public string Title => _title;
    public string Body => _body;
}
