using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Procedural props, Poly Haven models, materials and the cobweb texture for the set dressing.</summary>
public static partial class SetDressingBuilder
{
    private const string MeshDir = "Assets/_Project/Models/Generated/";
    private const string TextureDir = "Assets/_Project/Textures";
    private const string ModelRoot = "Assets/ThirdParty/PolyHaven/";
    private const string ModelMatDir = "Assets/_Project/Materials/PolyHaven/";

    // Submeshes of the shoe meshes.
    private const int ShoeLeather = 0, ShoeRubber = 1, ShoeChild = 2, ShoeInside = 3;

    private enum Produce { Pepper, Garlic, Onion }

    private static Material _bark, _cutWood, _sackCloth, _hay, _coatWool, _rugRed, _rugCream, _rugDark, _iron, _wool;
    private static Material _cord, _pepper, _garlic, _onion, _sheet, _scarf, _hollow, _leather, _rubber, _childShoe, _rawWool, _dirt, _web;

    // ------------------------------------------------------------------ materials

    private static void PrepareMaterials()
    {
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models");
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Models/Generated");
        HouseBlockoutBuilder.EnsureFolder(TextureDir);
        HouseBlockoutBuilder.EnsureFolder("Assets/_Project/Materials/PolyHaven");

        _bark = Reuse("Wood_Log", new Color(0.3f, 0.2f, 0.12f), 0.1f);
        _sackCloth = Reuse("Sack", new Color(0.45f, 0.38f, 0.26f), 0.03f);
        _hay = Reuse("Hay", new Color(0.55f, 0.46f, 0.22f), 0.05f);
        _coatWool = Reuse("Yusuf_WoolCoat", new Color(0.14f, 0.12f, 0.11f), 0.08f);
        _rugRed = Reuse("Rug_Red", new Color(0.34f, 0.07f, 0.06f), 0.05f);
        _rugCream = Reuse("Rug_Cream", new Color(0.55f, 0.46f, 0.32f), 0.05f);
        _rugDark = Reuse("Rug_Dark", new Color(0.16f, 0.07f, 0.09f), 0.05f);
        _iron = Reuse("Mystery_Iron", new Color(0.18f, 0.19f, 0.22f), 0.4f);
        _wool = Reuse("Cloth_Wool", new Color(0.42f, 0.34f, 0.26f), 0.05f);

        _cutWood = New("Dress_CutWood", new Color(0.36f, 0.26f, 0.16f), 0.06f);
        _cord = New("Dress_Cord", new Color(0.2f, 0.15f, 0.09f), 0.05f);
        _pepper = New("Dress_PepperDried", new Color(0.25f, 0.035f, 0.02f), 0.22f);
        _garlic = New("Dress_Garlic", new Color(0.45f, 0.41f, 0.33f), 0.12f);
        _onion = New("Dress_Onion", new Color(0.32f, 0.17f, 0.07f), 0.2f);
        _sheet = New("Dress_Sheet", new Color(0.40f, 0.38f, 0.34f), 0.02f);
        _scarf = New("Dress_Scarf", new Color(0.12f, 0.14f, 0.17f), 0.03f);
        _hollow = New("Dress_Shadow", new Color(0.012f, 0.01f, 0.009f), 0f);
        _leather = New("Dress_Leather", new Color(0.12f, 0.07f, 0.04f), 0.2f);
        _rubber = New("Dress_Rubber", new Color(0.03f, 0.03f, 0.032f), 0.3f);
        _childShoe = New("Dress_ChildShoe", new Color(0.24f, 0.045f, 0.035f), 0.18f);
        _rawWool = New("Dress_RawWool", new Color(0.40f, 0.37f, 0.30f), 0.02f);
        _dirt = StoveAndBarnBuilder.Stain("Dress_DirtStain", new Color(0.05f, 0.038f, 0.026f, 0.72f), 0.02f, StoveAndBarnBuilder.StainTexture());
        _web = CobwebMaterial();
    }

    // Mat() overwrites colours, so an existing project material is only loaded, never passed through it.
    private static Material Reuse(string existing, Color fallback, float smooth)
    {
        Material m = HouseBlockoutBuilder.LoadMat(existing);
        return m != null ? m : HouseBlockoutBuilder.Mat("Dress_" + existing, fallback, smooth);
    }

    private static Material New(string name, Color color, float smooth) => HouseBlockoutBuilder.Mat(name, color, smooth);

