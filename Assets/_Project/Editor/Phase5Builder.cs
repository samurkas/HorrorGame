using UnityEditor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        P(hints, "_input", player.GetComponent<PlayerInputReader>());
        P(hints, "_hud", hud.GetComponent<HudMessages>());
        P(hints, "_cold", player.GetComponent<ColdSystem>());
        BuildExterior();
        BuildHealthBar();
        MysteryBuilder.BuildUnscaled();
        AtticBuilder.BuildUnscaled();
        Phase6Builder.Build();
        IntroPrologueBuilder.BuildUnscaled();
        Debug.Log("[Zemheri] Phase 5 polish built.");
    }

    // ---------- Exterior world (seen through the windows) ----------

    private static void BuildExterior()
    {
        Object.DestroyImmediate(GameObject.Find("Exterior"));
        GameObject root = new GameObject("Exterior");
        Material snow = HouseBlockoutBuilder.MatTex("Exterior_Snow", "snow_02", 30f, new Color(0.70f, 0.74f, 0.82f), 0.10f);
        Material spruce = HouseBlockoutBuilder.Mat("Exterior_Spruce", new Color(0.015f, 0.022f, 0.024f), 0.04f);
        spruce.enableInstancing = true;
        EditorUtility.SetDirty(spruce);

        // Snow ground as four slabs around the house footprint, so it never covers the cellar opening.
        const float x0 = -0.2f, x1 = 12.2f, z0 = -5.1f, z1 = 11.2f, far = 90f, thick = 0.4f;
        Slab(root.transform, "Snow_W", new Vector3(x0 - far * 0.5f, -thick * 0.5f, 3f), new Vector3(far, thick, far * 2f), snow);
        Slab(root.transform, "Snow_E", new Vector3(x1 + far * 0.5f, -thick * 0.5f, 3f), new Vector3(far, thick, far * 2f), snow);
        Slab(root.transform, "Snow_S", new Vector3((x0 + x1) * 0.5f, -thick * 0.5f, z0 - far * 0.5f), new Vector3(x1 - x0, thick, far), snow);
        Slab(root.transform, "Snow_N", new Vector3((x0 + x1) * 0.5f, -thick * 0.5f, z1 + far * 0.5f), new Vector3(x1 - x0, thick, far), snow);
        // Ground in front of the (locked) front door, beside the barn/cellar annex.
        Slab(root.transform, "Snow_Front", new Vector3((x0 + 5.9f) * 0.5f, -thick * 0.5f, (z0 + -0.2f) * 0.5f), new Vector3(5.9f - x0, thick, -0.2f - z0), snow);

        BuildYard(root.transform);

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
            LODGroup lod = t.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.04f, new Renderer[] { mr }) });
            lod.RecalculateBounds();
            GameObjectUtility.SetStaticEditorFlags(t, StaticEditorFlags.BatchingStatic);
        }

        // A few far-off village windows glowing dimly through the fog. YardBuilder keeps their places and draws
        // the houses round them.
        const string glowPath = "Assets/_Project/Materials/Exterior_VillageGlow.mat";
        Material glow = AssetDatabase.LoadAssetAtPath<Material>(glowPath);
        if (glow == null)
        {
            glow = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Exterior_VillageGlow" };
            AssetDatabase.CreateAsset(glow, glowPath);
        }
        glow.SetColor("_BaseColor", new Color(0.45f, 0.27f, 0.10f));
        EditorUtility.SetDirty(glow);
        Vector3[] lights = { new Vector3(-30f, 3.5f, -22f), new Vector3(-36f, 2.8f, -16f), new Vector3(46f, 3.2f, -28f), new Vector3(52f, 3f, 20f), new Vector3(-34f, 3.2f, 34f), new Vector3(20f, 3f, 48f) };
        for (int i = 0; i < lights.Length; i++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "VillageWindow" + i;
            q.transform.SetParent(root.transform, false);
            q.transform.position = lights[i];
            q.transform.localScale = new Vector3(0.24f, 0.18f, 1f) / HouseScaler.Factor;   // 0.24 x 0.18 m once the house is scaled
            q.transform.rotation = Quaternion.LookRotation(c - lights[i]) * Quaternion.Euler(0f, 180f, 0f);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.GetComponent<MeshRenderer>().sharedMaterial = glow;
            q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static void BuildHealthBar()
    {
        Transform hud = GameObject.Find("HUD").transform;
        ColdSystem cold = GameObject.Find("Player").GetComponent<ColdSystem>();
        GameObject root = new GameObject("HealthBar", typeof(RectTransform), typeof(CanvasGroup), typeof(HealthBarUI));
        root.transform.SetParent(hud, false);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(36f, 74f);
        rt.sizeDelta = new Vector2(340f, 24f);
        GameObject back = Phase4Builder.Panel(root.transform, "Back", new Color(0f, 0f, 0f, 0.55f));
        back.GetComponent<Image>().raycastTarget = false;
        GameObject fillGo = Phase4Builder.Panel(root.transform, "Fill", new Color(0.75f, 0.2f, 0.18f, 1f));
        fillGo.GetComponent<Image>().raycastTarget = false;
        RectTransform fr = fillGo.GetComponent<RectTransform>();
        fr.offsetMin = new Vector2(3f, 3f); fr.offsetMax = new Vector2(-3f, -3f);
        TextMeshProUGUI label = Phase4Builder.Label(root.transform, "Label", "ui.health", 20f, TextAlignmentOptions.Left, new Vector2(0f, 26f), new Vector2(360f, 28f));
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0f, 1f);
        label.rectTransform.pivot = new Vector2(0f, 0f);
        label.rectTransform.anchoredPosition = new Vector2(2f, 2f);
        HealthBarUI ui = root.GetComponent<HealthBarUI>();
        HouseBlockoutBuilder.SetProp(ui, "_cold", cold);
        HouseBlockoutBuilder.SetProp(ui, "_group", root.GetComponent<CanvasGroup>());
        HouseBlockoutBuilder.SetProp(ui, "_fill", fillGo.GetComponent<Image>());
        root.GetComponent<CanvasGroup>().alpha = 0f;
        root.GetComponent<CanvasGroup>().blocksRaycasts = false;
    }

    // Walkable yard: sheltered-space triggers (for the cold), invisible fence, woodpile, well, porch light.
    private static void BuildYard(Transform root)
    {
        // Slightly overlap Z=0 threshold so standing inside Door_Barn never briefly triggers IsOutdoors!
        Shelter(root, "Indoor_House", new Vector3(6f, 0.9f, 5.45f), new Vector3(11.9f, 3.6f, 11.1f));
        Shelter(root, "Indoor_Annex", new Vector3(9f, -0.6f, -2.45f), new Vector3(5.9f, 4.8f, 5.1f));

        // Invisible fence expanded west past Exterior_Graveyard (-7.8, 0, 4.2) so players can walk to the graves!
        Fence(root, "Fence_W", new Vector3(-11.5f, 1.5f, 3.5f), new Vector3(0.4f, 3f, 26f));
        Fence(root, "Fence_E", new Vector3(18f, 1.5f, 3.5f), new Vector3(0.4f, 3f, 26f));
        Fence(root, "Fence_S", new Vector3(3.25f, 1.5f, -9f), new Vector3(29.9f, 3f, 0.4f));
        Fence(root, "Fence_N", new Vector3(3.25f, 1.5f, 16f), new Vector3(29.9f, 3f, 0.4f));

        Material wood = HouseBlockoutBuilder.MatTex("Yard_Wood", "weathered_planks", 1f, new Color(0.4f, 0.36f, 0.32f), 0.1f);
        Material stone = HouseBlockoutBuilder.Mat("Yard_Stone", new Color(0.18f, 0.19f, 0.2f), 0.1f);
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 4; j++)
                HouseBlockoutBuilder.Box("Log_" + i + "_" + j, new Vector3(-1.2f, 0.15f + i * 0.28f, 8.2f + j * 0.34f), new Vector3(0.5f, 0.26f, 0.32f), wood, root);
        GameObject wellBase = HouseBlockoutBuilder.Box("Well_Base", new Vector3(-3.5f, 0.4f, 1.5f), new Vector3(1.2f, 0.8f, 1.2f), stone, root);
        Material wellAbyss = HouseBlockoutBuilder.Mat("Well_Abyss", new Color(0.01f, 0.015f, 0.022f), 0.7f);
        GameObject wellTop = HouseBlockoutBuilder.Box("Well_ShaftDark", new Vector3(0f, 0.505f, 0f), new Vector3(0.70f, 0.02f, 0.70f), wellAbyss, wellBase.transform);
        Object.DestroyImmediate(wellTop.GetComponent<Collider>());
        WellInteractable wellInt = wellBase.AddComponent<WellInteractable>();
        P(wellInt, "_echoClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/well_echo_eerie.wav"));
        P(wellInt, "_stingClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX/monster_sting_dark.wav"));
        HouseBlockoutBuilder.Box("Well_PostL", new Vector3(-4.05f, 1.4f, 1.5f), new Vector3(0.1f, 1.2f, 0.1f), wood, root);
        HouseBlockoutBuilder.Box("Well_PostR", new Vector3(-2.95f, 1.4f, 1.5f), new Vector3(0.1f, 1.2f, 0.1f), wood, root);
        HouseBlockoutBuilder.Box("Well_Roof", new Vector3(-3.5f, 2.05f, 1.5f), new Vector3(1.4f, 0.1f, 1.3f), wood, root);

        // Firewood for the stove: neatly spaced atop the yard woodpile with zero collider overlap.
        ItemData woodItem = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Item_Wood t:ItemData")[0]));
        Material logM = HouseBlockoutBuilder.Mat("Wood_Log", new Color(0.3f, 0.2f, 0.12f), 0.1f);
        for (int i = 0; i < 5; i++)
        {
            GameObject log = HouseBlockoutBuilder.Box("Pickup_YardWood_" + i, new Vector3(-1.2f, 0.91f, 8.05f + i * 0.28f), new Vector3(0.44f, 0.11f, 0.11f), logM, root);
            log.transform.localEulerAngles = new Vector3(0f, (i - 2) * 5f, 0f);
            HouseBlockoutBuilder.SetProp(log.AddComponent<PickupItem>(), "_item", woodItem);
        }

        // Presence traces: the prints of heavy boots (the bare feet in the snow are a child's, see YardBuilder)
        EnsureBootTexture(out Material leftBoot, out Material rightBoot);
        Trail(root, leftBoot, rightBoot, new Vector3(-1.6f, 0f, 6.3f), new Vector3(-3.6f, 0f, 8.9f), 3, true);      // last steps to the door
        Trail(root, leftBoot, rightBoot, new Vector3(-3.6f, 0f, 8.9f), new Vector3(-5.6f, 0f, 14f), 7, true);      // the full trail out of the forest
        Trail(root, leftBoot, rightBoot, new Vector3(-1.4f, 0f, 5.6f), new Vector3(-3.0f, 0f, 2.6f), 11, false);   // and on to the well

        GameObject lamp = new GameObject("PorchLight");
        lamp.transform.SetParent(root, false);
        lamp.transform.position = new Vector3(-0.7f, 2.2f, 6f);
        Light l = lamp.AddComponent<Light>();
        l.type = LightType.Point; l.range = 4.8f; l.intensity = 0.72f; l.color = new Color(1f, 0.52f, 0.18f); l.shadows = LightShadows.None;
    }

    // Left and right boot, the same painted sole seen mirrored.
    private static void EnsureBootTexture(out Material left, out Material right)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Textures");
        Texture2D sole = BootTexture();
        left = BootMaterial("Yard_BootPrint", sole, false);
        right = BootMaterial("Yard_BootPrint_R", sole, true);
    }

    private static Material BootMaterial(string name, Texture2D sole, bool mirrored)
    {
        Material m = FinaleBuilder.Asset(name, "Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", sole);
        m.SetTextureScale("_BaseMap", new Vector2(mirrored ? -1f : 1f, 1f));
        m.SetTextureOffset("_BaseMap", new Vector2(mirrored ? 1f : 0f, 0f));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.12f);
        m.SetFloat("_Metallic", 0f);
        FinaleBuilder.Blend(m, false);
        return m;
    }

    // The sole of a heavy winter boot pressed into snow, toe up: cleated forefoot and heel, a narrow waist between,
    // shadowed inside, with a pale rim of pushed-up snow.
    private static Texture2D BootTexture() => FinaleBuilder.Paint("Yard_BootPrint", 128, 256, (u, v) =>
    {
        float Blob(float cu, float cv, float ru, float rv, float power) =>
            Mathf.Pow(Mathf.Pow(Mathf.Abs(u - cu) / ru, power) + Mathf.Pow(Mathf.Abs(v - cv) / rv, power), 1f / power);
        float ball = Blob(0.52f, 0.63f, 0.29f, 0.21f, 2.6f);
        float waist = Blob(0.47f, 0.43f, 0.19f, 0.10f, 2f) + 0.1f;
        float heel = Blob(0.48f, 0.26f, 0.23f, 0.09f, 3f);
        float r = Mathf.Min(Mathf.Min(ball, heel), waist) + (Mathf.PerlinNoise(u * 9f, v * 17f) - 0.5f) * 0.14f;
        float inside = 1f - FinaleBuilder.Ease(0.86f, 1.06f, r);
        float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 1.18f) / 0.18f) * 0.05f;
        bool cleat = Mathf.Repeat(v * 19f + Mathf.Abs(u - 0.5f) * 3f, 1f) < 0.45f && (ball < 0.82f || heel < 0.8f);
        Color dent = cleat ? new Color(0.06f, 0.075f, 0.12f) : new Color(0.21f, 0.25f, 0.34f);
        Color colour = Color.Lerp(new Color(0.86f, 0.9f, 1f), dent, inside * 4f);   // dark right up to its soft edge
        colour.a = Mathf.Max(inside * 0.85f, rim);
        return colour;
    });

    // A line of footprints (alternating left/right) between a and b, present from the given night on.
    // The toes point from a to b, or back to a when "towardStart" (the walker came from b).
    private static void Trail(Transform root, Material leftMat, Material rightMat, Vector3 a, Vector3 b, int fromNight, bool towardStart)
    {
        GameObject trail = new GameObject("Trail_N" + fromNight + "_" + (int)(a.x * 10f));
        trail.transform.SetParent(root, false);
        Vector3 dir = (b - a);
        float len = dir.magnitude;
        dir /= len;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.7f));
        for (int i = 0; i <= n; i++)
        {
            Vector3 pos = a + dir * (len * i / n) + side * ((i % 2 == 0) ? 0.17f : -0.17f);
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Print" + i;
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(trail.transform, false);
            q.transform.position = new Vector3(pos.x, 0.012f, pos.z);
            q.transform.rotation = Quaternion.LookRotation(Vector3.down, towardStart ? -dir : dir);
            q.transform.localScale = new Vector3(0.2f, 0.42f, 1f);
            MeshRenderer renderer = q.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = (i % 2 == 0) != towardStart ? rightMat : leftMat;   // which side of the walker it lies on
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        NightOnly no = trail.AddComponent<NightOnly>();
        HouseBlockoutBuilder.SetProp(no, "_fromNight", fromNight);
        HouseBlockoutBuilder.SetProp(no, "_toNight", 0);
    }

    private static void Shelter(Transform root, string name, Vector3 center, Vector3 size)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root, false);
        g.transform.position = center;
        BoxCollider b = g.AddComponent<BoxCollider>();
        b.size = size; b.isTrigger = true;   // trigger so it never blocks movement
        g.AddComponent<IndoorVolume>();
    }

    private static void Fence(Transform root, string name, Vector3 pos, Vector3 size)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root, false);
        g.transform.position = pos;
        g.AddComponent<BoxCollider>().size = size;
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
