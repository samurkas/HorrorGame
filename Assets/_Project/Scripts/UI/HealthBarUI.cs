using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The old health bar. Nothing is shown any more: the cold belongs to the house, not to Deniz, and nothing in the
/// yard drains the player. The class and its references stay so that the builders and the scene keep working.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    [SerializeField] private ColdSystem _cold;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private Image _fill;

    /// <summary>Wired by the builder; no longer read.</summary>
    public ColdSystem Cold => _cold;

    private void Awake() => Hide();

    private void OnEnable() => Hide();

    private void Hide()
    {
        if (_group != null)
        {
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }
        if (_fill != null) _fill.enabled = false;
    }
}
