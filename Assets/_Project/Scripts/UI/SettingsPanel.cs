using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Volume, mouse sensitivity and language. Used by the main menu and the pause menu.</summary>
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] private Slider _volume;
    [SerializeField] private Slider _sensitivity;
    [SerializeField] private Button _language;
    [SerializeField] private TMP_Text _languageLabel;
    [SerializeField] private Button _back;
    [SerializeField] private PlayerInputReader _input;   // optional: only in the game scene

    public event Action Closed;

    private void Awake()
    {
        _volume.onValueChanged.AddListener(v => { GameSettings.Volume = v; });
        _sensitivity.onValueChanged.AddListener(v => { GameSettings.Sensitivity = v; if (_input != null) _input.ReloadSettings(); });
        _language.onClick.AddListener(ToggleLanguage);
        _back.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        _volume.SetValueWithoutNotify(GameSettings.Volume);
        _sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
        RefreshLanguageLabel();
    }

    private void ToggleLanguage()
    {
        GameSettings.Language = GameSettings.Language == "en" ? "tr" : "en";
        RefreshLanguageLabel();
    }

    private void RefreshLanguageLabel() => _languageLabel.text = Loc.T("#settings.language_name");

    public void Close()
    {
        GameSettings.Save();
        gameObject.SetActive(false);
        Closed?.Invoke();
    }
}
