using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// While the player stands in a dark room or the corridor with their torch on, a second torch beam
/// comes on at hand height 6 to 11 m away at the far end of a line of sight. It repeats the player's
/// movements about 0.6 s late like a reflection, then stops copying and turns straight at the player.
/// Switching the player's torch off extinguishes it and draws a single nearer footstep; walking
/// towards it or keeping it lit for about six seconds puts it out with the player's own torch click.
/// </summary>
public class SecondTorch : Encounter
{
    private const float MinDistance = 6.0f;
    private const float MaxDistance = 11.0f;
    private const float HandHeight = 1.18f;
    private const float ReflectionDelay = 0.6f;
    private const float MaxBeamRange = 13.5f;
    private const float MaxRunSeconds = 22f;
    private const float HistorySampleInterval = 0.02f;
    private const int HistoryCapacity = 64;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _stepWood;

    // Candidate room/corridor spots in plan metres (converted via HouseMap.ToWorld).
    private static readonly Vector3[] PlanSpots =
    {
        new Vector3(0.95f, 0f, 6.00f),   // corridor west end
        new Vector3(1.85f, 0f, 6.00f),   // corridor west-mid
        new Vector3(11.05f, 0f, 6.00f),  // corridor east end
        new Vector3(10.15f, 0f, 6.00f),  // corridor east-mid
        new Vector3(2.45f, 0f, 8.65f),   // bedroom beyond doorway
        new Vector3(6.75f, 0f, 8.65f),   // pantry beyond doorway
        new Vector3(10.25f, 0f, 8.65f),  // grandfather's room beyond doorway
        new Vector3(3.00f, 0f, 3.35f),   // living room seen from corridor
        new Vector3(2.20f, 0f, 2.50f),   // living room seen from kitchen
        new Vector3(9.00f, 0f, 3.35f),   // kitchen seen from corridor
        new Vector3(9.60f, 0f, 2.50f),   // kitchen seen from living
        new Vector3(10.65f, 0f, -1.75f), // barn beyond kitchen doorway
    };

    private struct AimSample
    {
        public float Time;
        public float Yaw;
        public float Pitch;
    }

    private readonly AimSample[] _history = new AimSample[HistoryCapacity];
    private readonly RaycastHit[] _wallHits = new RaycastHit[12];
    private int _historyHead;
    private int _historyCount;
    private float _nextSampleAt;

