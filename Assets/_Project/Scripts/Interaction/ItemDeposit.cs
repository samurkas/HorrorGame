using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A place where the player hands in carried items (combs into the chest, kuymak at the doorstep).
/// When the required count is reached it sets a story flag and fires an event.
/// </summary>
public class ItemDeposit : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData _item;
    [SerializeField] private int _required = 1;
    [Tooltip("Story flag set when everything has been handed in.")]
    [SerializeField] private string _flagId;
    [SerializeField] private HudMessages _hud;

    [Header("Texts (localization keys)")]
    [SerializeField] private string _prompt = "#ui.deposit";
    [SerializeField] private string _needMessage = "#ui.deposit_need";
    [Tooltip("Formatted with {0} = handed in so far, {1} = required.")]
    [SerializeField] private string _progressMessage = "#ui.deposit_progress";
    [SerializeField] private string _doneMessage = "#ui.deposit_done";

    [SerializeField] private UnityEvent _completed;

    private int _deposited;

    public bool IsComplete => _deposited >= _required;

    public string GetPrompt() => IsComplete ? string.Empty : Loc.T(_prompt);

    public void Interact(PlayerInteractor interactor)
    {
        if (IsComplete || interactor.Inventory == null) return;
        int have = interactor.Inventory.Count(_item);
        if (have <= 0)
        {
            Say(Loc.T(_needMessage));
            return;
        }

        int take = Mathf.Min(have, _required - _deposited);
        interactor.Inventory.Remove(_item, take);
        _deposited += take;

        if (IsComplete)
        {
            GameFlags.Set(_flagId);
            Say(Loc.T(_doneMessage));
            _completed.Invoke();
        }
        else
        {
            Say(string.Format(Loc.T(_progressMessage), _deposited, _required));
        }
    }

    private void Say(string text)
    {
        if (_hud != null) _hud.ShowSubtitle(text, 3.5f, true);
    }
}
