using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 5 (vertical slice polish) additions to the game scene: tutorial hints now; exterior world,
/// lighting bake setup and more are added here as the phase progresses.
/// Runs automatically inside "Player, Props and HUD"; also available as its own menu item.
/// </summary>
public static class Phase5Builder
{
    private static void P(Object o, string prop, object v) => HouseBlockoutBuilder.SetProp(o, prop, v);

    [MenuItem("Zemheri/Build/Phase 5 Polish")]
    public static void Build()
    {
        GameObject horror = GameObject.Find("Horror");
        GameObject player = GameObject.Find("Player");
        GameObject hud = GameObject.Find("HUD");
        if (horror == null || player == null || hud == null)
        {
            Debug.LogWarning("[Zemheri] Build 'Player, Props and HUD' first.");
            return;
        }

        TutorialHints old = horror.GetComponent<TutorialHints>();
        if (old != null) Object.DestroyImmediate(old);
        TutorialHints hints = horror.AddComponent<TutorialHints>();
        P(hints, "_night", horror.GetComponent<NightManager>());
        P(hints, "_input", player.GetComponent<PlayerInputReader>());
        P(hints, "_hud", hud.GetComponent<HudMessages>());
        P(hints, "_cold", player.GetComponent<ColdSystem>());
        BuildExterior();
        MysteryBuilder.Build();
        Debug.Log("[Zemheri] Phase 5 polish built.");
    }

    // ---------- Exterior world (seen through the windows) ----------

    private static void BuildExterior()
    {
        Object.DestroyImmediate(GameObject.Find("Exterior"));
        GameObject root = new GameObject("Exterior");
        Material snow = HouseBlockoutBuilder.MatTex("Exterior_Snow", "snow_02", 30f, new Color(0.55f, 0.6f, 0.72f), 0.25f);
        Material spruce = HouseBlockoutBuilder.Mat("Exterior_Spruce", new Color(0.025f, 0.04f, 0.04f), 0.05f);

        // Snow ground as four slabs around the house footprint, so it never covers the cellar opening.
        const float x0 = -0.4f, x1 = 12.4f, z0 = -5.4f, z1 = 11.4f, far = 90f, thick = 0.4f;
        Slab(root.transform, "Snow_W", new Vector3(x0 - far * 0.5f, -thick * 0.5f, 3f), new Vector3(far, thick, far * 2f), snow);
        Slab(root.transform, "Snow_E", new Vector3(x1 + far * 0.5f, -thick * 0.5f, 3f), new Vector3(far, thick, far * 2f), snow);
        Slab(root.transform, "Snow_S", new Vector3((x0 + x1) * 0.5f, -thick * 0.5f, z0 - far * 0.5f), new Vector3(x1 - x0, thick, far), snow);
        Slab(root.transform, "Snow_N", new Vector3((x0 + x1) * 0.5f, -thick * 0.5f, z1 + far * 0.5f), new Vector3(x1 - x0, thick, far), snow);

        Mesh tree = SpruceMesh();
        Random.InitState(11);
        Vector3 c = new Vector3(6f, 0f, 3f);
        for (int i = 0; i < 90; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            float r = Random.Range(15f, 55f);
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            GameObject t = new GameObject("Spruce" + i);
            t.transform.SetParent(root.transform, false);
            t.transform.position = p;
            t.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            float h = Random.Range(7f, 12f);
            t.transform.localScale = new Vector3(h * 0.38f, h, h * 0.38f);
            t.AddComponent<MeshFilter>().sharedMesh = tree;
            MeshRenderer mr = t.AddComponent<MeshRenderer>();
            mr.sharedMaterial = spruce;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.isStatic = true;
        }

        // A few far-off village windows glowing through the fog.
        const string glowPath = "Assets/_Project/Materials/Exterior_VillageGlow.mat";
        Material glow = AssetDatabase.LoadAssetAtPath<Material>(glowPath);
        if (glow == null)
        {
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Exterior_VillageGlow", color = new Color(1f, 0.62f, 0.25f) };
            AssetDatabase.CreateAsset(glow, glowPath);
        }
        Vector3[] lights = { new Vector3(-30f, 3.5f, -22f), new Vector3(-36f, 2.8f, -16f), new Vector3(46f, 3.2f, -28f), new Vector3(52f, 3f, 20f), new Vector3(-34f, 3.2f, 34f), new Vector3(20f, 3f, 48f) };
        for (int i = 0; i < lights.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "VillageWindow" + i;
            q.transform.SetParent(root.transform, false);
            q.transform.position = lights[i];
            q.transform.localScale = new Vector3(1.1f, 0.8f, 1f);
            q.transform.rotation = Quaternion.LookRotation(c - lights[i]) * Quaternion.Euler(0f, 180f, 0f);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.GetComponent<MeshRenderer>().sharedMaterial = glow;
            q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static void Slab(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
    {
        HouseBlockoutBuilder.Box(name, pos, size, m, parent).isStatic = true;
    }

    // Three stacked cones (unit height, unit radius at the base): a cheap spruce silhouette.
    private static Mesh SpruceMesh()
    {
        const string path = "Assets/_Project/Models/Generated/SpruceSilhouette.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>();
        System.Collections.Generic.List<int> tri = new System.Collections.Generic.List<int>();
        const int seg = 8;
        float[,] tiers = { { 0.12f, 0.50f, 1f }, { 0.38f, 0.72f, 0.72f }, { 0.60f, 0.95f, 0.46f } };  // y0, y1, base radius
        for (int k = 0; k < 3; k++)
        {
            int b = v.Count;
            for (int s = 0; s < seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a) * tiers[k, 2], tiers[k, 0], Mathf.Sin(a) * tiers[k, 2]));
            }
            v.Add(new Vector3(0f, tiers[k, 1], 0f));
            for (int s = 0; s < seg; s++) { tri.Add(b + s); tri.Add(b + seg); tri.Add(b + (s + 1) % seg); }
        }
        Mesh m = new Mesh { name = "SpruceSilhouette" };
        m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
