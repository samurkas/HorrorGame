using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Frozen stands motionless in a corner of an already visited room, facing straight into the wall.
/// Nothing happens until the player steps within ~3 m or holds the flashlight beam on it for 1.5 s;
/// then only its head slowly turns toward them, the light dips, and it is gone.
/// </summary>
public class WallFacer : Encounter
{
    private const string FlickerKey = "enc_wall_facer";
    private const string FearKey = "enc_wall_facer";

    [Header("Audio")]
    [SerializeField] private AudioClip _boneCrack;
    [SerializeField] private AudioClip _breathShiverOld;
    [SerializeField] private AudioClip _candlePuff;

    private struct LightState
    {
        public Light Light;
        public OilLampFlicker Flicker;
        public float BaseIntensity;
    }

    private readonly List<LightState> _dippedLights = new List<LightState>(8);
    private readonly List<Vector3> _validCorners = new List<Vector3>(4);

    private Light[] _sceneLights;
    private float[] _baseIntensities;   // taken once, so a mid-flicker value can never become the new normal
    private Light _stoveLight;
    private float _stoveLightMul = 1f;
    private Transform _figure;
    private Transform _headBone;
    private FrozenPresence _frozen;   // owns his head; we only tell it where to point
    private bool _headAnimated;
    private Quaternion _headRestLocalRot;
    private float _headYaw;
    private bool _turningRootFallback;
    private Quaternion _rootBaseRot;
    private bool _cutFlashlight;

