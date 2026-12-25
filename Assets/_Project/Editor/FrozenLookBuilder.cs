using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Forty winters outside: the Frozen's own skin and clothes, painted from the model's textures. The blood has gone black,
/// the skin grey-blue, the fingers, nose and ears are frostbitten, and snow lies on whatever points upwards.
/// The pictures are kept; "Zemheri / Build / Frozen Look (repaint)" throws them away and paints them again.
/// </summary>
public static class FrozenLookBuilder
{
    private const string SourceDir = "Assets/ThirdParty/AssetStore/OldManZombie/OldManZombie_";
    private const string TextureDir = "Assets/_Project/Textures/Frozen/";
    private const string MaterialDir = "Assets/_Project/Materials/";
    private const int Size = 2048;
    private const float BodyHeight = 1.75f;

    private static readonly Color Snow = new Color(0.79f, 0.84f, 0.91f);
    private static readonly Color Rime = new Color(0.66f, 0.72f, 0.80f);
    private static readonly Color Bitten = new Color(0.13f, 0.11f, 0.15f);

    /// <summary>What the model is like under every texel.</summary>
    private struct Surface
    {
        public Vector3 Position;   // metres, feet at 0
        public float Up;           // how far it faces the sky, -1 to 1
        public float Bite;         // hands and fingers
        public bool Known;
    }

    [MenuItem("Zemheri/Build/Frozen Look (repaint)")]
    private static void Repaint()
    {
        AssetDatabase.DeleteAsset(TextureDir + "Frozen_Skin.png");
        AssetDatabase.DeleteAsset(TextureDir + "Frozen_Clothes.png");
        ActorBuilder.Build();
    }

    public static Material Skin(GameObject model) => Make(model, "Skin", 0.30f);

    public static Material Clothes(GameObject model) => Make(model, "Clothes", 0.12f);

    private static Material Make(GameObject model, string part, float smoothness)
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>(SourceDir + part + "_MAT_URP_V1.mat");
        string picture = SourceDir + part + "_MAT_AlbedoTransparency_V1.png", painted = TextureDir + "Frozen_" + part + ".png";
        if (source == null || !File.Exists(picture)) return source;
        if (!File.Exists(painted)) Paint(model, part, picture, painted);

