using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A thin strand of red wool lies on the floorboards where there was none, running from near the player
/// out through open doorways to another room the player has already visited, ending under a piece of
/// furniture or at a wardrobe. Following it within ~1.5 m of its end pulls the wool swiftly out of sight
/// with a small cloth sound and nothing else. If ignored for ~40 s and unwatched, it disappears.
/// </summary>
public class RedThread : Encounter
{
    private const float FollowTriggerMeters = 1.55f;
    private const float IgnoreTimeoutSeconds = 40f;
    private const float HardMaxSeconds = 75f;
    private const float FloorLift = 0.008f;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _clothDrag;

    private struct Portal
    {
        public HouseRoom A;
        public HouseRoom B;
        public Vector3 Plan;
        public Vector3 AtoB;
        public string DoorName;
    }

    private struct FurnitureEnd
    {
        public HouseRoom Room;
        public Vector3 ApproachPlan;
        public Vector3 UnderPlan;
    }

    // Main-floor doorways matching HouseMap & HouseBlockoutBuilder (plan metres).
    private static readonly Portal[] Portals =
    {
        new Portal { A = HouseRoom.Living,   B = HouseRoom.Kitchen,     Plan = new Vector3(6.0f, 0f, 2.5f),   AtoB = Vector3.right },
        new Portal { A = HouseRoom.Living,   B = HouseRoom.Corridor,    Plan = new Vector3(3.0f, 0f, 5.0f),   AtoB = Vector3.forward },
        new Portal { A = HouseRoom.Kitchen,  B = HouseRoom.Corridor,    Plan = new Vector3(9.0f, 0f, 5.0f),   AtoB = Vector3.forward },
        new Portal { A = HouseRoom.Corridor, B = HouseRoom.Bedroom,     Plan = new Vector3(2.5f, 0f, 7.0f),   AtoB = Vector3.forward, DoorName = "Door_Bedroom" },
        new Portal { A = HouseRoom.Corridor, B = HouseRoom.Pantry,      Plan = new Vector3(6.75f, 0f, 7.0f),  AtoB = Vector3.forward, DoorName = "Door_Pantry" },
        new Portal { A = HouseRoom.Corridor, B = HouseRoom.Grandfather, Plan = new Vector3(10.25f, 0f, 7.0f), AtoB = Vector3.forward, DoorName = "Door_Grandfather" },
    };

    // Furniture undersides from ModelDecorBuilder & MysteryBuilder (plan metres).
    private static readonly FurnitureEnd[] FurnitureEnds =
    {
        new FurnitureEnd { Room = HouseRoom.Living,      ApproachPlan = new Vector3(4.25f, 0f, 3.80f), UnderPlan = new Vector3(4.85f, 0f, 4.30f) },
        new FurnitureEnd { Room = HouseRoom.Living,      ApproachPlan = new Vector3(4.25f, 0f, 1.45f), UnderPlan = new Vector3(4.92f, 0f, 0.88f) },
        new FurnitureEnd { Room = HouseRoom.Kitchen,     ApproachPlan = new Vector3(8.25f, 0f, 3.05f), UnderPlan = new Vector3(8.95f, 0f, 2.20f) },
        new FurnitureEnd { Room = HouseRoom.Bedroom,     ApproachPlan = new Vector3(2.15f, 0f, 8.75f), UnderPlan = new Vector3(1.25f, 0f, 9.45f) },
        new FurnitureEnd { Room = HouseRoom.Bedroom,     ApproachPlan = new Vector3(3.55f, 0f, 9.55f), UnderPlan = new Vector3(3.55f, 0f, 10.30f) },
        new FurnitureEnd { Room = HouseRoom.Pantry,      ApproachPlan = new Vector3(6.75f, 0f, 8.85f), UnderPlan = new Vector3(6.75f, 0f, 9.65f) },
        new FurnitureEnd { Room = HouseRoom.Grandfather, ApproachPlan = new Vector3(10.45f, 0f, 9.05f), UnderPlan = new Vector3(11.30f, 0f, 9.55f) },
        new FurnitureEnd { Room = HouseRoom.Grandfather, ApproachPlan = new Vector3(9.60f, 0f, 9.60f), UnderPlan = new Vector3(9.60f, 0f, 10.40f) },
    };

