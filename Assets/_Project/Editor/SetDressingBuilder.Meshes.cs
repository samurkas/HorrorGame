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
    private static Material _curtain, _darkWood, _jarGlass, _pickle, _jam, _oilTin, _oilPaint, _copper, _enamel, _enamelRim;
    private static Material _bookRed, _bookGreen, _bookBlue, _paper, _radioCase, _radioCloth, _wallKilim, _calendar;

    private const string WovenNormalPath = "Assets/ThirdParty/AmbientCG/Fabric030/Fabric030_2K-JPG_NormalGL.jpg";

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
        Texture2D weave = WovenNormal();
        Texture2D wool = ThreadTexture("Dress_WoolThread", 11, 0.34f, null);
        Texture2D linen = ThreadTexture("Dress_LinenThread", 23, 0.26f, null);
        _coatWool = Cloth("Dress_CoatWool", new Color(0.215f, 0.175f, 0.14f), 0.04f, wool, weave, 1.4f, 1f);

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
        _sheet = Cloth("Dress_Sheet", new Color(0.47f, 0.44f, 0.37f), 0.02f, linen, weave, 1.2f, 1f);
        _scarf = Cloth("Dress_Scarf", new Color(0.19f, 0.21f, 0.27f), 0.03f, wool, weave, 0.9f, 1f);
        _curtain = Cloth("Dress_Curtain", new Color(0.52f, 0.46f, 0.35f), 0.02f, linen, weave, 0.7f, 1f);
        _hollow = New("Dress_Shadow", new Color(0.012f, 0.01f, 0.009f), 0f);
        _leather = New("Dress_Leather", new Color(0.12f, 0.07f, 0.04f), 0.2f);
        _rubber = New("Dress_Rubber", new Color(0.03f, 0.03f, 0.032f), 0.3f);
        _childShoe = New("Dress_ChildShoe", new Color(0.24f, 0.045f, 0.035f), 0.18f);
        _rawWool = New("Dress_RawWool", new Color(0.40f, 0.37f, 0.30f), 0.02f);
        _dirt = StoveAndBarnBuilder.Stain("Dress_DirtStain", new Color(0.05f, 0.038f, 0.026f, 0.72f), 0.02f, StoveAndBarnBuilder.StainTexture());
        _web = CobwebMaterial();

        _darkWood = Reuse("Furn_DarkWood", new Color(0.13f, 0.08f, 0.05f), 0.22f);
        _copper = Reuse("Models_DarkCopper", new Color(0.30f, 0.16f, 0.09f), 0.42f);
        _jarGlass = Reuse("Pantry_JarGlass", new Color(0.42f, 0.34f, 0.20f), 0.72f);
        _pickle = New("Dress_JarPickle", new Color(0.22f, 0.24f, 0.07f), 0.7f);
        _jam = New("Dress_JarJam", new Color(0.22f, 0.04f, 0.03f), 0.7f);
        _oilTin = Metallic(New("Dress_OilTin", new Color(0.34f, 0.33f, 0.29f), 0.45f), 0.7f);
        _oilPaint = New("Dress_OilPaint", new Color(0.34f, 0.24f, 0.06f), 0.35f);
        _enamel = New("Dress_Enamel", new Color(0.56f, 0.55f, 0.49f), 0.62f);
        _enamelRim = New("Dress_EnamelRim", new Color(0.05f, 0.08f, 0.19f), 0.62f);
        _bookRed = New("Dress_BookRed", new Color(0.24f, 0.055f, 0.04f), 0.12f);
        _bookGreen = New("Dress_BookGreen", new Color(0.09f, 0.13f, 0.08f), 0.12f);
        _bookBlue = New("Dress_BookBlue", new Color(0.07f, 0.09f, 0.16f), 0.12f);
        _paper = New("Dress_Paper", new Color(0.56f, 0.50f, 0.37f), 0.03f);
        _radioCase = New("Dress_RadioCase", new Color(0.19f, 0.105f, 0.055f), 0.36f);
        _radioCloth = Cloth("Dress_RadioCloth", new Color(0.22f, 0.18f, 0.12f), 0.02f, linen, weave, 1.5f, 6f);
        _calendar = Cloth("Dress_Calendar", new Color(0.85f, 0.83f, 0.78f), 0.02f, CalendarTexture(), null, 0f, 1f);
        KilimTextures("Dress_WallKilim", 1.45f, 1.0f, 300, 0.2f, out Texture2D kilim, out Texture2D kilimNormal);
        _wallKilim = Cloth("Dress_WallKilim", new Color(0.84f, 0.80f, 0.76f), 0.02f, kilim, kilimNormal, 0.8f, 1f);
    }

    private static Material Metallic(Material m, float metallic)
    {
        m.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ woven things (FurnitureBuilder uses these too)

    internal static Texture2D WovenNormal() => HouseBlockoutBuilder.ImportTexture(WovenNormalPath, true);

    /// <summary>A Lit cloth material: albedo times tint, with a normal map that shares its tiling.</summary>
    internal static Material Cloth(string name, Color tint, float smooth, Texture2D albedo, Texture2D normal, float bump, float tiling)
    {
        Material m = HouseBlockoutBuilder.Mat(name, tint, smooth);
        m.SetTexture("_BaseMap", albedo);
        m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static Texture2D WriteTexture(string name, int width, int height, Color[] pixels, bool normal, bool repeat)
    {
        HouseBlockoutBuilder.EnsureFolder(TextureDir);
        string path = TextureDir + "/" + name + ".png";
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>A tangent space normal map from a height field (heights in pixels).</summary>
    internal static Color[] NormalsFrom(float[] heights, int width, int height, bool repeat)
    {
        Color[] pixels = new Color[width * height];
        int At(int i, int n) => repeat ? (i + n) % n : Mathf.Clamp(i, 0, n - 1);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = heights[y * width + At(x + 1, width)] - heights[y * width + At(x - 1, width)];
                float dy = heights[At(y + 1, height) * width + x] - heights[At(y - 1, height) * width + x];
                Vector3 n = new Vector3(-dx * 0.5f, -dy * 0.5f, 1f).normalized;
                pixels[y * width + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        return pixels;
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    // Value noise on a lattice of "cells" by "cells" that wraps, so the texture tiles.
    private static float Wrapped(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = Mathf.SmoothStep(0f, 1f, x - x0), fy = Mathf.SmoothStep(0f, 1f, y - y0);
        float Corner(int i, int j) => Hash((i % cells + cells) % cells, (j % cells + cells) % cells, seed);
        return Mathf.Lerp(Mathf.Lerp(Corner(x0, y0), Corner(x0 + 1, y0), fx), Mathf.Lerp(Corner(x0, y0 + 1), Corner(x0 + 1, y0 + 1), fx), fy);
    }

    /// <summary>
    /// Tileable woven threads, near white so that the material's colour is the dye: uneven yarns, soiled and faded
    /// patches. "dye" may tint it by height in the tile (stripes).
    /// </summary>
    internal static Texture2D ThreadTexture(string name, int seed, float mottle, Func<float, Color> dye)
    {
        const int n = 256;
        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n, v = y / (float)n;
                float yarn = (((x / 2) + (y / 2)) & 1) == 0 ? Hash(0, y / 2, seed) : Hash(x / 2, 0, seed + 1);
                float patch = Wrapped(u, v, 4, seed + 2) * 0.65f + Wrapped(u, v, 11, seed + 3) * 0.35f;
                float k = 0.93f + (yarn - 0.5f) * 0.2f + (patch - 0.55f) * mottle * 1.6f;
                Color c = dye != null ? dye(v) : Color.white;
                pixels[y * n + x] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k * 0.98f), 1f);
            }
        return WriteTexture(name, n, n, pixels, false, true);
    }

    // Undyed wool, madder red, indigo and walnut brown.
    private static readonly Color[] Dyes =
    {
        new Color(0.70f, 0.62f, 0.47f), new Color(0.50f, 0.15f, 0.10f), new Color(0.13f, 0.18f, 0.33f), new Color(0.24f, 0.15f, 0.09f),
    };

    /// <summary>
    /// A flat-woven kilim, "length" by "width" metres: guard stripes, a saw-tooth border and stepped diamonds, drawn in
    /// knots so that every edge steps. X runs along the rug; it is faded all over and worn thin down the middle.
    /// </summary>
    internal static void KilimTextures(string name, float length, float width, int pixelsPerMetre, float wear, out Texture2D albedo, out Texture2D normal)
    {
        int w = Mathf.RoundToInt(length * pixelsPerMetre), h = Mathf.RoundToInt(width * pixelsPerMetre);
        Color[] pixels = new Color[w * h];
        float[] heights = new float[w * h];
        const float knot = 0.015f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float mx = (x + 0.5f) / pixelsPerMetre, my = (y + 0.5f) / pixelsPerMetre;
                int kx = Mathf.FloorToInt(mx / knot), ky = Mathf.FloorToInt(my / knot);
                Color c = Dyes[KilimDye((kx + 0.5f) * knot, (ky + 0.5f) * knot, length, width)];

                // Dye lots change from weft to weft, and forty years have greyed all of them.
                c *= 0.86f + 0.26f * Mathf.PerlinNoise(mx * 11f + 3f, 0.37f) + (Hash(kx, ky, 5) - 0.5f) * 0.12f;
                c = Color.Lerp(c, new Color(0.45f, 0.39f, 0.31f), 0.2f);

                float middle = 1f - Mathf.Clamp01(Mathf.Abs(my - width * 0.5f) / (width * 0.4f));
                float ends = Mathf.Clamp01(Mathf.Min(mx, length - mx) / (length * 0.2f));
                float patch = Mathf.PerlinNoise(mx * 3.1f + 3f, my * 3.1f + 11f) * 0.7f + Mathf.PerlinNoise(mx * 17f, my * 17f) * 0.3f;
                float worn = Mathf.Clamp01(middle * ends * 1.8f) * Mathf.Clamp01(patch * 2.2f - 0.55f) * wear * 1.4f;
                c = Color.Lerp(c, (y / 3) % 2 == 0 ? new Color(0.53f, 0.46f, 0.35f) : new Color(0.36f, 0.30f, 0.23f), Mathf.Clamp01(worn));

                // Weft ribs, five pixels apart; a slit where one knot's colour ends.
                float rib = Mathf.Sin(x * Mathf.PI * 2f / 5f);
                heights[y * w + x] = rib * 0.8f * (1f - Mathf.Clamp01(worn) * 0.7f) + Hash(x / 2, y / 3, 9) * 0.6f;
                c *= 0.93f + 0.07f * rib;
                c.a = 1f;
                pixels[y * w + x] = c;
            }
        albedo = WriteTexture(name + "_diff", w, h, pixels, false, false);
        normal = WriteTexture(name + "_nor", w, h, NormalsFrom(heights, w, h, false), true, false);
    }

    // Which dye the knot at (x, y) has; see Dyes.
    private static int KilimDye(float x, float y, float length, float width)
    {
        float side = Mathf.Min(y, width - y), end = Mathf.Min(x, length - x), border = Mathf.Min(side, end);
        if (border < 0.035f) return 3;
        if (border < 0.07f) return 2;
        if (border < 0.165f)
        {
            float tooth = Mathf.Abs(Mathf.Repeat(side <= end ? x : y, 0.12f) / 0.12f - 0.5f) * 2f;
            return (border - 0.07f) / 0.095f < tooth ? 1 : 0;
        }
        if (border < 0.19f) return 2;
        const float edge = 0.215f;
        if (border < edge) return 3;

        float inW = width - edge * 2f, inL = length - edge * 2f;
        float cellY = inW / Mathf.Max(1, Mathf.RoundToInt(inW / 0.62f));
        float cellX = inL / Mathf.Max(1, Mathf.RoundToInt(inL / (cellY * 1.1f)));
        float fx = (x - edge) / cellX, fy = (y - edge) / cellY;
        bool odd = ((Mathf.FloorToInt(fx) + Mathf.FloorToInt(fy)) & 1) != 0;
        float a = Mathf.Abs(Mathf.Repeat(fx, 1f) - 0.5f) * 2f, b = Mathf.Abs(Mathf.Repeat(fy, 1f) - 0.5f) * 2f, d = a + b;
        if (d < 0.2f) return 0;
        if (d < 0.4f) return odd ? 1 : 2;
        if (d < 0.54f) return 0;
        if (d < 0.84f) return odd ? 2 : 3;
        if (d < 1.04f && (Mathf.FloorToInt((a - b + 2f) * 7f) & 1) == 0) return 0;   // hooked teeth
        float ca = 1f - a, cb = 1f - b;
        if ((ca < 0.08f && cb < 0.3f) || (cb < 0.08f && ca < 0.3f)) return 0;         // small crosses between
        return 1;
    }

    // A month's page: a snowy ridge above a grid of little numerals, no words.
    private static Texture2D CalendarTexture()
    {
        const int w = 220, h = 312;
        Color paper = new Color(0.74f, 0.68f, 0.53f), ink = new Color(0.13f, 0.11f, 0.09f), red = new Color(0.45f, 0.10f, 0.07f);
        Color[] pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = paper * (0.9f + 0.14f * Mathf.PerlinNoise(x * 0.03f + 2f, y * 0.03f + 5f));
                if (x > 14 && x < w - 14 && y > 196 && y < h - 16)
                {
                    float ridge = 225f + 50f * Mathf.PerlinNoise(x * 0.022f + 4f, 0.5f) + 12f * Mathf.PerlinNoise(x * 0.11f, 2.5f);
                    c = y < ridge ? Color.Lerp(new Color(0.20f, 0.23f, 0.24f), paper, y > ridge - 9f ? 0.75f : 0f) : new Color(0.38f, 0.44f, 0.50f);
                }
                if (y > 178 && y < 190 && x > 14 && x < w - 14) c = red;
                c.a = 1f;
                pixels[y * w + x] = c;
            }

        // 3 x 5 numerals, one bit to a dot, top row first.
        int[] glyphs = { 31599, 11415, 29671, 29647, 23497, 31183, 31215, 29257, 31727, 31695 };
        void Digit(int digit, int left, int top, Color colour)
        {
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 3; col++)
                {
                    if ((glyphs[digit] & (1 << (14 - row * 3 - col))) == 0) continue;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++) pixels[(top - row * 2 - dy) * w + left + col * 2 + dx] = colour;
                }
        }
        for (int day = 1; day <= 31; day++)
        {
            int cell = day + 1;   // the month begins on a Wednesday, weeks on Monday
            int column = cell % 7, line = cell / 7;
            int left = 18 + column * 28, top = 154 - line * 30;
            Color colour = column == 6 ? red : ink;
            if (day >= 10) Digit(day / 10, left, top, colour);
            Digit(day % 10, left + 8, top, colour);
        }
        return WriteTexture("Dress_CalendarPage", w, h, pixels, false, false);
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

    // The coat's cross sections: y, half width, half depth, sideways drift. The shoulders fall in from the collar.
    private static readonly float[,] CoatShape =
    {
        { -0.012f, 0.038f, 0.022f, 0.000f }, { -0.055f, 0.080f, 0.038f, 0.000f }, { -0.125f, 0.142f, 0.046f, -0.004f },
        { -0.215f, 0.208f, 0.052f, -0.007f }, { -0.300f, 0.200f, 0.060f, -0.004f }, { -0.450f, 0.164f, 0.064f, 0.004f },
        { -0.620f, 0.166f, 0.062f, 0.012f }, { -0.800f, 0.194f, 0.066f, 0.016f }, { -0.960f, 0.214f, 0.070f, 0.012f },
        { -1.100f, 0.234f, 0.060f, 0.005f },
    };

    // A point of the coat's cloth at height y; angle 90 degrees is the middle of the front.
    private static Vector3 CoatCloth(float angle, float y)
    {
        int rows = CoatShape.GetLength(0), i = 0;
        while (i < rows - 2 && y < CoatShape[i + 1, 0]) i++;
        float t = Mathf.InverseLerp(CoatShape[i, 0], CoatShape[i + 1, 0], y);
        float wide = Mathf.Lerp(CoatShape[i, 1], CoatShape[i + 1, 1], t);
        float deep = Mathf.Lerp(CoatShape[i, 2], CoatShape[i + 1, 2], t);
        float drift = Mathf.Lerp(CoatShape[i, 3], CoatShape[i + 1, 3], t);

        // Two sets of folds that wander as they fall, so no two sides of the coat hang alike.
        float hang = Mathf.Clamp01((-y - 0.06f) / 0.45f);
        float fold = hang * (0.32f * Mathf.Sin(angle * 5f + y * 3.1f + 0.7f) + 0.18f * Mathf.Sin(angle * 9f - y * 5.3f));
        float z = Mathf.Sin(angle) * deep * (1f + fold);
        return new Vector3(drift + Mathf.Cos(angle) * wide * (1f + 0.13f * fold), y, 0.075f + (z < 0f ? z * 0.5f : z));
    }

    // An old wool coat hung from a peg (the origin) by its collar: pinched shoulders, limp sleeves, a narrow scarf
    // thrown over the peg and, with "withCap", the flat cap above it. From across a room it still looks like someone.
    private static void Coat(Transform root, bool withCap)
    {
        Shape s = new Shape { Tile = 0.3f };
        const int sides = 40, rows = 24;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i <= rows; i++)
        {
            float y = Mathf.Lerp(CoatShape[0, 0], CoatShape[CoatShape.GetLength(0) - 1, 0], i / (float)rows);
            Vector3[] ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                ring[k] = CoatCloth(a, y);
                if (i == rows) ring[k].y += Mathf.Sin(a * 2f + 0.6f) * 0.032f + Mathf.Sin(a * 5f) * 0.012f;   // the hem has dropped
            }
            rings.Add(ring);
        }
        s.Loft(rings, null, 0, 1);

        // Sleeves hang empty and flat, one a little lower than the other.
        foreach (float side in new[] { -1f, 1f })
        {
            float longer = side < 0f ? -0.045f : 0f;
            float[,] sleeve =   // x, y, z, half width, half depth
            {
                { 0.135f, -0.13f, 0.072f, 0.050f, 0.034f }, { 0.205f, -0.25f, 0.076f, 0.052f, 0.036f }, { 0.228f, -0.40f, 0.084f, 0.044f, 0.030f },
                { 0.232f, -0.56f, 0.090f, 0.040f, 0.028f }, { 0.224f, -0.70f, 0.104f, 0.047f, 0.030f }, { 0.214f, -0.85f + longer, 0.112f, 0.036f, 0.021f },
            };
            List<Vector3[]> arm = new List<Vector3[]>();
            for (int i = 0; i < sleeve.GetLength(0); i++)
            {
                Vector3[] ring = new Vector3[12];
                for (int k = 0; k < ring.Length; k++)
                {
                    float a = k * Mathf.PI * 2f / ring.Length, crease = 1f + 0.16f * Mathf.Sin(a * 3f + i * 2.3f + side);
                    ring[k] = new Vector3(side * sleeve[i, 0] + Mathf.Cos(a) * sleeve[i, 3] * crease, sleeve[i, 1] + Mathf.Sin(a) * 0.008f,
                        sleeve[i, 2] + Mathf.Sin(a) * sleeve[i, 4] * crease);
                }
                arm.Add(ring);
            }
            s.Loft(arm, null, 0, 1);

            // The lapel folded back from the collar.
            Vector3[,] lapel = new Vector3[2, 9];
            for (int j = 0; j <= 8; j++)
            {
                float t = j / 8f, y = Mathf.Lerp(-0.03f, -0.43f, t);
                float inner = Mathf.PI * 0.5f - side * 0.06f, outer = Mathf.PI * 0.5f - side * (0.12f + 0.55f * Mathf.Sin(t * Mathf.PI));
                lapel[0, j] = CoatCloth(inner, y) + Vector3.forward * 0.006f;
                lapel[1, j] = CoatCloth(outer, y) + Vector3.forward * 0.016f;
            }
            Vector2[,] uv = Unrolled(lapel, 0.3f);
            s.Grid(lapel, Vector3.forward, 0, (i, j) => uv[i, j]);
        }

        // The opening down the front and its horn buttons.
        List<Vector3> placket = new List<Vector3>();
        for (int j = 0; j <= 14; j++) placket.Add(CoatCloth(Mathf.PI * 0.5f, Mathf.Lerp(-0.1f, -1.09f, j / 14f)) + Vector3.forward * 0.002f);
        s.Tube(placket, k => 0.006f, 4, 1, true);
        for (int i = 0; i < 4; i++)
            s.Box(CoatCloth(Mathf.PI * 0.5f - 0.16f, -0.47f - i * 0.13f) + Vector3.forward * 0.004f, new Vector3(0.022f, 0.022f, 0.01f),
                Quaternion.Euler(0f, 0f, i * 17f), 1);
        s.Box(new Vector3(0f, 0f, 0.035f), new Vector3(0.022f, 0.022f, 0.07f), Quaternion.identity, 2);   // the peg
        Part(root, "_Wool", s, _coatWool, _hollow, _iron);

        Shape scarf = new Shape { Tile = 0.3f };
        float[,] bunch =   // y, half width, half depth
        {
            { 0.042f, 0.018f, 0.018f }, { 0.022f, 0.062f, 0.040f }, { -0.012f, 0.082f, 0.052f }, { -0.052f, 0.066f, 0.060f }, { -0.095f, 0.040f, 0.040f },
        };
        List<Vector3[]> knot = new List<Vector3[]>();
        for (int i = 0; i < bunch.GetLength(0); i++)
        {
            Vector3[] ring = new Vector3[18];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = k * Mathf.PI * 2f / ring.Length, wrinkle = 1f + 0.22f * Mathf.Sin(a * 4f + i * 1.9f);
                ring[k] = new Vector3(Mathf.Cos(a) * bunch[i, 1] * wrinkle, bunch[i, 0] + 0.012f * Mathf.Sin(a * 3f + i),
                    0.092f + Mathf.Sin(a) * bunch[i, 2] * wrinkle);
            }
            knot.Add(ring);
        }
        scarf.Loft(knot, null, 0, 0);
        Tail(scarf, -0.045f, 0.5f, 0.4f);
        Tail(scarf, 0.052f, 0.36f, 2.3f);
        Part(root, "_Scarf", scarf, _scarf);

        if (!withCap) return;
        Shape cap = new Shape { Tile = 0.3f };
        cap.Matrix = Matrix4x4.TRS(new Vector3(0.014f, 0.085f, 0.085f), Quaternion.Euler(18f, 0f, -21f), Vector3.one);
        cap.Ball(new Vector3(0f, 0.006f, 0f), new Vector3(0.096f, 0.043f, 0.074f), 6, 16, 0, 0.16f);
        cap.Box(new Vector3(0f, -0.022f, 0.072f), new Vector3(0.1f, 0.012f, 0.052f), Quaternion.Euler(9f, 0f, 0f), 0);
        cap.Matrix = Matrix4x4.identity;
        Part(root, "_Cap", cap, _coatWool);
    }

    // One end of the scarf, lying down the front of the coat.
    private static void Tail(Shape s, float x, float length, float phase)
    {
        const int across = 8, down = 14;
        Vector3[,] p = new Vector3[across + 1, down + 1];
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= down; j++)
            {
                float u = i / (float)across * 2f - 1f, t = j / (float)down, y = -0.05f - length * t;
                float half = Mathf.Lerp(0.022f, 0.038f, t);
                float front = CoatCloth(Mathf.PI * 0.5f - x * 4f, Mathf.Min(y, -0.012f)).z;
                float z = Mathf.Max(front, 0.13f - t * 0.05f) + 0.02f + Mathf.Sin(u * 5f + phase) * 0.008f;
                p[i, j] = new Vector3(x * (1f + 0.4f * t) + u * half + Mathf.Sin(t * 4f + phase) * 0.01f, y, z);
            }
        TwoSided(s, p, 0, 0.3f);
    }

    // A narrow headscarf folded over a nail: two lengths of cloth falling in upright folds.
    private static void Headscarf(Transform root)
    {
        Shape s = new Shape();
        const int across = 14, down = 18;
        foreach (bool front in new[] { false, true })
        {
            float length = front ? 0.5f : 0.64f;
            Vector3[,] p = new Vector3[across + 1, down + 1];
            for (int i = 0; i <= across; i++)
                for (int j = 0; j <= down; j++)
                {
                    float u = i / (float)across * 2f - 1f, t = j / (float)down;
                    float open = Mathf.Clamp01(t * 3f);
                    float half = Mathf.Lerp(0.018f, front ? 0.055f : 0.064f, open);
                    float fold = Mathf.Sin(u * 8f + (front ? 0.3f : 2.1f)) * Mathf.Lerp(0.004f, 0.013f, open);
                    float z = front ? Mathf.Lerp(0.052f, 0.044f, open) : Mathf.Lerp(0.04f, 0.018f, open);
                    p[i, j] = new Vector3(u * half + (front ? -0.012f : 0.02f) * open, 0.012f - length * t + u * 0.018f * t, z + fold);
                }
            TwoSided(s, p, 0, 0.3f);
        }
        s.Box(new Vector3(0f, 0.012f, 0.026f), new Vector3(0.036f, 0.012f, 0.056f), Quaternion.identity, 0);   // over the nail
        s.Box(new Vector3(0f, 0f, 0.03f), new Vector3(0.016f, 0.016f, 0.06f), Quaternion.identity, 1);
        Part(root, "", s, _scarf, _iron);
    }

    // Cloth seen from both sides, its texture unrolled in metres.
    private static void TwoSided(Shape s, Vector3[,] p, int sub, float tile)
    {
        Vector2[,] uv = Unrolled(p, tile);
        s.Grid(p, Vector3.forward, sub, (i, j) => uv[i, j]);
        s.Grid(p, Vector3.back, sub, (i, j) => uv[i, j]);
    }

    // Texture coordinates that follow the cloth: the distance along it in each direction, "tile" metres to the tile.
    private static Vector2[,] Unrolled(Vector3[,] p, float tile)
    {
        int nx = p.GetLength(0), ny = p.GetLength(1);
        Vector2[,] uv = new Vector2[nx, ny];
        for (int i = 1; i < nx; i++)
            for (int j = 0; j < ny; j++) uv[i, j].x = uv[i - 1, j].x + Vector3.Distance(p[i, j], p[i - 1, j]) / tile;
        for (int j = 1; j < ny; j++)
            for (int i = 0; i < nx; i++) uv[i, j].y = uv[i, j - 1].y + Vector3.Distance(p[i, j], p[i, j - 1]) / tile;
        return uv;
    }

    // ------------------------------------------------------------------ pantry, kitchen, grandfather's room

    // Preserve jars of different heights in a row, cloth lids tied on. Stands on the origin.
    private static void Jars(Transform root, float width, float depth, float clearance)
    {
        float r = Mathf.Min(0.055f, Mathf.Min(width / 6.6f, depth * 0.42f));
        float[] heights = { 0.21f, 0.14f, 0.175f };
        float[] thick = { 1f, 0.92f, 0.8f };
        Shape s = new Shape();
        for (int n = 0; n < 3; n++)
        {
            float h = Mathf.Min(heights[n], clearance - 0.03f), rad = r * thick[n];
            Vector3 at = new Vector3((n - 1) * r * 2.25f, 0f, n == 1 ? r * 0.25f : -r * 0.1f);
            float[,] profile = { { 0f, 0.82f }, { 0.04f, 1f }, { 0.68f, 1f }, { 0.82f, 0.66f }, { 0.94f, 0.68f } };
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < profile.GetLength(0); i++)
                rings.Add(Ring(at + Vector3.up * (profile[i, 0] * h), rad * profile[i, 1], rad * profile[i, 1], 16));
            int content = n == 1 ? 2 : 1;
            s.Loft(rings, (i, k) => i < 2 ? content : 0, 0, -1);
            float top = h * 0.94f;
            s.Loft(new List<Vector3[]>
            {
                Ring(at + Vector3.up * (top - 0.018f), rad * 0.9f, rad * 0.9f, 16),
                Ring(at + Vector3.up * top, rad * 0.74f, rad * 0.74f, 16),
                Ring(at + Vector3.up * (top + 0.016f), rad * 0.5f, rad * 0.5f, 16),
            }, (i, k) => 3, -1, 3);
            s.Tube(Circle(at + Vector3.up * (top - 0.004f), Vector3.right, Vector3.forward, rad * 0.77f, rad * 0.77f, 14), k => 0.0035f, 4, 4, false);
        }
        Part(root, "", s, _jarGlass, _pickle, _jam, _sheet, _cord);
    }

    // Two square oil tins with their caps and carrying wires.
    private static void OilTins(Transform root, float width, float depth, float clearance)
    {
        float w = Mathf.Min(0.13f, width * 0.45f), d = Mathf.Min(0.09f, depth * 0.8f), h = Mathf.Min(0.2f, clearance - 0.05f);
        Shape s = new Shape();
        foreach (float side in new[] { -1f, 1f })
        {
            float tall = side < 0f ? h : h * 0.86f;
            s.Matrix = Matrix4x4.TRS(new Vector3(side * (w * 0.5f + 0.012f), 0f, 0f), Quaternion.Euler(0f, side * 6f, 0f), Vector3.one);
            s.Box(new Vector3(0f, tall * 0.5f, 0f), new Vector3(w, tall, d), Quaternion.identity, 0);
            s.Box(new Vector3(0f, tall * 0.45f, 0f), new Vector3(w + 0.003f, tall * 0.42f, d + 0.003f), Quaternion.identity, 1);
            s.Box(new Vector3(0f, tall + 0.002f, 0f), new Vector3(w * 1.03f, 0.006f, d * 1.05f), Quaternion.identity, 0);
            s.Tube(new[] { new Vector3(w * 0.26f, tall, 0f), new Vector3(w * 0.26f, tall + 0.022f, 0f) }, k => 0.014f, 10, 2, true);
            s.Tube(new[]
            {
                new Vector3(-w * 0.3f, tall, 0f), new Vector3(-w * 0.22f, tall + 0.026f, 0f),
                new Vector3(0f, tall + 0.028f, 0f), new Vector3(w * 0.06f, tall, 0f),
            }, k => 0.003f, 4, 2, false);
        }
        s.Matrix = Matrix4x4.identity;
        Part(root, "", s, _oilTin, _oilPaint, _iron);
    }

    // Cloths folded and laid one on another.
    private static void FoldedCloth(Transform root, float width, float depth, float clearance)
    {
        float w = Mathf.Min(0.26f, width * 0.85f), d = Mathf.Min(0.17f, depth * 0.85f);
        int count = Mathf.Clamp(Mathf.FloorToInt((clearance - 0.02f) / 0.03f), 1, 4);
        Shape s = new Shape();
        for (int i = 0; i < count; i++)
        {
            float shrink = 1f - i * 0.07f, y = 0.013f + i * 0.028f;
            Quaternion turn = Quaternion.Euler(0f, Range(-6f, 6f), 0f);
            Vector3 centre = new Vector3(Range(-0.012f, 0.012f), y, 0f);
            s.Box(centre, new Vector3(w * shrink, 0.026f, d * shrink - 0.02f), turn, i % 2);
            // The rounded fold along the front.
            Vector3 front = centre + turn * Vector3.forward * (d * shrink * 0.5f - 0.012f);
            s.Tube(new[] { front - turn * Vector3.right * w * shrink * 0.5f, front + turn * Vector3.right * w * shrink * 0.5f }, k => 0.013f, 8, i % 2, true);
        }
        Part(root, "", s, _sheet, _scarf);
    }

    // A wall rack: copper trays stood on the upper shelf, enamel below it, cups and a pan on hooks. Origin: its middle.
    private static void PlateRack(Transform root)
    {
        const float half = 0.415f, low = -0.17f, high = 0.13f;
        Shape s = new Shape { Tile = 0.6f };
        foreach (float x in new[] { -half, half })
            s.Plank(new Vector3(x, 0.05f, 0.065f), new Vector3(0.03f, 0.64f, 0.13f), 0);
        foreach (float y in new[] { low, high })
        {
            s.Plank(new Vector3(0f, y, 0.065f), new Vector3(half * 2f - 0.02f, 0.022f, 0.13f), 0);
            s.Tube(new[] { new Vector3(-half, y + 0.07f, 0.125f), new Vector3(half, y + 0.07f, 0.125f) }, k => 0.007f, 6, 0, true);
        }
        s.Plank(new Vector3(0f, 0.345f, 0.012f), new Vector3(half * 2f + 0.03f, 0.055f, 0.022f), 0);

        Dish(s, new Vector3(-0.24f, high + 0.156f, 0.055f), 0.145f, 1, 1);
        Dish(s, new Vector3(0.05f, high + 0.136f, 0.06f), 0.125f, 1, 1);
        Dish(s, new Vector3(0.28f, high + 0.111f, 0.062f), 0.1f, 1, 1);
        Dish(s, new Vector3(-0.27f, low + 0.111f, 0.07f), 0.1f, 2, 3);
        Dish(s, new Vector3(-0.06f, low + 0.111f, 0.074f), 0.1f, 2, 3);
        Vessel(s, new Vector3(0.2f, low + 0.011f, 0.072f), 0.06f, 0.07f, 2, 3);

        foreach (float x in new[] { -0.28f, -0.14f, 0f })
        {
            Vector3 hook = new Vector3(x, low - 0.012f, 0.09f);
            s.Tube(new[] { hook, hook + new Vector3(0f, -0.03f, 0f), hook + new Vector3(0f, -0.038f, 0.01f) }, k => 0.0028f, 4, 4, false);
            s.Tube(Circle(hook + new Vector3(0f, -0.048f, 0f), Vector3.right, Vector3.up, 0.018f, 0.022f, 12), k => 0.004f, 4, 2, false);
            Vessel(s, hook + new Vector3(0f, -0.145f, 0f), 0.034f, 0.075f, 2, 3);
        }
        Vector3 pan = new Vector3(0.25f, low - 0.012f, 0.08f);
        s.Tube(new[] { pan, pan + Vector3.down * 0.16f }, k => 0.009f, 6, 1, true);
        Dish(s, pan + new Vector3(0f, -0.27f, 0f), 0.115f, 1, 1);
        Part(root, "", s, _darkWood, _copper, _enamel, _enamelRim, _iron);
    }

    // A shallow dish standing on edge, its hollow toward +z, leaning back a little.
    private static void Dish(Shape s, Vector3 centre, float radius, int sub, int rimSub)
    {
        const int around = 24;
        float[] at = { 0f, 0.62f, 0.7f, 0.93f, 1f };
        float[] deep = { 0f, 0f, 0.012f, 0.017f, 0.015f };
        s.Matrix = Matrix4x4.TRS(centre, Quaternion.Euler(-7f, 0f, 0f), Vector3.one);
        foreach (float face in new[] { 1f, -1f })
        {
            Vector3[,] p = new Vector3[around + 1, at.Length];
            for (int i = 0; i <= around; i++)
            {
                float a = (i % around) * Mathf.PI * 2f / around;
                for (int j = 0; j < at.Length; j++)
                    p[i, j] = new Vector3(Mathf.Cos(a) * radius * at[j], Mathf.Sin(a) * radius * at[j], deep[j] - (face < 0f ? 0.006f : 0f));
            }
            s.Grid(p, Vector3.forward * face, sub, null);
        }
        s.Tube(Circle(new Vector3(0f, 0f, 0.012f), Vector3.right, Vector3.up, radius, radius, around), k => 0.0055f, 5, rimSub, false);
        s.Matrix = Matrix4x4.identity;
    }

    // An enamel cup or bowl standing on "foot".
    private static void Vessel(Shape s, Vector3 foot, float radius, float height, int sub, int rimSub)
    {
        const int sides = 16;
        s.Loft(new List<Vector3[]>
        {
            Ring(foot, radius * 0.72f, radius * 0.72f, sides),
            Ring(foot + Vector3.up * (height * 0.25f), radius * 0.95f, radius * 0.95f, sides),
            Ring(foot + Vector3.up * height, radius, radius, sides),
        }, (i, k) => sub, sub, -1);
        // Inside, facing inward.
        Vector3[,] p = new Vector3[sides + 1, 3];
        for (int i = 0; i <= sides; i++)
        {
            float a = (i % sides) * Mathf.PI * 2f / sides;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            p[i, 0] = foot + Vector3.up * (height * 0.96f) + d * (radius * 0.94f);
            p[i, 1] = foot + Vector3.up * (height * 0.2f) + d * (radius * 0.7f);
            p[i, 2] = foot + Vector3.up * (height * 0.14f);
        }
        s.Grid(p, Vector3.up, sub, null);
        s.Tube(Circle(foot + Vector3.up * height, Vector3.right, Vector3.forward, radius, radius, sides), k => 0.0035f, 4, rimSub, false);
    }

    // A kilim on a rod (the origin), hanging flat with a little sway and a fringe at the foot.
    private static void WallKilim(Transform root)
    {
        const float width = 1f, length = 1.45f;
        const int across = 20, down = 24;
        Vector3[,] p = new Vector3[across + 1, down + 1];
        Vector2[,] uv = new Vector2[across + 1, down + 1];
        for (int i = 0; i <= across; i++)
            for (int j = 0; j <= down; j++)
            {
                float u = i / (float)across, t = j / (float)down;
                float sag = Mathf.Sin(u * Mathf.PI * 3f) * 0.006f * (1f - t);
                float z = 0.022f + Mathf.Sin(u * 11f + t * 2f) * 0.004f * Mathf.Min(1f, t * 3f);
                p[i, j] = new Vector3((u - 0.5f) * width, -length * t - Mathf.Abs(sag), z);
                uv[i, j] = new Vector2(t, u);   // the warp runs down the wall
            }
        Shape s = new Shape();
        s.Grid(p, Vector3.forward, 0, (i, j) => uv[i, j]);
        s.Tube(new[] { new Vector3(-width * 0.55f, 0.008f, 0.022f), new Vector3(width * 0.55f, 0.008f, 0.022f) }, k => 0.012f, 8, 1, true);
        foreach (float x in new[] { -width * 0.52f, width * 0.52f })
            s.Box(new Vector3(x, 0.008f, 0.011f), new Vector3(0.018f, 0.018f, 0.022f), Quaternion.identity, 2);
        for (float x = -width * 0.5f + 0.008f; x < width * 0.5f; x += 0.022f)
        {
            float y = -length, sway = Range(-0.008f, 0.008f), drop = Range(0.055f, 0.085f);
            s.Face(Vector3.forward, 3, new Vector3(x - 0.003f, y, 0.022f), new Vector3(x + 0.003f, y, 0.022f),
                new Vector3(x + sway + 0.002f, y - drop, 0.02f), new Vector3(x + sway - 0.002f, y - drop, 0.02f));
        }
        Part(root, "", s, _wallKilim, _darkWood, _iron, _wool);
    }

    // The month's page on its nail (the origin).
    private static void Calendar(Transform root)
    {
        const float w = 0.11f, h = 0.312f;
        Quaternion lean = Quaternion.Euler(0f, 0f, 2.5f);
        Vector3[,] p = new Vector3[2, 2];
        p[0, 0] = lean * new Vector3(-w, -h, 0f) + Vector3.forward * 0.012f;
        p[1, 0] = lean * new Vector3(w, -h, 0f) + Vector3.forward * 0.012f;
        p[0, 1] = lean * new Vector3(-w, -0.012f, 0f) + Vector3.forward * 0.008f;
        p[1, 1] = lean * new Vector3(w, -0.012f, 0f) + Vector3.forward * 0.008f;
        Shape s = new Shape();
        s.Grid(p, Vector3.forward, 0, (i, j) => new Vector2(1 - i, j));   // the reader's right is -x
        s.Tube(new[] { new Vector3(-0.05f, -0.014f, 0.01f), new Vector3(0f, 0.006f, 0.012f), new Vector3(0.05f, -0.014f, 0.01f) }, k => 0.0018f, 4, 1, false);
        s.Box(new Vector3(0f, 0.006f, 0.008f), new Vector3(0.012f, 0.012f, 0.016f), Quaternion.identity, 2);
        Part(root, "", s, _calendar, _cord, _iron);
    }

    // A plank on two brackets with three books and his radio. Origin: the middle of the plank's back edge.
    private static void RadioShelf(Transform root)
    {
        Shape s = new Shape { Tile = 0.6f };
        s.Plank(new Vector3(0f, -0.011f, 0.095f), new Vector3(0.7f, 0.022f, 0.19f), 0);
        foreach (float x in new[] { -0.27f, 0.27f })
        {
            s.Plank(new Vector3(x, -0.087f, 0.012f), new Vector3(0.028f, 0.13f, 0.024f), 0);
            s.Tube(new[] { new Vector3(x, -0.14f, 0.02f), new Vector3(x, -0.026f, 0.15f) }, k => 0.011f, 6, 0, true);
        }
        Part(root, "", s, _darkWood);

        Shape books = new Shape();
        Book(books, new Vector3(-0.3f, 0f, 0.09f), 0.036f, 0.205f, 0.14f, 0f, 0);
        Book(books, new Vector3(-0.258f, 0f, 0.092f), 0.03f, 0.18f, 0.13f, 0f, 2);
        Book(books, new Vector3(-0.176f, 0f, 0.088f), 0.042f, 0.19f, 0.135f, 14f, 4);
        Part(root, "_Books", books, _bookRed, _paper, _bookGreen, _paper, _bookBlue);

        Shape radio = new Shape();
        const float cx = 0.14f, w = 0.3f, h = 0.175f, d = 0.095f, front = 0.09f + d * 0.5f;
        radio.Box(new Vector3(cx, h * 0.5f + 0.006f, 0.09f), new Vector3(w, h, d), Quaternion.identity, 0);
        radio.Box(new Vector3(cx - 0.055f, h * 0.5f + 0.006f, front + 0.002f), new Vector3(0.16f, h - 0.035f, 0.005f), Quaternion.identity, 1);
        radio.Box(new Vector3(cx + 0.082f, h * 0.68f, front + 0.002f), new Vector3(0.095f, 0.045f, 0.005f), Quaternion.identity, 2);
        radio.Box(new Vector3(cx + 0.07f, h * 0.68f, front + 0.005f), new Vector3(0.003f, 0.038f, 0.002f), Quaternion.identity, 3);
        foreach (float x in new[] { 0.058f, 0.108f })
            radio.Tube(new[] { new Vector3(cx + x, h * 0.3f, front), new Vector3(cx + x, h * 0.3f, front + 0.018f) }, k => 0.017f, 12, 3, true);
        foreach (float x in new[] { -0.12f, 0.12f })
            radio.Box(new Vector3(cx + x, 0.003f, 0.09f), new Vector3(0.025f, 0.008f, d * 0.8f), Quaternion.identity, 3);
        radio.Tube(new[] { new Vector3(cx + 0.12f, h, 0.06f), new Vector3(cx + 0.19f, h + 0.2f, 0.05f) }, k => 0.0028f, 5, 3, true);
        Part(root, "_Radio", radio, _radioCase, _radioCloth, _paper, _iron);
    }

    // A book standing on "foot", leaning toward -x; its covers are "sub", its pages the next submesh.
    private static void Book(Shape s, Vector3 foot, float thick, float tall, float deep, float lean, int sub)
    {
        s.Matrix = Matrix4x4.TRS(foot, Quaternion.Euler(0f, 0f, lean), Vector3.one);
        foreach (float side in new[] { -1f, 1f })
            s.Box(new Vector3(side * (thick * 0.5f - 0.003f), tall * 0.5f, 0f), new Vector3(0.006f, tall, deep), Quaternion.identity, sub);
        s.Box(new Vector3(0f, tall * 0.5f, deep * 0.5f - 0.004f), new Vector3(thick, tall, 0.008f), Quaternion.identity, sub);       // spine
        s.Box(new Vector3(0f, tall * 0.5f, -0.004f), new Vector3(thick - 0.011f, tall - 0.012f, deep - 0.012f), Quaternion.identity, sub == 4 ? 1 : sub + 1);
        s.Matrix = Matrix4x4.identity;
    }

    // His stick, the foot out on the floor and the crook against the wall (-z).
    private static void WalkingStick(Transform root)
    {
        Shape s = new Shape { Tile = 0.6f };
        s.Tube(new[]
        {
            new Vector3(0f, 0.02f, 0.17f), new Vector3(0.004f, 0.45f, 0.095f), new Vector3(0f, 0.84f, 0.028f), new Vector3(0.006f, 0.895f, 0.022f),
            new Vector3(0.04f, 0.925f, 0.022f), new Vector3(0.082f, 0.912f, 0.022f), new Vector3(0.096f, 0.868f, 0.022f),
        }, k => 0.015f, 9, 0, true);
        s.Tube(new[] { new Vector3(0f, 0f, 0.1735f), new Vector3(0f, 0.045f, 0.1655f) }, k => 0.018f, 9, 1, true);
        Part(root, "", s, _darkWood, _iron);
    }

    // ------------------------------------------------------------------ skirting and curtains (built in world metres)

    // Short thin cotton curtains, pushed open to the sides of a window. Local: x across, y up from the floor, +z into
    // the room. The middle of the glass, where things appear, stays clear.
    private static void CurtainPair(Transform root)
    {
        const float inner = 0.45f, outer = 0.76f, top = 2.68f, bottom = 1.19f;
        Shape s = new Shape();
        const int across = 18, down = 14;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3[,] p = new Vector3[across + 1, down + 1];
            for (int i = 0; i <= across; i++)
                for (int j = 0; j <= down; j++)
                {
                    float u = i / (float)across, t = j / (float)down;
                    float free = Mathf.Lerp(inner + 0.03f, inner, t) + Mathf.Sin(t * 5f + side) * 0.008f;
                    float x = Mathf.Lerp(free, outer, u);
                    float fold = Mathf.Sin(u * 31f + side * 1.3f + t * 1.4f) * Mathf.Lerp(0.012f, 0.028f, t) + Mathf.Sin(u * 13f - t * 3f) * 0.006f * t;
                    float y = Mathf.Lerp(top, bottom, t) + (j == down ? Mathf.Sin(u * 17f + side) * 0.012f : 0f);
                    p[i, j] = new Vector3(side * x, y, 0.14f + fold);
                }
            TwoSided(s, p, 0, 0.35f);
            for (int i = 0; i <= 5; i++)
                s.Tube(Circle(new Vector3(side * Mathf.Lerp(inner + 0.04f, outer - 0.015f, i / 5f), top + 0.012f, 0.14f), Vector3.forward, Vector3.up, 0.018f, 0.02f, 10),
                    k => 0.0028f, 4, 1, false);
        }
        s.Tube(new[] { new Vector3(-0.83f, top + 0.014f, 0.14f), new Vector3(0.83f, top + 0.014f, 0.14f) }, k => 0.0085f, 8, 1, true);
        foreach (float x in new[] { -0.8f, 0f, 0.8f })
            s.Box(new Vector3(x, top + 0.014f, 0.07f), new Vector3(0.012f, 0.012f, 0.14f), Quaternion.identity, 1);
        Part(root, "", s, _curtain, _iron);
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
        const int nx = 40, nz = 34;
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
                float around = Mathf.Atan2(v, u);
                float fold = (Mathf.Sin(around * 13f + phase) * 0.02f + Mathf.Sin(around * 7f - phase * 2f) * 0.01f) * low;
                float x = u * width * 0.5f * (1f - 0.14f * v * v * v * v) + u * fold;
                float z = v * depth * 0.5f * (1f - 0.14f * u * u * u * u) + v * fold;
                // Creases running across the stretched top, besides the general unevenness of the cloth.
                float crease = Mathf.Abs(Mathf.Sin(x * 17f + z * 9f + phase)) * 0.012f * Mathf.Clamp01(h[i, j] * 4f);
                p[i, j] = new Vector3(x, Mathf.Max(0.003f, h[i, j] + (Mathf.PerlinNoise(x * 14f + phase, z * 14f) - 0.5f) * 0.035f - crease), z);
            }
        Vector2[,] uv = Unrolled(p, 0.4f);
        Shape s = new Shape();
        s.Grid(p, Vector3.up, 0, (i, j) => uv[i, j]);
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
        public float Tile;   // when set, lofted skins are textured in metres, this many to the tile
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
            float down = 0f;
            for (int i = 0; i < rings.Count; i++)
            {
                Vector3 c = Vector3.zero;
                for (int s = 0; s < n; s++) c += rings[i][s];
                centre[i] = Matrix.MultiplyPoint3x4(c / n);
                if (i > 0) down += Vector3.Distance(centre[i], centre[i - 1]);
                float round = 0f;
                for (int s = 0; s <= n; s++)
                {
                    if (s > 0) round += Vector3.Distance(rings[i][s % n], rings[i][s - 1]);
                    Add(rings[i][s % n], Tile > 0f ? new Vector2(round, down) / Tile : new Vector2((float)s / n, i * 0.25f));
                }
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

        // A box along the axes whose texture runs along its longer side on every face, one tile to the metre.
        public void Plank(Vector3 centre, Vector3 size, int sub)
        {
            Vector3 half = size * 0.5f;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int a = (axis + 1) % 3, b = (axis + 2) % 3;
                    if (size[b] > size[a]) (a, b) = (b, a);
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[axis] = sign;
                    u[a] = half[a];
                    v[b] = half[b];
                    Vector3 mid = centre + n * half[axis];
                    Vector3[] corners = { mid - u - v, mid + u - v, mid + u + v, mid - u + v };
                    int first = _v.Count;
                    foreach (Vector3 c in corners) Add(c, new Vector2(c[a], c[b]));
                    bool flip = Facing(first, first + 1, first + 2, Matrix.MultiplyVector(n)) < 0f;
                    Triangle(sub, first, first + 1, first + 2, flip);
                    Triangle(sub, first, first + 2, first + 3, flip);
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