    private GameObject _rig;
    private Light _spotLight;
    private Transform _flareTransform;
    private Renderer _flareRenderer;
    private Material _flareMat;
    private Texture2D _flareTex;
    private MaterialPropertyBlock _flareBlock;
    private float _seed;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 2, maxAct: 4, maxRuns: 2, cooldown: 175f, chance: 1.0f);

    private void OnDestroy() => DestroyRig();

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsEligibleState(ctx)) return false;
        return TryPickSpot(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!IsEligibleState(ctx)) yield break;
        if (!TryPickSpot(ctx, out Vector3 floorSpot, out Vector3 origin)) yield break;

        EnsureRig();
        if (_rig == null || _spotLight == null) yield break;

        float deadline = Time.time + MaxRunSeconds;
        float initialDist = FlatDistance(ctx.Player.position, floorSpot);
        Vector3 axisToPlayer = FlatDirection(origin, ctx.Player.position);
        Vector3 axisToTorch = -axisToPlayer;

        // Match the player's torch colour and cone while keeping shadows off.
        Light playerBeam = ctx.Flashlight.Beam;
        Color beamColor = playerBeam != null ? playerBeam.color : new Color(1f, 0.90f, 0.72f);
        float baseIntensity = GameSettings.ReducedFlashing ? 14f : 19f;
        _spotLight.color = beamColor;
        _spotLight.spotAngle = playerBeam != null ? Mathf.Clamp(playerBeam.spotAngle, 38f, 62f) : 48f;
        _spotLight.innerSpotAngle = playerBeam != null ? Mathf.Clamp(playerBeam.innerSpotAngle, 12f, 28f) : 18f;
        _spotLight.intensity = 0f;
        _spotLight.range = 2f;

        _seed = Random.value * 100f;
        ResetHistory();
        SamplePlayerAim(ctx, axisToTorch, out float startYaw, out float startPitch);
        RecordHistory(Time.time, startYaw, startPitch);

        Vector3 currentAim = ComputeReflectedAim(axisToPlayer, startYaw, startPitch);
        _rig.transform.position = origin;
        _rig.transform.rotation = Quaternion.LookRotation(currentAim, Vector3.up);
        _rig.SetActive(true);
        _spotLight.enabled = true;

        // Faint distant switch click as the second torch comes on.
        Sound(ProceduralAudio.SwitchClick(), origin, 0.34f, 1.2f, 16f);

        float startedAt = Time.time;
        float mirrorDuration = Random.Range(3.2f, 4.3f);
        float stareHoldLimit = Random.Range(5.6f, 6.4f);
        float stareStartedAt = -1f;
        float warmUp = 0f;
        float outOfSightTime = 0f;
        bool staring = false;
        bool switchedOffByPlayer = false;
        bool endedByApproachOrTime = false;

        while (Time.time < deadline)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors))
                break;

            // If the player switches their torch off, it goes off too and a single step is heard nearer.
            if (ctx.Flashlight == null || !ctx.Flashlight.IsOn)
            {
                switchedOffByPlayer = true;
                break;
            }

            // Walking towards it puts it out with the player's own torch click.
            float dist = FlatDistance(ctx.Player.position, floorSpot);
            if (dist <= 4.1f || initialDist - dist >= 1.85f)
            {
                endedByApproachOrTime = true;
                break;
            }

            // If the player breaks line of sight for too long, end quietly.
            bool sightClear = ctx.Clear(ctx.Eye, origin);
            if (!sightClear)
            {
                outOfSightTime += Time.deltaTime;
                if (outOfSightTime >= 2.2f) break;
            }
            else
            {
                outOfSightTime = 0f;
            }

            // Refresh horizontal axis gently as the player shifts around.
            axisToPlayer = FlatDirection(origin, ctx.Player.position);
            axisToTorch = -axisToPlayer;

            if (Time.time >= _nextSampleAt)
            {
                SamplePlayerAim(ctx, axisToTorch, out float yawNow, out float pitchNow);
                RecordHistory(Time.time, yawNow, pitchNow);
                _nextSampleAt = Time.time + HistorySampleInterval;
            }

            float elapsed = Time.time - startedAt;
            if (!staring && elapsed >= mirrorDuration)
            {
                staring = true;
                stareStartedAt = Time.time;
                if (ctx.Tension != null) ctx.Tension.AddFright(0.22f);
            }

            if (staring && Time.time - stareStartedAt >= stareHoldLimit)
            {
                endedByApproachOrTime = true;
                break;
            }

            Vector3 desiredAim;
            float turnRate;
            if (!staring)
            {
                EvaluateDelayedAim(Time.time - ReflectionDelay, out float delayedYaw, out float delayedPitch);
                desiredAim = ComputeReflectedAim(axisToPlayer, delayedYaw, delayedPitch);
                turnRate = GameSettings.ReducedMotion ? 7f : 13f;
                // Subtle hand drop when the player lowers their torch.
                float dropOffset = Mathf.Clamp(delayedPitch / 55f, -0.14f, 0.08f);
                _rig.transform.position = origin + Vector3.up * dropOffset;
            }
            else
            {
                Vector3 toEye = ctx.Eye - _rig.transform.position;
                desiredAim = toEye.sqrMagnitude > 0.001f ? toEye.normalized : axisToPlayer;
                turnRate = GameSettings.ReducedMotion ? 2.8f : 4.6f;
                _rig.transform.position = Vector3.Lerp(_rig.transform.position, origin, 1f - Mathf.Exp(-4f * Time.deltaTime));
            }

            float smooth = 1f - Mathf.Exp(-turnRate * Time.deltaTime);
            currentAim = Vector3.Slerp(currentAim, desiredAim, smooth).normalized;
            _rig.transform.rotation = Quaternion.LookRotation(currentAim, Vector3.up);

            // Never shine through walls: clamp the unshadowed spotlight's range to the nearest solid surface.
            Vector3 rigPos = _rig.transform.position;
            float hitDist = MeasureWallDistance(rigPos, currentAim, ctx.Player);
            _spotLight.range = Mathf.Clamp(hitDist + 0.12f, 0.9f, MaxBeamRange);

            float warmSpeed = GameSettings.ReducedFlashing ? 3.5f : 6.0f;
            warmUp = Mathf.MoveTowards(warmUp, 1f, Time.deltaTime * warmSpeed);

            float flicker = GameSettings.ReducedFlashing
                ? 1f
                : Mathf.Lerp(0.92f, 1.0f, Mathf.PerlinNoise(_seed, Time.time * 7.5f));
            _spotLight.intensity = baseIntensity * warmUp * flicker;

            UpdateFlare(ctx, rigPos, currentAim, beamColor, warmUp * flicker, sightClear);
            yield return null;
        }

        // Extinguish the second torch immediately.
        HideRig();

        if (switchedOffByPlayer)
        {
            Sound(ProceduralAudio.SwitchClick(), origin, 0.30f, 1.2f, 16f);

            // Pause a beat in the dark, then a single step is heard nearer along the line from the torch.
            float stepDelay = Random.Range(0.32f, 0.54f);
            float waitUntil = Mathf.Min(Time.time + stepDelay, deadline);
            while (Time.time < waitUntil) yield return null;

            if (!HideSpot.IsPlayerHidden && (ctx.Cold == null || !ctx.Cold.IsOutdoors))
            {
                Vector3 stepSpot = PickNearerStepSpot(ctx, floorSpot);
                AudioClip step = _stepWood != null ? _stepWood : ProceduralAudio.Footstep(FootstepSurface.Wood, 2);
                Sound(step, stepSpot, 0.58f, 0.9f, 14f);
                if (ctx.Tension != null) ctx.Tension.AddFright(0.18f);
            }
        }
        else if (endedByApproachOrTime)
        {
            // Goes out with the click of the player's own torch, and there is nothing there.
            Sound(ProceduralAudio.SwitchClick(), origin, 0.52f, 1.5f, 18f);
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        HideRig();
        ResetHistory();
    }

    // ------------------------------------------------------------------ spot selection & line-of-sight checks

    private static bool IsEligibleState(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Cam == null) return false;
        if (HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        if (ctx.Flashlight == null || !ctx.Flashlight.IsOn || ctx.Flashlight.Beam == null) return false;
        return IsDarkOrCorridor(ctx, ctx.Room);
    }

    private static bool IsDarkOrCorridor(EncounterContext ctx, HouseRoom room)
    {
        if (room == HouseRoom.None || room == HouseRoom.Yard || room == HouseRoom.Attic) return false;
        if (room == HouseRoom.Corridor) return true;
        if (room == HouseRoom.Living && ctx.Stove != null && ctx.Stove.IsLit) return false;
        return true;
    }

    private bool TryPickSpot(EncounterContext ctx, out Vector3 floorSpot, out Vector3 origin)
    {
        floorSpot = Vector3.zero;
        origin = Vector3.zero;

        Vector3 playerPos = ctx.Player.position;
        float playerFloorY = HouseMap.FloorY(ctx.Room);
        int validCount = 0;

        int offset = Random.Range(0, PlanSpots.Length);
        for (int n = 0; n < PlanSpots.Length; n++)
        {
            Vector3 worldFloor = HouseMap.ToWorld(PlanSpots[(n + offset) % PlanSpots.Length]);
            if (Physics.Raycast(worldFloor + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                worldFloor.y = ground.point.y;
            else
                worldFloor.y = playerFloorY;

            if (Mathf.Abs(worldFloor.y - playerFloorY) > 0.45f) continue;

            float dist = FlatDistance(playerPos, worldFloor);
            if (dist < MinDistance || dist > MaxDistance) continue;

            HouseRoom spotRoom = HouseMap.RoomAt(worldFloor);
            if (!IsDarkOrCorridor(ctx, spotRoom)) continue;
            // Must be in another dark room, or at the far end of the corridor while in the corridor.
            if (spotRoom == ctx.Room && ctx.Room != HouseRoom.Corridor) continue;

            Vector3 candOrigin = worldFloor + Vector3.up * HandHeight;
            // Must lie within the player's current forward field of view so they actually witness it.
            if (ctx.AngleTo(candOrigin) > 52f) continue;
            if (!ctx.Clear(ctx.Eye, candOrigin)) continue;
            // Keep clear of walls/furniture right at the lamp origin.
            if (Physics.CheckSphere(candOrigin, 0.22f, ~0, QueryTriggerInteraction.Ignore)) continue;

            validCount++;
            if (Random.Range(0, validCount) == 0)
            {
                floorSpot = worldFloor;
                origin = candOrigin;
            }
        }

        if (validCount > 0) return true;

        // Fallback probe directly down the player's current sightline (e.g. down a long corridor stretch).
        Vector3 dir = ctx.LookFlat;
        for (float d = 10.2f; d >= 6.4f; d -= 1.2f)
        {
            Vector3 probe = playerPos + dir * d;
            if (!Physics.Raycast(probe + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (ground.normal.y < 0.9f || Mathf.Abs(ground.point.y - playerFloorY) > 0.45f) continue;
            probe.y = ground.point.y;

            HouseRoom probeRoom = HouseMap.RoomAt(probe);
            if (!IsDarkOrCorridor(ctx, probeRoom)) continue;
            if (probeRoom == ctx.Room && ctx.Room != HouseRoom.Corridor) continue;

            Vector3 candOrigin = probe + Vector3.up * HandHeight;
            if (!ctx.Clear(ctx.Eye, candOrigin)) continue;
            if (Physics.CheckSphere(candOrigin, 0.24f, ~0, QueryTriggerInteraction.Ignore)) continue;

            floorSpot = probe;
            origin = candOrigin;
            return true;
        }

        return false;
    }

    private float MeasureWallDistance(Vector3 origin, Vector3 dir, Transform player)
    {
        const float startOffset = 0.12f;
        int count = Physics.RaycastNonAlloc(origin + dir * startOffset, dir, _wallHits, MaxBeamRange, ~0, QueryTriggerInteraction.Ignore);
        float closest = MaxBeamRange;
        for (int i = 0; i < count; i++)
        {
            Transform t = _wallHits[i].transform;
            if (player != null && t.IsChildOf(player)) continue;
            float d = _wallHits[i].distance + startOffset;
            if (d < closest) closest = d;
        }
        return closest;
    }

    private static Vector3 PickNearerStepSpot(EncounterContext ctx, Vector3 torchFloor)
    {
        Vector3 toTorch = torchFloor - ctx.Player.position;
        toTorch.y = 0f;
        float dist = toTorch.magnitude;
        if (dist < 0.5f) return torchFloor;
        float nearer = Mathf.Clamp(dist * 0.55f, 2.4f, Mathf.Max(2.4f, dist - 1.5f));
        Vector3 pt = ctx.Player.position + (toTorch / dist) * nearer;
        if (Physics.Raycast(pt + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 1.2f, ~0, QueryTriggerInteraction.Ignore))
            pt.y = hit.point.y;
        else
            pt.y = ctx.Player.position.y;
        return pt;
    }

    // ------------------------------------------------------------------ delayed aim reflection

    private static void SamplePlayerAim(EncounterContext ctx, Vector3 axisToTorch, out float yaw, out float pitch)
    {
        Transform t = ctx.Flashlight != null && ctx.Flashlight.Beam != null
            ? ctx.Flashlight.Beam.transform
            : ctx.Cam.transform;
        Vector3 fwd = t.forward;
        Vector3 flat = fwd;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.0001f) flat = axisToTorch;
        else flat.Normalize();

        yaw = Vector3.SignedAngle(axisToTorch, flat, Vector3.up);
        pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;
    }

    private static Vector3 ComputeReflectedAim(Vector3 axisToPlayer, float delayedYaw, float delayedPitch)
    {
        // Reflected horizontally: turning the player's torch left turns the facing beam toward the same wall side.
        float reflectedYaw = Mathf.Clamp(-delayedYaw, -62f, 62f);
        float reflectedPitch = Mathf.Clamp(delayedPitch, -40f, 30f);
        Vector3 flat = Quaternion.AngleAxis(reflectedYaw, Vector3.up) * axisToPlayer;
        Vector3 rightAxis = Vector3.Cross(Vector3.up, flat).normalized;
        return (Quaternion.AngleAxis(-reflectedPitch, rightAxis) * flat).normalized;
    }

    private void ResetHistory()
    {
        _historyHead = 0;
        _historyCount = 0;
        _nextSampleAt = 0f;
    }

    private void RecordHistory(float time, float yaw, float pitch)
    {
        if (_historyCount > 0)
            _historyHead = (_historyHead + 1) % HistoryCapacity;
        _history[_historyHead] = new AimSample { Time = time, Yaw = yaw, Pitch = pitch };
        if (_historyCount < HistoryCapacity) _historyCount++;
    }

    private void EvaluateDelayedAim(float targetTime, out float yaw, out float pitch)
    {
        if (_historyCount == 0)
        {
            yaw = 0f;
            pitch = 0f;
            return;
        }
        int oldest = (_historyHead - _historyCount + 1 + HistoryCapacity) % HistoryCapacity;
        if (_historyCount == 1 || targetTime <= _history[oldest].Time)
        {
            yaw = _history[oldest].Yaw;
            pitch = _history[oldest].Pitch;
            return;
        }

        int prevIdx = oldest;
        for (int i = 1; i < _historyCount; i++)
        {
            int idx = (oldest + i) % HistoryCapacity;
            if (_history[idx].Time >= targetTime)
            {
                AimSample a = _history[prevIdx];
                AimSample b = _history[idx];
                float span = Mathf.Max(0.0001f, b.Time - a.Time);
                float u = Mathf.Clamp01((targetTime - a.Time) / span);
                yaw = Mathf.Lerp(a.Yaw, b.Yaw, u);
                pitch = Mathf.Lerp(a.Pitch, b.Pitch, u);
                return;
            }
            prevIdx = idx;
        }

        yaw = _history[_historyHead].Yaw;
        pitch = _history[_historyHead].Pitch;
    }

    // ------------------------------------------------------------------ light & unlit flare quad (made once)

    private void EnsureRig()
    {
        if (_rig != null) return;

        _rig = new GameObject("SecondTorchRig");
        _rig.SetActive(false);

        _spotLight = _rig.AddComponent<Light>();
        _spotLight.type = LightType.Spot;
        _spotLight.shadows = LightShadows.None;
        _spotLight.renderMode = LightRenderMode.ForcePixel;
        _spotLight.spotAngle = 48f;
        _spotLight.innerSpotAngle = 18f;
        _spotLight.range = 8f;
        _spotLight.intensity = 0f;
        _spotLight.enabled = false;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "SecondTorchFlare";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(_rig.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 0.04f);
        _flareTransform = quad.transform;

        _flareTex = BuildFlareTexture();
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        _flareMat = new Material(unlit);
        if (_flareMat.HasProperty("_BaseMap")) _flareMat.SetTexture("_BaseMap", _flareTex);
        if (_flareMat.HasProperty("_Surface")) _flareMat.SetFloat("_Surface", 1f);
        if (_flareMat.HasProperty("_Blend")) _flareMat.SetFloat("_Blend", 1f); // Additive
        if (_flareMat.HasProperty("_SrcBlend")) _flareMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (_flareMat.HasProperty("_DstBlend")) _flareMat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (_flareMat.HasProperty("_ZWrite")) _flareMat.SetFloat("_ZWrite", 0f);
        if (_flareMat.HasProperty("_Cull")) _flareMat.SetFloat("_Cull", 0f);
        _flareMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _flareMat.SetOverrideTag("RenderType", "Transparent");
        _flareMat.renderQueue = (int)RenderQueue.Transparent + 2;

        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _flareMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        _flareRenderer = mr;
        _flareBlock = new MaterialPropertyBlock();
    }

    private void UpdateFlare(EncounterContext ctx, Vector3 rigPos, Vector3 beamDir, Color beamColor, float factor, bool visible)
    {
        if (_flareRenderer == null || _flareTransform == null) return;
        _flareRenderer.enabled = visible && factor > 0.01f;
        if (!_flareRenderer.enabled) return;

        Vector3 toEye = ctx.Eye - rigPos;
        float dist = toEye.magnitude;
        if (dist < 0.05f) return;
        Vector3 dirToEye = toEye / dist;

        // Quad front face is -Z, so point +Z away from the camera to face the player.
        _flareTransform.rotation = Quaternion.LookRotation(-dirToEye, Vector3.up);

        // Glare swells when the beam points directly into the player's eyes, hiding anything behind it.
        float align = Mathf.Clamp01(Vector3.Dot(beamDir, dirToEye));
        float glare = Mathf.Pow(align, 2.2f);
        float maxScale = GameSettings.ReducedFlashing ? 0.34f : 0.48f;
        float scale = Mathf.Lerp(0.14f, maxScale, glare);
        _flareTransform.localScale = new Vector3(scale, scale, 1f);

        float alpha = Mathf.Lerp(0.26f, GameSettings.ReducedFlashing ? 0.72f : 0.96f, glare) * factor;
        Color c = Color.Lerp(beamColor, Color.white, glare * 0.65f);
        c.a = alpha;
        _flareBlock.SetColor(BaseColorId, c);
        _flareRenderer.SetPropertyBlock(_flareBlock);
    }

    private static Texture2D BuildFlareTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Exp(-r * r * 14f);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) * 0.55f;
                float a = Mathf.Clamp01(core + halo);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private void HideRig()
    {
        if (_spotLight != null)
        {
            _spotLight.intensity = 0f;
            _spotLight.enabled = false;
        }
        if (_rig != null && _rig.activeSelf)
            _rig.SetActive(false);
    }

    private void DestroyRig()
    {
        if (_rig != null)
        {
            Destroy(_rig);
            _rig = null;
            _spotLight = null;
            _flareTransform = null;
            _flareRenderer = null;
        }
        if (_flareMat != null)
        {
            Destroy(_flareMat);
            _flareMat = null;
        }
        if (_flareTex != null)
        {
            Destroy(_flareTex);
            _flareTex = null;
        }
    }

    private static Vector3 FlatDirection(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
