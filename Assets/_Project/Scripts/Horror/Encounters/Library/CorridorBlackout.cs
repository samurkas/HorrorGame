using System.Collections;
using UnityEngine;

/// <summary>
/// Stepping into the corridor reveals a motionless figure far down the hall.
/// The flashlight stutters and cuts out in beats; each time the beam returns,
/// the figure stands closer and completely still until it stops roughly 1.3 m away.
/// One long dark second follows, then nothing is there. Turning away also ends
/// the encounter immediately with a cold breath behind the player's neck.
/// </summary>
public class CorridorBlackout : Encounter
{
    private const string FlickerKey = "enc_corridor_blackout";
    private const string FearKey = "enc_corridor_blackout";
    private const float MaxRunSeconds = 22f;

    [Header("Audio")]
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _floorCreak;
    [SerializeField] private AudioClip _monsterStingDark;

    private EncounterActorId _actorId;
    private bool _actorShown;
    private MonsterPresence _presence;
    private bool _presenceWasEnabled;
    private bool _forcedLightOff;
    private bool _hasStartSpot;
    private Vector3 _plannedStart;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited;

    public override EncounterWeight Weight => EncounterWeight.Strike;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 2, maxAct: 4, maxRuns: 2, cooldown: 210f, chance: 0.9f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) return false;
        if (ctx.Room != HouseRoom.Corridor) return false;
        if (ctx.Flashlight == null || !ctx.Flashlight.IsOn) return false;
        if (!TryPickActor(ctx, out _)) return false;

        _hasStartSpot = TryFindUnseenCorridorEnd(ctx, out _plannedStart);
        return _hasStartSpot;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null || ctx.Flashlight == null)
            yield break;

        if (!TryPickActor(ctx, out _actorId)) yield break;

        Vector3 startPos;
        if (_hasStartSpot && !IsSpotVisible(ctx, _plannedStart))
        {
            startPos = _plannedStart;
        }
        else if (!TryFindUnseenCorridorEnd(ctx, out startPos))
        {
            yield break;
        }
        _hasStartSpot = false;

        float deadline = Time.time + MaxRunSeconds;
        float figureHeight = _actorId == EncounterActorId.Karakoncolos ? 2.55f : 1.72f;

        // Place the figure while the chosen end of the corridor is out of view.
        Transform fig = ShowFrozen(ctx, _actorId, startPos, FlatDirection(startPos, ctx.Player.position));
        if (fig == null) yield break;

        // Brief random delay, then a subtle creak from the far end to invite a glance.
        float creakDelay = Random.Range(0.25f, 0.7f);
        float waitTimer = 0f;
        bool creakPlayed = false;
        bool spotted = false;

        while (waitTimer < 5.5f && Time.time < deadline)
        {
            if (ctx.Room != HouseRoom.Corridor) yield break;
            waitTimer += Time.deltaTime;
            if (!creakPlayed && waitTimer >= creakDelay)
            {
                creakPlayed = true;
                Sound(_floorCreak != null ? _floorCreak : ProceduralAudio.Creak(), startPos + Vector3.up * 0.2f, 0.45f, 1.2f, 16f);
            }

            if (ctx.CanSeeFigure(fig, figureHeight))
            {
                spotted = true;
                break;
            }
            yield return null;
        }

        if (!spotted) yield break;

        if (ctx.Tension != null) ctx.Tension.AddFright(0.32f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.42f);
        if (_monsterStingDark != null)
            Sound(_monsterStingDark, fig.position + Vector3.up * 1.4f, 0.48f, 1.5f, 18f);

        bool calmFlash = GameSettings.ReducedFlashing;
        float stopDist = Random.Range(1.25f, 1.42f);
        int maxSteps = calmFlash ? 3 : Random.Range(3, 5);

        // Let the player register the distant silhouette before the first stutter.
        bool turnedAway = false;
        yield return WatchHold(ctx, fig, figureHeight, Random.Range(0.65f, 1.05f), deadline, r => turnedAway = r);
        if (turnedAway)
        {
            yield return TurnedAwayEnding(ctx, deadline);
            yield break;
        }
        if (ctx.Room != HouseRoom.Corridor || Time.time >= deadline) yield break;

        Vector3 currentPos = fig.position;
        for (int step = 0; step < maxSteps && Time.time < deadline - 2.5f; step++)
        {
            if (ctx.Room != HouseRoom.Corridor) yield break;

            float distToPlayer = FlatDistance(currentPos, ctx.Player.position);
            if (distToPlayer <= stopDist + 0.15f) break;

            // 1) Stutter the flashlight before cutting out.
            float stutterDur = calmFlash ? Random.Range(0.35f, 0.5f) : Random.Range(0.22f, 0.42f);
            ctx.Flashlight.SetFlickerSource(FlickerKey, calmFlash ? 0.55f : 0.88f);
            yield return WatchHold(ctx, fig, figureHeight, stutterDur, deadline, r => turnedAway = r);
            ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (turnedAway)
            {
                yield return TurnedAwayEnding(ctx, deadline);
                yield break;
            }
            if (ctx.Room != HouseRoom.Corridor || Time.time >= deadline - 2.0f) yield break;

            // 2) Cut the flashlight off for a short dark beat and advance while dark.
            SetForcedBlackout(ctx, true);
            float darkDur = calmFlash ? Random.Range(0.55f, 0.8f) : Random.Range(0.34f, 0.58f);
            yield return WaitSimple(darkDur, deadline);

            int remainingSteps = Mathf.Max(1, maxSteps - step);
            Vector3 nextPos = ComputeStepPosition(ctx, currentPos, stopDist, remainingSteps);
            currentPos = nextPos;
            fig.SetPositionAndRotation(currentPos, Quaternion.LookRotation(FlatDirection(currentPos, ctx.Player.position), Vector3.up));

            if (step == 0 || step == maxSteps - 1)
                Sound(_floorCreak != null ? _floorCreak : ProceduralAudio.Creak(), currentPos + Vector3.up * 0.15f, 0.42f, 0.8f, 12f);

            // 3) Return the beam: the figure is closer and completely still.
            SetForcedBlackout(ctx, false);
            float fear = Mathf.Lerp(0.52f, 0.88f, (step + 1f) / maxSteps);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, fear);
            if (ctx.Tension != null) ctx.Tension.AddFright(0.14f);

            float litHold = Random.Range(0.75f, 1.15f);
            yield return WatchHold(ctx, fig, figureHeight, litHold, deadline, r => turnedAway = r);
            if (turnedAway)
            {
                yield return TurnedAwayEnding(ctx, deadline);
                yield break;
            }
            if (FlatDistance(currentPos, ctx.Player.position) <= stopDist + 0.15f) break;
        }

        // Hold one final tense moment at ~1.3 m, then one long dark second and nothing is there.
        if (Time.time < deadline - 1.5f && ctx.Room == HouseRoom.Corridor)
        {
            yield return WatchHold(ctx, fig, figureHeight, Random.Range(0.55f, 0.85f), deadline, r => turnedAway = r);
            if (turnedAway)
            {
                yield return TurnedAwayEnding(ctx, deadline);
                yield break;
            }

            if (ctx.Ambient != null) ctx.Ambient.DuckForScare(2.0f);
            SetForcedBlackout(ctx, true);
            HideActor(ctx);

            float longDark = Random.Range(1.05f, 1.35f);
            yield return WaitSimple(longDark, deadline);

            SetForcedBlackout(ctx, false);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.3f);
            yield return WaitSimple(0.55f, deadline);
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (ctx != null)
        {
            if (ctx.Flashlight != null)
            {
                ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
                if (_forcedLightOff && !ctx.Flashlight.IsOn) ctx.Flashlight.SetOn(true);
            }
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
        }
        _forcedLightOff = false;
        HideActor(ctx);
        _hasStartSpot = false;
    }

    private IEnumerator TurnedAwayEnding(EncounterContext ctx, float deadline)
    {
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        SetForcedBlackout(ctx, false);
        HideActor(ctx);

        Vector3 neckSpot = ctx.Eye - ctx.LookFlat * 0.55f + Vector3.Cross(Vector3.up, ctx.LookFlat) * Random.Range(-0.18f, 0.18f);
        AudioClip breath = _monsterBreathClose != null ? _monsterBreathClose : ProceduralAudio.CloseBreath();
        Sound(breath, neckSpot, 0.92f, 0.5f, 8f);

        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.78f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.35f);
        if (ctx.Cold != null) ctx.Cold.ApplyColdShock(0.04f, 0f);

        yield return WaitSimple(Random.Range(0.85f, 1.2f), deadline);
    }

    private IEnumerator WatchHold(EncounterContext ctx, Transform fig, float height, float duration, float deadline, System.Action<bool> onTurnedAway)
    {
        onTurnedAway(false);
        float t = 0f;
        float awayTime = 0f;
        while (t < duration && Time.time < deadline)
        {
            if (ctx.Room != HouseRoom.Corridor) yield break;
            t += Time.deltaTime;

            Vector3 chest = fig.position + Vector3.up * (height * 0.6f);
            if (ctx.AngleTo(chest) > 95f)
            {
                awayTime += Time.deltaTime;
                if (awayTime >= 0.12f)
                {
                    onTurnedAway(true);
                    yield break;
                }
            }
            else
            {
                awayTime = 0f;
            }
            yield return null;
        }
    }

    private static IEnumerator WaitSimple(float duration, float deadline)
    {
        float end = Mathf.Min(Time.time + duration, deadline);
        while (Time.time < end) yield return null;
    }

    private void SetForcedBlackout(EncounterContext ctx, bool dark)
    {
        if (ctx == null || ctx.Flashlight == null) return;
        if (dark)
        {
            if (ctx.Flashlight.IsOn)
            {
                _forcedLightOff = true;
                ctx.Flashlight.SetOn(false);
            }
        }
        else if (_forcedLightOff)
        {
            _forcedLightOff = false;
            ctx.Flashlight.SetOn(true);
        }
    }

    private Transform ShowFrozen(EncounterContext ctx, EncounterActorId id, Vector3 floor, Vector3 facing)
    {
        Transform fig = ctx.Actors.Show(id, floor, facing);
        if (fig == null) return null;

        _actorShown = true;
        _presence = fig.GetComponentInChildren<MonsterPresence>(true);
        if (_presence != null)
        {
            _presenceWasEnabled = _presence.enabled;
            _presence.enabled = false;
        }
        ctx.Actors.SetAnimationSpeed(id, 0f);
        return fig;
    }

    private void HideActor(EncounterContext ctx)
    {
        if (_presence != null)
        {
            _presence.enabled = _presenceWasEnabled;
            _presence = null;
        }
        if (_actorShown && ctx != null && ctx.Actors != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _actorShown = false;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        if (ctx.Actors.Has(EncounterActorId.Karakoncolos))
        {
            id = EncounterActorId.Karakoncolos;
            return true;
        }
        if (ctx.Actors.Has(EncounterActorId.Frozen))
        {
            id = EncounterActorId.Frozen;
            return true;
        }
        id = EncounterActorId.Karakoncolos;
        return false;
    }

    private static bool TryFindUnseenCorridorEnd(EncounterContext ctx, out Vector3 worldPos)
    {
        float floorPlanY = 0f;
        float zJitterA = Random.Range(5.65f, 6.35f);
        float zJitterB = Random.Range(5.65f, 6.35f);

        Vector3 westPlan = new Vector3(Random.Range(0.95f, 1.85f), floorPlanY, zJitterA);
        Vector3 eastPlan = new Vector3(Random.Range(10.15f, 11.05f), floorPlanY, zJitterB);

        bool westFirst = Random.value < 0.5f;
        Vector3 first = HouseMap.ToWorld(westFirst ? westPlan : eastPlan);
        Vector3 second = HouseMap.ToWorld(westFirst ? eastPlan : westPlan);

        if (IsValidStartSpot(ctx, first)) { worldPos = first; return true; }
        if (IsValidStartSpot(ctx, second)) { worldPos = second; return true; }

        worldPos = Vector3.zero;
        return false;
    }

    private static bool IsValidStartSpot(EncounterContext ctx, Vector3 worldPos)
    {
        if (FlatDistance(worldPos, ctx.Player.position) < 5.0f) return false;
        if (!ctx.Fits(worldPos, 0.28f, 1.8f)) return false;
        return !IsSpotVisible(ctx, worldPos);
    }

    private static bool IsSpotVisible(EncounterContext ctx, Vector3 floorPos) =>
        ctx.CanSee(floorPos + Vector3.up * 1.75f)
        || ctx.CanSee(floorPos + Vector3.up * 1.1f)
        || ctx.CanSee(floorPos + Vector3.up * 0.45f);

    private static Vector3 ComputeStepPosition(EncounterContext ctx, Vector3 currentWorld, float stopDist, int remainingSteps)
    {
        Vector3 playerPos = ctx.Player.position;
        Vector3 toPlayer = playerPos - currentWorld;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;
        if (dist <= stopDist + 0.05f) return currentWorld;

        float targetDist = Mathf.Max(stopDist, dist - (dist - stopDist) / remainingSteps);
        Vector3 dir = toPlayer / dist;
        Vector3 cand = playerPos - dir * targetDist;
        cand.y = HouseMap.FloorY(HouseRoom.Corridor);

        // Keep candidate tucked cleanly inside corridor Z bounds in plan space.
        Vector3 plan = HouseMap.ToPlan(cand);
        plan.x = Mathf.Clamp(plan.x, 0.65f, 11.35f);
        plan.z = Mathf.Clamp(plan.z + Random.Range(-0.18f, 0.18f), 5.55f, 6.45f);
        plan.y = 0f;
        Vector3 adjusted = HouseMap.ToWorld(plan);

        if (ctx.Fits(adjusted, 0.26f, 1.8f)) return adjusted;
        if (ctx.Fits(cand, 0.26f, 1.8f)) return cand;
        return currentWorld;
    }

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
