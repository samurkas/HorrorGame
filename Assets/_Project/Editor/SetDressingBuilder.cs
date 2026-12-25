using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>
/// Dresses the empty rooms like a lived-in, neglected mountain village house: braids and sacks in the pantry, firewood
/// and chains in the barn, coats that read as a person, shoes by the door, shapes under sheets in the attic.
/// Everything hangs under one "SetDressing" root at world scale, outside HouseRoot, and is rebuilt on every run.
/// Every piece is tested against colliders, meshes, interactables, doorways and figure corners before it is kept.
/// Positions are plan metres (HouseMap), sizes are world metres. Menu: Zemheri/Build/Set Dressing.
/// Meshes, materials and textures are in SetDressingBuilder.Meshes.cs.
/// </summary>
public static partial class SetDressingBuilder
{
    private const string RootName = "SetDressing";
    private const int Seed = 1985;

    private const float InteractableClearance = 0.35f;
    private const float DoorClearance = 1.1f;
    private const float CornerClearance = 0.6f;
    private const float HideClearance = 0.9f;
    private const float LaneDepth = 0.58f;        // floor things reach at most this far out from a wall (0.55 + slack)
    private const float HeadRoom = 2.05f;         // hanging things stay above this
    private const float WallGap = 0.004f;

    private enum Side { South, North, West, East }
    private enum Mode { Floor, Wall, Hang, Free }

    [Flags]
    private enum Rule
    {
        None = 0,
        Solid = 1,          // one BoxCollider on the root
        DoorExempt = 2,     // meant to be at a doorway (shoes, horseshoe); the opening itself stays clear by position
        NoShadow = 4,
        Unchecked = 8,      // cobwebs and floor scatter
    }

    private struct Spot
    {
        public Mode Mode;
        public HouseRoom Room;
        public Side Side;
        public float Along;       // plan metres along the wall (x for south/north, z for west/east)
        public float Height;      // plan metres above the room floor (wall pieces)
        public float Gap;         // world metres between the wall face and the back of the piece
        public float Yaw;         // extra turn, degrees
        public Vector3 Plan;      // hang / free pieces
    }

    // Inner wall faces, floor and ceiling underside in plan metres.
    private struct Faces
    {
        public float MinX, MaxX, MinZ, MaxZ, Floor, Ceiling;
        public Faces(float x0, float x1, float z0, float z1, float floor, float ceiling)
        {
            MinX = x0; MaxX = x1; MinZ = z0; MaxZ = z1; Floor = floor; Ceiling = ceiling;
        }
    }

    private struct Named
    {
        public Bounds Bounds;
        public string Name;
        public bool IsDoor;
    }

    private static Transform _root;
    private static System.Random _rng;
    private static int _placed;
    private static readonly List<string> Skipped = new List<string>();
    private static readonly List<Named> Obstacles = new List<Named>();
    private static readonly List<Named> Interactables = new List<Named>();
    private static readonly List<Named> OwnPieces = new List<Named>();
    private static readonly List<Named> KeepOut = new List<Named>();
    private static readonly List<Vector3> DoorPoints = new List<Vector3>();
    private static readonly List<Vector3> Corners = new List<Vector3>();
    private static readonly List<Vector3> HideFronts = new List<Vector3>();

    [MenuItem("Zemheri/Build/Set Dressing")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        if (GameObject.Find("HouseRoot") == null) { Debug.LogWarning("[Zemheri] Set dressing: open the house scene first."); return; }

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t != null && t.name == RootName) Object.DestroyImmediate(t.gameObject);

        _rng = new System.Random(Seed);
        _placed = 0;
        Skipped.Clear();
        OwnPieces.Clear();
        PrepareMaterials();
        Survey();
        _root = new GameObject(RootName).transform;

        Living();
        Kitchen();
        Corridor();
        Bedroom();
        Pantry();
        Barn();
        Cellar();
        Attic();
        Grandfather();
        PantryShelfStock();
        // Last, so that nothing above is tested against them.
        Skirting();
        Curtains();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(_root.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        string names = Skipped.Count > 0 ? " (" + string.Join("; ", Skipped) + ")" : string.Empty;
        Debug.Log("[Zemheri] Set dressing: " + _placed + " objects, " + Skipped.Count + " skipped" + names + ", " + CountTriangles() + " triangles");
    }

    // ------------------------------------------------------------------ rooms

    private static void Living()
    {
        // Just east of the front door: the leaf opens outward and the doorway (x 2.5..3.5) stays clear.
        OnFloor("Living_Shoes", ShoeRow, HouseRoom.Living, Side.South, 4.06f, Rule.DoorExempt);
        Web("Living_Web", HouseRoom.Living, 1, 1, 0.6f);
    }

    private static void Kitchen()
    {
        const float beam = 2.38f;   // underside of the ceiling beams
        Hang("Kitchen_Peppers", t => Braid(t, Produce.Pepper, 0.78f), HouseRoom.Kitchen, 10.9f, beam, 3.5f);
        Hang("Kitchen_Onions", t => Braid(t, Produce.Onion, 0.66f), HouseRoom.Kitchen, 11.4f, beam, 3.5f);
        Hang("Kitchen_Garlic", t => Braid(t, Produce.Garlic, 0.6f), HouseRoom.Kitchen, 6.45f, beam, 1.5f);
        OnWall("Kitchen_Horseshoe", Horseshoe, HouseRoom.Kitchen, Side.South, 11f, 2.34f, Rule.DoorExempt);
        OnWall("Kitchen_PlateRack", PlateRack, HouseRoom.Kitchen, Side.North, 7.27f, 1.42f);
        Web("Kitchen_Web", HouseRoom.Kitchen, 1, 1, 0.55f);
    }

