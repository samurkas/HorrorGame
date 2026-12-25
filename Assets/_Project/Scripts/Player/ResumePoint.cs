using UnityEngine;

/// <summary>
/// Continue puts the player back where they stopped instead of by the front door. Remembers the last place inside the
/// house where they stood with control in their hands. A death or a new game begins by the door again, because
/// <see cref="SaveSystem"/> forgets the place together with the failed attempt.
/// </summary>
[DefaultExecutionOrder(-50)]   // before other systems read the player's position in their own Start
public class ResumePoint : MonoBehaviour
{
    private const float NoteSeconds = 0.5f;
    private const float BodyRadius = 0.27f;      // a little thinner than the player's own capsule
    private const float BodyHeight = 1.65f;

    [SerializeField] private PlayerInputReader _input;

    private CharacterController _body;
    private float _nextNote;

    private void Awake() => _body = GetComponent<CharacterController>();

    private void Start()
    {
        if (!GameFlags.Has(IntroCinematicPlayer.SeenFlag)) return;   // a new night begins where the story begins
        if (!SaveSystem.TryGetSpot(out Vector3 spot, out float yaw)) return;

        Physics.SyncTransforms();   // doors that were left open have only just been turned
        if (!TryFindRoom(spot, out Vector3 floor)) return;

        if (_body != null) _body.enabled = false;
        transform.SetPositionAndRotation(floor + Vector3.up * 0.05f, Quaternion.Euler(0f, yaw, 0f));
        if (_body != null) _body.enabled = true;
        Physics.SyncTransforms();
    }

    private void Update()
    {
        if (Time.time < _nextNote) return;
        _nextNote = Time.time + NoteSeconds;
        if (!NightEvents.IsRunning || _input == null || !_input.GameplayEnabled || _body == null || !_body.isGrounded) return;
        // Whoever stops out in the snow wakes at the door they went out by, not in the cold.
        if (!IsInside(transform.position)) return;
        SaveSystem.RememberSpot(transform.position, transform.eulerAngles.y);
    }

    private void OnApplicationPause(bool paused) { if (paused) SaveSystem.Flush(); }

    private void OnDestroy() => SaveSystem.Flush();

    private static bool IsInside(Vector3 point)
    {
        HouseRoom room = HouseMap.RoomAt(point);
        return room != HouseRoom.Yard && room != HouseRoom.None;
    }

    // The very spot when it is still free, otherwise the nearest free floor around it (a door may have moved).
    private bool TryFindRoom(Vector3 spot, out Vector3 floor)
    {
        for (int ring = 0; ring <= 3; ring++)
        {
            int steps = ring == 0 ? 1 : 8;
            for (int i = 0; i < steps; i++)
            {
                Vector3 at = spot + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (ring * 0.35f);
                if (IsInside(at) && StandsFree(at, out floor)) return true;
            }
        }
        floor = spot;
        return false;
    }

    private bool StandsFree(Vector3 at, out Vector3 floor)
    {
        floor = at;
        bool own = _body != null && _body.enabled;
        if (own) _body.enabled = false;   // the player may be standing right here already
        bool found = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 0.9f, ~0, QueryTriggerInteraction.Ignore);
        if (found)
        {
            floor = hit.point;
            Vector3 feet = floor + Vector3.up * (BodyRadius + 0.12f);
            found = !Physics.CheckCapsule(feet, floor + Vector3.up * (BodyHeight - BodyRadius), BodyRadius, ~0, QueryTriggerInteraction.Ignore);
        }
        if (own) _body.enabled = true;
        return found;
    }
}
