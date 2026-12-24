using UnityEngine;

/// <summary>
/// A locked chest, mirror compartment, strongbox, lockbox, or clock opened with a 4-digit logical code.
/// Reveals hidden notes and/or key items when solved and persists state via <see cref="GameFlags"/>.
/// </summary>
public class CodeLock : MonoBehaviour, IInteractable
{
    [SerializeField] private string _code = "1985";
    [SerializeField] private string _titleKey = "#lock.chest";
    [SerializeField] private string _hintKey = "";
    [SerializeField] private string _solvedFlag;
    [SerializeField] private GameObject[] _reveal;
    [SerializeField] private CodeLockUI _ui;
    [SerializeField] private AudioClip _unlockClip;

    public string Code => _code;
    public string TitleKey => _titleKey;
    public string HintKey => _hintKey;
    /// <summary>Set after a wrong code: only then does the panel show the riddle.</summary>
    public string TriedFlag => "lock_tried_" + gameObject.name;

    private void Start()
    {
        if (!string.IsNullOrEmpty(_solvedFlag) && GameFlags.Has(_solvedFlag))
            Reveal();
    }

    public string GetPrompt()
    {
        if (!string.IsNullOrEmpty(_solvedFlag) && GameFlags.Has(_solvedFlag)) return string.Empty;
        if (!string.IsNullOrEmpty(_titleKey))
            return Loc.T(_titleKey) + " — " + Loc.T("#ui.enter_code");
        return "#ui.enter_code";
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (!string.IsNullOrEmpty(_solvedFlag) && GameFlags.Has(_solvedFlag)) return;
        if (_ui == null) _ui = FindAnyObjectByType<CodeLockUI>();
        if (_ui != null) _ui.Open(this);
    }

    public void Solved()
    {
        if (!string.IsNullOrEmpty(_solvedFlag)) GameFlags.Set(_solvedFlag);
        AudioClip clip = _unlockClip != null ? _unlockClip : FoleyBank.Get(Foley.StrongboxOpen);
        if (clip == null) clip = ProceduralAudio.Creak();
        if (clip != null) AudioRouting.PlayOneShotAt(clip, transform.position, AudioRouting.Bus.Sfx, 0.85f);
        Reveal();
        EncounterSignals.Raise(EncounterTrigger.LockSolved, transform.position);
    }

    private void Reveal()
    {
        if (_reveal == null) return;
        for (int i = 0; i < _reveal.Length; i++)
        {
            if (_reveal[i] == null) continue;
            // Respect PickupItems already taken in a saved run
            PickupItem pick = _reveal[i].GetComponent<PickupItem>();
            if (pick != null && pick.AlreadyTakenInSave()) continue;
            _reveal[i].SetActive(true);
        }
    }
}