    private static void Corridor()
    {
        // Nail height 1.42 plan: collar and scarf at head height, hem at the knees, boots below. Reads as somebody waiting.
        OnWall("Corridor_CoatAndScarf", t => Coat(t, true), HouseRoom.Corridor, Side.South, 7.55f, 1.42f);
        OnFloor("Corridor_Boots", t => ShoePairPiece(t, 0.29f, 0.26f, ShoeRubber), HouseRoom.Corridor, Side.South, 7.55f);
        OnWall("Corridor_Headscarf", Headscarf, HouseRoom.Corridor, Side.North, 3.7f, 1.5f);
        OnFloor("Corridor_Kilim", RolledKilim, HouseRoom.Corridor, Side.North, 1.4f, Rule.Solid);
        OnFloor("Corridor_Basket", t => Model(t, "wicker_basket_01", 0.42f, false), HouseRoom.Corridor, Side.South, 1.45f, Rule.Solid);
        OnWall("Corridor_Lantern", WallLantern, HouseRoom.Corridor, Side.East, 6f, 1.7f);
        Web("Corridor_Web_W", HouseRoom.Corridor, -1, 1, 0.6f);
        Web("Corridor_Web_E", HouseRoom.Corridor, 1, -1, 0.65f);
    }

    private static void Bedroom()
    {
        OnWall("Bedroom_Coat", t => Coat(t, false), HouseRoom.Bedroom, Side.East, 9.6f, 1.45f);
        OnWall("Bedroom_Saddlebag", Saddlebag, HouseRoom.Bedroom, Side.West, 8.12f, 1.55f);
        OnFloor("Bedroom_Basket", t => Model(t, "wicker_basket_01", 0.38f, false), HouseRoom.Bedroom, Side.West, 8.3f, Rule.Solid);
        OnFloor("Bedroom_Slippers", t => ShoePairPiece(t, 0.25f, 0f, ShoeLeather), HouseRoom.Bedroom, Side.West, 8.66f);
        Web("Bedroom_Web", HouseRoom.Bedroom, -1, -1, 0.6f);
    }

    private static void Pantry()
    {
        const float beam = 2.38f;
        Hang("Pantry_Peppers_A", t => Braid(t, Produce.Pepper, 0.86f), HouseRoom.Pantry, 5.5f, beam, 9f);
        Hang("Pantry_Garlic", t => Braid(t, Produce.Garlic, 0.7f), HouseRoom.Pantry, 5.95f, beam, 9.04f);
        Hang("Pantry_Peppers_B", t => Braid(t, Produce.Pepper, 0.7f), HouseRoom.Pantry, 6.25f, beam, 8.96f);
        Hang("Pantry_Onions", t => Braid(t, Produce.Onion, 0.8f), HouseRoom.Pantry, 7.55f, beam, 9f);

        // Under the low shelf, where nothing on the shelves is hidden.
        OnFloor("Pantry_Sack_A", t => Sack(t, 0.56f, 0.46f, 0.36f, 0.08f), HouseRoom.Pantry, Side.East, 8.35f, Rule.Solid);
        OnFloor("Pantry_Sack_B", t => Sack(t, 0.62f, 0.5f, 0.38f, -0.1f), HouseRoom.Pantry, Side.East, 8.82f, Rule.Solid);
        OnFloor("Pantry_Sack_C", t => Sack(t, 0.44f, 0.48f, 0.4f, 0.14f), HouseRoom.Pantry, Side.East, 9.3f, Rule.Solid);
        OnFloor("Pantry_Sack_D", t => Sack(t, 0.62f, 0.46f, 0.36f, 0.1f), HouseRoom.Pantry, Side.West, 8.34f, Rule.Solid);
        OnFloor("Pantry_BrassPot", t => Model(t, "brass_pot_01", 0.34f, false), HouseRoom.Pantry, Side.East, 9.75f);
        OnWall("Pantry_Sieve", Sieve, HouseRoom.Pantry, Side.West, 8.9f, 1.75f);
        OnWall("Pantry_ShelfPeppers", t => Braid(t, Produce.Pepper, 0.55f), HouseRoom.Pantry, Side.North, 7.55f, 1.6f);
        Web("Pantry_Web", HouseRoom.Pantry, -1, 1, 0.55f);
    }

