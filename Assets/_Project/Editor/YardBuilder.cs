using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using YardMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// Dresses the present-day yard: snow with drifts, the house from outside, well, woodpile, graves, fence, firs,
/// the child's footprints, and far off the village and the mountains across the valley.
/// Runs after the house is scaled and works in world metres. The old blockout objects keep their names, colliders
/// and components; only their renderers are switched off and better meshes are put in the same place under
/// "YardDressing". Repeatable: every run first brings the old look back, then measures and builds again.
/// Nothing built here has a collider.
/// </summary>
public static class YardBuilder
{
    private const string RootName = "YardDressing";
    private const string PickupLook = "Yard_LogLook";
    private const string GeneratedDir = "Assets/_Project/Models/Generated";
    private const float WindowHalf = 0.47f, WindowSill = 0.98f, WindowHead = 2.02f;   // plan metres, as WindowBuilder cuts them

    // Metres of one snow picture, and of the soft patches laid over it (no whole fraction, so the two never line up).
    private const float SnowTile = 5.5f, SnowDetailTile = 8.3f;

    // The quad of one bare child's print; the foot in the picture is 0.62 of its length.
    private const float ChildPrintWidth = 0.135f, ChildPrintLength = 0.27f, ChildStride = 0.36f;
    private const string ChildTrailFlag = "read_well_key";

    private static readonly string[] Slabs = { "Snow_W", "Snow_E", "Snow_S", "Snow_N", "Snow_Front" };
    private static readonly string[] Stones =
        { "Grave_Husrev_Mound", "Grave_Husrev_Headstone", "Grave_Husrev_Footstone", "Grave_Post", "Grave_Yusuf_Empty" };

    // What was measured in the scene. Rects lie on the ground: x is world x, y is world z.
    private sealed class Site
    {
        public Rect House, Annex, Walk;
        public Vector3 FrontDoor, YardDoor, Graves;
        public float FrontHalf = 0.65f, YardHalf = 0.65f;
        public Bounds Well, Pile;
        public bool HasWell, HasPile;
        public Vector2 Digger;
        public readonly List<Vector2[]> Paths = new List<Vector2[]>();
        public readonly List<Vector3> Prints = new List<Vector3>();
        public readonly List<Vector3> Clear = new List<Vector3>();   // x, z, radius: no snow banked against the wall here

        public Vector2 EmptyGrave;
        public bool HasEmptyGrave, HasMound;
        public Vector3 MoundCentre, Spade;   // both on the ground
        public Quaternion MoundTurn = Quaternion.identity;
        public Vector2 MoundHalf;            // half width and half length of the heap
        public float MoundHeight;
        public readonly List<Footstep> Child = new List<Footstep>();
    }

    private struct Footstep
    {
        public Vector2 At, Facing;
        public bool Right;
    }

    // Single stones: the wall picture carries its own joints, which on one stone read as cracks round smaller stones.
    private static Material Rock(string name, Color tint)
    {
        const string rock = "Assets/ThirdParty/AmbientCG/Rock035/Rock035_2K-JPG_";
        Material m = FinaleBuilder.Textured(name, "stone_wall", tint, 0.12f);
        SetMaps(m, rock + "Color.jpg", rock + "NormalGL.jpg", 1.1f);
        return m;
    }

    // The cellar floor's trodden earth, darker for being dug from under the frost.
    private static Material DugEarth()
    {
        Material m = FinaleBuilder.Textured("Yard_Earth", "bark_brown_02", new Color(0.62f, 0.54f, 0.47f), 0.03f);
        SetMaps(m, "Assets/_Project/Textures/Cellar_Earth_diff.png", "Assets/_Project/Textures/Cellar_Earth_nor.png", 1.4f);
        return m;
    }

    private static void SetMaps(Material m, string colour, string normal, float bump)
    {
        Texture2D picture = AssetDatabase.LoadAssetAtPath<Texture2D>(colour);
        if (picture == null) return;   // keeps the fallback it was made with
        m.SetTexture("_BaseMap", picture);
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
        m.SetFloat("_BumpScale", bump);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }

    private sealed class Palette
    {
        public readonly Material Snow = SnowMaterial();
        public readonly Material Trodden = Shade();
        public readonly Material Earth = DugEarth();
        public readonly Material FieldStone = Rock("Yard_FieldStone", new Color(0.62f, 0.62f, 0.67f));
        public readonly Material GraveStone = FinaleBuilder.Textured("Yard_GraveStone", "plaster_grey_04", new Color(0.42f, 0.44f, 0.48f), 0.1f);
        public readonly Material Timber = FinaleBuilder.Textured("Yard_Timber", "dark_wood", new Color(0.52f, 0.42f, 0.34f), 0.14f);
        public readonly Material Weathered = FinaleBuilder.Textured("Yard_FenceWood", "weathered_planks", new Color(0.46f, 0.41f, 0.36f), 0.08f);
        public readonly Material Bark = FinaleBuilder.Textured("Yard_Bark", "bark_brown_02", new Color(0.42f, 0.36f, 0.32f), 0.04f);
        public readonly Material CutWood = FinaleBuilder.Plain("Yard_CutWood", new Color(0.46f, 0.33f, 0.2f), 0.08f);
        public readonly Material Rope = FinaleBuilder.Plain("Yard_Rope", new Color(0.32f, 0.26f, 0.17f), 0.04f);
        public readonly Material Mortar = FinaleBuilder.Plain("Yard_Mortar", new Color(0.05f, 0.05f, 0.055f), 0.02f);
        public readonly Material Iron = FinaleBuilder.IronMaterial();

        // Darkens what lies under it by the vertex colour's alpha; needs no light of its own.
        private static Material Shade()
        {
            Material m = FinaleBuilder.Asset("Yard_SnowShade", "Sprites/Default");
            m.SetColor("_Color", Color.white);
            m.renderQueue = 2800;
            return m;
        }
    }

