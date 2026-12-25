using System.Collections;
using UnityEngine;

/// <summary>
/// Once per playthrough, when the player passes within 2.5 m of a HideSpot outside a hunt, a slow knock
/// sounds from inside, the wardrobe leaf creaks open a hand wide, and if the player peers in from close
/// range a figure is standing inside before the door snaps shut.
/// </summary>
public class WardrobeOccupied : Encounter
{
    private const string FlickerKey = "enc_wardrobe_occupied";
    private const string FearKey = "enc_wardrobe_occupied";

    [Header("Audio")]
    [SerializeField] private AudioClip _woodKnockInside;
    [SerializeField] private AudioClip _doorOpen;
    [SerializeField] private AudioClip _doorSlam;
    [SerializeField] private AudioClip _breathShiverOld;

    private HideSpot[] _hideSpots;
    private HouseMutationDirector _mutation;
    private bool _cachedScene;

    private EncounterActorId _actorId;
    private Transform _figure;
    private Vector3 _savedScale = Vector3.one;
    private bool _hasSavedScale;

    private Transform _movedDoor;
    private Vector3 _savedDoorPos;
    private Quaternion _savedDoorRot;
    private bool _hasSavedDoor;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.Timer | EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.StoodStill;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 1, 9999f, 1.2f);

    private void Start() => CacheSceneRefs();

    public override bool CanRun(EncounterContext ctx)
    {
        if (HideSpot.IsPlayerHidden) return false;
        if (!_cachedScene) CacheSceneRefs();
        if (_mutation != null && _mutation.IsHunting) return false;
        if (!TryPickActor(ctx, out _)) return false;
        return FindNearbyHideSpot(ctx, 2.5f) != null;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (HideSpot.IsPlayerHidden) yield break;
        if (!_cachedScene) CacheSceneRefs();
        if (_mutation != null && _mutation.IsHunting) yield break;
        if (!TryPickActor(ctx, out _actorId)) yield break;

        HideSpot spot = FindNearbyHideSpot(ctx, 2.5f);
        if (spot == null) yield break;

        Transform spotTr = spot.transform;
        Vector3 knockPos = spotTr.position + Vector3.up * 1.15f;

        // 1. Slow knock from inside the wardrobe.
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(6.0f);
        AudioClip knock = _woodKnockInside != null ? _woodKnockInside : ProceduralAudio.Knock(2, 0.65f);
        Sound(knock, knockPos, 0.92f, 0.8f, 14f);

        float afterKnock = Random.Range(1.0f, 1.55f);
        for (float t = 0f; t < afterKnock; t += Time.deltaTime)
        {
            if (HideSpot.IsPlayerHidden) yield break;
            yield return null;
        }

        // 2. Choose left or right leaf and place the figure unseen behind the closed door panel.
        bool useLeft = Random.value < 0.5f;
        Transform doorLeaf = spotTr.Find(useLeft ? "W_DoorL" : "W_DoorR");
        float sideSign = useLeft ? -1f : 1f;
        if (doorLeaf == null)
        {
            useLeft = !useLeft;
            sideSign = useLeft ? -1f : 1f;
            doorLeaf = spotTr.Find(useLeft ? "W_DoorL" : "W_DoorR");
        }

        // Tuck behind the closed leaf so the figure is guaranteed unseen before the creak,
        // then slide subtly toward the opening crack as the door eases ajar.
        Vector3 hiddenInside = spotTr.TransformPoint(new Vector3(0.06f, 0f, sideSign * 0.18f));
        Vector3 crackInside = spotTr.TransformPoint(new Vector3(0.05f, 0f, sideSign * 0.06f));
        float floorY = HouseMap.FloorY(ctx.Room);
        hiddenInside.y = floorY;
        crackInside.y = floorY;
        Vector3 outFront = -spotTr.right;
        outFront.y = 0f;
        if (outFront.sqrMagnitude < 0.001f) outFront = Vector3.left;
        outFront.Normalize();

        if (!ctx.CanSee(hiddenInside + Vector3.up * 1.4f))
        {
            _figure = ctx.Actors.Show(_actorId, hiddenInside, outFront);
            if (_figure != null)
            {
                _savedScale = _figure.localScale;
                _hasSavedScale = true;
                // Keep Karakoncolos cleanly inside the ~2.47 m wardrobe ceiling if Frozen is unavailable.
                if (_actorId == EncounterActorId.Karakoncolos)
                    _figure.localScale = _savedScale * 0.78f;
                ctx.Actors.SetAnimationSpeed(_actorId, 0.05f);
            }
        }

        // 3. Creak the door open a hand wide (~16-22 deg).
        Vector3 hingeLocal = Vector3.zero;
        Vector3 hingeOffset = Vector3.zero;
        float openAngle = Random.Range(16f, 22f);

        if (doorLeaf != null)
        {
            _movedDoor = doorLeaf;
            _savedDoorPos = doorLeaf.localPosition;
            _savedDoorRot = doorLeaf.localRotation;
            _hasSavedDoor = true;

            // The leaf's mesh carries its size, its scale is 1: measure the mesh, or it swings round a point in the air.
            MeshFilter leaf = doorLeaf.GetComponent<MeshFilter>();
            float width = (leaf != null && leaf.sharedMesh != null ? leaf.sharedMesh.bounds.size.z : 1f) * doorLeaf.localScale.z;
            float halfLeafWidth = Mathf.Max(0.1f, width * 0.5f);
            hingeLocal = _savedDoorPos + new Vector3(0f, 0f, sideSign * halfLeafWidth);
            hingeOffset = _savedDoorPos - hingeLocal;
        }

        AudioClip creak = _doorOpen != null ? _doorOpen : ProceduralAudio.Creak();
        Sound(creak, knockPos + outFront * 0.35f, 0.65f, 0.8f, 14f);

        float creakDur = Random.Range(1.1f, 1.55f);
        for (float t = 0f; t < creakDur; t += Time.deltaTime)
        {
            if (HideSpot.IsPlayerHidden) yield break;
            float u = Mathf.SmoothStep(0f, 1f, t / creakDur);
            ApplyDoorSwing(sideSign, openAngle * u, hingeLocal, hingeOffset);
            if (_figure != null) _figure.position = Vector3.Lerp(hiddenInside, crackInside, u);
            yield return null;
        }
        ApplyDoorSwing(sideSign, openAngle, hingeLocal, hingeOffset);
        if (_figure != null) _figure.position = crackInside;

        // 4. Wait up to 9.5 s for the player to peer in from close range.
        float maxWait = 9.5f;
        float elapsed = 0f;
        float lookHold = 0f;
        bool peeredIn = false;
        Vector3 frontPos = spotTr.position + outFront * 0.45f;
        Vector3 figureEye = crackInside + Vector3.up * 1.45f;

        while (elapsed < maxWait)
        {
            if (HideSpot.IsPlayerHidden) yield break;
            elapsed += Time.deltaTime;

            float dist = Vector3.Distance(ctx.Player.position, frontPos);
            if (dist > 5.2f) break;

            if (dist <= 2.15f && ctx.AngleTo(figureEye) < 28f
                && (ctx.Clear(ctx.Eye, figureEye, _movedDoor) || ctx.Clear(ctx.Eye, figureEye, _figure)))
            {
                lookHold += Time.deltaTime;
                if (lookHold >= 0.32f)
                {
                    peeredIn = true;
                    break;
                }
            }
            else
            {
                lookHold = Mathf.Max(0f, lookHold - Time.deltaTime * 0.5f);
            }
            yield return null;
        }

        if (peeredIn)
        {
            if (ctx.Tension != null) ctx.Tension.AddFright(0.62f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.78f);
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.7f);
            Sound(_breathShiverOld != null ? _breathShiverOld : ProceduralAudio.CloseBreath(), figureEye, 0.85f, 0.7f, 10f);

            float freezeBeat = Random.Range(0.55f, 0.9f);
            for (float t = 0f; t < freezeBeat; t += Time.deltaTime)
            {
                if (HideSpot.IsPlayerHidden) yield break;
                yield return null;
            }

            // Snap the door shut.
            Sound(_doorSlam != null ? _doorSlam : ProceduralAudio.Thump(), knockPos + outFront * 0.35f, 0.95f, 1.0f, 18f);
            float snapDur = 0.16f;
            for (float t = 0f; t < snapDur; t += Time.deltaTime)
            {
                float u = 1f - Mathf.Clamp01(t / snapDur);
                ApplyDoorSwing(sideSign, openAngle * u, hingeLocal, hingeOffset);
                yield return null;
            }
            RestoreDoor();
            HideAndRestoreFigure(ctx);

            for (float t = 0f; t < 0.4f; t += Time.deltaTime) yield return null;
        }
        else
        {
            // Quietly creak shut if the player backs off or ignores it.
            float closeDur = 0.65f;
            for (float t = 0f; t < closeDur; t += Time.deltaTime)
            {
                float u = 1f - Mathf.SmoothStep(0f, 1f, t / closeDur);
                ApplyDoorSwing(sideSign, openAngle * u, hingeLocal, hingeOffset);
                yield return null;
            }
            RestoreDoor();
            HideAndRestoreFigure(ctx);
        }

        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        RestoreDoor();

        if (ctx != null)
        {
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            HideAndRestoreFigure(ctx);
        }
        else
        {
            if (_figure != null && _hasSavedScale) _figure.localScale = _savedScale;
            _hasSavedScale = false;
            _figure = null;
        }
    }

    private void ApplyDoorSwing(float sideSign, float degrees, Vector3 hingeLocal, Vector3 hingeOffset)
    {
        if (_movedDoor == null || !_hasSavedDoor) return;
        // Negative Y rotates +Z toward -X (W_DoorL); positive Y rotates -Z toward -X (W_DoorR).
        float signedYaw = (sideSign < 0f ? -1f : 1f) * degrees;
        Quaternion q = Quaternion.Euler(0f, signedYaw, 0f);
        _movedDoor.localPosition = hingeLocal + q * hingeOffset;
        _movedDoor.localRotation = _savedDoorRot * q;
    }

    private void RestoreDoor()
    {
        if (_movedDoor != null && _hasSavedDoor)
        {
            _movedDoor.localPosition = _savedDoorPos;
            _movedDoor.localRotation = _savedDoorRot;
        }
        _movedDoor = null;
        _hasSavedDoor = false;
    }

    private void HideAndRestoreFigure(EncounterContext ctx)
    {
        if (_figure != null && _hasSavedScale) _figure.localScale = _savedScale;
        _hasSavedScale = false;
        if (ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _figure = null;
    }

    private void CacheSceneRefs()
    {
        _cachedScene = true;
        _hideSpots = FindObjectsByType<HideSpot>(FindObjectsInactive.Exclude);
        _mutation = FindAnyObjectByType<HouseMutationDirector>();
    }

    private HideSpot FindNearbyHideSpot(EncounterContext ctx, float maxDistance)
    {
        if (_hideSpots == null || _hideSpots.Length == 0) return null;
        HideSpot best = null;
        float bestSqr = maxDistance * maxDistance;
        Vector3 playerPos = ctx.Player.position;

        for (int i = 0; i < _hideSpots.Length; i++)
        {
            HideSpot spot = _hideSpots[i];
            // Only wardrobes with wooden door leaves can knock and creak ajar.
            if (spot == null || !spot.isActiveAndEnabled || !spot.HasDoors) continue;
            float sqr = (spot.transform.position - playerPos).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = spot;
            }
        }
        return best;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Frozen;
        if (ctx.Actors == null) return false;
        if (ctx.Actors.MayAppear(EncounterActorId.Frozen)) { id = EncounterActorId.Frozen; return true; }
        if (ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) { id = EncounterActorId.Karakoncolos; return true; }
        return false;
    }
}
