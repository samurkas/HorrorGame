using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Meshes and materials for what stands on the kitchen table: hammered copper bowls with a tinned inside, the
/// tarhana soup in them, and carved wooden spoons. Used by OpeningBuilder and FinaleBuilder. Everything is in
/// metres, stands on y = 0 and has no collider. Textures: Tools/gen_tableware.py.
/// </summary>
public static class TablewareBuilder
{
    /// <summary>Height of the soup surface above the table for a bowl of <see cref="BowlDiameter"/>.</summary>
    public const float SoupHeight = 0.0455f;
    public const float BowlDiameter = 0.17f;

    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string TextureDir = "Assets/_Project/Textures/";
    private const float SoupRadius = 0.0735f;
    private const int Sides = 56;

    public static GameObject Bowl(string name, Transform parent)
    {
        // The rim is one ring shared by both profiles, so there is no gap between copper and tin.
        GameObject bowl = Piece(name, parent, Lathe("Tableware_BowlOut", new List<Vector2>
        {
            new Vector2(0f, 0.004f), new Vector2(0.030f, 0.003f), new Vector2(0.0335f, 0f), new Vector2(0.0365f, 0.0005f), new Vector2(0.0370f, 0.005f),
            new Vector2(0.0390f, 0.0075f), new Vector2(0.052f, 0.012f), new Vector2(0.066f, 0.0225f), new Vector2(0.0755f, 0.037f),
            new Vector2(0.0800f, 0.053f), new Vector2(0.0835f, 0.0605f), new Vector2(0.0850f, 0.0625f), new Vector2(0.0846f, 0.0640f),
        }, 0f), Copper());
        Piece("Inside", bowl.transform, Lathe("Tableware_BowlIn", new List<Vector2>
        {
            new Vector2(0.0846f, 0.0640f), new Vector2(0.0815f, 0.0632f), new Vector2(0.0785f, 0.054f), new Vector2(0.0735f, 0.038f),
            new Vector2(0.0635f, 0.0240f), new Vector2(0.049f, 0.0145f), new Vector2(0.025f, 0.0095f), new Vector2(0f, 0.009f),
        }, 0f), Tin());
        return bowl;
    }

    public static GameObject Soup(string name, Transform parent)
    {
        List<Vector2> profile = new List<Vector2>();
        const int rings = 10;
        // It climbs the wall a little at the edge and is not perfectly flat in the middle.
        for (int i = 0; i <= rings; i++)
        {
            float k = 1f - (float)i / rings;
            profile.Add(new Vector2(SoupRadius * k, 0.0014f * Mathf.Pow(k, 9f)));
        }
        return Piece(name, parent, Lathe("Tableware_Soup", profile, 0.0006f, true), SoupMaterial());
    }

    /// <summary>The bowl of the spoon is at local +Z.</summary>
    public static GameObject Spoon(string name, Transform parent) => Piece(name, parent, SpoonMesh(), SpoonWood());

    /// <summary>A turned shape from a (radius, height) profile, saved under Models/Generated.</summary>
    public static Mesh Revolve(string name, List<Vector2> profile) => Lathe(name, profile, 0f);