    [MenuItem("Zemheri/Build/Yard")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        GameObject exteriorObject = GameObject.Find("Exterior");
        if (exteriorObject == null || GameObject.Find("HouseRoot") == null)
        {
            Debug.LogWarning("[Zemheri] Yard: build the house first, the yard only dresses what stands there.");
            return;
        }

        Transform exterior = exteriorObject.transform;
        GameObject graveObject = GameObject.Find("Exterior_Graveyard");
        Transform graves = graveObject != null ? graveObject.transform : null;
        HouseBlockoutBuilder.DestroyIfExists(RootName);
        Restore(exterior, graves);
        Physics.SyncTransforms();
        EnsureFolders();

        Site site = Measure(exterior, graves);
        if (site == null) return;

        Transform root = new GameObject(RootName).transform;
        var palette = new Palette();
        BuildGround(root, exterior, site, palette);
        BuildHouse(Child(root, "Yard_House"), site, palette);
        BuildEaves(Child(root, "Yard_Eaves"), palette);
        BuildPorch(Child(root, "Yard_Porch"), exterior, site, palette);
        BuildWell(Child(root, "Yard_Well"), exterior, site, palette);
        BuildWoodpile(Child(root, "Yard_Woodpile"), exterior, site, palette);
        DressPickups(exterior, palette);
        BuildGraves(Child(root, "Yard_Graves"), graves, site, palette);
        BuildFence(Child(root, "Yard_Fence"), site, palette);
        BuildGate(Child(root, "Yard_Gate"), site, palette);
        BuildProps(Child(root, "Yard_Props"), site, palette);
        BuildForest(Child(root, "Yard_Trees"), site);
        BuildRidges(Child(root, "Yard_Ridges"), site);
        BuildBackdrop(Child(root, "Yard_Backdrop"), site);
        BuildVillage(Child(root, "Yard_Village"), exterior, site);
        BuildChildTrail(root, site);

        long triangles = 0;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true)) triangles += FinaleBuilder.Triangles(f.sharedMesh);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Yard dressed: " + triangles + " triangles.");
    }

    // ------------------------------------------------------------------ old objects

    private static IEnumerable<string> HiddenInExterior()
    {
        foreach (string slab in Slabs) yield return slab;
        yield return "Well_Base";
        yield return "Well_PostL";
        yield return "Well_PostR";
        yield return "Well_Roof";
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 4; j++) yield return "Log_" + i + "_" + j;
        for (int i = 0; i < 6; i++) yield return "VillageWindow" + i;
    }

    private static void Restore(Transform exterior, Transform graves)
    {
        foreach (string name in HiddenInExterior()) SetVisible(exterior.Find(name), true);
        if (graves != null)
            foreach (string name in Stones) SetVisible(graves.Find(name), true);
        foreach (Transform child in exterior)
        {
            if (child.name.StartsWith("Spruce")) child.gameObject.SetActive(true);
            if (!child.name.StartsWith("Pickup_YardWood_")) continue;
            Transform look = child.Find(PickupLook);
            if (look != null) Object.DestroyImmediate(look.gameObject);
            SetVisible(child, true);
        }
    }

    private static void SetVisible(Transform t, bool visible)
    {
        if (t != null && t.TryGetComponent(out MeshRenderer renderer)) renderer.enabled = visible;
    }

    private static Transform Old(Transform parent, string name)
    {
        Transform t = parent != null ? parent.Find(name) : null;
        if (t == null) Debug.LogWarning("[Zemheri] Yard: " + name + " is missing, skipped.");
        return t;
    }

    // The room an old box takes, from its collider (renderers may already be off).
    private static Bounds Solid(Transform t)
    {
        BoxCollider box = t.GetComponent<BoxCollider>();
        if (box == null) return FinaleBuilder.BoundsOf(t.gameObject);
        return new Bounds(t.TransformPoint(box.center), Vector3.Scale(box.size, t.lossyScale));
    }

    // ------------------------------------------------------------------ measuring

    private static Site Measure(Transform exterior, Transform graves)
    {
        var site = new Site();
        GameObject blockout = GameObject.Find("Blockout"), annex = GameObject.Find("Annex");
        if (blockout == null || !Footprint(blockout.transform, out site.House))
        {
            Debug.LogWarning("[Zemheri] Yard: no house walls under Blockout, nothing built.");
            return null;
        }
        if (annex == null || !Footprint(annex.transform, out site.Annex))
        {
            Debug.LogWarning("[Zemheri] Yard: no barn walls under Annex, nothing built.");
            return null;
        }

        Transform west = Old(exterior, "Fence_W"), east = Old(exterior, "Fence_E"), south = Old(exterior, "Fence_S"), north = Old(exterior, "Fence_N");
        if (west == null || east == null || south == null || north == null) return null;
        site.Walk = Rect.MinMaxRect(Solid(west).center.x, Solid(south).center.z, Solid(east).center.x, Solid(north).center.z);

        site.FrontDoor = DoorAt("Door_Front", new Vector3(3f, 0f, 0f), ref site.FrontHalf);
        site.YardDoor = DoorAt("Door_Yard", new Vector3(0f, 0f, 6f), ref site.YardHalf);
        site.Graves = graves != null ? graves.position : HouseMap.ToWorld(new Vector3(-7.8f, 0f, 4.2f));

        Transform well = exterior.Find("Well_Base");
        site.HasWell = well != null;
        site.Well = well != null ? Solid(well) : new Bounds(HouseMap.ToWorld(new Vector3(-3.5f, 0.4f, 1.5f)), new Vector3(1.5f, 1f, 1.5f));

        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 4; j++)
            {
                Transform log = exterior.Find("Log_" + i + "_" + j);
                if (log == null) continue;
                if (!site.HasPile) { site.Pile = Solid(log); site.HasPile = true; }
                else site.Pile.Encapsulate(Solid(log));
            }
        if (!site.HasPile) site.Pile = new Bounds(HouseMap.ToWorld(new Vector3(-1.2f, 0.42f, 8.7f)), new Vector3(0.63f, 1.05f, 1.68f));

        GameObject digger = GameObject.Find("WindowGraveDigger");
        Vector3 pit = digger != null ? digger.transform.position + new Vector3(0.75f, 0f, 0f) : new Vector3(5.35f, 0f, -15f);
        site.Digger = new Vector2(pit.x, pit.z);

        foreach (Transform child in exterior)
            if (child.name.StartsWith("Trail_"))
                foreach (Transform print in child) site.Prints.Add(print.position);

        MeasureGraves(site, graves);
        TracePaths(site);
        KeepClear(site, graves);
        TraceChild(site);
        return site;
    }

    // The empty grave where the child's way begins, the fresh mound and the spade's mark beside it.
    private static void MeasureGraves(Site s, Transform graves)
    {
        if (graves == null) return;
        Transform empty = graves.Find("Grave_Yusuf_Empty");
        if (empty != null) { s.EmptyGrave = new Vector2(empty.position.x, empty.position.z); s.HasEmptyGrave = true; }

        Transform mound = graves.Find("Grave_Husrev_Mound");
        if (mound == null || !mound.TryGetComponent(out BoxCollider box)) return;
        Vector3 size = Vector3.Scale(box.size, mound.lossyScale), centre = mound.TransformPoint(box.center);
        s.HasMound = true;
        s.MoundCentre = new Vector3(centre.x, 0f, centre.z);
        s.MoundTurn = Quaternion.Euler(0f, mound.eulerAngles.y, 0f);
        s.MoundHalf = new Vector2(size.x * 0.56f, size.z * 0.53f);
        s.MoundHeight = size.y;
        s.Spade = InMound(s, s.MoundHalf.x + 0.35f, -1.25f);
        s.Prints.Add(s.Spade);   // the ground is kept flat under it
    }

    // A point on the ground given across (x) and along (z) the fresh grave.
    private static Vector3 InMound(Site s, float x, float z) => s.MoundCentre + s.MoundTurn * new Vector3(x, 0f, z);

    // From the empty grave through the gate, past the well, to the yard door's sill, where it stops.
    private static void TraceChild(Site s)
    {
        if (!s.HasEmptyGrave) return;
        Vector2 gate = GateAt(s), door = new Vector2(s.YardDoor.x, s.YardDoor.z), well = new Vector2(s.Well.center.x, s.Well.center.z);
        Vector2 sill = new Vector2(s.House.xMin - 0.17f, door.y);
        var way = new[]
        {
            s.EmptyGrave + new Vector2(0.15f, -0.35f), s.EmptyGrave + new Vector2(0.6f, -1.25f), gate + new Vector2(0f, 0.1f),
            gate + new Vector2(1.4f, -1.6f), well + new Vector2(-0.95f, 1.2f), well + new Vector2(0.1f, 1.05f), well + new Vector2(1.25f, 1.5f),
            door + new Vector2(-2.2f, -2.6f), door + new Vector2(-1.2f, -1.1f), door + new Vector2(-0.75f, -0.2f), sill,
        };

        float length = 0f;
        for (int i = 0; i + 1 < way.Length; i++) length += Vector2.Distance(way[i], way[i + 1]);

        Vector2 At(float along)
        {
            for (int i = 0; i + 1 < way.Length; i++)
            {
                float part = Vector2.Distance(way[i], way[i + 1]);
                if (along <= part) return Vector2.Lerp(way[i], way[i + 1], along / Mathf.Max(part, 0.001f));
                along -= part;
            }
            return way[way.Length - 1];
        }

        void Add(Vector2 at, Vector2 facing, bool right)
        {
            s.Child.Add(new Footstep { At = at, Facing = facing, Right = right });
            s.Prints.Add(new Vector3(at.x, 0f, at.y));
        }

        var random = new System.Random(141);
        int step = 0;
        for (float along = 0f; along < length - 0.3f; along += ChildStride, step++)
        {
            Vector2 facing = (At(along + 0.25f) - At(Mathf.Max(0f, along - 0.25f))).normalized;
            bool right = step % 2 == 0;
            Vector2 side = new Vector2(facing.y, -facing.x) * (right ? 0.065f : -0.065f);
            Add(At(along) + side + new Vector2(FinaleBuilder.Range(random, -0.012f, 0.012f), FinaleBuilder.Range(random, -0.012f, 0.012f)), facing, right);
        }

        // Both feet together on the sill, toes to the door.
        Add(sill + new Vector2(0f, 0.07f), Vector2.right, false);
        Add(sill + new Vector2(0f, -0.07f), Vector2.right, true);
    }

    // Outer faces of the walls: every "Wall_" box under the root (cellar walls are named otherwise).
    private static bool Footprint(Transform under, out Rect rect)
    {
        bool any = false;
        Bounds all = default;
        foreach (Renderer r in under.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.name.StartsWith("Wall_")) continue;
            if (!any) { all = r.bounds; any = true; }
            else all.Encapsulate(r.bounds);
        }
        rect = any ? Rect.MinMaxRect(all.min.x, all.min.z, all.max.x, all.max.z) : default;
        return any;
    }

    private static Vector3 DoorAt(string name, Vector3 planFallback, ref float half)
    {
        GameObject door = GameObject.Find(name);
        if (door == null) { Debug.LogWarning("[Zemheri] Yard: " + name + " is missing, its place is assumed."); return HouseMap.ToWorld(planFallback); }
        Bounds b = FinaleBuilder.BoundsOf(door);
        half = Mathf.Max(b.extents.x, b.extents.z);
        return new Vector3(b.center.x, 0f, b.center.z);
    }

    // Front door, yard door, well, woodpile, and through the gate to the graves.
    private static void TracePaths(Site s)
    {
        Vector2 front = new Vector2(s.FrontDoor.x, s.FrontDoor.z - 0.2f);
        Vector2 yard = new Vector2(s.YardDoor.x - 0.3f, s.YardDoor.z);
        Vector2 well = new Vector2(s.Well.center.x + 1f, s.Well.center.z + 0.9f);
        Vector2 gate = GateAt(s);
        float west = s.House.xMin;
        s.Paths.Add(new[] { front, front + new Vector2(-1.2f, -1f), new Vector2(west - 0.9f, front.y - 0.7f), new Vector2(west - 1.5f, front.y + 1.7f),
            new Vector2(west - 1.6f, yard.y - 1.7f), yard });
        s.Paths.Add(new[] { yard, yard + new Vector2(-1.3f, -2.2f), well });
        s.Paths.Add(new[] { well, new Vector2(s.Pile.min.x - 0.7f, s.Pile.center.z - 2.5f), new Vector2(s.Pile.min.x - 0.55f, s.Pile.center.z) });
        s.Paths.Add(new[] { yard, gate, new Vector2(s.Graves.x + 0.9f, s.Graves.z + 0.2f) });
    }

    private static Vector2 GateAt(Site s) => new Vector2(s.Graves.x + 2.15f, s.Graves.z + 0.55f);

    private static void KeepClear(Site s, Transform graves)
    {
        s.Clear.Add(new Vector3(s.FrontDoor.x, s.FrontDoor.z, 1.4f));
        s.Clear.Add(new Vector3(s.YardDoor.x, s.YardDoor.z, 1.4f));
        foreach (HouseMap.Window w in HouseMap.Windows)
        {
            Vector3 p = HouseMap.ToWorld(w.Glass);
            s.Clear.Add(new Vector3(p.x, p.z, WindowHalf * HouseScaler.Factor + 0.35f));
        }
        s.Clear.Add(new Vector3(s.Well.center.x, s.Well.center.z, 1.8f));
        s.Clear.Add(new Vector3(s.Pile.center.x, s.Pile.center.z, 1.8f));
        if (graves == null) return;
        foreach (Transform t in graves) s.Clear.Add(new Vector3(t.position.x, t.position.z, 1.2f));
    }

    // ------------------------------------------------------------------ ground

    private static float Outside(Rect r, float x, float z)
    {
        float dx = Mathf.Max(r.xMin - x, 0f, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0f, z - r.yMax);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float PathDistance(Site s, float x, float z)
    {
        Vector2 p = new Vector2(x, z);
        float best = float.MaxValue;
        foreach (Vector2[] path in s.Paths)
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector2 a = path[i], d = path[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 0.0001f));
                best = Mathf.Min(best, (p - a - d * t).sqrMagnitude);
            }
        return Mathf.Sqrt(best);
    }

    // Top of the snow at a world position. In the open it stays within 4 cm of the ground that is walked on; it drifts
    // up only against walls, fence and woodpile.
    private static float Height(Site s, float x, float z)
    {
        float path = PathDistance(s, x, z);
        float lie = Mathf.Clamp(0.012f + 0.03f * (Mathf.PerlinNoise(x * 0.7f + 31f, z * 0.7f + 7f) - 0.2f), 0.008f, 0.038f);
        float trodden = 0.003f + 0.007f * Mathf.Clamp01(Mathf.PerlinNoise(x * 5f + 3f, z * 5f + 11f));
        float h = Mathf.Lerp(trodden, lie, FinaleBuilder.Ease(0.35f, 0.95f, path));

        float wall = Mathf.Min(Outside(s.House, x, z), Outside(s.Annex, x, z));
        if (wall < 0.75f)
        {
            float banked = 0.28f * (1f - FinaleBuilder.Ease(0.05f, 0.75f, wall)) * Mathf.Clamp01(0.35f + Mathf.PerlinNoise(x * 0.9f, z * 0.9f));
            foreach (Vector3 spot in s.Clear)
                banked *= FinaleBuilder.Ease(spot.z, spot.z + 0.4f, Vector2.Distance(new Vector2(x, z), new Vector2(spot.x, spot.y)));
            h = Mathf.Max(h, banked);
        }

        float past = Outside(s.Walk, x, z);
        if (past > 0f)
        {
            float bank = Mathf.Lerp(0.4f, 0.9f, Mathf.PerlinNoise(x * 0.23f + 5f, z * 0.23f + 13f))
                * FinaleBuilder.Ease(0f, 1.1f, past) * (1f - FinaleBuilder.Ease(1.6f, 4.5f, past));
            float dune = 0.35f * Mathf.PerlinNoise(x * 0.11f + 2f, z * 0.11f + 9f)
                * FinaleBuilder.Ease(3f, 9f, past) * (1f - FinaleBuilder.Ease(30f, 40f, past));
            float open = 1f;
            // Kept low in front of the grave digger, so he stays in sight from the living room windows.
            if (z < s.Walk.yMin) open = Mathf.Lerp(0.1f, 1f, FinaleBuilder.Ease(0f, 2f, Mathf.Abs(x - s.Digger.x) - 5.5f));
            h += (bank + dune) * open;
        }
        h = Mathf.Max(h, Drift(s, x, z, path));
        foreach (Vector3 print in s.Prints)   // the footprint quads lie at 1.4 cm, no drift may bury them
        {
            float near = (print.x - x) * (print.x - x) + (print.z - z) * (print.z - z);
            if (near < 0.73f) h = Mathf.Min(h, Mathf.Lerp(0.006f, h, FinaleBuilder.Ease(0.55f, 0.85f, Mathf.Sqrt(near))));
        }
        return Mathf.Lerp(0.004f, h, FinaleBuilder.Ease(2.2f, 3.4f, Vector2.Distance(new Vector2(x, z), s.Digger)));
    }

    // Low, ragged wind drifts lying against the fence and round the woodpile, never on a trodden path.
    private static float Drift(Site s, float x, float z, float path)
    {
        Rect w = s.Walk;
        float fence = w.Contains(new Vector2(x, z))
            ? Mathf.Min(x - w.xMin, w.xMax - x, Mathf.Min(z - w.yMin, w.yMax - z))
            : Outside(w, x, z);
        float drift = 0f;
        if (fence < 0.9f)
            drift = 0.22f * (1f - FinaleBuilder.Ease(0.05f, 0.9f, fence))
                * Mathf.Clamp01(Mathf.PerlinNoise(x * 0.6f + 19f, z * 0.6f + 3f) * 1.8f - 0.2f);
        if (z < w.yMin + 1f) drift *= Mathf.Lerp(0.1f, 1f, FinaleBuilder.Ease(0f, 2f, Mathf.Abs(x - s.Digger.x) - 5.5f));

        if (s.HasPile)
        {
            float pile = Outside(Rect.MinMaxRect(s.Pile.min.x, s.Pile.min.z, s.Pile.max.x, s.Pile.max.z), x, z);
            if (pile < 0.6f)
                drift = Mathf.Max(drift, 0.22f * (1f - FinaleBuilder.Ease(0f, 0.6f, pile))
                    * (0.45f + 0.55f * Mathf.PerlinNoise(x * 1.9f + 7f, z * 1.9f + 29f)));
        }
        return drift * FinaleBuilder.Ease(0.5f, 1.3f, path);
    }

    // How far the snow is heaped up round the fresh grave, so that no edge of the earth can show a gap.
    private static float Collar(Site s, float x, float z)
    {
        if (!s.HasMound) return 0f;
        Vector3 local = Quaternion.Inverse(s.MoundTurn) * (new Vector3(x, 0f, z) - s.MoundCentre);
        float rho = Mathf.Pow(Mathf.Pow(Mathf.Abs(local.x) / s.MoundHalf.x, 2.667f) + Mathf.Pow(Mathf.Abs(local.z) / s.MoundHalf.y, 2.667f), 0.375f);
        float off = (rho - 1.02f) / 0.24f;
        return (0.1f + 0.06f * Mathf.PerlinNoise(x * 3f + 5f, z * 3f + 9f)) * Mathf.Exp(-off * off);
    }

    // The ground's picture is bent and turned, so its ruts never line up into a grid.
    private static Vector2 SnowUv(float x, float z)
    {
        float bentX = x + (Mathf.PerlinNoise(x * 0.13f + 40f, z * 0.13f + 17f) - 0.5f) * 2.8f;
        float bentZ = z + (Mathf.PerlinNoise(x * 0.13f + 71f, z * 0.13f + 53f) - 0.5f) * 2.8f;
        const float cos = 0.857f, sin = 0.515f;   // turned 31 degrees against the walls
        return new Vector2(bentX * cos - bentZ * sin, bentX * sin + bentZ * cos) / SnowTile;
    }

    // Fresh snow with a second layer of soft wind-packed patches at a period of its own.
    private static Material SnowMaterial()
    {
        Material m = FinaleBuilder.Textured("Yard_Snow", "snow_02", new Color(0.66f, 0.70f, 0.78f), 0.1f);
        m.SetTexture("_DetailAlbedoMap", SnowDetailTexture());
        m.SetTextureScale("_DetailAlbedoMap", Vector2.one * (SnowTile / SnowDetailTile));
        m.SetTextureOffset("_DetailAlbedoMap", new Vector2(0.37f, 0.61f));
        m.SetFloat("_DetailAlbedoMapScale", 1f);
        m.EnableKeyword("_DETAIL_MULX2");
        m.SetFloat("_BumpScale", 0.7f);   // the boot ruts of the picture, softened
        EditorUtility.SetDirty(m);
        return m;
    }

    // Grey that repeats without a seam; linear, so that 0.5 leaves the snow as it is.
    private static Texture2D SnowDetailTexture()
    {
        Texture2D painted = FinaleBuilder.Paint("Yard_SnowDetail", 256, 256, (u, v) =>
        {
            float n = Seamless(u, v, 3f, 31f) * 0.6f + Seamless(u, v, 9f, 57f) * 0.3f + Seamless(u, v, 27f, 83f) * 0.1f;
            float grey = 0.5f + (n - 0.5f) * 0.4f;
            return new Color(grey, grey, grey, 1f);
        });
        string file = AssetDatabase.GetAssetPath(painted);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(file);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
    }

    private static float Seamless(float u, float v, float cells, float seed)
    {
        float Noise(float a, float b) => Mathf.PerlinNoise(a * cells + seed, b * cells + seed);
        return Mathf.Lerp(Mathf.Lerp(Noise(u, v), Noise(u - 1f, v), u), Mathf.Lerp(Noise(u, v - 1f), Noise(u - 1f, v - 1f), u), v);
    }

    // Grid lines: fine over the yard, coarse far away, with the building edges exactly on a line so the cut is clean.
    private static List<float> Lines(float fineFrom, float fineTo, float centre, params float[] edges)
    {
        var lines = new List<float>();
        void Run(float a, float b, float step)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
            for (int i = 0; i < n; i++) lines.Add(Mathf.Lerp(a, b, i / (float)n));
        }
        Run(centre - 90f, centre - 45f, 9f);
        Run(centre - 45f, fineFrom, 1.6f);
        Run(fineFrom, fineTo, 0.35f);
        Run(fineTo, centre + 45f, 1.6f);
        Run(centre + 45f, centre + 90f, 9f);
        lines.Add(centre + 90f);
        foreach (float edge in edges)
        {
            lines.RemoveAll(v => Mathf.Abs(v - edge) < 0.08f);
            lines.Add(edge);
        }
        lines.Sort();
        return lines;
    }

    private static void BuildGround(Transform root, Transform exterior, Site s, Palette m)
    {
        Rect fine = Rect.MinMaxRect(s.Walk.xMin - 4.5f, s.Walk.yMin - 4.5f, s.Walk.xMax + 4.5f, s.Walk.yMax + 4.5f);
        List<float> xs = Lines(fine.xMin, fine.xMax, s.Walk.center.x, s.House.xMin, s.House.xMax, s.Annex.xMin, s.Annex.xMax);
        List<float> zs = Lines(fine.yMin, fine.yMax, s.Walk.center.y, s.House.yMin, s.House.yMax, s.Annex.yMin, s.Annex.yMax);

        const int far = 9;   // chunks 0-8 are a three by three of the yard, the last one is everything beyond
        var meshes = new YardMesh[far + 1];
        var shared = new Dictionary<int, int>[far + 1];
        for (int c = 0; c <= far; c++) { meshes[c] = new YardMesh(); shared[c] = new Dictionary<int, int>(); }

        int Corner(int chunk, int i, int j)
        {
            int key = j * xs.Count + i;
            if (shared[chunk].TryGetValue(key, out int index)) return index;
            float x = xs[i], z = zs[j];
            const float e = 0.12f;
            Vector3 normal = new Vector3(Height(s, x - e, z) - Height(s, x + e, z), 2f * e, Height(s, x, z - e) - Height(s, x, z + e)).normalized;
            index = meshes[chunk].Add(new Vector3(x, Height(s, x, z), z), SnowUv(x, z), normal);
            shared[chunk].Add(key, index);
            return index;
        }

        // The trodden paths are a soft shadow over the same snow, so they need no hard edge between two materials.
        var trodden = new YardMesh();
        var treads = new Dictionary<int, int>();
        var shades = new List<Color>();
        int Shadow(int i, int j)
        {
            int key = j * xs.Count + i;
            if (treads.TryGetValue(key, out int index)) return index;
            float x = xs[i], z = zs[j];
            index = trodden.Add(new Vector3(x, Height(s, x, z) + 0.002f, z), new Vector2(x, z), Vector3.up);
            float ragged = PathDistance(s, x, z) + 0.45f * (Mathf.PerlinNoise(x * 1.7f + 4f, z * 1.7f + 8f) - 0.5f);
            float deep = 0.52f + 0.26f * Mathf.PerlinNoise(x * 2.6f + 17f, z * 2.6f + 2f);
            shades.Add(new Color(0.004f, 0.007f, 0.016f, deep * (1f - FinaleBuilder.Ease(0.28f, 1.0f, ragged))));
            treads.Add(key, index);
            return index;
        }
        void Tread(int i, int j)
        {
            int a = Shadow(i, j), b = Shadow(i + 1, j), c = Shadow(i, j + 1), d = Shadow(i + 1, j + 1);
            trodden.Triangle(0, a, c, b);
            trodden.Triangle(0, b, c, d);
        }

        for (int j = 0; j + 1 < zs.Count; j++)
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float x = (xs[i] + xs[i + 1]) * 0.5f, z = (zs[j] + zs[j + 1]) * 0.5f;
                Vector2 mid = new Vector2(x, z);
                if (s.House.Contains(mid) || s.Annex.Contains(mid)) continue;   // no snow indoors or over the cellar
                int chunk = far;
                if (fine.Contains(mid))
                    chunk = Mathf.Min(2, (int)((z - fine.yMin) / fine.height * 3f)) * 3 + Mathf.Min(2, (int)((x - fine.xMin) / fine.width * 3f));
                int a = Corner(chunk, i, j), b = Corner(chunk, i + 1, j), c = Corner(chunk, i, j + 1), d = Corner(chunk, i + 1, j + 1);
                meshes[chunk].Triangle(0, a, c, b);
                meshes[chunk].Triangle(0, b, c, d);
                if (chunk != far && PathDistance(s, x, z) < 1.3f) Tread(i, j);
            }

        Transform ground = Child(root, "Yard_Ground");
        for (int c = 0; c <= far; c++)
        {
            if (meshes[c].Count == 0) continue;
            Mesh mesh = meshes[c].Save("Yard_Ground_" + c);
            GameObject go = FinaleBuilder.Node("Yard_Ground_" + c, ground, mesh, m.Snow);
            if (c == far) Still(go);
            else Lightmapped(go, mesh);
        }

        if (trodden.Count > 0)
        {
            Mesh paths = trodden.Save("Yard_Paths");
            paths.colors = shades.ToArray();
            EditorUtility.SetDirty(paths);
            Still(FinaleBuilder.Node("Yard_Paths", ground, paths, m.Trodden));
        }

        foreach (string slab in Slabs) SetVisible(Old(exterior, slab), false);
    }

    // The porch light is baked, so the yard's snow takes part in the bake. A height field unwraps itself: seen from above.
    private static void Lightmapped(GameObject go, Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Bounds bounds = mesh.bounds;
        float span = Mathf.Max(bounds.size.x, bounds.size.z, 0.01f);
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < uv.Length; i++)
            uv[i] = new Vector2(vertices[i].x - bounds.min.x, vertices[i].z - bounds.min.z) / span * 0.98f + Vector2.one * 0.01f;
        mesh.uv2 = uv;
        EditorUtility.SetDirty(mesh);

        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.receiveGI = ReceiveGI.Lightmaps;
        renderer.scaleInLightmap = 0.4f;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
    }

    // ------------------------------------------------------------------ the house from outside

    // One outer wall face, seen from outside. Pieces are built in its frame: x along it, y up, z outward.
    private sealed class Face
    {
        public readonly string Name;
        public readonly Vector3 Start, Out;
        public readonly float Length;
        public readonly List<Vector2> Doors = new List<Vector2>();     // from, to along the face
        public readonly List<Vector2> Windows = new List<Vector2>();

        public Face(string name, Vector3 a, Vector3 b, Vector3 outward)
        {
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            Name = name;
            Out = outward;
            Start = Vector3.Dot(a, along) < Vector3.Dot(b, along) ? a : b;
            Length = Vector3.Distance(a, b);
        }

        public float At(Vector3 p) => Vector3.Dot(p - Start, Vector3.Cross(Vector3.up, Out));
        public float Off(Vector3 p) => Mathf.Abs(Vector3.Dot(p - Start, Out));
        public Matrix4x4 Frame => Matrix4x4.TRS(Start, Quaternion.LookRotation(Out, Vector3.up), Vector3.one);
    }

    private static List<Face> Faces(Site s)
    {
        Rect h = s.House, a = s.Annex;
        Vector3 P(float x, float z) => new Vector3(x, 0f, z);
        var faces = new List<Face>
        {
            new Face("South", P(h.xMin, h.yMin), P(a.xMin, h.yMin), Vector3.back),
            new Face("BarnWest", P(a.xMin, a.yMin), P(a.xMin, h.yMin), Vector3.left),
            new Face("BarnSouth", P(a.xMin, a.yMin), P(a.xMax, a.yMin), Vector3.back),
            new Face("East", P(h.xMax, a.yMin), P(h.xMax, h.yMax), Vector3.right),
            new Face("North", P(h.xMin, h.yMax), P(h.xMax, h.yMax), Vector3.forward),
            new Face("West", P(h.xMin, h.yMin), P(h.xMin, h.yMax), Vector3.left),
        };

        foreach (Face face in faces)
        {
            void AddDoor(Vector3 centre, float half)
            {
                float at = face.At(centre);
                if (face.Off(centre) < 0.3f && at > 0f && at < face.Length) face.Doors.Add(new Vector2(at - half - 0.08f, at + half + 0.08f));
            }
            AddDoor(s.FrontDoor, s.FrontHalf);
            AddDoor(s.YardDoor, s.YardHalf);

            foreach (HouseMap.Window w in HouseMap.Windows)
            {
                Vector3 p = HouseMap.ToWorld(w.Glass);
                float at = face.At(p), half = WindowHalf * HouseScaler.Factor;
                if (Vector3.Dot(face.Out, w.Outward) > 0.9f && face.Off(p) < 0.4f && at > 0f && at < face.Length)
                    face.Windows.Add(new Vector2(at - half, at + half));
            }
        }
        return faces;
    }

    private static void BuildHouse(Transform group, Site s, Palette m)
    {
        var random = new System.Random(61);
        List<Face> faces = Faces(s);
        foreach (Face face in faces)
        {
            var stone = new YardMesh();
            var timber = new YardMesh();
            var snow = new YardMesh();
            var stonePiece = new YardMesh();
            var timberPiece = new YardMesh();
            var snowPiece = new YardMesh();

            face.Doors.Sort((a, b) => a.x.CompareTo(b.x));
            float cursor = 0f;
            foreach (Vector2 door in face.Doors)
            {
                BaseCourse(stonePiece, snowPiece, random, cursor, door.x);
                cursor = door.y;
            }
            BaseCourse(stonePiece, snowPiece, random, cursor, face.Length);

            // Timber lacing above the doors and windows, and the wall plate under the roof.
            timberPiece.Span(0, 0f, face.Length, 2.7f, 2.8f, -0.05f, 0.045f);
            timberPiece.Span(0, 0f, face.Length, 3.12f, 3.24f, -0.05f, 0.04f);
            foreach (Vector2 window in face.Windows) WindowSurround(timberPiece, snowPiece, random, window);

            stone.Append(stonePiece.BoxMap(1.3f), face.Frame);
            timber.Append(timberPiece, face.Frame);
            snow.Append(snowPiece, face.Frame);
            CornerPost(timber, s, face.Name);

            Vector3 middle = face.Start + Vector3.Cross(Vector3.up, face.Out) * (face.Length * 0.5f);
            Transform anchor = Child(group, "Yard_Probe_" + face.Name);
            anchor.position = middle + face.Out + Vector3.up * 1.4f;   // lit by the night outside, not by the rooms behind
            Lit(group, "Yard_House_" + face.Name + "_Stone", stone, anchor, m.FieldStone);
            Lit(group, "Yard_House_" + face.Name + "_Timber", timber, anchor, m.Timber);
            Lit(group, "Yard_House_" + face.Name + "_Snow", snow, anchor, m.Snow);
        }
    }

    // Two courses of rough stones, no more than 6 cm proud of the wall, with a broken line of snow on top.
    private static void BaseCourse(YardMesh stone, YardMesh snow, System.Random random, float from, float to)
    {
        if (to - from < 0.2f) return;
        for (int course = 0; course < 2; course++)
            FinaleBuilder.StoneCourse(stone, random, from, to - 0.06f, to, 1f, 0.125f + course * 0.25f, -0.03f, 0.123f, 0.07f, 0.078f, 0.008f, 4, 8);
        for (float x = from + 0.1f; x < to - 0.3f;)
        {
            float length = Mathf.Min(FinaleBuilder.Range(random, 0.5f, 1.6f), to - 0.1f - x);
            FinaleBuilder.SnowRidge(snow, new Vector3(x, 0.49f, 0.012f), length, 0.032f, 0.032f, x, 0.2f, 4);
            x += length + FinaleBuilder.Range(random, 0.08f, 0.5f);
        }
    }

    // A wooden frame round the outside of an opening, its sill and lintel white.
    private static void WindowSurround(YardMesh timber, YardMesh snow, System.Random random, Vector2 window)
    {
        float sill = WindowSill * HouseScaler.Factor, head = WindowHead * HouseScaler.Factor;
        timber.Span(0, window.x - 0.07f, window.x, sill, head, -0.01f, 0.04f);
        timber.Span(0, window.y, window.y + 0.07f, sill, head, -0.01f, 0.04f);
        timber.Span(0, window.x - 0.11f, window.y + 0.11f, head, head + 0.09f, -0.01f, 0.05f);
        timber.Span(0, window.x - 0.11f, window.y + 0.11f, sill - 0.06f, sill, -0.02f, 0.085f);
        float length = window.y - window.x + 0.18f, seed = FinaleBuilder.Range(random, 0f, 20f);
        FinaleBuilder.SnowRidge(snow, new Vector3(window.x - 0.09f, sill, 0.045f), length, 0.038f, 0.032f, seed);
        FinaleBuilder.SnowRidge(snow, new Vector3(window.x - 0.09f, head + 0.09f, 0.022f), length, 0.028f, 0.03f, seed + 3f);
    }

    private static void CornerPost(YardMesh timber, Site s, string face)
    {
        Rect h = s.House, a = s.Annex;
        void Post(float x, float z, float outX, float outZ) =>
            timber.Box(0, new Vector3(x - outX * 0.03f, 1.625f, z - outZ * 0.03f), new Vector3(0.16f, 3.25f, 0.16f), Quaternion.identity, new Vector2(x, 0f));
        switch (face)
        {
            case "West": Post(h.xMin, h.yMin, -1f, -1f); break;
            case "North": Post(h.xMin, h.yMax, -1f, 1f); break;
            case "East": Post(h.xMax, h.yMax, 1f, 1f); Post(h.xMax, a.yMin, 1f, -1f); break;
            case "BarnSouth": Post(a.xMin, a.yMin, -1f, -1f); break;
        }
    }

    // ------------------------------------------------------------------ eaves

    private static void BuildEaves(Transform group, Palette m)
    {
        GameObject house = GameObject.Find("HouseRoot");
        Transform roof = house != null ? house.transform.Find("Roof") : null;
        if (roof == null) { Debug.LogWarning("[Zemheri] Yard: no Roof under HouseRoot, no eaves."); return; }

        Transform south = Old(roof, "SnowSouth"), north = Old(roof, "SnowNorth"), barn = Old(roof, "BarnRoofSnow");
        float barnWest = barn != null ? FinaleBuilder.BoundsOf(barn.gameObject).min.x : float.MaxValue;
        Material blanket = m.Snow;
        if (south != null && south.TryGetComponent(out MeshRenderer slab) && slab.sharedMaterial != null) blanket = slab.sharedMaterial;

        Material ice = FinaleBuilder.Asset("Yard_Ice", "Universal Render Pipeline/Lit");
        ice.SetColor("_BaseColor", new Color(0.62f, 0.76f, 0.94f, 0.62f));
        ice.SetFloat("_Smoothness", 0.92f);
        FinaleBuilder.Blend(ice, false);

        var random = new System.Random(71);
        foreach (Transform t in new[] { south, north, barn })
        {
            if (t == null) continue;
            var snow = new YardMesh();
            var icicles = new YardMesh();
            // The barn roof lies over the east part of the south eave: no icicles inside it.
            Eave(t, t == south ? barnWest : float.MaxValue, snow, icicles, random);
            Still(FinaleBuilder.Node("Yard_Eave_" + t.name, group, snow.Save("Yard_Eave_" + t.name), blanket));
            if (icicles.Count > 0) Still(FinaleBuilder.Node("Yard_Icicles_" + t.name, group, icicles.Save("Yard_Icicles_" + t.name), ice));
        }
    }

    // A roof slab is a unit cube, scaled and pitched: its eave is whichever local z end lies lower.
    private static void Eave(Transform slab, float icicleLimit, YardMesh snow, YardMesh ice, System.Random random)
    {
        float low = slab.TransformPoint(0f, 0f, 0.5f).y < slab.TransformPoint(0f, 0f, -0.5f).y ? 0.5f : -0.5f;
        Vector3 left = slab.TransformPoint(-0.5f, 0f, low), right = slab.TransformPoint(0.5f, 0f, low);
        Vector3 outward = Vector3.ProjectOnPlane(slab.TransformPoint(0f, 0f, low) - slab.position, Vector3.up).normalized;
        Lip(snow, left, right, outward, 0.14f);
        foreach (float x in new[] { -0.5f, 0.5f })
            Lip(snow, slab.TransformPoint(x, 0.1f, low), slab.TransformPoint(x, 0.1f, -low), x < 0f ? Vector3.left : Vector3.right, 0.1f);

        Vector3 from = slab.TransformPoint(-0.49f, -0.5f, low), to = slab.TransformPoint(0.49f, -0.5f, low);
        if (to.x > icicleLimit) to = Vector3.Lerp(from, to, Mathf.InverseLerp(from.x, to.x, icicleLimit));
        float length = Vector3.Distance(from, to);
        if (length > 0.5f) FinaleBuilder.Icicles(ice, from, to, outward, Mathf.RoundToInt(length * 2.6f), random);
    }

    // A thick rounded roll of snow along an edge, swelling and thinning as it goes.
    private static void Lip(YardMesh mesh, Vector3 from, Vector3 to, Vector3 outward, float radius)
    {
        int steps = Mathf.Max(6, Mathf.CeilToInt(Vector3.Distance(from, to) / 0.24f));
        var rings = new List<Vector3[]>();
        for (int i = 0; i <= steps; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
            float fat = 0.7f + 0.6f * Mathf.PerlinNoise(p.x * 1.3f + p.z * 1.3f, 0.5f);
            if (i == 0 || i == steps) fat *= 0.35f;
            var ring = new Vector3[10];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = k * Mathf.PI * 2f / ring.Length;
                ring[k] = p + outward * (Mathf.Cos(a) * radius * fat + 0.02f) + Vector3.up * (Mathf.Sin(a) * radius * 0.85f * fat + 0.02f);
            }
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 0, true, true);
    }

    // ------------------------------------------------------------------ porch light

    // No new light: the existing porch light gets an arm and a lantern to shine from.
    private static void BuildPorch(Transform group, Transform exterior, Site s, Palette m)
    {
        Transform lamp = Old(exterior, "PorchLight");
        if (lamp == null) return;
        Vector3 l = lamp.position;
        float wall = s.House.xMin;

        var iron = new YardMesh();
        iron.Span(0, Mathf.Min(l.x - 0.03f, wall), Mathf.Max(l.x - 0.03f, wall), l.y + 0.21f, l.y + 0.235f, l.z - 0.012f, l.z + 0.012f);
        iron.Span(0, l.x - 0.006f, l.x + 0.006f, l.y + 0.18f, l.y + 0.215f, l.z - 0.006f, l.z + 0.006f);
        iron.Span(0, wall - 0.012f, wall, l.y + 0.08f, l.y + 0.3f, l.z - 0.04f, l.z + 0.04f);
        iron.Tube(0, new[] { new Vector3(wall, l.y - 0.02f, l.z), new Vector3(Mathf.Lerp(wall, l.x, 0.6f), l.y + 0.215f, l.z) }, new[] { 0.009f, 0.009f }, 5);
        Still(FinaleBuilder.Node("Yard_Lantern_Arm", group, iron.Save("Yard_LanternArm"), m.Iron));

        Vector3 foot = new Vector3(l.x, l.y - 0.11f, l.z);
        FinaleBuilder.HangModel(group, foot, 0.3f, "Yard_Porch_Lantern");

        Material flame = FinaleBuilder.Plain("Yard_Flame", new Color(1f, 0.6f, 0.2f), 0f);
        flame.SetColor("_EmissionColor", new Color(3f, 1.7f, 0.55f));
        EmissionFixer.Enable(flame);
        var wick = new YardMesh();
        wick.Lump(0, foot + new Vector3(0f, 0.115f, 0f), new Vector3(0.011f, 0.025f, 0.011f), 1f, 0f, new System.Random(1), 6, 8);
        Still(FinaleBuilder.Node("Yard_Lantern_Flame", group, wick.Save("Yard_LanternFlame"), flame));
    }

    // ------------------------------------------------------------------ well

    // A ring of stones laid round a vertical axis.
    private static void StoneRing(YardMesh mesh, System.Random random, Vector3 axis, float radius, float y, float halfHeight, float halfDepth,
        int count, float turn, float rough)
    {
        float halfWidth = Mathf.PI * radius / count * 0.97f;
        for (int i = 0; i < count; i++)
        {
            Quaternion facing = Quaternion.Euler(0f, (i + turn) * 360f / count, 0f);
            var stone = new YardMesh();
            stone.Lump(0, Vector3.zero, new Vector3(halfWidth, halfHeight, halfDepth), 0.45f, rough, random, 6, 10);
            mesh.Append(stone, Matrix4x4.TRS(axis + facing * Vector3.forward * radius + Vector3.up * y, facing, Vector3.one));
        }
    }

    private static void BuildWell(Transform group, Transform exterior, Site s, Palette m)
    {
        if (!s.HasWell) { Debug.LogWarning("[Zemheri] Yard: Well_Base is missing, no well built."); return; }
        Transform well = exterior.Find("Well_Base");
        Bounds body = s.Well;
        Vector3 axis = new Vector3(body.center.x, 0f, body.center.z);
        float rim = body.max.y, outer = body.extents.x + 0.03f;
        Transform dark = well.Find("Well_ShaftDark");
        Bounds water = dark != null ? FinaleBuilder.BoundsOf(dark.gameObject) : new Bounds(axis + Vector3.up * (rim + 0.13f), new Vector3(0.875f, 0.025f, 0.875f));

        var random = new System.Random(81);
        var stone = new YardMesh();
        float course = (rim - 0.08f) / 3f;
        for (int c = 0; c < 3; c++)
            StoneRing(stone, random, axis, outer - 0.1f, (c + 0.5f) * course, course * 0.5f - 0.004f, 0.1f, 12, c * 0.5f, 0.012f);
        // Flat coping: the paper and the key's cord rest on it, at the height of the old box.
        StoneRing(stone, random, axis, outer - 0.12f, rim - 0.044f, 0.036f, 0.13f, 11, 0.25f, 0.003f);
        // A low inner curb that takes in the edges of the dark water.
        float inner = water.extents.x + 0.006f, curb = water.extents.x * 1.4f, top = water.max.y + 0.015f;
        StoneRing(stone, random, axis, (inner + curb) * 0.5f, (top + rim - 0.01f) * 0.5f, (top - rim + 0.01f) * 0.5f, (curb - inner) * 0.5f, 10, 0f, 0.004f);
        Shadowed(FinaleBuilder.Node("Yard_Well_Stones", group, stone.BoxMap(1.3f).Save("Yard_WellStones"), m.FieldStone));

        var mortar = new YardMesh();
        mortar.Loft(new List<Vector3[]> { FinaleBuilder.Ring(axis, outer - 0.17f, outer - 0.17f, 16),
            FinaleBuilder.Ring(axis + Vector3.up * (rim - 0.09f), outer - 0.17f, outer - 0.17f, 16) }, 0);
        Still(FinaleBuilder.Node("Yard_Well_Mortar", group, mortar.Save("Yard_WellMortar"), m.Mortar));

        var snow = new YardMesh();
        foreach (float degrees in new[] { 105f, 128f, 235f, 262f, 292f, 318f })   // clear of the paper and the cord
        {
            float a = degrees * Mathf.Deg2Rad;
            Vector3 at = axis + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (outer - 0.08f) + Vector3.up * (rim + 0.008f);
            snow.Lump(0, at, new Vector3(0.11f, 0.028f, 0.07f), 0.8f, 0.006f, random, 4, 8);
        }

        BuildWellFrame(group, exterior, snow, axis, m);
        Shadowed(FinaleBuilder.Node("Yard_Well_Snow", group, snow.BoxMap().Save("Yard_WellSnow"), m.Snow));
        BuildBucket(group, axis + new Vector3(0.36f, water.max.y + 0.23f, 0f), FrameTop(exterior) - 0.5f, m);

        SetVisible(well, false);   // the dark water is a child with its own renderer and stays
    }

    // Height of the well roof's old slab, the frame is built round it.
    private static float FrameTop(Transform exterior)
    {
        Transform roof = exterior.Find("Well_Roof");
        return roof != null ? Solid(roof).center.y : 2.56f;
    }

    private static void BuildWellFrame(Transform group, Transform exterior, YardMesh snow, Vector3 axis, Palette m)
    {
        Transform left = Old(exterior, "Well_PostL"), right = Old(exterior, "Well_PostR"), roof = exterior.Find("Well_Roof");
        if (left == null || right == null) return;
        Bounds l = Solid(left), r = Solid(right);
        float y = FrameTop(exterior), halfSpan = roof != null ? Solid(roof).extents.x + 0.08f : 0.95f;
        float halfDepth = roof != null ? Solid(roof).extents.z + 0.05f : 0.86f;
        float eave = y - 0.05f, ridge = y + 0.36f;

        var timber = new YardMesh();
        foreach (Bounds post in new[] { l, r })
        {
            float x = post.center.x, w = post.size.x * 0.5f;
            timber.Span(0, x - w, x + w, 0f, post.max.y, post.center.z - w, post.center.z + w);
            timber.Span(0, x - 0.04f, x + 0.04f, post.max.y, ridge - 0.03f, axis.z - 0.04f, axis.z + 0.04f);
            timber.Span(0, x - 0.045f, x + 0.045f, eave - 0.05f, eave + 0.02f, axis.z - halfDepth + 0.08f, axis.z + halfDepth - 0.08f);
        }
        timber.Span(0, l.center.x, r.center.x, l.max.y - 0.1f, l.max.y, axis.z - 0.05f, axis.z + 0.05f);

        float rise = ridge - eave, slope = Mathf.Sqrt(halfDepth * halfDepth + rise * rise), angle = Mathf.Atan2(rise, halfDepth) * Mathf.Rad2Deg;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 centre = new Vector3(axis.x, (eave + ridge) * 0.5f, axis.z + side * halfDepth * 0.5f);
            timber.Box(0, centre, new Vector3(halfSpan * 2f, 0.045f, slope), Quaternion.Euler(side * angle, 0f, 0f), Vector2.zero);

            var sheet = new Vector3[9, 6];
            for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 5; j++)
                {
                    float x = axis.x + Mathf.Lerp(-halfSpan, halfSpan, i / 8f), t = j / 5f;
                    float z = axis.z + side * halfDepth * (1f - t);
                    float thick = i == 0 || i == 8 ? 0.028f : 0.06f + 0.06f * Mathf.PerlinNoise(x * 3f + side * 4f, t * 3f);
                    sheet[i, j] = new Vector3(x, Mathf.Lerp(eave, ridge, t) + thick, z);
                }
            snow.Grid(0, sheet, Vector3.up, 1f);
            Lip(snow, new Vector3(axis.x - halfSpan, eave + 0.02f, axis.z + side * halfDepth), new Vector3(axis.x + halfSpan, eave + 0.02f, axis.z + side * halfDepth),
                new Vector3(0f, 0f, side), 0.045f);
        }
        Lip(snow, new Vector3(axis.x - halfSpan, ridge + 0.05f, axis.z), new Vector3(axis.x + halfSpan, ridge + 0.05f, axis.z), Vector3.forward, 0.07f);

        // Windlass: a barrel between the posts with a crank and a few turns of rope.
        float barrel = y - 0.5f;
        timber.Tube(0, new[] { new Vector3(l.center.x, barrel, axis.z), new Vector3(r.center.x, barrel, axis.z) }, new[] { 0.07f, 0.07f }, 9);
        Shadowed(FinaleBuilder.Node("Yard_Well_Frame", group, timber.Save("Yard_WellFrame"), m.Weathered));

        var crank = new YardMesh();
        float end = r.center.x + 0.1f;
        crank.Tube(0, new[] { new Vector3(r.center.x, barrel, axis.z), new Vector3(end, barrel, axis.z) }, new[] { 0.016f, 0.016f }, 6);
        crank.Tube(0, new[] { new Vector3(end, barrel, axis.z), new Vector3(end, barrel - 0.18f, axis.z) }, new[] { 0.014f, 0.014f }, 6);
        crank.Tube(0, new[] { new Vector3(end, barrel - 0.18f, axis.z), new Vector3(end + 0.12f, barrel - 0.18f, axis.z) }, new[] { 0.016f, 0.016f }, 6);
        Still(FinaleBuilder.Node("Yard_Well_Crank", group, crank.Save("Yard_WellCrank"), m.Iron));

        var rope = new YardMesh();
        for (int i = 0; i < 6; i++)
            rope.Torus(0, new Vector3(axis.x + 0.3f + i * 0.026f, barrel, axis.z), Vector3.up, Vector3.forward, 0.076f, 0.012f, 12, 5);
        Still(FinaleBuilder.Node("Yard_Well_Coil", group, rope.Save("Yard_WellCoil"), m.Rope));
    }

    // Hung off centre, so it never covers what looks up out of the well.
    private static void BuildBucket(Transform group, Vector3 at, float ropeTop, Palette m)
    {
        var wood = new YardMesh();
        wood.Loft(new List<Vector3[]> { FinaleBuilder.Ring(at, 0.095f, 0.095f, 12), FinaleBuilder.Ring(at + Vector3.up * 0.23f, 0.125f, 0.125f, 12) },
            0, 0, true, true);
        Shadowed(FinaleBuilder.Node("Yard_Bucket", group, wood.Save("Yard_Bucket"), m.Weathered));

        var iron = new YardMesh();
        iron.Torus(0, at + Vector3.up * 0.04f, Vector3.right, Vector3.forward, 0.103f, 0.007f, 14, 4);
        iron.Torus(0, at + Vector3.up * 0.19f, Vector3.right, Vector3.forward, 0.122f, 0.007f, 14, 4);
        var bail = new Vector3[7];
        var thickness = new float[7];
        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI / 6f;
            bail[i] = at + new Vector3(Mathf.Cos(a) * 0.122f, 0.21f + Mathf.Sin(a) * 0.13f, 0f);
            thickness[i] = 0.006f;
        }
        iron.Tube(0, bail, thickness, 5);
        Still(FinaleBuilder.Node("Yard_Bucket_Iron", group, iron.Save("Yard_BucketIron"), m.Iron));

        var rope = new YardMesh();
        rope.Tube(0, new[] { at + Vector3.up * 0.34f, new Vector3(at.x, ropeTop, at.z) }, new[] { 0.01f, 0.01f }, 5);
        Still(FinaleBuilder.Node("Yard_Bucket_Rope", group, rope.Save("Yard_BucketRope"), m.Rope));

        var lid = new YardMesh();
        lid.Lump(0, at + Vector3.up * 0.235f, new Vector3(0.1f, 0.03f, 0.1f), 1f, 0.005f, new System.Random(5), 4, 10);
        Still(FinaleBuilder.Node("Yard_Bucket_Snow", group, lid.Save("Yard_BucketSnow"), m.Snow));
    }

    // ------------------------------------------------------------------ woodpile

    private static void BuildWoodpile(Transform group, Transform exterior, Site s, Palette m)
    {
        if (!s.HasPile) { Debug.LogWarning("[Zemheri] Yard: the Log_ boxes are missing, no woodpile built."); return; }
        Bounds pile = s.Pile;
        var random = new System.Random(91);
        var logs = new YardMesh();
        Quaternion alongX = Quaternion.Euler(0f, 90f, 0f);
        const int rows = 7;
        const float thickest = 0.087f;
        float pitch = (pile.max.y - 0.006f - thickest * 2f) / (rows - 1);
        int columns = Mathf.FloorToInt(pile.size.z / 0.17f);
        float step = pile.size.z / columns;
        for (int row = 0; row < rows; row++)
            for (int i = 0; i < columns - row % 2; i++)
            {
                float radius = FinaleBuilder.Range(random, 0.074f, thickest);
                var log = new YardMesh();
                FinaleBuilder.SplitLog(log, Vector3.zero, radius, FinaleBuilder.Range(random, 0f, 6f),
                    pile.extents.x + FinaleBuilder.Range(random, -0.02f, 0.03f));
                Vector3 centre = new Vector3(pile.center.x + FinaleBuilder.Range(random, -0.02f, 0.02f),
                    thickest + row * pitch, pile.min.z + (i + 0.5f + (row % 2) * 0.5f) * step);
                logs.Append(log, Matrix4x4.TRS(centre, alongX, Vector3.one));
            }
        Shadowed(FinaleBuilder.Node("Yard_Woodpile_Logs", group, logs.Save("Yard_Woodpile"), m.Bark, m.CutWood));

        var stakes = new YardMesh();
        foreach (float z in new[] { pile.min.z - 0.05f, pile.max.z + 0.05f })
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                float at = pile.center.x + pile.extents.x * x;
                stakes.Span(0, at - 0.033f, at + 0.033f, 0f, pile.max.y - 0.02f, z - 0.033f, z + 0.033f);
            }
        Shadowed(FinaleBuilder.Node("Yard_Woodpile_Stakes", group, stakes.Save("Yard_WoodpileStakes"), m.Weathered));

        // Snow only where no pickup lies.
        float taken = pile.min.z, first = pile.max.z;
        for (int i = 0; i < 5; i++)
        {
            Transform pickup = exterior.Find("Pickup_YardWood_" + i);
            if (pickup == null) continue;
            Bounds b = Solid(pickup);
            taken = Mathf.Max(taken, b.max.z);
            first = Mathf.Min(first, b.min.z);
        }
        var snow = new YardMesh();
        foreach (Vector2 gap in new[] { new Vector2(taken + 0.04f, pile.max.z + 0.02f), new Vector2(pile.min.z - 0.02f, first - 0.04f) })
        {
            float depth = gap.y - gap.x;
            if (depth < 0.09f) continue;
            FinaleBuilder.SnowRidge(snow, new Vector3(pile.min.x - 0.02f, pile.max.y - 0.035f, gap.x + depth * 0.5f), pile.size.x + 0.04f,
                depth * 0.5f, 0.1f, gap.x);
        }
        foreach (float x in new[] { -0.7f, 0.7f })
            snow.Lump(0, new Vector3(pile.center.x + pile.extents.x * x, pile.max.y - 0.005f, pile.max.z + 0.05f),
                new Vector3(0.05f, 0.035f, 0.05f), 1f, 0.004f, random, 4, 8);
        Shadowed(FinaleBuilder.Node("Yard_Woodpile_Snow", group, snow.BoxMap().Save("Yard_WoodpileSnow"), m.Snow));

        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 4; j++) SetVisible(exterior.Find("Log_" + i + "_" + j), false);
    }

    // The firewood to take keeps its object, collider and component; only its look becomes a split log, as a child.
    private static void DressPickups(Transform exterior, Palette m)
    {
        Mesh shared = null;
        for (int i = 0; i < 5; i++)
        {
            Transform pickup = Old(exterior, "Pickup_YardWood_" + i);
            if (pickup == null) continue;
            BoxCollider box = pickup.GetComponent<BoxCollider>();
            if (box == null) continue;
            if (shared == null)
            {
                Vector3 size = Vector3.Scale(box.size, pickup.lossyScale);
                var log = new YardMesh();
                FinaleBuilder.SplitLog(log, Vector3.zero, size.y * 0.5f + 0.004f, 0.3f, size.x * 0.5f);
                var lying = new YardMesh();
                lying.Append(log, Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)));
                shared = lying.Save("Yard_PickupLog");
            }
            GameObject look = FinaleBuilder.Node(PickupLook, pickup, shared, m.Bark, m.CutWood);
            Vector3 scale = pickup.lossyScale;
            look.transform.localPosition = box.center;
            look.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            look.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            SetVisible(pickup, false);
        }
    }

    // ------------------------------------------------------------------ graves

    // An upright slab with a rounded or pointed top, centred on its own origin: x across, y up, z through.
    private static void Headstone(YardMesh mesh, float width, float height, float depth, bool pointed)
    {
        float w = width * 0.5f, top = height * 0.5f;
        var outline = new List<Vector2> { new Vector2(-w * 1.05f, -top), new Vector2(w * 1.05f, -top) };
        if (pointed)
        {
            outline.Add(new Vector2(w, top - w * 0.9f));
            outline.Add(new Vector2(w * 0.6f, top - w * 0.35f));
            outline.Add(new Vector2(0f, top));
            outline.Add(new Vector2(-w * 0.6f, top - w * 0.35f));
            outline.Add(new Vector2(-w, top - w * 0.9f));
        }
        else
        {
            for (int k = 0; k <= 8; k++)
            {
                float a = k * Mathf.PI / 8f;
                outline.Add(new Vector2(Mathf.Cos(a) * w, top - w + Mathf.Sin(a) * w));
            }
        }
        var rings = new List<Vector3[]>();
        foreach (float z in new[] { -depth * 0.5f, depth * 0.5f })
        {
            var ring = new Vector3[outline.Count];
            for (int i = 0; i < outline.Count; i++) ring[i] = new Vector3(outline[i].x, outline[i].y, z);
            rings.Add(ring);
        }
        mesh.Loft(rings, 0, 0, true, true);
    }

    // A headstone with snow on its crown, placed into the shared stone and snow meshes.
    private static void SetStone(YardMesh stone, YardMesh snow, Matrix4x4 at, Vector3 size, bool pointed, float seed)
    {
        var piece = new YardMesh();
        Headstone(piece, size.x, size.y, size.z, pointed);
        stone.Append(piece, at);
        var cap = new YardMesh();
        FinaleBuilder.SnowRidge(cap, new Vector3(-size.x * 0.32f, size.y * 0.5f - size.x * (pointed ? 0.19f : 0.1f), 0f), size.x * 0.64f,
            size.z * 0.62f, size.x * 0.17f, seed, 0.05f, 6);
        snow.Append(cap, at);
    }

    private static void BuildGraves(Transform group, Transform graves, Site s, Palette m)
    {
        var stone = new YardMesh();
        var wood = new YardMesh();
        var snow = new YardMesh();
        var random = new System.Random(101);

        if (graves != null)
        {
            Grave(graves, "Grave_Husrev_Headstone", wood, snow, false, 1f);
            Grave(graves, "Grave_Husrev_Footstone", wood, snow, false, 2f);
            Grave(graves, "Grave_Yusuf_Empty", stone, snow, false, 3f);
            Mound(group, graves, snow, random, s, m);
            LanternPost(group, graves, wood, m);
        }

        // Older graves beyond the fence, half taken by the drift.
        for (int i = 0; i < 6; i++)
        {
            float x = s.Walk.xMin - FinaleBuilder.Range(random, 0.7f, 2.4f);
            float z = s.Graves.z - 3f + i * 1.45f + FinaleBuilder.Range(random, -0.3f, 0.3f);
            Vector3 size = new Vector3(FinaleBuilder.Range(random, 0.34f, 0.52f), FinaleBuilder.Range(random, 0.85f, 1.25f), 0.11f);
            Quaternion lean = Quaternion.Euler(FinaleBuilder.Range(random, -9f, 9f), 90f + FinaleBuilder.Range(random, -20f, 20f), FinaleBuilder.Range(random, -10f, 10f));
            SetStone(stone, snow, Matrix4x4.TRS(new Vector3(x, Height(s, x, z) + size.y * 0.5f - 0.25f, z), lean, Vector3.one), size, i % 2 == 0, i + 4f);
        }

        Shadowed(FinaleBuilder.Node("Yard_Grave_Stones", group, stone.BoxMap().Save("Yard_GraveStones"), m.GraveStone));
        if (wood.Count > 0) Shadowed(FinaleBuilder.Node("Yard_Grave_Wood", group, wood.Save("Yard_GraveWood"), m.Weathered));
        Shadowed(FinaleBuilder.Node("Yard_Grave_Snow", group, snow.BoxMap().Save("Yard_GraveSnow"), m.Snow));
    }

    // Same place, turn and size as the old box.
    private static void Grave(Transform graves, string name, YardMesh mesh, YardMesh snow, bool pointed, float seed)
    {
        Transform t = Old(graves, name);
        if (t == null || !t.TryGetComponent(out BoxCollider box)) return;
        Matrix4x4 at = Matrix4x4.TRS(t.TransformPoint(box.center), t.rotation, Vector3.one);
        SetStone(mesh, snow, at, Vector3.Scale(box.size, t.lossyScale), pointed, seed);
        SetVisible(t, false);
    }

    // A point of the heap's rounded outline; rho 1 is its foot. Returned on the ground.
    private static Vector3 MoundPoint(Site s, float angle, float rho)
    {
        float c = Mathf.Cos(angle), n = Mathf.Sin(angle);
        return InMound(s, s.MoundHalf.x * rho * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.75f),
            s.MoundHalf.y * rho * Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), 0.75f));
    }

    // Height of the earth: its foot lies 7 cm under the ground.
    private static float Earth(Site s, float rho) => (s.MoundHeight + 0.07f) * Mathf.Pow(Mathf.Clamp01(1f - rho * rho), 0.75f) - 0.07f;

    // Top of the snow including what is heaped round the grave.
    private static float SnowTop(Site s, float x, float z) => Height(s, x, z) + Collar(s, x, z);

    private static void Mound(Transform group, Transform graves, YardMesh snow, System.Random random, Site s, Palette m)
    {
        Transform t = Old(graves, "Grave_Husrev_Mound");
        if (t == null || !s.HasMound) return;
        float a = s.MoundHalf.x, b = s.MoundHalf.y;

        var earth = new YardMesh();
        var rings = new List<Vector3[]>();
        foreach (float rho in new[] { 1f, 0.93f, 0.84f, 0.72f, 0.56f, 0.38f, 0.2f, 0f })   // the last ring is the crown itself
        {
            var ring = new Vector3[28];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / ring.Length;
                float ragged = 1f + (Mathf.PerlinNoise(Mathf.Cos(angle) * 2.3f + 11f, Mathf.Sin(angle) * 2.3f + 4f) - 0.5f) * 0.14f;
                Vector3 p = MoundPoint(s, angle, rho * ragged);
                p.y = Earth(s, rho) + (Mathf.PerlinNoise(p.x * 5.3f, p.z * 5.3f) - 0.5f) * 0.11f * (1f - rho * rho);
                ring[i] = p;
            }
            rings.Add(ring);
        }
        earth.Loft(rings, 0);

        // Frozen clods: dug two days ago with a pickaxe, so nothing about it is smooth.
        for (int i = 0; i < 70; i++)
        {
            float rho = Mathf.Sqrt(FinaleBuilder.Range(random, 0f, 1f)) * 0.86f;
            Vector3 p = MoundPoint(s, FinaleBuilder.Range(random, 0f, Mathf.PI * 2f), rho);
            float big = FinaleBuilder.Range(random, 0.035f, 0.095f);
            p.y = Earth(s, rho) + big * 0.15f;
            earth.Lump(0, p, new Vector3(big, big * FinaleBuilder.Range(random, 0.5f, 0.85f), big * FinaleBuilder.Range(random, 0.7f, 1.2f)),
                0.75f, big * 0.22f, random, 4, 7);
        }
        Shadowed(FinaleBuilder.Node("Yard_Grave_Mound", group, earth.BoxMap(0.8f).Save("Yard_GraveMound"), m.Earth));

        // Fresh earth: snow has only begun to settle on it.
        for (int i = 0; i < 22; i++)
        {
            float x = FinaleBuilder.Range(random, -0.3f, 0.3f), z = (i / 21f - 0.5f) * b * 1.45f;
            float rho = Mathf.Clamp(Mathf.Sqrt(x * x / (a * a) + z * z / (b * b)), 0f, 0.85f);
            Vector3 p = InMound(s, x, z);
            p.y = Earth(s, rho) - 0.008f;
            snow.Lump(0, p, new Vector3(FinaleBuilder.Range(random, 0.09f, 0.2f), 0.035f, FinaleBuilder.Range(random, 0.07f, 0.16f)),
                1f, 0.012f, random, 4, 9);
        }
        SetVisible(t, false);

        SnowCollar(group, s, m.Snow);
        ThrownEarth(group, s, random, m);
    }

    // Snow banked round the foot of the heap: finer than the ground mesh, so earth and snow meet without a gap.
    private static void SnowCollar(Transform group, Site s, Material snow)
    {
        float[] rhos = { 0.66f, 0.82f, 0.96f, 1.08f, 1.24f, 1.45f, 1.7f };
        const int sides = 44;
        const float e = 0.07f;
        var mesh = new YardMesh();
        for (int j = 0; j < rhos.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                Vector3 p = MoundPoint(s, i * Mathf.PI * 2f / sides, rhos[j]);
                p.y = SnowTop(s, p.x, p.z) - (j == rhos.Length - 1 ? 0.012f : 0f);   // the outer edge dips under the ground
                Vector3 normal = new Vector3(SnowTop(s, p.x - e, p.z) - SnowTop(s, p.x + e, p.z), 2f * e,
                    SnowTop(s, p.x, p.z - e) - SnowTop(s, p.x, p.z + e)).normalized;
                mesh.Add(p, SnowUv(p.x, p.z), normal);
            }
        for (int j = 0; j + 1 < rhos.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                int first = j * sides + i, next = j * sides + (i + 1) % sides;
                mesh.Triangle(0, first, next, first + sides);        // the angle runs from x to z, the rings outward: faces up
                mesh.Triangle(0, next, next + sides, first + sides);
            }
        // Baked like the ground it lies on: lit by probes alone it stands out as a paler patch.
        Mesh collar = mesh.Save("Yard_GraveCollar");
        Lightmapped(FinaleBuilder.Node("Yard_Grave_Collar", group, collar, snow), collar);
    }

    // Loose earth flung on the snow to one side, its dirt on the snow round it, and the mark of the spade.
    private static void ThrownEarth(Transform group, Site s, System.Random random, Palette m)
    {
        Vector3 centre = InMound(s, s.MoundHalf.x + 0.5f, -0.6f);
        Vector3 along = s.MoundTurn * new Vector3(1f, 0f, -0.45f).normalized, side = Vector3.Cross(Vector3.up, along);

        var clods = new YardMesh();
        for (int i = 0; i < 55; i++)
        {
            float t = FinaleBuilder.Range(random, -0.45f, 0.75f), thick = Mathf.Clamp01(1f - Mathf.Abs(t));
            float across = (FinaleBuilder.Range(random, 0f, 1f) - FinaleBuilder.Range(random, 0f, 1f)) * (0.16f + 0.26f * thick);
            float big = FinaleBuilder.Range(random, 0.012f, 0.028f) + FinaleBuilder.Range(random, 0f, 0.035f) * thick * thick;
            Vector3 p = centre + along * t + side * across;
            if ((p - s.Spade).sqrMagnitude < 0.05f) continue;
            p.y = SnowTop(s, p.x, p.z) + big * 0.15f;
            clods.Lump(0, p, new Vector3(big, big * 0.6f, big * FinaleBuilder.Range(random, 0.7f, 1.2f)), 0.75f, big * 0.22f, random, 3, 6);
        }
        Shadowed(FinaleBuilder.Node("Yard_Grave_Spill", group, clods.BoxMap(0.8f).Save("Yard_GraveSpill"), m.Earth));

        const int sides = 14;
        float[] rings = { 0f, 0.5f, 1f }, alphas = { 0.75f, 0.5f, 0f };
        var stain = new YardMesh();
        var shades = new List<Color>();
        for (int j = 0; j < rings.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides, ragged = 0.75f + 0.5f * Mathf.PerlinNoise(i * 0.83f + 3f, j + 0.5f);
                Vector3 p = centre + (along * (Mathf.Cos(angle) * 0.85f) + side * (Mathf.Sin(angle) * 0.5f)) * rings[j] * ragged;
                p.y = SnowTop(s, p.x, p.z) + 0.007f;
                stain.Add(p, Vector2.zero, Vector3.up);
                shades.Add(new Color(0.022f, 0.012f, 0.006f, alphas[j]));   // linear, as vertex colours are
            }
        for (int j = 0; j + 1 < rings.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                int first = j * sides + i, next = j * sides + (i + 1) % sides;
                stain.Triangle(0, first, first + sides, next);        // "side" turns the other way round: flipped to face up
                stain.Triangle(0, next, first + sides, next + sides);
            }
        Mesh dirt = stain.Save("Yard_GraveStain");
        dirt.colors = shades.ToArray();
        EditorUtility.SetDirty(dirt);
        Still(FinaleBuilder.Node("Yard_Grave_SpillStain", group, dirt, m.Trodden));

        Vector3 toward = s.MoundTurn * new Vector3(-1f, 0f, 0.35f).normalized;
        var spade = new YardMesh();
        Print(spade, new Vector2(s.Spade.x, s.Spade.z), new Vector2(toward.x, toward.z), 0.24f, 0.32f, SnowTop(s, s.Spade.x, s.Spade.z) + 0.012f);
        Still(FinaleBuilder.Node("Yard_Grave_SpadePrint", group, spade.Save("Yard_GraveSpadePrint"), SpadeMaterial()));
    }

    // A flat picture pressed into the snow, its top toward "facing".
    private static void Print(YardMesh mesh, Vector2 at, Vector2 facing, float width, float length, float y)
    {
        Vector3 centre = new Vector3(at.x, y, at.y), ahead = new Vector3(facing.x, 0f, facing.y).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, ahead) * (width * 0.5f);
        ahead *= length * 0.5f;
        mesh.Quad(0, centre - right - ahead, centre + right - ahead, centre + right + ahead, centre - right + ahead, Vector3.up,
            Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
    }

    private static Material SpadeMaterial()
    {
        Texture2D picture = FinaleBuilder.Paint("Yard_SpadePrint", 64, 96, (u, v) =>
        {
            // Straight sides, a rounded tip toward the top, deepest where the blade went in.
            float tip = Mathf.Clamp01((v - 0.6f) / 0.24f);
            float half = 0.3f * Mathf.Sqrt(Mathf.Clamp01(1f - tip * tip * 0.85f));
            float off = Mathf.Max(Mathf.Abs(u - 0.5f) - half, Mathf.Max(0.18f - v, v - 0.84f))
                + (Mathf.PerlinNoise(u * 11f, v * 15f) - 0.5f) * 0.05f;
            float inside = 1f - FinaleBuilder.Ease(-0.02f, 0.025f, off);
            float rim = Mathf.Clamp01(1f - Mathf.Abs(off - 0.055f) / 0.045f) * 0.22f;
            Color dent = Color.Lerp(new Color(0.24f, 0.28f, 0.37f), new Color(0.05f, 0.065f, 0.11f), FinaleBuilder.Ease(0.5f, 0.8f, v));
            Color colour = Color.Lerp(new Color(0.86f, 0.9f, 1f), dent, inside);
            colour.a = Mathf.Max(inside * 0.82f, rim);
            return colour;
        });
        Material m = FinaleBuilder.Asset("Yard_SpadePrint", "Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", picture);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.1f);
        m.SetFloat("_Metallic", 0f);
        FinaleBuilder.Blend(m, false);
        return m;
    }

    // ------------------------------------------------------------------ the child's way

    // Small bare feet from the empty grave to the yard door; hidden until the slip in the strongbox is read.
    private static void BuildChildTrail(Transform root, Site s)
    {
        if (s.Child.Count == 0) { Debug.LogWarning("[Zemheri] Yard: no empty grave, no child's footprints."); return; }
        Material left = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Decal_Footprint.mat");
        Material right = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Decal_Footprint_R.mat");
        if (left == null || right == null) { Debug.LogWarning("[Zemheri] Yard: the footprint decals are missing, build the gore decor first."); return; }

        var lefts = new YardMesh();
        var rights = new YardMesh();
        foreach (Footstep step in s.Child)
            Print(step.Right ? rights : lefts, step.At, step.Facing, ChildPrintWidth, ChildPrintLength, 0.014f);

        Transform trail = Child(root, "Trail_Child");
        Still(FinaleBuilder.Node("Trail_Child_Left", trail, lefts.Save("Yard_TrailChildLeft"), left));
        Still(FinaleBuilder.Node("Trail_Child_Right", trail, rights.Save("Yard_TrailChildRight"), right));
        NightOnly gate = trail.gameObject.AddComponent<NightOnly>();   // NightManager also polls inactive ones
        HouseBlockoutBuilder.SetProp(gate, "_requiredFlag", ChildTrailFlag);
        trail.gameObject.SetActive(false);
    }

    // A rough post with an iron cage round the glass that already glows there.
    private static void LanternPost(Transform group, Transform graves, YardMesh wood, Palette m)
    {
        Transform post = Old(graves, "Grave_Post"), glass = graves.Find("Grave_LanternGlass");
        if (post == null) return;
        Bounds p = Solid(post);
        float top = glass != null ? Solid(glass).min.y : p.max.y;
        Vector3 foot = new Vector3(p.center.x, -0.05f, p.center.z);
        wood.Tube(0, new[] { foot, new Vector3(p.center.x + 0.012f, top * 0.55f, p.center.z), new Vector3(p.center.x, top, p.center.z) },
            new[] { 0.062f, 0.052f, 0.046f }, 7);
        SetVisible(post, false);
        if (glass == null) return;

        Bounds g = Solid(glass);
        var iron = new YardMesh();
        iron.Span(0, g.min.x - 0.015f, g.max.x + 0.015f, g.min.y - 0.02f, g.min.y, g.min.z - 0.015f, g.max.z + 0.015f);
        iron.Span(0, g.min.x - 0.035f, g.max.x + 0.035f, g.max.y, g.max.y + 0.025f, g.min.z - 0.035f, g.max.z + 0.035f);
        foreach (float x in new[] { g.min.x, g.max.x })
            foreach (float z in new[] { g.min.z, g.max.z })
                iron.Span(0, x - 0.008f, x + 0.008f, g.min.y, g.max.y, z - 0.008f, z + 0.008f);
        Still(FinaleBuilder.Node("Yard_Grave_LanternCage", group, iron.Save("Yard_GraveLantern"), m.Iron));
    }

    // ------------------------------------------------------------------ fence and gate

    private static void Post(YardMesh wood, YardMesh snow, System.Random random, Vector3 at, float height, float radius, float lean)
    {
        Vector3 top = at + new Vector3(FinaleBuilder.Range(random, -lean, lean), height, FinaleBuilder.Range(random, -lean, lean));
        wood.Tube(0, new[] { at + Vector3.down * 0.15f, Vector3.Lerp(at, top, 0.5f) + new Vector3(FinaleBuilder.Range(random, -0.02f, 0.02f), 0f, 0f), top },
            new[] { radius * 1.15f, radius, radius * 0.85f }, 6);
        snow.Lump(0, top + Vector3.up * 0.015f, new Vector3(radius * 1.2f, 0.035f, radius * 1.2f), 1f, 0.004f, random, 4, 8);
    }

    // A rail from a to b; snow lies along the whole ones.
    private static void Rail(YardMesh wood, YardMesh snow, Vector3 a, Vector3 b, float seed)
    {
        wood.Tube(0, new[] { a, b }, new[] { 0.036f, 0.03f }, 5);
        if (snow == null) return;
        var ridge = new YardMesh();
        float length = Vector3.Distance(a, b);
        FinaleBuilder.SnowRidge(ridge, new Vector3(0.05f, 0.022f, 0f), length - 0.1f, 0.04f, 0.04f, seed, 0.18f, 5);
        snow.Append(ridge, Matrix4x4.TRS(a, Quaternion.LookRotation(b - a) * Quaternion.Euler(0f, -90f, 0f), Vector3.one));
    }

    private static void BuildFence(Transform group, Site s, Palette m)
    {
        Rect w = s.Walk;
        var corners = new[]
        {
            new Vector3(w.xMin, 0f, w.yMin), new Vector3(w.xMax, 0f, w.yMin), new Vector3(w.xMax, 0f, w.yMax), new Vector3(w.xMin, 0f, w.yMax),
        };
        string[] names = { "South", "East", "North", "West" };

        // Gaps: in front of the grave digger, and where the trail comes out of the forest.
        Vector3 trail = new Vector3(0f, 0f, float.MinValue);
        foreach (Vector3 print in s.Prints)
            if (print.z > trail.z) trail = print;
        bool Gap(Vector3 p) =>
            (p.z < w.yMin + 0.1f && Mathf.Abs(p.x - s.Digger.x) < 4.5f) || (p.z > w.yMax - 0.1f && Mathf.Abs(p.x - trail.x) < 1.7f);

        var random = new System.Random(111);
        for (int side = 0; side < 4; side++)
        {
            Vector3 from = corners[side], to = corners[(side + 1) % 4];
            int spans = Mathf.RoundToInt(Vector3.Distance(from, to) / 1.8f);
            var wood = new YardMesh();
            var snow = new YardMesh();
            Vector3 last = from;
            float lastHeight = 0f;
            for (int i = 0; i <= spans; i++)
            {
                Vector3 at = Vector3.Lerp(from, to, i / (float)spans);
                float height = FinaleBuilder.Range(random, 0.98f, 1.3f);
                bool gap = Gap(at);
                if (!gap) Post(wood, snow, random, at, height, 0.062f, 0.13f);
                if (i > 0 && lastHeight > 0f && !gap)
                {
                    foreach (float level in new[] { 0.8f, 0.42f })
                    {
                        float fate = FinaleBuilder.Range(random, 0f, 1f);
                        if (fate < 0.09f) continue;                                    // lost
                        Vector3 a = last + Vector3.up * (lastHeight * level + FinaleBuilder.Range(random, -0.05f, 0.05f));
                        Vector3 b = at + Vector3.up * (height * level + FinaleBuilder.Range(random, -0.05f, 0.05f));
                        bool broken = fate < 0.2f;
                        if (broken) b = Vector3.Lerp(a, b, 0.72f) + Vector3.down * (a.y - 0.08f);   // one end in the snow
                        Rail(wood, broken ? null : snow, a, b, i + level * 7f);
                    }
                }
                last = at;
                lastHeight = gap ? 0f : height;
            }
            Shadowed(FinaleBuilder.Node("Yard_Fence_" + names[side] + "_Wood", group, wood.Save("Yard_Fence_" + names[side]), m.Weathered));
            Still(FinaleBuilder.Node("Yard_Fence_" + names[side] + "_Snow", group, snow.Save("Yard_FenceSnow_" + names[side]), m.Snow));
        }
    }

    // An open gate on the path to the graves.
    private static void BuildGate(Transform group, Site s, Palette m)
    {
        Vector2 g = GateAt(s);
        var wood = new YardMesh();
        var snow = new YardMesh();
        var random = new System.Random(113);
        Vector3 south = new Vector3(g.x, 0f, g.y - 1.15f), north = new Vector3(g.x, 0f, g.y + 1.15f);
        Post(wood, snow, random, south, 2.1f, 0.085f, 0.03f);
        Post(wood, snow, random, north, 2.15f, 0.085f, 0.03f);
        Rail(wood, snow, south + new Vector3(0f, 1.98f, -0.18f), north + new Vector3(0f, 2.03f, 0.18f), 2f);

        // The leaf stands swung back toward the graves.
        Vector3 hinge = north + new Vector3(-0.1f, 0f, 0f), swing = new Vector3(-1.05f, 0f, 0.3f);
        foreach (float y in new[] { 0.3f, 0.65f, 1f }) Rail(wood, y > 0.9f ? snow : null, hinge + Vector3.up * y, hinge + swing + Vector3.up * y, y);
        wood.Tube(0, new[] { hinge + Vector3.up * 0.3f, hinge + swing + Vector3.up * 1f }, new[] { 0.028f, 0.028f }, 5);
        foreach (float t in new[] { 0.1f, 0.98f })
            wood.Tube(0, new[] { hinge + swing * t + Vector3.up * 0.2f, hinge + swing * t + Vector3.up * 1.12f }, new[] { 0.032f, 0.032f }, 5);

        Shadowed(FinaleBuilder.Node("Yard_Gate_Wood", group, wood.Save("Yard_Gate"), m.Weathered));
        Still(FinaleBuilder.Node("Yard_Gate_Snow", group, snow.Save("Yard_GateSnow"), m.Snow));
    }

    // ------------------------------------------------------------------ chopping block and sledge

    private static void BuildProps(Transform group, Site s, Palette m)
    {
        var random = new System.Random(121);
        var bark = new YardMesh();
        var wood = new YardMesh();
        var iron = new YardMesh();
        var snow = new YardMesh();

        // Chopping block, the axe left in it.
        Vector3 block = new Vector3(s.Pile.min.x - 0.75f, 0f, s.Pile.max.z + 0.55f);
        bark.Loft(new List<Vector3[]> { FinaleBuilder.Ring(block, 0.25f, 0.24f, 11), FinaleBuilder.Ring(block + Vector3.up * 0.46f, 0.21f, 0.22f, 11) },
            0, 1, false, true);
        Vector3 bite = block + new Vector3(0.02f, 0.5f, 0f), grip = bite + new Vector3(-0.34f, 0.4f, 0.12f);
        wood.Tube(0, new[] { bite, grip }, new[] { 0.019f, 0.023f }, 7);
        iron.Box(0, bite, new Vector3(0.15f, 0.1f, 0.032f), Quaternion.Euler(0f, -20f, 40f), Vector2.zero);
        for (int i = 0; i < 3; i++)
        {
            var split = new YardMesh();
            FinaleBuilder.SplitLog(split, Vector3.zero, 0.075f, i * 2f, 0.19f);
            Vector3 lies = block + new Vector3(-0.45f + i * 0.32f, 0.06f, 0.42f + FinaleBuilder.Range(random, -0.08f, 0.12f));
            bark.Append(split, Matrix4x4.TRS(lies, Quaternion.Euler(0f, FinaleBuilder.Range(random, 0f, 180f), 0f), Vector3.one));
        }
        for (int i = 0; i < 14; i++)
            wood.Box(0, block + new Vector3(FinaleBuilder.Range(random, -0.55f, 0.55f), 0.035f, FinaleBuilder.Range(random, -0.55f, 0.55f)),
                new Vector3(FinaleBuilder.Range(random, 0.04f, 0.1f), 0.012f, 0.028f), Quaternion.Euler(0f, FinaleBuilder.Range(random, 0f, 180f), 0f), Vector2.zero);

        // A sledge left in the western drift.
        float x = s.Walk.xMin - 1.25f, z = s.Graves.z + 6.4f;
        Matrix4x4 at = Matrix4x4.TRS(new Vector3(x, Height(s, x, z) - 0.2f, z), Quaternion.Euler(6f, 74f, 9f), Vector3.one);
        var sledge = new YardMesh();
        foreach (float half in new[] { -0.36f, 0.36f })
        {
            sledge.Tube(0, new[] { new Vector3(-0.95f, 0.03f, half), new Vector3(0.6f, 0.03f, half), new Vector3(0.92f, 0.13f, half),
                new Vector3(1.05f, 0.34f, half), new Vector3(0.98f, 0.46f, half) }, new[] { 0.035f, 0.035f, 0.033f, 0.03f, 0.026f }, 6);
            foreach (float along in new[] { -0.7f, -0.1f, 0.5f }) sledge.Span(0, along - 0.03f, along + 0.03f, 0.03f, 0.32f, half - 0.028f, half + 0.028f);
            sledge.Span(0, -0.95f, 0.62f, 0.3f, 0.36f, half - 0.03f, half + 0.03f);
        }
        for (int i = 0; i < 6; i++)
            sledge.Span(0, -0.9f + i * 0.27f, -0.74f + i * 0.27f, 0.36f, 0.39f, -0.42f, 0.42f);
        wood.Append(sledge, at);
        snow.Lump(0, at.MultiplyPoint3x4(new Vector3(-0.3f, 0.45f, 0.02f)), new Vector3(0.45f, 0.11f, 0.34f), 0.9f, 0.02f, random, 6, 12);
        snow.Lump(0, block + new Vector3(-0.09f, 0.475f, -0.08f), new Vector3(0.09f, 0.022f, 0.08f), 1f, 0.006f, random, 4, 8);

        Shadowed(FinaleBuilder.Node("Yard_Chopping_Bark", group, bark.Save("Yard_ChoppingBark"), m.Bark, m.CutWood));
        Shadowed(FinaleBuilder.Node("Yard_Props_Wood", group, wood.Save("Yard_PropsWood"), m.Weathered));
        Still(FinaleBuilder.Node("Yard_Props_Iron", group, iron.Save("Yard_PropsIron"), m.Iron));
        Shadowed(FinaleBuilder.Node("Yard_Props_Snow", group, snow.BoxMap().Save("Yard_PropsSnow"), m.Snow));
    }

    // ------------------------------------------------------------------ forest

    // Side (0 west, 1 north, 2 east, 3 south), how far along it (0-1), how far beyond the fence, height.
    // They stand in twos and threes. A trunk is at least a third of its height past the fence, and none stands in
    // front of the panes where something appears (north: along 0.39-0.56 and 0.66-0.82 close by), before the grave
    // digger (south 0.31-0.73) or on the way the old trail comes out of the forest (north 0.15-0.25).
    private static readonly Vector4[] NearFirs =
    {
        new Vector4(0, 0.40f, 6.6f, 12.5f), new Vector4(0, 0.80f, 3.4f, 9f), new Vector4(0, -0.05f, 3.8f, 10f),
        new Vector4(1, 0.03f, 4.6f, 12f), new Vector4(1, 0.31f, 3.4f, 9.5f), new Vector4(1, 0.60f, 6.8f, 11f),
        new Vector4(1, 0.91f, 3.4f, 8f), new Vector4(1, 0.965f, 5.4f, 13f),
        new Vector4(2, 0.79f, 3.8f, 10.5f), new Vector4(2, 0.84f, 5.8f, 13f), new Vector4(2, 0.41f, 4.8f, 11.5f),
        new Vector4(3, 0.13f, 4.2f, 10.5f), new Vector4(3, 0.85f, 3.2f, 7.5f), new Vector4(3, 0.90f, 5.2f, 12f),
    };

    // The smaller companions of the near ones: the cheap mesh is enough beside a big neighbour.
    private static readonly Vector4[] YoungFirs =
    {
        new Vector4(0, 0.48f, 8f, 8.5f), new Vector4(0, 0.35f, 8.4f, 6f), new Vector4(0, 0.86f, 4.2f, 5.5f), new Vector4(0, -0.10f, 2.8f, 6f),
        new Vector4(1, 0.09f, 3f, 7f), new Vector4(1, 0.345f, 5.6f, 6f), new Vector4(2, 0.73f, 2.8f, 6f), new Vector4(2, 0.36f, 3f, 8f),
        new Vector4(3, 0.19f, 2.8f, 6.5f),
    };

    private static readonly Vector4[] FarFirs =
    {
        new Vector4(0, 0.62f, 9.5f, 11f), new Vector4(0, 0.68f, 11.5f, 8f), new Vector4(0, 1.06f, 8.5f, 10f),
        new Vector4(1, 0.14f, 10f, 12f), new Vector4(1, 0.45f, 11f, 13f), new Vector4(1, 0.51f, 9.5f, 8f), new Vector4(1, 1.04f, 9f, 10f),
        new Vector4(2, 0.62f, 9f, 11f), new Vector4(2, 0.12f, 9f, 12f),
        new Vector4(3, 0.93f, 9.5f, 10f), new Vector4(3, 0.22f, 11f, 9f), new Vector4(3, -0.03f, 9f, 12f),
    };

    private static Matrix4x4 FirAt(Site s, Vector4 spot, int index)
    {
        Rect w = s.Walk;
        float t = spot.y, past = spot.z;
        Vector2 p;
        switch ((int)spot.x)
        {
            case 0: p = new Vector2(w.xMin - past, Mathf.LerpUnclamped(w.yMin, w.yMax, t)); break;
            case 1: p = new Vector2(Mathf.LerpUnclamped(w.xMin, w.xMax, t), w.yMax + past); break;
            case 2: p = new Vector2(w.xMax + past, Mathf.LerpUnclamped(w.yMin, w.yMax, t)); break;
            default: p = new Vector2(Mathf.LerpUnclamped(w.xMin, w.xMax, t), w.yMin - past); break;
        }
        return Matrix4x4.TRS(new Vector3(p.x, Height(s, p.x, p.y) - 0.15f, p.y), Quaternion.Euler(0f, index * 137.5f, 0f), Vector3.one * (spot.w / 6f));
    }

    private static void BuildForest(Transform group, Site s)
    {
        Material[] materials = FinaleBuilder.FirMaterials();
        Mesh nearA = FinaleBuilder.FirMesh("Yard_Fir_NearA", 3, 28, 8, 3);
        Mesh nearB = FinaleBuilder.FirMesh("Yard_Fir_NearB", 17, 24, 8, 3);
        Mesh far = FinaleBuilder.FirMesh("Yard_Fir_Far", 29, 15, 7, 2);

        string[] names = { "West", "North", "East", "South" };
        for (int side = 0; side < 4; side++)
        {
            var trees = new List<CombineInstance>();
            for (int i = 0; i < NearFirs.Length; i++)
                if ((int)NearFirs[i].x == side) trees.Add(new CombineInstance { mesh = i % 2 == 0 ? nearA : nearB, transform = FirAt(s, NearFirs[i], i) });
            for (int i = 0; i < YoungFirs.Length; i++)
                if ((int)YoungFirs[i].x == side) trees.Add(new CombineInstance { mesh = far, transform = FirAt(s, YoungFirs[i], i + NearFirs.Length) });
            Mesh grove = Grove("Yard_Grove_" + names[side], trees);
            Shadowed(FinaleBuilder.Node("Yard_Firs_" + names[side], group, grove, materials));
        }

        var distant = new List<CombineInstance>();
        for (int i = 0; i < FarFirs.Length; i++) distant.Add(new CombineInstance { mesh = far, transform = FirAt(s, FarFirs[i], i + NearFirs.Length + YoungFirs.Length) });
        Still(FinaleBuilder.Node("Yard_Firs_Far", group, Grove("Yard_Grove_Far", distant), materials));

        // The old cone silhouettes: switched off as objects, since RoomLightBudget turns their renderers on again.
        GameObject exterior = GameObject.Find("Exterior");
        if (exterior == null) return;
        foreach (Transform child in exterior.transform)
            if (child.name.StartsWith("Spruce")) child.gameObject.SetActive(false);
    }

    // Many firs as one mesh that keeps a submesh for each material.
    private static Mesh Grove(string name, List<CombineInstance> trees)
    {
        var parts = new CombineInstance[3];
        for (int sub = 0; sub < parts.Length; sub++)
        {
            CombineInstance[] same = trees.ToArray();
            for (int i = 0; i < same.Length; i++) same[i].subMeshIndex = sub;
            var one = new Mesh { indexFormat = IndexFormat.UInt32 };
            one.CombineMeshes(same, true, true);
            parts[sub] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
        }

        string path = GeneratedDir + "/" + name + ".asset";
        Mesh whole = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (whole == null)
        {
            whole = new Mesh { name = name };
            AssetDatabase.CreateAsset(whole, path);
        }
        whole.Clear();
        whole.indexFormat = IndexFormat.UInt32;
        whole.CombineMeshes(parts, false, false);
        foreach (CombineInstance part in parts) Object.DestroyImmediate(part.mesh);
        EditorUtility.SetDirty(whole);
        return whole;
    }

    // ------------------------------------------------------------------ far away

    // A ring of painted wood beyond the real trees. Only the trees and a snow bank are opaque, so the sky stays.
    private static void BuildBackdrop(Transform group, Site s)
    {
        Material material = FinaleBuilder.Asset("Yard_Backdrop", "Sprites/Default");
        material.mainTexture = BackdropTexture();
        material.SetColor("_Color", Color.white);
        material.renderQueue = 2900;   // before every other see-through thing, so flakes are drawn over it
        EditorUtility.SetDirty(material);

        const int segments = 64;
        const float radius = 44f, bottom = -1f, top = 13f;
        Vector3 centre = new Vector3(s.Walk.center.x, 0f, s.Walk.center.y);
        var mesh = new YardMesh();
        for (int row = 0; row < 2; row++)
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                mesh.Add(centre + new Vector3(Mathf.Sin(a) * radius, row == 0 ? bottom : top, Mathf.Cos(a) * radius),
                    new Vector2(Mathf.PingPong(i / 8f, 1f), row));   // mirrored repeats have no seam
            }
        for (int i = 0; i < segments; i++)
        {
            int a = i, b = a + 1, c = a + segments + 1, d = c + 1;
            mesh.Triangle(0, a, c, b);
            mesh.Triangle(0, b, c, d);
        }
        Mesh ring = mesh.Save("Yard_Backdrop");
        var white = new Color[mesh.Count];   // the sprite shader multiplies by the vertex colour
        for (int i = 0; i < white.Length; i++) white[i] = Color.white;
        ring.colors = white;
        Still(FinaleBuilder.Node("Yard_Backdrop_Ring", group, ring, material));
    }

    // One tile is 34.6 m wide and 14 m high, its foot a metre under the ground.
    private static Texture2D BackdropTexture()
    {
        const float wide = 34.6f, tall = 14f;
        var random = new System.Random(51);
        var trees = new List<Vector4>();   // middle, height, half width, layer
        for (int layer = 0; layer < 2; layer++)
            for (float at = 0f; at < wide; at += FinaleBuilder.Range(random, 0.8f, 2.3f))
            {
                float height = layer == 0 ? FinaleBuilder.Range(random, 6f, 11.5f) : FinaleBuilder.Range(random, 3.2f, 7.5f);
                trees.Add(new Vector4(at, height, height * FinaleBuilder.Range(random, 0.15f, 0.22f), layer));
            }

        Color back = new Color(0.027f, 0.037f, 0.062f), front = new Color(0.016f, 0.023f, 0.038f), bank = new Color(0.034f, 0.048f, 0.08f);
        return FinaleBuilder.Paint("Yard_Backdrop", 1024, 384, (u, v) =>
        {
            float x = u * wide, y = v * tall - 1f;
            Color colour = back;
            colour.a = 0f;
            foreach (Vector4 tree in trees)
            {
                if (y > tree.y) continue;
                float reach = tree.z * (1f - Mathf.Max(y, 0f) / tree.y) * (1.3f - 0.6f * Mathf.Repeat(y * 1.35f + tree.x, 1f));
                float cover = Mathf.Clamp01((reach - Mathf.Abs(x - tree.x)) / 0.06f);
                if (cover <= 0f) continue;
                colour = Color.Lerp(colour, tree.w < 0.5f ? back : front, cover);
                colour.a = Mathf.Max(colour.a, cover);
            }
            float drift = 0.5f + 0.9f * Mathf.PerlinNoise(x * 0.3f, 3f);
            float snow = Mathf.Clamp01((drift - y) / 0.25f);
            colour = Color.Lerp(colour, bank, snow);
            colour.a = Mathf.Max(colour.a, snow) * (1f - FinaleBuilder.Ease(6.5f, 12f, y));   // fades out upward
            return colour;
        });
    }

    // ------------------------------------------------------------------ across the valley

    // The far scenery takes no light and no fog (at this distance the storm's fog would wipe it out), so its colours
    // carry the haze themselves. They are linear: vertex colours are not gamma converted.
    private static readonly Color StormFoot = new Color(0.0120f, 0.0170f, 0.0310f, 1f);
    private static readonly Color StormMiddle = new Color(0.0085f, 0.0125f, 0.0240f, 0.8f);
    private static readonly Color StormTop = new Color(0.0040f, 0.0060f, 0.0120f, 0f);
    private static readonly Color Murk = new Color(0.0040f, 0.0058f, 0.0112f, 1f);       // where the ridges stand in the fog
    private static readonly Color FarRock = new Color(0.0046f, 0.0068f, 0.0135f, 1f);
    private static readonly Color FarSnow = new Color(0.0160f, 0.0225f, 0.0410f, 1f);
    private static readonly Color NearRock = new Color(0.0017f, 0.0026f, 0.0054f, 1f);
    private static readonly Color HouseWall = new Color(0.0010f, 0.0014f, 0.0028f, 1f);
    private static readonly Color RoofSnow = new Color(0.0160f, 0.0220f, 0.0400f, 1f);
    private static readonly Color RoofShade = new Color(0.0085f, 0.0125f, 0.0245f, 1f);
    private static readonly Color HillTop = new Color(0.0040f, 0.0058f, 0.0110f, 1f);
    private static readonly Color HillFoot = new Color(0.0015f, 0.0022f, 0.0044f, 1f);
    private static readonly Color Amber = new Color(0.30f, 0.13f, 0.028f, 1f);
    private static readonly Color DimAmber = new Color(0.16f, 0.07f, 0.017f, 1f);

    // Flat shapes coloured by their corners, drawn in the order they are added.
    private sealed class Painted
    {
        private readonly YardMesh _mesh = new YardMesh();
        private readonly List<Color> _colours = new List<Color>();

        public int Count => _mesh.Count;

        public int Add(Vector3 p, Color colour)
        {
            _colours.Add(colour);
            return _mesh.Add(p, Vector2.zero, Vector3.up);
        }

        public void Triangle(int a, int b, int c) => _mesh.Triangle(0, a, b, c);

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color colour) => Triangle(Add(a, colour), Add(b, colour), Add(c, colour));

        // Corners in order round the shape; a and b take "low", c and d "high".
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high)
        {
            int i = Add(a, low);
            Add(b, low);
            Add(c, high);
            Add(d, high);
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        public Mesh Save(string name)
        {
            Mesh mesh = _mesh.Save(name);
            mesh.colors = _colours.ToArray();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    // Sprites/Default: unlit, without fog, both sides, depth tested but not written.
    private static Material Distant(string name, int queue)
    {
        Material m = FinaleBuilder.Asset(name, "Sprites/Default");
        m.SetColor("_Color", Color.white);
        m.renderQueue = queue;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Storm glow and two steep ridges of the eastern Black Sea mountains, painted back to front.
    private static void BuildRidges(Transform group, Site s)
    {
        var paint = new Painted();
        Vector3 centre = new Vector3(s.Walk.center.x, 0f, s.Walk.center.y);

        Curtain(paint, centre, 72f, 64,
            (angle, row) => row == 0 ? -1f : row == 1 ? 17f : 40f,
            (angle, row) => row == 0 ? StormFoot : row == 1 ? StormMiddle : StormTop);

        Curtain(paint, centre, 68f, 144,
            (angle, row) => row == 0 ? -1f : Crest(angle, 11f, 14f, 30f) * (row == 1 ? 0.62f : 1f),
            (angle, row) =>
            {
                if (row == 0) return Murk;
                if (row == 1)
                {
                    Color flank = FarRock * (0.85f + 0.3f * Mathf.PerlinNoise(angle * 9f + 4f, 2f));   // gullies and spurs
                    flank.a = 1f;
                    return flank;
                }
                Color crest = Color.Lerp(FarRock, FarSnow, Mathf.Clamp01((Crest(angle, 11f, 14f, 30f) - 18f) / 8f));
                crest.a = 0.85f;   // the summits are half lost in the storm
                return crest;
            });

        Curtain(paint, centre, 58f, 144,
            (angle, row) => row == 0 ? -1f : Crest(angle, 47f, 7f, 19f) * (row == 1 ? 0.6f : 1f),
            (angle, row) =>
            {
                if (row == 0) return Murk;
                Color rock = NearRock * (0.75f + 0.5f * Mathf.PerlinNoise(angle * 13f + row, 7f));
                rock.a = row == 1 ? 1f : 0.93f;
                return rock;
            });

        Still(FinaleBuilder.Node("Yard_Ridges_Curtain", group, paint.Save("Yard_Ridges"), Distant("Yard_Distant_Ridges", 2850)));
    }

    // A ridge line round the whole horizon: sharp summits where the noise folds, spurs and teeth between.
    private static float Crest(float angle, float seed, float low, float high)
    {
        float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
        float Fold(float scale, float shift) =>
            Mathf.Clamp01(1f - Mathf.Abs(Mathf.PerlinNoise(x * scale + seed + shift, z * scale + seed + shift) - 0.5f) * 3.2f);
        float summit = Fold(2.4f, 0f), spur = Fold(6.3f, 9f);
        float tooth = Mathf.PerlinNoise(x * 19f + seed, z * 19f + seed) - 0.5f;
        return low + (high - low) * Mathf.Clamp01(summit * summit * 0.75f + spur * 0.28f - 0.03f) + tooth * 2.2f;
    }

    // A standing ring in three rows, seen from inside.
    private static void Curtain(Painted paint, Vector3 centre, float radius, int segments,
        System.Func<float, int, float> height, System.Func<float, int, Color> colour)
    {
        const int rows = 3;
        int first = paint.Count;
        for (int i = 0; i <= segments; i++)
        {
            float angle = (i % segments) * Mathf.PI * 2f / segments;
            for (int row = 0; row < rows; row++)
                paint.Add(centre + new Vector3(Mathf.Sin(angle) * radius, height(angle, row), Mathf.Cos(angle) * radius), colour(angle, row));
        }
        for (int i = 0; i < segments; i++)
            for (int row = 0; row + 1 < rows; row++)
            {
                int low = first + i * rows + row, next = low + rows;
                paint.Triangle(low, low + 1, next);
                paint.Triangle(next, low + 1, next + 1);
            }
    }

    // The far windows become a village: each pair of small dim panes in a dark low house under a snowy gable roof,
    // just inside the painted wood, on a shoulder of the hill opposite.
    private static void BuildVillage(Transform group, Transform exterior, Site s)
    {
        const float radius = 42.5f;
        Vector3 centre = new Vector3(s.Walk.center.x, 0f, s.Walk.center.y);
        var paint = new Painted();
        var random = new System.Random(131);
        for (int i = 0; i < 6; i++)
        {
            Transform old = exterior.Find("VillageWindow" + i);
            if (old == null || !old.TryGetComponent(out MeshRenderer renderer)) continue;
            Vector3 away = new Vector3(old.position.x - centre.x, 0f, old.position.z - centre.z);
            if (away.sqrMagnitude < 1f) continue;
            float window = old.position.y * Mathf.Min(1f, radius / away.magnitude);
            away.Normalize();
            renderer.enabled = false;

            // A dark neighbour a little higher up beside every other one.
            if (i % 2 == 0)
            {
                Vector3 beside = Quaternion.Euler(0f, i == 2 ? -8f : 8f, 0f) * away;
                FarHouse(paint, centre + beside * (radius + 0.5f), beside, window + 1.1f, i % 4 != 0, false, Amber, random);
            }
            FarHouse(paint, centre + away * radius, away, window, i % 3 != 1, true, i % 3 == 2 ? DimAmber : Amber, random);
        }
        if (paint.Count > 0)
            Still(FinaleBuilder.Node("Yard_Village_Houses", group, paint.Save("Yard_Village"), Distant("Yard_Distant_Village", 2910)));
    }

    // "window" is the height of the panes; "gableEnd" turns the house so that its gable faces the yard.
    private static void FarHouse(Painted paint, Vector3 at, Vector3 away, float window, bool gableEnd, bool lit, Color light,
        System.Random random)
    {
        Vector3 right = Vector3.Cross(Vector3.up, away);
        Vector3 P(float x, float y) => at + right * x + Vector3.up * y;
        float half = FinaleBuilder.Range(random, 1.4f, 1.9f), foot = window - 0.65f, top = foot + 1.35f, ridge = top + 0.85f;

        paint.Quad(P(-half * 3f, -0.5f), P(half * 3f, -0.5f), P(half * 1.3f, foot), P(-half * 1.3f, foot), HillFoot, HillTop);
        paint.Quad(P(-half, foot), P(half, foot), P(half, top), P(-half, top), HouseWall, HouseWall);
        if (gableEnd)
        {
            paint.Triangle(P(-half, top), P(half, top), P(0f, ridge), HouseWall);
            foreach (float side in new[] { -1f, 1f })
                paint.Quad(P(side * (half + 0.3f), top - 0.16f), P(0f, ridge), P(0f, ridge + 0.24f), P(side * (half + 0.3f), top + 0.05f),
                    RoofShade, RoofSnow);
        }
        else
        {
            paint.Quad(P(-half - 0.3f, top - 0.08f), P(half + 0.3f, top - 0.08f), P(half - 0.25f, ridge), P(-half + 0.25f, ridge),
                RoofShade, RoofSnow);
            paint.Quad(P(half * 0.4f, ridge - 0.05f), P(half * 0.4f + 0.26f, ridge - 0.05f), P(half * 0.4f + 0.26f, ridge + 0.32f),
                P(half * 0.4f, ridge + 0.32f), HouseWall, HouseWall);
        }
        if (!lit) return;
        foreach (float x in new[] { -0.45f, 0.45f })   // two panes of 0.24 x 0.18 m
            paint.Quad(P(x - 0.12f, window - 0.09f), P(x + 0.12f, window - 0.09f), P(x + 0.12f, window + 0.09f), P(x - 0.12f, window + 0.09f),
                light, light);
    }

    // ------------------------------------------------------------------ small helpers

    private static Transform Child(Transform parent, string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static void Still(GameObject go) =>
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

    // Static, and it throws the moon's shadow.
    private static void Shadowed(GameObject go)
    {
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        Still(go);
    }

    private static void Lit(Transform group, string name, YardMesh mesh, Transform probeAnchor, Material material)
    {
        if (mesh.Count == 0) return;
        GameObject go = FinaleBuilder.Node(name, group, mesh.Save(name), material);
        go.GetComponent<MeshRenderer>().probeAnchor = probeAnchor;
        Still(go);
    }

    private static void EnsureFolders()
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder(GeneratedDir);
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Textures");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Materials");
    }
}
