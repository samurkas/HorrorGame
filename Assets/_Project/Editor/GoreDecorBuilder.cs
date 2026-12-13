using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Blood and mystery decor: procedurally painted decal textures (our own work, no third-party licence) placed
/// as alpha-clipped quads on walls and floors. The marks tell the story: something was dragged in from the
/// door, a ritual circle in the grandfather's room, claw gouges, a child's drawing of "the tall one",
/// torn notebook pages. Menu: Zemheri/Build/Gore and Mystery Decor (re-runnable).
/// </summary>
public static class GoreDecorBuilder
{
    private const string TexDir = "Assets/_Project/Textures/Decals/";
    private const string MatDir = "Assets/_Project/Materials/";
    private static readonly Color Blood = new Color(0.24f, 0.006f, 0.008f, 1f);
    private static readonly Color BloodLight = new Color(0.36f, 0.015f, 0.012f, 1f);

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

        Material pool = Decal("Decal_BloodPool", Paint(512, 512, PaintPool), 0.6f);
        Material splat = Decal("Decal_BloodSplat", Paint(512, 512, PaintSplat), 0.6f);
        Material drag = Decal("Decal_BloodDrag", Paint(256, 768, PaintDrag), 0.55f);
        Material hand = Decal("Decal_Handprint", Paint(256, 256, PaintHand), 0.5f);
        Material foot = Decal("Decal_Footprint", Paint(128, 256, PaintFoot), 0.5f);
        Material claws = Decal("Decal_Claws", Paint(256, 384, PaintClaws), 0.1f);
        Material ritual = Decal("Decal_Ritual", Paint(512, 512, PaintRitual), 0.2f);
        Material kid = Decal("Decal_ChildDrawing", Paint(320, 224, PaintChild), 0.05f);
        Material page = Decal("Decal_TornPage", Paint(128, 176, PaintPage), 0.05f);

        Vector3 up = Vector3.up;
        // Living room: something was dragged in from the front door (right where the player wakes up)
        Place(root, "Drag_FrontDoor", drag, new Vector3(3.15f, 0.012f, 1.7f), up, 1.0f, 3.2f, 8f);
        Place(root, "Claws_FrontDoor", claws, new Vector3(2.0f, 1.3f, 0.115f), new Vector3(0, 0, 1), 0.6f, 0.95f, 4f);
        Place(root, "Claws_FrontDoor2", claws, new Vector3(4.0f, 1.25f, 0.115f), new Vector3(0, 0, 1), 0.5f, 0.85f, -6f);
        // Kitchen
        Place(root, "Pool_Kitchen", pool, new Vector3(7.7f, 0.012f, 3.4f), up, 1.7f, 1.7f, 35f);
        Place(root, "Splat_KitchenWall", splat, new Vector3(11.885f, 1.3f, 2.2f), new Vector3(-1, 0, 0), 1.5f, 1.5f, 0f);
        // Corridor: bloody hands along the walls, as if someone felt their way in the dark
        Place(root, "Hand_Corridor1", hand, new Vector3(4.4f, 1.25f, 5.115f), new Vector3(0, 0, 1), 0.7f, 0.7f, 12f);
        Place(root, "Hand_Corridor2", hand, new Vector3(5.0f, 0.95f, 5.115f), new Vector3(0, 0, 1), 0.6f, 0.6f, -25f);
        Place(root, "Hand_Corridor3", hand, new Vector3(4.3f, 1.15f, 6.885f), new Vector3(0, 0, -1), 0.7f, 0.7f, 190f);
        Place(root, "Splat_Corridor", splat, new Vector3(8.2f, 1.5f, 6.885f), new Vector3(0, 0, -1), 1.1f, 1.1f, 40f);
        // Pantry
        Place(root, "Pool_Pantry", pool, new Vector3(7.0f, 0.012f, 9.3f), up, 1.5f, 1.5f, 80f);
        Place(root, "Splat_PantryWall", splat, new Vector3(5.115f, 1.3f, 9.0f), new Vector3(1, 0, 0), 1.4f, 1.4f, 10f);
        // Grandfather's room: the ritual circle and a smeared wall
        Place(root, "Ritual_Grandfather", ritual, new Vector3(10.3f, 0.013f, 8.1f), up, 2.2f, 2.2f, 15f);
        Place(root, "Splat_GrandfatherWall", splat, new Vector3(11.885f, 1.4f, 9.6f), new Vector3(-1, 0, 0), 1.5f, 1.5f, 120f);
        Place(root, "Pages_Grandfather1", page, new Vector3(9.6f, 0.014f, 7.8f), up, 0.26f, 0.36f, 25f);
        Place(root, "Pages_Grandfather2", page, new Vector3(9.9f, 0.015f, 7.65f), up, 0.26f, 0.36f, -50f);
        // Bedroom: a child's drawing of the tall one, blood by the door
        Place(root, "Child_Bedroom", kid, new Vector3(0.115f, 1.3f, 9.0f), new Vector3(1, 0, 0), 0.95f, 0.66f, 2f);
        Place(root, "Pool_Bedroom", pool, new Vector3(1.9f, 0.012f, 8.2f), up, 1.1f, 1.1f, 200f);
        Place(root, "Pages_Bedroom", page, new Vector3(3.8f, 0.014f, 8.4f), up, 0.26f, 0.36f, 70f);
        // Outside the front door: blood footprints leading in (the creature came to the door on bare feet)
        for (int i = 0; i < 8; i++)
        {
            float side = (i % 2 == 0) ? -0.18f : 0.18f;
            Place(root, "Foot_" + i, foot, new Vector3(3f + side, 0.03f, -0.9f - i * 0.75f), up, 0.28f, 0.55f, (i % 2 == 0 ? 6f : -8f));
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Zemheri] Gore and mystery decor built.");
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

