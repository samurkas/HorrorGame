using UnityEngine;

/// <summary>The bodies encounters can put into the world.</summary>
public enum EncounterActorId { Karakoncolos, Frozen, Child }

/// <summary>
/// Keeps one instance of each figure for the encounters, hidden far below the house until one is needed.
/// The director runs one encounter at a time, so a single body per character is enough.
/// </summary>
public class EncounterActors : MonoBehaviour
{
    [SerializeField, Tooltip("Tall, hairy, carries the comb.")] private GameObject _karakoncolos;
    [SerializeField, Tooltip("The real Hüsrev: an old man forty winters in the snow.")] private GameObject _frozen;
    [SerializeField, Tooltip("The child in the red scarf.")] private GameObject _child;

    public GameObject Get(EncounterActorId id) =>
        id == EncounterActorId.Karakoncolos ? _karakoncolos : id == EncounterActorId.Frozen ? _frozen : _child;

    public bool Has(EncounterActorId id) => Get(id) != null;

    /// <summary>
    /// Whether an encounter may use the figure yet. The real Hüsrev is not seen in the house before the night has let
    /// him in (act 3): meeting him earlier would give the middle of the story away.
    /// </summary>
    public bool MayAppear(EncounterActorId id) =>
        Has(id) && (id != EncounterActorId.Frozen || GameFlags.Has("beat_frozen_enters"));

    private void Awake() => HideAll();

    /// <summary>Puts the figure on the floor point, facing a direction (flattened). Returns its transform, or null.</summary>
    public Transform Show(EncounterActorId id, Vector3 floor, Vector3 facing)
    {
        GameObject go = Get(id);
        if (go == null) return null;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
        go.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(facing.normalized, Vector3.up));
        go.SetActive(true);
        return go.transform;
    }

    public void Hide(EncounterActorId id)
    {
        GameObject go = Get(id);
        if (go != null) go.SetActive(false);
    }

    public void HideAll()
    {
        Hide(EncounterActorId.Karakoncolos);
        Hide(EncounterActorId.Frozen);
        Hide(EncounterActorId.Child);
    }

    /// <summary>Freezes (0) or plays (1) the figure's animation.</summary>
    public void SetAnimationSpeed(EncounterActorId id, float speed)
    {
        GameObject go = Get(id);
        Animator a = go != null ? go.GetComponentInChildren<Animator>(true) : null;
        if (a != null) a.speed = speed;
    }
}
