using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shapes FurnitureBuilder dresses its boxes with. All in metres, centred on the old box, front toward -z.
/// "s" is the box's outer size: nothing may reach more than 5 mm past it, except brackets and hardware under a shelf.
/// </summary>
public static partial class FurnitureBuilder
{
    // ------------------------------------------------------------------ shared joinery

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // Upright boards side by side across x.
    private static void Planks(Joinery j, Surface s, float x0, float x1, float y0, float y1, float z0, float z1, int count, float gap)
    {
        float step = (x1 - x0 + gap) / count;
        for (int i = 0; i < count; i++)
            j.Board(s, V(x0 + i * step, y0, z0), V(x0 + i * step + step - gap, y1, z1), 0.004f, 1);
    }

    // A recessed panel with a raised field, to sit inside a frame whose face is at zFront.
    private static void RaisedPanel(Joinery j, Surface s, float x0, float x1, float y0, float y1, float zFront, float zBack)
    {
        float recess = zFront + 0.012f;
        j.Board(s, V(x0 - 0.008f, y0 - 0.008f, recess), V(x1 + 0.008f, y1 + 0.008f, Mathf.Min(zBack - 0.003f, recess + 0.016f)), 0.002f, 1);
        if (x1 - x0 > 0.09f && y1 - y0 > 0.09f)
            j.Field(s, x0 + 0.022f, x1 - 0.022f, y0 + 0.022f, y1 - 0.022f, recess, zFront + 0.003f, 0.018f);
    }

    // Frame and panel. "rails" holds the lower and upper edge of each rail, bottom to top; panels fill between them.
    private static void Frame(Joinery j, Surface frame, Surface panel, float x0, float x1, float zFront, float zBack, float stile, params float[] rails)
    {
        float low = rails[0], high = rails[rails.Length - 1];
        j.Board(frame, V(x0, low, zFront), V(x0 + stile, high, zBack), 0.006f, 1);
        j.Board(frame, V(x1 - stile, low, zFront), V(x1, high, zBack), 0.006f, 1);
        for (int i = 0; i < rails.Length; i += 2)
            j.Board(frame, V(x0 + stile, rails[i], zFront), V(x1 - stile, rails[i + 1], zBack), 0.004f, 0);
        for (int i = 1; i + 1 < rails.Length; i += 2)
            RaisedPanel(j, panel, x0 + stile, x1 - stile, rails[i], rails[i + 1], zFront, zBack);
    }

    private static void Knob(Joinery j, Surface s, Vector3 at, float length) =>
        j.Turned(s, at, Vector3.back, 10, Vector2.one,
            new Vector2(0.01f, 0f), new Vector2(0.008f, length * 0.35f), new Vector2(0.019f, length * 0.6f),
            new Vector2(0.018f, length * 0.85f), new Vector2(0.01f, length), new Vector2(0f, length));

    // An iron ring hanging from a boss on a face at z.
    private static void RingPull(Joinery j, float x, float y, float z, float radius)
    {
        j.Turned(j.P.Iron, V(x, y + radius, z), Vector3.back, 10, Vector2.one,
            new Vector2(0.018f, 0f), new Vector2(0.013f, 0.005f), new Vector2(0f, 0.007f));
        j.Torus(j.P.Iron, V(x, y, z - 0.004f), Vector3.right, Vector3.up, radius, 0.0038f, 18, 6);
    }

    // ------------------------------------------------------------------ doors

    // A ledged and braced village door hung at -x. The front has the bare boards, the strap hinges and a ring; the back has
    // the ledges and the latch. The outer 4 cm run inside the jambs, so nothing that matters may sit there.
    private static void DoorLeaf(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        const float front = -0.024f, back = 0.014f;
        const float middle = -0.22f, half = 0.075f;   // the ledge that carries the latch, about 1.1 m up
        float[] ledges = { -hh + 0.32f, middle, hh - 0.32f };
        float[] share = { 0.170f, 0.182f, 0.152f, 0.176f, 0.158f, 0.162f };

        j.Board(j.P.Shadow, V(-hw + 0.01f, -hh + 0.016f, -0.006f), V(hw - 0.01f, hh - 0.01f, 0f), 0f);   // no seeing through the joints
        float x = -hw;
        foreach (float part in share)
        {
            float wide = part * s.x, proud = j.Random(-0.003f, 0.003f), centre = x + wide * 0.5f;
            j.Board(j.P.DoorPlank, V(x + 0.0018f, -hh + j.Random(0f, 0.014f), front + proud), V(x + wide - 0.0018f, hh, back), 0.0055f, 1);
            foreach (float y in ledges)
                foreach (float up in new[] { -0.04f, 0.04f })
                {
                    Vector3 nail = V(centre + j.Random(-0.03f, 0.03f), y + up + j.Random(-0.008f, 0.008f), front + proud);
                    j.Stud(j.P.Iron, nail, Vector3.back, 0.0085f, 0.004f);
                    if (up > 0f) j.Stud(j.P.Iron, V(nail.x, nail.y - 0.04f, hd - 0.003f), Vector3.forward, 0.007f, 0.003f);
                }
            x += wide;
        }

        // ---- back: three ledges and two braces that carry the weight down to the hinges
        foreach (float y in ledges)
            j.Board(j.P.Dark, V(-hw + 0.06f, y - half, back - 0.002f), V(hw - 0.06f, y + half, hd - 0.003f), 0.007f, 0);
        Brace(j, V(-hw + 0.15f, ledges[0] + 0.05f, back), V(hw - 0.17f, middle - 0.05f, hd - 0.009f));
        Brace(j, V(-hw + 0.15f, middle + 0.05f, back), V(hw - 0.17f, ledges[2] - 0.05f, hd - 0.009f));

        // ---- front: long strap hinges with a round end, riveted on
        float strap = front - 0.010f;
        foreach (float y in new[] { ledges[0], ledges[2] })
        {
            float tip = 0.13f + j.Random(-0.02f, 0.02f);
            j.Board(j.P.Iron, V(-hw + 0.05f, y - 0.026f, strap), V(-hw * 0.35f, y + 0.026f, front), 0.0025f, 0);
            j.Board(j.P.Iron, V(-hw * 0.35f, y - 0.018f, strap + 0.001f), V(tip, y + 0.018f, front), 0.0025f, 0);
            j.Turned(j.P.Iron, V(tip + 0.012f, y, front), Vector3.back, 12, Vector2.one,
                new Vector2(0.034f, 0f), new Vector2(0.034f, 0.006f), new Vector2(0.028f, 0.009f), new Vector2(0f, 0.009f));
            foreach (float at in new[] { -hw + 0.11f, -hw + 0.24f, -hw * 0.35f + 0.05f, tip + 0.012f })
                j.Stud(j.P.Iron, V(at, y, strap), Vector3.back, 0.011f, 0.006f);
            j.Turned(j.P.Iron, V(-hw + 0.062f, y - 0.06f, front - 0.012f), Vector3.up, 10, Vector2.one,
                new Vector2(0f, 0f), new Vector2(0.015f, 0f), new Vector2(0.015f, 0f), new Vector2(0.015f, 0.12f), new Vector2(0.015f, 0.12f), new Vector2(0f, 0.12f));
        }

        // ---- front: a ring on a plate, with the keyhole under it
        float hx = hw - 0.145f, plate = front - 0.009f;
        j.Board(j.P.Plate, V(hx - 0.036f, middle - 0.135f, plate), V(hx + 0.036f, middle + 0.105f, front), 0.003f, 1);
        foreach (float side in new[] { -0.024f, 0.024f })
            foreach (float y in new[] { middle - 0.122f, middle + 0.092f })
                j.Stud(j.P.Iron, V(hx + side, y, plate), Vector3.back, 0.0065f, 0.004f);
        j.Turned(j.P.Iron, V(hx, middle + 0.045f, plate), Vector3.back, 10, Vector2.one,
            new Vector2(0.021f, 0f), new Vector2(0.015f, 0.008f), new Vector2(0.010f, 0.022f), new Vector2(0f, 0.024f));
        j.Torus(j.P.Iron, V(hx, middle - 0.003f, plate - 0.013f), Vector3.right, V(0f, 0.985f, -0.17f), 0.047f, 0.0062f, 22, 8);
        j.Stud(j.P.Shadow, V(hx, middle - 0.085f, plate), Vector3.back, 0.0085f, 0.0008f);
        j.Board(j.P.Shadow, V(hx - 0.0035f, middle - 0.112f, plate - 0.0008f), V(hx + 0.0035f, middle - 0.085f, plate + 0.002f), 0f);

        // ---- back: the latch bar in its keeper, and a bow to pull by
        float face = hd - 0.003f, pull = hx - 0.30f;
        j.Board(j.P.Iron, V(hx - 0.17f, middle + 0.012f, face), V(hw - 0.05f, middle + 0.036f, face + 0.009f), 0.002f, 0);
        j.Stud(j.P.Iron, V(hx - 0.155f, middle + 0.024f, face + 0.009f), Vector3.forward, 0.010f, 0.005f);
        foreach (float y in new[] { middle - 0.002f, middle + 0.040f })
            j.Board(j.P.Iron, V(hx + 0.012f, y, face), V(hx + 0.030f, y + 0.010f, face + 0.018f), 0.002f, 0);
        j.Board(j.P.Iron, V(hx + 0.012f, middle - 0.002f, face + 0.013f), V(hx + 0.030f, middle + 0.050f, face + 0.018f), 0.002f, 1);
        j.Tube(j.P.Iron, 0.0075f, 8, V(pull, middle - 0.058f, face), V(pull, middle - 0.054f, face + 0.034f), V(pull, middle - 0.030f, face + 0.048f),
            V(pull, middle + 0.030f, face + 0.048f), V(pull, middle + 0.054f, face + 0.034f), V(pull, middle + 0.058f, face));
        j.Stud(j.P.Shadow, V(hx, middle - 0.045f, face), Vector3.forward, 0.009f, 0.0008f);
    }