    public override EncounterTrigger Triggers => EncounterTrigger.RoomRevisited;
    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 2, 155f, 1f);

    private void Start() => CacheSceneLights();

    private void CacheSceneLights()
    {
        _sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        _baseIntensities = new float[_sceneLights.Length];
        for (int i = 0; i < _sceneLights.Length; i++)
            _baseIntensities[i] = _sceneLights[i].intensity;
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (!IsValidRoom(ctx.Room)) return false;
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Frozen)) return false;
        return TryPickCorner(ctx, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Frozen)) yield break;
        if (!TryPickCorner(ctx, out Vector3 corner, out Vector3 wallFacing)) yield break;

        if (ctx.CanSee(corner + Vector3.up * 1.55f) || ctx.CanSee(corner + Vector3.up * 0.85f))
            yield break;

        HouseRoom startRoom = ctx.Room;
        _figure = ctx.Actors.Show(EncounterActorId.Frozen, corner, wallFacing);
        if (_figure == null) yield break;

        _rootBaseRot = _figure.rotation;
        ctx.Actors.SetAnimationSpeed(EncounterActorId.Frozen, 0f);
        CacheHeadBone(_figure);
        _headYaw = 0f;
        _frozen = _figure.GetComponentInChildren<FrozenPresence>();
        if (_frozen != null) _frozen.HeadYaw = 0f;

        // Wait silently until player approaches within ~3 m or shines the flashlight on it for 1.5 s.
        float maxWait = 15.5f;
        float elapsed = 0f;
        float litSeconds = 0f;
        float outsideRoomSeconds = 0f;
        bool triggered = false;

        while (elapsed < maxWait)
        {
            elapsed += Time.deltaTime;

            if (ctx.Room != startRoom)
            {
                outsideRoomSeconds += Time.deltaTime;
                if (outsideRoomSeconds > 2.2f) break;
            }
            else
            {
                outsideRoomSeconds = 0f;
            }

            Vector3 chestPos = corner + Vector3.up * 1.15f;
            Vector3 headPos = GetHeadWorldPos();
            float dist = Vector3.Distance(ctx.Player.position, corner);

            if (dist <= 3.05f && ctx.Clear(ctx.Eye, headPos, _figure))
            {
                triggered = true;
                break;
            }

            bool lit = false;
            if (ctx.Flashlight != null && ctx.Flashlight.IsOn && ctx.Flashlight.Beam != null)
            {
                Light beam = ctx.Flashlight.Beam;
                Vector3 toChest = chestPos - beam.transform.position;
                float beamDist = toChest.magnitude;
                if (beamDist < beam.range
                    && Vector3.Angle(beam.transform.forward, toChest) < beam.spotAngle * 0.45f
                    && ctx.Clear(beam.transform.position, chestPos, _figure))
                {
                    lit = true;
                }
            }

            litSeconds = lit ? litSeconds + Time.deltaTime : Mathf.Max(0f, litSeconds - Time.deltaTime * 0.5f);
            if (litSeconds >= 1.5f)
            {
                triggered = true;
                break;
            }

            yield return null;
        }

        if (!triggered)
        {
            // Left or timed out: if they are still watching it, give them a few seconds to look away.
            yield return ctx.VanishUnseen(() => ctx.InSight(_figure, 1.75f), () => HideAndRestoreFigure(ctx), 3f);
            yield break;
        }

        // Only the head turns slowly around over the shoulder toward the player.
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(3.2f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.55f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.7f);

        Vector3 toPlayer = ctx.Player.position - corner;
        toPlayer.y = 0f;
        float sideSign = Vector3.Dot(_figure.right, toPlayer) >= 0f ? 1f : -1f;
        float targetYaw = sideSign * Random.Range(148f, 168f);
        float turnDur = Random.Range(1.25f, 1.75f);

        Sound(_boneCrack, GetHeadWorldPos(), 0.72f, 1.0f, 12f);

        bool playedShiver = false;
        for (float t = 0f; t < turnDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / turnDur);
            _headYaw = targetYaw * Mathf.SmoothStep(0f, 1f, u);
            if (_turningRootFallback && _figure != null)
                _figure.rotation = Quaternion.Euler(0f, _headYaw * 0.55f, 0f) * _rootBaseRot;
            if (!playedShiver && u > 0.45f)
            {
                playedShiver = true;
                Sound(_breathShiverOld != null ? _breathShiverOld : ProceduralAudio.CloseBreath(), GetHeadWorldPos(), 0.75f, 1.0f, 12f);
            }
            yield return null;
        }
        _headYaw = targetYaw;

        float hold = Random.Range(0.35f, 0.6f);
        for (float t = 0f; t < hold; t += Time.deltaTime) yield return null;

        // Dark dip; gone.
        CacheNearbyRoomLights(ctx);
        bool calm = GameSettings.ReducedFlashing;
        float dipDur = calm ? 0.34f : 0.24f;

        SetRoomLightsScale(0.03f);
        if (ctx.Flashlight != null)
        {
            ctx.Flashlight.SetFlickerSource(FlickerKey, 0.9f);
            if (ctx.Flashlight.IsOn)
            {
                _cutFlashlight = true;
                ctx.Flashlight.SetOn(false);
            }
        }

        Sound(_candlePuff, corner + Vector3.up * 1.4f, 0.55f, 1.0f, 12f);
        HideAndRestoreFigure(ctx);

        for (float t = 0f; t < dipDur; t += Time.deltaTime) yield return null;

        RestoreRoomLights();
        if (_cutFlashlight)
        {
            ctx.RestoreFlashlight();
            _cutFlashlight = false;
        }
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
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
        RestoreRoomLights();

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
            _figure = null;
        }
    }

    private void HideAndRestoreFigure(EncounterContext ctx)
    {
        RestoreHeadOnly();
        if (ctx.Actors != null && _figure != null)
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Frozen, 1f);
            ctx.Actors.Hide(EncounterActorId.Frozen);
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

    private static bool IsValidRoom(HouseRoom room) =>
        room == HouseRoom.Living || room == HouseRoom.Kitchen || room == HouseRoom.Bedroom
        || room == HouseRoom.Pantry || room == HouseRoom.Grandfather
        || room == HouseRoom.Barn || room == HouseRoom.Cellar;

    private bool TryPickCorner(EncounterContext ctx, out Vector3 cornerWorld, out Vector3 wallFacing)
    {
        cornerWorld = Vector3.zero;
        wallFacing = Vector3.forward;
        if (!HouseMap.TryGet(ctx.Room, out HouseMap.Room room) || room.Corners == null) return false;

        _validCorners.Clear();
        for (int i = 0; i < room.Corners.Length; i++)
        {
            Vector3 c = HouseMap.ToWorld(room.Corners[i]);
            float dist = Vector3.Distance(ctx.Player.position, c);
            if (dist < 2.2f || dist > 12f) continue;
            if (ctx.CanSee(c + Vector3.up * 1.55f) || ctx.CanSee(c + Vector3.up * 0.85f)) continue;
            if (!ctx.Fits(c, 0.25f, 1.75f)) continue;
            _validCorners.Add(c);
        }

        if (_validCorners.Count == 0) return false;
        cornerWorld = _validCorners[Random.Range(0, _validCorners.Count)];

        // Face away from the room centre straight into the corner walls.
        Vector3 outward = cornerWorld - HouseMap.Centre(ctx.Room);
        outward.y = 0f;
        wallFacing = outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.forward;
        return true;
    }

    private Vector3 GetHeadWorldPos()
    {
        if (_headBone != null) return _headBone.position;
        return _figure != null ? _figure.position + Vector3.up * 1.55f : Vector3.zero;
    }

    private void CacheHeadBone(Transform root)
    {
        _headBone = null;
        _turningRootFallback = false;
        Animator anim = root.GetComponentInChildren<Animator>(true);
        _headAnimated = anim != null && anim.enabled && anim.runtimeAnimatorController != null;

        if (anim != null && anim.isHuman)
        {
            Transform h = anim.GetBoneTransform(HumanBodyBones.Head);
            if (h != null)
            {
                _headBone = h;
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

    private void CacheNearbyRoomLights(EncounterContext ctx)
    {
        RestoreRoomLights();
        if (_sceneLights == null) CacheSceneLights();
        _stoveLight = ctx.Stove != null ? ctx.Stove.FireLight : null;
        _stoveLightMul = 1f;
        Light flashBeam = ctx.Flashlight != null ? ctx.Flashlight.Beam : null;
        Vector3 playerPos = ctx.Player.position;

        for (int i = 0; i < _sceneLights.Length; i++)
        {
            Light l = _sceneLights[i];
            if (l == null || !l.enabled || l.type == LightType.Directional || l == flashBeam) continue;
            if ((l.transform.position - playerPos).sqrMagnitude > 81f) continue;

            OilLampFlicker fl = l.GetComponent<OilLampFlicker>();
            if (fl != null && fl.IsExtinguished) continue;
            // The fire is dimmed once, in LateUpdate (Stove.Update rewrites it every frame).
            if (l == _stoveLight || (ctx.Stove != null && l.transform.IsChildOf(ctx.Stove.transform))) continue;
            // Cut by the story, or dark when the base was taken: leave it alone.
            if (l.intensity <= 0.0001f || _baseIntensities[i] <= 0.0001f) continue;

            _dippedLights.Add(new LightState { Light = l, Flicker = fl, BaseIntensity = _baseIntensities[i] });
        }
    }

    private void SetRoomLightsScale(float mul)
    {
        _stoveLightMul = mul;
        for (int i = 0; i < _dippedLights.Count; i++)
        {
            LightState s = _dippedLights[i];
            if (s.Light == null) continue;
            if (s.Flicker != null) s.Flicker.SetScareMultiplier(mul);
            else if (s.Light.intensity > 0.0001f) s.Light.intensity = s.BaseIntensity * mul;   // cut meanwhile: stays cut
        }
    }

    private void RestoreRoomLights()
    {
        SetRoomLightsScale(1f);
        _stoveLight = null;
        _dippedLights.Clear();
    }
}
