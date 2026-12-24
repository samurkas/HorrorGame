using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Triggered when the player crouches or picks up an item near a bed or table. Karakoncolos is lowered
/// to floor level underneath the furniture so only its head, glowing eyes and reaching silhouette show
/// in the shadow; shining the flashlight on it makes it recoil back into the dark.
/// </summary>
public class UnderFurniture : Encounter
{
    private const string FearKey = "enc_under_furniture";

    private static readonly string[] FurnitureNames =
    {
        "Bed_Bedroom",
        "Bed_Grandfather",
        "Kitchen_Table",
        "GF_Table",
        "painted_wooden_table",
        "WoodenTable_02",
        "Cellar_Table"
    };

    [Header("Audio")]
    [SerializeField] private AudioClip _clothDrag;
    [SerializeField] private AudioClip _monsterBreathClose;
    [SerializeField] private AudioClip _floorCreak;

    private struct FurnitureSpot
    {
        public Transform Transform;
        public Vector3 Center;
        public Vector3 Extents;
    }

    private readonly List<FurnitureSpot> _furniture = new List<FurnitureSpot>(8);

    private Transform _figure;
    private MonsterPresence _presence;
    private Vector3 _bendAxis;
    private const float NeckBend = 48f;
    private bool _cachedFurniture;

    public override EncounterTrigger Triggers => EncounterTrigger.Crouched | EncounterTrigger.ItemTaken;
    public override EncounterWeight Weight => EncounterWeight.Presence;

    // Configured in Reset() only (not Awake()) so EncounterBuilder and Inspector overrides are preserved.
    private void Reset() => Configure(2, 4, 3, 135f, 1.1f);

