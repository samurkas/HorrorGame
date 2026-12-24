using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Blood and mystery decor: procedural decal textures (our own work, no third-party licence) placed as quads on
/// walls and floors. The marks tell the story: claw gouges beside the front door, bare wet footprints leading to
/// it, a handprint in the corridor, a ritual circle in the grandfather's room, a child's drawing of "the tall
/// one", torn notebook pages. Claws, footprints and handprint are soft alpha-blended textures written by
/// Tools/gen_decals.py; the circle, drawing and pages are alpha-clipped and painted here.
/// Menu: Zemheri/Build/Gore and Mystery Decor (re-runnable).
/// </summary>
public static class GoreDecorBuilder
{
    private const string TexDir = "Assets/_Project/Textures/Decals/";
    private const string MatDir = "Assets/_Project/Materials/";
    private const string ClawsDiffFile = "Claws_diff.png";
    private const string ClawsNormalFile = "Claws_nor.png";
    private const string ClawsMirrorNormalFile = "Claws_nor_mirror.png";
    private const string FootprintFile = "Footprint_diff.png";
    private const string HandprintFile = "Handprint_diff.png";
    private const float ClawBumpScale = 1.4f;
    private const float ClawSmoothness = 0.05f;
    private const float FootSmoothness = 0.6f;      // melted snow still shines
    private const float HandSmoothness = 0.12f;
    private static readonly Color Blood = new Color(0.11f, 0.03f, 0.025f, 1f);
    private static readonly Color BloodLight = new Color(0.18f, 0.05f, 0.04f, 1f);

