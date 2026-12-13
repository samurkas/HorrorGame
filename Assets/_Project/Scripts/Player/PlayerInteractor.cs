using System;
using UnityEngine;

/// <summary>
/// Casts a ray from the camera centre each frame, tracks the IInteractable being looked at,
/// publishes its prompt, and triggers it when Interact is pressed.
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _cameraRoot;
    [SerializeField] private Inventory _inventory;
    [SerializeField] private float _reach = 2.2f;
    [SerializeField] private LayerMask _mask = ~0;

    private IInteractable _current;
    private string _lastPrompt = string.Empty;

    private HandsRig _hands;

    public Inventory Inventory => _inventory;

    /// <summary>Raised whenever the prompt text changes (empty string = hide).</summary>
    public event Action<string> PromptChanged;

    private void Awake() => _hands = GetComponent<HandsRig>();

    private void OnEnable() => _input.InteractPressed += OnInteractPressed;
    private void OnDisable() => _input.InteractPressed -= OnInteractPressed;

    private void Update()
    {
        _current = _input.GameplayEnabled ? FindTarget() : null;
        string prompt = _current != null ? _current.GetPrompt() : string.Empty;
        if (prompt != _lastPrompt)
        {
            _lastPrompt = prompt;
            PromptChanged?.Invoke(prompt);
        }
    }

    private IInteractable FindTarget()
    {
        Ray ray = new Ray(_cameraRoot.position, _cameraRoot.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, _reach, _mask, QueryTriggerInteraction.Collide)) return null;
        return hit.collider.GetComponentInParent<IInteractable>();
    }

    private void OnInteractPressed()
    {
        if (_current != null && _input.GameplayEnabled) { _current.Interact(this); if (_hands != null) _hands.ShowFor(1.6f); }
    }
}
