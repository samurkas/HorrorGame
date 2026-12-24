using System.Collections;
using UnityEngine;

/// <summary>
/// The door the player just walked through slams shut behind them, the flashlight dies for 2-4 s,
/// and breathing circles them before stopping right behind their back. Raising the hand mirror and
/// holding the figure in its reflection for 1.6 s drives it off; otherwise it exhales and leaves.
/// </summary>
public class DoorShutBehind : Encounter
{
    private const string FlickerKey = "enc_door_shut";
    private const string FearKey = "enc_door_shut";

    [Header("Audio")]
    [SerializeField] private AudioClip _doorClose;
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _monsterPassWhoosh;
    [SerializeField] private AudioClip _monsterStingDark;

    private EncounterActorId _actorId;
    private Transform _figure;
    private GameObject _breathMover;
    private bool _suppressedFlashlight;
    private bool _flashlightWasOn;

    public override EncounterTrigger Triggers => EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited;
    public override EncounterWeight Weight => EncounterWeight.Strike;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 2, 170f, 0.9f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx.Room == HouseRoom.None || ctx.Room == HouseRoom.Yard || ctx.Room == HouseRoom.Attic) return false;
        if (!TryPickActor(ctx, out _)) return false;
        return FindDoorBehindPlayer(ctx) != null;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (!TryPickActor(ctx, out _actorId)) yield break;
        Door door = FindDoorBehindPlayer(ctx);
        if (door == null) yield break;

        // Short natural delay as the player finishes stepping across the threshold.
        float preDelay = Random.Range(0.15f, 0.35f);
        for (float t = 0f; t < preDelay; t += Time.deltaTime) yield return null;

        // Slam the door shut behind them (leave unlocked so the player is never trapped).
        if (door != null && door.IsOpen && !door.IsLocked)
            door.SetOpen(false);
        Sound(_doorClose != null ? _doorClose : ProceduralAudio.Thump(), door.transform.position + Vector3.up, 1f, 1.5f, 22f);

        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(8.5f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.55f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.68f);

        // Kill the flashlight for 2-4 s.
        float blackout = Random.Range(2.2f, 3.8f);
        _flashlightWasOn = ctx.Flashlight != null && ctx.Flashlight.IsOn;
        if (ctx.Flashlight != null)
        {
            _suppressedFlashlight = true;
            ctx.Flashlight.Suppress(blackout);
        }

        // Moving 3D breathing sound circling the player and stopping directly behind them.
        _breathMover = new GameObject("DoorShutBehindBreath");
        AudioSource breathSrc = _breathMover.AddComponent<AudioSource>();
        breathSrc.spatialBlend = 1f;
        breathSrc.minDistance = 0.6f;
        breathSrc.maxDistance = 12f;
        breathSrc.rolloffMode = AudioRolloffMode.Logarithmic;
        breathSrc.volume = 0.88f;   // before Route(), which takes this as the base for the SFX slider
        AudioRouting.Route(breathSrc, AudioRouting.Bus.Sfx);

        AudioClip breathClip = _monsterBreathClose != null ? _monsterBreathClose : ProceduralAudio.CloseBreath();
        if (breathClip != null)
        {
            breathSrc.clip = breathClip;
            breathSrc.loop = true;
            breathSrc.Play();
        }

        float dirSign = Random.value < 0.5f ? 1f : -1f;
        float radius = Random.Range(1.25f, 1.65f);
        float startAngle = dirSign * Random.Range(55f, 95f);
        float endAngle = dirSign * 180f;   // finishes directly behind the player

        float orbitElapsed = 0f;
        while (orbitElapsed < blackout)
        {
            orbitElapsed += Time.deltaTime;
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(orbitElapsed / blackout));
            float ang = Mathf.Lerp(startAngle, endAngle, u);
            Vector3 dir = Quaternion.AngleAxis(ang, Vector3.up) * ctx.LookFlat;
            _breathMover.transform.position = ctx.Eye + dir * radius + Vector3.down * 0.1f;
            yield return null;
        }

        // Stop the circling breath right behind the player's back and place the figure unseen there.
        Vector3 behindPos;
        bool placed = false;
        bool gotSpot = ctx.TryBehind(Random.Range(1.25f, 1.65f), out behindPos, 32f)
            || ctx.TryBehind(1.05f, out behindPos, 55f);
        if (gotSpot && !ctx.CanSee(behindPos + Vector3.up * 1.4f))
        {
            Vector3 toPlayer = ctx.Player.position - behindPos;
            toPlayer.y = 0f;
            _figure = ctx.Actors.Show(_actorId, behindPos, toPlayer);
            placed = _figure != null;
        }

        if (_breathMover != null)
        {
            _breathMover.transform.position = placed ? behindPos + Vector3.up * 1.5f : ctx.Eye - ctx.LookFlat * 0.9f;
            breathSrc.loop = false;
        }

        // Restore the flashlight with a brief shiver once the blackout ends.
        _suppressedFlashlight = false;
        if (_flashlightWasOn && ctx.Flashlight != null)
        {
            ctx.RestoreFlashlight();
            ctx.Flashlight.SetFlickerSource(FlickerKey, 0.45f);
        }

        float headHeight = _actorId == EncounterActorId.Karakoncolos ? 2.0f : 1.5f;

        // Wait up to 6.5 s for the player to raise the hand mirror and hold it in view for 1.6 s.
        float waitMax = 6.5f;
        float waitElapsed = 0f;
        float mirrorHold = 0f;
        bool repelledByMirror = false;
        bool caughtTurning = false;

        while (waitElapsed < waitMax)
        {
            waitElapsed += Time.deltaTime;

            if (placed && _figure != null)
            {
                Vector3 toPlayer = ctx.Player.position - _figure.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.001f)
                    _figure.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);

                Vector3 headPos = _figure.position + Vector3.up * headHeight;
                Vector3 chestPos = _figure.position + Vector3.up * (headHeight * 0.65f);

                // Hand mirror defense (HandMirror.Instance may be null if scene has no mirror).
                HandMirror mirror = HandMirror.Instance;
                if (mirror != null && (mirror.Shows(headPos, _figure) || mirror.Shows(chestPos, _figure)))
                {
                    mirrorHold += Time.deltaTime;
                    if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.85f);
                    if (mirrorHold >= 1.6f)
                    {
                        repelledByMirror = true;
                        break;
                    }
                }
                else
                {
                    mirrorHold = Mathf.Max(0f, mirrorHold - Time.deltaTime * 0.45f);
                }

                // If the player turns directly around without the mirror, flash and vanish in a flicker dip.
                if (ctx.CanSee(headPos, 0.08f, _figure) && ctx.AngleTo(headPos) < 42f)
                {
                    caughtTurning = true;
                    break;
                }
            }

            yield return null;
        }

        if (repelledByMirror && _figure != null)
        {
            // Driven back by the mirror reflection.
            Sound(_monsterPassWhoosh != null ? _monsterPassWhoosh : breathClip, _figure.position + Vector3.up * 1.4f, 0.85f, 1.0f, 14f);
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.65f);

            Vector3 retreatStart = _figure.position;
            Vector3 away = _figure.position - ctx.Player.position;
            away.y = 0f;
            Vector3 retreatDir = away.sqrMagnitude > 0.001f ? away.normalized : -ctx.LookFlat;
            // Stop short of whatever is behind it.
            float retreat = 0.9f;
            if (Physics.SphereCast(retreatStart + Vector3.up, 0.25f, retreatDir, out RaycastHit wall, retreat, ~0, QueryTriggerInteraction.Ignore))
                retreat = Mathf.Max(0f, wall.distance - 0.05f);
            Vector3 retreatEnd = retreatStart + retreatDir * retreat;

            float retreatDur = 0.45f;
            for (float t = 0f; t < retreatDur; t += Time.deltaTime)
            {
                _figure.position = Vector3.Lerp(retreatStart, retreatEnd, t / retreatDur);
                yield return null;
            }
        }
        else if (caughtTurning && _figure != null)
        {
            Sound(_monsterStingDark, _figure.position + Vector3.up * 1.4f, 0.85f, 1.0f, 16f);
            if (ctx.Tension != null) ctx.Tension.AddFright(0.5f);
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.95f);
            for (float t = 0f; t < 0.24f; t += Time.deltaTime) yield return null;
        }
        else
        {
            // Player never raised the mirror: it exhales right behind them and leaves by itself.
            Vector3 exhalePos = placed && _figure != null ? _figure.position + Vector3.up * 1.5f : ctx.Eye - ctx.LookFlat * 0.8f;
            Sound(breathClip, exhalePos, 0.92f, 0.6f, 10f);
            if (ctx.Cold != null) ctx.Cold.ApplyColdShock(0.05f, 0f);
            for (float t = 0f; t < 0.65f; t += Time.deltaTime) yield return null;
        }

        // Driven off or caught looking: it goes in a dip at once. Otherwise give them a moment to look away.
        yield return ctx.VanishUnseen(() => ctx.InSight(_figure, headHeight), () => HideFigure(ctx),
            repelledByMirror || caughtTurning ? 0f : 1.2f);
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (_breathMover != null)
        {
            Destroy(_breathMover);
            _breathMover = null;
        }

        if (_suppressedFlashlight && _flashlightWasOn && ctx != null)
            ctx.RestoreFlashlight();
        _suppressedFlashlight = false;

        if (ctx != null)
        {
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            HideFigure(ctx);
        }
        _figure = null;
    }

    private void HideFigure(EncounterContext ctx)
    {
        if (ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _figure = null;
    }

    private static Door FindDoorBehindPlayer(EncounterContext ctx)
    {
        Door d = ctx.NearestDoor(ctx.Player.position, 3.4f);
        if (d == null || !d.IsOpen || d.IsLocked) return null;

        Vector3 toDoor = d.transform.position - ctx.Player.position;
        toDoor.y = 0f;
        if (toDoor.sqrMagnitude < 0.04f) return d;
        // Door should be behind or beside the player after stepping through.
        return Vector3.Dot(ctx.LookFlat, toDoor.normalized) < 0.35f ? d : null;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Karakoncolos;
        if (ctx.Actors == null) return false;
        if (ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) { id = EncounterActorId.Karakoncolos; return true; }
        if (ctx.Actors.MayAppear(EncounterActorId.Frozen)) { id = EncounterActorId.Frozen; return true; }
        return false;
    }
}