    [MenuItem("Zemheri/Build/Gore and Mystery Decor")]
    public static void BuildStandalone()
    {
        HouseScaler.Unflatten();
        Build();
        HouseScaler.Flatten(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    public static void Build()
    {
        if (!Directory.Exists(TexDir)) Directory.CreateDirectory(TexDir);
        foreach (GameObject g in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            if (g != null && g.name == "Decals" && g.transform.parent == null) Object.DestroyImmediate(g);
        Transform root = new GameObject("Decals").transform;

        Material ritual = Decal("Decal_Ritual", Paint(512, 512, PaintRitual), 0.1f);
        Material kid = Decal("Decal_ChildDrawing", Paint(320, 224, PaintChild), 0.05f);
        Material page = Decal("Decal_TornPage", Paint(128, 176, PaintPage), 0.05f);

        Vector3 up = Vector3.up;
        PlaceDamage(root);
        // Grandfather's room: faint dark ash/charcoal protective circle + scattered aged pages
        Place(root, "Ritual_Grandfather", ritual, new Vector3(10.25f, 0.013f, 8.35f), up, 1.85f, 1.85f, 15f);
        Place(root, "Pages_Grandfather1", page, new Vector3(9.75f, 0.014f, 7.85f), up, 0.24f, 0.34f, 25f);
        Place(root, "Pages_Grandfather2", page, new Vector3(10.05f, 0.015f, 7.65f), up, 0.24f, 0.34f, -50f);
        // Bedroom: a child's drawing pinned on the west wall + a scattered page. 0.30 x 0.21 m once the house is
        // scaled up, a hand's width past the bed rail, hung crooked.
        Place(root, "Child_Bedroom", kid, new Vector3(0.108f, 1.36f, 9.12f), new Vector3(1, 0, 0), 0.30f / HouseScaler.Factor, 0.21f / HouseScaler.Factor, 6f);
        Place(root, "Pages_Bedroom", page, new Vector3(3.6f, 0.014f, 8.5f), up, 0.24f, 0.34f, 70f);
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Grounded horror & mystery decor built.");
    }

    // Claws, footprints and handprint, from the textures of Tools/gen_decals.py.
    private static void PlaceDamage(Transform root)
    {
        foreach (string file in new[] { ClawsDiffFile, ClawsNormalFile, ClawsMirrorNormalFile, FootprintFile, HandprintFile })
        {
            if (File.Exists(TexDir + file)) continue;
            Debug.LogError("[Zemheri] Missing " + TexDir + file + ", run: python Tools/gen_decals.py");
            return;
        }

        Texture2D clawsTex = Import(ClawsDiffFile, false);
        Material claws = SoftDecal("Decal_Claws", clawsTex, ClawSmoothness);
        Bump(claws, Import(ClawsNormalFile, true));
        // The second mark is the same wound seen mirrored, so the two sides of the door do not match.
        Material claws2 = SoftDecal("Decal_Claws2", clawsTex, ClawSmoothness);
        Bump(claws2, Import(ClawsMirrorNormalFile, true));
        Mirror(claws2);

        Texture2D footTex = Import(FootprintFile, false);
        Material footLeft = SoftDecal("Decal_Footprint", footTex, FootSmoothness);   // also used by the yard trails
        Material footRight = SoftDecal("Decal_Footprint_R", footTex, FootSmoothness);
        Mirror(footRight);

        Material hand = SoftDecal("Decal_Handprint", Import(HandprintFile, false), HandSmoothness);

        // Claw gouges beside the front door
        Place(root, "Claws_FrontDoor", claws, new Vector3(2.15f, 1.3f, 0.115f), new Vector3(0, 0, 1), 0.52f, 0.82f, 4f);
        Place(root, "Claws_FrontDoor2", claws2, new Vector3(3.85f, 1.25f, 0.115f), new Vector3(0, 0, 1), 0.48f, 0.76f, -6f);
        // Corridor side of the wall beside the pantry door
        Place(root, "Hand_BarnDoorWall", hand, new Vector3(6.05f, 1.25f, 6.885f), new Vector3(0, 0, -1), 0.20f, 0.20f, 12f);
        // Outside the front door: bare wet footprints leading to the threshold
        for (int i = 0; i < 8; i++)
        {
            bool left = i % 2 == 0;
            float side = left ? -0.18f : 0.18f;
            Place(root, "Foot_" + i, left ? footLeft : footRight, new Vector3(3f + side, 0.03f, -0.9f - i * 0.75f), Vector3.up, 0.24f, 0.48f, left ? 6f : -8f);
        }
    }

    // ---------- placement ----------

    private static void Place(Transform parent, string name, Material mat, Vector3 pos, Vector3 normal, float w, float h, float roll)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        q.transform.SetParent(parent, false);
        q.transform.position = pos;
        Vector3 refUp = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
        q.transform.rotation = Quaternion.LookRotation(-normal, refUp) * Quaternion.Euler(0f, 0f, roll);
        q.transform.localScale = new Vector3(w, h, 1f);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        MeshRenderer r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        q.isStatic = true;
    }

    private static Material Decal(string name, Texture2D tex, float smooth)
    {
        string path = MatDir + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.4f);
        m.SetFloat("_Cull", 2f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = 2450;
        m.SetOverrideTag("RenderType", "TransparentCutout");
        EditorUtility.SetDirty(m);
        return m;
    }

    // Alpha blended: the cutout of Decal() would turn soft edges, thin films and faint dirt into hard outlines.
    private static Material SoftDecal(string name, Texture2D tex, float smooth)
    {
        Material m = Decal(name, tex, smooth);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_AlphaToMask", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_BlendModePreserveSpecular", 0f);      // otherwise the clear part of the quad still shines
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void Bump(Material m, Texture2D normal)
    {
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", ClawBumpScale);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }

    // Left to right through the UVs (URP Lit uses the _BaseMap tiling for the normal map too). A negative quad
    // scale would turn the lighting inside out.
    private static void Mirror(Material m)
    {
        m.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
        m.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
        EditorUtility.SetDirty(m);
    }

    private static Texture2D Import(string file, bool normalMap)
    {
        string path = TexDir + file;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!normalMap)
        {
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
        }
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------- texture painting ----------

    private delegate void Painter(Canvas c);

    private static Texture2D Paint(int w, int h, Painter p)
    {
        Canvas c = new Canvas(w, h);
        p(c);
        string name = p.Method.Name.Replace("Paint", "");
        string path = TexDir + "Decal_" + name + ".png";
        File.WriteAllBytes(path, c.ToTexture().EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.mipmapEnabled = true;
        ti.sRGBTexture = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private class Canvas
    {
        public readonly int W, H;
        private readonly Color[] _px;
        private readonly System.Random _rng;
        private readonly float _seed;

        public Canvas(int w, int h)
        {
            W = w; H = h;
            _px = new Color[w * h];
            _rng = new System.Random(w * 31 + h);
            _seed = (float)_rng.NextDouble() * 100f;
        }

        public float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        public float N(float x, float y, float scale) => Mathf.PerlinNoise(x * scale + _seed, y * scale + _seed * 0.7f);

        public Texture2D ToTexture()
        {
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true);
            t.SetPixels(_px);
            t.Apply();
            return t;
        }

        public void Blend(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || c.a <= 0f) return;
            Color d = _px[y * W + x];
            float a = c.a + d.a * (1f - c.a);
            Color o = a <= 0f ? Color.clear : (c * c.a + d * d.a * (1f - c.a)) / a;
            o.a = a;
            _px[y * W + x] = o;
        }

        // Disc with a wobbly edge (edgeNoise 0 = clean circle).
        public void Disc(float cx, float cy, float r, Color col, float edgeNoise = 0.3f)
        {
            int x0 = Mathf.Max(0, (int)(cx - r * 1.5f)), x1 = Mathf.Min(W - 1, (int)(cx + r * 1.5f));
            int y0 = Mathf.Max(0, (int)(cy - r * 1.5f)), y1 = Mathf.Min(H - 1, (int)(cy + r * 1.5f));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float re = r * (1f + edgeNoise * (N(x, y, 0.045f) - 0.5f) * 2f);
                    if (d > re) continue;
                    // darker, wetter core; lighter rim
                    float k = Mathf.Clamp01(d / Mathf.Max(1f, re));
                    Color cc = Color.Lerp(col, Color.Lerp(col, BloodLight, 0.5f), k * k * N(x, y, 0.12f));
                    cc.a = col.a;
                    Blend(x, y, cc);
                }
        }

        public void Line(float x0, float y0, float x1, float y1, float r, Color col, float edgeNoise = 0.15f)
        {
            float len = Mathf.Max(1f, Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)));
            int steps = Mathf.CeilToInt(len / Mathf.Max(1f, r * 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Disc(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), r, col, edgeNoise);
            }
        }

        // A wax crayon drags: it skips the hollows of the paper and never goes quite straight.
        public void Crayon(float x0, float y0, float x1, float y1, float r, Color col)
        {
            float len = Mathf.Max(1f, Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)));
            Vector2 side = new Vector2(y0 - y1, x1 - x0) / len;
            int steps = Mathf.CeilToInt(len / Mathf.Max(1f, r * 0.8f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, wobble = (N(x0 + i * 7f, y0, 0.11f) - 0.5f) * r * 1.6f;
                float cx = Mathf.Lerp(x0, x1, t) + side.x * wobble, cy = Mathf.Lerp(y0, y1, t) + side.y * wobble;
                for (int y = Mathf.FloorToInt(cy - r); y <= cy + r; y++)
                    for (int x = Mathf.FloorToInt(cx - r); x <= cx + r; x++)
                    {
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                        float grain = N(x, y, 0.55f);
                        if (grain < 0.36f) continue;
                        Color c = col;
                        c.a = Mathf.Clamp01((grain - 0.36f) * 3f) * 0.6f;
                        Blend(x, y, c);
                    }
            }
        }

