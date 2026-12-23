using System.Collections;
using UnityEngine;

/// <summary>
/// In the bedroom or grandfather's room, a body-shaped mound lies under the blanket
/// and slowly breathes. Built at runtime as a soft sculpted mesh sharing the bed
/// blanket's own material. When the player approaches within 1.5 m it slowly goes flat.
/// Nothing else happens.
/// </summary>
public class BedShape : Encounter
{
    private const float FlattenDistance = 1.5f;
    private const float MaxRunSeconds = 24f;

    private struct BedTarget
    {
        public HouseRoom Room;
        public Vector3 CenterWorld;
        public Vector3 SizeWorld;
        public Material Material;
    }

    private bool _bedsCached;
    private bool _hasBedroomBed;
    private bool _hasGrandfatherBed;
    private BedTarget _bedroomBed;
    private BedTarget _grandfatherBed;

    private GameObject _moundGo;
    private Mesh _moundMesh;
    private Material _fallbackMat;
    private HouseRoom _plannedRoom = HouseRoom.None;

    public override EncounterTrigger Triggers =>
        EncounterTrigger.RoomEntered | EncounterTrigger.RoomRevisited
        | EncounterTrigger.DoorOpened | EncounterTrigger.Timer;

    public override EncounterWeight Weight => EncounterWeight.Doubt;

    // Reset() populates serialized defaults when EncounterBuilder adds the component in Edit Mode,
    // without Awake() overwriting later Inspector tuning.
    private void Reset() => Configure(minAct: 1, maxAct: 4, maxRuns: 3, cooldown: 160f, chance: 1.0f);

    public override bool CanRun(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) return false;
        EnsureBedsCached();

