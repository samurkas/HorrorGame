using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Item inventory with stack counts (keys and notes count as 1, wood can stack).</summary>
public class Inventory : MonoBehaviour
{
    private readonly List<ItemData> _items = new List<ItemData>();
    private readonly Dictionary<ItemData, int> _counts = new Dictionary<ItemData, int>();

    /// <summary>Distinct items the player carries.</summary>
    public IReadOnlyList<ItemData> Items => _items;

    public event Action<ItemData> ItemAdded;
    public event Action<ItemData> ItemRemoved;

    private void Start()
    {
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
        ItemAdded?.Invoke(item);
    }

    public bool Remove(ItemData item, int amount = 1)
    {
        if (Count(item) < amount) return false;
        _counts[item] -= amount;
        if (_counts[item] <= 0)
        {
            _counts.Remove(item);
            _items.Remove(item);
        }
        ItemRemoved?.Invoke(item);
        return true;
    }
}
