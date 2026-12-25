using System.Collections;
using UnityEngine;

/// <summary>
/// Returning to the living room, the player finds a figure crouched in front of the stove with its back
/// to the room and the fire burned low. After a beat its head begins to turn, the hearth dips dark, and
/// it vanishes while draining some stove fuel.
/// </summary>
public class StoveSitter : Encounter
{
    private const string FlickerKey = "enc_stove_sitter";
    private const string FearKey = "enc_stove_sitter";
    private const float MinDistance = 2.6f;   // from the player when it settles; nearer than this it would sit inside them
    private const float TooClose = 1.5f;      // walked up to it: it does not wait to be touched

    [Header("Audio")]
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _boneCrack;
    [SerializeField] private AudioClip _candlePuff;

    private EncounterActorId _actorId;
    private Transform _figure;
    private Vector3 _savedScale = Vector3.one;
    private bool _hasSavedScale;

    private Transform _headBone;
    private FrozenPresence _frozen;   // owns his head; we only tell it where to point
    private bool _headAnimated;
    private Quaternion _headRestLocalRot;
    private float _headYaw;
    private bool _turningRootFallback;
    private Quaternion _rootBaseRot;

    private Light _stoveLight;
    private float _stoveLightMul = 1f;
    private Vector3 _stoveLightRest;
    private bool _stoveLightMoved;
    private bool _cutFlashlight;

