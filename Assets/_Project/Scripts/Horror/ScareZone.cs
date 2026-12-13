using UnityEngine;

/// <summary>Trigger volume: tells the director when the player walks in. Needs a trigger collider.</summary>
[RequireComponent(typeof(Collider))]
public class ScareZone : MonoBehaviour
{
    [SerializeField] private string _zoneId;
    [SerializeField] private ScareDirector _director;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() != null) _director.ZoneEntered(_zoneId);
    }
}