    private readonly HashSet<HouseRoom> _visitedRooms = new HashSet<HouseRoom>();
    private readonly List<Vector3> _waypoints = new List<Vector3>(16);
    private readonly List<Vector3> _sampled = new List<Vector3>(160);
    private readonly List<float> _cumLen = new List<float>(160);
    private readonly List<Vector3> _drawBuffer = new List<Vector3>(160);
    private readonly List<Door> _crossedDoors = new List<Door>(3);
    private readonly List<HouseRoom> _roomPath = new List<HouseRoom>(6);
    private readonly List<int> _portalPath = new List<int>(6);

    private Transform _player;
    private HideSpot[] _hideSpots;
    private readonly List<Bounds> _rugs = new List<Bounds>(8);   // rugs have no colliders: without these the wool runs under them
    private float _visitPollTimer;

    private GameObject _threadHost;
    private LineRenderer _line;
    private Material _woolMaterial;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.ModalClosed;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 2, cooldown: 185f, chance: 1.0f);

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        _hideSpots = FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
        foreach (Renderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            if (r.enabled && r.bounds.size.y < 0.09f && (r.name.StartsWith("Rug") || r.name.StartsWith("Runner"))) _rugs.Add(r.bounds);
    }

    private void OnDestroy() => DestroyThread();

    private void Update()
    {
        if (_player == null || !NightEvents.IsRunning) return;
        _visitPollTimer -= Time.deltaTime;
        if (_visitPollTimer > 0f) return;
        _visitPollTimer = 0.5f;
        HouseRoom r = HouseMap.RoomAt(_player.position);
        if (IsMainFloor(r)) _visitedRooms.Add(r);
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || HideSpot.IsPlayerHidden) return false;
        if (!IsMainFloor(ctx.Room)) return false;
        RecordContextRooms(ctx);
        return TryBuildPlan(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || HideSpot.IsPlayerHidden) yield break;
        if (!IsMainFloor(ctx.Room)) yield break;
        RecordContextRooms(ctx);

        if (!TryBuildPlan(ctx, out Vector3 endWorld, out HouseRoom targetRoom)) yield break;
        BuildSampledCurve();
        if (_sampled.Count < 4) yield break;

        // Spawn only while the start of the thread is not directly under the player's gaze.
        if (ctx.CanSee(_sampled[0] + Vector3.up * 0.05f, 0.12f)) yield break;

        CreateThreadVisual();
        float totalLength = _cumLen[_cumLen.Count - 1];
        if (totalLength < 1.5f)
        {
            DestroyThread();
            yield break;
        }

        float startedAt = Time.time;
        float deadline = startedAt + HardMaxSeconds;
        bool followedToEnd = false;
        bool doorClosedAcross = false;

        while (Time.time < deadline)
        {
            // If a crossed door is shut while the thread lies through it, pull it away so it never clips a closed door.
            if (AnyCrossedDoorClosed())
            {
                doorClosedAcross = true;
                break;
            }

            // Player followed the thread to within ~1.5 m of its end.
            if (FlatDistance(ctx.Player.position, endWorld) <= FollowTriggerMeters
                && (ctx.Room == targetRoom || ctx.Clear(ctx.Eye, endWorld + Vector3.up * 0.12f)))
            {
                followedToEnd = true;
                break;
            }

            // If ignored for ~40 seconds and not looking at it, remove silently.
            if (Time.time - startedAt >= IgnoreTimeoutSeconds && !IsThreadInView(ctx))
            {
                DestroyThread();
                yield break;
            }

            yield return null;
        }

        if (followedToEnd || doorClosedAcross)
        {
            // Quick tug out of sight under the furniture / wardrobe, with one small sound and nothing else.
            AudioClip tug = _clothDrag != null ? _clothDrag : ProceduralAudio.PaperTurn();
            Sound(tug, endWorld + Vector3.up * 0.1f, 0.42f, 0.7f, 9f);

            float tugDur = GameSettings.ReducedMotion ? 0.52f : 0.32f;
            float t = 0f;
            while (t < tugDur && _line != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / tugDur);
                float trimFromStart = totalLength * (u * u);
                UpdateLineFromArc(trimFromStart);
                yield return null;
            }
            DestroyThread();
            yield break;
        }

        // Hard timeout while still watched: vanish cleanly once unseen (or in a brief dip).
        yield return ctx.VanishUnseen(() => IsThreadInView(ctx), DestroyThread, 2.5f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        DestroyThread();
        _crossedDoors.Clear();
    }

    // ------------------------------------------------------------------ path planning across open doorways

    private bool TryBuildPlan(EncounterContext ctx, out Vector3 endWorld, out HouseRoom targetRoom)
    {
        endWorld = Vector3.zero;
        targetRoom = HouseRoom.None;

        // Collect all previously visited rooms other than the player's current room.
        HouseRoom startRoom = ctx.Room;
        HouseRoom[] candidateRooms = { HouseRoom.Living, HouseRoom.Kitchen, HouseRoom.Bedroom, HouseRoom.Pantry, HouseRoom.Grandfather };
        int startOffset = Random.Range(0, candidateRooms.Length);

        for (int n = 0; n < candidateRooms.Length; n++)
        {
            HouseRoom dest = candidateRooms[(n + startOffset) % candidateRooms.Length];
            if (dest == startRoom || !_visitedRooms.Contains(dest)) continue;
            if (!TryFindOpenRoomPath(ctx, startRoom, dest)) continue;

            if (!TryPickStartPoint(ctx, startRoom, out Vector3 startPlan)) continue;
            if (!TryPickEndPoint(dest, out Vector3 approachPlan, out Vector3 underPlan)) continue;

            BuildWaypointChain(startPlan, approachPlan, underPlan);
            endWorld = HouseMap.ToWorld(underPlan);
            endWorld.y = SampleFloorY(endWorld, HouseMap.FloorY(dest));
            targetRoom = dest;
            return true;
        }
        return false;
    }

    // BFS over the 6 main-floor rooms, crossing only open archways and currently open doors.
    private bool TryFindOpenRoomPath(EncounterContext ctx, HouseRoom start, HouseRoom goal)
    {
        _roomPath.Clear();
        _portalPath.Clear();
        _crossedDoors.Clear();

        HouseRoom[] queue = new HouseRoom[8];
        HouseRoom[] parentRoom = new HouseRoom[12];
        int[] parentPortal = new int[12];
        bool[] visited = new bool[12];
        for (int i = 0; i < parentPortal.Length; i++) parentPortal[i] = -1;

        int head = 0, tail = 0;
        queue[tail++] = start;
        visited[(int)start] = true;

        bool found = false;
        while (head < tail)
        {
            HouseRoom cur = queue[head++];
            if (cur == goal) { found = true; break; }

            for (int i = 0; i < Portals.Length; i++)
            {
                Portal p = Portals[i];
                HouseRoom next = p.A == cur ? p.B : (p.B == cur ? p.A : HouseRoom.None);
                if (next == HouseRoom.None || visited[(int)next]) continue;

                if (!string.IsNullOrEmpty(p.DoorName))
                {
                    Door d = FindPortalDoor(ctx, p);
                    // Must cross ONLY open doors.
                    if (d == null || !d.IsOpen) continue;
                }

                visited[(int)next] = true;
                parentRoom[(int)next] = cur;
                parentPortal[(int)next] = i;
                queue[tail++] = next;
            }
        }

        if (!found) return false;

        // Reconstruct room & portal chain in forward order.
        HouseRoom step = goal;
        while (step != start)
        {
            _roomPath.Add(step);
            int pIdx = parentPortal[(int)step];
            _portalPath.Add(pIdx);
            if (!string.IsNullOrEmpty(Portals[pIdx].DoorName))
            {
                Door d = FindPortalDoor(ctx, Portals[pIdx]);
                if (d != null) _crossedDoors.Add(d);
            }
            step = parentRoom[(int)step];
        }
        _roomPath.Add(start);
        _roomPath.Reverse();
        _portalPath.Reverse();
        return _portalPath.Count > 0;
    }

    private bool TryPickStartPoint(EncounterContext ctx, HouseRoom room, out Vector3 startPlan)
    {
        startPlan = Vector3.zero;
        if (!HouseMap.TryGet(room, out HouseMap.Room r)) return false;

        float inset = 0.55f;

        // Pick a floor point near the player (1.0 - 1.9 m away), preferably behind or beside them so it appears unseen.
        for (int i = 0; i < 10; i++)
        {
            float yaw = i < 6 ? Random.Range(105f, 255f) : Random.Range(60f, 300f);
            Vector3 dirWorld = Quaternion.AngleAxis(yaw, Vector3.up) * ctx.LookFlat;
            float distWorld = Random.Range(1.05f, 1.85f);
            Vector3 candWorld = ctx.Player.position + dirWorld * distWorld;
            Vector3 candPlan = HouseMap.ToPlan(candWorld);

            if (candPlan.x < r.Min.x + inset || candPlan.x > r.Max.x - inset
                || candPlan.z < r.Min.z + inset || candPlan.z > r.Max.z - inset)
                continue;

            candPlan.y = r.Min.y;
            Vector3 w = HouseMap.ToWorld(candPlan);
            w.y = SampleFloorY(w, HouseMap.FloorY(room));
            if (ctx.CanSee(w + Vector3.up * 0.06f, 0.1f)) continue;

            startPlan = candPlan;
            return true;
        }

        // Fallback: clamped offset behind player inside current room.
        Vector3 fallback = HouseMap.ToPlan(ctx.Player.position - ctx.LookFlat * 1.3f);
        fallback.x = Mathf.Clamp(fallback.x, r.Min.x + inset, r.Max.x - inset);
        fallback.z = Mathf.Clamp(fallback.z, r.Min.z + inset, r.Max.z - inset);
        fallback.y = r.Min.y;
        startPlan = fallback;
        return !ctx.CanSee(HouseMap.ToWorld(startPlan) + Vector3.up * 0.06f, 0.1f);
    }

    private bool TryPickEndPoint(HouseRoom targetRoom, out Vector3 approachPlan, out Vector3 underPlan)
    {
        approachPlan = Vector3.zero;
        underPlan = Vector3.zero;

        // Prefer a HideSpot wardrobe in the target room if present (50% bias when available).
        if (_hideSpots != null && _hideSpots.Length > 0 && Random.value < 0.55f)
        {
            for (int i = 0; i < _hideSpots.Length; i++)
            {
                HideSpot spot = _hideSpots[i];
                if (spot == null || !spot.isActiveAndEnabled) continue;
                if (HouseMap.RoomAt(spot.transform.position) != targetRoom) continue;

                Vector3 frontWorld = spot.FrontPoint;
                Vector3 underWorld = Vector3.Lerp(frontWorld, spot.transform.position, 0.55f);
                approachPlan = HouseMap.ToPlan(frontWorld);
                underPlan = HouseMap.ToPlan(underWorld);
                approachPlan.y = 0f;
                underPlan.y = 0f;
                return true;
            }
        }

        int pick = -1;
        int count = 0;
        for (int i = 0; i < FurnitureEnds.Length; i++)
        {
            if (FurnitureEnds[i].Room != targetRoom) continue;
            count++;
            if (Random.Range(0, count) == 0) pick = i;
        }
        if (pick < 0) return false;

        approachPlan = FurnitureEnds[pick].ApproachPlan;
        underPlan = FurnitureEnds[pick].UnderPlan;
        return true;
    }

    private void BuildWaypointChain(Vector3 startPlan, Vector3 approachPlan, Vector3 underPlan)
    {
        _waypoints.Clear();
        AddPlanPoint(startPlan);

        for (int i = 0; i < _portalPath.Count; i++)
        {
            HouseRoom fromRoom = _roomPath[i];
            HouseRoom toRoom = _roomPath[i + 1];
            Portal p = Portals[_portalPath[i]];
            Vector3 normal = p.A == fromRoom ? p.AtoB : -p.AtoB;

            // Keep corridor travel neatly along the corridor centreline (z = 6.0) so it never clips doorway jambs.
            if (fromRoom == HouseRoom.Corridor)
                AddPlanPoint(new Vector3(p.Plan.x, 0f, 6.0f));

            AddPlanPoint(p.Plan - normal * 0.55f);
            AddPlanPoint(p.Plan);
            AddPlanPoint(p.Plan + normal * 0.55f);

            if (toRoom == HouseRoom.Corridor)
                AddPlanPoint(new Vector3(p.Plan.x, 0f, 6.0f));
        }

        AddPlanPoint(approachPlan);
        AddPlanPoint(underPlan);
    }

    private void AddPlanPoint(Vector3 plan)
    {
        Vector3 world = HouseMap.ToWorld(plan);
        world.y = SampleFloorY(world, HouseMap.FloorY(HouseMap.RoomAt(world)));
        if (_waypoints.Count > 0 && FlatDistance(_waypoints[_waypoints.Count - 1], world) < 0.2f) return;
        _waypoints.Add(world);
    }

    // ------------------------------------------------------------------ organic floor curve & LineRenderer

    private void BuildSampledCurve()
    {
        _sampled.Clear();
        _cumLen.Clear();
        if (_waypoints.Count < 2) return;

        // One pass of Chaikin corner-rounding softens sharp turns without pulling the thread into walls.
        List<Vector3> smooth = new List<Vector3>(_waypoints.Count * 2);
        smooth.Add(_waypoints[0]);
        for (int i = 0; i < _waypoints.Count - 1; i++)
        {
            Vector3 a = _waypoints[i];
            Vector3 b = _waypoints[i + 1];
            if (i > 0) smooth.Add(Vector3.Lerp(a, b, 0.22f));
            if (i < _waypoints.Count - 2) smooth.Add(Vector3.Lerp(a, b, 0.78f));
        }
        smooth.Add(_waypoints[_waypoints.Count - 1]);

        float noiseSeed = Random.Range(0f, 100f);
        float total = 0f;
        const float stepLen = 0.14f;

        for (int i = 0; i < smooth.Count - 1; i++)
        {
            Vector3 a = smooth[i];
            Vector3 b = smooth[i + 1];
            Vector3 seg = b - a;
            float len = seg.magnitude;
            if (len < 0.001f) continue;

            Vector3 tangent = seg / len;
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / stepLen));

            for (int s = 0; s < steps; s++)
            {
                if (i > 0 && s == 0) continue;
                float u = s / (float)steps;
                Vector3 pt = Vector3.Lerp(a, b, u);
                float arcHere = total + len * u;

                // Subtle wool drape wiggle, kept small so it never leaves doorways or rooms.
                float edgeMask = Mathf.Clamp01(arcHere * 1.4f);
                float wiggle = (Mathf.PerlinNoise(noiseSeed + arcHere * 0.85f, 3.7f) - 0.5f) * 0.09f * edgeMask;
                pt += side * wiggle;
                pt.y = SampleFloorY(pt, a.y - FloorLift) + FloorLift;

                AppendSample(pt);
            }
            total += len;
        }

        Vector3 last = smooth[smooth.Count - 1];
        last.y = SampleFloorY(last, last.y - FloorLift) + FloorLift;
        AppendSample(last);
    }

    private void AppendSample(Vector3 pt)
    {
        if (_sampled.Count == 0)
        {
            _sampled.Add(pt);
            _cumLen.Add(0f);
            return;
        }
        float d = Vector3.Distance(_sampled[_sampled.Count - 1], pt);
        if (d < 0.01f) return;
        _sampled.Add(pt);
        _cumLen.Add(_cumLen[_cumLen.Count - 1] + d);
    }

    private void CreateThreadVisual()
    {
        DestroyThread();

        _threadHost = new GameObject("RedThreadStrand");
        _line = _threadHost.AddComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.shadowCastingMode = ShadowCastingMode.Off;
        _line.receiveShadows = true;
        _line.generateLightingData = true;   // without normals the lit wool would be black under the torch
        _line.numCornerVertices = 2;
        _line.numCapVertices = 2;
        _line.textureMode = LineTextureMode.Tile;
        _line.alignment = LineAlignment.View;
        _line.startColor = Color.white;
        _line.endColor = Color.white;

        _line.widthMultiplier = 0.015f;
        AnimationCurve width = new AnimationCurve(
            new Keyframe(0f, 0.7f),
            new Keyframe(0.08f, 1.0f),
            new Keyframe(0.95f, 0.95f),
            new Keyframe(1f, 0.75f));
        _line.widthCurve = width;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
        _woolMaterial = new Material(shader);
        // Deep red wool matching the child's red scarf, unlit by emission so it stays grounded in the dark.
        Color woolRed = new Color(0.56f, 0.032f, 0.028f, 1f);
        if (_woolMaterial.HasProperty("_BaseColor")) _woolMaterial.SetColor("_BaseColor", woolRed);
        else _woolMaterial.color = woolRed;
        if (_woolMaterial.HasProperty("_Smoothness")) _woolMaterial.SetFloat("_Smoothness", 0.06f);
        if (_woolMaterial.HasProperty("_Metallic")) _woolMaterial.SetFloat("_Metallic", 0f);
        _line.sharedMaterial = _woolMaterial;

        UpdateLineFromArc(0f);
    }

    private void UpdateLineFromArc(float trimFromStart)
    {
        if (_line == null || _sampled.Count < 2) return;
        float total = _cumLen[_cumLen.Count - 1];
        if (trimFromStart >= total - 0.03f)
        {
            _line.positionCount = 0;
            return;
        }

        _drawBuffer.Clear();
        int firstIdx = 0;
        while (firstIdx < _cumLen.Count - 1 && _cumLen[firstIdx + 1] <= trimFromStart)
            firstIdx++;

        float segLen = Mathf.Max(0.0001f, _cumLen[firstIdx + 1] - _cumLen[firstIdx]);
        float t = Mathf.Clamp01((trimFromStart - _cumLen[firstIdx]) / segLen);
        _drawBuffer.Add(Vector3.Lerp(_sampled[firstIdx], _sampled[firstIdx + 1], t));

        for (int i = firstIdx + 1; i < _sampled.Count; i++)
            _drawBuffer.Add(_sampled[i]);

        _line.positionCount = _drawBuffer.Count;
        for (int i = 0; i < _drawBuffer.Count; i++)
            _line.SetPosition(i, _drawBuffer[i]);
    }

    private void DestroyThread()
    {
        if (_threadHost != null)
        {
            Destroy(_threadHost);
            _threadHost = null;
            _line = null;
        }
        if (_woolMaterial != null)
        {
            Destroy(_woolMaterial);
            _woolMaterial = null;
        }
    }

    // ------------------------------------------------------------------ helpers

    private bool IsThreadInView(EncounterContext ctx)
    {
        if (_sampled.Count == 0) return false;
        int stride = Mathf.Max(1, _sampled.Count / 14);
        for (int i = 0; i < _sampled.Count; i += stride)
            if (ctx.CanSee(_sampled[i] + Vector3.up * 0.03f, -0.02f)) return true;
        return ctx.CanSee(_sampled[_sampled.Count - 1] + Vector3.up * 0.03f, -0.02f);
    }

    private bool AnyCrossedDoorClosed()
    {
        for (int i = 0; i < _crossedDoors.Count; i++)
            if (_crossedDoors[i] != null && !_crossedDoors[i].IsOpen) return true;
        return false;
    }

    private static Door FindPortalDoor(EncounterContext ctx, Portal p)
    {
        if (ctx.Doors != null)
        {
            for (int i = 0; i < ctx.Doors.Length; i++)
                if (ctx.Doors[i] != null && ctx.Doors[i].name == p.DoorName) return ctx.Doors[i];
        }
        return ctx.NearestDoor(HouseMap.ToWorld(p.Plan), 1.3f);
    }

    private void RecordContextRooms(EncounterContext ctx)
    {
        if (IsMainFloor(ctx.Room)) _visitedRooms.Add(ctx.Room);
        if (IsMainFloor(ctx.PreviousRoom)) _visitedRooms.Add(ctx.PreviousRoom);
    }

    private float SampleFloorY(Vector3 world, float fallbackY)
    {
        float floor = BareFloorY(world, fallbackY);
        for (int i = 0; i < _rugs.Count; i++)
        {
            Bounds b = _rugs[i];
            if (world.x > b.min.x - 0.02f && world.x < b.max.x + 0.02f && world.z > b.min.z - 0.02f && world.z < b.max.z + 0.02f
                && Mathf.Abs(b.max.y - fallbackY) < 0.25f)
                floor = Mathf.Max(floor, b.max.y);
        }
        return floor;
    }

    private static float BareFloorY(Vector3 world, float fallbackY)
    {
        if (Physics.Raycast(new Vector3(world.x, fallbackY + 0.55f, world.z), Vector3.down, out RaycastHit hit, 1.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y > 0.85f && Mathf.Abs(hit.point.y - fallbackY) < 0.25f)
                return hit.point.y;
        }
        return fallbackY;
    }

    private static bool IsMainFloor(HouseRoom room) =>
        room == HouseRoom.Living || room == HouseRoom.Kitchen || room == HouseRoom.Corridor
        || room == HouseRoom.Bedroom || room == HouseRoom.Pantry || room == HouseRoom.Grandfather;

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
