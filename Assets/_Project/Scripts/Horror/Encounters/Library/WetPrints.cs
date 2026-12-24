using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Small wet prints of bare feet appear one after another on indoor wooden floors with nobody making
/// them, walking from an open doorway toward the player at a child's pace, each with a faint wet pat.
/// They stop about 1.2 m in front of the player with both feet side by side. Stepping back draws one
/// more step; walking at them or raising the hand mirror sends them running back to the doorway fast.
/// Afterwards all prints dry away over about 25 s via MaterialPropertyBlock.
/// </summary>
public class WetPrints : Encounter
{
    private const int PoolSize = 44;
    private const float StopDistanceMeters = 1.2f;
    private const float DryDurationSeconds = 25f;
    private const float StillWaitMin = 7.5f;
    private const float StillWaitMax = 9.5f;
    private const float FloorLift = 0.009f;
    private const float RugEdgeMargin = 0.14f;
    // Footprint_diff.png fills ~62% of the 1:2 sheet height, so a 0.24 m quad paints a ~0.15 m child print.
    private const float QuadWidth = 0.12f;
    private const float QuadLength = 0.24f;
    private const float FootHalfStance = 0.068f;

    [Header("Materials (wired by EncounterBuilder)")]
    [SerializeField] private Material _leftFootMaterial;
    [SerializeField] private Material _rightFootMaterial;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _bloodSplatFloor;
    [SerializeField] private AudioClip _stepWood;

    private struct Doorway
    {
        public HouseRoom A;
        public HouseRoom B;
        public Vector3 Plan;
        public string DoorName;
    }

    // Main-floor doorways matching HouseMap & HouseBlockoutBuilder (never stairs, ramps, or outdoors).
    private static readonly Doorway[] Doorways =
    {
        new Doorway { A = HouseRoom.Living,   B = HouseRoom.Kitchen,     Plan = new Vector3(6.00f, 0f, 2.50f) },
        new Doorway { A = HouseRoom.Living,   B = HouseRoom.Corridor,    Plan = new Vector3(3.00f, 0f, 5.00f) },
        new Doorway { A = HouseRoom.Kitchen,  B = HouseRoom.Corridor,    Plan = new Vector3(9.00f, 0f, 5.00f) },
        new Doorway { A = HouseRoom.Corridor, B = HouseRoom.Bedroom,     Plan = new Vector3(2.50f, 0f, 7.00f), DoorName = "Door_Bedroom" },
        new Doorway { A = HouseRoom.Corridor, B = HouseRoom.Pantry,      Plan = new Vector3(6.75f, 0f, 7.00f), DoorName = "Door_Pantry" },
        new Doorway { A = HouseRoom.Corridor, B = HouseRoom.Grandfather, Plan = new Vector3(10.25f, 0f, 7.00f), DoorName = "Door_Grandfather" },
    };

    private struct PrintSlot
    {
        public GameObject Go;
        public MeshRenderer Renderer;
        public bool Active;
        public float PlacedAt;
        public float DryStartAt;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<Bounds> _rugs = new List<Bounds>(8);
    private PrintSlot[] _pool;
    private GameObject _poolRoot;
    private MaterialPropertyBlock _mpb;
    private int _nextSlot;

    private GameObject _audioHost;
    private AudioSource _patSource;
    private int _stepSeed = 1;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 2, cooldown: 165f, chance: 1.0f);

    private void Start()
    {
        // Same rug survey as RedThread: rugs have no colliders, so keep prints off rug edges.
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            if (r.enabled && r.bounds.size.y < 0.09f && (r.name.StartsWith("Rug") || r.name.StartsWith("Runner")))
                _rugs.Add(r.bounds);
    }

    private void OnDestroy()
    {
        DestroyPool();
        DestroyAudioHost();
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsValidIndoorState(ctx)) return false;
        if (_leftFootMaterial == null && _rightFootMaterial == null) return false;
        return TryPickDoorway(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!IsValidIndoorState(ctx)) yield break;
        if (_leftFootMaterial == null && _rightFootMaterial == null) yield break;
        if (!TryPickDoorway(ctx, out Doorway doorway, out Vector3 doorWorld)) yield break;

        EnsurePool();
        EnsureAudioHost(doorWorld);
        HideAllPrints();

        Door portalDoor = !string.IsNullOrEmpty(doorway.DoorName) ? FindDoor(ctx, doorway.DoorName, doorWorld) : null;
        float floorY = HouseMap.FloorY(ctx.Room);
        doorWorld.y = floorY;

