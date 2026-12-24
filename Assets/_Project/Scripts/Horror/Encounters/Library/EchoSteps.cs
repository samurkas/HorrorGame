using System.Collections;
using UnityEngine;

/// <summary>
/// While the player walks indoors, a second set of footsteps falls in with theirs half a beat late,
/// trailing along the path they came from. Each time they stop, the follower takes one step too many
/// and closes the distance (about 5 m, 3.5 m, 2.2 m, 1.3 m). Turning round shows nothing. At the last
/// stop there is no extra step, only one slow breath close behind. Raising the hand mirror toward it
/// ends the encounter early with a hurried retreat of steps.
/// </summary>
public class EchoSteps : Encounter
{
    private const float MaxRunSeconds = 68f;
    private const float IdleAbandonSeconds = 18f;
    private const float StrideMeters = 1.35f;
    private const float TrailSampleStep = 0.35f;
    private const int TrailCapacity = 64;

    private static readonly float[] StopDistances = { 5.0f, 3.5f, 2.2f, 1.3f };

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _stepWood;
    [SerializeField] private AudioClip _floorCreak;
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _monsterBreathClose;

    private FirstPersonController _fpc;
    private CharacterController _cc;
    private bool _cachedPlayer;

    private readonly Vector3[] _trail = new Vector3[TrailCapacity];
    private int _trailHead;
    private int _trailCount;

