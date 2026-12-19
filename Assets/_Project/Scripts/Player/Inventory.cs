using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Item inventory with stack counts and automatic persistence via <see cref="SaveSystem"/>.</summary>
public class Inventory : MonoBehaviour
{
    [SerializeField] private List<ItemData> _catalog = new List<ItemData>();

    private readonly List<ItemData> _items = new List<ItemData>();
    private readonly Dictionary<ItemData, int> _counts = new Dictionary<ItemData, int>();
    private bool _restoring;

    public IReadOnlyList<ItemData> Items => _items;

    public event Action<ItemData> ItemAdded;
    public event Action<ItemData> ItemRemoved;

    private void Start()
    {
        RestoreSavedItems();
        InventoryHudUI.AttachTo(this);
    }

    public bool Has(ItemData item) => Count(item) > 0;

    public int Count(ItemData item)
    {
        int c;
        return item != null && _counts.TryGetValue(item, out c) ? c : 0;
    }

    public void Add(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return;
        if (!_counts.ContainsKey(item))
        {
            _counts[item] = 0;
            _items.Add(item);
        }
        _counts[item] += amount;
        if (!_restoring) Persist();
        ItemAdded?.Invoke(item);
    }

    public bool Remove(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0 || Count(item) < amount) return false;
        _counts[item] -= amount;
        if (_counts[item] <= 0)
        {
            _counts.Remove(item);
            _items.Remove(item);
        }
        if (!_restoring) Persist();
        ItemRemoved?.Invoke(item);
        return true;
    }

    private void Persist()
    {
        List<string> ids = new List<string>();
        for (int i = 0; i < _items.Count; i++)
        {
            ItemData item = _items[i];
            int count = Count(item);
            for (int k = 0; k < count; k++) ids.Add(item.name);
        }
        SaveSystem.SaveInventoryIds(ids);
    }

    private void RestoreSavedItems()
    {
        IReadOnlyList<string> saved = SaveSystem.SavedInventoryIds;
        if (saved == null || saved.Count == 0 || _catalog == null || _catalog.Count == 0) return;
        _restoring = true;
        for (int i = 0; i < saved.Count; i++)
        {
            string id = saved[i];
            for (int c = 0; c < _catalog.Count; c++)
            {
                if (_catalog[c] != null && _catalog[c].name == id)
                {
                    Add(_catalog[c], 1);
                    break;
                }
            }
        }
        _restoring = false;
    }
}
