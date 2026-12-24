using UnityEngine;

/// <summary>
/// A nailed barricade or boarded trapdoor (e.g. Cellar_Boards in the Barn) that can be pried open
/// with a required tool item (e.g. Item_Crowbar). Persists its cleared state via <see cref="GameFlags"/>.
/// </summary>
public class BarricadeInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData _requiredTool;
    [SerializeField] private string _clearedFlag = "cellar_opened";
    [SerializeField] private HudMessages _hud;
    [SerializeField] private string _needToolPrompt = "#ui.barricade_locked";
    [SerializeField] private string _pryPrompt = "#ui.barricade_pry";
    [SerializeField] private string _needToolMessage = "#sys.need_crowbar";
    [SerializeField] private string _openedMessage = "#sys.cellar_pried";
    [SerializeField] private AudioClip _pryClip;

    private Inventory _inventory;
    private bool _cleared;

    private void Start()
    {
        _inventory = FindAnyObjectByType<Inventory>();
        if (!string.IsNullOrEmpty(_clearedFlag) && GameFlags.Has(_clearedFlag))
        {
            _cleared = true;
            gameObject.SetActive(false);
        }
    }

    public string GetPrompt()
    {
        if (_cleared) return string.Empty;
        bool hasTool = _requiredTool == null || (_inventory != null && _inventory.Has(_requiredTool));
        return hasTool ? _pryPrompt : _needToolPrompt;
    }

    public void Interact(PlayerInteractor interactor)
    {
        if (_cleared) return;
        Inventory inv = interactor != null ? interactor.Inventory : _inventory;
        if (_requiredTool != null && (inv == null || !inv.Has(_requiredTool)))
        {
            AudioClip thud = ProceduralAudio.Thump();
            if (thud != null) AudioRouting.PlayOneShotAt(thud, transform.position, AudioRouting.Bus.Sfx, 0.7f);
            if (_hud != null) _hud.ShowSystemMessage(_needToolMessage, 4f, true);
            return;
        }

        _cleared = true;
        AudioClip clip = _pryClip != null ? _pryClip : FoleyBank.Get(Foley.BoardsPry);
        if (clip == null) clip = ProceduralAudio.Creak();
        AudioRouting.PlayOneShotAt(clip, transform.position, AudioRouting.Bus.Sfx, 1f);
        AudioClip thump = ProceduralAudio.Thump();
        if (thump != null) AudioRouting.PlayOneShotAt(thump, transform.position, AudioRouting.Bus.Sfx, 0.9f);

        if (!string.IsNullOrEmpty(_clearedFlag)) GameFlags.Set(_clearedFlag);
        if (_hud != null) _hud.ShowSystemMessage(_openedMessage, 5f, true);
        gameObject.SetActive(false);
    }
}
