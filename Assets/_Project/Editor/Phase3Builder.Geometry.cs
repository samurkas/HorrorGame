using UnityEditor;
using UnityEngine;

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

        // Two angled rocking runners at bottom
        Part(body.transform, "RockerN", new Vector3(0f, -0.10f, 0.44f), new Vector3(0.68f, 0.045f, 0.05f), wood);
        Part(body.transform, "RockerS", new Vector3(0f, -0.10f, -0.44f), new Vector3(0.68f, 0.045f, 0.05f), wood);
        // Base bed & 4 corner posts
        Part(body.transform, "Base", new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.04f, 0.94f), wood);
        foreach (float sx in new[] { -0.26f, 0.26f })
            foreach (float sz in new[] { -0.45f, 0.45f })
                Part(body.transform, "Post", new Vector3(sx, 0.28f, sz), new Vector3(0.045f, 0.62f, 0.045f), wood);
        // Headboard, footboard & top rails
        Part(body.transform, "Headboard", new Vector3(0f, 0.30f, 0.45f), new Vector3(0.56f, 0.42f, 0.035f), wood);
        Part(body.transform, "Footboard", new Vector3(0f, 0.28f, -0.45f), new Vector3(0.56f, 0.38f, 0.035f), wood);
        Part(body.transform, "RailL", new Vector3(-0.26f, 0.46f, 0f), new Vector3(0.035f, 0.035f, 0.92f), wood);
        Part(body.transform, "RailR", new Vector3(0.26f, 0.46f, 0f), new Vector3(0.035f, 0.035f, 0.92f), wood);
        // Side slats
        for (int i = -3; i <= 3; i++)
        {
            float sz = i * 0.115f;
            Part(body.transform, "SlatL_" + i, new Vector3(-0.26f, 0.26f, sz), new Vector3(0.022f, 0.36f, 0.022f), wood);
            Part(body.transform, "SlatR_" + i, new Vector3(0.26f, 0.26f, sz), new Vector3(0.022f, 0.36f, 0.022f), wood);
        }
        // Overhead wooden rocker handle bar (classic Anatolian cradle)
        Part(body.transform, "TopArch", new Vector3(0f, 0.62f, 0f), new Vector3(0.035f, 0.035f, 0.94f), wood);
        // Folded swaddle blanket & faint crimson stain inside the empty cradle
        Part(body.transform, "Mattress", new Vector3(0f, 0.11f, 0f), new Vector3(0.48f, 0.07f, 0.84f), cloth);
        Part(body.transform, "SwaddleFold", new Vector3(0.02f, 0.16f, 0.08f), new Vector3(0.32f, 0.055f, 0.42f), cloth, new Vector3(0f, 12f, 0f));
        Part(body.transform, "SwaddleStain", new Vector3(0.03f, 0.19f, 0.05f), new Vector3(0.14f, 0.012f, 0.18f), stain, new Vector3(0f, -18f, 0f));

        // Add subtle bounding collider on root so player can't walk through the cradle
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.42f, 0f);
        bc.size = new Vector3(0.64f, 0.84f, 1.0f);

        CribRocker rocker = body.AddComponent<CribRocker>();
        P(rocker, "_alwaysRock", alwaysRock);
        return root;
    }
}
