using UnityEditor;
using UnityEngine;
using MemoryMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// Barn and cellar annex geometry plus Karakoncolos figure instantiation for Phase3Builder.
/// </summary>
public static partial class Phase3Builder
{
    /// <summary>Upright nailed boards for the walls of the barn and the attic.</summary>
    internal static Material Boards() =>
        HouseBlockoutBuilder.MatTex("Barn_Boards", "weathered_planks", 2f, new Color(0.92f, 0.84f, 0.74f), 0.1f);

    private static void BuildBarnAndCellar(Transform a, Material wood, Material plank, Material wall, Material furn, Material hay)
    {
        GameObject g = a.gameObject;
        // Barn shell: x 6..12, z -5..0 (south of the kitchen). Door_Barn is in the front wall at x = 11.
        Material boards = Boards();
        HouseBlockoutBuilder.Wall(g, true, -5f, 6f, 12f, new float[0], boards);
        HouseBlockoutBuilder.Wall(g, false, 6f, -5f, 0f, new float[0], boards);
        HouseBlockoutBuilder.Wall(g, false, 12f, -5f, 0f, new float[0], boards);
        HouseBlockoutBuilder.Box("Barn_Ceiling", new Vector3(9f, 2.7f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), plank, a).isStatic = true;

        // Barn floor slab with a 1.3 x 4 m opening (x 10.4..11.7, z -4.8..-0.8) for the cellar ramp.
        HouseBlockoutBuilder.Box("Barn_Floor_A", new Vector3(8.2f, -0.1f, -2.5f), new Vector3(4.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_B", new Vector3(11.9f, -0.1f, -2.5f), new Vector3(0.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_C", new Vector3(11.05f, -0.1f, -0.4f), new Vector3(1.3f, 0.2f, 0.8f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_D", new Vector3(11.05f, -0.1f, -4.9f), new Vector3(1.3f, 0.2f, 0.2f), plank, a);

        // Cellar: floor at y -2.7, damp dark stone walls, a ramp down.
        Material cellarStone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Cellar_Stone.mat") ?? wall;
        HouseBlockoutBuilder.Box("Cellar_Floor", new Vector3(9f, -2.8f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), cellarStone, a);
        HouseBlockoutBuilder.Box("Cellar_WallW", new Vector3(6f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), cellarStone, a);
        HouseBlockoutBuilder.Box("Cellar_WallE", new Vector3(12f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), cellarStone, a);
        HouseBlockoutBuilder.Box("Cellar_WallS", new Vector3(9f, -1.4f, -5f), new Vector3(6.2f, 2.6f, 0.2f), cellarStone, a);
        HouseBlockoutBuilder.Box("Cellar_WallN", new Vector3(9f, -1.4f, 0f), new Vector3(6.2f, 2.6f, 0.2f), cellarStone, a);
        GameObject ramp = HouseBlockoutBuilder.Box("Cellar_Ramp", new Vector3(11.05f, -1.428f, -2.388f), new Vector3(1.3f, 0.2f, 4.35f), plank, a);
        ramp.transform.localEulerAngles = new Vector3(-38.45f, 0f, 0f);

        // Nailed boards covering the cellar trapdoor until pried open with Item_Crowbar!
        GameObject lid = HouseBlockoutBuilder.Box("Cellar_Boards", new Vector3(11.05f, 0.03f, -2.8f), new Vector3(1.34f, 0.06f, 4.04f), wood, a);
        GameObject bar1 = HouseBlockoutBuilder.Box("Crossbar_N", new Vector3(0f, 0.045f, 1.15f), new Vector3(1.36f, 0.04f, 0.16f), furn, lid.transform);
        bar1.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
        Object.DestroyImmediate(bar1.GetComponent<Collider>());
        GameObject bar2 = HouseBlockoutBuilder.Box("Crossbar_S", new Vector3(0f, 0.045f, -1.15f), new Vector3(1.36f, 0.04f, 0.16f), furn, lid.transform);
        bar2.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
        Object.DestroyImmediate(bar2.GetComponent<Collider>());
        BarricadeInteractable bar = lid.AddComponent<BarricadeInteractable>();
        ItemData crowbar = AssetDatabase.LoadAssetAtPath<ItemData>(SoDir + "Items/Item_Crowbar.asset");
        HudMessages hud = Object.FindAnyObjectByType<HudMessages>();
        P(bar, "_requiredTool", crowbar);
        P(bar, "_clearedFlag", "cellar_opened");
        P(bar, "_hud", hud);

        // Barn furnishing (clean layout: zero overlap, Door_Barn X=10.5..11.5 Z=-1..0 completely clear!).
        HouseBlockoutBuilder.Box("Hay_1", new Vector3(6.75f, 0.3f, -2.05f), new Vector3(1.1f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_2", new Vector3(6.75f, 0.3f, -3.05f), new Vector3(1.1f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_3", new Vector3(6.75f, 0.9f, -2.45f), new Vector3(0.9f, 0.6f, 0.7f), hay, a);
        HouseBlockoutBuilder.Box("Trough", new Vector3(8.15f, 0.25f, -4.45f), new Vector3(1.3f, 0.5f, 0.45f), furn, a);
        HouseBlockoutBuilder.Box("Stall_Divider", new Vector3(8.20f, 0.6f, -2.45f), new Vector3(0.1f, 1.2f, 2.0f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Bench", new Vector3(9.55f, 0.4f, -4.45f), new Vector3(1.1f, 0.1f, 0.4f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Crate", new Vector3(8.85f, 0.25f, -0.65f), new Vector3(0.6f, 0.5f, 0.6f), furn, a);
        GameObject lamp = new GameObject("Barn_Lamp");
        lamp.transform.SetParent(a, false);
        lamp.transform.position = new Vector3(8.8f, 2.15f, -2.45f);
        Light l = lamp.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.56f, 0.22f); l.intensity = 0.85f; l.range = 4.4f; l.shadows = LightShadows.None;
        lamp.AddComponent<OilLampFlicker>();
    }

    public static GameObject BuildFigure(string name, Transform parent, Vector3 pos, float yaw, Material mat, bool running = false)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.eulerAngles = new Vector3(0f, yaw, 0f);
        if (MonsterBuilder.Available)
        {
            MonsterBuilder.Attach(root.transform, running, 2.05f);
            return root;
        }
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Karakoncolos.fbx");
        if (model != null)
        {
            // Blender model faces -Z, so the child is turned: the root's +Z is the creature's front.
            GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(model);
            m.name = "Karakoncolos";
            m.transform.SetParent(root.transform, false);
            m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            m.transform.localScale = Vector3.one * 0.85f;
            foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return root;
        }
        // Tall, hunched, with arms that hang too far. Deliberately crude: it is seen for a second.
        Part(root.transform, "Legs", new Vector3(0f, 0.55f, 0f), new Vector3(0.38f, 1.1f, 0.22f), mat);
        Part(root.transform, "Torso", new Vector3(0f, 1.45f, 0.08f), new Vector3(0.5f, 0.85f, 0.3f), mat, new Vector3(12f, 0f, 0f));
        Part(root.transform, "Head", new Vector3(0f, 2.0f, 0.25f), new Vector3(0.26f, 0.32f, 0.26f), mat);
        Part(root.transform, "ArmL", new Vector3(-0.38f, 1.05f, 0.18f), new Vector3(0.1f, 1.4f, 0.1f), mat);
        Part(root.transform, "ArmR", new Vector3(0.38f, 1.05f, 0.18f), new Vector3(0.1f, 1.4f, 0.1f), mat);
        return root;
    }

    private static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3? euler = null)
    {
        GameObject p = HouseBlockoutBuilder.Box(name, pos, size, mat, parent);
        Object.DestroyImmediate(p.GetComponent<BoxCollider>());   // visual only: never blocks the player
        if (euler.HasValue) p.transform.localEulerAngles = euler.Value;
    }

    /// <summary>
    /// Builds an antique Anatolian rocking wooden baby cradle (bebek besigi) with slatted rails,
    /// curved rockers, folded dark crimson-stained swaddle cloth, and autonomous CribRocker motion.
    /// </summary>
    public static GameObject BuildWoodenCrib(Transform parent, string name, Vector3 pos, float yaw, Material wood, bool alwaysRock)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = pos;
        root.transform.eulerAngles = new Vector3(0f, yaw, 0f);

        // Pivot slightly above floor so the cradle rocks smoothly on its wooden runners
        GameObject body = new GameObject("CribBody");
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.14f, 0f);

        Material cloth = HouseBlockoutBuilder.Mat("Crib_Swaddle", new Color(0.72f, 0.68f, 0.60f), 0.08f);
        Material stain = HouseBlockoutBuilder.Mat("Crib_BloodStain", new Color(0.22f, 0.03f, 0.025f), 0.12f);
        Material ticking = FinaleBuilder.Textured("Crib_Ticking", "fabric_pattern_07", new Color(0.56f, 0.46f, 0.32f), 0.03f);
        ticking.SetTextureScale("_BaseMap", Vector2.one * 3f);
        EditorUtility.SetDirty(ticking);
        Material straw = HouseBlockoutBuilder.Mat("Crib_Straw", new Color(0.52f, 0.40f, 0.18f), 0.05f);

        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        CribPart(body.transform, "CribFrame", CribFrame().Save("Crib_Frame"), wood);
        CribPart(body.transform, "Mattress", CribMattress().Save("Crib_Mattress"), ticking, straw);
        CribPart(body.transform, "Swaddle", CribSwaddle().Save("Crib_Swaddle"), cloth, stain);

        // Add subtle bounding collider on root so player can't walk through the cradle
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.42f, 0f);
        bc.size = new Vector3(0.64f, 0.84f, 1.0f);