    private static void PaintPool(Canvas c)
    {
        c.Disc(256, 256, 120, B(), 0.45f);
        for (int i = 0; i < 6; i++) { float a = c.R(0, 6.28f), d = c.R(80, 150); c.Disc(256 + Mathf.Cos(a) * d, 256 + Mathf.Sin(a) * d, c.R(25, 55), B(), 0.5f); }
        for (int i = 0; i < 28; i++) { float a = c.R(0, 6.28f), d = c.R(130, 235); c.Disc(256 + Mathf.Cos(a) * d, 256 + Mathf.Sin(a) * d, c.R(2.5f, 9f), B(), 0.2f); }
    }

    private static void PaintSplat(Canvas c)
    {
        c.Disc(256, 256, 38, B(), 0.4f);
        for (int i = 0; i < 22; i++)
        {
            float a = c.R(0, 6.28f), len = c.R(70, 215);
            float ex = 256 + Mathf.Cos(a) * len, ey = 256 + Mathf.Sin(a) * len;
            c.Line(256, 256, ex, ey, c.R(4, 9), B(), 0.25f);
            c.Disc(ex + Mathf.Cos(a) * 10, ey + Mathf.Sin(a) * 10, c.R(4, 10), B(), 0.3f);
        }
        for (int i = 0; i < 40; i++) { float a = c.R(0, 6.28f), d = c.R(60, 240); c.Disc(256 + Mathf.Cos(a) * d, 256 + Mathf.Sin(a) * d, c.R(1.5f, 6f), B(), 0.2f); }
    }

