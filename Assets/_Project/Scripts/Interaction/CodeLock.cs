using UnityEngine;

/// <summary>A chest / clock that opens with a numeric code. The answer is spread over several clues in the house.</summary>
public class CodeLock : MonoBehaviour, IInteractable
{
    [SerializeField] private string _code = "1985";
    [SerializeField] private string _titleKey = "#lock.chest";
    [SerializeField] private string _solvedFlag;
    [SerializeField] private GameObject[] _reveal;
    [SerializeField] private CodeLockUI _ui;

    public string Code => _code;
    public string TitleKey => _titleKey;

    private void Start()
    {
        if (GameFlags.Has(_solvedFlag) && !string.IsNullOrEmpty(_solvedFlag)) Reveal();
    }

    public string GetPrompt() => GameFlags.Has(_solvedFlag) ? string.Empty : "#ui.enter_code";

    public void Interact(PlayerInteractor interactor)
    {
        if (GameFlags.Has(_solvedFlag)) return;
        _ui.Open(this);
    }

    public void Solved()
    {
        GameFlags.Set(_solvedFlag);
        Reveal();
    }

    private void Reveal()
    {
        for (int i = 0; i < _reveal.Length; i++) if (_reveal[i] != null) _reveal[i].SetActive(true);
    }
}
