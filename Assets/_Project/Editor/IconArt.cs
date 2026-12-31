using System;

/// <summary>
/// Draws the game's icon: a lit doorway in the snow and something horned standing in it. Pure arithmetic, no Unity
/// types, so the picture can also be written to a file outside the editor.
/// </summary>
public static class IconArt
{
    private struct Rgb
    {
        public float R, G, B;
        public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
        public static Rgb Mix(Rgb a, Rgb b, float t)
        {
            t = Clamp(t);
            return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        }
    }

    private const int Samples = 3;   // per axis and pixel

    /// <summary>Red, green, blue and alpha bytes, bottom row first (as Texture2D wants them).</summary>
    public static byte[] Render(int size)
    {
        float[] flakes = Flakes();
        byte[] pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int sy = 0; sy < Samples; sy++)
                {
                    for (int sx = 0; sx < Samples; sx++)
                    {
                        float u = (x + (sx + 0.5f) / Samples) / size * 2f - 1f;
                        float v = (y + (sy + 0.5f) / Samples) / size * 2f - 1f;
                        if (RoundedBox(u, v, 0f, 0f, 0.98f, 0.98f, 0.2f) > 0f) continue;
                        Rgb c = Colour(u, v, flakes);
                        r += c.R; g += c.G; b += c.B; a += 1f;
                    }
                }
                int i = (y * size + x) * 4;
                if (a > 0f) { r /= a; g /= a; b /= a; }
                pixels[i] = ToByte(r); pixels[i + 1] = ToByte(g); pixels[i + 2] = ToByte(b);
                pixels[i + 3] = ToByte(a / (Samples * Samples));
            }
        }
        return pixels;
    }

    private static Rgb Colour(float u, float v, float[] flakes)
    {
        const float Floor = -0.60f, Top = 0.72f, Half = 0.40f;

        // Night, a little lighter around the door.
        float glow = (float)Math.Exp(-(u * u * 1.8f + (v - 0.05f) * (v - 0.05f) * 1.3f) * 1.6f);
        Rgb c = Rgb.Mix(new Rgb(0.020f, 0.032f, 0.058f), new Rgb(0.115f, 0.085f, 0.085f), glow * 0.75f);

        if (v < Floor + 0.03f * (float)Math.Sin(u * 5f + 0.6f))
        {
            // Snow, with the light of the doorway lying on it.
            float depth = Clamp((Floor - v) / 0.4f);
            c = Rgb.Mix(new Rgb(0.225f, 0.275f, 0.360f), new Rgb(0.080f, 0.105f, 0.160f), depth);
            float spread = Half + (Floor - v) * 0.75f;
            float light = Clamp((spread - Math.Abs(u)) / 0.12f) * (1f - 0.55f * depth);
            c = Rgb.Mix(c, new Rgb(0.98f, 0.64f, 0.30f), light * 0.80f);
            // and the long shadow of whoever stands there
            float shadow = Clamp((0.17f + (Floor - v) * 0.5f - Math.Abs(u)) / 0.05f);
            c = Rgb.Mix(c, new Rgb(0.050f, 0.040f, 0.045f), shadow * 0.88f);
        }

        float frame = Box(u, v, 0f, (Floor + Top) * 0.5f, Half + 0.085f, (Top - Floor) * 0.5f + 0.085f);
        if (frame < 0f && v > Floor)
        {
            float grain = 0.5f + 0.5f * (float)Math.Sin(u * 60f + 3f * Math.Sin(v * 7f));
            c = Rgb.Mix(new Rgb(0.115f, 0.070f, 0.045f), new Rgb(0.185f, 0.110f, 0.065f), grain * 0.6f);
        }

        float opening = Box(u, v, 0f, (Floor + Top) * 0.5f, Half, (Top - Floor) * 0.5f);
        if (opening < 0f)
        {
            float centre = (float)Math.Exp(-(u * u * 5f + (v - 0.18f) * (v - 0.18f) * 2.2f));
            c = Rgb.Mix(new Rgb(0.66f, 0.27f, 0.085f), new Rgb(1.0f, 0.80f, 0.45f), centre);
            if (Figure(u, v) < 0f) c = new Rgb(0.028f, 0.020f, 0.022f);
        }
        if (Eye(u, v)) c = new Rgb(0.93f, 0.88f, 0.76f);

        for (int i = 0; i < flakes.Length; i += 4)
        {
            float dx = u - flakes[i], dy = v - flakes[i + 1], d = (float)Math.Sqrt(dx * dx + dy * dy);
            c = Rgb.Mix(c, new Rgb(0.86f, 0.90f, 0.96f), Clamp((flakes[i + 2] - d) / (flakes[i + 2] * 0.5f)) * flakes[i + 3]);
        }
        return c;
    }

    // Below zero inside the figure: shaggy shoulders that fill the door, a low head, two horns.
    private static float Figure(float u, float v)
    {
        float a = Math.Abs(u);
        // Tufts of fur: teeth that point down, of uneven size, and not the same on both sides.
        float tuft = v * 15f + (u > 0f ? 0.37f : 0f) + 0.35f * (float)Math.Sin(v * 9f);
        float tooth = 1f - (tuft - (float)Math.Floor(tuft));
        float shag = 0.020f * tooth * tooth;

        float shoulder = Clamp((0.235f - v) / 0.20f);
        float width = 0.115f + 0.135f * (float)Math.Sqrt(shoulder * (2f - shoulder)) + 0.02f * Clamp(-v / 0.6f);
        float body = v < 0.235f ? a - width - shag : 1f;
        float head = Ellipse(a, v - 0.300f, 0.105f, 0.155f) - 0.4f * shag;
        float ear = Segment(a, v, 0.085f, 0.300f, 0.150f, 0.275f, 0.026f, 0.004f);

        return Math.Min(Math.Min(body, head), Math.Min(ear, Horn(a, v)));
    }

    private static float Horn(float a, float v)
    {
        // Out from the brow, then up and a little inward.
        const float X0 = 0.045f, Y0 = 0.400f, X1 = 0.235f, Y1 = 0.415f, X2 = 0.185f, Y2 = 0.650f;
        const int Steps = 14;
        float best = 1f, px = X0, py = Y0;
        for (int i = 1; i <= Steps; i++)
        {
            float t = i / (float)Steps, s = 1f - t;
            float x = s * s * X0 + 2f * s * t * X1 + t * t * X2, y = s * s * Y0 + 2f * s * t * Y1 + t * t * Y2;
            float from = (i - 1) / (float)Steps;
            best = Math.Min(best, Segment(a, v, px, py, x, y, 0.040f * (1f - from) + 0.003f, 0.040f * s + 0.003f));
            px = x; py = y;
        }
        return best;
    }

    /// <summary>Distance to a line that thins from one radius to another.</summary>
    private static float Segment(float x, float y, float x0, float y0, float x1, float y1, float r0, float r1)
    {
        float dx = x1 - x0, dy = y1 - y0;
        float t = Clamp(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy));
        float ex = x - x0 - dx * t, ey = y - y0 - dy * t;
        return (float)Math.Sqrt(ex * ex + ey * ey) - (r0 + (r1 - r0) * t);
    }

    private static bool Eye(float u, float v)
    {
        float dx = (Math.Abs(u) - 0.043f) / 0.017f, dy = (v - 0.315f) / 0.013f;
        return dx * dx + dy * dy < 1f;
    }

    private static float[] Flakes()
    {
        var random = new Random(41);
        float[] f = new float[34 * 4];
        for (int i = 0; i < f.Length; i += 4)
        {
            f[i] = (float)random.NextDouble() * 1.9f - 0.95f;
            f[i + 1] = (float)random.NextDouble() * 1.9f - 0.95f;
            f[i + 2] = 0.010f + 0.020f * (float)random.NextDouble();
            f[i + 3] = 0.35f + 0.5f * (float)random.NextDouble();
            if (Math.Abs(f[i]) < 0.26f && f[i + 1] > -0.1f && f[i + 1] < 0.7f) f[i + 3] = 0f;   // the face stays clear
        }
        return f;
    }

    private static float Ellipse(float x, float y, float rx, float ry) => ((float)Math.Sqrt(x * x / (rx * rx) + y * y / (ry * ry)) - 1f) * Math.Min(rx, ry);
    private static float Box(float u, float v, float cx, float cy, float hx, float hy) => Math.Max(Math.Abs(u - cx) - hx, Math.Abs(v - cy) - hy);
    private static float RoundedBox(float u, float v, float cx, float cy, float hx, float hy, float r)
    {
        float x = Math.Max(0f, Math.Abs(u - cx) - hx + r), y = Math.Max(0f, Math.Abs(v - cy) - hy + r);
        return (float)Math.Sqrt(x * x + y * y) - r;
    }
    private static float Clamp(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    private static byte ToByte(float x) => (byte)(Clamp(x) * 255f + 0.5f);
}