        // Forty years on a wall: foxed spots, browned edges and the crease where it was once folded.
        public void Age()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = _px[y * W + x];
                    if (c.a <= 0f) continue;
                    float edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(W - 1 - x, H - 1 - y));
                    float browned = (1f - Mathf.Clamp01(edge / 42f)) * 0.75f;
                    float damp = Mathf.Clamp01((N(x, y, 0.016f) - 0.45f) * 2.4f) * 0.55f;
                    float spot = N(x + 91f, y + 17f, 0.14f) > 0.73f ? 0.4f : 0f;
                    c = Color.Lerp(c, new Color(0.30f, 0.18f, 0.08f), Mathf.Clamp01(browned * (0.6f + 0.8f * N(x, y, 0.05f)) + damp * 0.6f + spot));
                    float fold = x - W * 0.52f + (N(y, 3f, 0.05f) - 0.5f) * 4f;
                    if (Mathf.Abs(fold) < 2.2f) c *= fold < 0f ? 0.8f : 1.1f;
                    c.a = 1f;
                    _px[y * W + x] = c;
                }
        }

        public void FillPaper(Color paper, float edgeMin, float edgeVar)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(W - 1 - x, H - 1 - y));
                    if (e < edgeMin + N(x, y, 0.09f) * edgeVar) continue;
                    float g = 0.92f + 0.08f * N(x, y, 0.35f);
                    _px[y * W + x] = new Color(paper.r * g, paper.g * g, paper.b * g, 1f);
                }
        }
    }

    private static Color B(float a = 1f) { Color c = Blood; c.a = a; return c; }

    private static void PaintRitual(Canvas c)
    {
        // A ring of stove ash with forty strokes, one for each winter, left open toward the door. The comb in the
        // middle is the one thing that holds a karakoncolos up in the old tellings: it stops to count the teeth.
        Color ash = new Color(0.14f, 0.13f, 0.12f, 1f);
        const float gap = 16f;
        for (int a = 0; a < 720; a++)
        {
            float degrees = a * 0.5f;
            if (Mathf.Abs(Mathf.DeltaAngle(degrees, 90f)) < gap) continue;
            float t = degrees * Mathf.Deg2Rad, wander = 5f * Mathf.Sin(t * 3f + 0.6f) + c.R(-1.5f, 1.5f);
            c.Disc(256 + Mathf.Cos(t) * (212 + wander), 256 + Mathf.Sin(t) * (212 + wander), c.R(3f, 7f), ash, 0.24f);
        }
        for (int i = 0; i < 40; i++)
        {
            float t = (90f + gap + 4f + i * (360f - 2f * gap - 8f) / 39f + c.R(-1.2f, 1.2f)) * Mathf.Deg2Rad;
            float from = 176f + c.R(-5f, 5f), to = 198f + c.R(-4f, 4f);
            c.Line(256 + Mathf.Cos(t) * from, 256 + Mathf.Sin(t) * from, 256 + Mathf.Cos(t) * to, 256 + Mathf.Sin(t) * to, c.R(1.6f, 2.8f), ash, 0.3f);
        }
        c.Line(196, 288, 316, 284, 5f, ash, 0.3f);
        for (int i = 0; i < 9; i++)
            c.Line(200 + i * 14, 286, 201 + i * 14 + c.R(-2f, 2f), 224 + c.R(-7f, 7f), 2.4f, ash, 0.28f);
        for (int i = 0; i < 160; i++)
        {
            float t = c.R(0f, Mathf.PI * 2f), r = c.R(60f, 246f);
            c.Disc(256 + Mathf.Cos(t) * r, 256 + Mathf.Sin(t) * r, c.R(0.8f, 2.2f), ash, 0.16f);
        }
    }

    private static void PaintChild(Canvas c)
    {
        c.FillPaper(new Color(0.69f, 0.60f, 0.43f), 4f, 9f);
        c.Age();
        Color blue = new Color(0.17f, 0.23f, 0.37f), rust = new Color(0.45f, 0.14f, 0.06f), dark = new Color(0.09f, 0.08f, 0.08f);
        const float r = 3.2f;
        c.Crayon(18, 40, 300, 46, r, rust);                                                    // ground
        c.Crayon(40, 44, 42, 101, r, blue); c.Crayon(36, 99, 103, 101, r, blue);                // house
        c.Crayon(100, 102, 98, 43, r, blue); c.Crayon(33, 99, 71, 137, r, blue); c.Crayon(68, 137, 108, 98, r, blue);
        c.Crayon(62, 44, 62, 71, r, rust); c.Crayon(60, 70, 81, 71, r, rust); c.Crayon(80, 72, 80, 44, r, rust);
        // The tall one at the door: a stick figure that is far too tall, its arms reaching the ground. Pressed hard.
        for (int pass = 0; pass < 2; pass++)
        {
            c.Crayon(190, 148, 189, 200, 4f, dark);
            c.Crayon(189, 192, 150, 47, r, dark); c.Crayon(191, 192, 233, 47, r, dark);
            c.Crayon(190, 150, 175, 45, r, dark); c.Crayon(190, 150, 207, 45, r, dark);
        }
        for (int i = 0; i < 34; i++) c.Crayon(190 + c.R(-9, 9), 199 + c.R(-8, 7), 190 + c.R(-9, 9), 199 + c.R(-8, 7), 2.2f, dark);
        c.Disc(186, 200, 2.2f, rust, 0.1f); c.Disc(195, 201, 2.2f, rust, 0.1f);
        // The small one inside the house, and a sun scribbled out.
        c.Disc(88, 62, 4f, blue, 0.2f); c.Crayon(88, 58, 88, 46, 2f, blue);
        for (int i = 0; i < 40; i++) c.Crayon(258 + c.R(-13, 13), 180 + c.R(-13, 13), 258 + c.R(-13, 13), 180 + c.R(-13, 13), 1.8f, dark);
        // The drawing pin that holds it, and its shadow.
        c.Disc(163, 207, 6f, new Color(0.05f, 0.04f, 0.03f, 0.5f), 0f);
        c.Disc(161, 210, 5.5f, new Color(0.26f, 0.23f, 0.20f, 1f), 0f);
        c.Disc(159.5f, 212, 1.8f, new Color(0.62f, 0.58f, 0.50f, 1f), 0f);
    }

    private static void PaintPage(Canvas c)
    {
        c.FillPaper(new Color(0.8f, 0.74f, 0.58f), 2f, 12f);
        Color ink = new Color(0.12f, 0.09f, 0.06f, 1f);
        for (int row = 0; row < 12; row++)
        {
            float y = 150 - row * 11.5f, x = 14;
            while (x < 108)
            {
                float w = c.R(6, 22);
                c.Line(x, y + c.R(-1, 1), Mathf.Min(106, x + w), y + c.R(-1, 1), 1.0f, ink, 0.2f);
                x += w + c.R(4, 8);
            }
        }
        c.Disc(c.R(30, 100), c.R(30, 120), c.R(12, 20), new Color(0.35f, 0.22f, 0.1f, 0.35f), 0.4f);
        c.Disc(c.R(30, 100), c.R(20, 90), c.R(5, 9), B(0.9f), 0.4f);
    }
}
