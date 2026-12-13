using UnityEngine;

/// <summary>An item in the world that goes into the player's inventory when used.</summary>
public class PickupItem : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData _item;
    [SerializeField] private string _promptPrefix = "#ui.take";

    public string GetPrompt() => _item != null ? Loc.T(_promptPrefix) + " " + Loc.T(_item.DisplayName) : Loc.T(_promptPrefix);

    public void Interact(PlayerInteractor interactor)
    {
        if (_item == null || interactor.Inventory == null) return;
        interactor.Inventory.Add(_item);
        Destroy(gameObject);
    }
}
