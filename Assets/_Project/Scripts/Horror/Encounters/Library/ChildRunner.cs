using System.Collections;
using UnityEngine;

/// <summary>
/// Small bare feet patter across a neighbouring room or along the corridor behind the player.
/// Turning quickly lets the player catch the edge of the Child slipping through a doorway.
/// Never loud and never a threat; often heads toward the room tied to the current objective.
/// </summary>
public class ChildRunner : Encounter
{
    private const float MaxRunSeconds = 12f;

    [Header("Audio")]
    [SerializeField] private AudioClip _childRunWood;

    private struct RunPath
    {
        public Vector3 StartPlan;
        public Vector3 DoorPlan;
        public Vector3 EndPlan;
        public HouseRoom TargetRoom;
        public bool CheckDoorAtMid;
    }

    // Main-floor doorways and corridor runs (plan metres, converted with HouseMap.ToWorld).
    private static readonly RunPath[] Paths =
    {
        // Corridor into Living (open archway at x=3, z=5)
        new RunPath { StartPlan = new Vector3(6.2f, 0f, 6.0f), DoorPlan = new Vector3(3.0f, 0f, 5.0f), EndPlan = new Vector3(1.8f, 0f, 3.6f), TargetRoom = HouseRoom.Living, CheckDoorAtMid = false },
        new RunPath { StartPlan = new Vector3(1.0f, 0f, 6.0f), DoorPlan = new Vector3(3.0f, 0f, 5.0f), EndPlan = new Vector3(4.2f, 0f, 3.5f), TargetRoom = HouseRoom.Living, CheckDoorAtMid = false },
        // Corridor into Kitchen (open archway at x=9, z=5)
        new RunPath { StartPlan = new Vector3(5.6f, 0f, 6.0f), DoorPlan = new Vector3(9.0f, 0f, 5.0f), EndPlan = new Vector3(10.3f, 0f, 3.4f), TargetRoom = HouseRoom.Kitchen, CheckDoorAtMid = false },
        new RunPath { StartPlan = new Vector3(11.1f, 0f, 6.0f), DoorPlan = new Vector3(9.0f, 0f, 5.0f), EndPlan = new Vector3(7.8f, 0f, 3.5f), TargetRoom = HouseRoom.Kitchen, CheckDoorAtMid = false },
        // Corridor into Bedroom (Door_Bedroom at x=2.5, z=7)
        new RunPath { StartPlan = new Vector3(5.4f, 0f, 6.0f), DoorPlan = new Vector3(2.5f, 0f, 7.0f), EndPlan = new Vector3(1.8f, 0f, 8.4f), TargetRoom = HouseRoom.Bedroom, CheckDoorAtMid = true },
        // Corridor into Pantry (Door_Pantry at x=6.75, z=7)
        new RunPath { StartPlan = new Vector3(3.5f, 0f, 6.0f), DoorPlan = new Vector3(6.75f, 0f, 7.0f), EndPlan = new Vector3(6.75f, 0f, 8.4f), TargetRoom = HouseRoom.Pantry, CheckDoorAtMid = true },
        new RunPath { StartPlan = new Vector3(9.8f, 0f, 6.0f), DoorPlan = new Vector3(6.75f, 0f, 7.0f), EndPlan = new Vector3(6.75f, 0f, 8.4f), TargetRoom = HouseRoom.Pantry, CheckDoorAtMid = true },
        // Corridor into Grandfather's room (Door_Grandfather at x=10.25, z=7)
        new RunPath { StartPlan = new Vector3(7.0f, 0f, 6.0f), DoorPlan = new Vector3(10.25f, 0f, 7.0f), EndPlan = new Vector3(10.25f, 0f, 8.4f), TargetRoom = HouseRoom.Grandfather, CheckDoorAtMid = true },
        // Living <-> Kitchen open archway (x=6, z=2.5)
        new RunPath { StartPlan = new Vector3(4.0f, 0f, 2.5f), DoorPlan = new Vector3(6.0f, 0f, 2.5f), EndPlan = new Vector3(8.2f, 0f, 1.5f), TargetRoom = HouseRoom.Kitchen, CheckDoorAtMid = false },
        new RunPath { StartPlan = new Vector3(8.0f, 0f, 2.5f), DoorPlan = new Vector3(6.0f, 0f, 2.5f), EndPlan = new Vector3(4.0f, 0f, 1.8f), TargetRoom = HouseRoom.Living, CheckDoorAtMid = false },
        // Kitchen toward Barn doorway (x=11, z=0): east of the table, then behind the wall beside the door,
        // short of the cellar opening (z < -0.8).
        new RunPath { StartPlan = new Vector3(10.4f, 0f, 3.6f), DoorPlan = new Vector3(11.0f, 0f, 0.2f), EndPlan = new Vector3(11.75f, 0f, -0.6f), TargetRoom = HouseRoom.Barn, CheckDoorAtMid = true },
        // Corridor west out through the open Yard door (x=0, z=6)
        new RunPath { StartPlan = new Vector3(4.6f, 0f, 6.0f), DoorPlan = new Vector3(0f, 0f, 6.0f), EndPlan = new Vector3(-0.8f, 0f, 6.0f), TargetRoom = HouseRoom.Yard, CheckDoorAtMid = true },
        // Long pass down the corridor, turning in at the far archway
        new RunPath { StartPlan = new Vector3(2.0f, 0f, 6.0f), DoorPlan = new Vector3(9.0f, 0f, 5.4f), EndPlan = new Vector3(9.9f, 0f, 3.6f), TargetRoom = HouseRoom.Kitchen, CheckDoorAtMid = false },
        new RunPath { StartPlan = new Vector3(10.0f, 0f, 6.0f), DoorPlan = new Vector3(3.0f, 0f, 5.4f), EndPlan = new Vector3(2.1f, 0f, 3.6f), TargetRoom = HouseRoom.Living, CheckDoorAtMid = false },
    };