        if (!TryPickTargetRoom(ctx, out _plannedRoom)) return false;
        return true;
    }

    public override IEnumerator Run(EncounterContext ctx)
    {
        if (ctx == null || ctx.Player == null) yield break;
        EnsureBedsCached();

        HouseRoom room = _plannedRoom;
        _plannedRoom = HouseRoom.None;
        if (room == HouseRoom.None && !TryPickTargetRoom(ctx, out room)) yield break;

        if (!TryGetBed(room, out BedTarget bed)) yield break;

        // Place the mound only while the player cannot see the bed.
        if (IsBedVisible(ctx, bed)) yield break;

        float deadline = Time.time + MaxRunSeconds;
        SpawnMound(bed);
        if (_moundGo == null) yield break;

        float breathRate = Random.Range(0.21f, 0.27f); // slow sleeping cadence (~4 s/breath)
        float phase = Random.Range(0f, Mathf.PI * 2f);
        float baseHeight = Random.Range(0.23f, 0.28f);
        float breathAmp = Random.Range(0.028f, 0.042f);
        bool seen = false;
        bool flattening = false;
        float flattenStartHeight = baseHeight;
        float flattenElapsed = 0f;
        float flattenDuration = Random.Range(2.3f, 3.2f);
        float closeHold = Random.Range(0.15f, 0.4f);

        while (Time.time < deadline)
        {
            bool visible = IsBedVisible(ctx, bed);
            if (visible) seen = true;

            float dist = FlatDistance(ctx.Player.position, bed.CenterWorld);

            if (!flattening)
            {
                phase += Time.deltaTime * breathRate * Mathf.PI * 2f;
                float inhale = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 1.6f);
                float h = baseHeight + breathAmp * inhale;
                SetMoundHeight(h);

                if (dist <= FlattenDistance)
                {
                    closeHold -= Time.deltaTime;
                    if (closeHold <= 0f)
                    {
                        flattening = true;
                        flattenStartHeight = h;
                        flattenElapsed = 0f;
                    }
                }
                else if (Time.time >= deadline - flattenDuration - 0.5f)
                {
                    // Ensure the mound always finishes flattening before the 25 s cap.
                    if (!visible) break;
                    flattening = true;
                    flattenStartHeight = h;
                    flattenElapsed = 0f;
                }
                else if (seen && !visible && ctx.Room != room && ctx.Room != HouseRoom.Corridor)
                {
                    // Player left after seeing it; end cleanly while out of view.
                    break;
                }
            }
            else
            {
                flattenElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(flattenElapsed / flattenDuration);
                float ease = 1f - Mathf.SmoothStep(0f, 1f, u);
                SetMoundHeight(Mathf.Max(0.004f, flattenStartHeight * ease));
                if (u >= 1f)
                {
                    yield return WaitSimple(0.35f, deadline);
                    break;
                }
            }

            yield return null;
        }
    }

    public override void Cleanup(EncounterContext ctx)
    {
        DestroyMound();
        _plannedRoom = HouseRoom.None;
    }

    private void OnDestroy()
    {
        DestroyMound();
        if (_fallbackMat != null)
        {
            Destroy(_fallbackMat);
            _fallbackMat = null;
        }
    }

    private void SpawnMound(BedTarget bed)
    {
        DestroyMound();

        float sideCurve = Random.Range(-0.07f, 0.07f);
        float width = Mathf.Clamp(bed.SizeWorld.x * 0.88f, 0.7f, 1.35f);
        float length = Mathf.Clamp(bed.SizeWorld.z * 0.96f, 1.1f, 2.2f);
        _moundMesh = BuildBodyMoundMesh(width, length, sideCurve);

        _moundGo = new GameObject("BedShapeMound");
        _moundGo.transform.position = bed.CenterWorld;
        _moundGo.transform.rotation = Quaternion.identity;
        _moundGo.transform.localScale = new Vector3(1f, 0.25f, 1f);

        MeshFilter mf = _moundGo.AddComponent<MeshFilter>();
        mf.sharedMesh = _moundMesh;

        MeshRenderer mr = _moundGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = bed.Material != null ? bed.Material : GetFallbackMaterial();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }

    private void SetMoundHeight(float heightMeters)
    {
        if (_moundGo != null)
            _moundGo.transform.localScale = new Vector3(1f, Mathf.Max(0.004f, heightMeters), 1f);
    }

    private void DestroyMound()
    {
        if (_moundGo != null)
        {
            Destroy(_moundGo);
            _moundGo = null;
        }
        if (_moundMesh != null)
        {
            Destroy(_moundMesh);
            _moundMesh = null;
        }
    }

    private Material GetFallbackMaterial()
    {
        if (_fallbackMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh != null)
            {
                _fallbackMat = new Material(sh) { name = "BedShapeFallback (runtime)" };
                _fallbackMat.SetColor("_BaseColor", new Color(0.16f, 0.2f, 0.3f, 1f));
                _fallbackMat.SetFloat("_Smoothness", 0.05f);
            }
        }
        return _fallbackMat;
    }

    // Builds a normalized-height (0..1) soft draped body silhouette under a blanket, zeroed along all 4 edges.
    private static Mesh BuildBodyMoundMesh(float width, float length, float sideCurve)
    {
        const int segX = 14;
        const int segZ = 24;
        int vxCount = segX + 1;
        int vzCount = segZ + 1;

        Vector3[] verts = new Vector3[vxCount * vzCount];
        Vector2[] uvs = new Vector2[vxCount * vzCount];
        int[] tris = new int[segX * segZ * 6];

        for (int iz = 0; iz <= segZ; iz++)
        {
            float v = iz / (float)segZ; // 0 = feet (-Z), 1 = shoulders/head (+Z toward pillow)
            float z = (v - 0.5f) * length;

            // Longitudinal body profile: knees/legs -> hips -> slight waist -> chest/shoulders -> head dome.
            float feet = Gauss(v, 0.14f, 0.09f) * 0.42f;
            float hips = Gauss(v, 0.38f, 0.13f) * 0.78f;
            float chest = Gauss(v, 0.64f, 0.14f) * 1.0f;
            float head = Gauss(v, 0.85f, 0.07f) * 0.68f;
            float profile = Mathf.Clamp01(Mathf.Max(Mathf.Max(feet, hips), Mathf.Max(chest, head)));

            // Narrow slightly at legs and head, fuller across chest and hips.
            float halfWidthNorm = Mathf.Lerp(0.24f, 0.42f, Mathf.Clamp01(hips * 0.6f + chest * 0.8f));
            float centerShift = sideCurve * Mathf.Sin(v * Mathf.PI);

            float edgeZ = SmoothEdge(v, 0.08f) * SmoothEdge(1f - v, 0.08f);

            for (int ix = 0; ix <= segX; ix++)
            {
                float u = ix / (float)segX;
                float x = (u - 0.5f) * width;
                float dx = (u - 0.5f - centerShift) / Mathf.Max(0.12f, halfWidthNorm);
                float across = Mathf.Exp(-dx * dx * 1.45f);
                float edgeX = SmoothEdge(u, 0.10f) * SmoothEdge(1f - u, 0.10f);

                float y = profile * across * edgeX * edgeZ;
                int idx = iz * vxCount + ix;
                verts[idx] = new Vector3(x, y, z);
                uvs[idx] = new Vector2(u, v);
            }
        }

        int t = 0;
        for (int iz = 0; iz < segZ; iz++)
        {
            for (int ix = 0; ix < segX; ix++)
            {
                int a = iz * vxCount + ix;
                int b = a + vxCount;
                int c = b + 1;
                int d = a + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = a; tris[t++] = c; tris[t++] = d;
            }
        }

        Mesh mesh = new Mesh { name = "BedShapeMoundMesh" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static float Gauss(float x, float center, float sigma)
    {
        float d = (x - center) / sigma;
        return Mathf.Exp(-0.5f * d * d);
    }

    private static float SmoothEdge(float dist, float margin)
    {
        float k = Mathf.Clamp01(dist / margin);
        return k * k * (3f - 2f * k);
    }

    private void EnsureBedsCached()
    {
        if (_bedsCached) return;
        _bedsCached = true;

        _hasBedroomBed = TryBuildBedTarget(
            HouseRoom.Bedroom, "Blanket", "Bed_Bedroom",
            new Vector3(1.15f, 0.49f, 9.35f), new Vector3(0.90f, 0.06f, 1.15f),
            out _bedroomBed);

        _hasGrandfatherBed = TryBuildBedTarget(
            HouseRoom.Grandfather, "GF_Blanket", "Bed_Grandfather",
            new Vector3(11.35f, 0.56f, 9.25f), new Vector3(0.90f, 0.06f, 1.15f),
            out _grandfatherBed);
    }

    private static bool TryBuildBedTarget(
        HouseRoom room, string blanketName, string bedName,
        Vector3 fallbackPlanCenter, Vector3 fallbackPlanSize, out BedTarget target)
    {
        GameObject blanket = GameObject.Find(blanketName);
        GameObject bed = GameObject.Find(bedName);
        Renderer blanketRend = blanket != null ? blanket.GetComponentInChildren<Renderer>(true) : null;
        Renderer bedRend = bed != null ? bed.GetComponentInChildren<Renderer>(true) : null;
        Renderer source = blanketRend != null ? blanketRend : bedRend;

        if (source != null)
        {
            Bounds b = source.bounds;
            target = new BedTarget
            {
                Room = room,
                CenterWorld = new Vector3(b.center.x, b.max.y - 0.008f, b.center.z),
                SizeWorld = b.size,
                Material = blanketRend != null ? blanketRend.sharedMaterial : bedRend.sharedMaterial
            };
            return true;
        }

        // Fallback to plan coordinates if scene objects were renamed.
        Vector3 minW = HouseMap.ToWorld(fallbackPlanCenter - fallbackPlanSize * 0.5f);
        Vector3 maxW = HouseMap.ToWorld(fallbackPlanCenter + fallbackPlanSize * 0.5f);
        target = new BedTarget
        {
            Room = room,
            CenterWorld = new Vector3((minW.x + maxW.x) * 0.5f, maxW.y, (minW.z + maxW.z) * 0.5f),
            SizeWorld = maxW - minW,
            Material = null
        };
        return true;
    }

    private bool TryGetBed(HouseRoom room, out BedTarget target)
    {
        if (room == HouseRoom.Bedroom && _hasBedroomBed) { target = _bedroomBed; return true; }
        if (room == HouseRoom.Grandfather && _hasGrandfatherBed) { target = _grandfatherBed; return true; }
        target = default;
        return false;
    }

    private bool TryPickTargetRoom(EncounterContext ctx, out HouseRoom chosen)
    {
        chosen = HouseRoom.None;

        if (ctx.Room == HouseRoom.Bedroom || ctx.Room == HouseRoom.Grandfather)
        {
            if (TryGetBed(ctx.Room, out BedTarget b)
                && FlatDistance(ctx.Player.position, b.CenterWorld) > FlattenDistance + 0.35f
                && !IsBedVisible(ctx, b))
            {
                chosen = ctx.Room;
                return true;
            }
            return false;
        }

        // Also allow priming right before entry when opening the bedroom or grandfather door from the corridor.
        if (ctx.Room == HouseRoom.Corridor)
        {
            bool bedFirst = Random.value < 0.5f;
            HouseRoom r1 = bedFirst ? HouseRoom.Bedroom : HouseRoom.Grandfather;
            HouseRoom r2 = bedFirst ? HouseRoom.Grandfather : HouseRoom.Bedroom;

            if (CanPrimeFromCorridor(ctx, r1)) { chosen = r1; return true; }
            if (CanPrimeFromCorridor(ctx, r2)) { chosen = r2; return true; }
        }

        return false;
    }

    private bool CanPrimeFromCorridor(EncounterContext ctx, HouseRoom room)
    {
        if (!TryGetBed(room, out BedTarget bed)) return false;
        Vector3 doorWorld = HouseMap.DoorPoint(room);
        if (FlatDistance(ctx.Player.position, doorWorld) > 4.2f) return false;
        Door d = ctx.NearestDoor(doorWorld, 1.25f);
        if (d != null && d.IsLocked) return false;
        return !IsBedVisible(ctx, bed);
    }

    private static bool IsBedVisible(EncounterContext ctx, BedTarget bed) =>
        ctx.CanSee(bed.CenterWorld + Vector3.up * 0.25f) || ctx.CanSee(bed.CenterWorld);

    private static IEnumerator WaitSimple(float duration, float deadline)
    {
        float end = Mathf.Min(Time.time + duration, deadline);
        while (Time.time < end) yield return null;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