    private GameObject _audioHost;
    private AudioSource _stepSource;
    private AudioLowPassFilter _lowPass;
    private int _stepSeed = 1;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 2, cooldown: 165f, chance: 1.0f);

    private void Start() => CachePlayerRefs();

    private void OnDestroy() => DestroyAudioHost();

    public override bool CanRun(EncounterContext ctx)
    {
        if (!_cachedPlayer) CachePlayerRefs();
        if (IsDisallowed(ctx)) return false;
        return _fpc != null && _fpc.CurrentSpeed > 0.45f;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!_cachedPlayer) CachePlayerRefs();
        if (IsDisallowed(ctx)) yield break;

        float deadline = Time.time + MaxRunSeconds;

        // If forced while the player stands still, wait briefly for them to walk indoors.
        float startWaitUntil = Time.time + 6f;
        while (_fpc != null && _fpc.CurrentSpeed <= 0.35f && Time.time < startWaitUntil && Time.time < deadline)
        {
            if (IsDisallowed(ctx)) yield break;
            yield return null;
        }
        if (IsDisallowed(ctx) || (_fpc != null && _fpc.CurrentSpeed <= 0.35f)) yield break;

        EnsureAudioHost(ctx.Player.position);
        ResetTrail(ctx.Player.position);
        _stepSeed = Random.Range(1, 100);

        int stopIndex = 0;
        float currentDist = StopDistances[0];
        float walkedSinceStep = StrideMeters * 0.45f;
        float walkedThisLeg = 0f;
        float lastStrideAt = Time.time;
        float strideInterval = 0.58f;

        bool hasPendingEcho = false;
        float pendingEchoAt = 0f;
        bool wasMoving = true;
        float stoppedFor = 0f;
        float idleSinceStop = 0f;
        bool handledThisStop = false;
        float mirrorHold = 0f;

        while (Time.time < deadline && stopIndex < StopDistances.Length)
        {
            if (IsDisallowed(ctx)) yield break;

            float dt = Time.deltaTime;
            Vector3 playerPos = ctx.Player.position;
            RecordTrailPoint(playerPos);

            // Smoothly tighten distance toward the current stop's distance as the player walks.
            float targetDist = StopDistances[stopIndex];
            float speed = _fpc != null ? _fpc.CurrentSpeed : 0f;
            bool moving = speed > 0.3f && (_cc == null || _cc.isGrounded);

            if (moving)
            {
                currentDist = Mathf.MoveTowards(currentDist, targetDist, dt * 3.5f);
                float deltaWalk = speed * dt;
                walkedSinceStep += deltaWalk;
                walkedThisLeg += deltaWalk;
                stoppedFor = 0f;
                idleSinceStop = 0f;
                wasMoving = true;
                handledThisStop = false;

                if (walkedSinceStep >= StrideMeters)
                {
                    walkedSinceStep -= StrideMeters;
                    float now = Time.time;
                    float measured = now - lastStrideAt;
                    if (measured > 0.22f && measured < 1.3f)
                        strideInterval = Mathf.Lerp(strideInterval, measured, 0.5f);
                    lastStrideAt = now;

                    // Schedule the follower's step half a beat late.
                    float halfBeat = Mathf.Clamp(strideInterval * 0.5f, 0.20f, 0.42f);
                    hasPendingEcho = true;
                    pendingEchoAt = now + halfBeat;
                }
            }
            else
            {
                stoppedFor += dt;
                idleSinceStop += dt;
                if (idleSinceStop > IdleAbandonSeconds) yield break;

                // Player has stopped after walking a real stretch: resolve this stop.
                if (wasMoving && !handledThisStop && stoppedFor >= 0.14f)
                {
                    wasMoving = false;
                    if (walkedThisLeg >= 0.9f)
                    {
                        handledThisStop = true;
                        walkedThisLeg = 0f;
                        bool isLastStop = stopIndex >= StopDistances.Length - 1;

                        if (isLastStop)
                        {
                            // At the last stop: no extra step, only one slow breath close behind.
                            hasPendingEcho = false;
                            yield return PlayFinalBreath(ctx, deadline);
                            yield break;
                        }

                        // Exactly one step too many, half a beat late, then silence.
                        float extraAt = hasPendingEcho
                            ? Mathf.Clamp(pendingEchoAt, Time.time + 0.08f, Time.time + 0.42f)
                            : Time.time + Mathf.Clamp(strideInterval * 0.48f, 0.22f, 0.38f);
                        hasPendingEcho = false;

                        while (Time.time < extraAt && Time.time < deadline)
                        {
                            if (IsDisallowed(ctx)) yield break;
                            if (CheckMirrorRetreat(ctx, currentDist, ref mirrorHold))
                            {
                                yield return PlayMirrorRetreat(ctx, currentDist, deadline);
                                yield break;
                            }
                            yield return null;
                        }

                        if (IsDisallowed(ctx)) yield break;
                        Vector3 extraSpot = SampleEchoPoint(ctx, currentDist);
                        PlayEchoStep(ctx, extraSpot, stopIndex, true);

                        stopIndex++;
                        idleSinceStop = 0f;
                        continue;
                    }
                    else
                    {
                        // Tiny shuffle: discard any pending step so it never double-steps.
                        hasPendingEcho = false;
                    }
                }
            }

            // Fire normal walking echo step half a beat behind the player's own stride.
            if (moving && hasPendingEcho && Time.time >= pendingEchoAt)
            {
                hasPendingEcho = false;
                Vector3 stepSpot = SampleEchoPoint(ctx, currentDist);
                PlayEchoStep(ctx, stepSpot, stopIndex, false);
            }

            // Raising the hand mirror toward it ends the encounter early with a hurried retreat.
            if (CheckMirrorRetreat(ctx, currentDist, ref mirrorHold))
            {
                yield return PlayMirrorRetreat(ctx, currentDist, deadline);
                yield break;
            }

            yield return null;
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        DestroyAudioHost();
        _trailHead = 0;
        _trailCount = 0;
    }

    private IEnumerator PlayFinalBreath(EncounterContext ctx, float deadline)
    {
        float pause = Random.Range(0.38f, 0.62f);
        float pauseUntil = Mathf.Min(Time.time + pause, deadline);
        float mirrorHold = 0f;
        while (Time.time < pauseUntil)
        {
            if (IsDisallowed(ctx)) yield break;
            if (CheckMirrorRetreat(ctx, StopDistances[StopDistances.Length - 1], ref mirrorHold))
            {
                yield return PlayMirrorRetreat(ctx, StopDistances[StopDistances.Length - 1], deadline);
                yield break;
            }
            yield return null;
        }

        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(2.6f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.24f);

        Vector3 breathSpot = SampleEchoPoint(ctx, 0.95f);
        breathSpot.y = ctx.Eye.y - 0.08f;
        AudioClip breath = _breathShiverOld != null
            ? _breathShiverOld
            : (_monsterBreathClose != null ? _monsterBreathClose : ProceduralAudio.CloseBreath());
        Sound(breath, breathSpot, 0.62f, 0.5f, 9f);

        float tailUntil = Mathf.Min(Time.time + Random.Range(1.3f, 1.8f), deadline);
        while (Time.time < tailUntil)
        {
            if (IsDisallowed(ctx)) yield break;
            yield return null;
        }
    }

    private IEnumerator PlayMirrorRetreat(EncounterContext ctx, float startDist, float deadline)
    {
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(1.8f);
        Vector3 backDir = TrailBackDirection(ctx);
        int count = Random.Range(5, 8);
        float dist = Mathf.Max(1.0f, startDist);

        for (int i = 0; i < count && Time.time < deadline; i++)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) yield break;
            dist += Random.Range(0.95f, 1.35f);
            Vector3 spot = SampleRetreatPoint(ctx, backDir, dist);
            float fade = Mathf.Lerp(0.56f, 0.12f, i / (float)Mathf.Max(1, count - 1));
            PlayStepAt(ctx, spot, fade, Random.Range(1.04f, 1.16f));

            float gap = Random.Range(0.15f, 0.21f);
            float nextAt = Mathf.Min(Time.time + gap, deadline);
            while (Time.time < nextAt) yield return null;
        }
    }

    private bool CheckMirrorRetreat(EncounterContext ctx, float echoDist, ref float hold)
    {
        HandMirror mirror = HandMirror.Instance;
        if (mirror == null || !mirror.IsRaised)
        {
            hold = Mathf.Max(0f, hold - Time.deltaTime * 2f);
            return false;
        }

        Vector3 spot = SampleEchoPoint(ctx, echoDist);
        Vector3 chest = spot + Vector3.up * 1.15f;
        Vector3 head = spot + Vector3.up * 1.6f;

        bool aimed = mirror.Shows(chest) || mirror.Shows(head);
        if (!aimed)
        {
            Vector3 toEcho = spot - ctx.Player.position;
            toEcho.y = 0f;
            if (toEcho.sqrMagnitude > 0.04f && Vector3.Dot(-ctx.LookFlat, toEcho.normalized) > 0.55f
                && ctx.Clear(ctx.Eye, chest))
            {
                aimed = true;
            }
        }

        if (aimed)
        {
            hold += Time.deltaTime;
            return hold >= 0.22f;
        }
        hold = Mathf.Max(0f, hold - Time.deltaTime);
        return false;
    }

    private void PlayEchoStep(EncounterContext ctx, Vector3 worldSpot, int stopIndex, bool extraStep)
    {
        // Slightly clearer as it gets nearer, still quiet and natural like real footsteps.
        float closeness = stopIndex / (float)Mathf.Max(1, StopDistances.Length - 1);
        float vol = Mathf.Lerp(0.36f, 0.54f, closeness) + (extraStep ? 0.06f : 0f);
        PlayStepAt(ctx, worldSpot, vol, 1f);
    }

    private void PlayStepAt(EncounterContext ctx, Vector3 worldSpot, float volume, float pitchMul)
    {
        if (_audioHost == null || _stepSource == null) EnsureAudioHost(worldSpot);
        _audioHost.transform.position = worldSpot + Vector3.up * 0.08f;

        FootstepSurface surface = DetectSurfaceUnderPlayer(ctx);
        AudioClip clip = SoundVariantBank.Pick(_stepWood);
        if (clip == null) clip = ProceduralAudio.Footstep(surface, (_stepSeed++ % 4) + 1);
        if (clip == null) return;

        // Match FootstepSystem's exact surface treatment: cellar stone and barn dirt filter and pitch down wood clips.
        // _stepSource is already routed via AudioRouting.Route, so do not multiply by bus volume a second time.
        if (surface == FootstepSurface.Stone)
        {
            _lowPass.enabled = true;
            _lowPass.cutoffFrequency = 900f;
            _stepSource.pitch = Random.Range(0.78f, 0.86f) * pitchMul;
            _stepSource.PlayOneShot(clip, volume * 0.65f);
        }
        else if (surface == FootstepSurface.Dirt)
        {
            _lowPass.enabled = true;
            _lowPass.cutoffFrequency = 1500f;
            _stepSource.pitch = Random.Range(0.85f, 0.93f) * pitchMul;
            _stepSource.PlayOneShot(clip, volume * 0.78f);
        }
        else
        {
            _lowPass.enabled = false;
            _stepSource.pitch = Random.Range(0.92f, 1.06f) * pitchMul;
            _stepSource.PlayOneShot(clip, volume);
            if (_floorCreak != null && Random.value < 0.08f)
                _stepSource.PlayOneShot(_floorCreak, volume * 0.45f);
        }
    }

    private static FootstepSurface DetectSurfaceUnderPlayer(EncounterContext ctx)
    {
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return FootstepSurface.Snow;
        Vector3 p = ctx.Player.position;
        if (p.y < -1f) return FootstepSurface.Stone;

        if (Physics.Raycast(p + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            string hitName = hit.collider.name;
            if (hitName.IndexOf("Snow", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Yard", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Snow;
            if (hitName.IndexOf("Barn", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Dirt;
            if (hitName.IndexOf("Stone", System.StringComparison.OrdinalIgnoreCase) >= 0
                || hitName.IndexOf("Cellar", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return FootstepSurface.Stone;
        }

        if (p.z < 0f && p.x >= 0f) return FootstepSurface.Dirt;
        return FootstepSurface.Wood;
    }

    private bool IsDisallowed(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) return true;
        if (HideSpot.IsPlayerHidden) return true;
        if (ctx.Room == HouseRoom.Yard || ctx.Room == HouseRoom.None) return true;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return true;
        if (ctx.Input != null && (ctx.Input.HasLock("attic_ladder") || ctx.Input.CrouchHeld)) return true;
        if (_fpc != null && (_fpc.IsCrouching || !_fpc.enabled)) return true;
        if (_cc != null && !_cc.enabled) return true;
        return false;
    }

    private void CachePlayerRefs()
    {
        _cachedPlayer = true;
        _fpc = FindAnyObjectByType<FirstPersonController>();
        if (_fpc != null) _cc = _fpc.GetComponent<CharacterController>();
    }

    private void EnsureAudioHost(Vector3 where)
    {
        if (_audioHost != null) return;
        _audioHost = new GameObject("EchoStepsAudio");
        _audioHost.transform.position = where;
        _stepSource = _audioHost.AddComponent<AudioSource>();
        _stepSource.playOnAwake = false;
        _stepSource.spatialBlend = 1f;
        _stepSource.rolloffMode = AudioRolloffMode.Linear;
        _stepSource.minDistance = 0.75f;
        _stepSource.maxDistance = 13f;
        _stepSource.dopplerLevel = 0f;
        _stepSource.volume = 1f;
        _lowPass = _audioHost.AddComponent<AudioLowPassFilter>();
        _lowPass.cutoffFrequency = 1500f;
        _lowPass.enabled = false;
        AudioRouting.Route(_stepSource, AudioRouting.Bus.Sfx);
    }

    private void DestroyAudioHost()
    {
        if (_audioHost != null)
        {
            Destroy(_audioHost);
            _audioHost = null;
            _stepSource = null;
            _lowPass = null;
        }
    }

    private void ResetTrail(Vector3 start)
    {
        _trailHead = 0;
        _trailCount = 1;
        _trail[0] = start;
    }

    private void RecordTrailPoint(Vector3 pos)
    {
        if (_trailCount == 0)
        {
            ResetTrail(pos);
            return;
        }
        Vector3 prev = _trail[_trailHead];
        float dx = pos.x - prev.x;
        float dz = pos.z - prev.z;
        if (dx * dx + dz * dz < TrailSampleStep * TrailSampleStep) return;

        _trailHead = (_trailHead + 1) % TrailCapacity;
        _trail[_trailHead] = pos;
        if (_trailCount < TrailCapacity) _trailCount++;
    }

    private Vector3 SampleEchoPoint(EncounterContext ctx, float distanceBehind)
    {
        if (_trailCount < 2)
            return ClampAlongWall(ctx.Player.position, -ctx.LookFlat, distanceBehind);

        float remaining = distanceBehind;
        int idx = _trailHead;
        Vector3 curr = ctx.Player.position;

        for (int step = 0; step < _trailCount; step++)
        {
            Vector3 prev = _trail[idx];
            float seg = FlatDistance(curr, prev);
            if (seg >= remaining && seg > 0.001f)
            {
                float t = remaining / seg;
                Vector3 pt = Vector3.Lerp(curr, prev, t);
                pt.y = prev.y;
                return pt;
            }
            remaining -= seg;
            curr = prev;
            idx = (idx - 1 + TrailCapacity) % TrailCapacity;
        }

        // Trail is shorter than requested distance: extend cleanly along the oldest arrival direction.
        Vector3 backDir = TrailBackDirection(ctx);
        return ClampAlongWall(curr, backDir, remaining);
    }

    private Vector3 SampleRetreatPoint(EncounterContext ctx, Vector3 backDir, float distance)
    {
        Vector3 fromTrail = SampleEchoPoint(ctx, distance);
        if (FlatDistance(fromTrail, ctx.Player.position) >= distance * 0.75f)
            return fromTrail;
        return ClampAlongWall(ctx.Player.position, backDir, distance);
    }

    private Vector3 TrailBackDirection(EncounterContext ctx)
    {
        if (_trailCount >= 2)
        {
            int oldestIdx = (_trailHead - _trailCount + 1 + TrailCapacity) % TrailCapacity;
            Vector3 dir = _trail[oldestIdx] - ctx.Player.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.04f) return dir.normalized;
        }
        return -ctx.LookFlat;
    }

    private static Vector3 ClampAlongWall(Vector3 origin, Vector3 flatDir, float dist)
    {
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.back;
        flatDir.Normalize();

        float reach = dist;
        if (Physics.Raycast(origin + Vector3.up * 0.9f, flatDir, out RaycastHit wall, dist, ~0, QueryTriggerInteraction.Ignore))
            reach = Mathf.Max(0.35f, wall.distance - 0.25f);

        Vector3 pt = origin + flatDir * reach;
        if (Physics.Raycast(pt + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            pt.y = ground.point.y;
        else
            pt.y = origin.y;
        return pt;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
