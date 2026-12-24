using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Places Poly Haven (CC0) models into the house. Called from PlayerAndPropsBuilder.BuildDecor.
/// Each FBX gets URP Lit materials built from its downloaded textures (cached under Materials/PolyHaven),
/// and a box collider fitted to its bounds so the player cannot walk through it.
/// </summary>
public static class ModelDecorBuilder
{
    const string Root = "Assets/ThirdParty/PolyHaven/";
    const string MatDir = "Assets/_Project/Materials/PolyHaven/";

    public static void Build(Transform decor)
    {
        Directory.CreateDirectory(MatDir);
        Transform d = new GameObject("Models").transform;
        d.SetParent(decor, false);

        // Replaced primitive stand-ins are deleted by name.
        foreach (string n in new[] { "Stool_A", "Stool_B", "Barrel", "Crate", "GF_Chair", "Bedside", "OilLamp_Base_B", "OilLamp_Glass_B", "GasLamp_Base", "GasLamp_Glass" })
            Remove(decor, n);

        // --- Living room (x 0..6, z 0..5)
        Place(d, "painted_wooden_table", new Vector3(4.95f, 0f, 0.85f), 0f, scale: 0.65f);
        GameObject chairLiving = Place(d, "painted_wooden_chair_01", new Vector3(4.25f, 0f, 1.55f), 205f);
        if (chairLiving != null) chairLiving.name = "Shift_Chair_Living";
        Place(d, "WoodenTable_02", new Vector3(4.85f, 0f, 4.35f), 0f, scale: 1.0f);
        Place(d, "wooden_stool_01", new Vector3(1.5f, 0f, 3.65f), 20f);
        Place(d, "wooden_bucket_01", new Vector3(0.55f, 0f, 0.45f), 0f);

        // --- Kitchen (x 6..12, z 0..5)
        GameObject stoolKitchen = Place(d, "wooden_stool_01", new Vector3(8.4f, 0f, 3.05f), 0f);
        if (stoolKitchen != null) stoolKitchen.name = "Shift_Stool_Kitchen";
        Place(d, "wooden_stool_01", new Vector3(9.4f, 0f, 1.2f), 40f);
        Place(d, "brass_pot_01", new Vector3(7.6f, 1.57f, 0.25f), 0f, onSurface: true);
        CopperJug(d, new Vector3(7.1f, 1.57f, 0.25f), 25f);
        Place(d, "wooden_bowl_01", new Vector3(8.05f, 1.57f, 0.25f), 0f, onSurface: true);
        Place(d, "wicker_basket_01", new Vector3(6.55f, 0f, 4.45f), 0f);
        Place(d, "wooden_broom", new Vector3(6.22f, 0f, 3.65f), 90f, lean: 8f);

        // --- Bedroom (x 0..5, z 7..11) — pulled clear of Wall_North and Wardrobe
        Place(d, "old_bed_frame", new Vector3(1.15f, 0f, 9.65f), 0f);
        Place(d, "painted_wooden_nightstand", new Vector3(2.25f, 0f, 10.45f), 0f);
        Place(d, "vintage_oil_lamp", new Vector3(2.40f, 0.56f, 10.45f), 0f, onSurface: true);
        Place(d, "painted_wooden_cabinet", new Vector3(3.55f, 0f, 10.40f), 180f);

        // --- Pantry (x 5..8.5, z 7..11) — doorway X=6.25..7.25, Z=7..8 kept 100% clear!
        WoodenBarrel(d, new Vector3(5.55f, 0f, 10.35f), 0.72f, 20f);
        Place(d, "painted_wooden_shelves", new Vector3(7.05f, 0f, 10.55f), 180f);
        Place(d, "wooden_crate_01", new Vector3(5.55f, 0f, 8.85f), 10f);
        Place(d, "wooden_crate_02", new Vector3(5.55f, 0f, 9.55f), -8f);

        // --- Grandfather's room (x 8.5..12, z 7..11) — clear of Door_Grandfather swing; Chest_North is the coded chest
        GameObject chairGf = Place(d, "painted_wooden_chair_01", new Vector3(9.15f, 0f, 9.35f), 180f);
        if (chairGf != null) chairGf.name = "Shift_Chair_GF";
        Place(d, "Lantern_01", new Vector3(8.85f, 0.8f, 8.45f), 0f, onSurface: true);

        // --- Barn (x 6..12, z -5..0) — clear of Door_Barn & Hay/Stall
        WoodenBarrel(d, new Vector3(6.55f, 0f, -0.65f), 0.7f, 105f);
        Place(d, "wooden_crate_02", new Vector3(6.75f, 0f, -4.25f), 15f);
        Place(d, "wooden_axe", new Vector3(8.6f, 0.85f, -0.1f), 90f, lean: 80f);
        Place(d, "wooden_ladder", new Vector3(6.15f, 0f, -1.35f), 90f, lean: 10f);
    }

