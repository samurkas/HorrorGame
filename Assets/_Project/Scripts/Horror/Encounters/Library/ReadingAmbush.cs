using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Triggered when a note or modal closes. Uses a brief light dip on the first frame to cover placing
/// a motionless figure in a doorway or far corner ahead of the player; it stands silently for 0.7-1.2 s,
/// then vanishes on a second dip.
/// </summary>
public class ReadingAmbush : Encounter
{
    private const string FlickerKey = "enc_reading_ambush";
    private const string FearKey = "enc_reading_ambush";

    [Header("Audio")]
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _candlePuff;
    [SerializeField] private AudioClip _floorCreak;

    private struct LightState
    {
        public Light Light;
        public OilLampFlicker Flicker;
        public float BaseIntensity;
    }

    private readonly List<LightState> _dippedLights = new List<LightState>(8);
    private readonly List<Vector3> _candidates = new List<Vector3>(8);

    private Light[] _sceneLights;
    private Light _stoveLight;
    private float _stoveLightMul = 1f;
    private EncounterActorId _actorId;
    private Transform _figure;
    private bool _cutFlashlight;

    public override EncounterTrigger Triggers => EncounterTrigger.ModalClosed;
    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(1, 4, 3, 140f, 1f);

    private void Start()
    {
        _sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
    }

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx.Room == HouseRoom.None || ctx.Room == HouseRoom.Yard || ctx.Room == HouseRoom.Attic)
            return false;
        if (!TryPickActor(ctx, out _)) return false;
        return TryPickSpot(ctx, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        // Position must be chosen on the first frame after the modal closes and covered by a short light dip.
        if (!TryPickActor(ctx, out _actorId) || !TryPickSpot(ctx, out Vector3 spot)) yield break;

        CacheNearbyRoomLights(ctx);
        if (ctx.Ambient != null) ctx.Ambient.DuckForScare(2.6f);

        bool calm = GameSettings.ReducedFlashing;
        float coverDip = calm ? 0.24f : 0.14f;

        // First dip covers the appearance.
        SetRoomLightsScale(0.04f);
        if (ctx.Flashlight != null)
        {
            ctx.Flashlight.SetFlickerSource(FlickerKey, 0.85f);
            if (ctx.Flashlight.IsOn)
            {
                _cutFlashlight = true;
                ctx.Flashlight.SetOn(false);
            }
        }

        Vector3 facing = ctx.Player.position - spot;
        facing.y = 0f;
        _figure = ctx.Actors.Show(_actorId, spot, facing);
        if (_figure == null) yield break;
        ctx.Actors.SetAnimationSpeed(_actorId, 0.08f);

        for (float t = 0f; t < coverDip; t += Time.deltaTime) yield return null;

        // Lights return: the figure is simply standing there.
        SetRoomLightsScale(1f);
        if (_cutFlashlight && ctx.Flashlight != null)
        {
            ctx.Flashlight.SetOn(true);
            _cutFlashlight = false;
        }
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0.2f);
        if (ctx.Tension != null) ctx.Tension.AddFright(0.42f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.55f);
        Sound(_floorCreak, spot + Vector3.up * 0.2f, 0.35f, 1.0f, 12f);

        float standDuration = Random.Range(0.7f, 1.2f);
        for (float t = 0f; t < standDuration; t += Time.deltaTime) yield return null;

        // Second dip covers the disappearance.
        float vanishDip = calm ? 0.30f : 0.20f;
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

        Sound(_candlePuff != null ? _candlePuff : _monsterBreathClose, spot + Vector3.up * 1.3f, 0.55f, 1.0f, 14f);
        ctx.Actors.SetAnimationSpeed(_actorId, 1f);
        ctx.Actors.Hide(_actorId);
        _figure = null;

        for (float t = 0f; t < vanishDip; t += Time.deltaTime) yield return null;

        SetRoomLightsScale(1f);
        if (_cutFlashlight && ctx.Flashlight != null)
        {
            ctx.Flashlight.SetOn(true);
            _cutFlashlight = false;
        }
        if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    private void LateUpdate()
    {
        if (_stoveLight != null && _stoveLightMul < 0.999f)
            _stoveLight.intensity *= _stoveLightMul;
    }

    public override void Cleanup(EncounterContext ctx)
    {
        RestoreRoomLights();

        if (_cutFlashlight && ctx != null && ctx.Flashlight != null)
            ctx.Flashlight.SetOn(true);
        _cutFlashlight = false;

        if (ctx != null)
        {
            if (ctx.Flashlight != null) ctx.Flashlight.SetFlickerSource(FlickerKey, 0f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            if (ctx.Actors != null && _figure != null)
            {
                ctx.Actors.SetAnimationSpeed(_actorId, 1f);
                ctx.Actors.Hide(_actorId);
            }
        }
        _figure = null;
    }

    private bool TryPickSpot(EncounterContext ctx, out Vector3 picked)
    {
        picked = Vector3.zero;
        if (!HouseMap.TryGet(ctx.Room, out HouseMap.Room room)) return false;

        _candidates.Clear();
        Vector3 eye = ctx.Eye;
        Vector3 look = ctx.LookFlat;

        // Doorway of the current room plus its far corners.
        AddIfValid(ctx, HouseMap.ToWorld(room.Door), eye, look);
        if (room.Corners != null)
        {
            for (int i = 0; i < room.Corners.Length; i++)
                AddIfValid(ctx, HouseMap.ToWorld(room.Corners[i]), eye, look);
        }

        if (_candidates.Count == 0) return false;
        picked = _candidates[Random.Range(0, _candidates.Count)];
        return true;
    }

    private void AddIfValid(EncounterContext ctx, Vector3 floor, Vector3 eye, Vector3 look)
    {
        Vector3 to = floor - ctx.Player.position;
        to.y = 0f;
        float dist = to.magnitude;
        if (dist < 2.3f || dist > 10.5f) return;

        // Must be broadly in front of the player so they see it as soon as the note drops.
        if (Vector3.Dot(look, to / dist) < 0.35f) return;
        if (!ctx.Fits(floor, 0.26f, 1.75f)) return;
        if (!ctx.Clear(eye, floor + Vector3.up * 1.35f)) return;
        _candidates.Add(floor);
    }

    private void CacheNearbyRoomLights(EncounterContext ctx)
    {
        RestoreRoomLights();
        if (_sceneLights == null) _sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
        _stoveLight = ctx.Stove != null ? ctx.Stove.GetComponentInChildren<Light>(true) : null;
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
            // Skip stove light (Stove.Update rewrites it every frame); room lamps/candles dip cleanly.
            if (ctx.Stove != null && l.transform.IsChildOf(ctx.Stove.transform)) continue;

            _dippedLights.Add(new LightState { Light = l, Flicker = fl, BaseIntensity = l.intensity });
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
            else s.Light.intensity = s.BaseIntensity * mul;
        }
    }

    private void RestoreRoomLights()
    {
        SetRoomLightsScale(1f);
        _stoveLight = null;
        _dippedLights.Clear();
    }

    private static bool TryPickActor(EncounterContext ctx, out EncounterActorId id)
    {
        id = EncounterActorId.Frozen;
        if (ctx.Actors == null) return false;
        bool preferFrozen = ctx.Act >= 3 || (ctx.Act == 2 && Random.value < 0.5f);
        EncounterActorId primary = preferFrozen ? EncounterActorId.Frozen : EncounterActorId.Karakoncolos;
        EncounterActorId secondary = preferFrozen ? EncounterActorId.Karakoncolos : EncounterActorId.Frozen;
        if (ctx.Actors.Has(primary)) { id = primary; return true; }
        if (ctx.Actors.Has(secondary)) { id = secondary; return true; }
        return false;
    }
}