        CribRocker rocker = body.AddComponent<CribRocker>();
        P(rocker, "_alwaysRock", alwaysRock);
        return root;
    }

    private static void CribPart(Transform parent, string name, Mesh mesh, params Material[] materials)
    {
        GameObject g = FinaleBuilder.Node(name, parent, mesh, materials);
        g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    // In the space of CribBody: the floor is 0.14 below it, the head is toward +z.
    private static MemoryMesh CribFrame()
    {
        MemoryMesh m = new MemoryMesh();
        void Rod(float radius, int sides, params Vector3[] path)
        {
            float[] radii = new float[path.Length];
            for (int i = 0; i < radii.Length; i++) radii[i] = radius;
            m.Tube(0, path, radii, sides);
        }
        void Plank(Vector3 centre, Vector3 size, float roll) =>
            m.Box(0, centre, size, Quaternion.Euler(0f, 0f, roll), new Vector2(centre.x + centre.z, centre.y));

        // Two bowed runners.
        foreach (float z in new[] { -0.43f, 0.43f })
        {
            Vector3[] path = new Vector3[11];
            for (int i = 0; i < path.Length; i++)
            {
                float u = i / 5f - 1f;
                path[i] = new Vector3(u * 0.37f, -0.115f + 0.075f * u * u, z);
            }
            Rod(0.024f, 8, path);
        }

        // Turned corner posts with knobs.
        foreach (float x in new[] { -0.26f, 0.26f })
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                m.Tube(0, new[] { new Vector3(x, -0.1f, z), new Vector3(x, 0.04f, z), new Vector3(x, 0.09f, z), new Vector3(x, 0.45f, z), new Vector3(x, 0.5f, z), new Vector3(x, 0.565f, z) },
                    new[] { 0.028f, 0.028f, 0.021f, 0.021f, 0.028f, 0.017f }, 10);
                m.Lump(0, new Vector3(x, 0.59f, z), new Vector3(0.028f, 0.032f, 0.028f), 1f, 0f, new System.Random(3), 6, 10);
            }

        // The floor of the cradle, and head and foot boards with an arched top cut from narrow strips.
        for (int i = -2; i <= 2; i++) Plank(new Vector3(i * 0.103f, 0.055f, 0f), new Vector3(0.098f, 0.028f, 0.9f), 0f);
        foreach (float end in new[] { -0.45f, 0.45f })
        {
            float crown = end > 0f ? 0.52f : 0.46f;
            for (int i = -5; i <= 5; i++)
            {
                float u = i / 5.6f, top = crown - 0.11f * u * u;
                Plank(new Vector3(i * 0.044f, (0.05f + top) * 0.5f, end), new Vector3(0.045f, top - 0.05f, 0.026f), 0f);
            }
        }

        // Rails and spindles down both sides; one spindle has slipped.
        foreach (float x in new[] { -0.26f, 0.26f })
        {
            Rod(0.019f, 8, new Vector3(x, 0.43f, -0.45f), new Vector3(x, 0.43f, 0.45f));
            Rod(0.015f, 6, new Vector3(x, 0.1f, -0.45f), new Vector3(x, 0.1f, 0.45f));
            for (int i = -3; i <= 3; i++)
            {
                float z = i * 0.11f;
                float slip = x > 0f && i == 1 ? 0.055f : 0f;
                m.Tube(0, new[] { new Vector3(x, 0.1f, z), new Vector3(x, 0.18f, z + slip * 0.25f), new Vector3(x, 0.265f, z + slip * 0.5f),
                    new Vector3(x, 0.35f, z + slip * 0.75f), new Vector3(x, 0.43f, z + slip) }, new[] { 0.008f, 0.012f, 0.0085f, 0.012f, 0.008f }, 7);
            }
        }

        // The bar the mother rocked it by, from head board to foot board.
        Rod(0.018f, 8, new Vector3(0f, 0.5f, -0.45f), new Vector3(0f, 0.6f, -0.41f), new Vector3(0f, 0.625f, -0.3f),
            new Vector3(0f, 0.63f, 0.3f), new Vector3(0f, 0.615f, 0.41f), new Vector3(0f, 0.53f, 0.45f));
        return m;
    }

    // The height of the straw mattress: sagging in the middle where something lay for a long time, lumpy, down at the edges.
    private static float CribBed(float x, float z)
    {
        float u = Mathf.Clamp(x / 0.232f, -1f, 1f), v = Mathf.Clamp(z / 0.42f, -1f, 1f);
        float swell = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(u, 6f))) * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(v, 6f)));
        float sag = 0.04f * Mathf.Exp(-(u * u * 3f + v * v * 4f));
        float lumps = (Mathf.PerlinNoise(x * 17f + 4f, z * 17f + 9f) - 0.5f) * 0.022f;
        return 0.073f + swell * (0.062f + lumps) - sag;
    }

    // A patch of cloth: rows along +z, faces up.
    private static void CribCloth(MemoryMesh m, int sub, int nx, int nz, System.Func<float, float, Vector3> at)
    {
        int first = m.Count;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                Vector3 p = at(i / (nx - 1f), j / (nz - 1f));
                m.Add(p, new Vector2(p.x, p.z));
            }
        for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = first + j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                m.Triangle(sub, a, c, b);
                m.Triangle(sub, b, c, d);
            }
    }

    private static MemoryMesh CribMattress()
    {
        MemoryMesh m = new MemoryMesh();
        CribCloth(m, 0, 17, 29, (u, v) =>
        {
            float x = Mathf.Lerp(-0.232f, 0.232f, u), z = Mathf.Lerp(-0.42f, 0.42f, v);
            return new Vector3(x, CribBed(x, z), z);
        });

        // Straw working out of the seams.
        System.Random random = new System.Random(11);
        float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
        for (int i = 0; i < 60; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f, z = Next(-0.4f, 0.4f);
            Vector3 from = new Vector3(side * 0.21f, Next(0.077f, 0.095f), z);
            Vector3 to = new Vector3(side * Next(0.235f, 0.285f), from.y + Next(-0.012f, 0.045f), z + Next(-0.045f, 0.045f));
            m.Tube(1, new[] { from, to }, new[] { 0.0022f, 0.0006f }, 3);
        }
        return m;
    }

    // A thin cloth left rumpled over the middle, with the dark mark on it.
    private static MemoryMesh CribSwaddle()
    {
        MemoryMesh m = new MemoryMesh();
        float Fold(float x, float z) => CribBed(x, z) + 0.006f + Mathf.Abs(Mathf.Sin(x * 31f + z * 12f)) * 0.014f
            + Mathf.PerlinNoise(x * 23f, z * 19f) * 0.012f;
        CribCloth(m, 0, 19, 23, (u, v) =>
        {
            float x = Mathf.Lerp(-0.165f, 0.17f, u) + Mathf.Sin(v * 7f) * 0.014f, z = Mathf.Lerp(-0.13f, 0.27f, v) + (u - 0.5f) * 0.07f;
            float edge = Mathf.Clamp01(Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 8f);
            return new Vector3(x, Mathf.Lerp(CribBed(x, z) + 0.002f, Fold(x, z), edge), z);
        });
        CribCloth(m, 1, 9, 9, (u, v) =>
        {
            float a = u * 2f - 1f, b = v * 2f - 1f;
            // The square is pulled in to a ragged blot.
            float ragged = 0.75f + 0.4f * Mathf.PerlinNoise(a * 2.1f + 7f, b * 2.1f + 2f);
            float x = 0.02f + a * Mathf.Sqrt(1f - b * b * 0.5f) * 0.065f * ragged, z = 0.06f + b * Mathf.Sqrt(1f - a * a * 0.5f) * 0.085f * ragged;
            return new Vector3(x, Fold(x, z) + 0.0025f, z);
        });
        return m;
    }
}
