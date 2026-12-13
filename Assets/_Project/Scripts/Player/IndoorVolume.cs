using UnityEngine;

/// <summary>
/// Marks a sheltered space (house, barn, cellar) with a box. <see cref="ColdSystem"/> polls these boxes:
/// inside any of them the normal stove rules apply, outside all of them the yard cold applies.
/// Polling (instead of trigger enter/exit events) keeps it correct after teleports and scene restores.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class IndoorVolume : MonoBehaviour
{
    private BoxCollider _box;

    private void Awake() => _box = GetComponent<BoxCollider>();

    public bool Contains(Vector3 worldPoint) => _box.bounds.Contains(worldPoint);
}
