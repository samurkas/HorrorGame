using TMPro;
using UnityEngine;

/// <summary>Shows the interaction hint under the crosshair.</summary>
public class InteractionPromptUI : MonoBehaviour
{
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private TMP_Text _label;

    private void OnEnable()
    {
        _interactor.PromptChanged += OnPromptChanged;
        OnPromptChanged(string.Empty);
    }

    private void OnDisable() => _interactor.PromptChanged -= OnPromptChanged;

    private void OnPromptChanged(string prompt)
    {
        _label.text = string.IsNullOrEmpty(prompt) ? string.Empty : "[E] " + Loc.T(prompt);
    }
}
