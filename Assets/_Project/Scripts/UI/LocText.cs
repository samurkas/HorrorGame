using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

/// <summary>
/// Keeps a TMP label in sync with a localization key, including live language changes.
/// Put the key without the leading '#', e.g. "menu.new_game".
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class LocText : MonoBehaviour
{
    [SerializeField] private string _key;
    private TMP_Text _label;

    public void SetKey(string key) { _key = key; Refresh(); }

    private void Awake() => _label = GetComponent<TMP_Text>();

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        Refresh();
    }

    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

    private void OnLocaleChanged(UnityEngine.Localization.Locale _) => Refresh();

    public void Refresh()
    {
        if (_label == null) _label = GetComponent<TMP_Text>();
        if (!string.IsNullOrEmpty(_key)) _label.text = Loc.T(_key[0] == '#' ? _key : "#" + _key);
    }
}
