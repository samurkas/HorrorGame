using System.Collections;
using UnityEngine;

/// <summary>
/// A head hangs upside down from the corridor attic hatch (world ~10.3, 3.2, 8.3), watching silently.
/// After the player stares at it for 0.6 s it snaps back up into the ceiling; a heavy thud lands above,
/// followed by footsteps crossing the ceiling toward the room the player is heading to.
/// </summary>
public class HatchFace : Encounter
{
    private const string FearKey = "enc_hatch_face";
    private const float MaxRunSeconds = 22f;

    // Plan metres matching AtticBuilder's CeilingHatch (world ~10.31, 3.21, 8.33 at 1.25x scale).
    private static readonly Vector3 HatchPlanPos = new Vector3(8.25f, 2.57f, 6.66f);

    [Header("Audio")]
    [SerializeField] private AudioClip _heavyThudAbove;
    [SerializeField] private AudioClip _stepWood1;
    [SerializeField] private AudioClip _stepWood2;
    [SerializeField] private AudioClip _floorCreak;

    private EncounterActorId _actorId;
    private bool _actorShown;
    private Transform _hatchVisual;
    private Quaternion _hatchRestRot;
    private Vector3 _hatchRestPos;
    private GameObject _hatchHole;
    private bool _hatchSearched;
    private bool _hatchTilted;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited | EncounterTrigger.Timer;

    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 2, maxAct: 4, maxRuns: 2, cooldown: 195f, chance: 0.95f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) return false;
        if (ctx.Room != HouseRoom.Corridor) return false;
        if (!TryPickActor(ctx, out _)) return false;

        Vector3 hatchWorld = HouseMap.ToWorld(HatchPlanPos);
        float dist = FlatDistance(ctx.Player.position, hatchWorld);
        if (dist < 2.8f || dist > 11.5f) return false;

        // Place only while the player cannot see the hatch area.
        if (IsHatchVisible(ctx, hatchWorld)) return false;

        return true;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null || ctx.Actors == null) yield break;
        if (!TryPickActor(ctx, out _actorId)) yield break;

        Vector3 hatchWorld = HouseMap.ToWorld(HatchPlanPos);
        if (IsHatchVisible(ctx, hatchWorld)) yield break;

        float deadline = Time.time + MaxRunSeconds;
        float figureHeight = _actorId == EncounterActorId.Karakoncolos ? 2.08f : 1.3f;   // root to the skull joint
        float hangDepth = Random.Range(0.46f, 0.56f);

        // Place the figure upside down above the ceiling so only the head and upper neck hang below the hatch.
        // It hangs in the front half of the opening, clear of the ladder that leans behind it.
        Vector3 front = new Vector3(0f, 0f, -0.3f);
        Vector3 headTarget = hatchWorld + front - Vector3.up * hangDepth;
        Vector3 rootPos = hatchWorld + front + Vector3.up * (figureHeight - hangDepth);
        Vector3 faceFlat = FlatDirection(hatchWorld, ctx.Player.position);

        Transform fig = ShowUpsideDown(ctx, _actorId, rootPos, faceFlat);
        if (fig == null) yield break;

        TiltHatch(true);

        // Wait for the player to look at the hanging head for 0.6 s.
        float watched = 0f;
        float waitElapsed = 0f;
        bool noticed = false;
        const float maxWait = 11f;

        while (waitElapsed < maxWait && Time.time < deadline - 6.5f)
        {
            if (ctx.Room != HouseRoom.Corridor) break;
            waitElapsed += Time.deltaTime;

            // Keep the hanging head subtly turned toward the player.
            Vector3 toPlayer = FlatDirection(hatchWorld, ctx.Player.position);
            Quaternion upsideDown = Quaternion.LookRotation(toPlayer, Vector3.down);
            fig.rotation = Quaternion.Slerp(fig.rotation, upsideDown, 1f - Mathf.Exp(-3.5f * Time.deltaTime));

            bool looking = ctx.AngleTo(headTarget) < 28f && ctx.CanSee(headTarget, 0.04f, fig);
            if (looking)
            {
                watched += Time.deltaTime;
                if (watched >= 0.6f)
                {
                    noticed = true;
                    break;
                }
            }
            else
            {
                watched = Mathf.Max(0f, watched - Time.deltaTime * 0.5f);
            }

            yield return null;
        }

        if (!noticed)
        {
            // Player left or never looked up; retract silently.
            yield return RetractUp(fig, rootPos, 0.28f, deadline);
            HideActor(ctx);
            TiltHatch(false);
            yield break;
        }

        if (ctx.Tension != null) ctx.Tension.AddFright(0.38f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.55f);

        // Rapidly pull back up into the attic and drop the hatch shut.
        yield return RetractUp(fig, rootPos, Random.Range(0.24f, 0.34f), deadline);
        HideActor(ctx);
        TiltHatch(false);

        // Heavy thud directly above the hatch.
        AudioClip thud = _heavyThudAbove != null ? _heavyThudAbove : ProceduralAudio.Thump();
        Sound(thud, hatchWorld + Vector3.up * 0.35f, 0.92f, 1.5f, 22f);

        yield return WaitSimple(Random.Range(0.45f, 0.75f), deadline);

        // Ceiling footsteps crossing overhead toward the room the player is heading to.
        HouseRoom destRoom = GuessDestinationRoom(ctx);
        Vector3 ceilStart = hatchWorld + Vector3.up * 0.25f;
        Vector3 destCenter = HouseMap.Centre(destRoom);
        Vector3 ceilEnd = new Vector3(destCenter.x, ceilStart.y, destCenter.z);

        int stepCount = Random.Range(5, 8);
        for (int i = 0; i < stepCount && Time.time < deadline; i++)
        {
            float u = (i + 1f) / stepCount;
            Vector3 stepPos = Vector3.Lerp(ceilStart, ceilEnd, u);
            stepPos += new Vector3(Random.Range(-0.22f, 0.22f), 0f, Random.Range(-0.22f, 0.22f));

            AudioClip stepClip = PickStepClip(i);
            float vol = Mathf.Lerp(0.72f, 0.38f, u);
            Sound(stepClip, stepPos, vol, 1.4f, 20f);

            if (i == 1 && _floorCreak != null)
                Sound(_floorCreak, stepPos, 0.52f, 1.4f, 18f);

            yield return WaitSimple(Random.Range(0.42f, 0.58f), deadline);
        }

        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        TiltHatch(false);
        HideActor(ctx);
        if (ctx != null && ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    private Transform ShowUpsideDown(EncounterContext ctx, EncounterActorId id, Vector3 rootPos, Vector3 faceFlat)
    {
        Transform fig = ctx.Actors.Show(id, rootPos, faceFlat);
        if (fig == null) return null;

        fig.SetPositionAndRotation(rootPos, Quaternion.LookRotation(faceFlat, Vector3.down));
        _actorShown = true;

        // MonsterPresence stays on: the eyes have to catch the beam, that is how the player finds the face.
        if (fig.GetComponentInChildren<MonsterPresence>(true) == null) ctx.Actors.SetAnimationSpeed(id, 0f);
        return fig;
    }

    private void HideActor(EncounterContext ctx)
    {
        if (_actorShown && ctx != null && ctx.Actors != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _actorShown = false;
    }

    private void TiltHatch(bool ajar)
    {
        if (!_hatchSearched)
        {
            _hatchSearched = true;
            GameObject ladder = GameObject.Find("Corridor_AtticLadder");
            if (ladder != null)
            {
                _hatchVisual = ladder.transform.Find("CeilingHatch");
                if (_hatchVisual != null) { _hatchRestRot = _hatchVisual.localRotation; _hatchRestPos = _hatchVisual.localPosition; }
                Transform hole = ladder.transform.Find("HatchHole");
                if (hole != null) _hatchHole = hole.gameObject;
            }
        }
        if (_hatchVisual == null) return;

        if (ajar)
        {
            _hatchTilted = true;
            // The board hangs from its far edge; behind it is a black square, and the face is in the square.
            Quaternion swing = Quaternion.Euler(Random.Range(66f, 78f), 0f, 0f);
            Vector3 hinge = new Vector3(0f, 0f, 0.375f);
            _hatchVisual.localRotation = _hatchRestRot * swing;
            _hatchVisual.localPosition = _hatchRestPos + _hatchRestRot * (hinge - swing * hinge);
            if (_hatchHole != null) _hatchHole.SetActive(true);
        }
        else if (_hatchTilted)
        {
            _hatchTilted = false;
            _hatchVisual.localRotation = _hatchRestRot;
            _hatchVisual.localPosition = _hatchRestPos;
            if (_hatchHole != null) _hatchHole.SetActive(false);
        }
    }

    private static IEnumerator RetractUp(Transform fig, Vector3 startRoot, float duration, float deadline)
    {
        if (fig == null) yield break;
        Vector3 endRoot = startRoot + Vector3.up * 0.9f;
        float t = 0f;
        while (t < duration && Time.time < deadline)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            fig.position = Vector3.Lerp(startRoot, endRoot, k * k);
            yield return null;
        }
    }

    private AudioClip PickStepClip(int index)
    {
        if (index % 2 == 0 && _stepWood1 != null) return _stepWood1;
        if (_stepWood2 != null) return _stepWood2;
        if (_stepWood1 != null) return _stepWood1;
        return ProceduralAudio.Footstep(FootstepSurface.Wood, (index % 4) + 1);
    }

    private static HouseRoom GuessDestinationRoom(EncounterContext ctx)
    {
        HouseRoom[] candidates =
        {
            HouseRoom.Living, HouseRoom.Kitchen, HouseRoom.Bedroom, HouseRoom.Pantry, HouseRoom.Grandfather
        };

        HouseRoom best = HouseRoom.Living;
        float bestScore = -2f;
        for (int i = 0; i < candidates.Length; i++)
        {
            HouseRoom r = candidates[i];
            Vector3 doorW = HouseMap.DoorPoint(r);
            Vector3 dir = FlatDirection(ctx.Player.position, doorW);
            float score = Vector3.Dot(ctx.LookFlat, dir);
            if (r == ctx.PreviousRoom) score -= 0.35f;
            if (score > bestScore)
            {
                bestScore = score;
                best = r;
            }
        }
        return best;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        bool hasK = ctx.Actors.MayAppear(EncounterActorId.Karakoncolos);
        bool hasF = ctx.Actors.MayAppear(EncounterActorId.Frozen);
        if (hasK && hasF)
        {
            id = Random.value < 0.65f ? EncounterActorId.Karakoncolos : EncounterActorId.Frozen;
            return true;
        }
        if (hasK) { id = EncounterActorId.Karakoncolos; return true; }
        if (hasF) { id = EncounterActorId.Frozen; return true; }
        id = EncounterActorId.Karakoncolos;
        return false;
    }

    private static bool IsHatchVisible(EncounterContext ctx, Vector3 hatchWorld) =>
        ctx.CanSee(hatchWorld + new Vector3(0f, -0.48f, -0.3f)) || ctx.CanSee(hatchWorld + new Vector3(0f, -0.15f, -0.3f));

    private static IEnumerator WaitSimple(float duration, float deadline)
    {
        float end = Mathf.Min(Time.time + duration, deadline);
        while (Time.time < end) yield return null;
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
