using System.Collections;
using UnityEngine;

/// <summary>
/// Once per night from act 3, after the player passes a coat hanging on a wall hook (corridor or
/// bedroom) and stands 3 to 7 m away looking elsewhere, a dark figure silently takes the coat's place
/// while the coat is hidden. On the next look nothing seems wrong until the view or torch rests on it
/// for 1.2 s or the player comes within 2 m; then it lifts its head, holds for half a second, takes
/// one fast step forward with one loud sound inside a Strike light dip, and vanishes leaving the coat
/// hanging and swinging on its hook. Never kills, never blocks the way.
/// </summary>
public class CoatThatStands : Encounter
{
    private const string FlickerKey = "enc_coat_that_stands";
    private const string FearKey = "enc_coat_that_stands";
    private const float MinDistance = 3.0f;
    private const float MaxDistance = 7.0f;
    private const float PassRadius = 2.6f;
    private const float FocusTriggerSeconds = 1.2f;
    private const float CloseTriggerMeters = 2.0f;
    private const float MaxWaitSeconds = 26f;

    [Header("Coats (wired by EncounterBuilder from SetDressing)")]
    [SerializeField] private Transform[] _coats;

    [Header("Audio (filled by EncounterBuilder)")]
    [SerializeField] private AudioClip _monsterStingDark;
    [SerializeField] private AudioClip _monsterPassWhoosh;

    private Transform _player;
    private bool[] _passed;

    private Transform _activeCoat;
    private Quaternion _savedCoatLocalRot;
    private bool _hasSavedCoatRot;
    private bool _hidCoat;

    private EncounterActorId _actorId;
    private Transform _figure;
    private Vector3 _savedFigureScale = Vector3.one;
    private bool _hasSavedFigureScale;

    private FrozenPresence _frozenPresence;
    private bool _frozenWasEnabled;
    private MonsterPresence _monsterPresence;
    private bool _monsterWasEnabled;

    private Transform _headBone;
    private Quaternion _headRestLocalRot;
    private bool _headAnimated;
    private bool _drivingHead;
    private float _headPitchDeg;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Strike;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(minAct: 3, maxAct: 4, maxRuns: 1, cooldown: 9999f, chance: 1.0f);

