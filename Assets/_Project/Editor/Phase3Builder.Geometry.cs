using UnityEditor;
using UnityEngine;

/// <summary>
/// Barn and cellar annex geometry plus Karakoncolos figure instantiation for Phase3Builder.
/// </summary>
public static partial class Phase3Builder
{
    private static void BuildBarnAndCellar(Transform a, Material wood, Material plank, Material wall, Material furn, Material hay)
    {
        GameObject g = a.gameObject;
        // Barn shell: x 6..12, z -5..0 (south of the kitchen). Door_Barn is in the front wall at x = 11.
        HouseBlockoutBuilder.Wall(g, true, -5f, 6f, 12f, new float[0], wood);
        HouseBlockoutBuilder.Wall(g, false, 6f, -5f, 0f, new float[0], wood);
        HouseBlockoutBuilder.Wall(g, false, 12f, -5f, 0f, new float[0], wood);
        HouseBlockoutBuilder.Box("Barn_Ceiling", new Vector3(9f, 2.7f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), plank, a).isStatic = true;

        // Barn floor slab with a 1.3 x 4 m opening (x 10.4..11.7, z -4.8..-0.8) for the cellar ramp.
        HouseBlockoutBuilder.Box("Barn_Floor_A", new Vector3(8.2f, -0.1f, -2.5f), new Vector3(4.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_B", new Vector3(11.9f, -0.1f, -2.5f), new Vector3(0.4f, 0.2f, 5.2f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_C", new Vector3(11.05f, -0.1f, -0.4f), new Vector3(1.3f, 0.2f, 0.8f), plank, a);
        HouseBlockoutBuilder.Box("Barn_Floor_D", new Vector3(11.05f, -0.1f, -4.9f), new Vector3(1.3f, 0.2f, 0.2f), plank, a);

        // Cellar: floor at y -2.7, earth/stone walls, a ramp down.
        HouseBlockoutBuilder.Box("Cellar_Floor", new Vector3(9f, -2.8f, -2.5f), new Vector3(6.4f, 0.2f, 5.4f), plank, a);
        HouseBlockoutBuilder.Box("Cellar_WallW", new Vector3(6f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallE", new Vector3(12f, -1.4f, -2.5f), new Vector3(0.2f, 2.6f, 5.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallS", new Vector3(9f, -1.4f, -5f), new Vector3(6.2f, 2.6f, 0.2f), wall, a);
        HouseBlockoutBuilder.Box("Cellar_WallN", new Vector3(9f, -1.4f, 0f), new Vector3(6.2f, 2.6f, 0.2f), wall, a);
        GameObject ramp = HouseBlockoutBuilder.Box("Cellar_Ramp", new Vector3(11.05f, -1.433f, -2.744f), new Vector3(1.3f, 0.2f, 4.83f), plank, a);
        ramp.transform.localEulerAngles = new Vector3(-34f, 0f, 0f);

        // Boards covering the opening until night 11 ("the trapdoor is open").
        GameObject lid = HouseBlockoutBuilder.Box("Cellar_Boards", new Vector3(11.05f, 0.03f, -2.8f), new Vector3(1.3f, 0.06f, 4.0f), wood, a);
        Only(lid, 0, 10);

        // Barn furnishing.
        HouseBlockoutBuilder.Box("Hay_1", new Vector3(7.0f, 0.3f, -1.0f), new Vector3(1.4f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_2", new Vector3(6.8f, 0.3f, -2.2f), new Vector3(1.0f, 0.6f, 0.8f), hay, a);
        HouseBlockoutBuilder.Box("Hay_3", new Vector3(7.2f, 0.9f, -1.2f), new Vector3(1.0f, 0.6f, 0.7f), hay, a);
        HouseBlockoutBuilder.Box("Trough", new Vector3(8.6f, 0.25f, -3.8f), new Vector3(1.6f, 0.5f, 0.5f), furn, a);
        HouseBlockoutBuilder.Box("Stall_Divider", new Vector3(8.5f, 0.6f, -2.6f), new Vector3(0.1f, 1.2f, 2.0f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Bench", new Vector3(9.8f, 0.4f, -4.5f), new Vector3(1.4f, 0.1f, 0.4f), furn, a);
        HouseBlockoutBuilder.Box("Barn_Crate", new Vector3(10.0f, 0.25f, -1.0f), new Vector3(0.6f, 0.5f, 0.6f), furn, a);
        GameObject lamp = new GameObject("Barn_Lamp");
        lamp.transform.SetParent(a, false);
        lamp.transform.position = new Vector3(9f, 1.7f, -2.5f);
        Light l = lamp.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.intensity = 0.9f; l.range = 6f; l.shadows = LightShadows.None;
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
}
