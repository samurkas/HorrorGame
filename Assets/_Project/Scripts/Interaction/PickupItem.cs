using System.Collections;
using UnityEngine;

/// <summary>An item in the world that goes into the player's inventory when used. It flies to the player's hands.</summary>
public class PickupItem : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData _item;
    [SerializeField] private string _promptPrefix = "#ui.take";
    [SerializeField] private float _flyTime = 0.28f;

    private bool _taken;

    public string GetPrompt() => _taken ? string.Empty : (_item != null ? Loc.T(_promptPrefix) + " " + Loc.T(_item.DisplayName) : Loc.T(_promptPrefix));

    public void Interact(PlayerInteractor interactor)
    {
        if (_taken || _item == null || interactor.Inventory == null) return;
        _taken = true;
        interactor.Inventory.Add(_item);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        StartCoroutine(FlyTo(interactor.transform));
    }

    // Arcs toward the player's chest while shrinking, then disappears.
    private IEnumerator FlyTo(Transform player)
    {
        Vector3 start = transform.position;
        Vector3 startScale = transform.localScale;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / _flyTime;
            float e = t * t;                                           // accelerate toward the hands
            Vector3 end = player.position + Vector3.up * 1.1f + player.forward * 0.25f;
            transform.position = Vector3.Lerp(start, end, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.12f;
            transform.localScale = startScale * Mathf.Lerp(1f, 0.2f, e);
            yield return null;
        }
        Destroy(gameObject);
    }
}
