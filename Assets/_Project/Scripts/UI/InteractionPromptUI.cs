using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>Shows the interaction hint under the crosshair using device-aware glyphs and crosshair feedback.</summary>
public class InteractionPromptUI : MonoBehaviour
{
    [SerializeField] private PlayerInteractor _interactor;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private RectTransform _crosshair;
    [SerializeField] private Image _crosshairImage;
    [SerializeField] private float _idleCrosshairSize = 6f;
    [SerializeField] private float _activeCrosshairSize = 10f;
    [SerializeField] private Color _idleCrosshairColor = new Color(1f, 1f, 1f, 0.70f);
    [SerializeField] private Color _activeCrosshairColor = new Color(0.90f, 0.72f, 0.42f, 0.96f);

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
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        OnPromptChanged(string.Empty);
    }

    private void OnDisable()
    {
        if (_interactor != null) _interactor.PromptChanged -= OnPromptChanged;
        if (_input != null) _input.DeviceChanged -= OnDeviceChanged;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale _) => Refresh();

    private void OnDeviceChanged(InputDeviceKind _) => Refresh();

    private void OnPromptChanged(string prompt)
    {
        _lastPrompt = prompt ?? string.Empty;
        Refresh();
    }

    private void Refresh()
    {
        if (_label == null) return;
        bool hasPrompt = !string.IsNullOrEmpty(_lastPrompt);
        if (_crosshair != null)
        {
            float sz = hasPrompt ? _activeCrosshairSize : _idleCrosshairSize;
            _crosshair.sizeDelta = new Vector2(sz, sz);
        }
        if (_crosshairImage != null)
            _crosshairImage.color = hasPrompt ? _activeCrosshairColor : _idleCrosshairColor;

        if (!hasPrompt)
        {
            _label.text = string.Empty;
            return;
        }
        string localized = Loc.T(_lastPrompt);
        string formatted = _input != null ? _input.FormatInteractPrompt(localized) : "[E] " + localized;
        int closeBracket = formatted.IndexOf(']');
        if (formatted.StartsWith("[") && closeBracket > 0)
            formatted = "<color=#E6B86A>" + formatted.Substring(0, closeBracket + 1) + "</color>" + formatted.Substring(closeBracket + 1);
        _label.text = formatted;
    }
}
