using System;
using UnityEngine;

/// <summary>
/// Casts a ray (plus a thin aim-assist sphere for small objects) from the camera centre each frame, tracks the IInteractable being looked at,
/// publishes its prompt, and triggers it when Interact is pressed.
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private PlayerInputReader _input;
    [SerializeField] private Transform _cameraRoot;
    [SerializeField] private Inventory _inventory;
    [SerializeField] private float _reach = 2.2f;
    [SerializeField] private LayerMask _mask = ~0;
    [Tooltip("Aim-assist radius (m): how far off the crosshair a small object can still be picked.")]
    [SerializeField] private float _assistRadius = 0.18f;

    private readonly RaycastHit[] _hits = new RaycastHit[16];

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

        // 1) Exact hit: what the crosshair is on wins.
        float blockDistance = _reach;
        if (Physics.Raycast(ray, out RaycastHit hit, _reach, _mask, QueryTriggerInteraction.Collide))
        {
            IInteractable direct = hit.collider.GetComponentInParent<IInteractable>();
            if (direct != null) return direct;
            blockDistance = hit.distance + _assistRadius;   // nothing behind this surface may be picked
        }

        // 2) Aim assist: a thin sphere along the view finds small objects (a note on a table)
        //    the crosshair is slightly off. Pick the one closest to the view line, if visible.
        int count = Physics.SphereCastNonAlloc(ray, _assistRadius, _hits, blockDistance, _mask, QueryTriggerInteraction.Collide);
        IInteractable best = null;
        float bestOffset = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = _hits[i];
            if (h.distance <= 0f) continue;   // overlapping at start: no reliable point
            IInteractable candidate = h.collider.GetComponentInParent<IInteractable>();
            if (candidate == null) continue;
            Vector3 toPoint = h.collider.bounds.center - ray.origin;
            float offset = Vector3.Cross(ray.direction, toPoint).magnitude;   // distance from view line
            if (offset >= bestOffset || !Visible(ray.origin, h.collider, candidate)) continue;
            bestOffset = offset;
            best = candidate;
        }
        return best;
    }

    // True when nothing else stands between the camera and the collider's centre.
    private bool Visible(Vector3 origin, Collider target, IInteractable candidate)
    {
        Vector3 to = target.bounds.center - origin;
        if (!Physics.Raycast(origin, to.normalized, out RaycastHit h, to.magnitude, _mask, QueryTriggerInteraction.Collide)) return true;
        return h.collider == target || h.collider.GetComponentInParent<IInteractable>() == candidate;
    }

    private void OnInteractPressed()
    {
        if (_current != null && _input.GameplayEnabled) { _current.Interact(this); if (_hands != null) _hands.ShowFor(1.6f); }
    }
}