    private static void Barn()
    {
        OnFloor("Barn_Firewood", WoodStack, HouseRoom.Barn, Side.North, 7.75f, Rule.Solid);
        OnFloor("Barn_Sack_A", t => Sack(t, 0.7f, 0.48f, 0.4f, 0.08f), HouseRoom.Barn, Side.North, 9.5f, Rule.Solid);
        OnFloor("Barn_Sack_B", t => Sack(t, 0.52f, 0.48f, 0.42f, -0.16f), HouseRoom.Barn, Side.West, -0.95f, Rule.Solid);   // not beside the door: the way past the cellar stair is narrow
        OnFloor("Barn_Pitchfork", Pitchfork, HouseRoom.Barn, Side.South, 7.3f);

        OnWall("Barn_Chain_Corner", t => Chain(t, 1.35f), HouseRoom.Barn, Side.South, 6.95f, 1.9f);
        OnWall("Barn_Chain_Trough", t => Chain(t, 1.42f), HouseRoom.Barn, Side.South, 8.25f, 1.85f);
        OnWall("Barn_Rope_South", RopeCoil, HouseRoom.Barn, Side.South, 9.55f, 1.7f);
        OnWall("Barn_Rope_East", RopeCoil, HouseRoom.Barn, Side.East, -1.9f, 1.65f);
        OnWall("Barn_Lantern", WallLantern, HouseRoom.Barn, Side.East, -3.4f, 1.4f);
        OnWall("Barn_Sieve", Sieve, HouseRoom.Barn, Side.West, -2.6f, 1.95f);

        Scatter("Barn_Straw_A", t => Straw(t, 0.6f, 110), HouseRoom.Barn, 7.6f, -1.35f);
        Scatter("Barn_Straw_B", t => Straw(t, 0.5f, 80), HouseRoom.Barn, 9.35f, -3.6f);
        Scatter("Barn_Straw_C", t => Straw(t, 0.55f, 90), HouseRoom.Barn, 7.5f, -3.6f);
        Scatter("Barn_Dirt_A", t => Dirt(t, 0.55f), HouseRoom.Barn, 9.3f, -2.0f);
        Scatter("Barn_Dirt_B", t => Dirt(t, 0.45f), HouseRoom.Barn, 9.85f, -0.95f);

        Web("Barn_Web_SW", HouseRoom.Barn, -1, -1, 0.75f);
        Web("Barn_Web_NE", HouseRoom.Barn, 1, 1, 0.7f);
    }

    private static void Cellar()
    {
        OnFloor("Cellar_Barrel_W", t => SingleBarrel(t, 0.7f), HouseRoom.Cellar, Side.West, -2.65f, Rule.Solid);
        OnFloor("Cellar_Barrel_N", t => SingleBarrel(t, 0.66f), HouseRoom.Cellar, Side.North, 8.0f, Rule.Solid);
        OnFloor("Cellar_Crate", t => Model(t, "wooden_crate_01", 0.5f, false), HouseRoom.Cellar, Side.North, 8.65f, Rule.Solid);
        OnFloor("Cellar_Sack", t => Sack(t, 0.6f, 0.46f, 0.4f, -0.12f), HouseRoom.Cellar, Side.North, 9.35f, Rule.Solid);
        OnFloor("Cellar_Shelves", t => Model(t, "painted_wooden_shelves", 1.55f, true), HouseRoom.Cellar, Side.South, 7.95f, Rule.Solid);
        OnWall("Cellar_Rope", RopeCoil, HouseRoom.Cellar, Side.North, 7.45f, 1.6f);
        Hang("Cellar_Chain", t => Chain(t, 0.9f), HouseRoom.Cellar, 6.5f, -0.2f, -2.25f);

        Scatter("Cellar_Dirt_A", t => Dirt(t, 0.6f), HouseRoom.Cellar, 8.3f, -2.1f);
        Scatter("Cellar_Dirt_B", t => Dirt(t, 0.45f), HouseRoom.Cellar, 6.9f, -2.7f);
        Web("Cellar_Web", HouseRoom.Cellar, -1, 1, 0.8f);
    }

    private static void Attic()
    {
        // The player comes up at the east end facing west: the seated shape waits at the far end, past the candle.
        OnFloor("Attic_SheetedSitter", SheetedSitter, HouseRoom.Attic, Side.West, 6.38f, Rule.Solid);
        OnFloor("Attic_SheetedChest", SheetedChest, HouseRoom.Attic, Side.South, 5.25f, Rule.Solid);
        OnFloor("Attic_SheetedTall", SheetedTall, HouseRoom.Attic, Side.North, 5.55f, Rule.Solid);
        OnFloor("Attic_RawWool", WoolPile, HouseRoom.Attic, Side.North, 3.6f);
        OnFloor("Attic_Spindle", Spindle, HouseRoom.Attic, Side.North, 4.3f);
        OnFloor("Attic_Kilim", RolledKilim, HouseRoom.Attic, Side.South, 6.45f, Rule.Solid);
        OnFloor("Attic_Crate", t => Model(t, "wooden_crate_02", 0.52f, false), HouseRoom.Attic, Side.South, 4.3f, Rule.Solid);
        OnFloor("Attic_Lantern", t => Model(t, "Lantern_01", 0.34f, true), HouseRoom.Attic, Side.North, 6.75f);
        OnFloor("Attic_Bucket", t => Model(t, "wooden_bucket_01", 0.36f, false), HouseRoom.Attic, Side.South, 7.6f, Rule.Solid);
        Web("Attic_Web", HouseRoom.Attic, -1, 1, 0.45f);
    }

    // What the old man kept by him. The south wall is bare on both sides of the door.
    private static void Grandfather()
    {
        OnWall("Grandfather_Kilim", WallKilim, HouseRoom.Grandfather, Side.East, 9.6f, 2.05f);   // over the bed
        OnWall("Grandfather_Calendar", Calendar, HouseRoom.Grandfather, Side.South, 10.95f, 1.4f, Rule.DoorExempt);
        OnWall("Grandfather_Shelf", RadioShelf, HouseRoom.Grandfather, Side.West, 8.8f, 1.45f);
        OnFloor("Grandfather_Stick", WalkingStick, HouseRoom.Grandfather, Side.South, 11.72f);
    }

