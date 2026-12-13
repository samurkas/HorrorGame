using UnityEngine;

/// <summary>
/// Sliding drawer (or a chest lid when <c>_rotate</c> is used). Put on the moving part; it moves
/// by <c>_openOffset</c> in local space, or rotates by <c>_openEuler</c> if <c>_rotate</c> is true.
/// </summary>
public class Drawer : MonoBehaviour, IInteractable
{
    [SerializeField] private bool _rotate;
    [SerializeField] private Vector3 _openOffset = new Vector3(0f, 0f, 0.4f);
    [SerializeField] private Vector3 _openEuler = new Vector3(-100f, 0f, 0f);
    [SerializeField] private float _speed = 4f;

    [Header("Lock")]
    [SerializeField] private bool _locked;
    [SerializeField] private ItemData _requiredKey;

    [Header("Prompts")]
    [SerializeField] private string _openPrompt = "#ui.open";
    [SerializeField] private string _closePrompt = "#ui.close";
    [SerializeField] private string _lockedPrompt = "#ui.locked";

    private Vector3 _closedPos;
    private Quaternion _closedRot;
    private bool _open;

    public bool IsOpen => _open;

    private void Awake()
    {
        _closedPos = transform.localPosition;
        _closedRot = transform.localRotation;
    }

    public string GetPrompt() => _locked ? _lockedPrompt : (_open ? _closePrompt : _openPrompt);

    public void Interact(PlayerInteractor interactor)
    {
        if (_locked)
        {
            if (_requiredKey != null && interactor.Inventory != null && interactor.Inventory.Has(_requiredKey)) _locked = false;
            else return;
        }
        _open = !_open;
    }

    private void Update()
    {
        float t = 1f - Mathf.Exp(-_speed * Time.deltaTime);
        if (_rotate)
        {
            Quaternion target = _open ? _closedRot * Quaternion.Euler(_openEuler) : _closedRot;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, t);
        }
        else
        {
            Vector3 target = _open ? _closedPos + _openOffset : _closedPos;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, t);
        }
    }
}
