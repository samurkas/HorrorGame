using UnityEngine;

/// <summary>Data for a pickable item (key, comb, matches...). Designers create these as assets.</summary>
[CreateAssetMenu(menuName = "Zemheri/Item", fileName = "Item_")]
public class ItemData : ScriptableObject
{
    [SerializeField] private string _id;
    [SerializeField] private string _displayName;
    [SerializeField, TextArea] private string _description;
    [SerializeField] private Sprite _icon;

    public string Id => string.IsNullOrEmpty(_id) ? name : _id;
    public string DisplayName => _displayName;
    public string Description => _description;
    public Sprite Icon => _icon;
}
