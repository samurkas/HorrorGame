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

    // Between the edge of the plate and the words on it.
    private static readonly Vector2 Margin = new Vector2(16f, 6f);

    private PlayerInputReader _input;
    private RectTransform _plate;
    private string _lastPrompt = string.Empty;

    private void Awake()
    {
        if (_interactor != null) _input = _interactor.GetComponent<PlayerInputReader>();
        BuildPlate();
    }

    // The hint lies over whatever the torch lights: on pale plaster or the checked tablecloth its letters were lost.
    private void BuildPlate()
    {
        if (_label == null) return;
        _plate = (RectTransform)new GameObject("PromptPlate", typeof(RectTransform), typeof(Image)).transform;
        _plate.SetParent(_label.transform.parent, false);
        _plate.SetSiblingIndex(_label.transform.GetSiblingIndex());
        RectTransform words = _label.rectTransform;
        _plate.anchorMin = words.anchorMin;
        _plate.anchorMax = words.anchorMax;
        _plate.pivot = words.pivot;
        _plate.anchoredPosition = words.anchoredPosition;
        Image image = _plate.GetComponent<Image>();
        image.color = new Color(0.02f, 0.02f, 0.03f, 0.72f);   // as behind the subtitles
        image.raycastTarget = false;
        _plate.gameObject.SetActive(false);
    }

    // No dot while the player cannot aim: in the opening it stood in the middle of the words.
    private void LateUpdate()
    {
        if (_crosshairImage == null) return;
        bool aims = _input == null || _input.GameplayEnabled;
        if (_crosshairImage.enabled != aims) _crosshairImage.enabled = aims;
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
        if (_plate != null) _plate.gameObject.SetActive(hasPrompt);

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
        if (_plate != null) _plate.sizeDelta = _label.GetPreferredValues(formatted, _label.rectTransform.rect.width, 2000f) + Margin * 2f;
    }
}
