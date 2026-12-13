using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pot on the stove. With all ingredients in the inventory and the stove lit, it cooks for a
/// while and then puts the result (kuymak) into the player's inventory.
/// </summary>
public class CookingPot : MonoBehaviour, IInteractable
{
    [SerializeField] private List<ItemData> _ingredients = new List<ItemData>();
    [SerializeField] private ItemData _result;
    [SerializeField] private Stove _stove;
    [SerializeField] private HudMessages _hud;
    [SerializeField] private float _cookSeconds = 12f;

    [Header("Texts (localization keys)")]
    [SerializeField] private string _promptCook = "#ui.cook";
    [SerializeField] private string _promptBusy = "#ui.cooking";
    [SerializeField] private string _needFire = "#ui.cook_need_fire";
    [SerializeField] private string _needIngredients = "#ui.cook_need_ingredients";
    [SerializeField] private string _started = "#ui.cook_started";
    [SerializeField] private string _ready = "#ui.cook_ready";

    private bool _cooking;
    private bool _done;

    public string GetPrompt()
    {
        if (_done) return string.Empty;
        return Loc.T(_cooking ? _promptBusy : _promptCook);
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_cooking || _done || interactor.Inventory == null) return;
        if (_stove != null && !_stove.IsLit) { Say(_needFire); return; }
        foreach (ItemData ing in _ingredients)
            if (!interactor.Inventory.Has(ing)) { Say(_needIngredients); return; }

        foreach (ItemData ing in _ingredients) interactor.Inventory.Remove(ing);
        Say(_started);
        StartCoroutine(Cook(interactor.Inventory));
    }

    private IEnumerator Cook(Inventory inventory)
    {
        _cooking = true;
        yield return new WaitForSeconds(_cookSeconds);
        _cooking = false;
        _done = true;
        inventory.Add(_result);
        Say(_ready);
    }

    private void Say(string key)
    {
        if (_hud != null) _hud.ShowSubtitle(Loc.T(key), 3.5f, true);
    }
}
