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
    [Tooltip("What it sounds like when the item is laid down here.")]
    [SerializeField] private Foley _setDownSound = Foley.IronSetDown;

    [Header("Texts (localization keys)")]
    [SerializeField] private string _prompt = "#ui.deposit";
    [SerializeField] private string _needMessage = "#ui.deposit_need";
    [Tooltip("Formatted with {0} = handed in so far, {1} = required.")]
    [SerializeField] private string _progressMessage = "#ui.deposit_progress";
    [SerializeField] private string _doneMessage = "#ui.deposit_done";

    [SerializeField] private UnityEvent _completed;

    private int _deposited;

    private string ProgressFlagPrefix => "deposit_" + (string.IsNullOrEmpty(_flagId) ? gameObject.name : _flagId) + "_";

    public bool IsComplete => _deposited >= _required || (!string.IsNullOrEmpty(_flagId) && GameFlags.Has(_flagId));

    private void Start()
    {
        if (!string.IsNullOrEmpty(_flagId) && GameFlags.Has(_flagId))
        {
            _deposited = _required;
            return;
        }
        int restored = 0;
        for (int i = 1; i <= _required; i++)
            if (GameFlags.Has(ProgressFlagPrefix + i)) restored = i;
        _deposited = restored;
    }

    public string GetPrompt() => IsComplete ? string.Empty : Loc.T(_prompt);

    public void Interact(PlayerInteractor interactor)
    {
        if (IsComplete || interactor == null || interactor.Inventory == null || _item == null) return;
        int have = interactor.Inventory.Count(_item);
        if (have <= 0)
        {
            Say(Loc.T(_needMessage));
            return;
        }

        int take = Mathf.Min(have, _required - _deposited);
        if (take <= 0 || !interactor.Inventory.Remove(_item, take)) return;
        int before = _deposited;
        _deposited += take;
        FoleyBank.Play(_setDownSound, transform.position, 0.9f);
        for (int i = before + 1; i <= _deposited; i++)
            GameFlags.Set(ProgressFlagPrefix + i);

        if (IsComplete)
        {
            if (!string.IsNullOrEmpty(_flagId)) GameFlags.Set(_flagId);
            Say(Loc.T(_doneMessage));
            _completed?.Invoke();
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