    private static GameObject Piece(string name, Transform parent, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ------------------------------------------------------------------ meshes

    private static Mesh Lathe(string name, List<Vector2> profile, float ripple, bool discUv = false)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float along = 0f, widest = 0.0001f;
        foreach (Vector2 p in profile) widest = Mathf.Max(widest, p.x);
        for (int i = 0; i < profile.Count; i++)
        {
            if (i > 0) along += Vector2.Distance(profile[i], profile[i - 1]);
            for (int s = 0; s <= Sides; s++)
            {
                float a = s % Sides * Mathf.PI * 2f / Sides;
                float x = Mathf.Cos(a), z = Mathf.Sin(a), r = profile[i].x;
                float y = profile[i].y + (ripple > 0f ? (Mathf.PerlinNoise(x * r * 60f + 9f, z * r * 60f + 9f) - 0.5f) * ripple : 0f);
                v.Add(new Vector3(x * r, y, z * r));
                uv.Add(discUv
                    ? new Vector2(0.5f + x * r / widest * 0.5f, 0.5f + z * r / widest * 0.5f)
                    : new Vector2((float)s / Sides * 3f, along / 0.17f));
            }
        }
        int row = Sides + 1;
        for (int i = 0; i < profile.Count - 1; i++)
        {
            for (int s = 0; s < Sides; s++)
            {
                int a = i * row + s, b = a + 1, c = a + row, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }
        return Save(name, v, uv, tris, row, profile.Count);
    }

    // Cross sections along the spoon: a round handle that flattens into a hollowed oval.
    private static Mesh SpoonMesh()
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        const int rows = 34, around = 16;
        for (int i = 0; i <= rows; i++)
        {
            float t = (float)i / rows;
            float z = Mathf.Lerp(-0.095f, 0.082f, t);
            float head = Mathf.Clamp01((z - 0.022f) / 0.06f);                         // 0 at the neck, 1 at the tip
            float oval = head > 0f ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(head * 1.9f - 0.9f, 2f))) : 0f;
            float end = Mathf.Clamp01((z + 0.095f) / 0.006f);
            float width = Mathf.Max(0.0042f * Mathf.Sqrt(end) * (1f + 0.35f * Mathf.Clamp01(-z / 0.095f)) * (1f - head), 0.0205f * oval);
            float thick = Mathf.Lerp(0.0036f * Mathf.Sqrt(end), 0.0085f * oval, Mathf.Clamp01(head * 6f));
            float lift = 0.0045f + 0.016f * Mathf.Pow(Mathf.Clamp01((0.03f - z) / 0.125f), 1.4f);   // the handle rises away from the table
            for (int s = 0; s <= around; s++)
            {
                float a = s % around * Mathf.PI * 2f / around;
                float x = Mathf.Cos(a) * width, y = Mathf.Sin(a) * thick;
                if (y > 0f && head > 0f) y = Mathf.Lerp(y, -thick * 0.62f * (1f - Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 5f)) + 0.0012f, Mathf.Clamp01(head * 7f));
                v.Add(new Vector3(x, Mathf.Max(0.0003f, lift + y), z));
                uv.Add(new Vector2((float)s / around * 0.12f, z * 2.2f));
            }
        }
        int row = around + 1;
        for (int i = 0; i < rows; i++)
        {
            for (int s = 0; s < around; s++)
            {
                int a = i * row + s, b = a + 1, c = a + row, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        return Save("Tableware_Spoon", v, uv, tris, row, rows + 1);
    }

    private static Mesh Save(string name, List<Vector3> v, List<Vector2> uv, List<int> tris, int row, int rings)
    {
        string path = MeshDir + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        // First and last vertex of a ring share a position: average their normals or a seam shows.
        Vector3[] normals = mesh.normals;
        for (int i = 0; i < rings; i++)
        {
            Vector3 sum = (normals[i * row] + normals[i * row + row - 1]).normalized;
            normals[i * row] = normals[i * row + row - 1] = sum;
        }
        mesh.normals = normals;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ------------------------------------------------------------------ materials

    private static Material Copper()
    {
        Material m = HouseBlockoutBuilder.Mat("Tableware_Copper", new Color(0.74f, 0.40f, 0.25f), 0.62f);
        m.SetFloat("_Metallic", 0.92f);
        Hammer(m, 0.42f);
        return m;
    }

    private static Material Tin()
    {
        Material m = HouseBlockoutBuilder.Mat("Tableware_Tin", new Color(0.50f, 0.47f, 0.43f), 0.55f);
        m.SetFloat("_Metallic", 0.85f);
        Hammer(m, 0.22f);
        return m;
    }

    private static void Hammer(Material m, float strength)
    {
        m.SetTexture("_BaseMap", LoadTexture("Copper_Worn.png", false));
        m.SetFloat("_SmoothnessTextureChannel", 1f);   // gloss sits in the tint's alpha
        m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        m.SetTexture("_BumpMap", LoadTexture("Copper_Hammered_N.png", true));
        m.SetFloat("_BumpScale", strength);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }

    private static Material SoupMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Tableware_Soup", new Color(0.92f, 0.90f, 0.88f), 0.80f);
        m.SetTexture("_BaseMap", LoadTexture("Soup_Tarhana.png", false));
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material SpoonWood()
    {
        Material m = HouseBlockoutBuilder.MatTex("Tableware_SpoonWood", "wood_table_worn", 0.4f, new Color(0.95f, 0.78f, 0.60f), 0.30f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D LoadTexture(string file, bool normal)
    {
        string path = TextureDir + file;
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null) AssetDatabase.ImportAsset(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogWarning("[Zemheri] Texture missing: " + path + " (run Tools/gen_tableware.py)."); return null; }
        TextureImporterType wanted = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != wanted)
        {
            importer.textureType = wanted;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
