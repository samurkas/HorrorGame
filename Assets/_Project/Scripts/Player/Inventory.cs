using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Minimal item inventory: a set of ItemData the player is carrying.</summary>
public class Inventory : MonoBehaviour
{
    private readonly List<ItemData> _items = new List<ItemData>();

    public IReadOnlyList<ItemData> Items => _items;

    public event Action<ItemData> ItemAdded;
    public event Action<ItemData> ItemRemoved;

    public bool Has(ItemData item) => item != null && _items.Contains(item);

    public void Add(ItemData item)
    {
        if (item == null || _items.Contains(item)) return;
        _items.Add(item);
        ItemAdded?.Invoke(item);
    }

    public bool Remove(ItemData item)
    {
        if (!_items.Remove(item)) return false;
        ItemRemoved?.Invoke(item);
        return true;
    }
}