    static void Remove(Transform root, string name)
    {
        Transform t = root.Find(name);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    /// <summary>Instantiates the FBX of a Poly Haven model with URP materials and a fitted collider.</summary>
    static GameObject Place(Transform parent, string id, Vector3 pos, float yaw, bool onSurface = false, float lean = 0f, float scale = 1f)
    {
        string fbxPath = FindFbx(id);
        GameObject prefab = fbxPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) : null;
        if (prefab == null) { Debug.LogWarning("Model missing: " + id); return null; }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = id;
        go.transform.rotation = Quaternion.Euler(lean, yaw, 0f) * prefab.transform.rotation;   // keep the FBX axis fix (270 deg X)
        go.transform.localScale = prefab.transform.localScale * scale;
        go.transform.position = pos;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            Material[] src = r.sharedMaterials;
            Material[] dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++) dst[i] = GetMaterial(id, src[i] != null ? src[i].name : id);
            r.sharedMaterials = dst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // Sit the model on the floor/surface: lowest point of its bounds goes to pos.y
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(0f, pos.y - b.min.y, 0f);
        b = WorldBounds(go);

        // Fitted collider: a world-aligned box on a separate sibling (the FBX root carries scale 100 and a 270 deg rotation).
        // Skip old_bed_frame so its tall headboard bounds do not enclose notes placed on Bed_Bedroom's mattress collider.
        if (id != "old_bed_frame" && !onSurface && lean == 0f && b.size.y > 0.25f)
        {
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Quaternion keep = go.transform.rotation;
            go.transform.rotation = prefab.transform.rotation;      // yaw 0, so the measured box is in the prop frame
            Bounds lb = WorldBounds(go);
            Vector3 offset = lb.center - go.transform.position;
            go.transform.rotation = keep;

            GameObject col = new GameObject(id + "_Collider");
            col.transform.SetParent(parent, false);
            col.transform.SetPositionAndRotation(go.transform.position + yawRot * offset, yawRot);
            col.AddComponent<BoxCollider>().size = lb.size;
        }
        return go;
    }

    // The barrel set is a group of casks; one upright cask of it stands here, its foot at "pos", with its own collider.
    static void WoodenBarrel(Transform parent, Vector3 pos, float height, float yaw)
    {
        const string id = "wooden_barrels_01";
        string fbxPath = FindFbx(id);
        GameObject prefab = fbxPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) : null;
        if (prefab == null) { Debug.LogWarning("Model missing: " + id); return; }

        MeshFilter best = null;
        bool bestUpright = false;
        float bestVolume = 0f;
        foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null || f.GetComponent<MeshRenderer>() == null) continue;
            Vector3 size = TurnedSize(f.transform, f.sharedMesh.bounds);
            float wide = Mathf.Max(size.x, size.z), volume = size.x * size.y * size.z;
            bool upright = wide > 0f && size.y / wide > 0.95f && size.y / wide < 2f;
            if (best == null || (upright && !bestUpright) || (upright == bestUpright && volume > bestVolume))
            {
                best = f;
                bestUpright = upright;
                bestVolume = volume;
            }
        }
        if (best == null) { Debug.LogWarning("No mesh in " + id); return; }

        GameObject go = new GameObject("Barrel_Wooden");
        go.transform.SetParent(parent, false);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * best.transform.rotation;
        go.transform.localScale = best.transform.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = best.sharedMesh;
        Material[] src = best.GetComponent<MeshRenderer>().sharedMaterials;
        Material[] dst = new Material[src.Length];
        for (int i = 0; i < src.Length; i++) dst[i] = GetMaterial(id, src[i] != null ? src[i].name : id);
        go.AddComponent<MeshRenderer>().sharedMaterials = dst;

        Bounds b = WorldBounds(go);
        go.transform.localScale *= height / b.size.y;
        b = WorldBounds(go);
        go.transform.position += pos - new Vector3(b.center.x, b.min.y, b.center.z);
        b = WorldBounds(go);

        GameObject col = new GameObject("Barrel_Wooden_Collider");
        col.transform.SetParent(parent, false);
        col.transform.position = b.center;
        col.AddComponent<BoxCollider>().size = new Vector3(b.size.x * 0.9f, b.size.y, b.size.z * 0.9f);
    }

    static Vector3 TurnedSize(Transform t, Bounds local)
    {
        Bounds b = new Bounds(t.TransformPoint(local.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 sign = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            b.Encapsulate(t.TransformPoint(local.center + Vector3.Scale(local.extents, sign)));
        }
        return b.size;
    }

    // A dark beaten copper water jug: turned body with a hollow neck, and a strap handle.
    static void CopperJug(Transform parent, Vector3 pos, float yaw)
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        Material copper = HouseBlockoutBuilder.Mat("Models_DarkCopper", new Color(0.30f, 0.16f, 0.09f), 0.42f);
        copper.SetFloat("_Metallic", 0.8f);
        EditorUtility.SetDirty(copper);

        Mesh body = TablewareBuilder.Revolve("Models_CopperJug", new System.Collections.Generic.List<Vector2>
        {
            new Vector2(0f, 0.004f), new Vector2(0.046f, 0f), new Vector2(0.052f, 0.008f), new Vector2(0.072f, 0.04f),
            new Vector2(0.082f, 0.08f), new Vector2(0.072f, 0.125f), new Vector2(0.042f, 0.162f), new Vector2(0.031f, 0.188f),
            new Vector2(0.034f, 0.215f), new Vector2(0.05f, 0.243f), new Vector2(0.053f, 0.25f), new Vector2(0.047f, 0.25f),
            new Vector2(0.04f, 0.238f), new Vector2(0.027f, 0.213f), new Vector2(0.025f, 0.19f), new Vector2(0f, 0.186f),
        });
        FinaleBuilder.MemoryMesh handle = new FinaleBuilder.MemoryMesh();
        handle.Tube(0, new[]
        {
            new Vector3(0.036f, 0.232f, 0f), new Vector3(0.08f, 0.24f, 0f), new Vector3(0.11f, 0.205f, 0f),
            new Vector3(0.112f, 0.15f, 0f), new Vector3(0.094f, 0.112f, 0f), new Vector3(0.07f, 0.1f, 0f),
        }, new[] { 0.009f, 0.009f, 0.009f, 0.009f, 0.009f, 0.009f }, 8);

        Transform root = new GameObject("Jug_Copper").transform;
        root.SetParent(parent, false);
        root.position = pos;
        root.rotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (Mesh mesh in new[] { body, handle.Save("Models_CopperJugHandle") })
        {
            GameObject part = FinaleBuilder.Node(mesh.name, root, mesh, copper);
            part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static string FindFbx(string id)
    {
        string dir = Root + id;
        if (!Directory.Exists(dir)) return null;
        foreach (string f in Directory.GetFiles(dir, "*.fbx")) return f.Replace('\\', '/');
        return null;
    }

    // Clean studio scans jump out of a dark, sooty house: these are taken down to its age.
    static Color Tint(string id)
    {
        switch (id)
        {
            case "painted_wooden_chair_01": return new Color(0.50f, 0.46f, 0.40f);
            case "painted_wooden_table": return new Color(0.58f, 0.54f, 0.48f);
            case "painted_wooden_cabinet":
            case "painted_wooden_nightstand": return new Color(0.66f, 0.62f, 0.56f);
            case "wooden_barrels_01": return new Color(0.70f, 0.66f, 0.60f);
            default: return Color.white;
        }
    }

    /// <summary>Builds (or reuses) a Lit material from the texture set matching the FBX material name.</summary>
    static Material GetMaterial(string id, string slotName)
    {
        string safe = (id + "_" + slotName).Replace(' ', '_').Replace('.', '_');
        string matPath = MatDir + safe + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, matPath);
        }

        string texDir = Root + id + "/textures";
        string diff = FindTex(texDir, slotName, "_diff_1k") ?? FindTex(texDir, null, "_diff_1k");
        string nor = FindTex(texDir, slotName, "_nor_gl_1k") ?? FindTex(texDir, null, "_nor_gl_1k");
        string rough = FindTex(texDir, slotName, "_rough") ?? FindTex(texDir, null, "_rough");

        if (diff != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
        m.SetColor("_BaseColor", Tint(id));
        if (nor != null)
        {
            var imp = AssetImporter.GetAtPath(nor) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor));
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", 1f);
        }
        bool metal = id == "brass_pot_01" || id == "Lantern_01";
        m.SetFloat("_Metallic", metal ? 0.7f : 0f);
        m.SetFloat("_Smoothness", metal ? 0.55f : 0.3f);   // roughness maps are skipped: Lit wants smoothness in an alpha channel
        EditorUtility.SetDirty(m);
        return m;
    }

    static string FindTex(string dir, string slotName, string suffix)
    {
        if (!Directory.Exists(dir)) return null;
        string best = null;
        foreach (string f in Directory.GetFiles(dir))
        {
            string name = Path.GetFileName(f);
            if (name.EndsWith(".meta") || !name.Contains(suffix)) continue;
            if (slotName != null && !name.StartsWith(slotName)) continue;
            best = f.Replace('\\', '/');
            break;
        }
        return best;
    }
}
