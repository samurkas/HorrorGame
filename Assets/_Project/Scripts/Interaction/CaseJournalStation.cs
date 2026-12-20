using UnityEngine;

/// <summary>
/// The open case journal lying on the little table next to the corridor landline. The journal is a place in
/// the house, not a menu: the player walks here to read it. Interacting opens <see cref="CaseJournalUI"/>.
/// A faint lamp glow above the pages brightens for a while whenever something new was written into it.
/// </summary>
public class CaseJournalStation : MonoBehaviour, IInteractable
{
    [SerializeField] private string _prompt = "#ui.read_case_journal";
    [SerializeField, Tooltip("Optional small light over the pages; pulses while there are unread entries.")]
    private Light _glow;
    [SerializeField] private float _glowIdle = 0.12f;
    [SerializeField] private float _glowUnread = 0.55f;

    private CaseJournalUI _journal;
    private float _glowTarget;

    /// <summary>The station in the scene (there is one), so other systems can point the player to it.</summary>
    public static CaseJournalStation Instance { get; private set; }

    /// <summary>True when entries were added since the player last read the journal.</summary>
    public bool HasUnread { get; private set; }

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        _journal = FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include);
        if (_glow != null) _glow.intensity = _glowIdle;
    }

    public string GetPrompt() => _prompt;

    public void Interact(PlayerInteractor interactor)
    {
        if (_journal == null) _journal = FindAnyObjectByType<CaseJournalUI>(FindObjectsInactive.Include);
        if (_journal == null) return;
        _journal.Open();
        HasUnread = false;
    }

    /// <summary>Called by the journal when a new entry unlocks.</summary>
    public void MarkUnread() => HasUnread = true;

    private void Update()
    {
        if (_glow == null) return;
        _glowTarget = HasUnread ? _glowUnread * (0.8f + 0.2f * Mathf.Sin(Time.time * 2.2f)) : _glowIdle;
        _glow.intensity = Mathf.MoveTowards(_glow.intensity, _glowTarget, Time.deltaTime * 0.8f);
    }
}
