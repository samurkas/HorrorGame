using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using MemoryMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// Dresses the grey-box furniture with joinery. Each object keeps its GameObject, collider, components, name, position
/// and children; only its box renderer is switched off and one child "Dress" (no collider) takes its place, with the
/// same outer size and top height. Runs on the finished, scaled house and is safe to repeat. Meshes and materials are
/// saved with the prefix "Furn_". The shapes are in FurnitureBuilder.Pieces.cs. Menu: Zemheri/Build/Furniture.
/// </summary>
public static partial class FurnitureBuilder
{
    private const string DressName = "Dress";

    // The plank texture: the middle of each of its boards across U, and how much of one may be used.
    private static readonly float[] PlankCentres = { 0.115f, 0.224f, 0.337f, 0.448f, 0.560f, 0.673f, 0.785f, 0.896f };
    private const float PlankWidth = 0.09f;

    private sealed class Spec
    {
        public readonly string Name;
        public readonly string Parent;
        public readonly System.Action<Joinery, Vector3> Make;   // null: the copper bowl from TablewareBuilder
        public readonly float Yaw;                              // turns the piece's front (-Z) onto the object's front
        public readonly bool Shadows;

        public Spec(string name, string parent, System.Action<Joinery, Vector3> make, float yaw = 0f, bool shadows = true)
        {
            Name = name; Parent = parent; Make = make; Yaw = yaw; Shadows = shadows;
        }
    }

    private static Spec[] Table() => new[]
    {
        new Spec("Counter", "Decor", Counter, 180f),

        new Spec("Top", "Cabinet", CabinetTop, 90f),
        new Spec("Bottom", "Cabinet", CabinetBottom, 90f),
        new Spec("Back", "Cabinet", CabinetBack, 90f),
        new Spec("SideL", "Cabinet", CabinetSide),
        new Spec("SideR", "Cabinet", CabinetSide, 180f),
        new Spec("Front", "Drawer", DrawerFront, 90f),
        new Spec("Tray", "Drawer", DrawerTray, 90f, false),

        new Spec("W_DoorL", "Wardrobe", WardrobeDoorLeft, 90f),
        new Spec("W_DoorR", "Wardrobe", WardrobeDoorRight, 90f),
        new Spec("W_SideL", "Wardrobe", WardrobeSide),
        new Spec("W_SideR", "Wardrobe", WardrobeSide, 180f),
        new Spec("W_Back", "Wardrobe", WardrobeBack, 90f),
        new Spec("W_Top", "Wardrobe", Cornice, 90f),
        new Spec("W_TopTrim", "Wardrobe", MullionHead, 90f, false),
        new Spec("W_BotTrim", "Wardrobe", MullionFoot, 90f, false),

        new Spec("Bed_Bedroom", "Props", StrawMattress),
        new Spec("Bed_Grandfather", "Props", Bed),
        new Spec("Sedir_Base", "Decor", Sedir),
        new Spec("Sedir_Cushion", "Decor", SedirCushions),
        new Spec("Sedir_Back", "Decor", SedirPillows),
        new Spec("TrayTable", "Decor", SiniStand),

        new Spec("Chest_North", "MysteryProps", DowryChest),
        new Spec("ChestLockPlate", "Chest_North", ChestLock, 0f, false),
        new Spec("Body", "CombChest", CombChestBody),
        new Spec("Lid", "CombChest", CombChestLid),
        new Spec("Band1", "CombChest", CombChestBand, 0f, false),
        new Spec("Band2", "CombChest", CombChestBand, 0f, false),
        new Spec("Pantry_Strongbox", "MysteryProps", Strongbox),
        new Spec("StrongboxBand", "Pantry_Strongbox", DialBand, 0f, false),
        new Spec("Cellar_Lockbox", "MysteryProps", Strongbox, 180f),
        new Spec("CellarBoxBand", "Cellar_Lockbox", DialBand, 180f, false),

        new Spec("Cellar_Table", "Night11Props", CellarTable),
        new Spec("Attic_Crate", "Attic", AtticTable, 180f),
        new Spec("Crate_Yusuf", "Night11Props", SlattedCrate),
        new Spec("Barn_Crate", "Annex", SlattedCrate),
        new Spec("PhoneStand", "Landline", PhoneStand, 180f),

        new Spec("PotShelf", "Decor", PotShelf, 180f, false),
        new Spec("Shelf_High", "Props", PantryShelf, 90f),
        new Spec("Shelf_Low", "Props", PantryShelf, 90f),
        new Spec("ClockShelf", "MysteryProps", ClockShelf, 90f, false),
        new Spec("Mirror_Ledge", "MysteryProps", MirrorLedge, 0f, false),

        new Spec("WoodPile", "Decor", WoodRack, 270f),
        new Spec("Doorstep_Bowl", "Night7Props", null, 0f, false),
        new Spec("KuymakPot", "Night7Props", CopperPan, 270f, false),
        new Spec("Pickup_CornFlour", "Night7Props", FlourSack, 90f),
        new Spec("Pickup_Butter", "Night7Props", ButterBlock, 90f),
        new Spec("Pickup_Cheese", "Night7Props", CheeseWheel, 90f),

        new Spec("Pickup_WoolComb", "Props", WoolComb),
        new Spec("Pickup_Comb_Bedroom", "Night3Props", WoolComb),
        new Spec("Pickup_Comb_Barn1", "Night3Props", WoolComb),
        new Spec("Pickup_Comb_Barn2", "Night3Props", WoolComb),
        new Spec("Pickup_Mitten", "MysteryProps", Mitten),
        new Spec("Pickup_Wood_0", "Props", FireLog, 90f),
        new Spec("Pickup_Wood_1", "Props", FireLog, 90f),
        new Spec("BigPot", "Decor", Cauldron),
        new Spec("Pantry_Jar_0", "NoteProps", (j, s) => PantryJar(j, s, 0), 90f),
        new Spec("Pantry_Jar_1", "NoteProps", (j, s) => PantryJar(j, s, 1), 90f),
        new Spec("Pantry_Jar_2", "NoteProps", (j, s) => PantryJar(j, s, 2), 90f),
        new Spec("Pantry_Jar_3", "NoteProps", (j, s) => PantryJar(j, s, 3), 90f),
        new Spec("Table_Top", "CaseJournalStation", JournalTable, 180f),
        new Spec("Cover", "CaseJournal_Book", JournalBook, 180f),

        new Spec("Mesh", "Door_Front", DoorLeaf),
        new Spec("Mesh", "Door_Bedroom", DoorLeaf),
        new Spec("Mesh", "Door_Pantry", DoorLeaf),
        new Spec("Mesh", "Door_Grandfather", DoorLeaf),
        new Spec("Mesh", "Door_Barn", DoorLeaf),
        new Spec("Mesh", "Door_Yard", DoorLeaf),

        new Spec("Cellar_Boards", "Annex", Trapdoor),
        new Spec("Crossbar_N", "Cellar_Boards", Crossbar, 0f, false),
        new Spec("Crossbar_S", "Cellar_Boards", Crossbar, 0f, false),
    };