    private void Start() => CacheFurniture();

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) return false;
        if (ctx.Room == HouseRoom.Yard || ctx.Room == HouseRoom.Attic || ctx.Room == HouseRoom.None) return false;
        if (!_cachedFurniture) CacheFurniture();
        return TryFindNearbyFurniture(ctx, out _, out _, out _);
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx.Actors == null || !ctx.Actors.MayAppear(EncounterActorId.Karakoncolos)) yield break;
        if (!_cachedFurniture) CacheFurniture();
        if (!TryFindNearbyFurniture(ctx, out FurnitureSpot spot, out Vector3 towardPlayer, out float floorY)) yield break;

        Vector3 center = spot.Center;
        center.y = floorY;

        // Compute the furniture's edge along towardPlayer so the head peeks cleanly from beneath/beside the skirt.
        float edgeDist = EdgeDistance(towardPlayer, spot.Extents);
        Vector3 side = Vector3.Cross(Vector3.up, towardPlayer).normalized;
        float lateral = Random.Range(-0.20f, 0.20f);

        Vector3 tuckedHorizontal = center + towardPlayer * Mathf.Max(0f, edgeDist - 0.42f) + side * lateral;
        Vector3 peekHorizontal = center + towardPlayer * (edgeDist + Random.Range(0.06f, 0.14f)) + side * lateral;

        // Place only while the tucked spot under the furniture cannot be seen.
        if (ctx.CanSee(tuckedHorizontal + Vector3.up * 0.16f)) yield break;
        // A table is open underneath although its collider is a full box: cover the arrival with a blink of the light.
        bool open = spot.Transform != null && spot.Transform.name.IndexOf("table", System.StringComparison.OrdinalIgnoreCase) >= 0;
        bool blink = open && ctx.CanSee(tuckedHorizontal + Vector3.up * 0.16f, 0f, spot.Transform);
        if (blink)
        {
            ctx.BeginDip(0.28f);
            yield return new WaitForSeconds(0.12f);
        }

        _figure = ctx.Actors.Show(EncounterActorId.Karakoncolos, tuckedHorizontal, towardPlayer);
        if (_figure == null) yield break;

        // It lies on its back with the head toward the player and slides out: an upside-down face, looking up at you.
        // LateUpdate bends the neck so the face meets the player instead of the ceiling.
        Quaternion peekRot = Quaternion.LookRotation(Vector3.up, towardPlayer);
        _figure.rotation = peekRot;
        _presence = _figure.GetComponentInChildren<MonsterPresence>(true);
        _bendAxis = Vector3.Cross(Vector3.up, towardPlayer).normalized;
        Vector3 skullOffset = (_presence != null && _presence.Skull != null) ? _presence.Skull.position - _figure.position : Vector3.zero;
        if (skullOffset.magnitude < 1.5f || skullOffset.magnitude > 2.8f) skullOffset = towardPlayer * 2.08f;

        Vector3 headWorld = new Vector3(peekHorizontal.x, floorY + 0.24f, peekHorizontal.z);
        Vector3 peekPos = headWorld - skullOffset;
        Vector3 tuckedPos = new Vector3(tuckedHorizontal.x, floorY + 0.2f, tuckedHorizontal.z) - skullOffset;

        _figure.SetPositionAndRotation(tuckedPos, peekRot);
        ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 0.22f);

        if (blink)
        {
            yield return new WaitForSeconds(0.12f);
            ctx.EndDip();
        }

        // Creep forward from deep under the bed/table into the shadow edge.
        Sound(_clothDrag != null ? _clothDrag : _floorCreak, peekHorizontal + Vector3.up * 0.1f, 0.55f, 0.8f, 10f);
        float creepDur = Random.Range(0.65f, 1.05f);
        for (float t = 0f; t < creepDur; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / creepDur);
            _figure.SetPositionAndRotation(Vector3.Lerp(tuckedPos, peekPos, u), peekRot);
            yield return null;
        }
        _figure.SetPositionAndRotation(peekPos, peekRot);

        // Wait until the player lights it up (eyes flare via MonsterPresence) or walks away / times out.
        float maxWait = Random.Range(9.0f, 12.0f);
        float elapsed = 0f;
        float litTime = 0f;
        bool spookedByLight = false;

        while (elapsed < maxWait)
        {
            elapsed += Time.deltaTime;
            float dist = Vector3.Distance(ctx.Player.position, headWorld);
            if (dist > 5.8f) break;

            bool lit = false;
            if (ctx.Flashlight != null && ctx.Flashlight.IsOn && ctx.Flashlight.Beam != null)
            {
                Light beam = ctx.Flashlight.Beam;
                Vector3 toHead = headWorld - beam.transform.position;
                float beamDist = toHead.magnitude;
                if (beamDist < beam.range
                    && Vector3.Angle(beam.transform.forward, toHead) < beam.spotAngle * 0.45f
                    && ctx.Clear(beam.transform.position, headWorld, _figure))
                {
                    lit = true;
                }
            }

            if (lit)
            {
                litTime += Time.deltaTime;
                if (litTime >= 0.36f)
                {
                    spookedByLight = true;
                    break;
                }
            }
            else
            {
                litTime = Mathf.Max(0f, litTime - Time.deltaTime * 0.5f);
            }

            yield return null;
        }

        // Pull back rapidly when lit (or quietly slip back into the dark on timeout).
        if (spookedByLight)
        {
            if (ctx.Tension != null) ctx.Tension.AddFright(0.48f);
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0.58f);
            Sound(_clothDrag != null ? _clothDrag : ProceduralAudio.Scratch(), headWorld, 0.8f, 0.8f, 12f);
            Sound(_monsterBreathClose, headWorld, 0.5f, 0.8f, 10f);
        }

        Vector3 recoilPos = tuckedPos - towardPlayer * 0.45f;
        float pullDur = spookedByLight ? Random.Range(0.28f, 0.42f) : 0.75f;
        for (float t = 0f; t < pullDur; t += Time.deltaTime)
        {
            float u = Mathf.Clamp01(t / pullDur);
            _figure.SetPositionAndRotation(Vector3.Lerp(peekPos, recoilPos, u * u), peekRot);
            yield return null;
        }

        // Under a bed it is gone from sight already; under an open table the lamps dip for the moment it takes to leave.
        Vector3 hidden = recoilPos + skullOffset;
        yield return ctx.VanishUnseen(() => _figure != null && ctx.CanSee(hidden, 0f, _figure), () =>
        {
            ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 1f);
            ctx.Actors.Hide(EncounterActorId.Karakoncolos);
            _figure = null;
        }, 0.25f);
        if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
    }

    private void LateUpdate()
    {
        if (_figure == null || _presence == null || _presence.Skull == null) return;
        _presence.Skull.rotation = Quaternion.AngleAxis(NeckBend, _bendAxis) * _presence.Skull.rotation;
    }

    public override void Cleanup(EncounterContext ctx)
    {
        if (ctx != null)
        {
            if (ctx.Hands != null) ctx.Hands.SetFearSource(FearKey, 0f);
            if (ctx.Actors != null && _figure != null)
            {
                ctx.Actors.SetAnimationSpeed(EncounterActorId.Karakoncolos, 1f);
                ctx.Actors.Hide(EncounterActorId.Karakoncolos);
            }
        }
        _figure = null;
    }

    private void CacheFurniture()
    {
        _cachedFurniture = true;
        _furniture.Clear();
        for (int i = 0; i < FurnitureNames.Length; i++)
        {
            GameObject go = GameObject.Find(FurnitureNames[i]);
            if (go == null) continue;
            Bounds bounds = new Bounds(go.transform.position, new Vector3(0.9f, 0.6f, 0.9f));
            Collider col = go.GetComponentInChildren<Collider>();
            if (col != null)
            {
                bounds = col.bounds;
            }
            else
            {
                Renderer rend = go.GetComponentInChildren<Renderer>();
                if (rend != null) bounds = rend.bounds;
            }
            _furniture.Add(new FurnitureSpot
            {
                Transform = go.transform,
                Center = bounds.center,
                Extents = bounds.extents
            });
        }
    }

    // Distance from the box centre to its side along a flat unit direction.
    private static float EdgeDistance(Vector3 dir, Vector3 extents)
    {
        float tx = Mathf.Abs(dir.x) > 0.001f ? extents.x / Mathf.Abs(dir.x) : float.MaxValue;
        float tz = Mathf.Abs(dir.z) > 0.001f ? extents.z / Mathf.Abs(dir.z) : float.MaxValue;
        return Mathf.Min(tx, tz);
    }

    private bool TryFindNearbyFurniture(EncounterContext ctx, out FurnitureSpot best, out Vector3 towardPlayer, out float floorY)
    {
        best = default;
        towardPlayer = Vector3.forward;
        floorY = HouseMap.FloorY(ctx.Room);

        bool found = false;
        float bestSqr = 3.8f * 3.8f;
        Vector3 playerPos = ctx.Player.position;

        for (int i = 0; i < _furniture.Count; i++)
        {
            FurnitureSpot spot = _furniture[i];
            if (spot.Transform == null || !spot.Transform.gameObject.activeInHierarchy) continue;
            if (Mathf.Abs(spot.Center.y - playerPos.y) > 1.35f) continue;

            Vector3 delta = playerPos - spot.Center;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr < 0.35f || sqr > bestSqr) continue;

            Vector3 dir = delta.normalized;
            float edgeDist = EdgeDistance(dir, spot.Extents);
            Vector3 tucked = new Vector3(spot.Center.x, floorY, spot.Center.z) + dir * Mathf.Max(0f, edgeDist - 0.42f);
            if (ctx.CanSee(tucked + Vector3.up * 0.16f)) continue;

            bestSqr = sqr;
            best = spot;
            towardPlayer = dir;
            found = true;
        }

        return found;
    }
}
