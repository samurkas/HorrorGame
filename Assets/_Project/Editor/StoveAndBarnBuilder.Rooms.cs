using System.Collections.Generic;
using UnityEngine;
using MemoryMesh = FinaleBuilder.MemoryMesh;
using Object = UnityEngine.Object;

/// <summary>Barn, cellar and attic of <see cref="StoveAndBarnBuilder"/>. Plan metres throughout.</summary>
public static partial class StoveAndBarnBuilder
{
    // ------------------------------------------------------------------ barn

    private static void BuildBales()
    {
        for (int n = 1; n <= 3; n++)
        {
            Transform hay = Target("Hay_" + n);
            if (hay == null) continue;
            Vector3 half = hay.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            const int straw = 0, twine = 1, loose = 2;
            const float round = 0.13f, twineRadius = 0.009f;
            MemoryMesh m = new MemoryMesh();
            float seed = Range(0f, 30f), binding = half.x * 0.46f;

            // A point of the box moved onto the rounded bale; "normal" is the way out there.
            Vector3 Rounded(Vector3 p, out Vector3 normal)
            {
                Vector3 core = new Vector3(Mathf.Clamp(p.x, -half.x + round, half.x - round),
                    Mathf.Clamp(p.y, -half.y + round, half.y - round), Mathf.Clamp(p.z, -half.z + round, half.z - round));
                normal = (p - core).normalized;
                return core + normal * round;
            }

            // The skin: shaggy, and drawn in where the twine goes round.
            Vector3 Skin(Vector3 p, out Vector3 normal)
            {
                Vector3 q = Rounded(p, out normal);
                float noise = Mathf.PerlinNoise(q.x * 9f + seed, (q.y + q.z * 1.7f) * 9f) * 0.6f
                    + Mathf.PerlinNoise(q.z * 21f + seed, (q.x - q.y) * 21f) * 0.4f;
                float off = (Mathf.Abs(q.x) - binding) / 0.035f;
                return q - normal * (noise * 0.026f + Mathf.Exp(-off * off) * 0.022f);
            }

            float[] Cuts(float h)
            {
                List<float> list = new List<float> { -h, -h + round * 0.3f, -h + round * 0.65f };
                int steps = Mathf.Max(4, Mathf.CeilToInt((h - round) * 2f / 0.04f));
                for (int i = 0; i <= steps; i++) list.Add(Mathf.Lerp(-h + round, h - round, i / (float)steps));
                list.Add(h - round * 0.65f);
                list.Add(h - round * 0.3f);
                list.Add(h);
                return list.ToArray();
            }

            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float[] us = Cuts(half[u]), vs = Cuts(half[v]);
                    int first = m.Count;
                    Vector3[] at = new Vector3[us.Length * vs.Length];
                    Vector3[] normals = new Vector3[at.Length];
                    for (int j = 0; j < vs.Length; j++)
                        for (int i = 0; i < us.Length; i++)
                        {
                            Vector3 p = Vector3.zero;
                            p[axis] = half[axis] * sign;
                            p[u] = us[i];
                            p[v] = vs[j];
                            int k = j * us.Length + i;
                            at[k] = Skin(p, out normals[k]);
                            // The stalks of the picture run along u, which is the long side of the bale wherever it can be.
                            Vector2 uv = axis == 0 ? new Vector2(at[k].z, at[k].y) : axis == 1 ? new Vector2(at[k].x, at[k].z) : new Vector2(at[k].x, at[k].y);
                            m.Add(at[k], uv + Vector2.one * (seed * 0.1f + axis * 0.37f), normals[k]);
                        }
                    for (int j = 0; j < vs.Length - 1; j++)
                        for (int i = 0; i < us.Length - 1; i++)
                        {
                            int a = j * us.Length + i, b = a + 1, c = a + us.Length, d = c + 1;
                            // Unity's front is clockwise: seen along the normal, (b - a) x (c - a) points out.
                            bool flip = Vector3.Dot(Vector3.Cross(at[b] - at[a], at[d] - at[a]) + Vector3.Cross(at[d] - at[a], at[c] - at[a]), normals[a] + normals[d]) < 0f;
                            m.Triangle(straw, first + a, first + (flip ? d : b), first + (flip ? b : d));
                            m.Triangle(straw, first + a, first + (flip ? c : d), first + (flip ? d : c));
                        }
                }

            // Two twines pulled tight round the bale.
            foreach (float x in new[] { -binding, binding })
            {
                float[] ys = Cuts(half.y), zs = Cuts(half.z);
                List<Vector3> path = new List<Vector3>();
                void Lay(float y, float z)
                {
                    Vector3 q = Rounded(new Vector3(x, y, z), out Vector3 normal);
                    q -= normal * 0.022f;
                    q.x = x;
                    if (path.Count == 0 || Vector3.Distance(path[path.Count - 1], q) > 0.012f) path.Add(q);
                }
                for (int i = 0; i < zs.Length; i++) Lay(half.y, zs[i]);
                for (int i = ys.Length - 1; i >= 0; i--) Lay(ys[i], half.z);
                for (int i = zs.Length - 1; i >= 0; i--) Lay(-half.y, zs[i]);
                for (int i = 0; i < ys.Length; i++) Lay(ys[i], -half.z);
                path.Add(path[0]);
                Tube(m, twine, twineRadius, 5, path.ToArray());
            }

            // Stalks sticking out all over, most of them lengthwise.
            for (int i = 0; i < 260; i++)
            {
                Vector3 p = new Vector3(Range(-half.x, half.x), Range(-half.y, half.y), Range(-half.z, half.z));
                int face = _rng.Next(0, 3);
                p[face] = half[face] * (_rng.Next(0, 2) == 0 ? -1f : 1f);
                Vector3 from = Skin(p, out Vector3 normal);
                Vector3 way = new Vector3(Range(-1.6f, 1.6f), Range(-0.6f, 0.4f), Range(-0.6f, 0.6f)) + normal * Range(0.3f, 1f);
                Vector3 to = from + way.normalized * Range(0.05f, 0.13f);
                if (Vector3.Dot(to - from, normal) < 0.012f) to += normal * 0.03f;
                Strand(m, loose, from - normal * 0.008f, to, 0.0034f, true);
            }
            Dress(hay, m, "Barn_New_Bale_" + n, true, true, _straw, _twine, _hay);
        }
    }

    // A planked feeding trough on two crossed legs, its rim chewed and worn.
    private static void BuildTrough()
    {
        Transform trough = Target("Trough");
        if (trough == null) return;
        const int wood = 0, rim = 1, straw = 2;
        Vector3 half = trough.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
        float x = half.x - 0.03f;
        MemoryMesh m = new MemoryMesh();

        Box(m, wood, new Vector3(0f, -0.095f, 0f), new Vector3(x * 2f - 0.04f, 0.035f, 0.23f));
        foreach (float side in new[] { -1f, 1f })
        {
            m.Box(wood, new Vector3(0f, 0.062f, side * 0.152f), new Vector3(x * 2f, 0.34f, 0.032f), Quaternion.Euler(side * 16f, 0f, 0f), new Vector2(side, 0f));
            Box(m, wood, new Vector3(side * x, 0.048f, 0f), new Vector3(0.05f, 0.35f, 0.38f));

            Vector3[] edge = new Vector3[9];
            float[] radius = new float[9];
            for (int i = 0; i < edge.Length; i++)
            {
                edge[i] = new Vector3(Mathf.Lerp(-half.x, half.x, i / 8f), 0.224f + Range(-0.012f, 0.006f), side * 0.2f);
                radius[i] = Range(0.014f, 0.022f);
            }
            m.Tube(rim, edge, radius, 6);

            foreach (float cross in new[] { -1f, 1f })
                Beam(m, wood, new Vector3(side * 0.42f, -half.y, cross * 0.19f), new Vector3(side * 0.42f, -0.09f, -cross * 0.1f), 0.07f, 0.06f);
        }

        RoughBox(m, straw, new Vector3(0.05f, -0.035f, 0f), new Vector3(x - 0.12f, 0.055f, 0.11f), 0.04f, 0.05f, 4);
        for (int i = 0; i < 110; i++)
        {
            Vector3 from = new Vector3(Range(-x + 0.1f, x - 0.1f), Range(0f, 0.035f), Range(-0.09f, 0.09f));
            Vector3 to = from + new Vector3(Range(-0.09f, 0.09f), Range(0.005f, 0.07f), Range(-0.07f, 0.07f));
            Strand(m, straw, from, to, 0.004f, true);
        }
        Dress(trough, m, "Barn_New_Trough", true, true, _furn, _beam, _straw);
    }

    // Three rails and uneven boards with gaps between them; the end posts are part of the barn frame.
    private static void BuildDivider()
    {
        Transform stall = Target("Stall_Divider");
        if (stall == null) return;
        const int frame = 0, board = 1;
        Vector3 half = stall.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
        MemoryMesh m = new MemoryMesh();

        Beam(m, frame, new Vector3(-0.005f, -half.y, 0f), new Vector3(-0.005f, half.y + 0.02f, 0f), 0.09f, 0.09f);
        foreach (float y in new[] { -0.4f, 0.06f, 0.5f })
            Beam(m, frame, new Vector3(-0.02f, y + Range(-0.015f, 0.015f), -half.z), new Vector3(-0.02f, y + Range(-0.015f, 0.015f), half.z), 0.045f, 0.085f);

        float z = -half.z + 0.06f;
        int index = 0;
        while (z < half.z - 0.1f)
        {
            float width = Range(0.12f, 0.17f);
            if (index != 3 && index != 8)   // two boards are gone
            {
                float top = Range(0.44f, 0.6f), bottom = -half.y + Range(0.02f, 0.09f);
                m.Box(board, new Vector3(0.022f, (top + bottom) * 0.5f, z + width * 0.5f), new Vector3(0.022f, top - bottom, width),
                    Quaternion.Euler(Range(-1.8f, 1.8f), 0f, 0f), new Vector2(z, 0f));
                Rivet(m, 2, new Vector3(0.034f, 0.5f, z + width * 0.5f), Vector3.right);
                Rivet(m, 2, new Vector3(0.034f, 0.06f, z + width * 0.5f), Vector3.right);
            }
            z += width + Range(0.025f, 0.06f);
            index++;
        }
        Dress(stall, m, "Barn_New_Stall", true, true, _beam, _plank, _iron);
    }

    // The top stays exactly where the old slab's was: things lie on it.
    private static void BuildBench()
    {
        Transform bench = Target("Barn_Bench");
        if (bench == null) return;
        Vector3 half = bench.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
        float floor = -_house.InverseTransformPoint(bench.position).y;
        MemoryMesh m = new MemoryMesh();

        foreach (float z in new[] { -0.103f, 0.103f })
            Box(m, 0, new Vector3(0f, half.y - 0.022f, z), new Vector3(half.x * 2f, 0.044f, 0.19f));
        foreach (float x in new[] { -1f, 1f })
        {
            Box(m, 1, new Vector3(x * 0.4f, -0.008f, 0f), new Vector3(0.09f, 0.028f, 0.37f));
            foreach (float z in new[] { -1f, 1f })
            {
                Beam(m, 1, new Vector3(x * 0.4f, 0.005f, z * 0.12f), new Vector3(x * 0.47f, floor, z * 0.175f), 0.055f, 0.055f);
                Rivet(m, 1, new Vector3(x * 0.4f, half.y - 0.002f, z * 0.1f), Vector3.up);
            }
            Beam(m, 1, new Vector3(x * 0.44f, floor * 0.6f, -0.155f), new Vector3(x * 0.44f, floor * 0.6f, 0.155f), 0.035f, 0.04f);
        }
        Beam(m, 1, new Vector3(-0.44f, floor * 0.6f, 0f), new Vector3(0.44f, floor * 0.6f, 0f), 0.04f, 0.035f);
        Dress(bench, m, "Barn_New_Bench", true, true, _furn, _beam);
    }

    // Two ceiling beams, standing on posts at the ends of the stall, with braces.
    private static void BuildBarnFrame()
    {
        MemoryMesh m = new MemoryMesh();
        foreach (float z in new[] { -1.45f, -3.45f })
        {
            Beam(m, 0, new Vector3(6.1f, 2.515f, z), new Vector3(11.9f, 2.515f, z), 0.16f, 0.17f);
            Beam(m, 0, new Vector3(8.2f, 0f, z), new Vector3(8.2f, 2.43f, z), 0.115f, 0.115f);
            Box(m, 0, new Vector3(8.2f, 2.405f, z), new Vector3(0.3f, 0.05f, 0.15f));
            foreach (float side in new[] { -1f, 1f })
                Beam(m, 0, new Vector3(8.2f, 1.95f, z), new Vector3(8.2f + side * 0.45f, 2.45f, z), 0.07f, 0.075f);
            Beam(m, 0, new Vector3(11.9f, 2.0f, z), new Vector3(11.45f, 2.45f, z), 0.07f, 0.075f);
        }
        // Boards of the loft above, seen between the beams.
        for (float x = 6.55f; x < 11.8f; x += 0.92f)
            Box(m, 1, new Vector3(x + Range(-0.1f, 0.1f), 2.585f, -2.45f), new Vector3(Range(0.18f, 0.3f), 0.025f, 1.86f));
        Add(m, "Barn_New_Frame", true, _beam, _plank);
    }

    // A horse collar with its straps on the west wall, an ox yoke on the east one.
    private static void BuildTack()
    {
        const int leather = 0, wood = 1, iron = 2, padding = 3;
        MemoryMesh m = new MemoryMesh();

        Vector3 c = new Vector3(6.16f, 1.55f, -3.95f);
        Beam(m, wood, new Vector3(6.1f, 1.85f, c.z), new Vector3(6.24f, 1.87f, c.z), 0.05f, 0.05f);
        Loop(m, leather, c, Vector3.forward, Vector3.up, 0.18f, 0.29f, 0.04f, 22, 8);
        Loop(m, padding, c + new Vector3(0.015f, -0.01f, 0f), Vector3.forward, Vector3.up, 0.13f, 0.23f, 0.022f, 20, 6);
        foreach (float side in new[] { -1f, 1f })
        {
            Tube(m, wood, 0.017f, 6, c + new Vector3(0.045f, -0.24f, side * 0.1f), c + new Vector3(0.05f, -0.02f, side * 0.2f),
                c + new Vector3(0.045f, 0.2f, side * 0.13f), c + new Vector3(0.05f, 0.33f, side * 0.15f));
            m.Torus(iron, c + new Vector3(0.068f, 0.02f, side * 0.21f), Vector3.forward, Vector3.up, 0.03f, 0.006f, 12, 5);
            Tube(m, leather, 0.012f, 5, c + new Vector3(0.05f, 0.02f, side * 0.22f), c + new Vector3(0.035f, -0.3f, side * 0.25f),
                c + new Vector3(0.02f, -0.46f, side * 0.08f), c + new Vector3(0.02f, -0.48f, 0f));
        }
        Loop(m, leather, new Vector3(6.135f, 1.5f, -4.22f), Vector3.forward, Vector3.up, 0.09f, 0.33f, 0.011f, 20, 5);
        Beam(m, wood, new Vector3(6.1f, 1.83f, -4.22f), new Vector3(6.2f, 1.84f, -4.22f), 0.035f, 0.035f);

        Vector3 y = new Vector3(11.83f, 1.75f, -4.2f);
        Vector3[] beam = new Vector3[9];
        float[] radius = new float[9];
        float[] rise = { 0.035f, -0.025f, -0.045f, 0f, 0.035f, 0f, -0.045f, -0.025f, 0.035f };
        for (int i = 0; i < 9; i++)
        {
            beam[i] = y + new Vector3(0f, rise[i], -0.55f + i * 0.1375f);
            radius[i] = i == 0 || i == 8 ? 0.035f : 0.055f;
        }
        m.Tube(wood, beam, radius, 8);
        foreach (float z in new[] { -0.3f, 0.3f })
            Tube(m, wood, 0.016f, 6, y + new Vector3(0f, -0.04f, z - 0.11f), y + new Vector3(0f, -0.27f, z - 0.1f), y + new Vector3(0f, -0.35f, z),
                y + new Vector3(0f, -0.27f, z + 0.1f), y + new Vector3(0f, -0.04f, z + 0.11f));
        foreach (float z in new[] { -0.45f, 0.45f })
            Beam(m, wood, new Vector3(11.9f, 1.68f, y.z + z), new Vector3(11.8f, 1.69f, y.z + z), 0.045f, 0.045f);
        m.Torus(iron, y + new Vector3(-0.02f, -0.085f, 0f), Vector3.forward, Vector3.up, 0.045f, 0.008f, 14, 6);

        Add(m, "Barn_New_Tack", true, _leather, _beam, _iron, _twine);
    }

    private static void BuildBarnLitter()
    {
        MemoryMesh straw = new MemoryMesh();
        // x, z, radius
        Vector3[] patches =
        {
            new Vector3(7.45f, -1.75f, 0.35f), new Vector3(7.5f, -2.55f, 0.3f), new Vector3(7.45f, -3.3f, 0.36f),
            new Vector3(7.0f, -3.75f, 0.35f), new Vector3(8.55f, -2.0f, 0.28f), new Vector3(8.6f, -3.1f, 0.3f), new Vector3(8.2f, -4.05f, 0.4f),
        };
        foreach (Vector3 p in patches) Litter(straw, 0, p.x, p.x, p.y, p.y, 0.004f, p.z, 85);
        Add(straw, "Barn_New_Straw", false, _hay);

        if (_web == null) return;
        MemoryMesh web = new MemoryMesh();
        Cobweb(web, new Vector3(6.1f, 2.6f, -0.1f), Vector3.right, Vector3.back, 0.65f);
        Cobweb(web, new Vector3(11.9f, 2.6f, -4.9f), Vector3.left, Vector3.forward, 0.6f);
        Add(web, "Barn_New_Cobwebs", false, _web);
    }

    // ------------------------------------------------------------------ cellar

    // Same outer size as before, so they still close up the hiding place and rest on the floor where they are thrown.
    // They move at run time: not static.
    private static void BuildLooseStones()
    {
        for (int n = 1; n <= 13; n++)
        {
            Transform stone = Target("LooseStone_" + n);
            if (stone == null) continue;
            Vector3 half = stone.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            float thin = Mathf.Min(half.x, Mathf.Min(half.y, half.z));
            MemoryMesh m = new MemoryMesh();
            RoughBox(m, 0, Vector3.zero, half, thin * 0.5f, thin * 0.3f, 3);
            Dress(stone, m, "Barn_New_Stone_" + n, true, false, n % 3 == 2 ? _stoneDark : _stone);
        }
    }

    // Treads, stringers and a rail on the old sloping plank. The collider is still the smooth slope.
    private static void BuildStair()
    {
        Transform ramp = Target("Cellar_Ramp");
        if (ramp == null) return;
        const int tread = 0, timber = 1;
        Vector3 size = ramp.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        Vector3 bottom = _house.InverseTransformPoint(ramp.TransformPoint(new Vector3(0f, size.y * 0.5f, -size.z * 0.5f)));
        Vector3 top = _house.InverseTransformPoint(ramp.TransformPoint(new Vector3(0f, size.y * 0.5f, size.z * 0.5f)));
        Vector3 along = (top - bottom).normalized, up = new Vector3(0f, along.z, -along.y);
        float rise = top.y - bottom.y, halfWidth = size.x * 0.5f;
        MemoryMesh m = new MemoryMesh();

        int steps = Mathf.Max(1, Mathf.RoundToInt(rise / 0.18f));
        float run = (top.z - bottom.z) / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector3 c = Vector3.Lerp(bottom, top, (i + 0.5f) / steps);
            Box(m, tread, new Vector3(c.x, c.y - 0.024f, c.z), new Vector3(size.x - 0.09f, 0.048f, run * 1.06f));
        }
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 offset = Vector3.right * side * (halfWidth - 0.028f) - up * 0.08f;
            Beam(m, timber, bottom + offset, top + offset, 0.055f, 0.23f);
        }

        // A rail on the open side, only as high as the cellar ceiling allows.
        const float height = 0.85f;
        float last = Mathf.Clamp01((-0.26f - height - bottom.y) / rise);
        Vector3 edge = Vector3.left * (halfWidth - 0.03f);
        Vector3 first = Vector3.Lerp(bottom, top, 0.05f) + edge, end = Vector3.Lerp(bottom, top, last) + edge;
        foreach (float f in new[] { 0f, 0.5f, 1f })
        {
            Vector3 foot = Vector3.Lerp(first, end, f);
            Beam(m, timber, foot + Vector3.down * 0.12f, foot + Vector3.up * height, 0.055f, 0.055f);
        }
        Tube(m, timber, 0.032f, 7, first + Vector3.up * height - along * 0.09f, end + Vector3.up * height + along * 0.03f);

        // Posts under the middle, so that it does not hang in the air.
        Vector3 mid = Vector3.Lerp(bottom, top, 0.45f);
        float floor = bottom.y;
        foreach (float side in new[] { -1f, 1f })
        {
            float x = mid.x + side * (halfWidth - 0.05f);
            Beam(m, timber, new Vector3(x, floor, mid.z), new Vector3(x, mid.y - 0.2f, mid.z), 0.09f, 0.09f);
        }
        Beam(m, timber, new Vector3(mid.x - halfWidth, mid.y - 0.24f, mid.z), new Vector3(mid.x + halfWidth, mid.y - 0.24f, mid.z), 0.09f, 0.09f);

        // The ramp is turned, so the dress is set back into the house's own frame and built in plan metres.
        Transform dress = Dress(ramp, m, "Barn_New_Stair", true, true, _plank, _beam);
        dress.SetPositionAndRotation(_house.position, _house.rotation);
    }

    private static void BuildCellarBeams()
    {
        MemoryMesh m = new MemoryMesh();
        // z, east end. The northern beam stops short of the stair, where heads are high.
        foreach (Vector2 beam in new[] { new Vector2(-3.2f, 11.9f), new Vector2(-1.4f, 10.32f) })
        {
            float z = beam.x, east = beam.y;
            Beam(m, 0, new Vector3(6.1f, -0.31f, z), new Vector3(east, -0.31f, z), 0.17f, 0.19f);
            foreach (float x in new[] { 6.19f, east - 0.08f })
            {
                float inward = x < 8f ? 1f : -1f;
                Beam(m, 0, new Vector3(x, -2.7f, z), new Vector3(x, -0.4f, z), 0.11f, 0.11f);
                Beam(m, 0, new Vector3(x, -0.78f, z), new Vector3(x + inward * 0.36f, -0.4f, z), 0.065f, 0.07f);
                Box(m, 1, new Vector3(x, -2.675f, z), new Vector3(0.18f, 0.05f, 0.18f));
            }
        }
        Add(m, "Barn_New_CellarBeams", true, _beam, _stoneDark);
    }

    private static void BuildDrainAndDamp()
    {
        const float floor = -2.7f, z = -2.95f;
        MemoryMesh m = new MemoryMesh();
        Box(m, 1, new Vector3(7.24f, floor + 0.004f, z), new Vector3(2.24f, 0.006f, 0.11f));
        foreach (float side in new[] { -1f, 1f })
            for (float x = 6.13f; x < 8.3f;)
            {
                float length = Range(0.14f, 0.3f);
                RoughBox(m, 0, new Vector3(x + length * 0.5f, floor + 0.01f, z + side * 0.085f + Range(-0.008f, 0.008f)),
                    new Vector3(length * 0.48f, 0.016f, 0.032f), 0.012f, 0.008f, 1);
                x += length;
            }
        for (int i = 0; i < 5; i++) Box(m, 2, new Vector3(6.16f + i * 0.045f, floor + 0.014f, z), new Vector3(0.016f, 0.016f, 0.2f));
        foreach (float side in new[] { -0.1f, 0.1f }) Box(m, 2, new Vector3(6.25f, floor + 0.014f, z + side), new Vector3(0.22f, 0.018f, 0.018f));
        Add(m, "Barn_New_Drain", false, _stoneDark, _wet, _iron);

        MemoryMesh damp = new MemoryMesh();
        Decal(damp, 0, new Vector3(6.108f, -1.9f, -3.9f), Vector3.right, 1.4f, 1.5f);
        Decal(damp, 0, new Vector3(6.109f, -0.75f, -1.05f), Vector3.right, 1f, 1.1f);
        Decal(damp, 0, new Vector3(7.1f, -1.3f, -4.892f), Vector3.forward, 1.3f, 1.6f);
        Decal(damp, 0, new Vector3(8.3f, -2.05f, -0.108f), Vector3.back, 1.7f, 1.25f);
        Decal(damp, 0, new Vector3(11.892f, -2.1f, -4.4f), Vector3.left, 0.9f, 1.15f);
        Decal(damp, 0, new Vector3(6.55f, floor + 0.009f, z), Vector3.up, 0.95f, 0.75f);
        Add(damp, "Barn_New_Damp", false, _damp);
    }

    // Roots that have found their way in at the south-west corner, flat against both walls.
    private static void BuildRoots()
    {
        MemoryMesh m = new MemoryMesh();
        for (int i = 0; i < 8; i++)
        {
            bool south = i % 2 == 0;
            Vector3 along = south ? Vector3.right : Vector3.forward;
            Vector3 p = south ? new Vector3(6.14f + Range(0f, 0.55f), -0.2f, -4.875f) : new Vector3(6.125f, -0.2f, -4.86f + Range(0f, 0.55f));
            int length = _rng.Next(5, 9);
            float thick = Range(0.018f, 0.036f);
            Vector3[] path = new Vector3[length];
            float[] radius = new float[length];
            for (int k = 0; k < length; k++)
            {
                path[k] = p;
                radius[k] = Mathf.Lerp(thick, 0.004f, k / (length - 1f));
                p += Vector3.down * Range(0.11f, 0.25f) + along * Range(-0.07f, 0.12f);
            }
            m.Tube(0, path, radius, 6);
            for (int b = 0; b < 2; b++)
            {
                int at = _rng.Next(1, length - 1);
                Vector3 mid = path[at] + along * Range(-0.14f, 0.18f) + Vector3.down * Range(0.04f, 0.12f);
                m.Tube(0, new[] { path[at], mid, mid + along * Range(-0.08f, 0.1f) + Vector3.down * Range(0.08f, 0.2f) },
                    new[] { radius[at] * 0.6f, radius[at] * 0.4f, 0.002f }, 4);
            }
        }
        Add(m, "Barn_New_Roots", true, _rootWood);
    }

    // Trodden earth over the slab, with a few flat stones sunk into it where one walks.
    private static void BuildCellarFloor()
    {
        Transform slab = Target("Cellar_Floor");
        if (slab == null) return;
        slab.GetComponent<MeshRenderer>().sharedMaterial = _earth;
        _replaced++;

        const float floor = -2.7f;
        // x, z, half width, half depth
        Vector4[] flags =
        {
            new Vector4(8.55f, -2.15f, 0.24f, 0.17f), new Vector4(9.1f, -2.45f, 0.19f, 0.22f), new Vector4(9.72f, -2.2f, 0.25f, 0.16f),
            new Vector4(10.12f, -2.75f, 0.15f, 0.2f), new Vector4(8.75f, -3.45f, 0.21f, 0.15f), new Vector4(9.45f, -1.55f, 0.17f, 0.2f),
            new Vector4(8.1f, -1.05f, 0.22f, 0.18f), new Vector4(10.2f, -3.75f, 0.18f, 0.14f), new Vector4(9.2f, -4.3f, 0.23f, 0.17f),
        };
        MemoryMesh m = new MemoryMesh();
        foreach (Vector4 f in flags)
            m.Lump(0, new Vector3(f.x, floor - 0.001f, f.y), new Vector3(f.z, 0.017f, f.w), 0.75f, 0.01f, _rng, 6, 11);
        Add(m.BoxMap(), "Barn_New_CellarFlags", false, _stone);
    }

    // The boards of the barn and the attic: one picture two metres wide would show the same pale knot again and again.
    // Every wall gets a mesh whose planks are taken from the picture in a different, random order, and a slow layer of
    // grime whose size never lines up with the boards.
    private static void BuildBoardWalls()
    {
        Material boards = HouseBlockoutBuilder.LoadMat("Barn_Boards");
        if (boards == null) return;

        const int n = 512;
        Color[] pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float f = 0.55f * Noise(u, v, 3, 3, 41) + 0.3f * Noise(u, v, 7, 7, 42) + 0.15f * Noise(u, v, 31, 31, 43);
                float grey = Mathf.Clamp(0.5f + (f - 0.5f) * 0.75f + (Noise(u, v, 40, 3, 44) - 0.5f) * 0.22f, 0.22f, 0.72f);
                pixels[y * n + x] = new Color(grey, grey * 0.985f, grey * 0.96f, 1f);
            }
        boards.SetTexture("_DetailAlbedoMap", WriteTexture("Barn_Grime", pixels, n, false, true));
        boards.SetTextureScale("_DetailAlbedoMap", Vector2.one * 0.37f);
        boards.SetTextureOffset("_DetailAlbedoMap", new Vector2(0.13f, 0.41f));
        boards.SetFloat("_DetailAlbedoMapScale", 1f);
        boards.EnableKeyword("_DETAIL_MULX2");
        UnityEditor.EditorUtility.SetDirty(boards);

        // Where the gaps between the planks are in weathered_planks, as fractions of the picture's width.
        float[] seam = { 0.0611f, 0.1672f, 0.2795f, 0.3934f, 0.5031f, 0.616f, 0.7277f, 0.8411f, 0.9513f, 1.0611f };
        int walls = 0;
        foreach (MeshRenderer r in _house.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.sharedMaterial != boards || r.transform.localScale != Vector3.one) continue;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            // Only the plain boxes: the gables of the roof wear the same boards and have a shape of their own.
            if (!filter.sharedMesh.name.StartsWith("Box_") && !filter.sharedMesh.name.StartsWith("Barn_BoardWall")) continue;
            Vector3 size = filter.sharedMesh.bounds.size, half = size * 0.5f;
            int thin = size.x < size.z ? 0 : 2, along = 2 - thin;
            if (size.y < 0.6f || size[thin] > 0.35f) continue;

            MemoryMesh m = new MemoryMesh();
            float lift = Range(0f, 1f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 outward = Vector3.zero;
                outward[thin] = side;
                Vector3 P(float a, float y)
                {
                    Vector3 p = Vector3.zero;
                    p[thin] = side * half[thin];
                    p[along] = a;
                    p.y = y;
                    return p;
                }
                for (float from = -half[along]; from < half[along] - 0.001f;)
                {
                    int k = _rng.Next(0, seam.Length - 1);
                    float width = Mathf.Min((seam[k + 1] - seam[k]) * 2f, half[along] - from);
                    if (half[along] - from - width < 0.03f) width = half[along] - from;
                    float u0 = seam[k], u1 = seam[k] + width * 0.5f, v0 = lift, v1 = lift + size.y * 0.5f;
                    m.Quad(0, P(from, -half.y), P(from + width, -half.y), P(from + width, half.y), P(from, half.y), outward,
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                    from += width;
                }

                // The two ends, then the top and the bottom.
                Vector3 end = Vector3.zero, wide = Vector3.zero, tall = new Vector3(0f, half.y, 0f);
                end[along] = side * half[along];
                wide[thin] = half[thin];
                m.Quad(0, end - wide - tall, end + wide - tall, end + wide + tall, end - wide + tall, end,
                    new Vector2(0.2f, 0f), new Vector2(0.2f + half[thin], 0f), new Vector2(0.2f + half[thin], size.y * 0.5f), new Vector2(0.2f, size.y * 0.5f));
                Vector3 cap = new Vector3(0f, side * half.y, 0f), run = Vector3.zero;
                run[along] = half[along];
                m.Quad(0, cap - run - wide, cap + run - wide, cap + run + wide, cap - run + wide, cap,
                    new Vector2(0.2f, 0f), new Vector2(0.2f, size[along] * 0.5f), new Vector2(0.2f + half[thin], size[along] * 0.5f), new Vector2(0.2f + half[thin], 0f));
            }
            filter.sharedMesh = Save(m, "Barn_BoardWall_" + walls++);
            _replaced++;
        }
    }

    // ------------------------------------------------------------------ attic

    // The roof slopes in along both long walls: boards with gaps, rafters, a purlin and nails that came through.
    private static void BuildAtticRoof()
    {
        const int board = 0, timber = 1, iron = 2;
        MemoryMesh m = new MemoryMesh();
        foreach (float side in new[] { -1f, 1f })    // -1 south, +1 north
        {
            Vector3 low = new Vector3(0f, 4.06f, side < 0f ? 3.985f : 7.015f);
            Vector3 high = new Vector3(0f, 4.465f, side < 0f ? 4.48f : 6.52f);
            Vector3 slope = (high - low).normalized;
            Vector3 inward = new Vector3(0f, -Mathf.Abs(slope.z), -side * slope.y);
            Quaternion turn = Quaternion.LookRotation(slope, -inward);

            foreach (float f in new[] { 0.17f, 0.5f, 0.83f })
                for (float x = 2.75f; x < 8.45f;)
                {
                    float length = Mathf.Min(Range(0.9f, 2.1f), 8.55f - x);
                    m.Box(board, Vector3.Lerp(low, high, f) + Vector3.right * (x + length * 0.5f), new Vector3(length, 0.02f, 0.19f), turn, new Vector2(x, f));
                    x += length + Range(0.015f, 0.08f);
                }
            for (float x = 2.62f; x < 8.5f; x += 0.74f)
            {
                Vector3 at = new Vector3(x + Range(-0.04f, 0.04f), 0f, 0f) + inward * 0.045f;
                Beam(m, timber, low + at, high + at, 0.075f, 0.08f);
            }
            float z = side < 0f ? 4.5f : 6.5f;
            Beam(m, timber, new Vector3(2.75f, 4.405f, z), new Vector3(8.55f, 4.405f, z), 0.09f, 0.09f);
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = Vector3.Lerp(low, high, Range(0.15f, 0.9f)) + Vector3.right * Range(2.8f, 8.45f) + inward * 0.03f;
                Beam(m, iron, p - inward * 0.02f, p + inward * Range(0.02f, 0.045f), 0.007f, 0.007f);
            }
        }
        Add(m, "Barn_New_AtticRoof", false, _plank, _beam, _iron);
    }

    private static void BuildAtticThings()
    {
        const float floor = 2.84f;
        const int wood = 0, iron = 1, rope = 2;

        // A wooden hand sledge stood on end against the south wall: two runners with their horns, three pairs of knees,
        // a deck of boards and the pulling rope. Built upright in its own frame, then leaned.
        MemoryMesh sledge = new MemoryMesh();
        Vector3[] runner =
        {
            new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.7f, 0f), new Vector3(0f, 0.8f, 0.018f), new Vector3(0f, 0.865f, 0.065f), new Vector3(0f, 0.885f, 0.13f),
        };
        foreach (float x in new[] { -0.17f, 0.17f })
        {
            Vector3 side = Vector3.right * x, shoe = Vector3.back * 0.028f;
            for (int i = 0; i < runner.Length - 1; i++)
            {
                Beam(sledge, wood, side + runner[i], side + runner[i + 1], 0.032f, 0.048f);
                Beam(sledge, iron, side + runner[i] + shoe, side + runner[i + 1] + shoe * (i < 2 ? 1f : 0.5f), 0.022f, 0.008f);
            }
            foreach (float y in new[] { 0.13f, 0.4f, 0.66f }) Box(sledge, wood, new Vector3(x, y, 0.062f), new Vector3(0.036f, 0.05f, 0.085f));
        }
        foreach (float y in new[] { 0.13f, 0.4f, 0.66f }) Box(sledge, wood, new Vector3(0f, y, 0.112f), new Vector3(0.39f, 0.05f, 0.026f));
        foreach (float x in new[] { -0.115f, 0f, 0.115f }) Box(sledge, wood, new Vector3(x, 0.39f, 0.133f), new Vector3(0.095f, 0.68f, 0.018f));
        Tube(sledge, rope, 0.008f, 5, new Vector3(-0.17f, 0.86f, 0.07f), new Vector3(-0.12f, 0.7f, 0.15f), new Vector3(0f, 0.58f, 0.165f),
            new Vector3(0.12f, 0.7f, 0.15f), new Vector3(0.17f, 0.86f, 0.07f));
        MemoryMesh leaned = new MemoryMesh();
        leaned.Append(sledge, Matrix4x4.TRS(new Vector3(8.2f, floor + 0.012f, 4.29f), Quaternion.Euler(-18f, 0f, 0f), Vector3.one));
        Add(leaned, "Barn_New_Sledge", true, _furn, _iron, _twine);

        // A wooden grain shovel leaning on the east wall, its broad blade on the floor.
        MemoryMesh shovel = new MemoryMesh();
        Box(shovel, wood, new Vector3(0f, 0.165f, 0f), new Vector3(0.02f, 0.3f, 0.27f));
        foreach (float z in new[] { -0.132f, 0.132f }) Box(shovel, wood, new Vector3(-0.022f, 0.175f, z), new Vector3(0.042f, 0.28f, 0.018f));
        Box(shovel, wood, new Vector3(-0.022f, 0.322f, 0f), new Vector3(0.042f, 0.022f, 0.27f));
        Box(shovel, iron, new Vector3(0f, 0.012f, 0f), new Vector3(0.026f, 0.024f, 0.275f));
        Tube(shovel, wood, 0.019f, 7, new Vector3(-0.01f, 0.29f, 0f), new Vector3(0.002f, 0.6f, 0f), new Vector3(0f, 1.13f, 0f));
        Tube(shovel, wood, 0.017f, 6, new Vector3(0f, 1.14f, -0.065f), new Vector3(0f, 1.14f, 0.065f));
        MemoryMesh stood = new MemoryMesh();
        stood.Append(shovel, Matrix4x4.TRS(new Vector3(8.39f, floor + 0.004f, 4.68f), Quaternion.Euler(0f, 0f, -7f), Vector3.one));
        Add(stood, "Barn_New_GrainShovel", true, _furn, _iron);

        // The edge of a dust sheet hung up on the west wall.
        Vector3[,] p = new Vector3[9, 11];
        for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 10; j++)
            {
                float u = i / 8f, t = j / 10f;
                float fold = Mathf.Sin(u * Mathf.PI * 5f) * 0.028f * Mathf.Min(1f, t * 2.5f + 0.2f);
                p[i, j] = new Vector3(2.25f + fold, Mathf.Lerp(4.12f + 0.04f * Mathf.Sin(u * Mathf.PI), 3.2f + 0.09f * Mathf.Sin(u * 7f), t),
                    Mathf.Lerp(4.08f, 4.47f, u));
            }
        MemoryMesh sheet = new MemoryMesh();
        sheet.Grid(0, p, Vector3.right, 1f);
        Add(sheet, "Barn_New_AtticSheet", true, _sheet);

        // Straw and dry leaves blown in under the eaves; the middle of the floor stays clear.
        MemoryMesh litter = new MemoryMesh();
        Litter(litter, 0, 2.7f, 7.3f, 4.08f, 4.28f, floor + 0.003f, 0.12f, 170);
        Litter(litter, 0, 2.7f, 7.3f, 6.78f, 6.94f, floor + 0.003f, 0.1f, 130);
        for (int i = 0; i < 70; i++)
        {
            bool south = i % 2 == 0;
            Vector3 c = new Vector3(Range(2.4f, 7.4f), floor + Range(0.004f, 0.012f), south ? Range(4.02f, 4.35f) : Range(6.74f, 6.97f));
            float a = Range(0f, Mathf.PI * 2f);
            Vector3 x = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Range(0.022f, 0.04f), z = new Vector3(-x.z, 0f, x.x) * 0.55f;
            litter.Quad(1, c - x, c + z + Vector3.up * 0.006f, c + x, c - z, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }
        Add(litter, "Barn_New_AtticLitter", false, _hay, _leaf);
    }

    // ------------------------------------------------------------------ straw and webs

    // A thin pointed blade from a to b; "both" gives it a back face with its own vertices.
    private static void Strand(MemoryMesh m, int sub, Vector3 a, Vector3 b, float halfWidth, bool both)
    {
        Vector3 d = b - a;
        Vector3 side = Vector3.Cross(d, Vector3.up);
        if (side.sqrMagnitude < 1e-8f) side = Vector3.right;
        side = side.normalized * halfWidth;
        int i = m.Add(a - side, new Vector2(0f, 0f));
        m.Add(a + side, new Vector2(halfWidth * 2f, 0f));
        m.Add(b, new Vector2(halfWidth, d.magnitude));
        // Seen from above: clockwise in Unity is the front.
        if (Vector3.Cross(2f * side, b - a + side).y >= 0f) m.Triangle(sub, i, i + 1, i + 2);
        else m.Triangle(sub, i, i + 2, i + 1);
        if (!both) return;
        int j = m.Add(a - side, new Vector2(0f, 0f));
        m.Add(a + side, new Vector2(halfWidth * 2f, 0f));
        m.Add(b, new Vector2(halfWidth, d.magnitude));
        if (Vector3.Cross(2f * side, b - a + side).y >= 0f) m.Triangle(sub, j, j + 2, j + 1);
        else m.Triangle(sub, j, j + 1, j + 2);
    }

    // Blades lying flat within "spread" of the given rectangle.
    private static void Litter(MemoryMesh m, int sub, float x0, float x1, float z0, float z1, float y, float spread, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Range(0f, 1f)) * spread, turn = Range(0f, Mathf.PI * 2f);
            Vector3 c = new Vector3(Range(x0, x1) + Mathf.Cos(a) * r, y + Range(0f, 0.01f), Range(z0, z1) + Mathf.Sin(a) * r * (x0 < x1 ? 0.4f : 1f));
            Vector3 d = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * Range(0.05f, 0.11f);
            Strand(m, sub, c - d * 0.5f, c + d * 0.5f, 0.0042f, false);
        }
    }

    // A quarter web from a ceiling corner along both walls, seen from either side; uses the set dressing's texture.
    private static void Cobweb(MemoryMesh m, Vector3 corner, Vector3 alongA, Vector3 alongB, float size)
    {
        const int spokes = 8, rings = 4;
        Vector3 apex = corner + (alongA + alongB + Vector3.down) * 0.008f;
        for (int face = 0; face < 2; face++)
        {
            int first = m.Count;
            for (int i = 0; i <= spokes; i++)
            {
                float angle = i * Mathf.PI * 0.5f / spokes;
                Vector3 dir = alongA * Mathf.Cos(angle) + alongB * Mathf.Sin(angle);
                float reach = size * (1f - 0.2f * Mathf.Sin(angle * 2f));
                float drop = size * (0.2f + 0.2f * Mathf.Abs(Mathf.Cos(angle * 2f)));
                for (int j = 0; j <= rings; j++)
                {
                    float f = j / (float)rings;
                    m.Add(apex + dir * (reach * f) + Vector3.down * (drop * f + size * 0.1f * Mathf.Sin(f * Mathf.PI)),
                        new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * f);
                }
            }
            for (int i = 0; i < spokes; i++)
                for (int j = 0; j < rings; j++)
                {
                    int a = first + i * (rings + 1) + j, b = a + 1, c = a + rings + 1, d = c + 1;
                    if (face == 0) { m.Triangle(0, a, b, c); m.Triangle(0, b, d, c); }
                    else { m.Triangle(0, a, c, b); m.Triangle(0, b, c, d); }
                }
        }
    }
}
