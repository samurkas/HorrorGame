using UnityEngine;

/// <summary>
/// A spot where the phone gets a signal. Strength is full inside half of the radius and fades to
/// nothing at the edge (measured on the floor plane). PhoneSystem polls every zone; no colliders.
/// </summary>
public class PhoneSignalZone : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float _strength = 1f;
    [SerializeField] private float _radius = 2.5f;

    /// <summary>Signal 0..1 this zone gives at a world position.</summary>
    public float StrengthAt(Vector3 worldPos)
    {
        Vector3 d = worldPos - transform.position;
        d.y = 0f;
        float r = _radius * transform.lossyScale.x;
        float t = Mathf.Clamp01((d.magnitude / Mathf.Max(0.01f, r) - 0.5f) * 2f);   // 0 inside the core, 1 at the edge
        return _strength * (1f - t * t);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, _radius * transform.lossyScale.x);
    }
}