    private static void PaintDrag(Canvas c)
    {
        // Long smear from the top (the door) to the bottom, wavy, with finger streaks along the sides.
        for (int y = 10; y < c.H - 90; y += 6)
        {
            float x = 128 + Mathf.Sin(y * 0.012f) * 30f;
            c.Disc(x, y, 34 + c.N(y, 0, 0.05f) * 14f, B(0.92f), 0.35f);
        }
        for (int s = -2; s <= 2; s++)
        {
            if (s == 0) continue;
            float off = s * 30f, len = c.R(300, 620);
            c.Line(128 + off + Mathf.Sin(10 * 0.012f) * 30f, 10, 128 + off + Mathf.Sin(len * 0.012f) * 30f, len, c.R(3, 6), B(0.9f), 0.35f);
        }
        c.Disc(128 + Mathf.Sin((c.H - 110) * 0.012f) * 30f, c.H - 110, 70, B(), 0.45f);
        for (int i = 0; i < 18; i++) c.Disc(c.R(30, 226), c.R(30, c.H - 40), c.R(2, 6), B(), 0.2f);
    }

    private static void PaintHand(Canvas c)
    {
        Color col = B();
        c.Disc(128, 96, 40, col, 0.12f);                                   // palm
        float[] ang = { 160f, 125f, 95f, 65f, 32f };                      // fingers fan up
        float[] len = { 52f, 78f, 88f, 80f, 58f };
        for (int i = 0; i < 5; i++)
        {
            float a = ang[i] * Mathf.Deg2Rad;
            Vector2 s = new Vector2(128 + Mathf.Cos(a) * 20, 96 + Mathf.Sin(a) * 22);
            Vector2 e = new Vector2(128 + Mathf.Cos(a) * (20 + len[i]), 96 + Mathf.Sin(a) * (22 + len[i]));
            c.Line(s.x, s.y, e.x, e.y, 8, col, 0.22f);
        }
        c.Line(98, 70, 70, 48, 11, col, 0.1f);                              // thumb
        for (int i = 0; i < 6; i++) { float x = c.R(100, 156); c.Line(x, 60, x + c.R(-4, 4), c.R(-30, 20), c.R(2, 4.5f), col, 0.2f); }   // drips run down (toward y = 0)
    }

    private static void PaintFoot(Canvas c)
    {
        Color col = B(0.95f);
        c.Disc(64, 70, 24, col, 0.18f);              // heel
        c.Line(64, 100, 66, 150, 27, col, 0.12f);    // ball and arch outer side
        c.Disc(48, 200, 11, col, 0.1f);              // toes
        c.Disc(66, 212, 10, col, 0.1f);
        c.Disc(82, 206, 9, col, 0.1f);
        c.Disc(94, 194, 8, col, 0.1f);
        c.Disc(100, 180, 7, col, 0.1f);
    }

    private static void PaintClaws(Canvas c)
    {
        // Four deep gouges, pale splintered wood in the middle, dark edges.
        for (int i = 0; i < 4; i++)
        {
            float x0 = 55 + i * 45 + c.R(-6, 6);
            float bend = c.R(-30, 30);
            for (int y = 20; y < c.H - 20; y += 2)
            {
                float t = y / (float)c.H;
                float x = x0 + Mathf.Sin(t * 3.1f) * bend + (t - 0.5f) * 18f;
                float w = 3.5f + Mathf.Sin(t * 3.14f) * 2.5f;
                c.Disc(x + 4, y, w + 1.8f, new Color(0.08f, 0.05f, 0.03f, 1f), 0.1f);
                c.Disc(x, y, w, new Color(0.72f, 0.58f, 0.4f, 1f), 0.25f);
            }
        }
        for (int i = 0; i < 14; i++) c.Disc(c.R(20, 236), c.R(30, 350), c.R(1.5f, 3.5f), new Color(0.7f, 0.56f, 0.38f, 1f), 0.2f);
    }