    // Jars, oil tins and folded cloth on the painted shelf that ModelDecorBuilder stood against the pantry's north wall.
    private static void PantryShelfStock()
    {
        Vector3 spot = HouseMap.ToWorld(new Vector3(7.05f, 0f, 10.55f));
        Transform shelf = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name != "painted_wooden_shelves" || t.IsChildOf(_root) || t.GetComponentInChildren<Renderer>() == null) continue;
            Vector3 c = RenderBounds(t.gameObject).center;
            if (new Vector2(c.x - spot.x, c.z - spot.z).magnitude < 0.8f) shelf = t;
        }
        List<Bounds> boards = shelf != null ? Boards(shelf, spot.y) : new List<Bounds>();
        if (boards.Count == 0)
        {
            Skipped.Add("Pantry shelf stock: no shelf boards found");
            return;
        }

        Action<Transform, float, float, float>[] stock = { Jars, OilTins, FoldedCloth };
        string[] names = { "Pantry_Jars", "Pantry_OilTins", "Pantry_FoldedCloth" };
        for (int i = 0; i < stock.Length && i < boards.Count; i++)
        {
            Bounds board = boards[i];
            float clearance = i == 0 ? 0.3f : boards[i - 1].center.y - board.center.y - 0.035f;
            Action<Transform, float, float, float> make = stock[i];
            Fixed(names[i], t => make(t, board.size.x, board.size.z, clearance),
                new Vector3(board.center.x, board.center.y + 0.002f, board.center.z), Quaternion.Euler(0f, 180f, 0f), Rule.None);
        }
    }

    // The flat tops of a piece of furniture, highest first: each Bounds has its height as centre.y and its extent in x, z.
    private static List<Bounds> Boards(Transform furniture, float floor)
    {
        const float step = 0.02f;
        SortedDictionary<int, float> area = new SortedDictionary<int, float>();
        Dictionary<int, Bounds> span = new Dictionary<int, Bounds>();
        foreach (MeshFilter f in furniture.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Vector3[] v = f.sharedMesh.vertices;
            int[] triangles = f.sharedMesh.triangles;
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector3 a = f.transform.TransformPoint(v[triangles[i]]), b = f.transform.TransformPoint(v[triangles[i + 1]]),
                    c = f.transform.TransformPoint(v[triangles[i + 2]]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float size = cross.magnitude;
                if (size < 1e-7f || Mathf.Abs(cross.y) < size * 0.95f) continue;
                int level = Mathf.RoundToInt((a.y + b.y + c.y) / 3f / step);
                Bounds box = new Bounds(a, Vector3.zero);
                box.Encapsulate(b);
                box.Encapsulate(c);
                if (area.ContainsKey(level))
                {
                    area[level] += size * 0.5f;
                    box.Encapsulate(span[level]);
                }
                else area[level] = size * 0.5f;
                span[level] = box;
            }
        }

        // Top and underside of one board are one board: keep the upper face.
        List<int> levels = new List<int>(area.Keys);
        levels.Reverse();
        List<Bounds> tops = new List<Bounds>();
        List<float> areas = new List<float>();
        float largest = 0f;
        foreach (int level in levels)
        {
            float y = level * step;
            if (tops.Count > 0 && tops[tops.Count - 1].center.y - y < 0.07f)
            {
                areas[areas.Count - 1] += area[level];
            }
            else
            {
                Bounds s = span[level];
                tops.Add(new Bounds(new Vector3(s.center.x, y, s.center.z), new Vector3(s.size.x, 0f, s.size.z)));
                areas.Add(area[level]);
            }
            largest = Mathf.Max(largest, areas[areas.Count - 1]);
        }
        List<Bounds> boards = new List<Bounds>();
        for (int i = 0; i < tops.Count; i++)
            if (areas[i] >= largest * 0.4f && tops[i].center.y > floor + 0.04f && tops[i].center.y < floor + 1.7f && tops[i].size.x > 0.15f)
                boards.Add(tops[i]);
        return boards;
    }

    // Dark boards along the foot of the inner walls, broken at every door and archway (plan metres).
    private static void Skirting()
    {
        SkirtingRoom("Living", HouseRoom.Living,
            new[] { 0.1f, 2.47f, 3.53f, 5.9f }, new[] { 0.1f, 2.47f, 3.53f, 5.9f }, new[] { 0.1f, 4.9f }, new[] { 0.1f, 1.97f, 3.03f, 4.9f });
        SkirtingRoom("Kitchen", HouseRoom.Kitchen,
            new[] { 6.1f, 10.47f, 11.53f, 11.9f }, new[] { 6.1f, 8.47f, 9.53f, 11.9f }, new[] { 0.1f, 1.97f, 3.03f, 4.9f }, new[] { 0.1f, 4.9f });
        SkirtingRoom("Corridor", HouseRoom.Corridor,
            new[] { 0.1f, 2.47f, 3.53f, 8.47f, 9.53f, 11.9f }, new[] { 0.1f, 1.97f, 3.03f, 6.22f, 7.28f, 9.72f, 10.78f, 11.9f },
            new[] { 5.1f, 5.47f, 6.53f, 6.9f }, new[] { 5.1f, 6.9f });
        SkirtingRoom("Bedroom", HouseRoom.Bedroom,
            new[] { 0.1f, 1.97f, 3.03f, 4.9f }, new[] { 0.1f, 4.9f }, new[] { 7.1f, 10.9f }, new[] { 7.1f, 10.9f });
        SkirtingRoom("Pantry", HouseRoom.Pantry,
            new[] { 5.1f, 6.22f, 7.28f, 8.4f }, new[] { 5.1f, 8.4f }, new[] { 7.1f, 10.9f }, new[] { 7.1f, 10.9f });
        SkirtingRoom("Grandfather", HouseRoom.Grandfather,
            new[] { 8.6f, 9.72f, 10.78f, 11.9f }, new[] { 8.6f, 11.9f }, new[] { 7.1f, 10.9f }, new[] { 7.1f, 10.9f });
    }

    // Each array holds from-to pairs along its wall.
    private static void SkirtingRoom(string name, HouseRoom room, float[] south, float[] north, float[] west, float[] east)
    {
        const float height = 0.11f, depth = 0.018f;
        Faces f = FacesOf(room);
        Fixed("Skirting_" + name, root =>
        {
            Shape s = new Shape();
            void Run(Vector3 from, Vector3 to, Vector3 inward)
            {
                Vector3 a = HouseMap.ToWorld(from), b = HouseMap.ToWorld(to);
                Vector3 along = b - a;
                s.Plank((a + b) * 0.5f + inward * (depth * 0.5f) + Vector3.up * (height * 0.5f),
                    new Vector3(Mathf.Abs(along.x) + Mathf.Abs(inward.x) * depth, height, Mathf.Abs(along.z) + Mathf.Abs(inward.z) * depth), 0);
            }
            // The runs along z stop short of the runs along x, so that no two boards share a face in a corner.
            float Short(float z) => Mathf.Clamp(z, f.MinZ + depth / HouseScaler.Factor, f.MaxZ - depth / HouseScaler.Factor);
            for (int i = 0; i + 1 < south.Length; i += 2) Run(new Vector3(south[i], f.Floor, f.MinZ), new Vector3(south[i + 1], f.Floor, f.MinZ), Vector3.forward);
            for (int i = 0; i + 1 < north.Length; i += 2) Run(new Vector3(north[i], f.Floor, f.MaxZ), new Vector3(north[i + 1], f.Floor, f.MaxZ), Vector3.back);
            for (int i = 0; i + 1 < west.Length; i += 2) Run(new Vector3(f.MinX, f.Floor, Short(west[i])), new Vector3(f.MinX, f.Floor, Short(west[i + 1])), Vector3.right);
            for (int i = 0; i + 1 < east.Length; i += 2) Run(new Vector3(f.MaxX, f.Floor, Short(east[i])), new Vector3(f.MaxX, f.Floor, Short(east[i + 1])), Vector3.left);
            Part(root, "", s, _darkWood);
        }, Vector3.zero, Quaternion.identity, Rule.NoShadow);
    }

    // Open curtains at the living room's two windows and at those of the bedroom and Grandfather's room.
    private static void Curtains()
    {
        Pair("Curtain_LivingWest", new Vector3(1.3f, 0f, 0.1f), 0f);
        Pair("Curtain_LivingEast", new Vector3(4.8f, 0f, 0.1f), 0f);
        Pair("Curtain_Bedroom", new Vector3(2.5f, 0f, 10.9f), 180f);
        Pair("Curtain_Grandfather", new Vector3(10.25f, 0f, 10.9f), 180f);

        void Pair(string name, Vector3 plan, float yaw) =>
            Fixed(name, CurtainPair, HouseMap.ToWorld(plan), Quaternion.Euler(0f, yaw, 0f), Rule.None);
    }

    // ------------------------------------------------------------------ placing

    // A piece whose place is known beforehand (on a shelf, along a wall): built, set there and not tested.
    private static void Fixed(string name, Action<Transform> make, Vector3 world, Quaternion turn, Rule rule)
    {
        GameObject go = null;
        try
        {
            go = new GameObject("Dress_" + name);
            go.transform.SetParent(_root, false);
            make(go.transform);
            go.transform.SetPositionAndRotation(world, turn);
            Bounds b = RenderBounds(go);
            Finish(go, b, b, rule | Rule.Unchecked);
        }
        catch (Exception e)
        {
            if (go != null) Object.DestroyImmediate(go);
            Skipped.Add(name + ": error");
            Debug.LogWarning("[Zemheri] Set dressing: " + name + " failed: " + e);
        }
    }

    private static void OnFloor(string name, Action<Transform> make, HouseRoom room, Side side, float along, Rule rule = Rule.None)
    {
        Spot s = new Spot { Mode = Mode.Floor, Room = room, Side = side, Along = along, Gap = 0.015f, Yaw = Range(-3f, 3f) };
        Piece(name, make, s, rule);
    }

    private static void OnWall(string name, Action<Transform> make, HouseRoom room, Side side, float along, float height, Rule rule = Rule.None)
    {
        Spot s = new Spot { Mode = Mode.Wall, Room = room, Side = side, Along = along, Height = height, Gap = WallGap };
        Piece(name, make, s, rule);
    }

    private static void Hang(string name, Action<Transform> make, HouseRoom room, float x, float y, float z)
    {
        Spot s = new Spot { Mode = Mode.Hang, Room = room, Plan = new Vector3(x, y, z), Yaw = Range(0f, 360f) };
        Piece(name, make, s, Rule.None);
    }

    private static void Scatter(string name, Action<Transform> make, HouseRoom room, float x, float z)
    {
        Spot s = new Spot { Mode = Mode.Free, Room = room, Plan = new Vector3(x, FacesOf(room).Floor, z), Yaw = Range(0f, 360f) };
        Piece(name, make, s, Rule.Unchecked | Rule.NoShadow);
    }

    // signX / signZ: which corner of the room (-1 the low side, +1 the high side).
    private static void Web(string name, HouseRoom room, int signX, int signZ, float size)
    {
        Faces f = FacesOf(room);
        Spot s = new Spot { Mode = Mode.Free, Room = room, Plan = new Vector3(signX < 0 ? f.MinX : f.MaxX, f.Ceiling, signZ < 0 ? f.MinZ : f.MaxZ) };
        Piece(name, t => Cobweb(t, new Vector3(-signX, 0f, 0f), new Vector3(0f, 0f, -signZ), size), s, Rule.Unchecked | Rule.NoShadow);
    }

    // Builds the piece at the origin, then tries its spot and a few offsets along the wall; destroys it if none is free.
    private static void Piece(string name, Action<Transform> make, Spot spot, Rule rule)
    {
        GameObject go = null;
        try
        {
            go = new GameObject("Dress_" + name);
            go.transform.SetParent(_root, false);
            make(go.transform);
            Bounds local = RenderBounds(go);   // the root is still at the origin, so this is also its local box

            float[] slides = (rule & Rule.Unchecked) != 0 ? new[] { 0f } : new[] { 0f, 0.2f, -0.2f, 0.4f, -0.4f, 0.6f };
            string why = null;
            foreach (float slide in slides)
            {
                Position(go, spot, slide);
                Physics.SyncTransforms();
                Bounds b = RenderBounds(go);
                why = (rule & Rule.Unchecked) != 0 ? null : Blocked(go.transform, b, spot, rule);
                if (why != null) continue;
                Finish(go, b, local, rule);
                return;
            }
            Object.DestroyImmediate(go);
            Skipped.Add(name + ": " + why);
        }
        catch (Exception e)
        {
            if (go != null) Object.DestroyImmediate(go);
            Skipped.Add(name + ": error");
            Debug.LogWarning("[Zemheri] Set dressing: " + name + " failed: " + e);
        }
    }

    private static void Position(GameObject go, Spot s, float slide)
    {
        Transform t = go.transform;
        if (s.Mode == Mode.Hang || s.Mode == Mode.Free)
        {
            t.SetPositionAndRotation(HouseMap.ToWorld(s.Plan) + Vector3.right * slide, Quaternion.Euler(0f, s.Yaw, 0f));
            return;
        }

        Faces f = FacesOf(s.Room);
        Vector3 n, plan;
        float floorPlan = f.Floor + (s.Mode == Mode.Wall ? s.Height : 0f);
        switch (s.Side)
        {
            case Side.South: n = Vector3.forward; plan = new Vector3(s.Along, floorPlan, f.MinZ); break;
            case Side.North: n = Vector3.back; plan = new Vector3(s.Along, floorPlan, f.MaxZ); break;
            case Side.West: n = Vector3.right; plan = new Vector3(f.MinX, floorPlan, s.Along); break;
            default: n = Vector3.left; plan = new Vector3(f.MaxX, floorPlan, s.Along); break;
        }
        Vector3 tangent = Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
        Vector3 face = HouseMap.ToWorld(plan);
        t.SetPositionAndRotation(face + tangent * slide, Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0f, s.Yaw, 0f));

        // Pull the back of the piece onto the wall, whatever its own depth is.
        Bounds b = RenderBounds(go);
        float back = Vector3.Dot(b.center, n) - (Mathf.Abs(n.x) * b.extents.x + Mathf.Abs(n.z) * b.extents.z);
        Vector3 move = n * (Vector3.Dot(face, n) + s.Gap - back);
        if (s.Mode == Mode.Floor) move.y = face.y + 0.001f - b.min.y;
        t.position += move;
    }

    private static void Finish(GameObject go, Bounds world, Bounds local, Rule rule)
    {
        if ((rule & Rule.Solid) != 0)
        {
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.center = local.center;
            c.size = local.size;
        }
        StaticEditorFlags flags = StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = (rule & Rule.NoShadow) != 0 ? ShadowCastingMode.Off : ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
        }
        if ((rule & Rule.Unchecked) == 0) OwnPieces.Add(new Named { Bounds = world, Name = go.name });
        _placed++;
    }

    // ------------------------------------------------------------------ tests

    // Null when the piece may stay where it is, otherwise the reason it may not.
    private static string Blocked(Transform self, Bounds b, Spot s, Rule rule)
    {
        Vector3 half = Vector3.Max(b.extents - Vector3.one * 0.01f, Vector3.one * 0.002f);
        Bounds core = new Bounds(b.center, half * 2f);
        bool doorExempt = (rule & Rule.DoorExempt) != 0;
        float floor = HouseMap.ToWorld(new Vector3(0f, FacesOf(s.Room).Floor, 0f)).y;

        foreach (Collider c in Physics.OverlapBox(b.center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(self)) return "hits " + c.name;
        foreach (Named o in OwnPieces)
            if (core.Intersects(o.Bounds)) return "hits " + o.Name;
        foreach (Named o in Obstacles)
            if (core.Intersects(o.Bounds)) return "hits " + o.Name;
        foreach (Named o in KeepOut)
            if (core.Intersects(o.Bounds)) return "keep-out " + o.Name;
        foreach (Named i in Interactables)
            if (!(doorExempt && i.IsDoor) && Gap(b, i.Bounds) < InteractableClearance) return "near " + i.Name;
        foreach (Vector3 p in HideFronts)
            if (SameLevel(b, p) && FlatDistance(b, p) < HideClearance) return "in front of a hiding place";
        if (!doorExempt)
            foreach (Vector3 p in DoorPoints)
                if (SameLevel(b, p) && FlatDistance(b, p) < DoorClearance) return "near a doorway";
        foreach (Vector3 p in Corners)
            if (SameLevel(b, p) && FlatDistance(b, p) < CornerClearance) return "in a figure corner";

        if (s.Mode == Mode.Floor)
        {
            Faces f = FacesOf(s.Room);
            Vector3 lo = HouseMap.ToWorld(new Vector3(f.MinX, f.Floor, f.MinZ)), hi = HouseMap.ToWorld(new Vector3(f.MaxX, f.Floor, f.MaxZ));
            if (b.min.x < lo.x - 0.005f || b.max.x > hi.x + 0.005f || b.min.z < lo.z - 0.005f || b.max.z > hi.z + 0.005f) return "outside the room";
            float depth = Mathf.Min(Mathf.Min(b.max.x - lo.x, hi.x - b.min.x), Mathf.Min(b.max.z - lo.z, hi.z - b.min.z));
            if (depth > LaneDepth) return "reaches " + depth.ToString("0.00") + " m into the walkway";
        }
        if (s.Mode == Mode.Hang && b.min.y < floor + HeadRoom) return "hangs too low";
        return null;
    }

    private static bool SameLevel(Bounds b, Vector3 floorPoint) => b.min.y < floorPoint.y + HeadRoom && b.max.y > floorPoint.y - 0.05f;

    private static float FlatDistance(Bounds b, Vector3 p)
    {
        float dx = Mathf.Max(0f, Mathf.Max(b.min.x - p.x, p.x - b.max.x));
        float dz = Mathf.Max(0f, Mathf.Max(b.min.z - p.z, p.z - b.max.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static float Gap(Bounds a, Bounds b)
    {
        Vector3 d = Vector3.Max(Vector3.zero, Vector3.Max(a.min - b.max, b.min - a.max));
        return d.magnitude;
    }

    // ------------------------------------------------------------------ what is already there

    private static void Survey()
    {
        Obstacles.Clear();
        Interactables.Clear();
        KeepOut.Clear();
        DoorPoints.Clear();
        Corners.Clear();
        HideFronts.Clear();

        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            Bounds b = r.bounds;
            Vector3 size = b.size;
            // Walls, floors and roofs have colliders; flat rugs and floor decals may be stood on.
            if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 2.6f || size.y < 0.05f || IsPlayerPart(r.transform)) continue;
            Obstacles.Add(new Named { Bounds = b, Name = r.name });
        }

        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null || IsPlayerPart(mb.transform)) continue;
            HideSpot hide = mb as HideSpot;
            if (hide != null) HideFronts.Add(hide.FrontPoint);
            if (!(mb is IInteractable)) continue;
            Bounds b = SolidBounds(mb.transform);
            bool isDoor = mb is Door;
            Interactables.Add(new Named { Bounds = b, Name = mb.name, IsDoor = isDoor });
            if (isDoor) DoorPoints.Add(new Vector3(b.center.x, b.min.y, b.center.z));
        }

        foreach (HouseRoom id in Enum.GetValues(typeof(HouseRoom)))
        {
            if (!HouseMap.TryGet(id, out HouseMap.Room room)) continue;
            DoorPoints.Add(HouseMap.ToWorld(room.Door));
            foreach (Vector3 c in room.Corners) Corners.Add(HouseMap.ToWorld(c));
        }
        DoorPoints.Add(HouseMap.ToWorld(new Vector3(6f, 0f, 2.5f)));   // the living room | kitchen arch has no Door

        foreach (HouseMap.Window w in HouseMap.Windows) KeepWindow(w.Glass, w.Outward);
        KeepWindow(new Vector3(9f, 1.5f, 0f), Vector3.back);             // the kitchen window looks into the barn

        Keep("stove", 0.1f, 0f, 1.8f, 1.4f, 2.6f, 3.2f);
        Keep("kitchen table", 7.9f, 0f, 1.5f, 9.9f, 1.6f, 2.8f);
        Keep("attic ladder", 7.7f, 0f, 6.2f, 8.8f, 2.6f, 6.9f);
        Keep("attic hatch", 7.0f, 2.84f, 5.5f, 8.6f, 4.45f, 6.9f);
        Keep("attic candle table", 2.35f, 2.84f, 4.5f, 4.0f, 4.45f, 5.8f);
        Keep("cellar ramp", 10.3f, -2.7f, -4.9f, 11.72f, 0.9f, -0.75f);
        Keep("cellar lockbox and stones", 8.5f, -2.7f, -4.9f, 10.35f, -1.5f, -2.9f);
        Keep("cellar cradle", 6.35f, -2.7f, -4.5f, 7.4f, -1.5f, -3.2f);
        // Wall writing that HouseMutationDirector draws in later acts.
        Keep("corridor scrawl", 4.0f, 0.8f, 5.1f, 5.3f, 1.8f, 5.25f);
        Keep("corridor hand marks", 8.45f, 0.8f, 6.75f, 9.65f, 1.9f, 6.9f);

        // Where the cellar child stands.
        foreach (Vector2 p in new[] { new Vector2(6.7f, -4.45f), new Vector2(6.7f, -0.7f), new Vector2(10.1f, -0.7f), new Vector2(10.2f, -3.2f) })
            KeepColumn("child corner", new Vector3(p.x, -2.7f, p.y), 0.7f);
        // Where a figure hides or peeks beside a doorway (FalseCall).
        foreach (Vector2 p in new[]
        {
            new Vector2(1.35f, 7.35f), new Vector2(2.18f, 7.22f), new Vector2(2.82f, 7.22f), new Vector2(3.65f, 7.35f),
            new Vector2(9.15f, 7.35f), new Vector2(9.92f, 7.22f), new Vector2(10.58f, 7.22f), new Vector2(11.3f, 7.35f),
            new Vector2(1.85f, 4.65f), new Vector2(2.68f, 4.78f), new Vector2(3.32f, 4.78f), new Vector2(4.15f, 4.65f),
            new Vector2(7.85f, 4.65f), new Vector2(8.68f, 4.78f), new Vector2(9.32f, 4.78f), new Vector2(10.15f, 4.65f),
        })
            KeepColumn("doorway figure", new Vector3(p.x, 0f, p.y), 0.5f);
    }

    private static void Keep(string name, float x0, float y0, float z0, float x1, float y1, float z1)
    {
        Bounds b = new Bounds();
        b.SetMinMax(HouseMap.ToWorld(new Vector3(x0, y0, z0)), HouseMap.ToWorld(new Vector3(x1, y1, z1)));
        KeepOut.Add(new Named { Bounds = b, Name = name });
    }

    // A standing figure's space: a square column of the given world width, head high.
    private static void KeepColumn(string name, Vector3 plan, float width)
    {
        Vector3 floor = HouseMap.ToWorld(plan);
        KeepOut.Add(new Named { Bounds = new Bounds(floor + Vector3.up * 1.0f, new Vector3(width, 1.96f, width)), Name = name });
    }

    private static void KeepWindow(Vector3 glassPlan, Vector3 outward)
    {
        Vector3 glass = HouseMap.ToWorld(glassPlan);
        float floor = HouseMap.ToWorld(Vector3.zero).y;
        Vector3 centre = glass - outward * 0.45f;
        centre.y = floor + 1.65f;
        Vector3 size = Mathf.Abs(outward.z) > 0.5f ? new Vector3(1.35f, 2.1f, 0.9f) : new Vector3(0.9f, 2.1f, 1.35f);
        KeepOut.Add(new Named { Bounds = new Bounds(centre, size), Name = "window" });
    }

    private static bool IsPlayerPart(Transform t)
    {
        string top = t.root.name;
        return top == "Player" || top == "Main Camera" || top == "HUD" || top == RootName;
    }

    // Box of an object from its meshes and box colliders; works for hidden (not yet revealed) objects too.
    private static Bounds SolidBounds(Transform root)
    {
        Bounds b = new Bounds(root.position, Vector3.zero);
        bool any = false;
        foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null) Encapsulate(ref b, ref any, f.transform, f.sharedMesh.bounds);
        foreach (BoxCollider c in root.GetComponentsInChildren<BoxCollider>(true))
            if (!c.isTrigger) Encapsulate(ref b, ref any, c.transform, new Bounds(c.center, c.size));
        return b;
    }

    private static void Encapsulate(ref Bounds b, ref bool any, Transform t, Bounds local)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector3 sign = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            Vector3 p = t.TransformPoint(local.center + Vector3.Scale(local.extents, sign));
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
            else b.Encapsulate(p);
        }
    }

    private static Bounds RenderBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) throw new InvalidOperationException("nothing to show");
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static Faces FacesOf(HouseRoom room)
    {
        switch (room)
        {
            case HouseRoom.Living: return new Faces(0.1f, 5.9f, 0.1f, 4.9f, 0f, 2.6f);
            case HouseRoom.Kitchen: return new Faces(6.1f, 11.9f, 0.1f, 4.9f, 0f, 2.6f);
            case HouseRoom.Corridor: return new Faces(0.1f, 11.9f, 5.1f, 6.9f, 0f, 2.6f);
            case HouseRoom.Bedroom: return new Faces(0.1f, 4.9f, 7.1f, 10.9f, 0f, 2.6f);
            case HouseRoom.Pantry: return new Faces(5.1f, 8.4f, 7.1f, 10.9f, 0f, 2.6f);
            case HouseRoom.Barn: return new Faces(6.1f, 11.9f, -4.9f, -0.1f, 0f, 2.6f);
            case HouseRoom.Cellar: return new Faces(6.1f, 11.9f, -4.9f, -0.1f, -2.7f, -0.2f);
            case HouseRoom.Grandfather: return new Faces(8.6f, 11.9f, 7.1f, 10.9f, 0f, 2.6f);
            // The real chamber (AtticBuilder) is far smaller than HouseMap's attic rectangle.
            case HouseRoom.Attic: return new Faces(2.21f, 8.59f, 3.98f, 7.02f, 2.84f, 4.47f);
            default: throw new ArgumentException("No faces for " + room);
        }
    }

    private static int CountTriangles()
    {
        long indices = 0;
        foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
        {
            Mesh m = f.sharedMesh;
            if (m == null) continue;
            for (int i = 0; i < m.subMeshCount; i++) indices += m.GetIndexCount(i);
        }
        return (int)(indices / 3);
    }

    private static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
}
