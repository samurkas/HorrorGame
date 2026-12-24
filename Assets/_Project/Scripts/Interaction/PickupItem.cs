using System.Collections;
using UnityEngine;

/// <summary>An item in the world that goes into the player's inventory when used. Persists taken state.</summary>
public class PickupItem : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData _item;
    [SerializeField] private string _promptPrefix = "#ui.take";
    [SerializeField] private float _flyTime = 0.26f;

    private bool _taken;

    private string TakenFlag => "picked_" + gameObject.name;

    public bool AlreadyTakenInSave() => GameFlags.Has(TakenFlag);

    private void Start()
    {
        if (AlreadyTakenInSave())
        {
            _taken = true;
            gameObject.SetActive(false);
        }
    }

    public string GetPrompt() => _taken ? string.Empty : (_item != null ? Loc.T(_promptPrefix) + " " + Loc.T(_item.DisplayName) : Loc.T(_promptPrefix));

    public void Interact(PlayerInteractor interactor)
    {
        if (_taken || _item == null || interactor == null || interactor.Inventory == null) return;
        _taken = true;
        GameFlags.Set(TakenFlag);
        interactor.Inventory.Add(_item);
        FoleyBank.Play(Foley.ItemPickup, transform.position, 0.8f);
        EncounterSignals.Raise(EncounterTrigger.ItemTaken, transform.position);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        StartCoroutine(FlyTo(interactor.transform));
    }

    private IEnumerator FlyTo(Transform player)
    {
        Vector3 start = transform.position;
        Vector3 startScale = transform.localScale;
        float duration = Mathf.Max(0.05f, _flyTime);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float e = t * t;
            Vector3 end = player.position + Vector3.up * 1.1f + player.forward * 0.25f;
            transform.position = Vector3.Lerp(start, end, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.12f;
            transform.localScale = startScale * Mathf.Lerp(1f, 0.2f, e);
            yield return null;
        }
        Destroy(gameObject);
    }
}
