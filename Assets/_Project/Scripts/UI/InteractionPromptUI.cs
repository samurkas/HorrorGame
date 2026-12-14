using TMPro;
using UnityEngine;

/// <summary>Shows the interaction hint under the crosshair using device-aware glyphs.</summary>
public class InteractionPromptUI : MonoBehaviour
{
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private TMP_Text _label;

    private PlayerInputReader _input;
    private string _lastPrompt = string.Empty;

    private void Awake()
    {
        if (_interactor != null) _input = _interactor.GetComponent<PlayerInputReader>();
    }

    private void OnEnable()
    {
        if (_interactor != null) _interactor.PromptChanged += OnPromptChanged;
        if (_input != null) _input.DeviceChanged += OnDeviceChanged;
        OnPromptChanged(string.Empty);
    }

    private void OnDisable()
    {
        if (_interactor != null) _interactor.PromptChanged -= OnPromptChanged;
        if (_input != null) _input.DeviceChanged -= OnDeviceChanged;
    }

    private void OnDeviceChanged(InputDeviceKind _) => Refresh();

    private void OnPromptChanged(string prompt)
    {
        _lastPrompt = prompt ?? string.Empty;
        Refresh();
    }

    private void Refresh()
    {
        if (_label == null) return;
        if (string.IsNullOrEmpty(_lastPrompt))
        {
            _label.text = string.Empty;
            return;
        }
        string localized = Loc.T(_lastPrompt);
        _label.text = _input != null ? _input.FormatInteractPrompt(localized) : "[E] " + localized;
    }
}