    [MenuItem("Zemheri/Build/Furniture")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        if (GameObject.Find("HouseRoot") == null) { Debug.LogWarning("[Zemheri] Furniture: open the house scene first."); return; }

        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Materials");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");

        var palette = new Palette();
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
        var missing = new List<string>();
        int dressed = 0;
        long triangles = 0;

        foreach (Spec spec in Table())
        {
            int found = 0;
            foreach (Transform t in all)
            {
                if (t == null || t.name != spec.Name || t.parent == null || t.parent.name != spec.Parent) continue;
                long made = Dress(t, spec, palette, found);
                if (made < 0) continue;
                triangles += made;
                found++;
                dressed++;
            }
            if (found == 0) missing.Add(spec.Parent + "/" + spec.Name);
        }
        triangles += LayRugs(all, missing);

        AssetDatabase.SaveAssets();
        Scene scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Furniture: " + dressed + " pieces dressed, " + triangles + " triangles"
            + (missing.Count > 0 ? ", not found: " + string.Join(", ", missing) : string.Empty) + ".");
    }

    // Returns the triangle count of the new dressing, or -1 when the object has no box to dress.
    private static long Dress(Transform target, Spec spec, Palette palette, int index)
    {
        for (int i = target.childCount - 1; i >= 0; i--)
            if (target.GetChild(i).name == DressName) Object.DestroyImmediate(target.GetChild(i).gameObject);

        MeshFilter filter = target.GetComponent<MeshFilter>();
        MeshRenderer box = target.GetComponent<MeshRenderer>();
        if (filter == null || box == null || filter.sharedMesh == null) return -1;

        Bounds bounds = filter.sharedMesh.bounds;
        Vector3 scale = target.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 size = Vector3.Scale(bounds.size, scale);
        Vector3 undo = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

        GameObject dress;
        if (spec.Make == null) dress = DoorstepBowl(target, bounds, size, undo);
        else
        {
            bool sideways = Mathf.Abs(Mathf.Sin(spec.Yaw * Mathf.Deg2Rad)) > 0.5f;
            string name = "Furn_" + spec.Parent + "_" + spec.Name + (index > 0 ? "_" + index : string.Empty);
            var joinery = new Joinery(palette, spec.Yaw, Seed(name));
            spec.Make(joinery, sideways ? new Vector3(size.z, size.y, size.x) : size);
            dress = FinaleBuilder.Node(DressName, target, joinery.Geometry.Save(name), joinery.Materials.ToArray());
            dress.transform.localPosition = bounds.center;
            dress.transform.localScale = undo;
        }

        box.enabled = false;
        long count = 0;
        StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(target.gameObject);
        foreach (Renderer r in dress.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = spec.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            MeshFilter f = r.GetComponent<MeshFilter>();
            for (int i = 0; f != null && i < f.sharedMesh.subMeshCount; i++) count += f.sharedMesh.GetIndexCount(i) / 3;
        }
        return count;
    }

    // The rugs and the corridor runner keep their own renderer (the thread and the wet prints look for enabled
    // renderers called Rug... and Runner...): only its mesh and material change. The boxes that were laid on top
    // of them for borders are switched off, the border being woven into the kilim now.
    private static long LayRugs(Transform[] all, List<string> missing)
    {
        Material fringe = FinaleBuilder.Plain("Furn_Fringe", new Color(0.52f, 0.46f, 0.35f), 0.02f);
        long triangles = 0;
        int laid = 0;
        foreach (Transform t in all)
        {
            if (t == null || t.parent == null || t.parent.name != "Decor") continue;
            switch (t.name)
            {
                case "Rug_Outer": triangles += LayKilim(t, fringe, 300, 0.85f); laid++; break;
                case "Rug_Bedroom": triangles += LayKilim(t, fringe, 320, 0.7f); laid++; break;
                case "Runner": triangles += LayKilim(t, fringe, 204, 1f); laid++; break;
                case "Rug_Mid":
                case "Rug_Inner":
                case "Runner_Edge":
                case "Runner_Core":
                    MeshRenderer band = t.GetComponent<MeshRenderer>();
                    if (band != null) band.enabled = false;
                    break;
            }
        }
        if (laid < 3) missing.Add("Decor/rugs (" + laid + " of 3)");
        return triangles;
    }

    // The size comes from the box collider, which keeps it however often this runs.
    private static long LayKilim(Transform rug, Material fringe, int pixelsPerMetre, float wear)
    {
        MeshFilter filter = rug.GetComponent<MeshFilter>();
        MeshRenderer renderer = rug.GetComponent<MeshRenderer>();
        BoxCollider box = rug.GetComponent<BoxCollider>();
        if (filter == null || renderer == null || box == null) return 0;

        Vector3 scale = rug.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 size = Vector3.Scale(box.size, scale);
        float hl = size.x * 0.5f, hh = size.y * 0.5f, hw = size.z * 0.5f;
        Vector3 P(float x, float y, float z) => new Vector3(x / scale.x, y / scale.y, z / scale.z);

        string name = "Furn_Kilim_" + rug.name;
        SetDressingBuilder.KilimTextures(name, size.x, size.z, pixelsPerMetre, wear, out Texture2D albedo, out Texture2D normal);
        Material kilim = SetDressingBuilder.Cloth(name, new Color(0.9f, 0.86f, 0.82f), 0.02f, albedo, normal, 0.9f, 1f);

        var mesh = new MemoryMesh();
        mesh.Quad(0, P(-hl, hh, -hw), P(hl, hh, -hw), P(hl, hh, hw), P(-hl, hh, hw), Vector3.up,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
        foreach (float side in new[] { -1f, 1f })
        {
            float v = side < 0f ? 0.008f : 0.992f, u = side < 0f ? 0.003f : 0.997f;
            mesh.Quad(0, P(-hl, hh, side * hw), P(hl, hh, side * hw), P(hl, -hh, side * hw), P(-hl, -hh, side * hw), new Vector3(0f, 0f, side),
                new Vector2(0f, v), new Vector2(1f, v), new Vector2(1f, v), new Vector2(0f, v));
            mesh.Quad(0, P(side * hl, hh, -hw), P(side * hl, hh, hw), P(side * hl, -hh, hw), P(side * hl, -hh, -hw), new Vector3(side, 0f, 0f),
                new Vector2(u, 0f), new Vector2(u, 1f), new Vector2(u, 1f), new Vector2(u, 0f));
        }

        var random = new System.Random(Seed(name));
        foreach (float end in new[] { -1f, 1f })
            for (float z = -hw + 0.012f; z < hw - 0.008f; z += 0.019f)
            {
                float length = FinaleBuilder.Range(random, 0.045f, 0.085f), sway = FinaleBuilder.Range(random, -0.014f, 0.014f);
                mesh.Quad(1, P(end * hl, hh * 0.4f, z - 0.0045f), P(end * hl, hh * 0.4f, z + 0.0045f),
                    P(end * (hl + length), -hh + 0.003f, z + sway + 0.003f), P(end * (hl + length), -hh + 0.003f, z + sway - 0.003f), Vector3.up,
                    Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

        Mesh saved = mesh.Save(name);
        filter.sharedMesh = saved;
        renderer.sharedMaterials = new[] { kilim, fringe };
        renderer.enabled = true;
        long count = 0;
        for (int i = 0; i < saved.subMeshCount; i++) count += saved.GetIndexCount(i) / 3;
        return count;
    }

    // Beaten copper: shallow overlapping hammer marks, tileable.
    private static Texture2D HammerNormal()
    {
        const int n = 256, cells = 10;
        var random = new System.Random(1985);
        var heights = new float[n * n];
        float cell = n / (float)cells;
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
            {
                float cx = (i + 0.5f * (j % 2) + FinaleBuilder.Range(random, -0.2f, 0.2f)) * cell;
                float cy = (j + FinaleBuilder.Range(random, -0.2f, 0.2f)) * cell;
                float radius = cell * FinaleBuilder.Range(random, 0.6f, 0.85f);
                for (int y = Mathf.FloorToInt(cy - radius); y <= cy + radius; y++)
                    for (int x = Mathf.FloorToInt(cx - radius); x <= cx + radius; x++)
                    {
                        float d = ((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (radius * radius);
                        if (d >= 1f) continue;
                        int k = (y % n + n) % n * n + (x % n + n) % n;
                        heights[k] = Mathf.Min(heights[k], -(1f - d) * 2.2f);
                    }
            }
        return SetDressingBuilder.WriteTexture("Furn_Hammer_nor", n, n, SetDressingBuilder.NormalsFrom(heights, n, n, true), true, true);
    }

    // The table bowl, stretched to the outer size of the old box.
    private static GameObject DoorstepBowl(Transform target, Bounds bounds, Vector3 size, Vector3 undo)
    {
        const float height = 0.064f;
        GameObject bowl = TablewareBuilder.Bowl(DressName, target);
        bowl.transform.localPosition = bounds.center - Vector3.up * (bounds.size.y * 0.5f);
        bowl.transform.localScale = Vector3.Scale(undo, new Vector3(size.x / TablewareBuilder.BowlDiameter, size.y / height, size.z / TablewareBuilder.BowlDiameter));
        return bowl;
    }

    // string.GetHashCode differs between runs; a piece must come out the same every build.
    private static int Seed(string text)
    {
        int n = 17;
        foreach (char c in text) n = (n * 31 + c) & 0x7fffff;
        return n;
    }

    // ------------------------------------------------------------------ materials

    private sealed class Surface
    {
        public readonly Material Material;
        public readonly bool Planks;
        public readonly float Along;   // tiles to the metre along a plank; below 1 for boards wider than the scan's
        public Surface(Material material, bool planks = false, float along = 1f) { Material = material; Planks = planks; Along = along; }
    }

    // The scanned woods are nearly pure red and dark, so their tints even the channels out with values above 1.
    private sealed class Palette
    {
        public readonly Surface Worktop = Wood("Furn_Worktop", "wood_table_worn", new Color(1.15f, 1.45f, 1.70f), 0.28f);
        public readonly Surface Oak = Wood("Furn_Oak", "wood_table_worn", new Color(0.92f, 1.12f, 1.32f), 0.2f);
        public readonly Surface Dark = Wood("Furn_DarkWood", "dark_wood", new Color(0.82f, 1.22f, 1.48f), 0.22f);
        public readonly Surface Panel = Wood("Furn_PanelWood", "dark_wood", new Color(0.64f, 0.94f, 1.16f), 0.18f);
        public readonly Surface Plank = Wood("Furn_Plank", "weathered_planks", new Color(1.25f, 1.20f, 1.14f), 0.1f, true);
        public readonly Surface Shade = Wood("Furn_PlankShade", "weathered_planks", new Color(0.55f, 0.52f, 0.50f), 0.04f, true);
        public readonly Surface Pale = Wood("Furn_PlankPale", "weathered_planks", new Color(1.85f, 1.70f, 1.46f), 0.08f, true);
        public readonly Surface DoorPlank = new Surface(FinaleBuilder.Textured("Furn_DoorPlank", "weathered_planks", new Color(0.98f, 0.86f, 0.72f), 0.12f), true, 0.5f);
        public readonly Surface Bark = Wood("Furn_Bark", "bark_brown_02", new Color(0.85f, 0.80f, 0.74f), 0.05f);
        public readonly Surface Plate = Metal(Wood("Furn_RustPlate", "rusty_metal_02", new Color(0.42f, 0.36f, 0.34f), 0.3f), 0.6f);
        public readonly Surface Iron = Metal(Flat("Furn_Iron", new Color(0.11f, 0.10f, 0.095f), 0.38f), 0.75f);
        public readonly Surface Brass = Metal(Flat("Furn_Brass", new Color(0.46f, 0.34f, 0.15f), 0.45f), 0.75f);
        public readonly Surface Shadow = Flat("Furn_Shadow", new Color(0.035f, 0.026f, 0.02f), 0.02f);
        public readonly Surface Ticking = Flat("Furn_Ticking", new Color(0.50f, 0.46f, 0.37f), 0.04f);
        public readonly Surface Stripe = Flat("Furn_TickingStripe", new Color(0.24f, 0.13f, 0.11f), 0.04f);
        public readonly Surface Straw = Flat("Furn_Straw", new Color(0.56f, 0.44f, 0.20f), 0.05f);
        public readonly Surface Valance = Flat("Furn_Valance", new Color(0.15f, 0.065f, 0.055f), 0.03f);
        public readonly Surface Lace = Flat("Furn_Lace", new Color(0.72f, 0.69f, 0.60f), 0.04f);
        public readonly Surface CutWood = Flat("Furn_CutWood", new Color(0.52f, 0.41f, 0.27f), 0.06f);
        public readonly Surface Sacking = Flat("Furn_Sacking", new Color(0.46f, 0.38f, 0.27f), 0.03f);
        public readonly Surface Butter = Flat("Furn_Butter", new Color(0.74f, 0.60f, 0.28f), 0.36f);
        public readonly Surface Cheese = Flat("Furn_Cheese", new Color(0.70f, 0.62f, 0.45f), 0.24f);
        public readonly Surface Rind = Flat("Furn_Rind", new Color(0.44f, 0.34f, 0.20f), 0.14f);
        public readonly Surface Steel = Metal(Flat("Furn_Steel", new Color(0.33f, 0.31f, 0.29f), 0.52f), 0.85f);
        public readonly Surface WoolRed = Knit("Keepsake_WoolRed", new Color(0.62f, 0.075f, 0.065f));
        public readonly Surface WoolPale = Knit("Keepsake_WoolPale", new Color(0.78f, 0.72f, 0.60f));
        public readonly Surface RoseHip = Flat("Jar_RoseHip", new Color(0.30f, 0.045f, 0.025f), 0.86f);
        public readonly Surface Pickle = Flat("Jar_Pickle", new Color(0.27f, 0.28f, 0.10f), 0.86f);
        public readonly Surface Plum = Flat("Jar_Plum", new Color(0.13f, 0.035f, 0.055f), 0.86f);
        public readonly Surface Honey = Flat("Jar_Honey", new Color(0.46f, 0.23f, 0.045f), 0.88f);
        public readonly Surface JarLabel = Picture("Jar_Label", "Jar_Labels", 0.12f);
        public readonly Surface JournalPages = Picture("Journal_Pages", "Journal_Open", 0.08f);
        public readonly Surface Leaves = Flat("Journal_Leaves", new Color(0.58f, 0.52f, 0.40f), 0.04f);
        public readonly Surface Leather = Flat("CaseJournal_Cover", new Color(0.20f, 0.085f, 0.055f), 0.36f);
        public readonly Surface Ribbon = Flat("Journal_Ribbon", new Color(0.34f, 0.035f, 0.035f), 0.22f);
        public readonly Surface Pencil = Flat("Journal_Pencil", new Color(0.50f, 0.30f, 0.05f), 0.45f);
        public readonly Surface Copper;
        public readonly Surface Tin;
        public readonly Surface SiniCopper;
        public readonly Surface SedirCloth;

        public Palette()
        {
            Material sini = SetDressingBuilder.Cloth("Furn_SiniCopper", new Color(0.56f, 0.29f, 0.14f), 0.5f, null, HammerNormal(), 1f, 5f);
            sini.SetFloat("_Metallic", 0.85f);
            EditorUtility.SetDirty(sini);
            SiniCopper = new Surface(sini);

            // Burgundy brown with a band of ochre between two dark threads.
            Texture2D stripes = SetDressingBuilder.ThreadTexture("Furn_SedirThread", 31, 0.22f, v =>
                Mathf.Abs(v - 0.3f) < 0.035f ? new Color(0.58f, 0.40f, 0.18f)
                : Mathf.Abs(v - 0.23f) < 0.014f || Mathf.Abs(v - 0.37f) < 0.014f ? new Color(0.17f, 0.08f, 0.09f)
                : new Color(0.43f, 0.16f, 0.12f));
            SedirCloth = new Surface(SetDressingBuilder.Cloth("Furn_SedirCloth", Color.white, 0.03f, stripes, SetDressingBuilder.WovenNormal(), 1.3f, 3f));

            // TablewareBuilder keeps its materials to itself: borrow them from a bowl.
            GameObject sample = TablewareBuilder.Bowl("Furn_Sample", null);
            Copper = new Surface(sample.GetComponent<MeshRenderer>().sharedMaterial);
            Tin = new Surface(sample.transform.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial);
            Object.DestroyImmediate(sample);
        }

        private static Surface Wood(string name, string texture, Color tint, float smoothness, bool planks = false) =>
            new Surface(FinaleBuilder.Textured(name, texture, tint, smoothness), planks);

        private static Surface Flat(string name, Color colour, float smoothness) => new Surface(FinaleBuilder.Plain(name, colour, smoothness));

        private static Surface Metal(Surface s, float metallic)
        {
            s.Material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(s.Material);
            return s;
        }
    }

    // ------------------------------------------------------------------ joinery

    // Builds one mesh in metres, centred on the old box, with the piece's front toward -Z.
    private sealed class Joinery
    {
        public readonly MemoryMesh Geometry = new MemoryMesh();
        public readonly List<Material> Materials = new List<Material>();
        public readonly Palette P;

        private readonly System.Random _random;
        private readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();
        private Matrix4x4 _at;

        public Joinery(Palette palette, float yaw, int seed)
        {
            P = palette;
            _random = new System.Random(seed);
            _at = Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f));
        }

        public float Random(float from, float to) => FinaleBuilder.Range(_random, from, to);

        public void Push(Vector3 pivot, Quaternion turn)
        {
            _stack.Push(_at);
            _at = _at * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-pivot);
        }

        public void Pop() => _at = _stack.Pop();

        private Vector3 Point(Vector3 p) => _at.MultiplyPoint3x4(p);

        private Vector3 Direction(Vector3 d) => _at.MultiplyVector(d);

        private Vector2 NextOffset() => new Vector2(Random(0f, 1f), Random(0f, 1f));

        private int Slot(Surface s)
        {
            int i = Materials.IndexOf(s.Material);
            if (i >= 0) return i;
            Materials.Add(s.Material);
            return Materials.Count - 1;
        }

        // Grain runs along U on the furniture woods and up the texture on the planks, where a board must stay inside one plank.
        private static Vector2 Uv(Surface s, float along, float across, float width, Vector2 offset)
        {
            if (!s.Planks) return new Vector2(along + offset.x, across + offset.y);
            int plank = Mathf.FloorToInt(offset.x * 97f) % PlankCentres.Length;
            float squeeze = width > PlankWidth ? PlankWidth / width : 1f;
            return new Vector2(PlankCentres[plank] + across * squeeze, along * s.Along + offset.y);
        }

        /// <summary>A board between two opposite corners, its edges chamfered and shaded round. Grain: 0 x, 1 y, 2 z.</summary>
        public void Board(Surface s, Vector3 a, Vector3 b, float chamfer = 0.005f, int grain = -1)
        {
            Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
            Vector3 half = (max - min) * 0.5f, centre = (max + min) * 0.5f;
            float thin = Mathf.Min(half.x, Mathf.Min(half.y, half.z));
            if (thin <= 0f) return;
            float bevel = Mathf.Min(chamfer, thin * 0.8f);
            if (grain < 0) grain = half.x >= half.y && half.x >= half.z ? 0 : half.y >= half.z ? 1 : 2;
            Vector2 shift = NextOffset();
            int sub = Slot(s);

            // Three vertices to a corner, one on each face that meets there, each with its face's normal.
            var id = new int[24];
            var at = new Vector3[24];
            for (int k = 0; k < 8; k++)
            {
                Vector3 sign = new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f);
                for (int face = 0; face < 3; face++)
                {
                    Vector3 p = Vector3.Scale(sign, half - Vector3.one * bevel);
                    p[face] = sign[face] * half[face];
                    Vector3 normal = Vector3.zero;
                    normal[face] = sign[face];
                    int along = grain != face ? grain : (face + 1) % 3;
                    int across = 3 - face - along;
                    at[k * 3 + face] = p;
                    id[k * 3 + face] = Geometry.Add(Point(centre + p), Uv(s, centre[along] + p[along], p[across], 2f * half[across], shift), Direction(normal));
                }
            }

            for (int face = 0; face < 3; face++)
                for (int side = 0; side < 2; side++)
                {
                    int u = 1 << ((face + 1) % 3), v = 1 << ((face + 2) % 3), k = side << face;
                    Four(sub, id, at, k * 3 + face, (k | u) * 3 + face, (k | u | v) * 3 + face, (k | v) * 3 + face);
                }
            if (bevel <= 0f) return;
            for (int along = 0; along < 3; along++)
            {
                int first = (along + 1) % 3, second = (along + 2) % 3;
                for (int i = 0; i < 4; i++)
                {
                    int k0 = ((i & 1) << first) | ((i >> 1) << second), k1 = k0 | (1 << along);
                    Four(sub, id, at, k0 * 3 + first, k1 * 3 + first, k1 * 3 + second, k0 * 3 + second);
                }
            }
            for (int k = 0; k < 8; k++) Convex(sub, id, at, k * 3, k * 3 + 1, k * 3 + 2);
        }

        private void Four(int sub, int[] id, Vector3[] at, int a, int b, int c, int d)
        {
            Convex(sub, id, at, a, b, c);
            Convex(sub, id, at, a, c, d);
        }

        // "at" is relative to the middle of a convex solid, so outward is the way the triangle already lies.
        private void Convex(int sub, int[] id, Vector3[] at, int a, int b, int c)
        {
            bool flip = Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), at[a] + at[b] + at[c]) < 0f;
            Geometry.Triangle(sub, id[a], id[flip ? c : b], id[flip ? b : c]);
        }

        /// <summary>A board along x whose front (-z) edge is rounded and unevenly worn; the top stays flat.</summary>
        public void WornBoard(Surface s, float x0, float x1, float y0, float y1, float zFront, float zBack, float round, float wear)
        {
            round = Mathf.Min(round, (y1 - y0) * 0.45f);
            var section = new List<Vector4>();   // z, y, normal z, normal y
            section.Add(new Vector4(zBack, y1, 0f, 1f));
            for (int arc = 0; arc < 2; arc++)
                for (int i = 0; i <= 3; i++)
                {
                    float angle = (arc * 90f + i * 30f) * Mathf.Deg2Rad;
                    float nz = -Mathf.Sin(angle), ny = Mathf.Cos(angle);
                    section.Add(new Vector4(zFront + round + nz * round, (arc == 0 ? y1 - round : y0 + round) + ny * round, nz, ny));
                }
            section.Add(new Vector4(zBack, y0, 0f, -1f));
            section.Add(new Vector4(zBack, y0, 1f, 0f));
            section.Add(new Vector4(zBack, y1, 1f, 0f));

            int sub = Slot(s), steps = Mathf.Max(2, Mathf.CeilToInt((x1 - x0) / 0.1f)), count = section.Count;
            Vector2 shift = NextOffset();
            float seed = Random(0f, 40f), middleZ = (zFront + zBack) * 0.5f, middleY = (y0 + y1) * 0.5f;
            var id = new int[steps + 1, count];
            var at = new Vector3[steps + 1, count];
            for (int i = 0; i <= steps; i++)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)steps);
                float worn = Mathf.PerlinNoise(x * 6f + seed, seed) * wear;
                float around = 0f;
                for (int k = 0; k < count; k++)
                {
                    Vector4 c = section[k];
                    if (k > 0) around += new Vector2(c.x - section[k - 1].x, c.y - section[k - 1].y).magnitude;
                    at[i, k] = new Vector3(x, c.y, c.x < zFront + round + 0.0001f ? c.x + worn : c.x);
                    float girth = 2f * ((zBack - zFront) + (y1 - y0));
                    id[i, k] = Geometry.Add(Point(at[i, k]), Uv(s, x, around - girth * 0.5f, girth, shift),
                        Direction(new Vector3(0f, c.w, c.z)));
                }
            }
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < count - 1; k++)
                {
                    if (new Vector2(section[k + 1].x - section[k].x, section[k + 1].y - section[k].y).sqrMagnitude < 1e-8f) continue;
                    Vector3 mid = (at[i, k] + at[i, k + 1] + at[i + 1, k] + at[i + 1, k + 1]) * 0.25f;
                    Vector3 outward = new Vector3(0f, mid.y - middleY, mid.z - middleZ);
                    bool flip = Vector3.Dot(Vector3.Cross(at[i, k + 1] - at[i, k], at[i + 1, k] - at[i, k]), outward) < 0f;
                    Geometry.Triangle(sub, id[i, k], id[flip ? i + 1 : i, flip ? k : k + 1], id[flip ? i : i + 1, flip ? k + 1 : k]);
                    Geometry.Triangle(sub, id[i, k + 1], id[i + 1, flip ? k : k + 1], id[i + 1, flip ? k + 1 : k]);
                }

            foreach (int end in new[] { 0, steps })
            {
                Vector3 outward = end == 0 ? Vector3.left : Vector3.right;
                Vector3 centre = new Vector3(at[end, 0].x, middleY, middleZ);
                for (int k = 0; k < count - 1; k++)
                    if ((at[end, k + 1] - at[end, k]).sqrMagnitude > 1e-8f) Triangle(s, centre, at[end, k], at[end, k + 1], outward);
            }
        }

        /// <summary>A flat triangle turned to face "outward".</summary>
        public void Triangle(Surface s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            int sub = Slot(s);
            Vector3 x = (b - a).normalized, y = Vector3.ProjectOnPlane(c - a, x).normalized;
            int first = Geometry.Add(Point(a), new Vector2(0f, 0f));
            Geometry.Add(Point(b), new Vector2(Vector3.Dot(b - a, x), 0f));
            Geometry.Add(Point(c), new Vector2(Vector3.Dot(c - a, x), Vector3.Dot(c - a, y)));
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
            Geometry.Triangle(sub, first, first + (flip ? 2 : 1), first + (flip ? 1 : 2));
        }

        public void Quad(Surface s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Vector3 x = (b - a).normalized, y = Vector3.ProjectOnPlane(d - a, x).normalized;
            Vector2 Map(Vector3 p) => new Vector2(Vector3.Dot(p - a, x), Vector3.Dot(p - a, y));
            Geometry.Quad(Slot(s), Point(a), Point(b), Point(c), Point(d), Direction(outward), Map(a), Map(b), Map(c), Map(d));
        }

        /// <summary>A raised panel with sloped edges, facing -z.</summary>
        public void Field(Surface s, float x0, float x1, float y0, float y1, float zBack, float zFront, float bevel)
        {
            Vector3 a = new Vector3(x0, y0, zBack), b = new Vector3(x1, y0, zBack), c = new Vector3(x1, y1, zBack), d = new Vector3(x0, y1, zBack);
            Vector3 e = new Vector3(x0 + bevel, y0 + bevel, zFront), f = new Vector3(x1 - bevel, y0 + bevel, zFront);
            Vector3 g = new Vector3(x1 - bevel, y1 - bevel, zFront), h = new Vector3(x0 + bevel, y1 - bevel, zFront);
            Quad(s, e, f, g, h, Vector3.back);
            Quad(s, a, b, f, e, new Vector3(0f, -1f, -1f));
            Quad(s, d, c, g, h, new Vector3(0f, 1f, -1f));
            Quad(s, a, d, h, e, new Vector3(-1f, 0f, -1f));
            Quad(s, b, c, g, f, new Vector3(1f, 0f, -1f));
        }

        /// <summary>
        /// A turned shape. Profile points are (radius, distance along the axis): run them away from the foot for an
        /// outside, back toward it for an inside; a repeated point makes a sharp edge. "stretch" makes a vertical
        /// turning oval, its radii then being multiples of the stretch.
        /// </summary>
        public void Turned(Surface s, Vector3 foot, Vector3 axis, int sides, Vector2 stretch, params Vector2[] profile)
        {
            axis.Normalize();
            Vector3 u = Vector3.ProjectOnPlane(Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up, axis).normalized;
            Vector3 v = Vector3.Cross(u, axis);
            int sub = Slot(s), row = sides + 1;
            float wide = 0.001f, average = (stretch.x + stretch.y) * 0.5f, along = 0f;
            foreach (Vector2 p in profile) wide = Mathf.Max(wide, p.x);
            float round = 2f * Mathf.PI * wide * average;
            Vector2 shift = NextOffset();
            int first = Geometry.Count;

            for (int i = 0; i < profile.Length; i++)
            {
                if (i > 0) along += Vector2.Distance(profile[i], profile[i - 1]);
                Vector2 tangent = profile[Mathf.Min(i + 1, profile.Length - 1)] - profile[Mathf.Max(i - 1, 0)];
                Vector2 n = new Vector2(tangent.y, -tangent.x * average).normalized;
                for (int k = 0; k <= sides; k++)
                {
                    float angle = (k % sides) * Mathf.PI * 2f / sides;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    Vector3 spot = foot + axis * profile[i].y + (u * (cos * stretch.x) + v * (sin * stretch.y)) * profile[i].x;
                    Vector3 normal = (u * (cos / stretch.x) + v * (sin / stretch.y)).normalized * n.x + axis * n.y;
                    Geometry.Add(Point(spot), Uv(s, along, (k / (float)sides - 0.5f) * round, round, shift), Direction(normal));
                }
            }
            for (int i = 0; i < profile.Length - 1; i++)
            {
                if ((profile[i + 1] - profile[i]).sqrMagnitude < 1e-9f) continue;
                for (int k = 0; k < sides; k++)
                {
                    int a = first + i * row + k, b = a + 1, c = a + row, d = c + 1;
                    Geometry.Triangle(sub, a, c, b);
                    Geometry.Triangle(sub, b, c, d);
                }
            }
        }

        /// <summary>A nail or rivet head.</summary>
        public void Stud(Surface s, Vector3 at, Vector3 outward, float radius, float height) =>
            Turned(s, at, outward, 6, Vector2.one, new Vector2(radius, 0f), new Vector2(radius * 0.62f, height), new Vector2(0f, height));

        public void Tube(Surface s, float radius, int sides, params Vector3[] path)
        {
            var points = new Vector3[path.Length];
            var radii = new float[path.Length];
            for (int i = 0; i < path.Length; i++) { points[i] = Point(path[i]); radii[i] = radius; }
            Geometry.Tube(Slot(s), points, radii, sides);
        }

        /// <summary>A tube whose thickness changes along its path.</summary>
        public void Spike(Surface s, int sides, float[] radius, params Vector3[] path)
        {
            var points = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++) points[i] = Point(path[i]);
            Geometry.Tube(Slot(s), points, radius, sides);
        }

        /// <summary>Skins a row of closed cross-sections.</summary>
        public void Skin(Surface s, List<Vector3[]> rings, bool capStart, bool capEnd)
        {
            int sub = Slot(s);
            foreach (Vector3[] ring in rings)
                for (int i = 0; i < ring.Length; i++) ring[i] = Point(ring[i]);
            Geometry.Loft(rings, sub, sub, capStart, capEnd);
        }

        /// <summary>A bent sheet that shows one part of a picture: the first index runs along the picture, the second up it.</summary>
        public void Print(Surface s, Vector3[,] p, Vector3 outward, Rect part)
        {
            int sub = Slot(s), n = p.GetLength(0), m = p.GetLength(1), first = Geometry.Count;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < m; k++)
                    Geometry.Add(Point(p[i, k]), new Vector2(part.x + part.width * i / (n - 1f), part.y + part.height * k / (m - 1f)));
            Vector3 middle = p[n / 2, m / 2];
            bool flip = Vector3.Dot(Vector3.Cross(p[Mathf.Min(n / 2 + 1, n - 1), m / 2] - middle, p[n / 2, m / 2 > 0 ? m / 2 - 1 : 1] - middle) * (m / 2 > 0 ? -1f : 1f), outward) < 0f;
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < m - 1; k++)
                {
                    int a = first + i * m + k, b = a + m, c = a + 1, d = b + 1;
                    Geometry.Triangle(sub, a, flip ? c : b, flip ? b : c);
                    Geometry.Triangle(sub, b, flip ? c : d, flip ? d : c);
                }
        }

        public void Torus(Surface s, Vector3 centre, Vector3 x, Vector3 y, float radius, float thickness, int around, int sides) =>
            Geometry.Torus(Slot(s), Point(centre), Direction(x), Direction(y), radius, thickness, around, sides);

        public void Sheet(Surface s, Vector3[,] p, Vector3 outward)
        {
            for (int i = 0; i < p.GetLength(0); i++)
                for (int k = 0; k < p.GetLength(1); k++) p[i, k] = Point(p[i, k]);
            Geometry.Grid(Slot(s), p, Direction(outward), 1f);
        }
    }
}
