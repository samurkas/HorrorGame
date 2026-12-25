using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MemoryMesh = FinaleBuilder.MemoryMesh;

/// <summary>
/// The shape of the corridor telephone: a bakelite desk set with a finger wheel, a curved handset on its fork and a coiled
/// cord. The front is +z. The dial's art comes from Tools/gen_phone_dial.py.
/// </summary>
public static class TelephoneBuilder
{
    private const float Natural = 0.88f;   // the house grows by a quarter after it is planned; the set should hardly grow
    private const string ArtDir = "Assets/_Project/Textures/Papers/";
    private const int Bakelite = 0, Plate = 1, Wheel = 2, Metal = 3;

    // height, half width, half depth, middle of the depth
    private static readonly float[,] Shell =
    {
        { 0.000f, 0.112f, 0.100f, 0.000f }, { 0.004f, 0.114f, 0.102f, 0.000f }, { 0.016f, 0.114f, 0.102f, 0.000f },
        { 0.021f, 0.109f, 0.097f, 0.000f }, { 0.030f, 0.105f, 0.092f, -0.001f }, { 0.048f, 0.095f, 0.077f, -0.008f },
        { 0.066f, 0.085f, 0.060f, -0.018f }, { 0.082f, 0.077f, 0.047f, -0.027f }, { 0.094f, 0.070f, 0.040f, -0.031f },
        { 0.100f, 0.062f, 0.034f, -0.032f }, { 0.102f, 0.050f, 0.025f, -0.032f },
    };

    private static readonly Vector3 Fork = new Vector3(0f, 0.130f, -0.032f);   // where the handset lies

    /// <summary>Builds the set under root with its feet at "table" metres; the body carries the collider.</summary>
    public static GameObject Build(Transform root, float table, Material bakelite, Material metal)
    {
        Material plate = Printed("Landline_Plate", "Phone_Plate", 0.35f), wheel = Printed("Landline_Wheel", "Phone_Wheel", 0.62f);

        MemoryMesh set = new MemoryMesh();
        ShellOf(set);
        DialOf(set);
        ForkOf(set);
        CordOf(set, Bakelite, new[]
        {
            P(0.112f, 0.0075f, -0.030f), P(0.122f, 0.0075f, 0.010f), P(0.146f, 0.0075f, 0.052f), P(0.176f, 0.0075f, 0.036f),
            P(0.170f, 0.0075f, -0.022f), P(0.140f, 0.0075f, -0.070f), P(0.098f, 0.0095f, -0.090f),
        });
        GameObject body = Node("PhoneBody", root, new Vector3(0f, table, 0f), set.Save("Telephone_Set"), bakelite, plate, wheel, metal);
        BoxCollider box = body.AddComponent<BoxCollider>();
        box.center = P(0f, 0.075f, 0f);
        box.size = P(0.25f, 0.15f, 0.21f);

        MemoryMesh held = new MemoryMesh();
        HandsetOf(held);
        // The end of the cord moves with the handset; at rest its tail is inside the table.
        CordOf(held, Bakelite, new[] { P(0.094f, 0.098f, -0.032f) - F, P(0.105f, 0.050f, -0.032f) - F, P(0.112f, 0.0075f, -0.030f) - F, P(0.113f, -0.030f, -0.030f) - F });
        Node("Handset", root, new Vector3(0f, table, 0f) + F, held.Save("Telephone_Handset"), bakelite);
        return body;
    }

    private static Vector3 F => Fork * Natural;