    public override EncounterTrigger Triggers => EncounterTrigger.RoomRevisited;
    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 2, 160f, 1f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx.Room != HouseRoom.Living) return false;
        if (ctx.Stove == null || !ctx.Stove.IsLit) return false;
        if (!TryPickActor(ctx, out _)) return false;

        Vector3 sitPos = ComputeSitPosition(ctx.Stove.transform.position, 0f, 1.05f);
        if (FlatDistance(ctx.Player.position, sitPos) < MinDistance) return false;
        if (ctx.CanSee(sitPos + Vector3.up * 0.85f) || ctx.CanSee(sitPos + Vector3.up * 0.35f))
            return false;
        return true;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx.Stove == null || !TryPickActor(ctx, out _actorId)) yield break;

        Vector3 stovePos = ctx.Stove.transform.position;
        float lateral = Random.Range(-0.22f, 0.22f);
        float forwardOffset = Random.Range(0.95f, 1.18f);
        Vector3 sitPos = ComputeSitPosition(stovePos, lateral, forwardOffset);

        if (FlatDistance(ctx.Player.position, sitPos) < MinDistance
            || ctx.CanSee(sitPos + Vector3.up * 0.85f) || ctx.CanSee(sitPos + Vector3.up * 0.35f))
            yield break;

        Vector3 faceStove = stovePos - sitPos;
        faceStove.y = 0f;
        if (faceStove.sqrMagnitude < 0.001f) faceStove = Vector3.left;

        _figure = ctx.Actors.Show(_actorId, sitPos, faceStove);
        if (_figure == null) yield break;

        _savedScale = _figure.localScale;
        _hasSavedScale = true;
        _figure.localScale = new Vector3(_savedScale.x, _savedScale.y * 0.64f, _savedScale.z);
        _rootBaseRot = _figure.rotation * Quaternion.Euler(14f, 0f, 0f);
        _figure.rotation = _rootBaseRot;
        ctx.Actors.SetAnimationSpeed(_actorId, 0.15f);

        CacheHeadBone(_figure);
        _headYaw = 0f;
        _frozen = _figure.GetComponentInChildren<FrozenPresence>();
        if (_frozen != null) _frozen.HeadYaw = 0f;

        // The fire cowers: its light sinks to the firebox, so the sitter is a black shape with a burning edge.
        // Left where it is, the light would hang inside the figure's head.
        _stoveLight = ctx.Stove.FireLight;
        _stoveLightMul = 0.55f;
        if (_stoveLight != null)
        {
            _stoveLightRest = _stoveLight.transform.position;
            _stoveLightMoved = true;
            Vector3 low = Vector3.Lerp(stovePos, sitPos, 0.45f);
            _stoveLight.transform.position = new Vector3(low.x, HouseMap.FloorY(HouseRoom.Living) + 0.6f, low.z);
        }
        // A forced run may find the fire already out; draining must not bring the last ember back.
        if (ctx.Stove.IsLit) ctx.Stove.DrainFuel(Random.Range(0.10f, 0.16f));

        AudioClip idleClip = _actorId == EncounterActorId.Frozen
            ? (_breathShiverOld != null ? _breathShiverOld : ProceduralAudio.CloseBreath())
            : (_monsterBreathClose != null ? _monsterBreathClose : ProceduralAudio.CloseBreath());
        Sound(idleClip, sitPos + Vector3.up * 0.8f, 0.45f, 1.0f, 10f);

        // Stay still while unwatched, waiting for the player to look over or for a brief timeout.
        float grace = Random.Range(0.45f, 0.9f);
        float maxWait = Random.Range(5.5f, 8.0f);
        float elapsed = 0f;
        bool noticed = false;

        while (elapsed < maxWait && ctx.Room == HouseRoom.Living)
        {
            elapsed += Time.deltaTime;
            if (Crowded(ctx)) { noticed = true; break; }
            if (elapsed >= grace)
            {
                Vector3 headWorld = GetHeadWorldPos();
                if (ctx.CanSee(headWorld, 0.06f, _figure) || (ctx.AngleTo(headWorld) < 42f && ctx.Clear(ctx.Eye, headWorld, _figure)))
                {
                    noticed = true;
                    break;
                }
            }
            yield return null;
        }

        if (!noticed)
        {
            // Player left or never looked; fade fire back and vanish unseen.
            float restoreDur = 0.4f;
            for (float t = 0f; t < restoreDur; t += Time.deltaTime)
            {
                _stoveLightMul = Mathf.Lerp(0.55f, 1f, t / restoreDur);
                yield return null;
            }
            yield break;
        }

        // Hold for a tense moment before the head begins to turn.
        if (ctx.Tension != null) ctx.Tension.AddFright(0.32f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.45f);
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(3.5f);

        float hold = Random.Range(0.55f, 1.0f);
        for (float t = 0f; t < hold && !Crowded(ctx); t += Time.deltaTime) yield return null;

        // Turn the head toward whichever shoulder the player is on (with slight randomness).
        Vector3 toPlayer = ctx.Player.position - _figure.position;
        toPlayer.y = 0f;
        float sideSign = Vector3.Dot(_figure.right, toPlayer) >= 0f ? 1f : -1f;
        float targetYaw = sideSign * Random.Range(75f, 98f);
        float turnDur = Random.Range(1.1f, 1.65f);

        Sound(_boneCrack, GetHeadWorldPos(), 0.65f, 1.0f, 12f);
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.45f);

        for (float t = 0f; t < turnDur && !Crowded(ctx, 1.1f); t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / turnDur);
            _headYaw = targetYaw * k;
            if (_turningRootFallback && _figure != null)
                _figure.rotation = Quaternion.Euler(0f, _headYaw * 0.55f, 0f) * _rootBaseRot;
            yield return null;
        }

        // Dark dip of hearth (and briefly the flashlight if on) to cover the disappearance.
        bool calm = GameSettings.ReducedFlashing;
        float dipIn = calm ? 0.32f : 0.16f;
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.85f);
        for (float t = 0f; t < dipIn; t += Time.deltaTime)
        {
            _stoveLightMul = Mathf.Lerp(0.55f, 0.02f, t / dipIn);
            yield return null;
        }
        _stoveLightMul = 0.02f;
        RestoreStoveLight();

        if (ctx.Flashlight != null && ctx.Flashlight.IsOn)
        {
            _cutFlashlight = true;
            ctx.Flashlight.SetOn(false);
        }

        Sound(_candlePuff != null ? _candlePuff : ProceduralAudio.CloseBreath(), stovePos + Vector3.up * 0.5f, 0.7f, 1.0f, 14f);
        HideAndRestoreFigure(ctx);

        float darkHold = calm ? 0.34f : 0.22f;
        for (float t = 0f; t < darkHold; t += Time.deltaTime) yield return null;

        if (_cutFlashlight)
        {
            ctx.RestoreFlashlight();
            _cutFlashlight = false;
        }
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);

        float dipOut = 0.45f;
        for (float t = 0f; t < dipOut; t += Time.deltaTime)
        {
            _stoveLightMul = Mathf.Lerp(0.02f, 1f, t / dipOut);
            yield return null;
        }
        _stoveLightMul = 1f;
    }

    private void LateUpdate()
    {
        if (_stoveLight != null && _stoveLightMul < 0.999f)
            _stoveLight.intensity *= _stoveLightMul;

        if (_frozen != null)
        {
            _frozen.HeadYaw = _headYaw;
            return;
        }
        if (_headBone != null && Mathf.Abs(_headYaw) > 0.01f)
        {
            if (!_headAnimated) _headBone.localRotation = _headRestLocalRot;
            _headBone.Rotate(Vector3.up, _headYaw, Space.World);
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        _stoveLightMul = 1f;
        RestoreStoveLight();
        _stoveLight = null;

        if (_cutFlashlight && ctx != null)
            ctx.RestoreFlashlight();
        _cutFlashlight = false;

        if (ctx != null)
        {
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            HideAndRestoreFigure(ctx);
        }
        else
        {
            RestoreHeadOnly();
            if (_figure != null && _hasSavedScale) _figure.localScale = _savedScale;
            _hasSavedScale = false;
            _figure = null;
        }
    }

    private void RestoreStoveLight()
    {
        if (_stoveLightMoved && _stoveLight != null) _stoveLight.transform.position = _stoveLightRest;
        _stoveLightMoved = false;
    }

    private void HideAndRestoreFigure(EncounterContext ctx)
    {
        RestoreHeadOnly();
        if (_figure != null && _hasSavedScale) _figure.localScale = _savedScale;
        _hasSavedScale = false;
        if (ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(_actorId, 1f);
            ctx.Actors.Hide(_actorId);
        }
        _figure = null;
    }

    private void RestoreHeadOnly()
    {
        if (_headBone != null && !_headAnimated)
            _headBone.localRotation = _headRestLocalRot;
        _headBone = null;
        _frozen = null;
        _headYaw = 0f;
        _turningRootFallback = false;
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Frozen;
        if (ctx.Actors == null) return false;
        bool early = ctx.Act <= 2;
        EncounterActorId primary = early ? EncounterActorId.Karakoncolos : EncounterActorId.Frozen;
        EncounterActorId secondary = early ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
        if (ctx.Actors.MayAppear(primary)) { id = primary; return true; }
        if (ctx.Actors.MayAppear(secondary)) { id = secondary; return true; }
        return false;
    }

    private bool Crowded(EncounterContext ctx, float distance = TooClose) =>
        _figure != null && FlatDistance(ctx.Player.position, _figure.position) < distance;

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static Vector3 ComputeSitPosition(Vector3 stovePos, float lateralZ, float eastOffset)
    {
        float floorY = HouseMap.FloorY(HouseRoom.Living);
        return new Vector3(stovePos.x + eastOffset, floorY, stovePos.z + lateralZ);
    }

    private Vector3 GetHeadWorldPos()
    {
        if (_headBone != null) return _headBone.position;
        return _figure != null ? _figure.position + Vector3.up * 0.95f : Vector3.zero;
    }

    private void CacheHeadBone(Transform root)
    {
        _headBone = null;
        _turningRootFallback = false;

        Animator anim = root.GetComponentInChildren<Animator>(true);
        _headAnimated = anim != null && anim.enabled && anim.runtimeAnimatorController != null;

        MonsterPresence mp = root.GetComponentInChildren<MonsterPresence>(true);
        if (mp != null && mp.Skull != null)
        {
            _headBone = mp.Skull;
            _headRestLocalRot = _headBone.localRotation;
            return;
        }

        if (anim != null && anim.isHuman)
        {
            Transform humanHead = anim.GetBoneTransform(HumanBodyBones.Head);
            if (humanHead != null)
            {
                _headBone = humanHead;
                _headRestLocalRot = _headBone.localRotation;
                return;
            }
        }

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string n = children[i].name;
            if (n.IndexOf("head", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("skull", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n == "joint4")
            {
                _headBone = children[i];
                _headRestLocalRot = _headBone.localRotation;
                return;
            }
        }

        _turningRootFallback = true;
    }
}