    private static Material CobwebMaterial()
    {
        Material m = HouseBlockoutBuilder.Mat("Dress_Cobweb", new Color(0.62f, 0.62f, 0.6f, 0.42f), 0f);
        m.SetTexture("_BaseMap", CobwebTexture());
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // A quarter of an orb web: the apex at uv (0,0), spokes fanning out, sagging torn threads between them.
    private static Texture2D CobwebTexture()
    {
        const int n = 256;
        float[] alpha = new float[n * n];
        System.Random rng = new System.Random(Seed + 1);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Plot(float x, float y, float a)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            for (int dy = 0; dy <= 1; dy++)
                for (int dx = 0; dx <= 1; dx++)
                {
                    int px = x0 + dx, py = y0 + dy;
                    if (px < 0 || py < 0 || px >= n || py >= n) continue;
                    float cover = (1f - Mathf.Abs(x - px)) * (1f - Mathf.Abs(y - py));
                    alpha[py * n + px] = Mathf.Max(alpha[py * n + px], a * Mathf.Clamp01(cover * 1.8f));
                }
        }
        void Line(Vector2 from, Vector2 to, float a)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) * 2f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, (float)i / steps);
                Plot(p.x, p.y, a);
            }
        }
        Vector2 Polar(float angle, float radius) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * (n - 2);

        float[] spokes = new float[7];
        for (int i = 0; i < 7; i++)
        {
            spokes[i] = (i == 0 ? 0.008f : i == 6 ? 0.992f : (i + R(-0.3f, 0.3f)) / 6f) * Mathf.PI * 0.5f;
            Line(Vector2.zero, Polar(spokes[i], R(0.9f, 0.99f)), R(0.6f, 0.9f));
        }
        for (float radius = 0.1f; radius < 0.95f; radius += R(0.055f, 0.11f))
        {
            for (int i = 0; i < 6; i++)
            {
                if (rng.NextDouble() < 0.14) continue;   // torn
                Vector2 last = Polar(spokes[i], radius);
                for (int k = 1; k <= 8; k++)
                {
                    float u = k / 8f;
                    Vector2 p = Polar(Mathf.Lerp(spokes[i], spokes[i + 1], u), radius * (1f - 0.1f * Mathf.Sin(u * Mathf.PI)));
                    Line(last, p, R(0.35f, 0.7f));
                    last = p;
                }
            }
        }

        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = Mathf.Sqrt(x * x + y * y) / n;
                float haze = 0.12f * Mathf.PerlinNoise(x * 0.04f + 3f, y * 0.04f + 8f) * Mathf.Clamp01(1f - r * 1.4f);
                pixels[y * n + x] = new Color(0.74f, 0.73f, 0.7f, Mathf.Max(alpha[y * n + x], haze));
            }

        string path = TextureDir + "/Dress_Cobweb.png";
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------ Poly Haven models

    private static GameObject LoadModel(string id)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelRoot + id + "/" + id + "_1k.fbx");
        if (prefab == null) throw new FileNotFoundException("Model missing: " + id);
        return prefab;
    }

    // Stands the model on the root's origin, scaled so its height (or widest side) is "size" world metres.
    private static void Model(Transform root, string id, float size, bool byHeight)
    {
        GameObject prefab = LoadModel(id);
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = ModelMaterials(id, r.sharedMaterials);
        Fit(root, go, size, byHeight);
    }

    // The barrel set is a group; only one upright barrel of it is used.
    private static void SingleBarrel(Transform root, float height)
    {
        const string id = "wooden_barrels_01";
        MeshFilter best = null;
        bool bestUpright = false;
        float bestVolume = 0f;
        foreach (MeshFilter f in LoadModel(id).GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            Bounds b = new Bounds();
            bool any = false;
            Encapsulate(ref b, ref any, f.transform, f.sharedMesh.bounds);
            float wide = Mathf.Max(b.size.x, b.size.z), volume = b.size.x * b.size.y * b.size.z;
            bool upright = wide > 0f && b.size.y / wide > 0.95f && b.size.y / wide < 2f;
            if (best == null || (upright && !bestUpright) || (upright == bestUpright && volume > bestVolume))
            {
                best = f;
                bestUpright = upright;
                bestVolume = volume;
            }
        }
        if (best == null) throw new InvalidOperationException("No mesh in " + id);

        GameObject go = new GameObject("Barrel");
        go.transform.SetParent(root, false);
        go.transform.rotation = best.transform.rotation;
        go.transform.localScale = best.transform.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = best.sharedMesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = ModelMaterials(id, best.GetComponent<MeshRenderer>().sharedMaterials);
        Fit(root, go, height, true);
    }

    private static void Fit(Transform root, GameObject go, float size, bool byHeight)
    {
        Bounds b = RenderBounds(go);
        float now = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        go.transform.localScale *= size / now;
        b = RenderBounds(go);
        go.transform.position += root.position - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    private static Material[] ModelMaterials(string id, Material[] slots)
    {
        Material[] result = new Material[slots.Length];
        for (int i = 0; i < slots.Length; i++) result[i] = ModelMaterial(id, slots[i] != null ? slots[i].name : id);
        return result;
    }

    // Same file names as ModelDecorBuilder, whose materials are reused; only missing ones are made here.
    private static Material ModelMaterial(string id, string slot)
    {
        string path = ModelMatDir + (id + "_" + slot).Replace(' ', '_').Replace('.', '_') + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(m, path);
        string dir = ModelRoot + id + "/textures";
        string diff = FindTexture(dir, slot, "_diff_1k") ?? FindTexture(dir, null, "_diff_1k");
        string nor = FindTexture(dir, slot, "_nor_gl_1k") ?? FindTexture(dir, null, "_nor_gl_1k");
        if (diff != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
        if (nor != null)
        {
            m.SetTexture("_BumpMap", HouseBlockoutBuilder.ImportTexture(nor, true));
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Smoothness", 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static string FindTexture(string dir, string slot, string suffix)
    {
        if (!Directory.Exists(dir)) return null;
        foreach (string f in Directory.GetFiles(dir))
        {
            string name = Path.GetFileName(f);
            if (name.EndsWith(".meta") || !name.Contains(suffix)) continue;
            if (slot == null || name.StartsWith(slot)) return f.Replace('\\', '/');
        }
        return null;
    }

    private static void WallLantern(Transform root)
    {
        Model(root, "Lantern_01", 0.34f, true);
        Bounds b = RenderBounds(root.gameObject);
        Shape s = new Shape();
        s.Box(new Vector3(0f, b.max.y - root.position.y - 0.008f, b.min.z - root.position.z + 0.025f), new Vector3(0.016f, 0.016f, 0.05f), Quaternion.identity, 0);
        Part(root, "_Nail", s, _iron);
    }

    // ------------------------------------------------------------------ hanging things

    // A string of dried peppers, garlic or onions; hangs from the origin and ends "length" below it.
    private static void Braid(Transform root, Produce kind, float length)
    {
        Shape s = new Shape();
        List<Vector3> cord = new List<Vector3>();
        for (int i = 0; i <= 8; i++)
            cord.Add(new Vector3(Mathf.Sin(i * 1.3f) * 0.006f, -(length - 0.1f) * i / 8f, Mathf.Cos(i * 1.7f) * 0.006f));
        s.Tube(cord, i => 0.0065f, 5, 0, true);
        s.Tube(Circle(new Vector3(0f, -0.026f, 0f), Vector3.right, Vector3.up, 0.022f, 0.022f, 10), i => 0.005f, 4, 0, false);

        if (kind == Produce.Pepper)
        {
            int count = Mathf.RoundToInt(length * 46f);
            for (int i = 0; i < count; i++)
            {
                float y = -0.07f - (length - 0.2f) * i / count;
                float a = Range(0f, Mathf.PI * 2f), len = Range(0.075f, 0.12f);
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), start = new Vector3(0f, y, 0f) + outward * 0.01f;
                float[] radius = { 0.005f, 0.016f, 0.011f, 0.002f };
                s.Tube(new[]
                {
                    start,
                    start + outward * 0.026f + Vector3.down * len * 0.28f,
                    start + outward * Range(0.03f, 0.048f) + Vector3.down * len * 0.66f,
                    start + outward * Range(0.022f, 0.05f) + Vector3.down * len,
                }, k => radius[k], 5, 1, true);
            }
        }
        else
        {
            float r = kind == Produce.Garlic ? 0.031f : 0.041f;
            float low = length - r * 1.2f;
            int count = Mathf.RoundToInt((low - 0.09f) / (r * 0.6f));
            for (int i = 0; i <= count; i++)
            {
                float a = i * 2.4f, size = r * Range(0.82f, 1.1f);
                Vector3 at = new Vector3(Mathf.Cos(a) * r * 0.75f, -Mathf.Lerp(0.09f, low, (float)i / count), Mathf.Sin(a) * r * 0.75f);
                s.Ball(at, new Vector3(size, size * 0.92f, size), 4, 7, 1, 0.14f);
            }
        }
        Part(root, "", s, _cord, kind == Produce.Pepper ? _pepper : kind == Produce.Garlic ? _garlic : _onion);
    }

    private static void Chain(Transform root, float length)
    {
        Shape s = new Shape();
        s.Box(new Vector3(0f, -0.012f, 0f), new Vector3(0.022f, 0.022f, 0.07f), Quaternion.identity, 0);
        const float pitch = 0.047f;
        int count = Mathf.RoundToInt((length - 0.13f) / pitch);
        for (int i = 0; i < count; i++)
        {
            Vector3 centre = new Vector3(Mathf.Sin(i * 0.22f) * 0.008f, -0.035f - i * pitch, 0.03f);
            Vector3 across = Quaternion.Euler(0f, (i % 2) * 90f + Range(-18f, 18f), 0f) * Vector3.right;
            s.Tube(Circle(centre, across, Vector3.up, 0.016f, 0.031f, 8), k => 0.0058f, 4, 0, false);
        }
        // The hook ring threads the last link.
        float hook = -0.035f - (count - 1) * pitch - 0.065f;
        s.Tube(Circle(new Vector3(0f, hook, 0.03f), Vector3.right, Vector3.up, 0.05f, 0.052f, 14), k => 0.007f, 5, 0, false);
        Part(root, "", s, _iron);
    }

    private static void RopeCoil(Transform root)
    {
        Shape s = new Shape();
        for (int i = 0; i < 6; i++)
        {
            float rx = Range(0.14f, 0.18f), ry = Range(0.2f, 0.235f);
            Vector3 centre = new Vector3(Range(-0.014f, 0.014f), -ry - 0.006f, 0.02f + i * 0.007f);
            s.Tube(Circle(centre, Vector3.right, Vector3.up, rx, ry, 20), k => 0.0115f, 5, 0, false);
        }
        s.Tube(new[] { new Vector3(0.13f, -0.32f, 0.055f), new Vector3(0.155f, -0.43f, 0.05f), new Vector3(0.125f, -0.54f, 0.04f), new Vector3(0.14f, -0.66f, 0.035f) },
            k => 0.011f, 5, 0, true);
        s.Box(new Vector3(0f, -0.018f, 0.04f), new Vector3(0.05f, 0.05f, 0.07f), Quaternion.identity, 0);
        s.Box(new Vector3(0f, 0f, 0.04f), new Vector3(0.02f, 0.02f, 0.08f), Quaternion.identity, 1);
        Part(root, "", s, _sackCloth, _iron);
    }

    private static void Horseshoe(Transform root)
    {
        Shape s = new Shape();
        List<Vector3> arc = new List<Vector3>();
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.Lerp(-52f, 232f, i / 16f) * Mathf.Deg2Rad;
            arc.Add(new Vector3(Mathf.Cos(a) * 0.068f, Mathf.Sin(a) * 0.074f, 0.014f));
        }
        s.Tube(arc, i => 0.0135f, 6, 0, true);
        foreach (float deg in new[] { 15f, 90f, 165f })
        {
            float a = deg * Mathf.Deg2Rad;
            s.Box(new Vector3(Mathf.Cos(a) * 0.068f, Mathf.Sin(a) * 0.074f, 0.028f), new Vector3(0.011f, 0.011f, 0.008f), Quaternion.identity, 0);
        }
        Part(root, "", s, _iron);
    }

    // A wool coat on a nail (the origin), with a scarf over the collar: shoulders and a head in poor light.
    private static void Coat(Transform root, bool withScarf)
    {
        float[,] body =   // y, half width, half depth
        {
            { -0.02f, 0.03f, 0.025f }, { -0.07f, 0.085f, 0.05f }, { -0.14f, 0.195f, 0.065f }, { -0.21f, 0.232f, 0.072f },
            { -0.36f, 0.208f, 0.078f }, { -0.55f, 0.196f, 0.072f }, { -0.72f, 0.218f, 0.075f }, { -0.92f, 0.248f, 0.082f }, { -1.12f, 0.272f, 0.074f },
        };
        Shape s = new Shape();
        const int sides = 22;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < body.GetLength(0); i++)
        {
            float y = body[i, 0], loose = Mathf.Clamp01(-y - 0.2f);
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float fold = 1f + 0.17f * loose * Mathf.Sin(a * 7f + y * 5f);
                float z = Mathf.Sin(a) * body[i, 2] * fold;
                ring[k] = new Vector3(Mathf.Cos(a) * body[i, 1] * fold, y, 0.085f + (z < 0f ? z * 0.6f : z));
            }
            rings.Add(ring);
        }
        s.Loft(rings, null, 0, 1);

        foreach (float side in new[] { -1f, 1f })
        {
            float[] radius = { 0.06f, 0.058f, 0.048f, 0.044f };
            s.Tube(new[]
            {
                new Vector3(side * 0.18f, -0.16f, 0.085f), new Vector3(side * 0.252f, -0.42f, 0.085f),
                new Vector3(side * 0.268f, -0.66f, 0.095f), new Vector3(side * 0.255f, -0.85f, 0.11f),
            }, k => radius[k], 8, 0, true);
        }
        // The front opening and its horn buttons.
        s.Tube(new[] { new Vector3(0f, -0.1f, 0.14f), new Vector3(0.004f, -0.36f, 0.168f), new Vector3(-0.004f, -0.72f, 0.166f), new Vector3(0.006f, -1.11f, 0.162f) },
            k => 0.007f, 4, 1, true);
        for (int i = 0; i < 4; i++)
            s.Box(new Vector3(0.028f, -0.36f - i * 0.13f, 0.163f), new Vector3(0.02f, 0.02f, 0.012f), Quaternion.identity, 1);
        s.Box(new Vector3(0f, 0f, 0.03f), new Vector3(0.018f, 0.018f, 0.06f), Quaternion.identity, 2);
        Part(root, "_Wool", s, _coatWool, _hollow, _iron);
        if (withScarf) Hood(root);
    }

    // The headscarf hung over the collar; its front falls into a dark hollow where a face would be.
    private static void Hood(Transform root)
    {
        float[,] shape =   // y, half width, half depth, centre z
        {
            { 0.175f, 0.015f, 0.015f, 0.07f }, { 0.15f, 0.072f, 0.06f, 0.075f }, { 0.095f, 0.108f, 0.09f, 0.085f }, { 0.02f, 0.114f, 0.095f, 0.09f },
            { -0.05f, 0.094f, 0.085f, 0.09f }, { -0.11f, 0.118f, 0.08f, 0.1f }, { -0.19f, 0.168f, 0.075f, 0.105f }, { -0.27f, 0.075f, 0.035f, 0.15f },
            { -0.37f, 0.006f, 0.006f, 0.16f },
        };
        const int sides = 16;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < shape.GetLength(0); i++)
        {
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float z = shape[i, 3] + Mathf.Sin(a) * shape[i, 2];
                if (i >= 2 && i <= 4 && Mathf.Sin(a) > 0.7f) z -= 0.085f;
                ring[k] = new Vector3(Mathf.Cos(a) * shape[i, 1], shape[i, 0], z);
            }
            rings.Add(ring);
        }
        Shape s = new Shape();
        s.Loft(rings, (i, k) => i >= 1 && i <= 4 && k >= 2 && k <= 5 ? 1 : 0, -1, -1);
        Part(root, "_Scarf", s, _scarf, _hollow);
    }

    private static void Headscarf(Transform root)
    {
        const int across = 12, down = 14;
        Vector3[,] p = new Vector3[across + 1, down + 1];
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= down; j++)
            {
                float u = i / (float)across * 2f - 1f, t = j / (float)down;
                float half = t < 0.45f ? Mathf.Lerp(0.015f, 0.19f, t / 0.45f) : Mathf.Lerp(0.19f, 0.008f, (t - 0.45f) / 0.55f);
                float fold = Mathf.Sin(u * 8f + t * 2f) * 0.022f * Mathf.Min(1f, t * 3f);
                p[i, j] = new Vector3(u * half + Mathf.Sin(t * 3f) * 0.025f, -0.6f * t + u * u * 0.04f * t, 0.035f + fold);
            }
        Shape s = new Shape();
        s.Grid(p, Vector3.forward, 0, null);
        s.Grid(p, Vector3.back, 0, null);
        s.Box(new Vector3(0f, 0f, 0.03f), new Vector3(0.018f, 0.018f, 0.06f), Quaternion.identity, 1);
        Part(root, "", s, _scarf, _iron);
    }

    // A woven double bag (heybe) hung by its band.
    private static void Saddlebag(Transform root)
    {
        Shape s = new Shape();
        foreach (float side in new[] { -1f, 1f })
            s.Tube(new[] { new Vector3(0f, 0f, 0.02f), new Vector3(side * 0.1f, -0.2f, 0.035f), new Vector3(side * 0.12f, -0.36f, 0.05f) }, k => 0.014f, 5, 1, true);
        s.Matrix = Matrix4x4.Translate(new Vector3(0f, -0.72f, 0.06f));
        SackBody(s, 0.4f, 0.34f, 0.11f, 0.02f, new[] { 0, 0, 1, 0, 2, 0, 1, 0, 0 });
        s.Matrix = Matrix4x4.identity;
        s.Box(new Vector3(0f, 0f, 0.035f), new Vector3(0.018f, 0.018f, 0.07f), Quaternion.identity, 3);
        Part(root, "", s, _rugRed, _rugDark, _rugCream, _iron);
    }

    private static void Sieve(Transform root)
    {
        const float radius = 0.2f;
        Vector3 centre = new Vector3(0f, -0.04f - radius, 0.04f);
        Shape s = new Shape();
        s.Tube(Circle(centre, Vector3.right, Vector3.up, radius, radius, 24), k => 0.022f, 6, 0, false);
        List<Vector3> mesh = Circle(centre + Vector3.back * 0.012f, Vector3.right, Vector3.up, radius, radius, 24);
        s.Face(Vector3.forward, 1, mesh.GetRange(0, 24).ToArray());
        for (int i = -2; i <= 2; i++)
        {
            float x = i * 0.065f, h = Mathf.Sqrt(radius * radius - x * x);
            s.Box(centre + new Vector3(x, 0f, -0.006f), new Vector3(0.006f, h * 2f, 0.004f), Quaternion.identity, 2);
            s.Box(centre + new Vector3(0f, x, -0.006f), new Vector3(h * 2f, 0.006f, 0.004f), Quaternion.identity, 2);
        }
        s.Tube(new[] { centre + Vector3.up * radius, new Vector3(0f, 0f, 0.04f) }, k => 0.004f, 4, 2, false);
        s.Box(new Vector3(0f, 0f, 0.03f), new Vector3(0.016f, 0.016f, 0.06f), Quaternion.identity, 3);
        Part(root, "", s, _bark, _hollow, _cord, _iron);
    }

    // ------------------------------------------------------------------ floor things

    private static void ShoeRow(Transform root)
    {
        Shape s = new Shape();
        ShoePair(s, -0.36f, 0.29f, 0.24f, ShoeRubber);    // the man's boots
        ShoePair(s, -0.11f, 0.27f, 0f, ShoeLeather);
        ShoePair(s, 0.13f, 0.25f, 0f, ShoeRubber);
        ShoePair(s, 0.36f, 0.17f, 0f, ShoeChild);         // a child's
        Part(root, "", s, _leather, _rubber, _childShoe, _hollow);
    }

    private static void ShoePairPiece(Transform root, float length, float shaft, int material)
    {
        Shape s = new Shape();
        ShoePair(s, 0f, length, shaft, material);
        Part(root, "", s, _leather, _rubber, _childShoe, _hollow);
    }

    // Toes toward the wall (-z), as taken off on coming in.
    private static void ShoePair(Shape s, float x, float length, float shaft, int material)
    {
        float width = length * 0.37f;
        foreach (float side in new[] { -1f, 1f })
        {
            s.Matrix = Matrix4x4.TRS(new Vector3(x + side * width * 0.58f, 0f, Range(-0.02f, 0.02f)), Quaternion.Euler(0f, 180f + Range(-9f, 9f), 0f), Vector3.one);
            Shoe(s, length, width, shaft, material);
        }
        s.Matrix = Matrix4x4.identity;
    }

    private static void Shoe(Shape s, float length, float width, float shaft, int material)
    {
        float[] at = { 0f, 0.07f, 0.22f, 0.4f, 0.57f, 0.74f, 0.9f, 1f };
        float[] wide = { 0.5f, 0.82f, 0.92f, 0.82f, 0.92f, 1f, 0.84f, 0.42f };
        float[] high = { 0.68f, 0.94f, 1f, 0.86f, 0.68f, 0.58f, 0.48f, 0.28f };
        const int sides = 10;
        float height = length * 0.32f;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < at.Length; i++)
        {
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides, up = Mathf.Sin(a);
                ring[k] = new Vector3(Mathf.Cos(a) * width * 0.5f * wide[i], up > 0f ? Mathf.Pow(up, 0.7f) * height * high[i] : 0f, (at[i] - 0.5f) * length);
            }
            rings.Add(ring);
        }
        // The opening at the ankle is dark.
        s.Loft(rings, (i, k) => shaft <= 0f && (i == 1 || i == 2) && k >= 1 && k <= 3 ? ShoeInside : material, material, material);

        if (shaft <= 0f) return;
        List<Vector3[]> leg = new List<Vector3[]>();
        for (int i = 0; i <= 3; i++)
        {
            float t = i / 3f, grow = 0.92f + 0.16f * t;
            leg.Add(Ring(new Vector3(0f, Mathf.Lerp(height * 0.6f, shaft, t), -length * 0.24f - t * 0.01f), width * 0.43f * grow, length * 0.19f * grow, sides));
        }
        s.Loft(leg, (i, k) => material, -1, ShoeInside);
    }

    private static void Sack(Transform root, float height, float width, float depth, float lean)
    {
        Shape s = new Shape();
        SackBody(s, height, width, depth, lean, null);
        float neck = 0.2f;
        s.Tube(Circle(new Vector3(lean * 0.77f, height * 0.88f, 0f), Vector3.right, Vector3.forward, width * 0.5f * neck + 0.008f, depth * 0.5f * neck + 0.008f, 12),
            k => 0.008f, 4, 1, false);
        Part(root, "", s, _sackCloth, _cord);
    }

    // A slumped sack standing on the origin; "bands" gives a submesh per ring segment (woven stripes).
    private static void SackBody(Shape s, float height, float width, float depth, float lean, int[] bands)
    {
        float[] t = { 0f, 0.06f, 0.2f, 0.4f, 0.58f, 0.72f, 0.82f, 0.88f, 0.93f, 1f };
        float[] r = { 0.74f, 0.95f, 1f, 0.95f, 0.85f, 0.68f, 0.42f, 0.2f, 0.34f, 0.1f };
        const int sides = 14;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < t.Length; i++)
        {
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                float bulge = r[i] * (1f + Range(-0.07f, 0.06f));
                float y = t[i] * height + (i > 1 ? Range(-0.012f, 0.012f) : 0f);
                ring[k] = new Vector3(Mathf.Cos(a) * width * 0.5f * bulge + lean * t[i] * t[i], y, Mathf.Sin(a) * depth * 0.5f * bulge);
            }
            rings.Add(ring);
        }
        s.Loft(rings, bands == null ? (Func<int, int, int>)null : (i, k) => bands[i % bands.Length], 0, 0);
    }

    // Split logs stacked between two stakes, every one turned its own way.
    private static void WoodStack(Transform root)
    {
        const float width = 1.42f, cell = 0.122f, rise = 0.108f;
        Shape s = new Shape();
        for (int row = 0; row < 8; row++)
        {
            int full = Mathf.FloorToInt(width / cell) - (row % 2);
            int count = row < 6 ? full : full - (row - 5) * 3 - _rng.Next(0, 2);
            float start = -full * cell * 0.5f + cell * 0.5f + (row < 6 ? 0f : Range(0f, cell * 3f));
            for (int i = 0; i < count; i++)
            {
                s.Matrix = Matrix4x4.TRS(new Vector3(start + i * cell, 0.062f + row * rise + Range(-0.006f, 0.006f), Range(-0.015f, 0.015f)),
                    Quaternion.Euler(0f, Range(-2.5f, 2.5f), 0f) * Quaternion.Euler(0f, 0f, Range(0f, 360f)), Vector3.one);
                SplitLog(s, _rng.Next(0, 5), Range(0.34f, 0.38f));
            }
        }
        s.Matrix = Matrix4x4.identity;
        foreach (float x in new[] { -width * 0.5f - 0.03f, width * 0.5f + 0.03f })
            s.Tube(new[] { new Vector3(x, 0f, 0.05f), new Vector3(x * 1.02f, 0.88f, 0.05f) }, k => 0.028f, 7, 0, true);
        Part(root, "", s, _bark, _cutWood);
    }

    // kind 0-1: quarter wedge, 2-3: half round, 4: whole round. Submesh 0 is bark, 1 is bare wood.
    private static void SplitLog(Shape s, int kind, float length)
    {
        List<Vector2> p = new List<Vector2>();
        int firstBark, barkEdges;
        if (kind <= 1)
        {
            p.Add(Vector2.zero);
            for (int i = 0; i <= 3; i++) p.Add(new Vector2(Mathf.Cos(i * Mathf.PI / 6f), Mathf.Sin(i * Mathf.PI / 6f)) * 0.108f);
            firstBark = 1;
            barkEdges = 3;
        }
        else if (kind <= 3)
        {
            for (int i = 0; i <= 4; i++) p.Add(new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f)) * 0.07f);
            firstBark = 0;
            barkEdges = 4;
        }
        else
        {
            for (int i = 0; i < 7; i++) p.Add(new Vector2(Mathf.Cos(i * Mathf.PI * 2f / 7f), Mathf.Sin(i * Mathf.PI * 2f / 7f)) * 0.056f);
            firstBark = 0;
            barkEdges = 7;
        }
        Vector2 mid = Vector2.zero;
        foreach (Vector2 q in p) mid += q;
        mid /= p.Count;

        float h = length * 0.5f;
        Vector3[] front = new Vector3[p.Count], back = new Vector3[p.Count];
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 q = p[i] - mid;
            front[i] = new Vector3(q.x, q.y, h);
            back[i] = new Vector3(q.x, q.y, -h);
        }
        for (int i = 0; i < p.Count; i++)
        {
            int j = (i + 1) % p.Count;
            Vector3 outward = (front[i] + front[j]) * 0.5f;
            outward.z = 0f;
            s.Face(outward, i >= firstBark && i < firstBark + barkEdges ? 0 : 1, back[i], back[j], front[j], front[i]);
        }
        s.Face(Vector3.forward, 1, front);
        s.Face(Vector3.back, 1, back);
    }

    private static void Pitchfork(Transform root)
    {
        Shape s = new Shape();
        s.Tube(new[] { new Vector3(0f, 0f, 0.27f), new Vector3(0.004f, 0.7f, 0.15f), new Vector3(0f, 1.34f, 0.04f) }, k => 0.018f, 7, 0, true);
        s.Tube(new[] { new Vector3(-0.11f, 1.35f, 0.038f), new Vector3(0.11f, 1.35f, 0.038f) }, k => 0.013f, 6, 1, true);
        foreach (float x in new[] { -0.105f, 0f, 0.105f })
        {
            float[] radius = { 0.01f, 0.008f, 0.0025f };
            s.Tube(new[] { new Vector3(x, 1.35f, 0.038f), new Vector3(x * 1.08f, 1.49f, 0.02f), new Vector3(x * 1.02f, 1.63f, 0.035f) }, k => radius[k], 5, 1, true);
        }
        Part(root, "", s, _bark, _iron);
    }

    // A rolled kilim standing on end, its top against the wall (-z).
    private static void RolledKilim(Transform root)
    {
        Vector3 foot = new Vector3(0f, 0.02f, 0.2f), top = new Vector3(0f, 1.38f, 0f), axis = (top - foot).normalized;
        List<Vector3> path = new List<Vector3>();
        for (int i = 0; i <= 12; i++) path.Add(Vector3.Lerp(foot, top, i / 12f));
        Shape s = new Shape();
        const float radius = 0.115f;
        int[] bands = { 0, 1, 0, 0, 2, 1, 1, 2, 0, 0, 1, 0 };
        List<Vector3[]> rings = new List<Vector3[]>();
        Vector3 a = Vector3.right, b = Vector3.Cross(axis, a).normalized;
        for (int i = 0; i < path.Count; i++)
            rings.Add(Circle(path[i], a, b, radius * (i == 3 || i == 9 ? 0.92f : 1f), radius * (i == 3 || i == 9 ? 0.92f : 1f), 14).GetRange(0, 14).ToArray());
        s.Loft(rings, (i, k) => bands[i], 2, 2);

        List<Vector3> spiral = new List<Vector3>();
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f, angle = t * Mathf.PI * 6f, r = Mathf.Lerp(0.008f, radius * 0.9f, t);
            spiral.Add(top + axis * 0.004f + (a * Mathf.Cos(angle) + b * Mathf.Sin(angle)) * r);
        }
        s.Tube(spiral, k => 0.006f, 4, 1, true);
        foreach (int i in new[] { 3, 9 })
            s.Tube(Circle(path[i], a, b, radius * 0.95f, radius * 0.95f, 14), k => 0.008f, 4, 3, false);
        Part(root, "", s, _rugRed, _rugCream, _rugDark, _cord);
    }

    private static void WoolPile(Transform root)
    {
        Shape s = new Shape();
        for (int i = 0; i < 9; i++)
        {
            float r = Range(0.08f, 0.13f), x = Range(-0.18f, 0.18f) * (i < 6 ? 1f : 0.4f);
            s.Ball(new Vector3(x, r * 0.5f + (i < 6 ? 0f : 0.1f), Range(-0.05f, 0.05f)), new Vector3(r, r * 0.65f, r * 0.85f), 5, 9, 0, 0.28f);
        }
        Part(root, "", s, _rawWool);
    }

    // A drop spindle (kirman) put down with its yarn half wound.
    private static void Spindle(Transform root)
    {
        Shape s = new Shape();
        s.Box(new Vector3(0f, 0.012f, 0f), new Vector3(0.24f, 0.016f, 0.028f), Quaternion.Euler(0f, 35f, 0f), 0);
        s.Box(new Vector3(0f, 0.028f, 0f), new Vector3(0.24f, 0.016f, 0.028f), Quaternion.Euler(0f, 125f, 0f), 0);
        s.Tube(new[] { new Vector3(0f, 0.02f, 0f), new Vector3(0.05f, 0.23f, 0.02f) }, k => 0.008f, 6, 0, true);
        s.Ball(new Vector3(0.005f, 0.058f, 0f), new Vector3(0.068f, 0.036f, 0.068f), 5, 10, 1, 0.08f);
        s.Tube(new[] { new Vector3(0.05f, 0.05f, 0.03f), new Vector3(0.11f, 0.004f, 0.06f), new Vector3(0.07f, 0.004f, 0.11f), new Vector3(0.14f, 0.004f, 0.13f) },
            k => 0.0035f, 4, 1, true);
        Part(root, "", s, _bark, _wool);
    }

    private static void SheetedSitter(Transform root)
    {
        Drape(root, 0.6f, 0.46f, 0.4f, (x, z) =>
        {
            float h = 0f, ax = Mathf.Abs(x);
            if (ax < 0.23f && z > -0.19f && z < 0.18f) h = 0.46f;                                 // seat
            if (ax < 0.2f && z > -0.2f && z < -0.13f) h = Mathf.Max(h, 0.92f);                    // chair back
            if (ax < 0.17f && z > -0.08f && z < 0.17f) h = Mathf.Max(h, z > 0.08f ? 0.66f : 0.59f);   // lap and knees
            float body = x * x / 0.034f + (z + 0.08f) * (z + 0.08f) / 0.01f;
            if (body < 1f) h = Mathf.Max(h, 0.96f + 0.08f * (1f - body));
            if (ax < 0.215f && z > -0.15f && z < -0.03f) h = Mathf.Max(h, 1.0f);                  // shoulders
            float hx = x - 0.02f, hz = z + 0.045f, rr = hx * hx + hz * hz;
            if (rr < 0.0144f) h = Mathf.Max(h, 1.22f + Mathf.Sqrt(0.0144f - rr));                 // head, a little to one side
            return h;
        });
    }

    private static void SheetedChest(Transform root)
    {
        Drape(root, 0.95f, 0.42f, 2.1f, (x, z) =>
        {
            float h = Mathf.Abs(x) < 0.42f && Mathf.Abs(z) < 0.17f ? 0.58f + 0.04f * Mathf.Cos(x * 4f) : 0f;
            if (Mathf.Abs(x - 0.2f) < 0.11f && Mathf.Abs(z) < 0.1f) h = 0.76f;
            return h;
        });
    }

    private static void SheetedTall(Transform root)
    {
        Drape(root, 0.6f, 0.38f, 4.4f, (x, z) =>
        {
            float h = Mathf.Abs(x) < 0.25f && Mathf.Abs(z) < 0.14f ? 0.42f : 0f;
            if (Mathf.Abs(x) < 0.2f && Mathf.Abs(z) < 0.09f) h = 1.34f + 0.09f * (1f - x * x / 0.04f);
            return h;
        });
    }

    // A sheet thrown over something: a height field over the footprint, softened, with folds toward the floor.
    private static void Drape(Transform root, float width, float depth, float phase, Func<float, float, float> support)
    {
        const int nx = 30, nz = 26;
        float[,] raw = new float[nx + 1, nz + 1];
        for (int i = 1; i < nx; i++)
            for (int j = 1; j < nz; j++)
                raw[i, j] = support((i / (float)nx - 0.5f) * width, (j / (float)nz - 0.5f) * depth);
        float[,] h = (float[,])raw.Clone();
        for (int pass = 0; pass < 2; pass++)
        {
            float[,] next = new float[nx + 1, nz + 1];
            for (int i = 1; i < nx; i++)
                for (int j = 1; j < nz; j++)
                {
                    float sum = 0f;
                    for (int a = -1; a <= 1; a++)
                        for (int b = -1; b <= 1; b++) sum += h[i + a, j + b];
                    next[i, j] = Mathf.Max(sum / 9f, raw[i, j] * 0.93f);
                }
            h = next;
        }

        Vector3[,] p = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nz; j++)
            {
                float u = i / (float)nx * 2f - 1f, v = j / (float)nz * 2f - 1f;
                float low = 1f - Mathf.Clamp01(h[i, j] / 0.55f);
                float fold = Mathf.Sin(Mathf.Atan2(v, u) * 13f + phase) * 0.014f * low;
                float x = u * width * 0.5f * (1f - 0.14f * v * v * v * v) + u * fold;
                float z = v * depth * 0.5f * (1f - 0.14f * u * u * u * u) + v * fold;
                p[i, j] = new Vector3(x, Mathf.Max(0.003f, h[i, j] + (Mathf.PerlinNoise(x * 14f + phase, z * 14f) - 0.5f) * 0.03f), z);
            }
        Shape s = new Shape();
        s.Grid(p, Vector3.up, 0, null);
        Part(root, "", s, _sheet);
    }

    // ------------------------------------------------------------------ cobwebs and scatter

    // From a ceiling corner (the origin) along both walls, sagging between them. Seen from either side.
    private static void Cobweb(Transform root, Vector3 alongA, Vector3 alongB, float size)
    {
        const int spokes = 8, steps = 4;
        Vector3 apex = (alongA + alongB) * 0.008f + Vector3.down * 0.008f;
        Vector3[,] p = new Vector3[spokes + 1, steps + 1];
        for (int i = 0; i <= spokes; i++)
        {
            float angle = i * Mathf.PI * 0.5f / spokes;
            Vector3 dir = alongA * Mathf.Cos(angle) + alongB * Mathf.Sin(angle);
            float reach = size * (1f - 0.2f * Mathf.Sin(angle * 2f));
            float drop = size * (0.2f + 0.2f * Mathf.Abs(Mathf.Cos(angle * 2f)));
            for (int j = 0; j <= steps; j++)
            {
                float f = j / (float)steps;
                p[i, j] = apex + dir * (reach * f) + Vector3.down * (drop * f + size * 0.1f * Mathf.Sin(f * Mathf.PI));
            }
        }
        Func<int, int, Vector2> uv = (i, j) =>
        {
            float angle = i * Mathf.PI * 0.5f / spokes;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (j / (float)steps);
        };
        Shape s = new Shape();
        s.Grid(p, Vector3.up, 0, uv);
        s.Grid(p, Vector3.down, 0, uv);
        Part(root, "", s, _web);
    }

    private static void Straw(Transform root, float radius, int blades)
    {
        Shape s = new Shape();
        for (int i = 0; i < blades; i++)
        {
            float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f)) * radius, turn = Range(0f, Mathf.PI * 2f);
            Vector3 c = new Vector3(Mathf.Cos(a) * r, Range(0.006f, 0.02f), Mathf.Sin(a) * r);
            Vector3 along = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * Range(0.05f, 0.11f);
            Vector3 side = new Vector3(-along.z, 0f, along.x).normalized * 0.0032f;
            Vector3 lift = Vector3.up * Range(-0.004f, 0.004f);
            s.Face(Vector3.up, 0, c - along - side, c - along + side, c + along + side + lift, c + along - side + lift);
        }
        Part(root, "", s, _hay);
    }

    private static void Dirt(Transform root, float radius)
    {
        // The ragged edge is in the texture, which fades out before the quad ends: a cut polygon looked like a hole in the floor.
        Shape s = new Shape();
        float turn = Range(0f, Mathf.PI * 2f);
        s.Patch(new Vector3(0f, 0.005f, 0f), new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * radius * 1.25f,
            new Vector3(-Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * radius * Range(0.95f, 1.25f));
        Part(root, "", s, _dirt);
    }

    // ------------------------------------------------------------------ mesh helpers

    // Points of an ellipse; the first point is repeated at the end so it closes as a tube.
    private static List<Vector3> Circle(Vector3 centre, Vector3 a, Vector3 b, float ra, float rb, int points)
    {
        List<Vector3> path = new List<Vector3>(points + 1);
        for (int i = 0; i <= points; i++)
        {
            float t = (i % points) * Mathf.PI * 2f / points;
            path.Add(centre + a * (Mathf.Cos(t) * ra) + b * (Mathf.Sin(t) * rb));
        }
        return path;
    }

    // A horizontal elliptic cross-section.
    private static Vector3[] Ring(Vector3 centre, float rx, float rz, int sides)
    {
        Vector3[] ring = new Vector3[sides];
        for (int k = 0; k < sides; k++)
        {
            float a = k * Mathf.PI * 2f / sides;
            ring[k] = centre + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
        }
        return ring;
    }

    // Bakes the shape into a mesh asset named after the piece and hangs it under the piece's root.
    private static void Part(Transform root, string suffix, Shape shape, params Material[] materials)
    {
        string name = root.name + suffix;
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = shape.Bake(name, materials.Length);
        go.AddComponent<MeshRenderer>().sharedMaterials = materials;
    }

    private sealed class Shape
    {
        public Matrix4x4 Matrix = Matrix4x4.identity;
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<List<int>> _tris = new List<List<int>>();

        private List<int> Sub(int i)
        {
            while (_tris.Count <= i) _tris.Add(new List<int>());
            return _tris[i];
        }

        private int Add(Vector3 local, Vector2 uv)
        {
            _v.Add(Matrix.MultiplyPoint3x4(local));
            _uv.Add(uv);
            return _v.Count - 1;
        }

        private float Facing(int a, int b, int c, Vector3 hint) => Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), hint);

        private void Triangle(int sub, int a, int b, int c, bool flip)
        {
            List<int> t = Sub(sub);
            t.Add(a);
            t.Add(flip ? c : b);
            t.Add(flip ? b : c);
        }

        // A flat convex polygon facing "outward".
        public void Face(Vector3 outward, int sub, params Vector3[] points)
        {
            int first = _v.Count;
            foreach (Vector3 p in points) Add(p, new Vector2(p.x + p.z, p.y + p.z));
            Vector3 hint = Matrix.MultiplyVector(outward);
            float score = 0f;
            for (int i = 1; i < points.Length - 1; i++) score += Facing(first, first + i, first + i + 1, hint);
            for (int i = 1; i < points.Length - 1; i++) Triangle(sub, first, first + i, first + i + 1, score < 0f);
        }

        // A flat quad facing up that shows the whole texture once; x and z are half its sides.
        public void Patch(Vector3 centre, Vector3 x, Vector3 z)
        {
            int first = Add(centre - x - z, Vector2.zero);
            Add(centre + x - z, new Vector2(1f, 0f));
            Add(centre + x + z, Vector2.one);
            Add(centre - x + z, new Vector2(0f, 1f));
            bool flip = Facing(first, first + 1, first + 2, Vector3.up) < 0f;
            Triangle(0, first, first + 1, first + 2, flip);
            Triangle(0, first, first + 2, first + 3, flip);
        }

        // Skins a row of closed cross-sections. "sub" picks the submesh by (segment, side); a cap submesh of -1 leaves the end open.
        public void Loft(IList<Vector3[]> rings, Func<int, int, int> sub, int capStart, int capEnd)
        {
            int n = rings[0].Length, row = n + 1, first = _v.Count;
            Vector3[] centre = new Vector3[rings.Count];
            for (int i = 0; i < rings.Count; i++)
            {
                Vector3 c = Vector3.zero;
                for (int s = 0; s < n; s++) c += rings[i][s];
                centre[i] = Matrix.MultiplyPoint3x4(c / n);
                for (int s = 0; s <= n; s++) Add(rings[i][s % n], new Vector2((float)s / n, i * 0.25f));
            }

            // One decision for the whole skin: the winding that faces away from the axis.
            float score = 0f;
            for (int i = 0; i < rings.Count - 1; i++)
            {
                Vector3 mid = (centre[i] + centre[i + 1]) * 0.5f;
                for (int s = 0; s < n; s++)
                {
                    int a = first + i * row + s, b = a + 1, c = a + row, d = c + 1;
                    score += Facing(a, b, c, (_v[a] + _v[b] + _v[c]) / 3f - mid) + Facing(b, d, c, (_v[b] + _v[d] + _v[c]) / 3f - mid);
                }
            }
            for (int i = 0; i < rings.Count - 1; i++)
                for (int s = 0; s < n; s++)
                {
                    int a = first + i * row + s, b = a + 1, c = a + row, d = c + 1, k = sub == null ? 0 : sub(i, s);
                    Triangle(k, a, b, c, score < 0f);
                    Triangle(k, b, d, c, score < 0f);
                }

            int last = rings.Count - 1;
            if (capStart >= 0) Cap(first, n, centre[0], centre[0] - centre[1], capStart);
            if (capEnd >= 0) Cap(first + last * row, n, centre[last], centre[last] - centre[last - 1], capEnd);
        }

        private void Cap(int ring, int n, Vector3 centre, Vector3 outward, int sub)
        {
            int k = _v.Count;
            _v.Add(centre);   // already transformed
            _uv.Add(new Vector2(0.5f, 0.5f));
            float score = 0f;
            for (int s = 0; s < n; s++) score += Facing(k, ring + s, ring + s + 1, outward);
            for (int s = 0; s < n; s++) Triangle(sub, k, ring + s, ring + s + 1, score < 0f);
        }

        // A round tube along a path; a path that ends where it starts becomes a ring.
        public void Tube(IList<Vector3> path, Func<int, float> radius, int sides, int sub, bool capped)
        {
            int n = path.Count;
            bool closed = (path[0] - path[n - 1]).sqrMagnitude < 1e-10f;
            List<Vector3[]> rings = new List<Vector3[]>(n);
            Vector3 side = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                Vector3 before = i > 0 ? path[i - 1] : closed ? path[n - 2] : path[0];
                Vector3 after = i < n - 1 ? path[i + 1] : closed ? path[1] : path[n - 1];
                Vector3 dir = (after - before).normalized;
                Vector3 a = Vector3.ProjectOnPlane(side, dir);
                if (a.sqrMagnitude < 0.01f) a = Vector3.ProjectOnPlane(Vector3.forward, dir);
                a.Normalize();
                side = a;
                Vector3 b = Vector3.Cross(dir, a);
                Vector3[] ring = new Vector3[sides];
                float r = radius(i);
                for (int s = 0; s < sides; s++)
                {
                    float t = s * Mathf.PI * 2f / sides;
                    ring[s] = path[i] + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * r;
                }
                rings.Add(ring);
            }
            if (closed) rings[n - 1] = rings[0];
            Loft(rings, (i, s) => sub, capped ? sub : -1, capped ? sub : -1);
        }

        public void Box(Vector3 centre, Vector3 size, Quaternion turn, int sub)
        {
            Vector3 x = turn * Vector3.right * size.x * 0.5f, y = turn * Vector3.up * size.y * 0.5f, z = turn * Vector3.forward * size.z * 0.5f;
            Vector3[] axes = { x, y, z };
            for (int i = 0; i < 3; i++)
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 n = axes[i] * sign, u = axes[(i + 1) % 3], v = axes[(i + 2) % 3];
                    Face(n, sub, centre + n - u - v, centre + n + u - v, centre + n + u + v, centre + n - u + v);
                }
        }

        // A lumpy ellipsoid.
        public void Ball(Vector3 centre, Vector3 radii, int rows, int sides, int sub, float lumps)
        {
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i <= rows; i++)
            {
                float lat = Mathf.Lerp(-0.5f, 0.5f, (float)i / rows) * Mathf.PI;
                Vector3[] ring = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float k = 1f + Range(-lumps, lumps) * 0.5f;
                    ring[s] = centre + Vector3.Scale(new Vector3(Mathf.Cos(a) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(a) * Mathf.Cos(lat)), radii) * k;
                }
                rings.Add(ring);
            }
            Loft(rings, (i, s) => sub, -1, -1);
        }

        // An open surface; its winding is chosen so that on the whole it faces "outward".
        public void Grid(Vector3[,] p, Vector3 outward, int sub, Func<int, int, Vector2> uv)
        {
            int nx = p.GetLength(0) - 1, nz = p.GetLength(1) - 1, row = nx + 1, first = _v.Count;
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                    Add(p[i, j], uv != null ? uv(i, j) : new Vector2((float)i / nx, (float)j / nz));

            Vector3 hint = Matrix.MultiplyVector(outward);
            float score = 0f;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = first + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    score += Facing(a, c, b, hint) + Facing(b, c, d, hint);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = first + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    Triangle(sub, a, c, b, score < 0f);
                    Triangle(sub, b, c, d, score < 0f);
                }
        }

        public Mesh Bake(string name, int subMeshes)
        {
            string path = MeshDir + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_v);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = subMeshes;
            for (int i = 0; i < subMeshes; i++) mesh.SetTriangles(Sub(i), i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