    // A slanting board from one corner to the other; its ends disappear under the ledges.
    private static void Brace(Joinery j, Vector3 from, Vector3 to)
    {
        Vector3 centre = (from + to) * 0.5f;
        float dx = to.x - from.x, dy = to.y - from.y, half = Mathf.Sqrt(dx * dx + dy * dy) * 0.5f;
        j.Push(centre, Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg));
        j.Board(j.P.Dark, V(centre.x - half, centre.y - 0.058f, from.z), V(centre.x + half, centre.y + 0.058f, to.z), 0.006f, 0);
        j.Pop();
    }

    // A board sawn to a hollow curve, holding a shelf from the wall behind it (+z).
    private static void SawnBracket(Joinery j, Surface s, float x, float under, float zFront, float zWall, float drop, float thickness)
    {
        var outline = new List<Vector2>   // (z, y), anticlockwise seen from the right
        {
            new Vector2(zWall, under), new Vector2(zFront, under), new Vector2(zFront, under - 0.022f),
        };
        Vector2 from = outline[2], bend = new Vector2(zWall - 0.035f, under - 0.035f), to = new Vector2(zWall - 0.035f, under - drop);
        for (int i = 1; i <= 7; i++)
        {
            float t = i / 7f;
            outline.Add(Vector2.Lerp(Vector2.Lerp(from, bend, t), Vector2.Lerp(bend, to, t), t));
        }
        outline.Add(new Vector2(zWall, under - drop));

        float left = x - thickness * 0.5f, right = x + thickness * 0.5f;
        for (int i = 0; i < outline.Count; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
            j.Quad(s, V(left, a.y, a.x), V(right, a.y, a.x), V(right, b.y, b.x), V(left, b.y, b.x), V(0f, a.x - b.x, b.y - a.y));
            if (i == 0 || i == outline.Count - 1) continue;
            j.Triangle(s, V(left, outline[0].y, outline[0].x), V(left, a.y, a.x), V(left, b.y, b.x), Vector3.left);
            j.Triangle(s, V(right, outline[0].y, outline[0].x), V(right, a.y, a.x), V(right, b.y, b.x), Vector3.right);
        }
    }

    // ------------------------------------------------------------------ kitchen

    private static void Counter(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float under = hh - 0.06f, third = s.z / 3f, face = -hd + 0.048f, foot = -hh + 0.1f;

        j.WornBoard(j.P.Worktop, -hw, hw, under, hh, -hd, -hd + third - 0.002f, 0.02f, 0.004f);
        j.Board(j.P.Worktop, V(-hw, under, -hd + third + 0.002f), V(hw, hh, -hd + third * 2f - 0.002f), 0.005f, 0);
        j.Board(j.P.Worktop, V(-hw, under, -hd + third * 2f + 0.002f), V(hw, hh, hd), 0.005f, 0);

        float boardDepth = (hd - face) / 3f;
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 3; i++)
                j.Board(j.P.Oak, V(side * (hw - 0.045f), -hh, face + i * boardDepth), V(side * (hw - 0.02f), under, face + (i + 1) * boardDepth - 0.003f), 0.004f, 1);
        j.Board(j.P.Shadow, V(-hw + 0.045f, foot, face + 0.022f), V(hw - 0.045f, under, hd), 0f);
        j.Board(j.P.Shade, V(-hw + 0.045f, -hh, face + 0.07f), V(hw - 0.045f, foot, face + 0.09f), 0.004f, 0);

        const float end = 0.07f, mullion = 0.055f;
        float left = -hw + 0.02f, width = (s.x - 0.04f - end * 2f - mullion * 2f) / 3f;
        float low = foot + 0.055f, high = under - 0.05f;
        j.Board(j.P.Oak, V(left, foot, face), V(hw - 0.02f, low, face + 0.022f), 0.005f, 0);
        j.Board(j.P.Oak, V(left, high, face), V(hw - 0.02f, under, face + 0.022f), 0.005f, 0);
        j.Board(j.P.Oak, V(left, low, face), V(left + end, high, face + 0.022f), 0.004f, 1);
        j.Board(j.P.Oak, V(hw - 0.02f - end, low, face), V(hw - 0.02f, high, face + 0.022f), 0.004f, 1);

        for (int i = 0; i < 3; i++)
        {
            float x0 = left + end + i * (width + mullion), x1 = x0 + width;
            if (i < 2) j.Board(j.P.Oak, V(x1, low, face), V(x1 + mullion, high, face + 0.022f), 0.004f, 1);

            // The last door has lost a hinge screw and sags from the one that holds.
            bool crooked = i == 2;
            if (crooked) j.Push(V(x1 + 0.012f, high + 0.012f, face - 0.01f), Quaternion.Euler(0f, 0f, 2.4f));
            float bottom = low - 0.012f, top = high + 0.012f;
            Frame(j, j.P.Oak, j.P.Panel, x0 - 0.012f, x1 + 0.012f, face - 0.019f, face - 0.001f, 0.065f,
                bottom, bottom + 0.07f, top - 0.065f, top);
            Knob(j, j.P.Dark, V(i == 0 ? x1 - 0.022f : x0 + 0.022f, (bottom + top) * 0.5f + 0.08f, face - 0.019f), 0.032f);
            if (crooked) j.Pop();
        }
    }

    private static void CabinetTop(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.WornBoard(j.P.Dark, -hw, hw, hh - 0.028f, hh, -hd, hd, 0.012f, 0.001f);
        j.Board(j.P.Oak, V(-hw + 0.012f, hh - 0.046f, -hd + 0.012f), V(hw - 0.012f, hh - 0.028f, hd), 0.007f, 0);
        j.Board(j.P.Dark, V(-hw + 0.025f, -hh, -hd + 0.025f), V(hw - 0.025f, hh - 0.046f, hd), 0.005f, 0);
    }

    private static void CabinetBottom(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.Board(j.P.Dark, V(-hw, hh - 0.03f, -hd), V(hw, hh, hd), 0.007f, 0);
        j.Board(j.P.Panel, V(-hw + 0.02f, -hh, -hd + 0.025f), V(hw - 0.02f, hh - 0.03f, hd), 0.005f, 0);
    }

    private static void CabinetBack(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Planks(j, j.P.Oak, -hw, hw, -hh, hh, -hd, hd - 0.012f, 8, 0.004f);
        j.Board(j.P.Shade, V(-hw, -hh, hd - 0.012f), V(hw, hh, hd), 0.002f, 1);
    }

    private static void CabinetSide(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Frame(j, j.P.Dark, j.P.Panel, -hw, hw, -hd, hd, 0.075f, -hh, -hh + 0.09f, hh - 0.075f, hh);
    }

    // The ring pulls lie within the thickness of the front, so the drawer closes as before.
    private static void DrawerFront(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float ground = -hd + 0.018f, face = -hd + 0.01f, rim = 0.028f;
        j.Board(j.P.Dark, V(-hw, -hh, ground), V(hw, hh, hd), 0.006f, 0);
        j.Board(j.P.Oak, V(-hw, hh - rim, face - 0.002f), V(hw, hh, ground), 0.005f, 0);
        j.Board(j.P.Oak, V(-hw, -hh, face - 0.002f), V(hw, -hh + rim, ground), 0.005f, 0);
        j.Board(j.P.Oak, V(-hw, -hh + rim, face - 0.002f), V(-hw + rim, hh - rim, ground), 0.005f, 1);
        j.Board(j.P.Oak, V(hw - rim, -hh + rim, face - 0.002f), V(hw, hh - rim, ground), 0.005f, 1);
        j.Field(j.P.Panel, -hw + 0.05f, hw - 0.05f, -hh + 0.048f, hh - 0.048f, ground, face, 0.02f);
        RingPull(j, -s.x * 0.24f, -0.018f, face, 0.03f);
        RingPull(j, s.x * 0.24f, -0.018f, face, 0.03f);
    }

    private static void DrawerTray(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f, third = s.z / 3f;
        for (int i = 0; i < 3; i++)
            j.Board(j.P.Oak, V(-hw, -hh, -hd + i * third), V(hw, hh, -hd + (i + 1) * third - (i < 2 ? 0.004f : 0f)), 0.004f, 0);
    }

    // ------------------------------------------------------------------ wardrobe

    private static void WardrobeDoorLeft(Joinery j, Vector3 s) => WardrobeDoor(j, s, 1f);

    private static void WardrobeDoorRight(Joinery j, Vector3 s) => WardrobeDoor(j, s, -1f);

    // "hinge" is the side (+1 or -1 along x) the leaf is hung on.
    private static void WardrobeDoor(Joinery j, Vector3 s, float hinge)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float face = -hd + 0.005f;
        const float stile = 0.082f, gap = 0.014f;
        float x0 = -hw + stile, x1 = hw - stile, middle = -0.12f;

        j.Board(j.P.Dark, V(-hw, -hh, face), V(x0, hh, hd), 0.007f, 1);
        j.Board(j.P.Dark, V(x1, -hh, face), V(hw, hh, hd), 0.007f, 1);
        j.Board(j.P.Dark, V(x0, -hh, face), V(x1, -hh + 0.15f, hd), 0.005f, 0);
        j.Board(j.P.Dark, V(x0, middle - 0.055f, face), V(x1, middle + 0.055f, hd), 0.005f, 0);
        j.Board(j.P.Dark, V(x0, hh - 0.11f, face), V(x1, hh, hd), 0.005f, 0);

        float back = hd - 0.012f, recess = face + 0.012f;
        Planks(j, j.P.Panel, x0 - 0.008f, x1 + 0.008f, -hh + 0.142f, middle - 0.047f, recess, back, 2, 0.004f);

        // Upper panel: solid above and below, and between them four boards with three narrow slits.
        float low = middle + 0.047f, high = hh - 0.102f, slitLow = 0.12f, slitHigh = 0.72f;
        Planks(j, j.P.Panel, x0 - 0.008f, x1 + 0.008f, low, slitLow, recess, back, 2, 0.004f);
        Planks(j, j.P.Panel, x0 - 0.008f, x1 + 0.008f, slitHigh, high, recess, back, 2, 0.004f);
        Planks(j, j.P.Panel, x0 - 0.008f, x1 + 0.008f, slitLow, slitHigh, recess, back, 4, gap);

        float edge = hinge * hw;
        foreach (float y in new[] { -hh + 0.36f, hh - 0.36f })
        {
            j.Board(j.P.Iron, V(edge, y - 0.019f, -hd + 0.002f), V(edge - hinge * 0.2f, y + 0.019f, face), 0.0015f, 0);
            for (int i = 0; i < 3; i++)
                j.Stud(j.P.Iron, V(edge - hinge * (0.035f + i * 0.068f), y, -hd + 0.002f), Vector3.back, 0.008f, 0.004f);
            j.Turned(j.P.Iron, V(edge - hinge * 0.009f, y - 0.05f, face), Vector3.up, 8, Vector2.one,
                new Vector2(0f, 0f), new Vector2(0.009f, 0f), new Vector2(0.009f, 0f), new Vector2(0.009f, 0.1f), new Vector2(0.009f, 0.1f), new Vector2(0f, 0.1f));
        }
        RingPull(j, -hinge * (hw - 0.04f), middle - 0.014f, face, 0.022f);
    }

    private static void WardrobeSide(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Frame(j, j.P.Dark, j.P.Panel, -hw, hw, -hd, hd, 0.09f, -hh, -hh + 0.18f, -0.19f, -0.08f, hh - 0.11f, hh);
    }

    private static void WardrobeBack(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Planks(j, j.P.Oak, -hw, hw, -hh, hh, -hd, hd - 0.014f, 9, 0.004f);
        j.Board(j.P.Shade, V(-hw, -hh, hd - 0.014f), V(hw, hh, hd), 0.002f, 1);
    }

    private static void Cornice(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.Board(j.P.Dark, V(-hw, hh - 0.024f, -hd), V(hw, hh, hd), 0.009f, 0);
        j.Board(j.P.Oak, V(-hw + 0.014f, hh - 0.044f, -hd + 0.014f), V(hw - 0.014f, hh - 0.024f, hd - 0.014f), 0.009f, 0);
        j.Board(j.P.Dark, V(-hw + 0.03f, -hh, -hd + 0.03f), V(hw - 0.03f, hh - 0.044f, hd - 0.03f), 0.004f, 0);
    }

    // The fixed head of the middle post, above the gap the hidden player looks through.
    private static void MullionHead(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float ground = -hd + 0.012f;
        j.Board(j.P.Dark, V(-hw, -hh, ground), V(hw, hh, hd), 0.006f, 0);
        j.Board(j.P.Oak, V(-hw, -hh, -hd + 0.002f), V(hw, -hh + 0.03f, ground), 0.006f, 0);
        j.Field(j.P.Panel, -hw + 0.025f, hw - 0.025f, -hh + 0.05f, hh - 0.025f, ground, -hd + 0.005f, 0.016f);
        j.Push(Vector3.zero, Quaternion.Euler(0f, 0f, 45f));
        j.Field(j.P.Oak, -0.045f, 0.045f, -0.045f, 0.045f, -hd + 0.005f, -hd, 0.02f);
        j.Pop();
    }

    private static void MullionFoot(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Frame(j, j.P.Dark, j.P.Panel, -hw, hw, -hd + 0.002f, hd, 0.055f, -hh + 0.036f, -hh + 0.16f, hh - 0.085f, hh);
        // The plinth under both doors: it is as wide as the space between the sides.
        j.Board(j.P.Dark, V(-0.69f, -hh, -hd + 0.006f), V(0.69f, -hh + 0.034f, hd - 0.006f), 0.006f, 0);
    }

    // ------------------------------------------------------------------ beds and divan

    // A stitched tick full of straw: striped, piped round the edges and tufted.
    private static void Mattress(Joinery j, float hw, float bottom, float top, float hd)
    {
        const float soft = 0.045f;
        j.Board(j.P.Ticking, V(-hw, bottom, -hd), V(hw, top, hd), soft, 2);

        for (float z = -hd + 0.09f; z < hd - 0.09f; z += 0.115f)
            foreach (float side in new[] { -1f, 1f })
                j.Board(j.P.Stripe, V(side * (hw - 0.001f), bottom + soft, z), V(side * (hw + 0.0015f), top - soft, z + 0.018f), 0f);
        for (int i = 0; i < 5; i++)
        {
            float x = Mathf.Lerp(-hw + 0.12f, hw - 0.12f, i / 4f);
            j.Board(j.P.Stripe, V(x - 0.009f, top - 0.001f, -hd + soft), V(x + 0.009f, top + 0.0015f, hd - soft), 0f);
        }

        float px = hw - soft * 0.5f, pz = hd - soft * 0.5f;
        foreach (float y in new[] { top - soft * 0.5f, bottom + soft * 0.5f })
            j.Tube(j.P.Ticking, 0.008f, 6, V(-px, y, -pz), V(-px, y, 0f), V(-px, y, pz), V(0f, y, pz),
                V(px, y, pz), V(px, y, 0f), V(px, y, -pz), V(0f, y, -pz), V(-px, y, -pz));

        for (float z = -hd + 0.25f; z < hd - 0.2f; z += 0.36f)
            for (int i = 0; i < 4; i++)
                j.Stud(j.P.Stripe, V(Mathf.Lerp(-hw + 0.21f, hw - 0.21f, i / 3f), top, z), Vector3.up, 0.011f, 0.0025f);
    }

    private static void StrawMattress(Joinery j, Vector3 s) => Mattress(j, s.x * 0.5f, -s.y * 0.5f, s.y * 0.5f, s.z * 0.5f);

    // Head at +z. The mattress is at the top of the box, so posts and boards end at its level.
    private static void Bed(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float px = hw - 0.045f, pz = hd - 0.045f, high = s.y;

        foreach (float x in new[] { -px, px })
            foreach (float z in new[] { -pz, pz })
                j.Turned(j.P.Dark, V(x, -hh, z), Vector3.up, 12, Vector2.one,
                    new Vector2(0f, 0f), new Vector2(0.028f, 0f), new Vector2(0.035f, 0.03f), new Vector2(0.027f, 0.06f), new Vector2(0.043f, 0.09f),
                    new Vector2(0.043f, 0.36f), new Vector2(0.028f, 0.39f), new Vector2(0.044f, 0.43f), new Vector2(0.029f, 0.47f), new Vector2(0.042f, 0.52f),
                    new Vector2(0.042f, high - 0.055f), new Vector2(0.03f, high - 0.035f), new Vector2(0.042f, high - 0.016f), new Vector2(0.024f, high),
                    new Vector2(0f, high));

        foreach (float x in new[] { -px, px })
            j.Board(j.P.Oak, V(x - 0.02f, -hh + 0.25f, -pz), V(x + 0.02f, -hh + 0.4f, pz), 0.008f, 2);

        j.Board(j.P.Oak, V(-px, -hh + 0.2f, pz - 0.018f), V(px, hh - 0.012f, pz + 0.018f), 0.008f, 0);
        j.Board(j.P.Oak, V(-px, -hh + 0.2f, -pz - 0.016f), V(px, hh - 0.09f, -pz + 0.016f), 0.006f, 0);
        j.Board(j.P.Dark, V(-px, hh - 0.09f, -pz - 0.028f), V(px, hh - 0.048f, -pz + 0.028f), 0.012f, 0);
        foreach (float side in new[] { -1f, 1f })
        {
            float a = side * 0.035f, b = side * (px - 0.09f);
            j.Field(j.P.Panel, Mathf.Min(a, b), Mathf.Max(a, b), -hh + 0.25f, hh - 0.13f, -pz - 0.016f, -pz - 0.028f, 0.02f);
        }

        float mattressX = hw - 0.012f, mattressZ = hd - 0.085f, mattressLow = -hh + 0.385f;
        Mattress(j, mattressX, mattressLow, hh, mattressZ);

        // Straw working out of the seam along both sides.
        for (int i = 0; i < 56; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f, z = j.Random(-mattressZ + 0.05f, mattressZ - 0.05f), y = mattressLow + j.Random(0.015f, 0.04f);
            j.Tube(j.P.Straw, 0.0016f, 3, V(side * (hw - 0.04f), y, z),
                V(side * (hw - j.Random(0f, 0.008f)), y - j.Random(0.005f, 0.04f), z + j.Random(-0.04f, 0.04f)));
        }

        // A valance to the floor on all sides: what hides under the bed must stay hidden.
        float vx = hw - 0.055f, vz = hd - 0.055f, hem = -hh + 0.012f, head = -hh + 0.27f;
        Valance(j, V(-vx, 0f, -pz), V(-vx, 0f, pz), hem, head, Vector3.left);
        Valance(j, V(vx, 0f, -pz), V(vx, 0f, pz), hem, head, Vector3.right);
        Valance(j, V(-px, 0f, -vz), V(px, 0f, -vz), hem, head, Vector3.back);
        Valance(j, V(-px, 0f, vz), V(px, 0f, vz), hem, head, Vector3.forward);
    }

    private static void Valance(Joinery j, Vector3 from, Vector3 to, float low, float high, Vector3 outward)
    {
        int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / 0.045f);
        var cloth = new Vector3[steps + 1, 3];
        for (int i = 0; i <= steps; i++)
        {
            Vector3 spot = Vector3.Lerp(from, to, i / (float)steps);
            float fold = Mathf.Sin(i * 1.55f) * 0.011f + Mathf.Sin(i * 0.53f) * 0.005f;
            cloth[i, 0] = spot + Vector3.up * high;
            cloth[i, 1] = spot + Vector3.up * ((low + high) * 0.5f) + outward * (fold * 0.7f);
            cloth[i, 2] = spot + Vector3.up * low + outward * fold;
        }
        j.Sheet(j.P.Valance, cloth, outward);
    }

    // A stuffed cushion: two swelling faces over an outline with soft corners, joined by a narrow band and piped.
    // "u" and "v" are its half sides, "n" the way it swells; "thick" and "seam" are half thicknesses.
    private static void Pillow(Joinery j, Surface s, Vector3 centre, Vector3 u, Vector3 v, Vector3 n, float thick, float seam)
    {
        const int across = 14, down = 10;
        Vector3 Point(float a, float b, float face)
        {
            float a4 = a * a * a * a, b4 = b * b * b * b;
            float swell = Mathf.Pow(Mathf.Max(0f, (1f - a4) * (1f - b4)), 0.4f);
            float sag = 1f - 0.12f * Mathf.Max(0f, 1f - 3f * (a * a + b * b));   // sat on for years
            return centre + u * (a * (1f - 0.05f * b4)) + v * (b * (1f - 0.08f * a4)) + n * (face * (seam + (thick - seam) * swell * sag));
        }

        foreach (float face in new[] { -1f, 1f })
        {
            var skin = new Vector3[across + 1, down + 1];
            for (int i = 0; i <= across; i++)
                for (int k = 0; k <= down; k++) skin[i, k] = Point(i / (float)across * 2f - 1f, k / (float)down * 2f - 1f, face);
            j.Sheet(s, skin, n * face);
        }
        foreach (float edge in new[] { -1f, 1f })
        {
            var long0 = new Vector3[across + 1, 2];
            for (int i = 0; i <= across; i++)
                for (int k = 0; k < 2; k++) long0[i, k] = Point(i / (float)across * 2f - 1f, edge, k * 2f - 1f);
            j.Sheet(s, long0, v * edge);
            var short0 = new Vector3[down + 1, 2];
            for (int i = 0; i <= down; i++)
                for (int k = 0; k < 2; k++) short0[i, k] = Point(edge, i / (float)down * 2f - 1f, k * 2f - 1f);
            j.Sheet(s, short0, u * edge);
        }

        foreach (float face in new[] { -1f, 1f })
        {
            var piping = new List<Vector3>();
            for (int i = 0; i < across; i++) piping.Add(Point(i / (float)across * 2f - 1f, -1f, face));
            for (int i = 0; i < down; i++) piping.Add(Point(1f, i / (float)down * 2f - 1f, face));
            for (int i = 0; i < across; i++) piping.Add(Point(1f - i / (float)across * 2f, 1f, face));
            for (int i = 0; i <= down; i++) piping.Add(Point(-1f, 1f - i / (float)down * 2f, face));
            j.Tube(s, 0.0042f, 4, piping.ToArray());
        }
    }

    // Three seat cushions along the sedir.
    private static void SedirCushions(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f, third = s.x / 3f;
        for (int i = 0; i < 3; i++)
            Pillow(j, j.P.SedirCloth, V(-hw + third * (i + 0.5f), j.Random(-0.004f, 0f), 0f), V(third * 0.5f - 0.004f, 0f, 0f),
                V(0f, 0f, hd - 0.004f), Vector3.up, hh, hh * 0.5f);
    }

    // And three to lean against, not quite straight.
    private static void SedirPillows(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f, third = s.x / 3f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 centre = V(-hw + third * (i + 0.5f), j.Random(-0.012f, -0.006f), 0f);
            j.Push(centre, Quaternion.Euler(0f, 0f, j.Random(-2.2f, 2.2f)));
            Pillow(j, j.P.SedirCloth, centre, V(third * 0.5f - 0.014f, 0f, 0f), V(0f, hh - 0.03f, 0f), Vector3.back, hd - 0.005f, 0.014f);
            j.Pop();
        }
    }

    // A sini: a hammered copper tray on a folding wooden stand. The box is the tray's part of it; the stand's legs
    // go on below it to the floor, as far again as the box is high.
    private static void SiniStand(Joinery j, Vector3 s)
    {
        float r = s.x * 0.5f, hh = s.y * 0.5f, floor = -hh - s.y * 0.5f, under = hh - 0.03f;

        j.Turned(j.P.SiniCopper, V(0f, under, 0f), Vector3.up, 48, Vector2.one,
            new Vector2(0f, 0f), new Vector2(r - 0.028f, 0f), new Vector2(r - 0.008f, 0.012f), new Vector2(r, 0.028f),
            new Vector2(r - 0.004f, 0.03f), new Vector2(r - 0.013f, 0.027f), new Vector2(r - 0.032f, 0.016f), new Vector2(0f, 0.016f));
        foreach (float ring in new[] { r * 0.72f, r * 0.34f })
            j.Torus(j.P.SiniCopper, V(0f, under + 0.016f, 0f), Vector3.right, Vector3.forward, ring, 0.0028f, 48, 5);

        const float wide = 0.046f, thick = 0.022f;
        float top = under - 0.018f, cross = Mathf.Lerp(floor, top, 0.535f);
        foreach (float side in new[] { -1f, 1f })
        {
            float z = 0.2f * side, inner = 0.17f * side;
            Slat(j, j.P.Dark, V(-0.23f, floor + 0.008f, z), V(0.2f, top, z), wide, thick);
            Slat(j, j.P.Dark, V(0.23f, floor + 0.008f, inner), V(-0.2f, top, inner), wide, thick);
        }
        // The rails that carry the tray and stand on the floor, and the pin the two halves turn on.
        j.Board(j.P.Dark, V(0.175f, top - 0.012f, -0.225f), V(0.225f, under, 0.225f), 0.006f, 2);
        j.Board(j.P.Dark, V(-0.225f, top - 0.012f, -0.195f), V(-0.175f, under, 0.195f), 0.006f, 2);
        j.Board(j.P.Dark, V(-0.255f, floor, -0.225f), V(-0.205f, floor + 0.022f, 0.225f), 0.006f, 2);
        j.Board(j.P.Dark, V(0.205f, floor, -0.195f), V(0.255f, floor + 0.022f, 0.195f), 0.006f, 2);
        j.Tube(j.P.Iron, 0.007f, 6, V(0f, cross, -0.215f), V(0f, cross, 0.215f));
    }

    // A flat bar from "a" to "b", its wide face in the plane they share with the vertical.
    private static void Slat(Joinery j, Surface s, Vector3 a, Vector3 b, float wide, float thick)
    {
        Vector3 middle = (a + b) * 0.5f, half = V(wide * 0.5f, (b - a).magnitude * 0.5f, thick * 0.5f);
        j.Push(middle, Quaternion.FromToRotation(Vector3.up, b - a));
        j.Board(s, middle - half, middle + half, 0.006f, 1);
        j.Pop();
    }

    private static void Sedir(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float under = hh - 0.05f, foot = -hh + 0.07f, face = -hd + 0.025f;

        j.WornBoard(j.P.Oak, -hw, hw, under, hh, -hd, -0.002f, 0.016f, 0.004f);
        j.Board(j.P.Oak, V(-hw, under, 0.002f), V(hw, hh, hd), 0.005f, 0);
        j.Board(j.P.Shade, V(-hw + 0.01f, -hh, -hd + 0.012f), V(hw - 0.01f, foot, hd), 0.008f, 0);
        j.Board(j.P.Shadow, V(-hw + 0.035f, foot, face + 0.035f), V(hw - 0.035f, under, hd), 0f);

        const int bays = 4;
        const float stile = 0.085f;
        float left = -hw + 0.01f, width = (s.x - 0.02f - stile * (bays + 1)) / bays;
        j.Board(j.P.Dark, V(left, foot, face), V(hw - 0.01f, foot + 0.05f, face + 0.025f), 0.006f, 0);
        j.Board(j.P.Dark, V(left, under - 0.05f, face), V(hw - 0.01f, under, face + 0.025f), 0.006f, 0);
        for (int i = 0; i <= bays; i++)
        {
            float x = left + i * (width + stile);
            j.Board(j.P.Dark, V(x, foot + 0.05f, face), V(x + stile, under - 0.05f, face + 0.025f), 0.006f, 1);
            if (i == bays) break;
            Planks(j, j.P.Panel, x + stile - 0.008f, x + stile + width + 0.008f, foot + 0.042f, under - 0.042f, face + 0.013f, face + 0.032f, 3, 0.003f);
            Rosette(j, V(x + stile + width * 0.5f, (foot + under) * 0.5f, face + 0.013f));
        }

        float depth = (hd - face) / 4f;
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 4; i++)
                j.Board(j.P.Oak, V(side * (hw - 0.035f), foot, face + i * depth), V(side * (hw - 0.01f), under, face + (i + 1) * depth - 0.003f), 0.004f, 1);
    }

    // Carved: a ring, eight petals and a boss, standing on a face at centre.z.
    private static void Rosette(Joinery j, Vector3 centre)
    {
        j.Torus(j.P.Oak, centre + Vector3.back * 0.003f, Vector3.right, Vector3.up, 0.108f, 0.009f, 24, 6);
        for (int i = 0; i < 8; i++)
        {
            j.Push(centre, Quaternion.Euler(0f, 0f, i * 45f));
            j.Turned(j.P.Worktop, centre + Vector3.up * 0.058f, Vector3.back, 8, new Vector2(1f, 0.45f),
                new Vector2(0.038f, 0f), new Vector2(0.027f, 0.008f), new Vector2(0f, 0.01f));
            j.Pop();
        }
        j.Turned(j.P.Dark, centre, Vector3.back, 12, Vector2.one,
            new Vector2(0.03f, 0f), new Vector2(0.026f, 0.012f), new Vector2(0.012f, 0.018f), new Vector2(0f, 0.019f));
    }

    // ------------------------------------------------------------------ chests

    // Boards round a dark inside, bound at the four upright edges with nailed corner irons.
    private static void Carcass(Joinery j, Surface wood, float hw, float low, float high, float hd)
    {
        float step = (high - low + 0.004f) / 3f;
        for (int i = 0; i < 3; i++)
        {
            float y0 = low + i * step, y1 = y0 + step - 0.004f;
            foreach (float side in new[] { -1f, 1f })
            {
                j.Board(wood, V(-hw + 0.006f, y0, side * (hd - 0.03f)), V(hw - 0.006f, y1, side * (hd - 0.006f)), 0.005f, 0);
                j.Board(wood, V(side * (hw - 0.03f), y0, -hd + 0.03f), V(side * (hw - 0.006f), y1, hd - 0.03f), 0.005f, 2);
            }
        }
        j.Board(j.P.Shadow, V(-hw + 0.028f, low, -hd + 0.028f), V(hw - 0.028f, high - 0.006f, hd - 0.028f), 0f);

        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                j.Board(j.P.Iron, V(sx * (hw - 0.065f), low, sz * (hd - 0.007f)), V(sx * hw, high, sz * hd), 0.002f, 1);
                j.Board(j.P.Iron, V(sx * (hw - 0.007f), low, sz * (hd - 0.065f)), V(sx * hw, high, sz * (hd - 0.007f)), 0.002f, 1);
                for (int i = 0; i < 4; i++)
                {
                    float y = Mathf.Lerp(low + 0.045f, high - 0.045f, i / 3f);
                    j.Stud(j.P.Iron, V(sx * (hw - 0.038f), y, sz * hd), V(0f, 0f, sz), 0.009f, 0.0035f);
                    j.Stud(j.P.Iron, V(sx * hw, y, sz * (hd - 0.038f)), V(sx, 0f, 0f), 0.009f, 0.0035f);
                }
            }
    }

    private static void DowryChest(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float low = -hh + 0.06f, shoulder = hh - 0.1f;
        j.Board(j.P.Dark, V(-hw, -hh, -hd), V(hw, low, hd), 0.012f, 0);
        Carcass(j, j.P.Oak, hw, low, shoulder, hd);

        float third = (s.z - 0.012f) / 3f;
        for (int i = 0; i < 3; i++)
            j.Board(j.P.Dark, V(-hw, shoulder + 0.006f, -hd + 0.006f + i * third), V(hw, hh - 0.004f, -hd + 0.006f + (i + 1) * third - 0.003f), 0.008f, 0);

        foreach (float x in new[] { -0.3125f, 0.3125f })
        {
            j.Board(j.P.Iron, V(x - 0.036f, hh - 0.006f, -hd), V(x + 0.036f, hh, hd), 0.0025f, 2);
            foreach (float side in new[] { -1f, 1f })
            {
                j.Board(j.P.Iron, V(x - 0.036f, low, side * (hd - 0.006f)), V(x + 0.036f, hh - 0.006f, side * hd), 0.0025f, 1);
                for (int i = 0; i < 5; i++)
                    j.Stud(j.P.Iron, V(x, Mathf.Lerp(low + 0.04f, hh - 0.035f, i / 4f), side * hd), V(0f, 0f, side), 0.01f, 0.0035f);
            }
            for (int i = 0; i < 4; i++)
                j.Stud(j.P.Iron, V(x, hh, Mathf.Lerp(-hd + 0.05f, hd - 0.05f, i / 3f)), Vector3.up, 0.01f, 0.002f);
        }
    }

    // The lock plate of the dowry chest, with its hasp reaching up to the lid.
    private static void ChestLock(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float face = -hd + 0.007f, rim = 0.014f;
        j.Board(j.P.Plate, V(-hw, -hh, face), V(hw, hh, hd), 0.005f, 0);
        j.Board(j.P.Iron, V(-hw, hh - rim, -hd + 0.002f), V(hw, hh, face), 0.002f, 0);
        j.Board(j.P.Iron, V(-hw, -hh, -hd + 0.002f), V(hw, -hh + rim, face), 0.002f, 0);
        j.Board(j.P.Iron, V(-hw, -hh + rim, -hd + 0.002f), V(-hw + rim, hh - rim, face), 0.002f, 1);
        j.Board(j.P.Iron, V(hw - rim, -hh + rim, -hd + 0.002f), V(hw, hh - rim, face), 0.002f, 1);
        foreach (float x in new[] { -hw + 0.028f, hw - 0.028f })
            foreach (float y in new[] { -hh + 0.028f, hh - 0.028f })
                j.Stud(j.P.Iron, V(x, y, face), Vector3.back, 0.009f, 0.006f);
        j.Stud(j.P.Shadow, V(0f, -0.024f, face), Vector3.back, 0.015f, 0.001f);
        j.Board(j.P.Shadow, V(-0.0055f, -0.062f, face - 0.001f), V(0.0055f, -0.024f, face + 0.002f), 0f);
        j.Board(j.P.Iron, V(-0.027f, 0.015f, -hd), V(0.027f, hh + 0.07f, -hd + 0.006f), 0.002f, 1);
        j.Board(j.P.Iron, V(-0.027f, hh + 0.052f, -hd), V(0.027f, hh + 0.07f, hd), 0.003f, 0);   // the hasp's hinge on the lid
        j.Torus(j.P.Iron, V(0f, 0.03f, -hd - 0.001f), Vector3.right, Vector3.up, 0.012f, 0.004f, 12, 6);
    }

    private static void CombChestBody(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.Board(j.P.Dark, V(-hw, -hh, -hd), V(hw, -hh + 0.06f, hd), 0.012f, 0);
        Carcass(j, j.P.Dark, hw, -hh + 0.06f, hh, hd);
        j.Torus(j.P.Iron, V(0f, hh - 0.06f, -hd + 0.002f), Vector3.right, Vector3.up, 0.012f, 0.004f, 12, 6);   // hasp staple
    }

    // Kept apart from the body, hasp tongue included, so that the whole lid can swing.
    private static void CombChestLid(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float front = -hd + 0.006f, third = (s.z - 0.012f) / 3f, top = hh - 0.005f;
        j.WornBoard(j.P.Oak, -hw, hw, -hh, top, front, front + third - 0.003f, 0.012f, 0.002f);
        for (int i = 1; i < 3; i++)
            j.Board(j.P.Oak, V(-hw, -hh, front + i * third), V(hw, top, front + (i + 1) * third - (i < 2 ? 0.003f : 0f)), 0.008f, 0);

        foreach (float x in new[] { -0.3125f, 0.3125f })
        {
            j.Board(j.P.Iron, V(x - 0.0375f, hh - 0.007f, -hd), V(x + 0.0375f, hh, hd), 0.0025f, 2);
            j.Board(j.P.Iron, V(x - 0.0375f, -hh, -hd), V(x + 0.0375f, hh - 0.007f, front), 0.0025f, 1);
            for (int i = 0; i < 4; i++)
                j.Stud(j.P.Iron, V(x, hh, Mathf.Lerp(-hd + 0.05f, hd - 0.05f, i / 3f)), Vector3.up, 0.01f, 0.002f);
        }
        j.Board(j.P.Iron, V(-0.03f, -hh - 0.085f, -hd + 0.001f), V(0.03f, hh - 0.012f, front), 0.002f, 1);
        j.Stud(j.P.Iron, V(0f, 0f, -hd + 0.001f), Vector3.back, 0.011f, 0.004f);
    }

    // The strap round the comb chest: its face stands proud of the body's boards.
    private static void CombChestBand(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            j.Board(j.P.Iron, V(-hw, -hh, side * (hd - 0.019f)), V(hw, hh, side * (hd - 0.004f)), 0.003f, 1);
            for (int i = 0; i < 5; i++)
                j.Stud(j.P.Iron, V(0f, Mathf.Lerp(-hh + 0.05f, hh - 0.06f, i / 4f), side * (hd - 0.004f)), V(0f, 0f, side), 0.011f, 0.004f);
        }
    }

    // ------------------------------------------------------------------ iron boxes

    private static void Strongbox(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        const float bar = 0.036f;
        j.Board(j.P.Plate, V(-hw + 0.012f, -hh + 0.012f, -hd + 0.012f), V(hw - 0.012f, hh - 0.004f, hd - 0.012f), 0.004f, 0);

        // A raised rim along all twelve edges.
        foreach (float a in new[] { -1f, 1f })
            foreach (float b in new[] { -1f, 1f })
            {
                j.Board(j.P.Plate, V(-hw, a * hh, b * hd), V(hw, a * (hh - bar), b * (hd - bar)), 0.006f, 0);
                j.Board(j.P.Plate, V(a * hw, -hh + bar, b * hd), V(a * (hw - bar), hh - bar, b * (hd - bar)), 0.006f, 1);
                j.Board(j.P.Plate, V(a * hw, b * hh, -hd + bar), V(a * (hw - bar), b * (hh - bar), hd - bar), 0.006f, 2);
            }

        float inset = bar * 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < 7; i++)
            {
                float x = Mathf.Lerp(-hw + inset, hw - inset, i / 6f);
                j.Stud(j.P.Iron, V(x, hh - inset, side * hd), V(0f, 0f, side), 0.008f, 0.004f);
                j.Stud(j.P.Iron, V(x, -hh + inset, side * hd), V(0f, 0f, side), 0.008f, 0.004f);
                j.Stud(j.P.Iron, V(x, hh, side * (hd - inset)), Vector3.up, 0.008f, 0.0025f);
            }
            for (int i = 1; i < 4; i++)
            {
                float y = Mathf.Lerp(-hh + inset, hh - inset, i / 4f);
                j.Stud(j.P.Iron, V(side * (hw - inset), y, -hd), Vector3.back, 0.008f, 0.004f);
                j.Stud(j.P.Iron, V(side * hw, y, -hd + inset), V(side, 0f, 0f), 0.008f, 0.004f);
                j.Stud(j.P.Iron, V(side * hw, y, hd - inset), V(side, 0f, 0f), 0.008f, 0.004f);
            }

            // A drop handle on the end, lying inside the rim.
            float grip = side * (hw - 0.008f), root = side * (hw - 0.014f);
            foreach (float z in new[] { -0.095f, 0.095f })
                j.Turned(j.P.Iron, V(root, 0.035f, z), V(side, 0f, 0f), 8, Vector2.one,
                    new Vector2(0.022f, 0f), new Vector2(0.018f, 0.008f), new Vector2(0f, 0.01f));
            j.Tube(j.P.Iron, 0.008f, 6, V(grip, 0.035f, -0.095f), V(grip, -0.03f, -0.092f), V(grip, -0.05f, -0.06f),
                V(grip, -0.05f, 0.06f), V(grip, -0.03f, 0.092f), V(grip, 0.035f, 0.095f));

            j.Board(j.P.Iron, V(side * 0.19f - 0.028f, hh - 0.005f, -hd + bar), V(side * 0.19f + 0.028f, hh, hd - bar), 0.002f, 2);
        }
    }

    // The lock strap of a strongbox: four numbered wheels on a brass plate.
    private static void DialBand(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.Board(j.P.Plate, V(-hw, -hh, -hd + 0.01f), V(hw, hh, hd + 0.006f), 0.004f, 0);   // reaches back to the box's iron plate
        j.Board(j.P.Brass, V(-0.165f, -hh + 0.006f, -hd + 0.006f), V(0.165f, hh - 0.006f, -hd + 0.01f), 0.002f, 0);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.111f + i * 0.074f;
            j.Turned(j.P.Brass, V(x, 0f, -hd + 0.006f), Vector3.back, 14, Vector2.one,
                new Vector2(0.031f, 0f), new Vector2(0.031f, 0.004f), new Vector2(0.031f, 0.004f), new Vector2(0.023f, 0.006f), new Vector2(0f, 0.006f));
            j.Board(j.P.Shadow, V(x - 0.003f, 0.008f, -hd - 0.001f), V(x + 0.003f, 0.022f, -hd + 0.001f), 0f);
        }
        foreach (float x in new[] { -hw + 0.03f, -hw + 0.14f, hw - 0.14f, hw - 0.03f })
            j.Stud(j.P.Iron, V(x, 0f, -hd + 0.01f), Vector3.back, 0.013f, 0.007f);
    }

    // ------------------------------------------------------------------ tables, crates, stand

    private static void CellarTable(Joinery j, Vector3 s) => LowTable(j, s, j.P.Dark);

    private static void AtticTable(Joinery j, Vector3 s) => LowTable(j, s, j.P.Plank);

    // Open at the front; boarded at the back and ends, so the floor behind cannot be seen through it.
    private static void LowTable(Joinery j, Vector3 s, Surface wood)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        const float leg = 0.088f;
        float under = hh - 0.07f, quarter = s.z / 4f;

        j.WornBoard(wood, -hw, hw, under, hh, -hd, -hd + quarter - 0.002f, 0.014f, 0.004f);
        for (int i = 1; i < 4; i++)
            j.Board(wood, V(-hw, under, -hd + i * quarter + 0.002f), V(hw, hh, -hd + (i + 1) * quarter - (i < 3 ? 0.002f : 0f)), 0.006f, 0);

        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sz in new[] { -1f, 1f })
                j.Board(wood, V(sx * hw, -hh, sz * hd), V(sx * (hw - leg), under, sz * (hd - leg)), 0.009f, 1);
            j.Board(wood, V(sx * (hw - 0.02f), under - 0.095f, -hd + leg), V(sx * (hw - 0.055f), under, hd - leg), 0.006f, 2);
            j.Board(wood, V(sx * (hw - 0.02f), -hh + 0.11f, -hd + leg), V(sx * (hw - 0.055f), -hh + 0.165f, hd - leg), 0.006f, 2);
        }
        foreach (float sz in new[] { -1f, 1f })
        {
            j.Board(wood, V(-hw + leg, under - 0.095f, sz * (hd - 0.02f)), V(hw - leg, under, sz * (hd - 0.055f)), 0.006f, 0);
            j.Board(wood, V(-hw + leg, -hh + 0.11f, sz * (hd - 0.02f)), V(hw - leg, -hh + 0.165f, sz * (hd - 0.055f)), 0.006f, 0);
        }

        Planks(j, j.P.Shade, -hw + 0.075f, hw - 0.075f, -hh + 0.008f, under, hd - 0.11f, hd - 0.088f, 6, 0.002f);
        float span = s.z - 0.15f, width = span / 4f;
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 4; i++)
                j.Board(j.P.Shade, V(side * (hw - 0.095f), -hh + 0.008f, -hd + 0.055f + i * width), V(side * (hw - 0.075f), under, -hd + 0.055f + (i + 1) * width - 0.002f), 0.003f, 1);
    }

    private static void SlattedCrate(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        Surface wood = s.x > 1f ? j.P.Plank : j.P.Pale;
        const float batten = 0.065f;
        j.Board(j.P.Shadow, V(-hw + 0.028f, -hh + 0.004f, -hd + 0.028f), V(hw - 0.028f, hh - 0.022f, hd - 0.028f), 0f);

        int slats = Mathf.Max(3, Mathf.RoundToInt(s.y / 0.13f));
        float step = s.y / slats;
        for (int i = 0; i < slats; i++)
        {
            float y0 = -hh + i * step, y1 = Mathf.Min(y0 + step - 0.022f, hh - 0.022f);
            foreach (float side in new[] { -1f, 1f })
            {
                j.Board(wood, V(-hw + 0.004f, y0, side * (hd - 0.028f)), V(hw - 0.004f, y1, side * (hd - 0.012f)), 0.004f, 0);
                j.Board(wood, V(side * (hw - 0.028f), y0, -hd + 0.028f), V(side * (hw - 0.012f), y1, hd - 0.028f), 0.004f, 2);
                foreach (float sx in new[] { -1f, 1f })
                {
                    j.Stud(j.P.Iron, V(sx * (hw - batten * 0.5f), (y0 + y1) * 0.5f, side * (hd - 0.003f)), V(0f, 0f, side), 0.007f, 0.003f);
                    j.Stud(j.P.Iron, V(side * (hw - 0.003f), (y0 + y1) * 0.5f, sx * (hd - batten * 0.5f)), V(side, 0f, 0f), 0.007f, 0.003f);
                }
            }
        }

        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                j.Board(wood, V(sx * (hw - batten), -hh, sz * (hd - 0.014f)), V(sx * (hw - 0.002f), hh - 0.02f, sz * (hd - 0.003f)), 0.003f, 1);
                j.Board(wood, V(sx * (hw - 0.014f), -hh, sz * (hd - batten)), V(sx * (hw - 0.003f), hh - 0.02f, sz * (hd - 0.014f)), 0.003f, 1);
            }

        int lid = Mathf.Max(4, Mathf.RoundToInt(s.z / 0.16f));
        float depth = (s.z + 0.012f) / lid;
        for (int i = 0; i < lid; i++)
        {
            float z0 = -hd + i * depth;
            j.Board(wood, V(-hw, hh - 0.022f, z0), V(hw, hh - 0.002f, z0 + depth - 0.012f), 0.004f, 0);
            foreach (float x in new[] { -hw + 0.035f, hw - 0.035f })
                j.Stud(j.P.Iron, V(x, hh - 0.002f, z0 + (depth - 0.012f) * 0.5f), Vector3.up, 0.007f, 0.002f);
        }
    }

    private static void PhoneStand(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float apron = hh - 0.28f;

        j.WornBoard(j.P.Dark, -hw, hw, hh - 0.033f, hh - 0.003f, -hd + 0.004f, hd, 0.011f, 0.001f);
        j.Board(j.P.Oak, V(-hw + 0.025f, apron, -hd + 0.03f), V(hw - 0.025f, hh - 0.033f, hd - 0.02f), 0.007f, 0);
        j.Field(j.P.Panel, -hw + 0.07f, hw - 0.07f, apron + 0.04f, hh - 0.075f, -hd + 0.03f, -hd + 0.018f, 0.016f);
        Knob(j, j.P.Dark, V(0f, (apron + hh - 0.035f) * 0.5f, -hd + 0.018f), 0.02f);

        float length = apron + hh;
        foreach (float x in new[] { -hw + 0.055f, hw - 0.055f })
            foreach (float z in new[] { -hd + 0.055f, hd - 0.055f })
                j.Turned(j.P.Dark, V(x, -hh, z), Vector3.up, 12, Vector2.one,
                    new Vector2(0f, 0f), new Vector2(0.016f, 0f), new Vector2(0.024f, 0.03f), new Vector2(0.015f, 0.06f), new Vector2(0.031f, 0.13f),
                    new Vector2(0.016f, 0.23f), new Vector2(0.022f, length - 0.19f), new Vector2(0.032f, length - 0.11f), new Vector2(0.021f, length - 0.07f),
                    new Vector2(0.03f, length - 0.03f), new Vector2(0.03f, length), new Vector2(0f, length));
        j.Board(j.P.Oak, V(-hw + 0.055f, -hh + 0.17f, -hd + 0.055f), V(hw - 0.055f, -hh + 0.195f, hd - 0.055f), 0.006f, 0);

        // A crocheted cloth over the front edge, scalloped along its hem.
        const int steps = 48;
        const float half = 0.24f, scallop = 0.06f;
        var cloth = new Vector3[steps + 1, 4];
        for (int i = 0; i <= steps; i++)
        {
            float x = Mathf.Lerp(-half, half, i / (float)steps);
            float drop = 0.07f + 0.024f * Mathf.Abs(Mathf.Sin((x + half) / scallop * Mathf.PI));
            cloth[i, 0] = V(x, hh, -hd + 0.2f);
            cloth[i, 1] = V(x, hh, -hd + 0.012f);
            cloth[i, 2] = V(x, hh - 0.007f, -hd + 0.001f);
            cloth[i, 3] = V(x, hh - drop, -hd - 0.001f);
        }
        j.Sheet(j.P.Lace, cloth, V(0f, 1f, -1f));
        for (float x = -half + scallop * 0.5f; x < half; x += scallop)
        {
            j.Torus(j.P.Lace, V(x, hh - 0.089f, -hd - 0.001f), Vector3.right, Vector3.up, 0.0095f, 0.0022f, 10, 4);
            j.Stud(j.P.Shadow, V(x, hh - 0.045f, -hd - 0.001f), Vector3.back, 0.008f, 0.001f);
        }
    }

    // ------------------------------------------------------------------ shelves

    private static void ShelfBoards(Joinery j, Surface s, float hw, float hh, float hd)
    {
        j.WornBoard(s, -hw, hw, -hh, hh, -hd, -0.002f, hh * 0.7f, 0.004f);
        j.Board(s, V(-hw, -hh, 0.002f), V(hw, hh, hd), 0.005f, 0);
    }

    private static void PotShelf(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float wall = hd + 0.031f;
        ShelfBoards(j, j.P.Oak, hw, hh, hd);

        // Wrought brackets: a strap on the wall, one under the board and a scrolled stay between.
        foreach (float x in new[] { -hw + 0.16f, 0f, hw - 0.16f })
        {
            j.Board(j.P.Iron, V(x - 0.013f, -hh - 0.23f, wall - 0.007f), V(x + 0.013f, -hh, wall), 0.002f, 1);
            j.Board(j.P.Iron, V(x - 0.013f, -hh - 0.007f, -hd + 0.04f), V(x + 0.013f, -hh, wall), 0.002f, 2);
            var stay = new Vector3[8];
            Vector3 from = V(x, -hh - 0.205f, wall - 0.01f), bend = V(x, -hh - 0.13f, -hd + 0.17f), to = V(x, -hh - 0.012f, -hd + 0.07f);
            for (int i = 0; i < stay.Length; i++)
            {
                float t = i / (stay.Length - 1f);
                stay[i] = Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, to, t), t);
            }
            j.Tube(j.P.Iron, 0.0065f, 6, stay);
            j.Torus(j.P.Iron, V(x, -hh - 0.19f, wall - 0.035f), Vector3.forward, Vector3.up, 0.022f, 0.0055f, 12, 5);
            j.Stud(j.P.Iron, V(x, -hh - 0.05f, wall - 0.007f), Vector3.back, 0.008f, 0.004f);
        }
    }

    private static void PantryShelf(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        ShelfBoards(j, j.P.Plank, hw, hh, hd);
        foreach (float x in new[] { -hw + 0.2f, 0f, hw - 0.2f })
        {
            SawnBracket(j, j.P.Oak, x, -hh, -hd + 0.12f, hd + 0.075f, 0.21f, 0.04f);
            foreach (float z in new[] { -hd * 0.55f, hd * 0.55f })
                j.Stud(j.P.Iron, V(x, hh, z), Vector3.up, 0.008f, 0.0015f);
        }
    }

    private static void ClockShelf(Joinery j, Vector3 s) => Ledge(j, s, 0.05f);

    private static void MirrorLedge(Joinery j, Vector3 s) => Ledge(j, s, 0.0375f);

    // A moulded ledge on two sawn brackets; "gap" is how far the wall stands behind the board.
    private static void Ledge(Joinery j, Vector3 s, float gap)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.WornBoard(j.P.Dark, -hw, hw, -hh + 0.022f, hh, -hd, hd, 0.013f, 0.002f);
        j.Board(j.P.Oak, V(-hw + 0.022f, -hh, -hd + 0.022f), V(hw - 0.022f, -hh + 0.022f, hd), 0.008f, 0);
        foreach (float x in new[] { -hw + 0.11f, hw - 0.11f })
            SawnBracket(j, j.P.Dark, x, -hh, -hd + 0.09f, hd + gap, 0.19f, 0.036f);
    }

    // ------------------------------------------------------------------ firewood, copper

    private static void WoodRack(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        const float post = 0.042f;
        foreach (float sx in new[] { -1f, 1f })
        {
            foreach (float sz in new[] { -1f, 1f })
                j.Board(j.P.Dark, V(sx * hw, -hh, sz * hd), V(sx * (hw - post), hh, sz * (hd - post)), 0.008f, 1);
            foreach (float y in new[] { -hh + 0.05f, -0.02f, hh - 0.09f })
                j.Board(j.P.Oak, V(sx * (hw - 0.008f), y, -hd + post), V(sx * (hw - 0.028f), y + 0.05f, hd - post), 0.005f, 2);
        }
        foreach (float z in new[] { -hd + 0.14f, hd - 0.14f })
            j.Board(j.P.Oak, V(-hw + 0.008f, -hh + 0.022f, z - 0.035f), V(hw - 0.008f, -hh + 0.052f, z + 0.035f), 0.006f, 0);

        const int across = 7, rows = 4;
        float cell = (s.x - post * 2f) / across;
        for (int row = 0; row < rows; row++)
        {
            int count = row % 2 == 0 ? across : across - 1;
            float y = -hh + 0.117f + row * 0.105f;
            for (int i = 0; i < count; i++)
            {
                float x = -hw + post + cell * (i + 0.5f + (row % 2) * 0.5f);
                SplitLog(j, V(x, y, j.Random(-0.015f, 0.015f)), j.Random(0.058f, 0.068f), j.Random(0f, 6.28f), j.Random(2f, 2.9f), hd - 0.025f);
            }
        }
    }

    // A wedge split from a round: bark outside, pale wood on the two split faces and the sawn ends.
    private static void SplitLog(Joinery j, Vector3 centre, float radius, float turn, float span, float half)
    {
        const int arc = 5;
        var ring = new Vector3[arc + 2];
        float middle = turn + span * 0.5f;
        ring[0] = centre - V(Mathf.Cos(middle), Mathf.Sin(middle), 0f) * (radius * 0.45f);
        for (int k = 0; k <= arc; k++)
        {
            float angle = turn + span * k / arc;
            ring[k + 1] = ring[0] + V(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
        }

        Vector3 back = Vector3.back * half, fore = Vector3.forward * half;
        for (int k = 0; k < ring.Length; k++)
        {
            Vector3 a = ring[k], b = ring[(k + 1) % ring.Length];
            bool bark = k > 0 && k <= arc;
            Vector3 outward = (a + b) * 0.5f - centre;
            j.Quad(bark ? j.P.Bark : j.P.CutWood, a + back, b + back, b + fore, a + fore, outward);
        }
        for (int k = 1; k <= arc; k++)
        {
            j.Triangle(j.P.CutWood, ring[0] + back, ring[k] + back, ring[k + 1] + back, Vector3.back);
            j.Triangle(j.P.CutWood, ring[0] + fore, ring[k] + fore, ring[k + 1] + fore, Vector3.forward);
        }
    }

    // A lidless copper pan, tinned inside, with a riveted loop handle on each side.
    private static void CopperPan(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f;
        float r = hw - 0.046f, high = s.y;
        Vector3 foot = V(0f, -hh, 0f);

        j.Turned(j.P.Copper, foot, Vector3.up, 32, Vector2.one,
            new Vector2(0f, 0.004f), new Vector2(r * 0.82f, 0f), new Vector2(r * 0.95f, 0.018f), new Vector2(r, 0.06f),
            new Vector2(r * 0.95f, high - 0.05f), new Vector2(r * 0.97f, high - 0.022f), new Vector2(r * 1.05f, high - 0.008f), new Vector2(r * 1.05f, high));
        j.Turned(j.P.Tin, foot, Vector3.up, 32, Vector2.one,
            new Vector2(r * 1.05f, high), new Vector2(r * 0.99f, high - 0.003f), new Vector2(r * 0.91f, high - 0.03f), new Vector2(r * 0.95f, 0.065f),
            new Vector2(r * 0.86f, 0.028f), new Vector2(0f, 0.022f));
        j.Torus(j.P.Copper, V(0f, hh - 0.005f, 0f), Vector3.right, Vector3.forward, r * 1.045f, 0.005f, 32, 6);

        float y = hh - 0.055f;
        foreach (float side in new[] { -1f, 1f })
        {
            j.Tube(j.P.Brass, 0.0075f, 8, V(side * r * 0.94f, y, -0.055f), V(side * (hw - 0.014f), y + 0.008f, -0.042f),
                V(side * (hw - 0.0075f), y + 0.01f, 0f), V(side * (hw - 0.014f), y + 0.008f, 0.042f), V(side * r * 0.94f, y, 0.055f));
            foreach (float z in new[] { -0.055f, 0.055f })
            {
                Vector3 outward = V(side * Mathf.Sqrt(r * r * 0.91f - z * z), 0f, z);
                j.Stud(j.P.Brass, V(outward.x, y, z), outward.normalized, 0.014f, 0.006f);
            }
        }
    }

    // ------------------------------------------------------------------ food for the kuymak

    private static void FlourSack(Joinery j, Vector3 s)
    {
        float r = s.x * 0.5f, high = s.y;
        Vector3 foot = V(0f, -high * 0.5f, 0f);
        j.Turned(j.P.Sacking, foot, Vector3.up, 22, new Vector2(1f, s.z / s.x),
            new Vector2(0f, 0.003f), new Vector2(r * 0.78f, 0f), new Vector2(r * 0.97f, high * 0.1f), new Vector2(r, high * 0.3f),
            new Vector2(r * 0.93f, high * 0.52f), new Vector2(r * 0.62f, high * 0.7f), new Vector2(r * 0.27f, high * 0.78f),
            new Vector2(r * 0.33f, high * 0.85f), new Vector2(r * 0.56f, high * 0.96f), new Vector2(r * 0.47f, high),
            new Vector2(r * 0.22f, high * 0.92f), new Vector2(0f, high * 0.9f));
        for (int i = 0; i < 2; i++)
            j.Torus(j.P.Straw, foot + V(0f, high * (0.77f + i * 0.02f), 0f), Vector3.right, Vector3.forward * (s.z / s.x), r * 0.3f, 0.0035f, 18, 5);
    }

    private static void ButterBlock(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f, board = -hh + 0.014f;
        j.Board(j.P.Oak, V(-hw, -hh, -hd), V(hw, board, hd), 0.004f);
        j.Board(j.P.Butter, V(-hw * 0.74f, board, -hd * 0.62f), V(hw * 0.34f, hh, hd * 0.66f), 0.009f);
        j.Push(V(hw * 0.56f, board, 0f), Quaternion.Euler(0f, 14f, -9f));   // the slice someone has already cut
        j.Board(j.P.Butter, V(hw * 0.46f, board, -hd * 0.6f), V(hw * 0.62f, hh * 0.9f, hd * 0.6f), 0.005f);
        j.Pop();
    }

    private static void CheeseWheel(Joinery j, Vector3 s)
    {
        float r = Mathf.Min(s.x, s.z) * 0.5f, high = s.y;
        Vector3 foot = V(0f, -high * 0.5f, 0f);
        j.Board(j.P.Lace, foot + V(-s.x * 0.5f, 0f, -s.z * 0.5f), foot + V(s.x * 0.5f, 0.004f, s.z * 0.5f), 0.001f);
        j.Turned(j.P.Rind, foot + V(0f, 0.004f, 0f), Vector3.up, 28, Vector2.one,
            new Vector2(0f, 0f), new Vector2(r * 0.9f, 0f), new Vector2(r * 0.98f, high * 0.1f), new Vector2(r, high * 0.34f),
            new Vector2(r * 0.96f, high * 0.58f), new Vector2(r * 0.88f, high * 0.64f), new Vector2(0f, high * 0.65f));
        j.Push(foot + V(0f, high * 0.66f, 0f), Quaternion.Euler(0f, 32f, 0f));   // a wedge on top
        j.Board(j.P.Cheese, foot + V(-r * 0.6f, high * 0.66f, -r * 0.2f), foot + V(r * 0.5f, high, r * 0.24f), 0.006f);
        j.Pop();
    }

    // ------------------------------------------------------------------ cellar trapdoor

    private static void Trapdoor(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        j.Board(j.P.Shadow, V(-hw + 0.01f, -hh, -hd + 0.01f), V(hw - 0.01f, -hh + 0.012f, hd - 0.01f), 0f);

        const int planks = 7;
        float step = (s.x + 0.01f) / planks;
        for (int i = 0; i < planks; i++)
        {
            float x0 = -hw + i * step, x1 = x0 + step - 0.01f, joint = j.Random(-0.9f, 0.9f);
            float top = hh - j.Random(0.003f, 0.007f);
            j.Board(j.P.Plank, V(x0, -hh + 0.008f, -hd + j.Random(0f, 0.004f)), V(x1, top, joint - 0.004f), 0.008f, 2);
            j.Board(j.P.Plank, V(x0, -hh + 0.008f, joint + 0.004f), V(x1, top, hd - j.Random(0f, 0.004f)), 0.008f, 2);
            foreach (float z in new[] { -hd + 0.09f, joint - 0.06f, joint + 0.06f, hd - 0.09f })
            {
                j.Stud(j.P.Iron, V(x0 + 0.045f, top, z + j.Random(-0.012f, 0.012f)), Vector3.up, 0.009f, 0.004f);
                j.Stud(j.P.Iron, V(x1 - 0.045f, top, z + j.Random(-0.012f, 0.012f)), Vector3.up, 0.009f, 0.004f);
            }
        }
    }

    private static void Crossbar(Joinery j, Vector3 s)
    {
        float hw = s.x * 0.5f, hh = s.y * 0.5f, hd = s.z * 0.5f;
        float top = hh - 0.004f;
        j.Board(j.P.Shade, V(-hw, -hh, -hd), V(hw, top, hd), 0.01f, 0);
        foreach (float x in new[] { -hw + 0.07f, -hw * 0.45f, 0.03f, hw * 0.48f, hw - 0.08f })
            foreach (float z in new[] { -hd + 0.05f, hd - 0.05f })
                j.Stud(j.P.Iron, V(x + j.Random(-0.02f, 0.02f), top, z + j.Random(-0.012f, 0.012f)), Vector3.up, 0.011f, 0.004f);
    }
}
