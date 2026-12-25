using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The small things the story hangs on: the iron wool combs, the red mitten, firewood, the pantry jars, the cauldron and
/// the open journal on its table. Textures: Tools/gen_keepsakes.py. The front of each piece is toward -Z.
/// </summary>
public static partial class FurnitureBuilder
{
    private const string KeepsakeDir = "Assets/_Project/Textures/Keepsakes/";

    private static Surface Picture(string name, string art, float smoothness)
    {
        Material m = HouseBlockoutBuilder.Mat(name, new Color(0.86f, 0.83f, 0.79f), smoothness);
        m.SetTexture("_BaseMap", HouseBlockoutBuilder.ImportTexture(KeepsakeDir + art + ".png", false));
        UnityEditor.EditorUtility.SetDirty(m);
        return new Surface(m);
    }

    private static Surface Knit(string name, Color dye) => new Surface(SetDressingBuilder.Cloth(name, dye, 0.03f,
        HouseBlockoutBuilder.ImportTexture(KeepsakeDir + "Knit.png", false), HouseBlockoutBuilder.ImportTexture(KeepsakeDir + "Knit_N.png", true), 1.1f, 19f));

    // ------------------------------------------------------------------ the combs

    // A bar beaten out by hand with its ends curled back, and two rows of long teeth: straight, bent, a few broken off.
    private static void WoolComb(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float low = -hh + 0.0055f, high = low + 0.0125f, middle = (low + high) * 0.5f;
        float back = hd - 0.012f, root = back - 0.004f, tip = -hd + 0.004f, bar = hw - 0.022f;

        const int along = 14;
        var spine = new List<Vector3[]>();
        for (int i = 0; i <= along; i++)
        {
            float x = Mathf.Lerp(-bar, bar, i / (float)along), end = Mathf.Abs(x) / bar;
            float up = Mathf.Lerp(0.0125f, 0.0085f, end * end) + j.Random(-0.0008f, 0.0008f);
            float deep = Mathf.Lerp(0.0085f, 0.0065f, end * end) + j.Random(-0.0007f, 0.0007f);
            var ring = new Vector3[12];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / ring.Length, c = Mathf.Cos(a), d = Mathf.Sin(a);
                ring[k] = V(x, middle + Mathf.Sign(d) * Mathf.Pow(Mathf.Abs(d), 0.45f) * up, back + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.45f) * deep);
            }
            spine.Add(ring);
        }
        j.Skin(j.P.Plate, spine, true, true);

        foreach (float side in new[] { -1f, 1f })
        {
            const int turns = 16;
            var path = new Vector3[turns + 1];
            var thick = new float[turns + 1];
            for (int i = 0; i <= turns; i++)
            {
                float t = i / (float)turns, a = t * 5.6f, r = Mathf.Lerp(0.0105f, 0.0030f, t);
                path[i] = V(side * (bar - 0.003f + Mathf.Sin(a) * r), middle, back - 0.0105f + Mathf.Cos(a) * r);
                thick[i] = Mathf.Lerp(0.0062f, 0.0024f, t);
            }
            j.Spike(j.P.Plate, 7, thick, path);
        }

        const int teeth = 21;
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < teeth - row; i++)
            {
                float x = Mathf.Lerp(-bar + 0.016f, bar - 0.016f, (i + row * 0.5f) / (teeth - 1)) + j.Random(-0.0007f, 0.0007f);
                float y = row == 0 ? low : high, fate = j.Random(0f, 1f);
                float end = tip + j.Random(0f, 0.004f), lean = j.Random(-0.0012f, 0.0012f);
                if (fate < 0.05f) end = Mathf.Lerp(root, tip, j.Random(0.35f, 0.7f));   // broken
                else if (fate < 0.15f) lean = j.Random(-0.010f, 0.010f);                 // bent
                bool broken = fate < 0.05f;
                float drop = row == 0 ? 0f : j.Random(0.001f, 0.004f);
                j.Spike(j.P.Steel, 6, new[] { 0.0024f, 0.0021f, 0.0015f, broken ? 0.0015f : 0.0004f },
                    V(x, y, root), V(x + lean * 0.12f, y, Mathf.Lerp(root, end, 0.35f)),
                    V(x + lean * 0.5f, y - drop * 0.4f, Mathf.Lerp(root, end, 0.72f)), V(x + lean, y - drop, end));
            }
    }

    // ------------------------------------------------------------------ the mitten

    // z, half width, half height, rib depth
    private static readonly Vector4[] MittenShape =
    {
        new Vector4(0.1055f, 0.0365f, 0.0125f, 0.02f), new Vector4(0.1030f, 0.0385f, 0.0145f, 0.05f), new Vector4(0.0900f, 0.0385f, 0.0142f, 0.05f), new Vector4(0.0790f, 0.0378f, 0.0140f, 0.05f),
        new Vector4(0.0680f, 0.0370f, 0.0138f, 0.05f), new Vector4(0.0580f, 0.0355f, 0.0132f, 0.04f), new Vector4(0.0530f, 0.0345f, 0.0130f, 0f),
        new Vector4(0.0430f, 0.0390f, 0.0150f, 0f), new Vector4(0.0320f, 0.0425f, 0.0163f, 0f), new Vector4(0.0250f, 0.0443f, 0.0170f, 0f),
        new Vector4(0.0130f, 0.0462f, 0.0176f, 0f), new Vector4(0.0060f, 0.0468f, 0.0178f, 0f), new Vector4(-0.0120f, 0.0474f, 0.0170f, 0f),
        new Vector4(-0.0320f, 0.0468f, 0.0160f, 0f), new Vector4(-0.0520f, 0.0445f, 0.0150f, 0f), new Vector4(-0.0700f, 0.0395f, 0.0140f, 0f),
        new Vector4(-0.0850f, 0.0315f, 0.0122f, 0f), new Vector4(-0.0960f, 0.0205f, 0.0092f, 0f), new Vector4(-0.1020f, 0.0095f, 0.0055f, 0f),
        new Vector4(-0.1040f, 0.0020f, 0.0015f, 0f),
    };

    // A child's mitten lying on its palm: ribbed cuff with two pale stripes, a flat empty hand, a thumb.
    private static void Mitten(Joinery j, Vector3 s)
    {
        float floor = -s.y * 0.5f;
        Vector3[] Ring(Vector4 row)
        {
            var ring = new Vector3[52];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = k * Mathf.PI * 2f / ring.Length, c = Mathf.Cos(a), d = Mathf.Sin(a);
                float rib = 1f + row.w * Mathf.Cos(a * 13f);
                // It is empty: the back sinks where no hand holds it up.
                float sag = d > 0f ? 1f - 0.30f * Mathf.Exp(-Mathf.Pow((row.x - 0.004f + c * 0.02f) / 0.030f, 2f)) * d * d : 0.62f;
                ring[k] = V(c * row.y * rib, floor + row.z * 0.62f + d * row.z * rib * sag, row.x);
            }
            return ring;
        }
        void Part(Surface wool, int from, int to, bool end)
        {
            var rings = new List<Vector3[]>();
            for (int i = from; i <= to; i++) rings.Add(Ring(MittenShape[i]));
            j.Skin(wool, rings, false, end);
        }
        Part(j.P.WoolPale, 0, 1, false);
        Part(j.P.WoolRed, 1, 2, false);
        Part(j.P.WoolPale, 2, 3, false);
        Part(j.P.WoolRed, 3, 8, false);
        Part(j.P.WoolPale, 8, 9, false);
        Part(j.P.WoolRed, 9, 10, false);
        Part(j.P.WoolPale, 10, 11, false);
        Part(j.P.WoolRed, 11, MittenShape.Length - 1, true);
        j.Turned(j.P.Shadow, V(0f, floor + 0.0085f, 0.1045f), Vector3.forward, 24, new Vector2(0.0095f, 0.0345f), new Vector2(1f, 0f), new Vector2(0f, 0.0003f));   // the dark inside

        Vector3 from_ = V(0.030f, floor + 0.0095f, 0.030f), to_ = V(0.071f, floor + 0.0085f, -0.026f), dir = (to_ - from_).normalized;
        Vector3 across = Vector3.Cross(Vector3.up, dir);
        float[] at = { 0f, 0.25f, 0.5f, 0.7f, 0.84f, 0.94f, 0.99f, 1f }, wide = { 0.0150f, 0.0160f, 0.0162f, 0.0152f, 0.0128f, 0.0088f, 0.0040f, 0.0008f };
        var thumb = new List<Vector3[]>();
        for (int i = 0; i < at.Length; i++)
        {
            var ring = new Vector3[24];
            for (int k = 0; k < ring.Length; k++)
            {
                float a = k * Mathf.PI * 2f / ring.Length, d = Mathf.Sin(a);
                ring[k] = Vector3.Lerp(from_, to_, at[i]) + across * (Mathf.Cos(a) * wide[i]) + Vector3.up * (d * wide[i] * (d > 0f ? 0.66f : 0.56f));
            }
            thumb.Add(ring);
        }
        j.Skin(j.P.WoolRed, thumb, false, true);

        // One stitch has run, and the end of the wool lies beside it.
        j.Spike(j.P.WoolRed, 5, new[] { 0.0014f, 0.0014f, 0.0013f, 0.0013f, 0.0012f, 0.0007f },
            V(-0.034f, floor + 0.007f, 0.098f), V(-0.043f, floor + 0.002f, 0.108f), V(-0.058f, floor + 0.0016f, 0.104f), V(-0.062f, floor + 0.0016f, 0.088f),
            V(-0.053f, floor + 0.0016f, 0.080f), V(-0.060f, floor + 0.0016f, 0.064f));
    }

    // ------------------------------------------------------------------ firewood

    // A split log lying on one of its split faces, its bark up.
    private static void FireLog(Joinery j, Vector3 s)
    {
        const float span = 1.95f, radius = 0.112f;
        float lift = Mathf.Sin(span * 0.5f) * radius * 0.45f, side = Mathf.Cos(span * 0.5f) * radius * 0.45f;
        SplitLog(j, V(side - radius * 0.32f, -s.y * 0.5f + lift, 0f), radius, 0f, span, s.z * 0.5f);
    }

    // ------------------------------------------------------------------ kitchen and pantry

    // The big copper pot with its lid on and two ring handles.
    private static void Cauldron(Joinery j, Vector3 s)
    {
        float r = s.x * 0.5f - 0.022f, high = s.y, foot = -high * 0.5f;
        Vector3 at = V(0f, foot, 0f);
        j.Turned(j.P.Copper, at, Vector3.up, 40, Vector2.one,
            new Vector2(0f, 0.008f), new Vector2(r * 0.52f, 0f), new Vector2(r * 0.78f, high * 0.05f), new Vector2(r * 0.94f, high * 0.20f), new Vector2(r, high * 0.42f),
            new Vector2(r * 0.98f, high * 0.60f), new Vector2(r * 0.915f, high * 0.73f), new Vector2(r * 0.905f, high * 0.78f), new Vector2(r * 0.95f, high * 0.82f),
            new Vector2(r * 1.02f, high * 0.835f), new Vector2(r * 1.02f, high * 0.86f), new Vector2(r * 0.94f, high * 0.862f));
        j.Push(at + V(0f, high * 0.86f, 0f), Quaternion.Euler(1.6f, 0f, -1.1f));   // the lid never sat straight
        j.Turned(j.P.Copper, at, Vector3.up, 40, Vector2.one,
            new Vector2(r * 0.985f, high * 0.862f), new Vector2(r * 0.99f, high * 0.885f), new Vector2(r * 0.86f, high * 0.905f), new Vector2(r * 0.62f, high * 0.965f),
            new Vector2(r * 0.30f, high * 1.0f), new Vector2(0f, high * 1.008f));
        j.Turned(j.P.Brass, at + V(0f, high * 1.0f, 0f), Vector3.up, 16, Vector2.one,
            new Vector2(0.017f, 0f), new Vector2(0.009f, 0.005f), new Vector2(0.008f, 0.013f), new Vector2(0.017f, 0.020f), new Vector2(0.018f, 0.026f),
            new Vector2(0.012f, 0.032f), new Vector2(0f, 0.034f));
        j.Pop();
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * r * 0.985f, y = foot + high * 0.62f;
            foreach (float z in new[] { -0.045f, 0.045f }) j.Stud(j.P.Brass, V(x * 0.965f, y, z), V(side, 0f, z * 2f).normalized, 0.013f, 0.012f);
            j.Tube(j.P.Brass, 0.0055f, 8, V(x, y, -0.045f), V(x + side * 0.012f, y - 0.022f, -0.044f), V(x + side * 0.015f, y - 0.048f, -0.028f),
                V(x + side * 0.015f, y - 0.056f, 0f), V(x + side * 0.015f, y - 0.048f, 0.028f), V(x + side * 0.012f, y - 0.022f, 0.044f), V(x, y, 0.045f));
        }
    }

    // Glass filled to the shoulder, a cloth tied over the mouth, a label in one of three hands.
    private static void PantryJar(Joinery j, Vector3 s, int which)
    {
        float r = Mathf.Min(s.x, s.z) * 0.5f, high = s.y;
        Vector3 foot = V(0f, -high * 0.5f, 0f);
        Surface[] filled = { j.P.RoseHip, j.P.Pickle, j.P.Plum, j.P.Honey };
        Surface[] cloth = { j.P.Valance, j.P.Lace, j.P.Sacking, j.P.Stripe };
        j.Turned(filled[which % 4], foot, Vector3.up, 28, Vector2.one,
            new Vector2(0f, 0.004f), new Vector2(r * 0.82f, 0f), new Vector2(r * 0.96f, high * 0.03f), new Vector2(r, high * 0.10f), new Vector2(r, high * 0.64f),
            new Vector2(r * 0.95f, high * 0.73f), new Vector2(r * 0.78f, high * 0.80f), new Vector2(r * 0.74f, high * 0.84f), new Vector2(r * 0.74f, high * 0.90f));
        j.Turned(cloth[which % 4], foot, Vector3.up, 28, Vector2.one,
            new Vector2(r * 0.99f, high * 0.765f), new Vector2(r * 0.93f, high * 0.80f), new Vector2(r * 0.79f, high * 0.855f), new Vector2(r * 0.80f, high * 0.90f),
            new Vector2(r * 0.83f, high * 0.945f), new Vector2(r * 0.79f, high * 0.980f), new Vector2(r * 0.4f, high * 0.996f), new Vector2(0f, high));
        for (int i = 0; i < 2; i++)
            j.Torus(j.P.Straw, foot + V(0f, high * (0.850f + i * 0.012f), 0f), Vector3.right, Vector3.forward, r * 0.80f, 0.0018f, 24, 5);

        const int steps = 10;
        var paper = new Vector3[steps + 1, 2];
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-46f, 46f, i / (float)steps) * Mathf.Deg2Rad;
            for (int k = 0; k < 2; k++) paper[i, k] = foot + V(Mathf.Sin(a) * (r + 0.0006f), high * (k == 0 ? 0.13f : 0.60f), -Mathf.Cos(a) * (r + 0.0006f));
        }
        j.Print(j.P.JarLabel, paper, Vector3.back, new Rect(which % 2 * 0.5f, which < 2 ? 0.5f : 0f, 0.5f, 0.5f));
    }

    // ------------------------------------------------------------------ the journal

    // The old box was only the table's top: apron and legs go down to the floor from it.
    private static void JournalTable(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        const float floor = -0.831f;
        j.WornBoard(j.P.Dark, -hw, hw, -hh, hh - 0.0005f, -hd, hd, 0.012f, 0.002f);
        float x = hw - 0.040f, z = hd - 0.038f, low = -hh - 0.070f;
        foreach (float side in new[] { -1f, 1f })
        {
            j.Board(j.P.Dark, V(-x, low, side * z - 0.009f), V(x, -hh, side * z + 0.009f), 0.004f, 0);
            j.Board(j.P.Dark, V(side * x - 0.009f, low, -z), V(side * x + 0.009f, -hh, z), 0.004f, 2);
            foreach (float other in new[] { -1f, 1f })
            {
                Vector3 foot = V(side * x, floor, other * z);
                float length = -hh - floor;
                j.Board(j.P.Dark, V(side * x - 0.019f, low - 0.012f, other * z - 0.019f), V(side * x + 0.019f, -hh, other * z + 0.019f), 0.004f, 1);
                j.Turned(j.P.Dark, foot, Vector3.up, 12, Vector2.one,
                    new Vector2(0f, 0f), new Vector2(0.013f, 0f), new Vector2(0.019f, 0.022f), new Vector2(0.012f, 0.045f), new Vector2(0.021f, 0.10f),
                    new Vector2(0.013f, 0.19f), new Vector2(0.018f, length - 0.21f), new Vector2(0.021f, length - 0.13f), new Vector2(0.014f, length - 0.10f),
                    new Vector2(0.019f, length - 0.085f), new Vector2(0f, length - 0.08f));
            }
        }
        j.Board(j.P.Oak, V(-x, floor + 0.205f, -z), V(x, floor + 0.222f, z), 0.005f, 0);
    }

    // Leather cover, two swells of leaves with the printed spread over them, a ribbon and a pencil.
    private static void JournalBook(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float px = hw - 0.007f, pz = hd - 0.007f;
        float Rise(float x)
        {
            float u = Mathf.Abs(x) / px;
            return -hh + 0.0055f + 0.0165f * (1f - Mathf.Exp(-u * 8f)) - 0.0055f * u * u;
        }

        j.Board(j.P.Leather, V(-hw, -hh, -hd), V(hw, -hh + 0.005f, hd), 0.002f);
        const int across = 36, deep = 4;
        var page = new Vector3[across + 1, deep + 1];
        for (int i = 0; i <= across; i++)
            for (int k = 0; k <= deep; k++)
            {
                float x = Mathf.Lerp(-px, px, i / (float)across), z = Mathf.Lerp(-pz, pz, k / (float)deep);
                float curl = Mathf.Pow(Mathf.Clamp01((x / px - 0.72f) / 0.28f), 2f) * Mathf.Pow(Mathf.Clamp01((-z / pz - 0.2f) / 0.8f), 2f) * 0.012f;   // one corner lifts
                page[i, k] = V(x, Rise(x) + curl, z);
            }

        // The edges of the leaves, in three uneven layers.
        for (int layer = 0; layer < 3; layer++)
        {
            float out_ = layer * 0.0016f, lowPart = layer / 3f, highPart = (layer + 1) / 3f;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (px - out_), bottom = -hh + 0.005f, top = Rise(px);
                j.Quad(j.P.Leaves, V(x, Mathf.Lerp(bottom, top, lowPart), -pz), V(x, Mathf.Lerp(bottom, top, lowPart), pz),
                    V(x, Mathf.Lerp(bottom, top, highPart), pz), V(x, Mathf.Lerp(bottom, top, highPart), -pz), V(side, 0f, 0f));
                var edge = new Vector3[across + 1, 2];
                for (int i = 0; i <= across; i++)
                {
                    float at = Mathf.Lerp(-px, px, i / (float)across);
                    edge[i, 0] = V(at, Mathf.Lerp(bottom, Rise(at), lowPart), side * (pz - out_));
                    edge[i, 1] = V(at, Mathf.Lerp(bottom, Rise(at), highPart), side * (pz - out_));
                }
                j.Sheet(j.P.Leaves, edge, V(0f, 0f, side));
            }
        }
        j.Print(j.P.JournalPages, page, Vector3.up, new Rect(0f, 0f, 1f, 1f));

        var ribbon = new Vector3[9, 2];
        for (int i = 0; i < 9; i++)
        {
            float t = i / 8f, z = Mathf.Lerp(pz, -hd - 0.030f, t), x = 0.012f + 0.016f * t + 0.004f * Mathf.Sin(t * 7f);
            float y = z > -pz ? Rise(x) + 0.0010f : Mathf.Lerp(Rise(x) + 0.001f, -hh + 0.0008f, Mathf.Clamp01((-pz - z) / 0.012f));
            ribbon[i, 0] = V(x - 0.0035f, y, z);
            ribbon[i, 1] = V(x + 0.0035f, y, z);
        }
        j.Sheet(j.P.Ribbon, ribbon, Vector3.up);

        Vector3 butt = V(0.122f, Rise(0.122f) + 0.0045f, 0.030f), lead = V(0.046f, Rise(0.046f) + 0.0045f, -0.052f), way = (lead - butt).normalized;
        j.Spike(j.P.Pencil, 6, new[] { 0.0038f, 0.0038f }, butt, lead);
        j.Spike(j.P.CutWood, 6, new[] { 0.0038f, 0.0012f }, lead, lead + way * 0.011f);
        j.Spike(j.P.Shadow, 6, new[] { 0.0012f, 0.0002f }, lead + way * 0.011f, lead + way * 0.0145f);
    }
}
