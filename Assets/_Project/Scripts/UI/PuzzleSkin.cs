using UnityEngine;

/// <summary>
/// Runtime procedural textures and sprites for the lock and photograph puzzles.
/// Generates each small texture (at most 512 px) once on demand, caches it across callers,
/// and destroys every texture and sprite once its last <see cref="Scope"/> is disposed in OnDestroy.
/// </summary>
public static class PuzzleSkin
{
    public enum Kind
    {
        Vignette = 0,
        SoftShadow = 1,
        IronPlate = 2,
        Rivet = 3,
        DialWell = 4,
        BrassWheel = 5,
        WheelShade = 6,
        IronButton = 7,
        WoodTable = 8,
        AgedPaperMat = 9,
        AgedPaperPiece = 10,
        PhotoBackPaper = 11,
        Count = 12,
    }

    private static readonly Texture2D[] Textures = new Texture2D[(int)Kind.Count];
    private static readonly Sprite[] Sprites = new Sprite[(int)Kind.Count];
    private static readonly int[] Refs = new int[(int)Kind.Count];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        for (int i = 0; i < (int)Kind.Count; i++)
        {
            Textures[i] = null;
            Sprites[i] = null;
            Refs[i] = 0;
        }
    }

    /// <summary>
    /// Tracks which cached skins a UI component holds so they are released together in OnDestroy.
    /// </summary>
    public sealed class Scope
    {
        private int _heldMask;

        public Sprite Get(Kind kind)
        {
            int idx = (int)kind;
            int bit = 1 << idx;
            if ((_heldMask & bit) == 0)
            {
                _heldMask |= bit;
                Refs[idx]++;
            }
            if (Sprites[idx] == null) Build(kind);
            return Sprites[idx];
        }

        public void Dispose()
        {
            if (_heldMask == 0) return;
            for (int i = 0; i < (int)Kind.Count; i++)
            {
                int bit = 1 << i;
                if ((_heldMask & bit) == 0) continue;
                Refs[i]--;
                if (Refs[i] <= 0)
                {
                    Refs[i] = 0;
                    if (Sprites[i] != null) Object.Destroy(Sprites[i]);
                    if (Textures[i] != null) Object.Destroy(Textures[i]);
                    Sprites[i] = null;
                    Textures[i] = null;
                }
            }
            _heldMask = 0;
        }
    }

    private static void Build(Kind kind)
    {
        int idx = (int)kind;
        Texture2D tex;
        Vector4 border = Vector4.zero;

        switch (kind)
        {
            case Kind.Vignette:
                tex = MakeVignette(256, 256);
                break;
            case Kind.SoftShadow:
                tex = MakeSoftShadow(128, 128, 36);
                border = new Vector4(36f, 36f, 36f, 36f);
                break;
            case Kind.IronPlate:
                tex = MakeIronPlate(512, 384);
                break;
            case Kind.Rivet:
                tex = MakeRivet(64, 64);
                break;
            case Kind.DialWell:
                tex = MakeDialWell(256, 128, 16);
                border = new Vector4(16f, 16f, 16f, 16f);
                break;
            case Kind.BrassWheel:
                tex = MakeBrassWheel(128, 256);
                break;
            case Kind.WheelShade:
                tex = MakeWheelShade(16, 128);
                break;
            case Kind.IronButton:
                tex = MakeIronButton(256, 96, 14, 12);
                border = new Vector4(14f, 12f, 14f, 12f);
                break;
            case Kind.WoodTable:
                tex = MakeWoodTable(512, 448);
                break;
            case Kind.AgedPaperMat:
                tex = MakeAgedPaperMat(256, 256, 24);
                border = new Vector4(24f, 24f, 24f, 24f);
                break;
            case Kind.AgedPaperPiece:
                tex = MakeAgedPaperPiece(192, 192, 18);
                border = new Vector4(18f, 18f, 18f, 18f);
                break;
            default:
                tex = MakePhotoBackPaper(384, 256);
                break;
        }

        tex.name = "PuzzleSkin_" + kind;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            border);
        sprite.name = "PuzzleSkinSprite_" + kind;
        sprite.hideFlags = HideFlags.DontSave;

        Textures[idx] = tex;
        Sprites[idx] = sprite;
    }

    // ---------------------------------------------------------------- deterministic noise & helpers

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7fffffff) * (1f / 2147483647f);
        }
    }

    private static float ValueNoise(float x, float y, int seed)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(ix, iy, seed);
        float b = Hash(ix + 1, iy, seed);
        float c = Hash(ix, iy + 1, seed);
        float d = Hash(ix + 1, iy + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float Fbm(float x, float y, int seed, int octaves)
    {
        float sum = 0f;
        float amp = 0.5f;
        float norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(x, y, seed + i * 19) * amp;
            norm += amp;
            x *= 2.03f;
            y *= 2.03f;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    private static float RoundedRectSignedDist(float px, float py, float halfW, float halfH, float radius)
    {
        float qx = Mathf.Abs(px) - (halfW - radius);
        float qy = Mathf.Abs(py) - (halfH - radius);
        float ox = Mathf.Max(qx, 0f);
        float oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    /// <summary>0 at edge0, 1 at edge1, as in shaders. Mathf.SmoothStep takes the two results, not the two edges.</summary>
    private static float Smooth(float edge0, float edge1, float x)
    {
        float k = Mathf.InverseLerp(edge0, edge1, x);
        return k * k * (3f - 2f * k);
    }

    private static Color32 ToByte(float r, float g, float b, float a)
    {
        return new Color32(
            (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
            (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
    }

    private static Texture2D FinishTexture(int w, int h, Color32[] pixels)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    // ---------------------------------------------------------------- shared atmosphere & shadow

    private static Texture2D MakeVignette(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float dy = (v - 0.53f) * 2f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float dx = (u - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx * 0.85f + dy * dy);
                float edge = Smooth(0.18f, 1.32f, r);
                float grain = (Hash(x, y, 17) - 0.5f) * 0.014f;
                float a = Mathf.Clamp01(0.56f + edge * 0.39f + grain);
                float warm = (1f - edge) * 0.028f;
                px[y * w + x] = ToByte(0.018f + warm, 0.016f + warm * 0.72f, 0.017f + warm * 0.42f, a);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeSoftShadow(int w, int h, int pad)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - pad;
        float halfH = h * 0.5f - pad;
        float invPad = 1f / Mathf.Max(1f, pad);

        for (int y = 0; y < h; y++)
        {
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float pxPos = x + 0.5f - w * 0.5f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 8f);
                float t = Mathf.Clamp01(1f - Mathf.Max(0f, d) * invPad);
                float alpha = t * t * (3f - 2f * t);
                alpha *= alpha * 0.92f;
                px[y * w + x] = ToByte(1f, 1f, 1f, alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    // ---------------------------------------------------------------- code lock skins

    private static Texture2D MakeIronPlate(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 4f;
        float halfH = h * 0.5f - 4f;

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;

                float edgeWobble = (Fbm(u * 14f, v * 14f, 31, 2) - 0.5f) * 2.2f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 14f) + edgeWobble;
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float pit = Fbm(u * 18f, v * 14f, 41, 4);
                float fine = Fbm(u * 54f, v * 42f, 83, 2);
                float rustNoise = Fbm(u * 7.5f + 2.1f, v * 6.5f + 1.3f, 97, 3);
                float brush = ValueNoise(u * 6f, v * 48f, 61);

                // Cold wrought iron base with subtle pitting
                float baseLum = 0.078f + pit * 0.055f + (fine - 0.5f) * 0.022f + (brush - 0.5f) * 0.010f;
                float r = baseLum * 0.96f;
                float g = baseLum * 0.99f;
                float b = baseLum * 1.07f;

                // Restrained warm torch falloff from upper-left
                float tx = u - 0.44f;
                float ty = v - 0.62f;
                float torch = Mathf.Exp(-(tx * tx * 2.1f + ty * ty * 2.4f));
                r += torch * 0.052f;
                g += torch * 0.041f;
                b += torch * 0.024f;

                // Worn outer chamfer & edge oxidation
                float inward = -d;
                float outerBevel = 1f - Smooth(0f, 9f, inward);
                float topLeftBias = Mathf.Clamp01((v - u) * 0.7f + 0.55f);
                float wearChip = Smooth(0.32f, 0.78f, Fbm(u * 26f, v * 22f, 113, 3));

                // Catch worn metallic sheen on top-left bevel, deepen shadow on bottom-right bevel
                float bevelLight = (topLeftBias * 2f - 1f) * outerBevel;
                float catchLight = Mathf.Max(0f, bevelLight) * (0.045f + wearChip * 0.065f);
                float bevelDark = Mathf.Max(0f, -bevelLight) * 0.055f + (1f - Smooth(0f, 2.5f, inward)) * 0.05f;
                r += catchLight * 1.05f - bevelDark;
                g += catchLight * 0.96f - bevelDark;
                b += catchLight * 0.84f - bevelDark;

                // Subtle stamped border groove ~22 px from outer rim
                float grooveDist = Mathf.Abs(inward - 22f);
                if (grooveDist < 3.5f)
                {
                    float gMask = 1f - grooveDist / 3.5f;
                    float grooveShade = inward < 22f ? -0.036f : 0.020f;
                    r += grooveShade * gMask;
                    g += grooveShade * gMask * 0.95f;
                    b += grooveShade * gMask * 0.90f;
                }

                // Patchy dark rust near edges and crevices
                float edgeBand = 1f - Smooth(6f, 44f, inward);
                float rust = Smooth(0.54f, 0.82f, rustNoise + edgeBand * 0.20f) * (0.35f + edgeBand * 0.55f);
                r = Mathf.Lerp(r, 0.145f + torch * 0.035f, rust * 0.55f);
                g = Mathf.Lerp(g, 0.088f + torch * 0.020f, rust * 0.55f);
                b = Mathf.Lerp(b, 0.056f + torch * 0.010f, rust * 0.55f);

                // Subtle edge vignette across the whole plate
                float cornerDark = Smooth(0.45f, 1.05f, Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 1.45f);
                float mul = 1f - cornerDark * 0.28f;
                px[y * w + x] = ToByte(Mathf.Clamp01(r * mul), Mathf.Clamp01(g * mul), Mathf.Clamp01(b * mul), alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeRivet(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        float cx = w * 0.5f;
        float cy = h * 0.5f;
        float radius = w * 0.34f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx;
                float dy = y + 0.5f - cy;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                // Soft contact shadow offset down-right
                float sdx = dx - 2.6f;
                float sdy = dy + 2.8f;
                float sdist = Mathf.Sqrt(sdx * sdx + sdy * sdy);
                float shadow = Smooth(radius + 6.5f, radius - 2f, sdist) * 0.68f;

                float bodyAlpha = Mathf.Clamp01((radius - dist) * 1.1f);
                if (bodyAlpha <= 0.001f)
                {
                    px[y * w + x] = shadow > 0.002f ? ToByte(0.02f, 0.018f, 0.016f, shadow) : new Color32(0, 0, 0, 0);
                    continue;
                }

                float nx = dx / radius;
                float ny = dy / radius;
                float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));

                // Torch from upper-left
                float ndotl = Mathf.Clamp01(-nx * 0.52f + ny * 0.66f + nz * 0.54f);
                float speck = Fbm(x * 0.25f, y * 0.25f, 131, 2);
                float dome = 0.065f + ndotl * 0.19f + Mathf.Pow(ndotl, 4f) * 0.075f + (speck - 0.5f) * 0.03f;

                // Darkened rim where rivet meets the iron plate
                float rim = Smooth(0.75f, 1.0f, dist / radius);
                dome *= 1f - rim * 0.52f;

                // Subtle forged slot crease across the dome
                float slot = Mathf.Abs(dy);
                float inSlot = (1f - Smooth(1.2f, 2.8f, slot)) * Smooth(radius * 0.78f, radius * 0.58f, Mathf.Abs(dx));
                dome -= inSlot * 0.085f;
                if (dy < -1.2f && dy > -3.2f && Mathf.Abs(dx) < radius * 0.72f) dome += 0.022f;

                float r = Mathf.Clamp01(dome * 1.04f);
                float g = Mathf.Clamp01(dome * 0.99f);
                float b = Mathf.Clamp01(dome * 0.95f);

                float outA = Mathf.Max(bodyAlpha, shadow);
                float blend = bodyAlpha;
                px[y * w + x] = ToByte(
                    Mathf.Lerp(0.02f, r, blend),
                    Mathf.Lerp(0.018f, g, blend),
                    Mathf.Lerp(0.016f, b, blend),
                    outA);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeDialWell(int w, int h, int pad)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 2f;
        float halfH = h * 0.5f - 2f;

        for (int y = 0; y < h; y++)
        {
            float py = y + 0.5f - h * 0.5f;
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float pxPos = x + 0.5f - w * 0.5f;
                float u = (x + 0.5f) / w;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 8f);
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inward = -d;
                float grain = (Fbm(u * 24f, v * 16f, 151, 2) - 0.5f) * 0.015f;

                // Deep recessed pit inside, thin worn metallic lip on bottom/right outer edge
                float r = 0.024f + grain;
                float g = 0.024f + grain;
                float b = 0.026f + grain;

                if (inward < 5f)
                {
                    float lip = 1f - inward / 5f;
                    bool litLip = (py < 0f && Mathf.Abs(py) > halfH - 6f) || (pxPos > 0f && Mathf.Abs(pxPos) > halfW - 6f);
                    float edgeAdd = litLip ? lip * 0.085f : -lip * 0.018f;
                    r += edgeAdd * 1.04f;
                    g += edgeAdd * 0.96f;
                    b += edgeAdd * 0.84f;
                }
                else if (inward < pad)
                {
                    float innerShadow = 1f - (inward - 5f) / Mathf.Max(1f, pad - 5f);
                    r *= 1f - innerShadow * 0.35f;
                    g *= 1f - innerShadow * 0.35f;
                    b *= 1f - innerShadow * 0.35f;
                }

                px[y * w + x] = ToByte(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeBrassWheel(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float ny = (v - 0.5f) * 2f; // -1 bottom .. +1 top
            float nz = Mathf.Sqrt(Mathf.Max(0.001f, 1f - ny * ny));
            float cyl = Mathf.Pow(nz, 0.78f);

            // Torchlight highlight band across the cylindrical equator (slightly above middle)
            float bandDist = (v - 0.54f) / 0.17f;
            float highlight = Mathf.Exp(-bandDist * bandDist);
            float microRidge = Mathf.Sin(v * 34f * Mathf.PI * 2f);

            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;

                // Subtle horizontal brushed brass grain & grime patina
                float brush = ValueNoise(u * 5f, v * 90f, 173);
                float tarnish = Fbm(u * 10f + 1.4f, v * 12f + 0.7f, 191, 3);

                // Knurled grip flanks on left & right edges, darker recessed centre strip for crisp digit contrast
                float flankDist = Mathf.Min(u, 1f - u);
                bool isFlank = flankDist < 0.135f;
                float grooveMask = 1f - Smooth(0f, 0.022f, Mathf.Abs(flankDist - 0.135f));

                float baseBrass = isFlank ? 0.245f : 0.185f;
                float shade = (baseBrass + highlight * (isFlank ? 0.155f : 0.095f)) * cyl;

                if (isFlank)
                {
                    // Horizontal knurling ridges shaded by cylindrical curvature
                    shade += microRidge * 0.048f * cyl;
                    // Slight vertical bevel along outer rim
                    float rimDark = 1f - Smooth(0f, 0.035f, flankDist);
                    shade *= 1f - rimDark * 0.55f;
                }
                else
                {
                    // Gentle horizontal cylindrical curvature across the center face
                    float cx = (u - 0.5f) * 2f;
                    shade *= 1f - cx * cx * 0.12f;
                }

                // Darken groove separating knurled flank from digit band
                shade *= 1f - grooveMask * 0.42f;

                // Apply brushed texture and aged tarnish
                shade *= 0.84f + brush * 0.18f + (tarnish - 0.5f) * 0.22f;

                // Aged brass hue: warm dull ochre-bronze at highlight, tarnished dark umber in shadow
                float r = shade * 1.18f;
                float g = shade * 0.91f;
                float b = shade * 0.50f;

                // Slightly cooler/darker oxidation near the top/bottom poles
                float poleDark = 1f - Smooth(0.02f, 0.16f, Mathf.Min(v, 1f - v));
                r *= 1f - poleDark * 0.50f;
                g *= 1f - poleDark * 0.52f;
                b *= 1f - poleDark * 0.48f;

                px[y * w + x] = ToByte(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeWheelShade(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float pole = Mathf.Abs(v - 0.5f) * 2f; // 0 middle .. 1 top/bottom edge
            // Keep middle 44% clear so the selected digit stays sharp and crisp, darken strongly toward poles
            float shadow = Smooth(0.36f, 1.0f, pole);
            float alpha = shadow * shadow * 0.82f;

            // Subtle warm torch sheen strip across the upper equator (very restrained)
            float glintDist = (v - 0.56f) / 0.055f;
            float glint = Mathf.Exp(-glintDist * glintDist) * 0.055f;

            for (int x = 0; x < w; x++)
            {
                if (alpha > glint)
                    px[y * w + x] = ToByte(0.02f, 0.015f, 0.010f, alpha);
                else
                    px[y * w + x] = ToByte(0.95f, 0.80f, 0.52f, glint);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeIronButton(int w, int h, int padX, int padY)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 2f;
        float halfH = h * 0.5f - 2f;

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 5f);
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inward = -d;
                float grain = Fbm(u * 22f, v * 14f, 211, 3);
                float grad = Mathf.Lerp(0.74f, 1.04f, v);
                float lum = (0.34f + (grain - 0.5f) * 0.09f) * grad;

                // Subtle top/left catchlight and dark underside bevel (neutral so caller tints it to iron or brass)
                float edge = 1f - Smooth(0f, 4.5f, inward);
                bool topOrLeft = (py > 0f && halfH - Mathf.Abs(py) < 5f) || (pxPos < 0f && halfW - Mathf.Abs(pxPos) < 5f);
                lum += topOrLeft ? edge * 0.14f : -edge * 0.16f;

                // Dark perimeter hairline
                float borderDark = 1f - Smooth(0f, 1.8f, inward);
                lum *= 1f - borderDark * 0.55f;

                // Keep inner slice area smooth
                float inner = Smooth(0f, Mathf.Min(padX, padY), inward);
                lum = Mathf.Lerp(lum, Mathf.Clamp(lum, 0.22f, 0.44f), inner * 0.25f);

                float c = Mathf.Clamp01(lum);
                px[y * w + x] = ToByte(c, c * 0.98f, c * 0.95f, alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    // ---------------------------------------------------------------- photograph table & paper skins

    private static Texture2D MakeWoodTable(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 3f;
        float halfH = h * 0.5f - 3f;
        float[] plankSplits = { 0.245f, 0.495f, 0.748f };

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;

                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 10f);
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // Which horizontal plank we're on, with subtle seam wobble
                float wobble = (ValueNoise(u * 6f, v * 4f, 233) - 0.5f) * 0.005f;
                float vw = v + wobble;
                int plank = 0;
                float minSeam = 1f;
                for (int p = 0; p < plankSplits.Length; p++)
                {
                    if (vw > plankSplits[p]) plank = p + 1;
                    float sd = Mathf.Abs(vw - plankSplits[p]);
                    if (sd < minSeam) minSeam = sd;
                }

                float plankOffset = plank * 17.3f;
                float plankTone = 0.88f + Hash(plank, 3, 251) * 0.22f;

                // Stretched wood grain along X with organic ring warping
                float warp = Fbm(u * 3.5f + plankOffset, v * 14f, 257, 3) * 1.8f;
                float ringPhase = (v * 34f + warp * 2.2f + plankOffset) * Mathf.PI;
                float rings = 0.5f + 0.5f * Mathf.Sin(ringPhase);
                float fibers = Fbm(u * 10f + plankOffset, v * 86f, 269, 3);
                float dirt = Fbm(u * 7f, v * 7f, 281, 3);

                float grain = rings * 0.42f + fibers * 0.58f;
                float lum = (0.060f + grain * 0.072f) * plankTone;
                lum *= 0.78f + dirt * 0.34f;

                // Dark recessed plank seams
                float seamDark = 1f - Smooth(0.0015f, 0.009f, minSeam);
                lum *= 1f - seamDark * 0.78f;

                // Warm torchlight pool centered slightly above middle
                float tx = u - 0.48f;
                float ty = v - 0.54f;
                float torch = Mathf.Exp(-(tx * tx * 2.3f + ty * ty * 2.2f));
                float r = lum * (1.36f + torch * 0.72f);
                float g = lum * (0.98f + torch * 0.48f);
                float b = lum * (0.64f + torch * 0.24f);

                // Darkened worn table border & subtle edge bevel
                float inward = -d;
                float edgeVignette = 1f - Smooth(4f, 52f, inward);
                float mul = 1f - edgeVignette * 0.45f;
                float rim = 1f - Smooth(0f, 5f, inward);
                bool topLeft = py > 0f || pxPos < 0f;
                float bevel = (topLeft ? 0.025f : -0.028f) * rim;

                px[y * w + x] = ToByte(
                    Mathf.Clamp01(r * mul + bevel),
                    Mathf.Clamp01(g * mul + bevel * 0.8f),
                    Mathf.Clamp01(b * mul + bevel * 0.6f),
                    alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeAgedPaperMat(int w, int h, int borderPx)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 2f;
        float halfH = h * 0.5f - 2f;

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;

                // Subtle ragged paper deckle along outer perimeter
                float deckle = (Fbm(u * 26f, v * 26f, 307, 2) - 0.5f) * 2.4f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 3f) + deckle;
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inward = -d;
                float fiber = Fbm(u * 22f, v * 22f, 313, 3);
                float foxing = Fbm(u * 8f + 3.2f, v * 8f + 1.9f, 331, 3);
                float stain = Smooth(0.62f, 0.85f, foxing);

                // Outer frame: aged yellowed photographic paper border; inner bed: darker warm sepia so dark silhouettes read cleanly
                float innerBlend = Smooth(borderPx - 6f, borderPx - 1f, inward);
                float borderTone = 0.54f + (fiber - 0.5f) * 0.12f - stain * 0.13f;
                float edgeBurn = 1f - Smooth(0f, 11f, inward);
                borderTone *= 1f - edgeBurn * 0.36f;

                float innerTone = 0.25f + (fiber - 0.5f) * 0.055f - stain * 0.045f;
                // Thin recessed inner shadow right inside the paper border
                float lipDist = inward - (borderPx - 3f);
                float innerLip = lipDist > 0f && lipDist < 6f ? (1f - lipDist / 6f) * 0.07f : 0f;
                innerTone -= innerLip;

                float lum = Mathf.Lerp(borderTone, innerTone, innerBlend);
                float r = lum * 1.14f;
                float g = lum * 1.00f;
                float b = lum * 0.78f;

                px[y * w + x] = ToByte(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakeAgedPaperPiece(int w, int h, int borderPx)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 2f;
        float halfH = h * 0.5f - 2f;

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;

                float deckle = (Fbm(u * 22f, v * 22f, 349, 2) - 0.5f) * 2.2f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 3f) + deckle;
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inward = -d;
                float fiber = Fbm(u * 18f, v * 18f, 359, 3);
                float stain = Smooth(0.60f, 0.86f, Fbm(u * 6f, v * 6f, 373, 3));
                float edgeBurn = 1f - Smooth(0f, borderPx, inward);

                // Neutral-warm aged paper so caller Image.color can tint placed vs loose vs missing states cleanly
                float lum = 0.88f + (fiber - 0.5f) * 0.14f - stain * 0.12f - edgeBurn * 0.24f;
                float r = lum * 1.04f;
                float g = lum * 0.98f;
                float b = lum * 0.87f;

                px[y * w + x] = ToByte(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), alpha);
            }
        }
        return FinishTexture(w, h, px);
    }

    private static Texture2D MakePhotoBackPaper(int w, int h)
    {
        Color32[] px = new Color32[w * h];
        float halfW = w * 0.5f - 2f;
        float halfH = h * 0.5f - 2f;

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float py = y + 0.5f - h * 0.5f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float pxPos = x + 0.5f - w * 0.5f;

                float deckle = (Fbm(u * 28f, v * 20f, 389, 2) - 0.5f) * 2.0f;
                float d = RoundedRectSignedDist(pxPos, py, halfW, halfH, 3f) + deckle;
                float alpha = Mathf.Clamp01(0.5f - d);
                if (alpha <= 0.001f)
                {
                    px[y * w + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float inward = -d;
                float fiber = Fbm(u * 28f, v * 20f, 401, 4);
                float mottling = Fbm(u * 6.5f + 1.1f, v * 5.0f + 2.4f, 419, 3);
                float edgeBurn = 1f - Smooth(0f, 26f, inward);

                // Warm matte 1985 photographic backing paper
                float shade = 0.78f + (fiber - 0.5f) * 0.09f + (mottling - 0.5f) * 0.11f - edgeBurn * 0.24f;

                // Subtle rejoined-tear creases across horizontal and vertical center
                float tearX = Mathf.Abs(u - 0.50f + (ValueNoise(u * 4f, v * 12f, 431) - 0.5f) * 0.025f);
                float tearY = Mathf.Abs(v - 0.50f + (ValueNoise(u * 12f, v * 4f, 439) - 0.5f) * 0.025f);
                float crease = (1f - Smooth(0.002f, 0.011f, tearX)) * 0.11f
                    + (1f - Smooth(0.002f, 0.013f, tearY)) * 0.11f;
                shade -= crease;

                // Slight yellowing & darkening along the outer aged border
                float r = shade * 1.05f;
                float g = shade * 0.97f;
                float b = shade * (0.84f - edgeBurn * 0.08f);

                px[y * w + x] = ToByte(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), alpha);
            }
        }
        return FinishTexture(w, h, px);
    }
}
