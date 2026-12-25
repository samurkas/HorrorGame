using System;
using System.Collections.Generic;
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
    [SerializeField] private float _reach = 2.5f;
    [SerializeField] private LayerMask _mask = ~0;
    [Tooltip("Aim-assist radius (m): how far off the crosshair a small object can still be picked.")]
    [SerializeField] private float _assistRadius = 0.22f;

    // FindTarget runs every frame from Update, so the collider -> IInteractable lookup is cached.
    private readonly Dictionary<Collider, IInteractable> _interactableCache = new Dictionary<Collider, IInteractable>();

    private readonly RaycastHit[] _hits = new RaycastHit[32];
    private readonly RaycastHit[] _visHits = new RaycastHit[32];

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

    private IInteractable InteractableFor(Collider col)
    {
        if (_interactableCache.TryGetValue(col, out IInteractable cached) && !IsDestroyed(cached)) return cached;
        IInteractable found = col.GetComponentInParent<IInteractable>();
        _interactableCache[col] = found;
        return found;
    }

    private static bool IsDestroyed(IInteractable target) => target is UnityEngine.Object unityObject && unityObject == null;

    private bool IsSelfCollider(Collider col) => col != null && (col.transform == transform || col.transform.IsChildOf(transform));

    private IInteractable FindTarget()
    {
        if (_cameraRoot == null) return null;
        Ray ray = new Ray(_cameraRoot.position, _cameraRoot.forward);

        // 1) Exact hit: walk hits nearest-first, skipping player self-colliders (CharacterController)
        //    and non-interactable room/zone triggers (Indoor_House, Zone_Pantry, Indoor_Annex).
        float blockDistance = _reach;
        IInteractable background = null;
        int directCount = Physics.RaycastNonAlloc(ray, _hits, _reach, _mask, QueryTriggerInteraction.Collide);
        if (directCount > 0)
        {
            SortHitsByDistance(_hits, directCount);
            for (int i = 0; i < directCount; i++)
            {
                RaycastHit h = _hits[i];
                if (IsSelfCollider(h.collider)) continue;
                IInteractable direct = InteractableFor(h.collider);
                if (direct != null)
                {
                    if (!string.IsNullOrEmpty(direct.GetPrompt()))
                    {
                        if (!(direct is IBackgroundTarget)) return direct;
                        background = direct;
                        blockDistance = h.distance + _assistRadius;
                        break;
                    }
                    // Interactable currently has no prompt (e.g. idle phone); treat non-trigger geometry as solid.
                    if (!h.collider.isTrigger) { blockDistance = h.distance + _assistRadius; break; }
                    continue;
                }
                if (h.collider.isTrigger) continue;
                blockDistance = h.distance + _assistRadius;   // nothing behind this solid surface may be picked
                break;
            }
        }

        // 2) Aim assist: a thin sphere along the view finds small objects (a note on a table)
        //    the crosshair is slightly off. Pick the one closest to the view line, if visible.
        int count = Physics.SphereCastNonAlloc(ray, _assistRadius, _hits, blockDistance, _mask, QueryTriggerInteraction.Collide);
        IInteractable best = null;
        float bestOffset = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = _hits[i];
            if (IsSelfCollider(h.collider)) continue;
            IInteractable candidate = InteractableFor(h.collider);
            if (candidate == null || candidate is IBackgroundTarget || string.IsNullOrEmpty(candidate.GetPrompt())) continue;
            Vector3 toPoint = h.collider.bounds.center - ray.origin;
            if (Vector3.Dot(toPoint, ray.direction) <= 0f) continue;
            if (toPoint.magnitude > _reach + _assistRadius) continue;
            float offset = Vector3.Cross(ray.direction, toPoint).magnitude;   // distance from view line
            if (offset >= bestOffset || !Visible(ray.origin, h.collider, candidate)) continue;
            bestOffset = offset;
            best = candidate;
        }
        return best ?? background;
    }

    // True when no solid non-player surface stands between the camera and the collider.
    private bool Visible(Vector3 origin, Collider target, IInteractable candidate)
    {
        Vector3 center = target.bounds.center;
        if (LineOfSightClear(origin, center, target, candidate)) return true;
        // Thin flat notes/cards resting on tables may graze the table top at center; also test just above top face.
        Vector3 top = new Vector3(center.x, target.bounds.max.y + 0.01f, center.z);
        return LineOfSightClear(origin, top, target, candidate);
    }

    private bool LineOfSightClear(Vector3 origin, Vector3 point, Collider target, IInteractable candidate)
    {
        Vector3 to = point - origin;
        float dist = to.magnitude;
        if (dist <= 0.001f) return true;
        int count = Physics.RaycastNonAlloc(origin, to / dist, _visHits, dist, _mask, QueryTriggerInteraction.Collide);
        if (count == 0) return true;
        SortHitsByDistance(_visHits, count);
        for (int i = 0; i < count; i++)
        {
            Collider col = _visHits[i].collider;
            if (IsSelfCollider(col)) continue;
            if (col == target || InteractableFor(col) == candidate) return true;
            if (col.isTrigger) continue;
            return false;
        }
        return true;
    }

    private static void SortHitsByDistance(RaycastHit[] hits, int count)
    {
        for (int i = 1; i < count; i++)
        {
            RaycastHit key = hits[i];
            int j = i - 1;
            while (j >= 0 && hits[j].distance > key.distance)
            {
                hits[j + 1] = hits[j];
                j--;
            }
            hits[j + 1] = key;
        }
    }

    private void OnInteractPressed()
    {
        if (_current == null || (_current as UnityEngine.Object) == null || !_input.GameplayEnabled) return;
        IInteractable target = _current;
        target.Interact(this);
        if (_hands != null && !(target is HideSpot)) _hands.ShowFor(1.6f);
    }
}