    private static void PaintRitual(Canvas c)
    {
        Color col = new Color(0.4f, 0.025f, 0.02f, 1f);
        // chalk/blood look: strokes get broken up by noise below
        for (int a = 0; a < 720; a++)
        {
            float t = a * Mathf.PI / 360f;
            c.Disc(256 + Mathf.Cos(t) * 220, 256 + Mathf.Sin(t) * 220, 5.5f, col, 0.25f);
            if (a % 2 == 0) c.Disc(256 + Mathf.Cos(t) * 198, 256 + Mathf.Sin(t) * 198, 2.6f, col, 0.25f);
        }
        Vector2[] v = new Vector2[5];
        for (int i = 0; i < 5; i++) { float t = (90f + i * 72f) * Mathf.Deg2Rad; v[i] = new Vector2(256 + Mathf.Cos(t) * 195, 256 + Mathf.Sin(t) * 195); }
        for (int i = 0; i < 5; i++) { Vector2 a = v[i], b = v[(i + 2) % 5]; c.Line(a.x, a.y, b.x, b.y, 4f, col, 0.25f); }
        for (int i = 0; i < 24; i++)
        {
            float t = i * 15f * Mathf.Deg2Rad, l = c.R(14, 34);
            c.Line(256 + Mathf.Cos(t) * 232, 256 + Mathf.Sin(t) * 232, 256 + Mathf.Cos(t) * (232 + l), 256 + Mathf.Sin(t) * (232 + l), 3.5f, col, 0.2f);
        }
        c.Disc(256, 256, 22, col, 0.3f);
        c.Disc(256, 256, 10, new Color(0.02f, 0.01f, 0.01f, 1f), 0.2f);
        for (int i = 0; i < 12; i++) { float t = c.R(0, 6.28f), d = c.R(215, 245); c.Disc(256 + Mathf.Cos(t) * d, 256 + Mathf.Sin(t) * d, c.R(2f, 5f), col, 0.3f); }
    }

    private static void PaintChild(Canvas c)
    {
        c.FillPaper(new Color(0.84f, 0.8f, 0.66f), 4f, 10f);
        Color blue = new Color(0.2f, 0.3f, 0.7f, 1f), green = new Color(0.25f, 0.55f, 0.2f, 1f), dark = new Color(0.07f, 0.06f, 0.06f, 1f), red = new Color(0.65f, 0.05f, 0.05f, 1f);
        float r = 2.2f;
        c.Line(20, 40, 300, 44, r, green, 0.3f);                                              // ground
        c.Line(40, 44, 40, 100, r, blue, 0.3f); c.Line(40, 100, 100, 100, r, blue, 0.3f);      // house
        c.Line(100, 100, 100, 44, r, blue, 0.3f); c.Line(35, 100, 70, 135, r, blue, 0.3f); c.Line(70, 135, 106, 100, r, blue, 0.3f);
        c.Line(62, 44, 62, 70, r, blue, 0.3f); c.Line(62, 70, 80, 70, r, blue, 0.3f); c.Line(80, 70, 80, 44, r, blue, 0.3f);
        // the tall one at the door: a stick figure that is far too tall, arms reaching the ground
        c.Line(190, 150, 190, 205, 3f, dark, 0.3f);
        c.Disc(190, 212, 9, dark, 0.3f);
        c.Line(190, 195, 150, 48, 2.6f, dark, 0.3f); c.Line(190, 195, 232, 48, 2.6f, dark, 0.3f);
        c.Line(190, 150, 176, 46, 2.6f, dark, 0.3f); c.Line(190, 150, 206, 46, 2.6f, dark, 0.3f);
        c.Disc(186, 214, 2.4f, red, 0.1f); c.Disc(194, 214, 2.4f, red, 0.1f);
        // small figure (the child) inside the house window, and scribbled-out sun
        c.Disc(88, 62, 4f, blue, 0.2f); c.Line(88, 58, 88, 48, 1.6f, blue, 0.2f);
        for (int i = 0; i < 40; i++) c.Line(250 + c.R(-12, 12), 190 + c.R(-12, 12), 250 + c.R(-12, 12), 190 + c.R(-12, 12), 1.6f, dark, 0.2f);
        c.Disc(50, 20, 3.5f, B(0.9f), 0.3f);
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
