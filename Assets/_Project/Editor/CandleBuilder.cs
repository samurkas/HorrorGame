using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Turns every blockout candle (a root with the children "Wax", "Flame" and "Light") into a real one: a melted wax
/// body with runs down its sides that glows from within, a wick, a drip plate and a tapered flame.
/// Menu: Zemheri/Build/Candles. Safe to repeat.
/// </summary>
public static class CandleBuilder
{
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string MatDir = "Assets/_Project/Materials/";
    private const string TexDir = "Assets/_Project/Textures/";
    private const int Sides = 28;
    private const float Radius = 0.021f, Height = 0.115f;

    [MenuItem("Zemheri/Build/Candles")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Zemheri] Leave Play mode first."); return; }
        Mesh wax = WaxMesh(), plate = PlateMesh(), wick = WickMesh(), flame = FlameMesh();
        Material waxMat = WaxMaterial(), flameMat = FlameMaterial(), wickMat = WickMaterial();
        Material plateMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "Pot_Copper.mat");

        int n = 0;
        foreach (Transform body in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (body.name != "Wax" || body.parent == null) continue;
            Transform root = body.parent, fire = root.Find("Flame");
            if (fire == null) continue;
            Dress(body, wax, waxMat, Vector3.zero, true);
            Dress(fire, flame, flameMat, new Vector3(0f, Height + 0.006f, 0f), false);
            Dress(Part(root, "Wick"), wick, wickMat, new Vector3(0f, Height - 0.010f, 0f), false);
            Dress(Part(root, "Plate"), plate, plateMat != null ? plateMat : waxMat, Vector3.zero, true);
            // Each candle turned differently, or the same wax runs give the copies away.
            body.localRotation = Quaternion.Euler(0f, (n * 137.5f) % 360f, 0f);
            Transform light = root.Find("Light");
            if (light != null) light.localPosition = new Vector3(0f, 0.30f, 0f);   // lower, and the table under it burns out white
            n++;
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[Zemheri] Candles dressed: " + n);
    }

    private static Transform Part(Transform root, string name)
    {
        Transform t = root.Find(name);
        if (t != null) return t;
        t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    private static void Dress(Transform t, Mesh mesh, Material mat, Vector3 at, bool shadows)
    {
        t.localPosition = at;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        MeshFilter f = t.GetComponent<MeshFilter>();
        if (f == null) f = t.gameObject.AddComponent<MeshFilter>();
        f.sharedMesh = mesh;
        MeshRenderer r = t.GetComponent<MeshRenderer>();
        if (r == null) r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ meshes

    // Lathe profile with an uneven rim and four wax runs; the hollow at the top holds the wick.
    private static Mesh WaxMesh()
    {
        float[] runAt = { 0.6f, 2.3f, 3.5f, 5.2f }, runLength = { 0.75f, 0.35f, 0.9f, 0.5f };
        List<Vector2> profile = new List<Vector2>();
        const int rows = 18;
        for (int i = 0; i <= rows; i++) profile.Add(new Vector2(Radius * Mathf.Lerp(1.06f, 0.96f, (float)i / rows), Height * i / rows));
        profile.Add(new Vector2(Radius * 0.80f, Height * 0.985f));
        profile.Add(new Vector2(Radius * 0.50f, Height * 0.925f));
        profile.Add(new Vector2(0f, Height * 0.905f));
        return Lathe("Candle_Wax", profile, (angle, p, index) =>
        {
            if (index > rows) return Vector2.zero;
            float up = p.y / Height;
            float bulge = Mathf.PerlinNoise(angle * 1.7f + 3f, up * 4f) * 0.0016f;
            for (int k = 0; k < runAt.Length; k++)
            {
                float side = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, runAt[k] * Mathf.Rad2Deg)) / 16f;
                if (side >= 1f) continue;
                float low = 1f - runLength[k];
                float along = Mathf.Clamp01((up - low) / 0.05f);
                float drop = Mathf.Exp(-Mathf.Pow((up - low - 0.05f) / 0.045f, 2f)) * 0.7f;   // the bead at the end of a run
                bulge += (1f - side * side) * (along * 0.0030f + drop * 0.0030f);
            }
            float rim = up > 0.9f ? (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + 5f, Mathf.Sin(angle) * 1.3f + 5f) - 0.6f) * 0.016f * (up - 0.9f) / 0.1f : 0f;
            return new Vector2(bulge, rim);
        });
    }

    private static Mesh PlateMesh() => Lathe("Candle_Plate", new List<Vector2>
    {
        new Vector2(0.034f, 0f), new Vector2(0.050f, 0.006f), new Vector2(0.056f, 0.013f), new Vector2(0.0545f, 0.0145f),
        new Vector2(0.048f, 0.008f), new Vector2(0.032f, 0.003f), new Vector2(0f, 0.003f),
    }, null);

    private static Mesh WickMesh() => Lathe("Candle_Wick", new List<Vector2>
    {
        new Vector2(0.0011f, 0f), new Vector2(0.0010f, 0.018f), new Vector2(0f, 0.0195f),
    }, null);

    private static Mesh FlameMesh() => Lathe("Candle_FlameShape", new List<Vector2>
    {
        new Vector2(0f, 0f), new Vector2(0.0038f, 0.003f), new Vector2(0.0066f, 0.010f), new Vector2(0.0072f, 0.016f), new Vector2(0.0062f, 0.024f),
        new Vector2(0.0043f, 0.033f), new Vector2(0.0022f, 0.042f), new Vector2(0f, 0.050f),
    }, null);

    private delegate Vector2 Shape(float angle, Vector2 point, int index);

    private static Mesh Lathe(string name, List<Vector2> profile, Shape shape)
    {
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tris = new List<int>();
        float top = 0.0001f;
        foreach (Vector2 p in profile) top = Mathf.Max(top, p.y);
        for (int i = 0; i < profile.Count; i++)
        {
            for (int s = 0; s <= Sides; s++)
            {
                float a = s % Sides * Mathf.PI * 2f / Sides;
                Vector2 add = shape != null ? shape(a, profile[i], i) : Vector2.zero;
                float r = profile[i].x + (profile[i].x > 0f ? add.x : 0f), y = profile[i].y + add.y;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                uv.Add(new Vector2((float)s / Sides, y / top));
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
        // Both ends of a ring share a position but not a vertex: average them, or a seam runs down the wax.
        Vector3[] normals = mesh.normals;
        for (int i = 0; i < profile.Count; i++)
        {
            Vector3 sum = (normals[i * row] + normals[i * row + Sides]).normalized;
            normals[i * row] = normals[i * row + Sides] = sum;
        }
        mesh.normals = normals;
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ------------------------------------------------------------------ materials

    private static Material WaxMaterial()
    {
        Material m = Load("Candle_Wax", "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", new Color(0.80f, 0.72f, 0.58f));
        m.SetFloat("_Smoothness", 0.42f);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        // Light sinks a few centimetres into the wax under the flame and is gone further down.
        m.SetTexture("_EmissionMap", Gradient("Candle_WaxGlow", t => Color.white * Mathf.Lerp(0.05f, 1f, Mathf.Pow(t, 2.6f))));
        m.SetColor("_EmissionColor", new Color(1.05f, 0.56f, 0.20f));
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material FlameMaterial()
    {
        Material m = Load("Candle_Flame", "Universal Render Pipeline/Unlit");
        m.SetTexture("_BaseMap", Gradient("Candle_FlameTint", t =>
            t < 0.16f ? Color.Lerp(new Color(0.10f, 0.16f, 0.55f), new Color(0.80f, 0.42f, 0.16f), t / 0.16f)
            : t < 0.55f ? Color.Lerp(new Color(0.80f, 0.42f, 0.16f), new Color(1f, 0.92f, 0.66f), (t - 0.16f) / 0.39f)
            : Color.Lerp(new Color(1f, 0.92f, 0.66f), new Color(1f, 0.52f, 0.14f), (t - 0.55f) / 0.45f)));
        m.SetColor("_BaseColor", new Color(2.0f, 1.8f, 1.5f));
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material WickMaterial()
    {
        Material m = Load("Candle_Wick", "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.035f));
        m.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Load(string name, string shader)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.shader.name != shader) m.shader = Shader.Find(shader);
        return m;
    }

    private static Texture2D Gradient(string name, System.Func<float, Color> at)
    {
        string path = TexDir + name + ".png";
        Texture2D t = new Texture2D(4, 128, TextureFormat.RGB24, false);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 4; x++) t.SetPixel(x, y, at(y / 127f));
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
