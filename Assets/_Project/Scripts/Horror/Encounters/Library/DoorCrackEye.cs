using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// In a room with a closed, unlocked inner door the player has already used, the latch lifts by itself
/// and the door opens a hand's width. In the dark gap stands a motionless figure positioned so only a
/// strip of face and one eye can be seen. Shining the torch on it for about a second, approaching within
/// 1.8 m, or looking away for two seconds closes the door softly with no sound louder than the latch,
/// leaving nobody behind it and the door closed and usable.
/// </summary>
public class DoorCrackEye : Encounter
{
    private const float MaxRunSeconds = 24f;
    private const float CloseApproachMeters = 1.8f;
    private const float TorchDismissSeconds = 1.0f;
    private const float LookAwayDismissSeconds = 2.0f;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _doorLocked;
    [SerializeField] private AudioClip _doorHandleRattle;

    private readonly HashSet<Door> _usedDoors = new HashSet<Door>();
    private Door[] _trackedDoors;

    private Door _door;
    private Quaternion _doorClosedRot;
    private bool _doorWasEnabled;
    private bool _holdingDoor;
    private bool _interactedWithDoor;

    private EncounterActorId _actorId;
    private Transform _figure;
    private Vector3 _savedScale = Vector3.one;
    private bool _hasSavedScale;
    private FrozenPresence _frozenPresence;
    private Transform _headBone;
    private bool _settled;
    private MonsterPresence _monsterPresence;
    private bool _monsterPresenceWasEnabled;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 2, maxAct: 4, maxRuns: 2, cooldown: 175f, chance: 1.0f);

    private void Start()
    {
        _trackedDoors = FindObjectsByType<Door>(FindObjectsInactive.Include);
        for (int i = 0; i < _trackedDoors.Length; i++)
        {
            Door d = _trackedDoors[i];
            if (d == null) continue;
            d.InteractAttempted += OnDoorInteractAttempted;
            if (d.IsOpen || GameFlags.Has(d.UnlockFlag)) _usedDoors.Add(d);
        }
    }

    private void OnDestroy()
    {
        if (_trackedDoors != null)
        {
            for (int i = 0; i < _trackedDoors.Length; i++)
                if (_trackedDoors[i] != null) _trackedDoors[i].InteractAttempted -= OnDoorInteractAttempted;
        }
        RestoreDoorImmediate();
    }

    private void Update()
    {
        if (_trackedDoors == null) return;
        // Record any inner door that has been opened at least once (including saves or player interaction).
        for (int i = 0; i < _trackedDoors.Length; i++)
        {
            Door d = _trackedDoors[i];
            if (d != null && d.IsOpen) _usedDoors.Add(d);
        }
    }

    private void OnDoorInteractAttempted(Door d)
    {
        if (d == null) return;
        if (!d.IsLocked || GameFlags.Has(d.UnlockFlag)) _usedDoors.Add(d);
        if (_holdingDoor && d == _door) _interactedWithDoor = true;
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        if (!TryPickActor(ctx, out _)) return false;
        return PickEligibleDoor(ctx) != null;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || HideSpot.IsPlayerHidden) yield break;
        if (!TryPickActor(ctx, out _actorId)) yield break;

        Door door = PickEligibleDoor(ctx);
        if (door == null || door.IsOpen || door.IsLocked || door.HoldOpen) yield break;

        HouseRoom startRoom = ctx.Room;
        float deadline = Time.time + MaxRunSeconds;

        // Door frame vectors while closed: +right runs hinge -> latch, +forward is the leaf normal.
        Vector3 hingePos = door.transform.position;
        Vector3 doorRight = door.transform.right;
        doorRight.y = 0f;
        doorRight = doorRight.sqrMagnitude > 0.001f ? doorRight.normalized : Vector3.right;
        Vector3 doorForward = door.transform.forward;
        doorForward.y = 0f;
        doorForward = doorForward.sqrMagnitude > 0.001f ? doorForward.normalized : Vector3.forward;

        float doorWidth = MeasureDoorWidth(door);
        Vector3 doorCenter = hingePos + doorRight * (doorWidth * 0.5f);
        Vector3 latchJamb = hingePos + doorRight * doorWidth;

        // Swing the door away from the player into the dark neighbouring room.
        Vector3 toPlayer = ctx.Player.position - doorCenter;
        toPlayer.y = 0f;
        bool playerOnForwardSide = Vector3.Dot(doorForward, toPlayer) >= 0f;
        Vector3 awayDir = playerOnForwardSide ? -doorForward : doorForward;
        // Local +Y rotation of +angle moves +X toward -Z; -angle moves +X toward +Z.
        float swingSign = playerOnForwardSide ? 1f : -1f;
        float crackAngle = swingSign * Random.Range(26f, 30f);   // a hand wide seen from the front: half a face

        // Place the figure unseen behind the closed door, clear of the swung leaf, so only a strip of face and one eye show.
        Vector3 slitEdgeClosed = latchJamb - doorRight * 0.07f;
        Vector3 figureFloor = slitEdgeClosed + awayDir * 0.95f;
        figureFloor.y = HouseMap.FloorY(startRoom);
        if (Physics.Raycast(figureFloor + Vector3.up * 0.6f, Vector3.down, out RaycastHit floorHit, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            figureFloor.y = floorHit.point.y;

        if (!ShowMotionlessFigure(ctx, figureFloor, -awayDir)) yield break;
        _settled = false;

        // Take quiet ownership of the closed door leaf without changing Door.IsOpen.
        _door = door;
        _doorClosedRot = door.transform.localRotation;
        _doorWasEnabled = door.enabled;
        _holdingDoor = true;
        _interactedWithDoor = false;
        _door.enabled = false;

        // Soft latch click, then ease the door open a hand's width.
        PlayLatchSound(latchJamb + Vector3.up * 1.05f, 0.30f);

        // Two frames for the pose to be written, then he is put right while the door is still shut.
        yield return null;
        yield return null;
        if (_headBone != null)
        {
            Vector3 shutGap = latchJamb - doorRight * 0.065f + awayDir * 0.25f;
            KeepHeadInGap(ctx.Eye, new Vector3(shutGap.x, _headBone.position.y, shutGap.z), _headBone.position, figureFloor);
        }
        _settled = true;

        float openDur = GameSettings.ReducedMotion ? 1.15f : Random.Range(0.75f, 1.05f);
        for (float t = 0f; t < openDur && Time.time < deadline; t += Time.deltaTime)
        {
            if (_interactedWithDoor || HideSpot.IsPlayerHidden) break;
            float u = Mathf.SmoothStep(0f, 1f, t / openDur);
            _door.transform.localRotation = _doorClosedRot * Quaternion.Euler(0f, crackAngle * u, 0f);
            yield return null;
        }

        if (!_interactedWithDoor && !HideSpot.IsPlayerHidden)
        {
            _door.transform.localRotation = _doorClosedRot * Quaternion.Euler(0f, crackAngle, 0f);

            // The middle of the gap, between the jamb and the edge of the swung leaf.
            Vector3 gap = latchJamb - doorRight * 0.065f + awayDir * 0.25f;

            float torchSeconds = 0f;
            float lookAwaySeconds = 0f;
            bool seenGapOnce = false;
            float openedAt = Time.time;

            while (Time.time < deadline)
            {
                if (_interactedWithDoor || HideSpot.IsPlayerHidden || ctx.Room != startRoom) break;

                // Dismiss condition 1: player approaches within 1.8 m.
                if (FlatDistance(ctx.Player.position, latchJamb) <= CloseApproachMeters) break;

                // His bowed head is far in front of his feet: it is the head that has to stand in the gap, and stay there
                // when the player steps aside.
                Vector3 eyePoint = _headBone != null ? _headBone.position : figureFloor + Vector3.up * 1.54f;
                Vector3 gapPoint = new Vector3(gap.x, eyePoint.y, gap.z);
                KeepHeadInGap(ctx.Eye, gapPoint, eyePoint, figureFloor);

                // Dismiss condition 2: player shines the torch on the face/gap for about a second.
                bool torchOnIt = false;
                if (ctx.Flashlight != null && ctx.Flashlight.IsOn && ctx.Flashlight.Beam != null)
                {
                    Light beam = ctx.Flashlight.Beam;
                    Vector3 toEye = eyePoint - beam.transform.position;
                    float beamDist = toEye.magnitude;
                    if (beamDist < beam.range
                        && Vector3.Angle(beam.transform.forward, toEye) < beam.spotAngle * 0.42f
                        && (ctx.Clear(beam.transform.position, eyePoint, _figure)
                            || ctx.Clear(beam.transform.position, gapPoint, _door.transform)))
                    {
                        torchOnIt = true;
                    }
                }
                torchSeconds = torchOnIt ? torchSeconds + Time.deltaTime : Mathf.Max(0f, torchSeconds - Time.deltaTime * 0.6f);
                if (torchSeconds >= TorchDismissSeconds) break;

                // Dismiss condition 3: player looks away for two seconds.
                bool lookingAtDoor = ctx.AngleTo(gapPoint) < 48f && ctx.Clear(ctx.Eye, gapPoint, _door.transform);
                if (lookingAtDoor)
                {
                    seenGapOnce = true;
                    lookAwaySeconds = 0f;
                }
                else if (seenGapOnce || Time.time - openedAt > 4.0f)
                {
                    lookAwaySeconds += Time.deltaTime;
                    if (lookAwaySeconds >= LookAwayDismissSeconds) break;
                }

                yield return null;
            }
        }

        // If the player interacted directly with the door while cracked, vanish at once before restoring it.
        if (_interactedWithDoor)
        {
            HideAndRestoreFigure(ctx);
            RestoreDoorImmediate();
            yield break;
        }

        // Close softly with no sound louder than the latch, then remove the figure behind the shut door.
        float closeDur = GameSettings.ReducedMotion ? 0.55f : 0.36f;
        Quaternion currentRot = _door.transform.localRotation;
        for (float t = 0f; t < closeDur; t += Time.deltaTime)
        {
            if (_interactedWithDoor) break;
            float u = Mathf.SmoothStep(0f, 1f, t / closeDur);
            _door.transform.localRotation = Quaternion.Slerp(currentRot, _doorClosedRot, u);
            yield return null;
        }

        _door.transform.localRotation = _doorClosedRot;
        PlayLatchSound(latchJamb + Vector3.up * 1.05f, 0.24f);
        HideAndRestoreFigure(ctx);
        RestoreDoorImmediate();
    }

    public override void Cleanup(EncounterContext ctx)
    {
        RestoreDoorImmediate();
        HideAndRestoreFigure(ctx);
    }

    private bool ShowMotionlessFigure(EncounterContext ctx, Vector3 floor, Vector3 facing)
    {
        _figure = ctx.Actors.Show(_actorId, floor, facing);
        if (_figure == null) return false;

        _savedScale = _figure.localScale;
        _hasSavedScale = true;
        if (_actorId == EncounterActorId.Karakoncolos)
            _figure.localScale = _savedScale * 0.72f;

        ctx.Actors.SetAnimationSpeed(_actorId, 0f);

        _frozenPresence = _figure.GetComponentInChildren<FrozenPresence>(true);
        // Left on: the bowed head comes up, slowly, until the eye behind the door has found the player's.
        if (_frozenPresence != null) _headBone = _frozenPresence.HeadBone;

        _monsterPresence = _figure.GetComponentInChildren<MonsterPresence>(true);
        if (_monsterPresence != null)
        {
            _monsterPresenceWasEnabled = _monsterPresence.enabled;
            _monsterPresence.enabled = false;
            if (_headBone == null) _headBone = _monsterPresence.Skull;
        }
        return true;
    }

    // Moves the whole figure so that the head lies on the line from the player's eye through the gap.
    private void KeepHeadInGap(Vector3 eye, Vector3 gapPoint, Vector3 head, Vector3 stand)
    {
        if (_figure == null) return;
        Vector3 through = gapPoint - eye;
        through.y = 0f;
        if (through.sqrMagnitude < 0.01f) return;
        Vector3 off = gapPoint + through.normalized * 0.42f - head;
        off.y = 0f;
        Vector3 to = _figure.position + off - stand;
        to.y = 0f;
        Vector3 want = stand + Vector3.ClampMagnitude(to, 0.42f);
        _figure.position = _settled ? Vector3.MoveTowards(_figure.position, want, 0.07f * Time.deltaTime) : want;
    }

    private void HideAndRestoreFigure(EncounterContext ctx)
    {
        if (_frozenPresence != null)
        {
            _frozenPresence = null;
        }
        if (_monsterPresence != null)
        {
            _monsterPresence.enabled = _monsterPresenceWasEnabled;
            _monsterPresence = null;
        }
        if (_figure != null && _hasSavedScale)
            _figure.localScale = _savedScale;
        _hasSavedScale = false;

        if (ctx != null && ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _figure = null;
        _headBone = null;
    }

    private void RestoreDoorImmediate()
    {
        if (!_holdingDoor || _door == null)
        {
            _holdingDoor = false;
            _door = null;
            return;
        }

        // Opened by the player's own hand it stays open: a doorway with nobody in it.
        if (_door.IsOpen && !_interactedWithDoor) _door.SetOpen(false);
        _door.transform.localRotation = _doorClosedRot;
        _door.enabled = _doorWasEnabled;
        _holdingDoor = false;
        _interactedWithDoor = false;
        _door = null;
    }

    private void PlayLatchSound(Vector3 where, float volume)
    {
        AudioClip clip = _doorLocked != null
            ? _doorLocked
            : (_doorHandleRattle != null ? _doorHandleRattle : ProceduralAudio.SwitchClick());
        Sound(clip, where, volume, 0.7f, 10f);
    }

    private Door PickEligibleDoor(EncounterContext ctx)
    {
        if (ctx.Doors == null || ctx.Doors.Length == 0) return null;

        string objectiveDoor = ObjectiveDoorName(NightEvents.CurrentObjectiveKey);
        Door best = null;
        int validCount = 0;

        for (int i = 0; i < ctx.Doors.Length; i++)
        {
            Door d = ctx.Doors[i];
            if (d == null || !d.isActiveAndEnabled) continue;
            if (d.IsOpen || d.IsLocked || d.HoldOpen) continue;

            string doorName = d.name;
            // Never on the front or yard door.
            if (doorName == "Door_Front" || doorName == "Door_Yard") continue;
            // Never on the door the current objective needs.
            if (!string.IsNullOrEmpty(objectiveDoor) && doorName == objectiveDoor) continue;

            // Must connect to the player's current room.
            if (!DoorBelongsToRoom(doorName, ctx.Room)) continue;

            // Must be a door the player has already used.
            bool used = _usedDoors.Contains(d) || GameFlags.Has(d.UnlockFlag) || PlayerIsInsideRoomBehind(doorName, ctx.Room);
            if (!used) continue;

            // Keep distance reasonable so it doesn't immediately dismiss at <= 1.8 m.
            float dist = FlatDistance(ctx.Player.position, d.transform.position);
            if (dist < 2.35f || dist > 8.0f) continue;

            validCount++;
            if (Random.Range(0, validCount) == 0) best = d;
        }
        return best;
    }

    private static bool DoorBelongsToRoom(string doorName, HouseRoom room)
    {
        switch (doorName)
        {
            case "Door_Bedroom": return room == HouseRoom.Corridor || room == HouseRoom.Bedroom;
            case "Door_Pantry": return room == HouseRoom.Corridor || room == HouseRoom.Pantry;
            case "Door_Grandfather": return room == HouseRoom.Corridor || room == HouseRoom.Grandfather;
            case "Door_Barn": return room == HouseRoom.Kitchen || room == HouseRoom.Barn;
            default: return false;
        }
    }

    private static bool PlayerIsInsideRoomBehind(string doorName, HouseRoom room)
    {
        return (doorName == "Door_Bedroom" && room == HouseRoom.Bedroom)
            || (doorName == "Door_Pantry" && room == HouseRoom.Pantry)
            || (doorName == "Door_Grandfather" && room == HouseRoom.Grandfather)
            || (doorName == "Door_Barn" && room == HouseRoom.Barn);
    }

    private static string ObjectiveDoorName(string key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;
        if (Contains(key, "pantry")) return "Door_Pantry";
        if (Contains(key, "grandfather") || Contains(key, "chest") || Contains(key, "mirror")) return "Door_Grandfather";
        if (Contains(key, "barn") || Contains(key, "cellar") || Contains(key, "child")
            || Contains(key, "rule_five") || Contains(key, "mitten")) return "Door_Barn";
        if (Contains(key, "bedroom")) return "Door_Bedroom";
        return string.Empty;
    }

    private static bool Contains(string haystack, string needle) =>
        haystack.IndexOf(needle, System.StringComparison.OrdinalIgnoreCase) >= 0;

    private static float MeasureDoorWidth(Door door)
    {
        MeshFilter mf = door.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            float w = mf.sharedMesh.bounds.size.x * Mathf.Abs(mf.transform.lossyScale.x);
            if (w > 0.6f && w < 1.8f) return w;
        }
        return 1.23f;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Frozen;
        if (ctx.Actors == null) return false;
        if (ctx.Actors.MayAppear(EncounterActorId.Frozen)) { id = EncounterActorId.Frozen; return true; }
        if (ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) { id = EncounterActorId.Karakoncolos; return true; }
        return false;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