        string path = MaterialDir + "Frozen_" + part + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(source);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(painted));
        m.SetTexture("_MetallicGlossMap", null);   // the old one makes the blood shine wet
        m.DisableKeyword("_METALLICSPECGLOSSMAP");
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", smoothness);
        m.SetTexture("_EmissionMap", null);
        m.SetColor("_EmissionColor", Color.black);
        m.DisableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void Paint(GameObject model, string part, string from, string to)
    {
        bool skin = part == "Skin";
        Surface[] body = Unwrap(model, skin);
        Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        source.LoadImage(File.ReadAllBytes(from));
        Color32[] old = source.GetPixels32();
        int width = source.width, step = Mathf.Max(1, width / Size);
        Object.DestroyImmediate(source);

        Color32[] painted = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Color32 a = old[y * step * width + x * step], b = old[(y * step + step / 2) * width + x * step + step / 2];
                Surface s = body[y * Size + x];
                Vector2 uv = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);
                painted[y * Size + x] = Weather((a.r + b.r) / 510f, (a.g + b.g) / 510f, (a.b + b.b) / 510f, s, uv, skin);
            }
        }

        Texture2D result = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        result.SetPixels32(painted);
        Directory.CreateDirectory(TextureDir);
        File.WriteAllBytes(to, result.EncodeToPNG());
        Object.DestroyImmediate(result);
        AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(to);
        importer.maxTextureSize = 2048;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        Debug.Log("[Zemheri] Painted " + to + ".");
    }

    private static Color Weather(float r, float g, float b, Surface s, Vector2 uv, bool skin)
    {
        float light = r * 0.30f + g * 0.59f + b * 0.11f;
        float blood = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 0.60f, (r - Mathf.Max(g, b)) / (r + 0.03f)));
        float broad = Noise(s.Position * 5f), mid = Noise(s.Position * 19f), fine = Noise(s.Position * 95f);

        // Under the blood there is no skin in the picture: an even tone stands in for it.
        float tone = Mathf.Lerp(light, skin ? 0.40f : 0.15f, blood);
        Color cold = skin
            ? new Color(tone * 1.02f, tone * 1.13f, tone * 1.26f) * (0.86f + 0.28f * broad)
            : Color.Lerp(new Color(r, g, b), new Color(tone * 0.92f, tone, tone * 1.12f), Mathf.Lerp(0.55f, 1f, blood));
        if (skin) cold = Color.Lerp(cold, new Color(r, g, b), 0.22f * (1f - blood));
        // Old blood: nearly black, and worn off in patches.
        Color dried = new Color(0.105f + light * 0.20f, 0.058f + light * 0.12f, 0.060f + light * 0.12f);
        Color c = Color.Lerp(cold, dried, blood * Mathf.Lerp(0.18f, 0.94f, Mathf.InverseLerp(0.38f, 0.58f, mid)));

        float bite = s.Bite;
        if (skin)
        {
            bite = Mathf.Max(bite, Spot(uv, 0.650f, 0.707f, 0.034f));                                              // nose
            bite = Mathf.Max(bite, 0.8f * Mathf.Max(Spot(uv, 0.464f, 0.764f, 0.055f), Spot(uv, 0.838f, 0.764f, 0.055f)));   // ears
        }
        c = Color.Lerp(c, Bitten * (0.65f + 0.7f * mid), bite * 0.80f);

        if (!s.Known || (skin && Sheltered(uv))) return c;
        float rime = Mathf.InverseLerp(0.52f, 0.74f, fine) * 0.30f * Mathf.Clamp01(0.55f + 0.45f * s.Up);
        if (skin) rime += 0.45f * Spot(uv, 0.650f, 0.795f, 0.085f) * Mathf.InverseLerp(0.40f, 0.62f, fine);        // brows and lashes
        c = Color.Lerp(c, Rime, Mathf.Clamp01(rime));
        float snow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.86f, s.Up + (mid - 0.5f) * 0.75f + (fine - 0.5f) * 0.35f));
        if (skin) snow *= 1f - 0.85f * Spot(uv, 0.655f, 0.675f, 0.10f);   // the lips only have rime on them
        return Color.Lerp(c, Snow * (0.86f + 0.16f * fine), snow * 0.96f);
    }

    // Eyeballs, teeth, tongue and the inside of the mouth, by their places in the model's texture.
    private static bool Sheltered(Vector2 uv) =>
        Vector2.Distance(uv, new Vector2(0.318f, 0.698f)) < 0.082f || Vector2.Distance(uv, new Vector2(0.434f, 0.596f)) < 0.082f
        || (uv.x < 0.385f && uv.y > 0.91f) || (uv.x > 0.2f && uv.x < 0.29f && uv.y > 0.875f)
        || (uv.x < 0.112f && uv.y > 0.41f && uv.y < 0.52f) || (uv.x > 0.385f && uv.x < 0.478f && uv.y > 0.665f && uv.y < 0.745f);

    private static float Spot(Vector2 uv, float x, float y, float radius) =>
        Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(Vector2.Distance(uv, new Vector2(x, y)) / radius));

    // Smooth noise in space, so that no seam of the texture shows.
    private static float Noise(Vector3 p) =>
        (Mathf.PerlinNoise(p.x + 31.7f, p.y + 11.3f) + Mathf.PerlinNoise(p.y + 5.1f, p.z + 47.9f) + Mathf.PerlinNoise(p.z + 83.2f, p.x + 19.6f)) / 3f;

    // Draws every triangle of one part into its own texture, carrying where it is on the body.
    private static Surface[] Unwrap(GameObject model, bool skin)
    {
        Surface[] map = new Surface[Size * Size];
        float low = float.MaxValue, high = float.MinValue;
        List<KeyValuePair<SkinnedMeshRenderer, Vector3[]>> meshes = new List<KeyValuePair<SkinnedMeshRenderer, Vector3[]>>();
        List<Vector3[]> normals = new List<Vector3[]>();
        foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Mesh baked = new Mesh();
            r.BakeMesh(baked, true);
            Matrix4x4 toWorld = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            Vector3[] v = baked.vertices, n = baked.normals;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = toWorld.MultiplyPoint3x4(v[i]);
                n[i] = toWorld.MultiplyVector(n[i]).normalized;
                low = Mathf.Min(low, v[i].y);
                high = Mathf.Max(high, v[i].y);
            }
            Object.DestroyImmediate(baked);
            meshes.Add(new KeyValuePair<SkinnedMeshRenderer, Vector3[]>(r, v));
            normals.Add(n);
        }
        float scale = high > low ? BodyHeight / (high - low) : 1f;

        for (int k = 0; k < meshes.Count; k++)
        {
            SkinnedMeshRenderer r = meshes[k].Key;
            Vector3[] v = meshes[k].Value, n = normals[k];
            Vector2[] uv = r.sharedMesh.uv;
            float[] bite = Bites(r);
            Material[] mats = r.sharedMaterials;
            for (int sub = 0; sub < r.sharedMesh.subMeshCount; sub++)
            {
                string name = ((sub < mats.Length && mats[sub] != null ? mats[sub].name : string.Empty) + " " + r.name).ToLowerInvariant();
                if (name.Contains("cloth") == skin) continue;
                int[] tris = r.sharedMesh.GetTriangles(sub);
                for (int t = 0; t < tris.Length; t += 3)
                    Draw(map, tris[t], tris[t + 1], tris[t + 2], v, n, uv, bite, low, scale);
            }
        }
        Grow(map, 6);
        return map;
    }

    // How much of every vertex belongs to a hand (half) or a finger (all of it).
    private static float[] Bites(SkinnedMeshRenderer r)
    {
        Transform[] bones = r.bones;
        float[] perBone = new float[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            string name = bones[i] != null ? bones[i].name.ToLowerInvariant() : string.Empty;
            if (name.Contains("index") || name.Contains("middle") || name.Contains("ring") || name.Contains("pinky") || name.Contains("thumb")) perBone[i] = 1f;
            else if (name.StartsWith("hand")) perBone[i] = 0.45f;
        }
        BoneWeight[] w = r.sharedMesh.boneWeights;
        float[] bite = new float[r.sharedMesh.vertexCount];
        for (int i = 0; i < w.Length; i++)
            bite[i] = w[i].weight0 * perBone[w[i].boneIndex0] + w[i].weight1 * perBone[w[i].boneIndex1]
                    + w[i].weight2 * perBone[w[i].boneIndex2] + w[i].weight3 * perBone[w[i].boneIndex3];
        return bite;
    }

    private static void Draw(Surface[] map, int a, int b, int c, Vector3[] v, Vector3[] n, Vector2[] uv, float[] bite, float low, float scale)
    {
        Vector2 p = uv[a] * Size, q = uv[b] * Size, s = uv[c] * Size;
        float area = (q.x - p.x) * (s.y - p.y) - (s.x - p.x) * (q.y - p.y);
        if (Mathf.Abs(area) < 0.0001f) return;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, Mathf.Min(q.x, s.x)))), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.x, Mathf.Max(q.x, s.x))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, Mathf.Min(q.y, s.y)))), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(p.y, Mathf.Max(q.y, s.y))));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float wb = ((fx - p.x) * (s.y - p.y) - (s.x - p.x) * (fy - p.y)) / area;
                float wc = ((q.x - p.x) * (fy - p.y) - (fx - p.x) * (q.y - p.y)) / area;
                float wa = 1f - wb - wc;
                if (wa < -0.02f || wb < -0.02f || wc < -0.02f) continue;
                Vector3 at = v[a] * wa + v[b] * wb + v[c] * wc;
                at.y -= low;
                map[y * Size + x] = new Surface
                {
                    Position = at * scale,
                    Up = n[a].y * wa + n[b].y * wb + n[c].y * wc,
                    Bite = bite[a] * wa + bite[b] * wb + bite[c] * wc,
                    Known = true
                };
            }
        }
    }

    // Texels beside the drawn ones take their neighbour's values, or a dark line would show along every seam.
    private static void Grow(Surface[] map, int times)
    {
        for (int k = 0; k < times; k++)
        {
            Surface[] before = (Surface[])map.Clone();
            for (int y = 1; y < Size - 1; y++)
            {
                for (int x = 1; x < Size - 1; x++)
                {
                    int i = y * Size + x;
                    if (before[i].Known) continue;
                    if (before[i - 1].Known) map[i] = before[i - 1];
                    else if (before[i + 1].Known) map[i] = before[i + 1];
                    else if (before[i - Size].Known) map[i] = before[i - Size];
                    else if (before[i + Size].Known) map[i] = before[i + Size];
                }
            }
        }
    }
}