        Vector3 cursor = doorWorld;
        bool leftFoot = Random.value < 0.5f;
        int placedCount = 0;

        // 1. Approach from the doorway toward the player at a child's walking pace.
        const int maxApproachSteps = 22;
        for (int step = 0; step < maxApproachSteps; step++)
        {
            if (!IsValidIndoorState(ctx)) break;
            if (portalDoor != null && !portalDoor.IsOpen && step == 0) yield break;

            Vector3 playerPos = ctx.Player.position;
            Vector3 toPlayer = FlatVector(cursor, playerPos);
            float dist = toPlayer.magnitude;
            if (dist <= StopDistanceMeters + 0.16f) break;

            Vector3 dir = toPlayer / dist;
            float stride = Mathf.Min(Random.Range(0.33f, 0.39f), Mathf.Max(0.18f, dist - StopDistanceMeters));
            Vector3 nextCenter = cursor + dir * stride;
            nextCenter.y = floorY;

            // Never step through walls, furniture, closed doors, or off flat indoor floors.
            if (!ctx.Clear(cursor + Vector3.up * 0.25f, nextCenter + Vector3.up * 0.25f)) break;
            if (!IsMainFloor(HouseMap.RoomAt(nextCenter))) break;

            if (TryPlaceFootprint(nextCenter, dir, leftFoot, floorY, out Vector3 landed))
            {
                PlayWetPat(landed, Random.Range(0.18f, 0.25f), Random.Range(1.25f, 1.42f));
                placedCount++;
            }

            cursor = nextCenter;
            leftFoot = !leftFoot;

            float gap = Random.Range(0.52f, 0.66f);
            float nextAt = Time.time + gap;
            while (Time.time < nextAt)
            {
                if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) yield break;
                // If the player charges straight at the approaching trail or raises the mirror early, flee immediately.
                if (FlatDistance(ctx.Player.position, cursor) < 0.85f || IsMirrorRaised())
                {
                    yield return RunBackToDoorway(ctx, cursor, doorWorld, portalDoor, floorY);
                    yield return DryPrintsRoutine(ctx);
                    yield break;
                }
                yield return null;
            }
        }

        if (placedCount == 0) yield break;

        // 2. Stop ~1.2 m in front of the player, both feet side by side.
        Vector3 facePlayer = FlatDirection(cursor, ctx.Player.position);
        if (TryPlaceFootprint(cursor, facePlayer, leftFoot, floorY, out Vector3 footA))
        {
            PlayWetPat(footA, 0.20f, Random.Range(1.24f, 1.38f));
            placedCount++;
        }
        float pairBeat = Random.Range(0.24f, 0.34f);
        for (float t = 0f; t < pairBeat; t += Time.deltaTime) yield return null;
        if (TryPlaceFootprint(cursor, facePlayer, !leftFoot, floorY, out Vector3 footB))
        {
            PlayWetPat(footB, 0.19f, Random.Range(1.22f, 1.36f));
            placedCount++;
        }

        if (ctx.Tension != null) ctx.Tension.AddFright(0.22f);

        // 3. Unbearable stillness: step back -> one more step; walk at them or raise mirror -> flee fast.
        Vector3 standPos = cursor;
        float distAtStop = FlatDistance(ctx.Player.position, standPos);
        float waitEnd = Time.time + Random.Range(StillWaitMin, StillWaitMax);
        float nextStepBackAllowed = Time.time + 0.8f;
        int extraSteps = 0;
        bool flee = false;

        while (Time.time < waitEnd)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) break;

            if (IsMirrorRaised())
            {
                flee = true;
                break;
            }

            float curDist = FlatDistance(ctx.Player.position, standPos);
            // Player walks at the prints.
            if (curDist <= 0.78f || (distAtStop - curDist) >= 0.45f)
            {
                flee = true;
                break;
            }

            // Player steps back -> prints take one more step forward toward them.
            if (extraSteps < 2 && Time.time >= nextStepBackAllowed && (curDist - distAtStop) >= 0.45f)
            {
                Vector3 toward = FlatDirection(standPos, ctx.Player.position);
                Vector3 nextPos = standPos + toward * Random.Range(0.34f, 0.40f);
                nextPos.y = floorY;
                if (ctx.Clear(standPos + Vector3.up * 0.25f, nextPos + Vector3.up * 0.25f)
                    && IsMainFloor(HouseMap.RoomAt(nextPos))
                    && TryPlaceFootprint(nextPos, toward, leftFoot, floorY, out Vector3 extraLanded))
                {
                    PlayWetPat(extraLanded, 0.22f, Random.Range(1.24f, 1.38f));
                    standPos = nextPos;
                    leftFoot = !leftFoot;
                    extraSteps++;
                    distAtStop = FlatDistance(ctx.Player.position, standPos);
                    nextStepBackAllowed = Time.time + 1.15f;
                    waitEnd = Mathf.Max(waitEnd, Time.time + 3.2f);
                }
                else
                {
                    nextStepBackAllowed = Time.time + 1.0f;
                }
            }

            yield return null;
        }

        // 4. Turn and run back to the doorway, fast.
        if (flee)
        {
            yield return RunBackToDoorway(ctx, standPos, doorWorld, portalDoor, floorY);
        }

        // 5. Dry away over ~25 s via MaterialPropertyBlock.
        yield return DryPrintsRoutine(ctx);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideAllPrints();
        DestroyAudioHost();
    }

    // ------------------------------------------------------------------ flee & drying

    private IEnumerator RunBackToDoorway(EncounterContext ctx, Vector3 fromPos, Vector3 doorWorld, Door portalDoor, float floorY)
    {
        Vector3 cursor = fromPos;
        bool leftFoot = true;
        float stepGap = GameSettings.ReducedMotion ? 0.22f : 0.15f;
        const int maxRunSteps = 20;

        for (int i = 0; i < maxRunSteps; i++)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) yield break;
            if (portalDoor != null && !portalDoor.IsOpen) yield break;

            Vector3 toDoor = FlatVector(cursor, doorWorld);
            float dist = toDoor.magnitude;
            if (dist < 0.28f) break;

            Vector3 dir = toDoor / dist;
            float stride = Mathf.Min(Random.Range(0.42f, 0.50f), dist);
            Vector3 nextCenter = cursor + dir * stride;
            nextCenter.y = floorY;

            if (!ctx.Clear(cursor + Vector3.up * 0.25f, nextCenter + Vector3.up * 0.25f)) break;
            if (!IsMainFloor(HouseMap.RoomAt(nextCenter))) break;

            if (TryPlaceFootprint(nextCenter, dir, leftFoot, floorY, out Vector3 landed))
            {
                float vol = Mathf.Lerp(0.24f, 0.10f, Mathf.Clamp01(i / 10f));
                PlayWetPat(landed, vol, Random.Range(1.36f, 1.54f));
            }

            cursor = nextCenter;
            leftFoot = !leftFoot;

            float end = Time.time + stepGap;
            while (Time.time < end) yield return null;
        }
    }

    private IEnumerator DryPrintsRoutine(EncounterContext ctx)
    {
        float dryStart = Time.time;
        for (int i = 0; i < _pool.Length; i++)
        {
            if (!_pool[i].Active) continue;
            // Older prints begin drying a few seconds ahead of the newest ones so the trail fades naturally.
            float age = Mathf.Clamp(dryStart - _pool[i].PlacedAt, 0f, 6f);
            _pool[i].DryStartAt = dryStart - age * 0.4f;
        }

        float deadline = dryStart + DryDurationSeconds + 1.0f;
        while (Time.time < deadline)
        {
            bool anyLeft = false;
            float now = Time.time;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].Active) continue;
                float u = Mathf.Clamp01((now - _pool[i].DryStartAt) / DryDurationSeconds);
                if (u >= 1f)
                {
                    _pool[i].Active = false;
                    _pool[i].Go.SetActive(false);
                }
                else
                {
                    anyLeft = true;
                    float alpha = 1f - (u * u * (3f - 2f * u));
                    ApplyPrintAlpha(_pool[i].Renderer, alpha);
                }
            }
            if (!anyLeft) yield break;
            yield return null;
        }

        HideAllPrints();
    }

    // ------------------------------------------------------------------ footprint placement & safety

    private bool TryPlaceFootprint(Vector3 center, Vector3 forward, bool leftFoot, float baseFloorY, out Vector3 placedPos)
    {
        placedPos = center;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float sideSign = leftFoot ? -1f : 1f;
        Vector3 pos = center + right * (sideSign * FootHalfStance);

        // Avoid straddling a rug edge: if near a rug border, nudge slightly off the border or skip this print.
        if (StraddlesRugEdge(pos, baseFloorY))
        {
            Vector3 nudged = pos - right * (sideSign * 0.14f);
            if (StraddlesRugEdge(nudged, baseFloorY)) return false;
            pos = nudged;
        }

        // Verify solid, level indoor floor underneath (rejects stairs, ramps, holes, furniture tops).
        if (!TrySampleIndoorFloor(pos, baseFloorY, out float surfaceY)) return false;

        // Keep clear of walls, furniture legs and closed doors.
        if (Physics.CheckSphere(new Vector3(pos.x, surfaceY + 0.24f, pos.z), 0.13f, ~0, QueryTriggerInteraction.Ignore))
            return false;

        int slotIdx = _nextSlot;
        _nextSlot = (_nextSlot + 1) % _pool.Length;
        ref PrintSlot slot = ref _pool[slotIdx];

        float zBias = (slotIdx % 16) * 0.00018f;
        Vector3 worldPos = new Vector3(pos.x, surfaceY + FloorLift + zBias, pos.z);
        float toeOut = leftFoot ? Random.Range(-8f, -3f) : Random.Range(3f, 8f);
        Quaternion rot = Quaternion.LookRotation(Vector3.down, forward) * Quaternion.Euler(0f, 0f, toeOut);

        Material mat = leftFoot
            ? (_leftFootMaterial != null ? _leftFootMaterial : _rightFootMaterial)
            : (_rightFootMaterial != null ? _rightFootMaterial : _leftFootMaterial);
        slot.Renderer.sharedMaterial = mat;
        slot.Go.transform.SetPositionAndRotation(worldPos, rot);
        slot.Go.transform.localScale = new Vector3(QuadWidth, QuadLength, 1f);
        ApplyPrintAlpha(slot.Renderer, 1f);
        slot.Active = true;
        slot.PlacedAt = Time.time;
        slot.DryStartAt = Time.time + 999f;
        if (!slot.Go.activeSelf) slot.Go.SetActive(true);

        placedPos = worldPos;
        return true;
    }

    private bool TrySampleIndoorFloor(Vector3 world, float baseFloorY, out float y)
    {
        y = baseFloorY;
        if (!Physics.Raycast(new Vector3(world.x, baseFloorY + 0.55f, world.z), Vector3.down, out RaycastHit hit, 1.05f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        if (hit.normal.y < 0.94f) return false;
        if (Mathf.Abs(hit.point.y - baseFloorY) > 0.08f) return false;

        float surface = hit.point.y;
        // If completely inside a flat rug, lift cleanly onto its surface (same pattern as RedThread).
        for (int i = 0; i < _rugs.Count; i++)
        {
            Bounds b = _rugs[i];
            if (Mathf.Abs(b.max.y - baseFloorY) >= 0.25f) continue;
            if (world.x > b.min.x + RugEdgeMargin && world.x < b.max.x - RugEdgeMargin
                && world.z > b.min.z + RugEdgeMargin && world.z < b.max.z - RugEdgeMargin)
            {
                surface = Mathf.Max(surface, b.max.y);
            }
        }
        y = surface;
        return true;
    }

    private bool StraddlesRugEdge(Vector3 world, float baseFloorY)
    {
        for (int i = 0; i < _rugs.Count; i++)
        {
            Bounds b = _rugs[i];
            if (Mathf.Abs(b.max.y - baseFloorY) >= 0.25f) continue;

            bool insideOuter = world.x >= b.min.x - RugEdgeMargin && world.x <= b.max.x + RugEdgeMargin
                && world.z >= b.min.z - RugEdgeMargin && world.z <= b.max.z + RugEdgeMargin;
            if (!insideOuter) continue;

            bool strictlyInside = world.x > b.min.x + RugEdgeMargin && world.x < b.max.x - RugEdgeMargin
                && world.z > b.min.z + RugEdgeMargin && world.z < b.max.z - RugEdgeMargin;
            if (!strictlyInside) return true;
        }
        return false;
    }

    private bool TryPickDoorway(EncounterContext ctx, out Doorway picked, out Vector3 doorWorld)
    {
        picked = default;
        doorWorld = Vector3.zero;
        float floorY = HouseMap.FloorY(ctx.Room);
        int validCount = 0;

        int offset = Random.Range(0, Doorways.Length);
        for (int n = 0; n < Doorways.Length; n++)
        {
            Doorway d = Doorways[(n + offset) % Doorways.Length];
            if (d.A != ctx.Room && d.B != ctx.Room) continue;

            Vector3 w = HouseMap.ToWorld(d.Plan);
            w.y = floorY;

            if (!string.IsNullOrEmpty(d.DoorName))
            {
                Door doorComp = FindDoor(ctx, d.DoorName, w);
                if (doorComp == null || !doorComp.IsOpen) continue;
            }

            float dist = FlatDistance(ctx.Player.position, w);
            if (dist < 2.6f || dist > 8.5f) continue;

            // Player should be able to notice the prints walking in from this doorway.
            if (ctx.AngleTo(w + Vector3.up * 0.25f) > 95f) continue;
            if (!ctx.Clear(w + Vector3.up * 0.28f, new Vector3(ctx.Player.position.x, floorY + 0.28f, ctx.Player.position.z))) continue;

            validCount++;
            if (Random.Range(0, validCount) == 0)
            {
                picked = d;
                doorWorld = w;
            }
        }
        return validCount > 0;
    }

    // ------------------------------------------------------------------ pooling & audio

    private void EnsurePool()
    {
        if (_pool != null && _poolRoot != null) return;
        _mpb = new MaterialPropertyBlock();
        _poolRoot = new GameObject("WetPrintsPool");
        _pool = new PrintSlot[PoolSize];

        for (int i = 0; i < PoolSize; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "WetPrint_" + i;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(_poolRoot.transform, false);
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            q.SetActive(false);

            _pool[i] = new PrintSlot
            {
                Go = q,
                Renderer = mr,
                Active = false
            };
        }
        _nextSlot = 0;
    }

    private void ApplyPrintAlpha(MeshRenderer mr, float alpha)
    {
        if (mr == null) return;
        _mpb.SetColor(BaseColorId, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
        mr.SetPropertyBlock(_mpb);
    }

    private void HideAllPrints()
    {
        if (_pool == null) return;
        for (int i = 0; i < _pool.Length; i++)
        {
            _pool[i].Active = false;
            if (_pool[i].Go != null && _pool[i].Go.activeSelf)
                _pool[i].Go.SetActive(false);
        }
        _nextSlot = 0;
    }

    private void DestroyPool()
    {
        if (_poolRoot != null)
        {
            Destroy(_poolRoot);
            _poolRoot = null;
        }
        _pool = null;
    }

    private void EnsureAudioHost(Vector3 where)
    {
        if (_audioHost != null) return;
        _audioHost = new GameObject("WetPrintsAudio");
        _audioHost.transform.position = where;
        _patSource = _audioHost.AddComponent<AudioSource>();
        _patSource.playOnAwake = false;
        _patSource.spatialBlend = 1f;
        _patSource.rolloffMode = AudioRolloffMode.Linear;
        _patSource.minDistance = 0.65f;
        _patSource.maxDistance = 10f;
        _patSource.dopplerLevel = 0f;
        _patSource.volume = 1f;
        AudioRouting.Route(_patSource, AudioRouting.Bus.Sfx);
    }

    private void PlayWetPat(Vector3 where, float volume, float pitch)
    {
        if (_audioHost == null || _patSource == null) EnsureAudioHost(where);
        _audioHost.transform.position = where + Vector3.up * 0.04f;

        AudioClip clip = SoundVariantBank.Pick(_bloodSplatFloor);
        if (clip == null) clip = SoundVariantBank.Pick(_stepWood);
        if (clip == null) clip = ProceduralAudio.Footstep(FootstepSurface.Wood, (_stepSeed++ % 4) + 1);
        if (clip == null) return;

        _patSource.pitch = pitch;
        _patSource.PlayOneShot(clip, volume);
    }

    private void DestroyAudioHost()
    {
        if (_audioHost != null)
        {
            Destroy(_audioHost);
            _audioHost = null;
            _patSource = null;
        }
    }

    private static Door FindDoor(EncounterContext ctx, string doorName, Vector3 worldPos)
    {
        if (ctx.Doors != null)
        {
            for (int i = 0; i < ctx.Doors.Length; i++)
                if (ctx.Doors[i] != null && ctx.Doors[i].name == doorName) return ctx.Doors[i];
        }
        return ctx.NearestDoor(worldPos, 1.3f);
    }

    private static bool IsMirrorRaised()
    {
        HandMirror m = HandMirror.Instance;
        return m != null && m.IsRaised;
    }

    private static bool IsValidIndoorState(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Cam == null) return false;
        if (HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        return IsMainFloor(ctx.Room);
    }

    private static bool IsMainFloor(HouseRoom room) =>
        room == HouseRoom.Living || room == HouseRoom.Kitchen || room == HouseRoom.Corridor
        || room == HouseRoom.Bedroom || room == HouseRoom.Pantry || room == HouseRoom.Grandfather;

    private static Vector3 FlatVector(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d;
    }

    private static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 d = FlatVector(from, to);
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