    private GameObject _audioHost;
    private bool _childShown;
    private int _plannedIndex = -1;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited
        | EncounterTrigger.ModalClosed | EncounterTrigger.ItemTaken;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 5, cooldown: 95f, chance: 1.15f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) return false;
        if (!IsMainFloor(ctx.Room)) return false;

        _plannedIndex = PickPathIndex(ctx);
        return _plannedIndex >= 0;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) yield break;

        int index = _plannedIndex >= 0 ? _plannedIndex : PickPathIndex(ctx);
        _plannedIndex = -1;
        if (index < 0) yield break;

        RunPath path = Paths[index];
        Vector3 startWorld = HouseMap.ToWorld(path.StartPlan);
        Vector3 doorWorld = HouseMap.ToWorld(path.DoorPlan);
        Vector3 endWorld = HouseMap.ToWorld(path.EndPlan);

        // Random slight lateral jitter so repeated runs never trace identical pixels.
        float jitter = Random.Range(-0.18f, 0.18f);
        startWorld += new Vector3(jitter, 0f, -jitter * 0.5f);

        // Random brief delay before the footsteps start.
        float deadline = Time.time + MaxRunSeconds;
        float delay = Random.Range(0.2f, 0.65f);
        while (delay > 0f && Time.time < deadline)
        {
            delay -= Time.deltaTime;
            yield return null;
        }

        // Re-verify the spawn point is still out of sight right before showing the child.
        if (IsSpotVisible(ctx, startWorld)) yield break;

        // Moving 3D sound source for small bare feet on wood.
        _audioHost = new GameObject("ChildRunnerAudio");
        _audioHost.transform.position = startWorld + Vector3.up * 0.15f;
        AudioSource src = _audioHost.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 0.9f;
        src.maxDistance = 12.5f;
        src.dopplerLevel = 0f;
        float baseVolume = Random.Range(0.32f, 0.44f); // quiet, never loud
        src.volume = baseVolume;
        AudioRouting.Route(src, AudioRouting.Bus.Sfx);

        bool useClipLoop = _childRunWood != null;
        if (useClipLoop)
        {
            src.clip = SoundVariantBank.Pick(_childRunWood);
            src.loop = true;
            src.pitch = Random.Range(0.96f, 1.05f);
            src.Play();
        }

        // Show the Child figure if present; missing actor still plays the moving footsteps cleanly.
        Transform child = null;
        if (ctx.Actors != null && ctx.Actors.MayAppear(EncounterActorId.Child))
        {
            child = ctx.Actors.Show(EncounterActorId.Child, startWorld, FlatDirection(startWorld, doorWorld));
            if (child != null)
            {
                _childShown = true;
                ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 1.45f);
            }
        }

        float seg1 = Vector3.Distance(startWorld, doorWorld);
        float seg2 = Vector3.Distance(doorWorld, endWorld);
        float totalDist = Mathf.Max(0.5f, seg1 + seg2);
        float speed = Random.Range(2.35f, 2.85f);
        float duration = Mathf.Clamp(totalDist / speed, 1.1f, 3.2f);

        float elapsed = 0f;
        float fallbackStepTimer = 0f;
        int stepSeed = Random.Range(1, 10);

        while (elapsed < duration && Time.time < deadline)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            float distAlong = u * totalDist;

            Vector3 pos;
            Vector3 facing;
            if (distAlong <= seg1 && seg1 > 0.01f)
            {
                float k = distAlong / seg1;
                pos = Vector3.Lerp(startWorld, doorWorld, k);
                facing = FlatDirection(startWorld, doorWorld);
            }
            else
            {
                float k = seg2 > 0.01f ? (distAlong - seg1) / seg2 : 1f;
                pos = Vector3.Lerp(doorWorld, endWorld, k);
                facing = FlatDirection(doorWorld, endWorld);
            }

            if (_audioHost != null) _audioHost.transform.position = pos + Vector3.up * 0.15f;
            if (child != null)
                child.SetPositionAndRotation(pos, Quaternion.LookRotation(facing, Vector3.up));

            if (!useClipLoop)
            {
                fallbackStepTimer -= Time.deltaTime;
                if (fallbackStepTimer <= 0f)
                {
                    fallbackStepTimer = Random.Range(0.18f, 0.24f);
                    src.pitch = Random.Range(1.38f, 1.54f);
                    AudioClip step = ProceduralAudio.Footstep(FootstepSurface.Wood, stepSeed++);
                    if (step != null) src.PlayOneShot(step, 0.55f);
                }
            }
            else if (u > 0.72f)
            {
                src.volume = baseVolume * Mathf.Clamp01((1f - u) / 0.28f) * AudioRouting.GetBusVolume(AudioRouting.Bus.Sfx);
            }

            yield return null;
        }

        // Past the corner it simply goes; if they followed it with their eyes, it waits, then goes in a dip.
        if (_childShown && child != null)
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 0f);
            yield return ctx.VanishUnseen(() => ctx.InSight(child, 1.0f), () => HideChild(ctx));
        }

        // Fade out the trailing footsteps briefly before tearing down the source.
        float tail = 0.35f;
        while (tail > 0f && Time.time < deadline)
        {
            tail -= Time.deltaTime;
            if (src != null) src.volume = Mathf.MoveTowards(src.volume, 0f, Time.deltaTime * 2f);
            yield return null;
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideChild(ctx);
        if (_audioHost != null)
        {
            Destroy(_audioHost);
            _audioHost = null;
        }
        _plannedIndex = -1;
    }

    private void HideChild(EncounterContext ctx)
    {
        if (_childShown && ctx != null && ctx.Actors != null)
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Child, 1f);
            ctx.Actors.Hide(EncounterActorId.Child);
        }
        _childShown = false;
    }

    private static int PickPathIndex(EncounterContext ctx)
    {
        HouseRoom objectiveRoom = ObjectiveRoomFromKey(NightEvents.CurrentObjectiveKey);
        bool preferObjective = objectiveRoom != HouseRoom.None && objectiveRoom != ctx.Room && Random.value < 0.72f;

        int objectivePick = -1;
        int objectiveCount = 0;
        int fallbackPick = -1;
        int fallbackCount = 0;

        int offset = Random.Range(0, Paths.Length);
        for (int n = 0; n < Paths.Length; n++)
        {
            int i = (n + offset) % Paths.Length;
            RunPath p = Paths[i];

            Vector3 startW = HouseMap.ToWorld(p.StartPlan);
            Vector3 doorW = HouseMap.ToWorld(p.DoorPlan);

            float dist = FlatDistance(startW, ctx.Player.position);
            if (dist < 2.6f || dist > 11.5f) continue;

            // Keep the run behind or to the side of the player, never starting in direct sight.
            Vector3 toStart = FlatDirection(ctx.Player.position, startW);
            if (Vector3.Dot(ctx.LookFlat, toStart) > 0.35f) continue;
            if (IsSpotVisible(ctx, startW)) continue;

            if (p.CheckDoorAtMid)
            {
                Door d = ctx.NearestDoor(doorW, 1.25f);
                if (d != null && !d.IsOpen) continue;
            }

            if (preferObjective && p.TargetRoom == objectiveRoom)
            {
                objectiveCount++;
                if (Random.Range(0, objectiveCount) == 0) objectivePick = i;
            }
            else
            {
                fallbackCount++;
                if (Random.Range(0, fallbackCount) == 0) fallbackPick = i;
            }
        }

        return objectivePick >= 0 ? objectivePick : fallbackPick;
    }

    private static HouseRoom ObjectiveRoomFromKey(string key)
    {
        if (string.IsNullOrEmpty(key)) return HouseRoom.None;
        if (Contains(key, "pantry")) return HouseRoom.Pantry;
        if (Contains(key, "journal") || Contains(key, "kitchen")) return HouseRoom.Kitchen;
        if (Contains(key, "grandfather") || Contains(key, "chest") || Contains(key, "mirror")) return HouseRoom.Grandfather;
        if (Contains(key, "well") || Contains(key, "yard")) return HouseRoom.Yard;
        if (Contains(key, "barn") || Contains(key, "cellar") || Contains(key, "child")) return HouseRoom.Barn;
        if (Contains(key, "clock") || Contains(key, "living") || Contains(key, "front")
            || Contains(key, "finale") || Contains(key, "relic") || Contains(key, "stove")) return HouseRoom.Living;
        if (Contains(key, "bedroom")) return HouseRoom.Bedroom;
        return HouseRoom.None;
    }

    private static bool Contains(string haystack, string needle) =>
        haystack.IndexOf(needle, System.StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool IsMainFloor(HouseRoom room) =>
        room == HouseRoom.Living || room == HouseRoom.Kitchen || room == HouseRoom.Corridor
        || room == HouseRoom.Bedroom || room == HouseRoom.Pantry || room == HouseRoom.Grandfather;

    private static bool IsSpotVisible(EncounterContext ctx, Vector3 floorPos) =>
        ctx.CanSee(floorPos + Vector3.up * 0.95f) || ctx.CanSee(floorPos + Vector3.up * 0.4f);

    private static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.sqrMagnitude > 0.001f ? d.normalized : Vector3.forward;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