    private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z) * Natural;

    private static void ShellOf(MemoryMesh m)
    {
        const int around = 48;
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < Shell.GetLength(0); i++)
        {
            Vector3[] ring = new Vector3[around];
            for (int s = 0; s < around; s++)
            {
                float a = s * Mathf.PI * 2f / around, c = Mathf.Cos(a), d = Mathf.Sin(a);
                ring[s] = P(Shell[i, 1] * Mathf.Sign(c) * Mathf.Sqrt(Mathf.Abs(c)), Shell[i, 0], Shell[i, 3] + Shell[i, 2] * Mathf.Sign(d) * Mathf.Sqrt(Mathf.Abs(d)));
            }
            rings.Add(ring);
        }
        m.Loft(rings, Bakelite, Bakelite, false, true);
    }

    // On the sloping front: a collar, the number plate, the finger wheel a little above it, and the stop.
    private static void DialOf(MemoryMesh m)
    {
        Vector3 low = P(0f, 0.030f, 0.091f), high = P(0f, 0.082f, 0.020f);
        Vector3 up = (high - low).normalized, n = Vector3.Cross(up, Vector3.right).normalized;
        if (n.z < 0f) n = -n;
        Vector3 c = (low + high) * 0.5f;
        float r = 0.043f * Natural;
        Disc(m, Bakelite, c, up, n, new[] { r * 0.98f, r, r, r * 0.955f }, new[] { -0.008f, 0.001f, 0.0065f, 0.0085f }, true);
        Face(m, Plate, c + n * (0.0088f * Natural), up, 0.0405f * Natural, n);
        Face(m, Wheel, c + n * (0.0128f * Natural), up, 0.0400f * Natural, n);
        Vector3 stop = Quaternion.AngleAxis(-28f, -n) * Vector3.left;
        m.Box(Metal, c + stop * (0.0385f * Natural) + n * (0.0145f * Natural), new Vector3(0.017f, 0.0042f, 0.0016f) * Natural, Quaternion.LookRotation(n, Vector3.Cross(n, stop)), Vector2.zero);
    }

    private static void Face(MemoryMesh m, int sub, Vector3 c, Vector3 up, float half, Vector3 n)
    {
        Vector3 left = Vector3.right * half, u = up * half;   // seen from the front, +x is on the left
        m.Quad(sub, c + left - u, c - left - u, c - left + u, c + left + u, n, Vector2.zero, new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 1f));
    }

    private static void Disc(MemoryMesh m, int sub, Vector3 c, Vector3 up, Vector3 axis, float[] radius, float[] along, bool cap)
    {
        Vector3 side = Vector3.Cross(up, axis);
        List<Vector3[]> rings = new List<Vector3[]>();
        for (int i = 0; i < radius.Length; i++)
        {
            Vector3[] ring = new Vector3[36];
            for (int s = 0; s < ring.Length; s++)
            {
                float a = s * Mathf.PI * 2f / ring.Length;
                ring[s] = c + axis * (along[i] * Natural) + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius[i];
            }
            rings.Add(ring);
        }
        m.Loft(rings, sub, sub, false, cap);
    }

    private static void ForkOf(MemoryMesh m)
    {
        float[] thick = { 0.0068f * Natural, 0.0058f * Natural, 0.0046f * Natural, 0.0030f * Natural };
        foreach (float x in new[] { -0.050f, 0.050f })
        {
            m.Tube(Bakelite, new[] { P(x, 0.094f, -0.022f), P(x, 0.108f, -0.014f), P(x, 0.121f, -0.0115f), P(x, 0.128f, -0.0110f) }, thick, 10);
            m.Tube(Bakelite, new[] { P(x, 0.094f, -0.042f), P(x, 0.108f, -0.050f), P(x, 0.121f, -0.0525f), P(x, 0.128f, -0.0530f) }, thick, 10);
            m.Tube(Metal, new[] { P(x, 0.098f, -0.032f), P(x, 0.116f, -0.032f) }, new[] { 0.004f * Natural, 0.004f * Natural }, 10);
        }
    }

    // A curved grip with a cup at either end; its origin is the middle of the grip.
    private static void HandsetOf(MemoryMesh m)
    {
        const int steps = 18;
        Vector3[] path = new Vector3[steps + 1];
        float[] thick = new float[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float x = Mathf.Lerp(-0.092f, 0.092f, i / (float)steps), u = x / 0.092f;
            path[i] = P(x, 0.013f * (1f - u * u), 0f);
            thick[i] = Mathf.Lerp(0.0125f, 0.0145f, u * u) * Natural;
        }
        m.Tube(Bakelite, path, thick, 14);
        foreach (float end in new[] { -1f, 1f })
        {
            Vector3 down = new Vector3(end * 0.16f, -1f, 0f).normalized, side = Vector3.Cross(down, Vector3.forward).normalized;
            float[] along = { -0.013f, -0.010f, -0.002f, 0.010f, 0.018f, 0.029f, 0.032f, 0.0325f, 0.030f };
            float[] radius = { 0.004f, 0.0105f, 0.0165f, 0.0205f, 0.0270f, 0.0285f, 0.0275f, 0.0240f, 0.0215f };
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < along.Length; i++)
            {
                Vector3[] ring = new Vector3[24];
                for (int s = 0; s < ring.Length; s++)
                {
                    float a = s * Mathf.PI * 2f / ring.Length;
                    ring[s] = P(end * 0.094f, 0f, 0f) + (down * along[i] + (side * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a)) * radius[i]) * Natural;
                }
                rings.Add(ring);
            }
            m.Loft(rings, Bakelite, Bakelite, true, true);
        }
    }

    // A wire wound round a curve through the given points.
    private static void CordOf(MemoryMesh m, int sub, Vector3[] through)
    {
        List<Vector3> line = new List<Vector3>();
        for (int i = 0; i < through.Length - 1; i++)
        {
            Vector3 a = through[Mathf.Max(0, i - 1)], b = through[i], c = through[i + 1], d = through[Mathf.Min(through.Length - 1, i + 2)];
            for (int k = 0; k < 24; k++)
            {
                float t = k / 24f, t2 = t * t, t3 = t2 * t;
                line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3));
            }
        }
        line.Add(through[through.Length - 1]);

        const float coil = 0.0050f * Natural, wire = 0.0016f * Natural, pitch = 0.0046f * Natural;
        const int perTurn = 9;
        List<Vector3> path = new List<Vector3>();
        Vector3 side = Vector3.right;
        float along = 0f, next = 0f;
        int step = 0;
        for (int i = 0; i < line.Count - 1; i++)
        {
            Vector3 d = line[i + 1] - line[i];
            float length = d.magnitude;
            if (length < 1e-6f) continue;
            d /= length;
            side = Vector3.ProjectOnPlane(side, d).normalized;
            Vector3 other = Vector3.Cross(d, side);
            for (; next < along + length; next += pitch / perTurn, step++)
            {
                float a = step * Mathf.PI * 2f / perTurn;
                path.Add(line[i] + d * (next - along) + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * coil);
            }
            along += length;
        }
        float[] radius = new float[path.Count];
        for (int i = 0; i < radius.Length; i++) radius[i] = wire;
        m.Tube(sub, path, radius, 5);
    }

    private static GameObject Node(string name, Transform root, Vector3 at, Mesh mesh, params Material[] materials)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = at;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        Material[] used = new Material[mesh.subMeshCount];
        System.Array.Copy(materials, used, used.Length);
        go.AddComponent<MeshRenderer>().sharedMaterials = used;
        return go;
    }

    // Round pictures: whatever lies outside the circle is cut away.
    private static Material Printed(string name, string art, float smoothness)
    {
        string path = ArtDir + art + ".png";
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency))
        {
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }
        Material m = HouseBlockoutBuilder.Mat(name, Color.white, smoothness);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        m.SetFloat("_AlphaClip", 1f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cutoff", 0.5f);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }
}