    private void Start()
    {
        FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc != null) _player = fpc.transform;
        int count = _coats != null ? _coats.Length : 0;
        _passed = new bool[count];
    }

    private void Update()
    {
        if (_player == null || _coats == null || _passed == null || !NightEvents.IsRunning) return;
        Vector3 p = _player.position;
        for (int i = 0; i < _coats.Length; i++)
        {
            if (_passed[i]) continue;
            Transform coat = _coats[i];
            if (coat == null || !coat.gameObject.activeInHierarchy) continue;
            if (Mathf.Abs(coat.position.y - p.y) > 2.4f) continue;
            if (FlatDistance(p, coat.position) <= PassRadius)
                _passed[i] = true;
        }
    }

    private void LateUpdate()
    {
        if (!_drivingHead || _headBone == null) return;
        if (!_headAnimated) _headBone.localRotation = _headRestLocalRot;
        Vector3 axis = _figure != null ? _figure.right : Vector3.right;
        _headBone.Rotate(axis, _headPitchDeg, Space.World);
    }

    private void OnDestroy() => RestoreCoatImmediate();

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsValidState(ctx)) return false;
        if (!TryPickActor(ctx, out _)) return false;
        return TryPickCoat(ctx, requirePassed: true, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!IsValidState(ctx)) yield break;
        if (!TryPickActor(ctx, out _actorId)) yield break;
        if (!TryPickCoat(ctx, requirePassed: true, out Transform coat)
            && !TryPickCoat(ctx, requirePassed: false, out coat))
        {
            yield break;
        }

        // Coat origin sits at the wall nail with +Z pointing out of the wall into the room.
        Vector3 wallNormal = coat.forward;
        wallNormal.y = 0f;
        if (wallNormal.sqrMagnitude < 0.001f) wallNormal = Vector3.forward;
        wallNormal.Normalize();

        HouseRoom coatRoom = HouseMap.RoomAt(coat.position + wallNormal * 0.25f);
        Vector3 floorSpot = coat.position + wallNormal * 0.22f;
        floorSpot.y = HouseMap.FloorY(coatRoom);
        if (Physics.Raycast(floorSpot + Vector3.up * 0.6f, Vector3.down, out RaycastHit ground, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            floorSpot.y = ground.point.y;

        // Place only while the player is looking away and cannot see the coat spot.
        if (ctx.CanSee(coat.position) || ctx.CanSee(floorSpot + Vector3.up * 1.55f))
            yield break;

        _activeCoat = coat;
        _savedCoatLocalRot = coat.localRotation;
        _hasSavedCoatRot = true;
        _hidCoat = true;
        coat.gameObject.SetActive(false);

        if (!ShowStillFigure(ctx, floorSpot, wallNormal))
        {
            RestoreCoatImmediate();
            yield break;
        }

        // Wait silently until view or torch rests on it for 1.2 s, or player comes within 2 m.
        float elapsed = 0f;
        float focusSeconds = 0f;
        float outsideRoomSeconds = 0f;
        bool triggered = false;
        Vector3 chestPoint = floorSpot + Vector3.up * 1.18f;
        Vector3 headPoint = floorSpot + Vector3.up * 1.56f;

        while (elapsed < MaxWaitSeconds)
        {
            if (HideSpot.IsPlayerHidden || (ctx.Cold != null && ctx.Cold.IsOutdoors)) break;
            elapsed += Time.deltaTime;

            if (ctx.Room != coatRoom)
            {
                outsideRoomSeconds += Time.deltaTime;
                if (outsideRoomSeconds > 3.5f) break;
            }
            else
            {
                outsideRoomSeconds = 0f;
            }

            float dist = FlatDistance(ctx.Player.position, floorSpot);
            if (dist <= CloseTriggerMeters && ctx.Clear(ctx.Eye, chestPoint, _figure))
            {
                triggered = true;
                break;
            }

            bool viewOn = (ctx.AngleTo(chestPoint) < 22f || ctx.AngleTo(headPoint) < 22f)
                && (ctx.CanSee(chestPoint, 0.06f, _figure) || ctx.CanSee(headPoint, 0.06f, _figure));
            bool torchOn = IsTorchOnPoint(ctx, chestPoint, _figure) || IsTorchOnPoint(ctx, headPoint, _figure);

            if (viewOn || torchOn)
            {
                focusSeconds += Time.deltaTime;
                if (focusSeconds >= FocusTriggerSeconds)
                {
                    triggered = true;
                    break;
                }
            }
            else
            {
                focusSeconds = Mathf.Max(0f, focusSeconds - Time.deltaTime * 0.55f);
            }

            yield return null;
        }

        if (!triggered)
        {
            // Player never focused on it: restore the coat unseen (or inside a short dip).
            yield return ctx.VanishUnseen(() => ctx.InSight(_figure, 1.7f), () => SwapBackToCoat(ctx), 2.5f);
            yield break;
        }

        // 1. Lift its head slowly in dead silence.
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(3.5f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.72f);

        float liftDur = GameSettings.ReducedMotion ? 0.90f : 0.62f;
        float startPitch = _headPitchDeg;
        float endPitch = -24f; // chin up toward the player's eyes
        for (float t = 0f; t < liftDur; t += Time.deltaTime)
        {
            if (HideSpot.IsPlayerHidden) { SwapBackToCoat(ctx); yield break; }
            float u = Mathf.SmoothStep(0f, 1f, t / liftDur);
            _headPitchDeg = Mathf.Lerp(startPitch, endPitch, u);
            yield return null;
        }
        _headPitchDeg = endPitch;

        // 2. A breath of half a second.
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.92f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            if (HideSpot.IsPlayerHidden) { SwapBackToCoat(ctx); yield break; }
            yield return null;
        }

        // 3. One fast step towards the player with the ONE loud sound of this encounter.
        Vector3 toPlayer = ctx.Player.position - _figure.position;
        toPlayer.y = 0f;
        float distNow = toPlayer.magnitude;
        Vector3 stepDir = distNow > 0.01f ? toPlayer / distNow : wallNormal;
        _figure.rotation = Quaternion.LookRotation(stepDir, Vector3.up);

        // Never kill, never clip into or block the player: stop well short of player and walls.
        float stepDist = Mathf.Clamp(distNow - 0.95f, 0.25f, 1.05f);
        if (Physics.SphereCast(floorSpot + Vector3.up * 0.9f, 0.25f, stepDir, out RaycastHit obstacle, stepDist, ~0, QueryTriggerInteraction.Ignore))
            stepDist = Mathf.Max(0.15f, obstacle.distance - 0.08f);
        Vector3 stepEnd = floorSpot + stepDir * stepDist;

        ctx.Actors.SetAnimationSpeed(_actorId, 1.75f);
        if (_monsterPresence != null)
        {
            _monsterPresence.enabled = true;
            _monsterPresence.Lunge();
        }

        AudioClip loudClip = _monsterStingDark != null
            ? _monsterStingDark
            : (_monsterPassWhoosh != null ? _monsterPassWhoosh : ProceduralAudio.HorrorSting());
        Sound(loudClip, floorSpot + Vector3.up * 1.45f, 0.95f, 1.0f, 18f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.68f);

        float stepDur = GameSettings.ReducedMotion ? 0.36f : 0.22f;
        for (float t = 0f; t < stepDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / stepDur);
            _figure.position = Vector3.Lerp(floorSpot, stepEnd, u * u);
            yield return null;
        }
        _figure.position = stepEnd;

        // 4. Strike light dip; the figure vanishes and the coat hangs there again, swinging.
        float dipDur = GameSettings.ReducedFlashing ? 0.42f : 0.28f;
        ctx.BeginDip(dipDur);
        if (ctx.Flashlight != null)
            ctx.Flashlight.SetFlickerSource(FlickerKey, GameSettings.ReducedFlashing ? 0.32f : 0.85f);

        SwapBackToCoat(ctx);

        for (float t = 0f; t < dipDur; t += Time.deltaTime) yield return null;

        ctx.EndDip();
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);

        // 5. Coat swings gently from its hook before settling back to rest.
        yield return SwingCoatRoutine();
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (ctx != null)
        {
            ctx.EndDip();
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            HideAndRestoreFigure(ctx);
        }
        else
        {
            RestoreHeadOnly();
            if (_figure != null && _hasSavedFigureScale) _figure.localScale = _savedFigureScale;
            _hasSavedFigureScale = false;
            _figure = null;
        }

        RestoreCoatImmediate();
    }

    // ------------------------------------------------------------------ figure & coat helpers

    private bool ShowStillFigure(EncounterContext ctx, Vector3 floor, Vector3 facing)
    {
        _figure = ctx.Actors.Show(_actorId, floor, facing);
        if (_figure == null) return false;

        _savedFigureScale = _figure.localScale;
        _hasSavedFigureScale = true;
        if (_actorId == EncounterActorId.Karakoncolos)
            _figure.localScale = _savedFigureScale * 0.72f;

        ctx.Actors.SetAnimationSpeed(_actorId, 0f);

        _frozenPresence = _figure.GetComponentInChildren<FrozenPresence>(true);
        if (_frozenPresence != null)
        {
            _frozenWasEnabled = _frozenPresence.enabled;
            _frozenPresence.enabled = false;
        }

        _monsterPresence = _figure.GetComponentInChildren<MonsterPresence>(true);
        if (_monsterPresence != null)
        {
            _monsterWasEnabled = _monsterPresence.enabled;
            _monsterPresence.enabled = false;
        }

        CacheHeadBone(_figure);
        // Start with head bowed down so the silhouette reads as the coat and scarf on the hook.
        _headPitchDeg = 12f;
        _drivingHead = _headBone != null;
        return true;
    }

    private void SwapBackToCoat(EncounterContext ctx)
    {
        HideAndRestoreFigure(ctx);
        if (_activeCoat != null && _hidCoat)
        {
            _activeCoat.gameObject.SetActive(true);
            _hidCoat = false;
        }
    }

    private IEnumerator SwingCoatRoutine()
    {
        if (_activeCoat == null || !_hasSavedCoatRot) yield break;

        float dur = 3.4f;
        float ampZ = GameSettings.ReducedMotion ? 4.5f : 9.5f;
        float ampX = GameSettings.ReducedMotion ? 2.5f : 5.5f;
        float dir = Random.value < 0.5f ? 1f : -1f;

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            if (_activeCoat == null) yield break;
            float decay = Mathf.Exp(-t * 1.15f);
            // Side-to-side along the wall (local Z) and outward only (negative local X) so it never clips the wall.
            float rollZ = Mathf.Sin(t * 5.2f) * ampZ * decay * dir;
            float pitchX = -Mathf.Abs(Mathf.Cos(t * 3.6f)) * ampX * decay;
            _activeCoat.localRotation = _savedCoatLocalRot * Quaternion.Euler(pitchX, 0f, rollZ);
            yield return null;
        }

        RestoreCoatImmediate();
    }

    private void HideAndRestoreFigure(EncounterContext ctx)
    {
        RestoreHeadOnly();

        if (_frozenPresence != null)
        {
            _frozenPresence.enabled = _frozenWasEnabled;
            _frozenPresence = null;
        }
        if (_monsterPresence != null)
        {
            _monsterPresence.enabled = _monsterWasEnabled;
            _monsterPresence = null;
        }
        if (_figure != null && _hasSavedFigureScale)
            _figure.localScale = _savedFigureScale;
        _hasSavedFigureScale = false;

        if (ctx != null && ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _figure = null;
    }

    private void RestoreCoatImmediate()
    {
        if (_activeCoat != null)
        {
            if (_hasSavedCoatRot) _activeCoat.localRotation = _savedCoatLocalRot;
            if (_hidCoat) _activeCoat.gameObject.SetActive(true);
        }
        _hidCoat = false;
        _hasSavedCoatRot = false;
        _activeCoat = null;
    }

    private void CacheHeadBone(Transform root)
    {
        _headBone = null;
        Animator anim = root.GetComponentInChildren<Animator>(true);
        _headAnimated = anim != null && anim.enabled && anim.runtimeAnimatorController != null;

        if (_frozenPresence != null && _frozenPresence.HeadBone != null)
        {
            _headBone = _frozenPresence.HeadBone;
            _headRestLocalRot = _headBone.localRotation;
            return;
        }
        if (_monsterPresence != null && _monsterPresence.Skull != null)
        {
            _headBone = _monsterPresence.Skull;
            _headRestLocalRot = _headBone.localRotation;
            return;
        }
        if (anim != null && anim.isHuman)
        {
            Transform h = anim.GetBoneTransform(HumanBodyBones.Head);
            if (h != null)
            {
                _headBone = h;
                _headRestLocalRot = _headBone.localRotation;
            }
        }
    }

    private void RestoreHeadOnly()
    {
        if (_headBone != null && !_headAnimated)
            _headBone.localRotation = _headRestLocalRot;
        _headBone = null;
        _drivingHead = false;
        _headPitchDeg = 0f;
    }

    // ------------------------------------------------------------------ eligibility & coat picking

    private bool TryPickCoat(EncounterContext ctx, bool requirePassed, out Transform picked)
    {
        picked = null;
        if (_coats == null || _coats.Length == 0) return false;

        int validCount = 0;
        for (int i = 0; i < _coats.Length; i++)
        {
            Transform coat = _coats[i];
            if (coat == null || !coat.gameObject.activeInHierarchy) continue;
            if (requirePassed && (_passed == null || i >= _passed.Length || !_passed[i])) continue;

            Vector3 wallNormal = coat.forward;
            wallNormal.y = 0f;
            if (wallNormal.sqrMagnitude < 0.001f) wallNormal = Vector3.forward;
            HouseRoom coatRoom = HouseMap.RoomAt(coat.position + wallNormal.normalized * 0.25f);
            if (coatRoom != ctx.Room) continue;

            float dist = FlatDistance(ctx.Player.position, coat.position);
            if (dist < MinDistance || dist > MaxDistance) continue;

            // Player must be looking away so the swap happens unseen.
            Vector3 toCoat = coat.position - ctx.Player.position;
            toCoat.y = 0f;
            if (toCoat.sqrMagnitude > 0.01f && Vector3.Dot(ctx.LookFlat, toCoat.normalized) > 0.15f) continue;
            if (ctx.CanSee(coat.position)) continue;

            validCount++;
            if (Random.Range(0, validCount) == 0) picked = coat;
        }
        return picked != null;
    }

    private static bool IsTorchOnPoint(EncounterContext ctx, Vector3 point, Transform ignore)
    {
        if (ctx.Flashlight == null || !ctx.Flashlight.IsOn || ctx.Flashlight.Beam == null) return false;
        Light beam = ctx.Flashlight.Beam;
        Vector3 to = point - beam.transform.position;
        float dist = to.magnitude;
        if (dist > beam.range || dist < 0.1f) return false;
        if (Vector3.Angle(beam.transform.forward, to) > beam.spotAngle * 0.45f) return false;
        return ctx.Clear(beam.transform.position, point, ignore);
    }

    private static bool IsValidState(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Cam == null) return false;
        if (HideSpot.IsPlayerHidden) return false;
        if (ctx.Cold != null && ctx.Cold.IsOutdoors) return false;
        return ctx.Room == HouseRoom.Corridor || ctx.Room == HouseRoom.Bedroom;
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
