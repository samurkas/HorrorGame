using System;

/// <summary>
/// Composes and plays the game's own music into sample arrays: a plucked long-necked lute, a breathy reed and a
/// drone, in the hicaz scale. Pure arithmetic without Unity types, so it can run on a worker thread (and be written
/// to a file outside Unity to listen to). No recordings, samples or generative models are involved.
/// </summary>
public static class MusicScore
{
    public const int Rate = 32000;

    /// <summary>Which piece to render.</summary>
    public enum Piece { Menu, Release, Unresolved, Fall }

    // Interval sizes in cents. Hicaz is written in the Turkish way: its second is a little high, its third a little low.
    private static readonly float[] Hicaz = { 0f, 113f, 385f, 498f, 702f, 815f, 996f };
    // The scale the released ending opens into.
    private static readonly float[] Rast = { 0f, 204f, 386f, 498f, 702f, 906f, 1088f };

    private const float Tonic = 73.416f;   // D2

    private struct Note
    {
        public float Beat, Length, Level;
        public int Degree;   // scale steps above the tonic; 7 = the octave
        public Note(float beat, int degree, float level, float length = 0f) { Beat = beat; Degree = degree; Level = level; Length = length; }
    }

    // Sixteen slow bars. The lute asks, waits, and asks again a little differently; the reed answers twice.
    private static readonly Note[] MenuLute =
    {
        new Note(0f, 7, 0.80f), new Note(1.5f, 8, 0.55f), new Note(2f, 9, 0.70f), new Note(3f, 8, 0.50f),
        new Note(4f, 7, 0.75f), new Note(6.5f, 6, 0.40f), new Note(7f, 7, 0.55f),
        new Note(9f, 11, 0.72f), new Note(10f, 10, 0.55f), new Note(10.5f, 9, 0.50f), new Note(11f, 8, 0.58f),
        new Note(12f, 7, 0.70f), new Note(12.02f, 0, 0.45f),
        new Note(20f, 9, 0.62f), new Note(21f, 10, 0.55f), new Note(22f, 11, 0.68f), new Note(23.5f, 12, 0.45f),
        new Note(24f, 11, 0.66f), new Note(26f, 9, 0.50f), new Note(26.5f, 8, 0.46f), new Note(27f, 9, 0.52f),
        new Note(28f, 8, 0.70f), new Note(28.02f, 1, 0.40f),
        new Note(36f, 14, 0.66f), new Note(37.5f, 13, 0.48f), new Note(38f, 12, 0.52f), new Note(39f, 11, 0.56f),
        new Note(40f, 12, 0.60f), new Note(41f, 11, 0.50f), new Note(41.5f, 10, 0.46f), new Note(42f, 9, 0.56f), new Note(43.5f, 8, 0.44f),
        new Note(44f, 7, 0.72f), new Note(44.02f, 0, 0.45f),
        new Note(52f, 7, 0.55f), new Note(53.5f, 8, 0.42f), new Note(54f, 9, 0.52f), new Note(55.5f, 8, 0.40f),
        new Note(56f, 7, 0.62f), new Note(56.02f, 0, 0.42f)
    };

    private static readonly Note[] MenuReed =
    {
        new Note(14f, 11, 0.55f, 3.2f), new Note(17f, 12, 0.42f, 1.4f), new Note(18.2f, 11, 0.45f, 2.2f),
        new Note(30f, 9, 0.50f, 2.6f), new Note(32.4f, 8, 0.48f, 3.2f),
        new Note(46f, 11, 0.50f, 2.4f), new Note(48.2f, 10, 0.42f, 1.2f), new Note(49.2f, 9, 0.44f, 1.2f), new Note(50.2f, 8, 0.48f, 3.0f),
        new Note(58f, 7, 0.40f, 4.2f)
    };

    private static readonly Note[] ReleaseLute =
    {
        new Note(0.5f, 0, 0.55f), new Note(1.5f, 4, 0.50f), new Note(2.5f, 7, 0.60f), new Note(3.5f, 9, 0.62f),
        new Note(5f, 11, 0.66f), new Note(6f, 10, 0.48f), new Note(6.5f, 9, 0.52f), new Note(8f, 8, 0.50f), new Note(9f, 7, 0.68f),
        new Note(9.03f, 4, 0.42f), new Note(9.06f, 0, 0.50f), new Note(11f, 14, 0.36f)
    };
    private static readonly Note[] ReleaseReed = { new Note(4f, 9, 0.40f, 2.6f), new Note(6.4f, 8, 0.36f, 1.6f), new Note(7.8f, 7, 0.44f, 5.0f) };

    private static readonly Note[] UnresolvedLute =
    {
        new Note(0.5f, 7, 0.60f), new Note(2f, 8, 0.48f), new Note(2.5f, 9, 0.56f), new Note(4f, 8, 0.58f),
        new Note(7f, 1, 0.50f), new Note(7.03f, 8, 0.52f)
    };
    private static readonly Note[] UnresolvedReed = { new Note(5f, 8, 0.44f, 5.2f) };

    private static readonly Note[] FallLute = { new Note(0.2f, 0, 0.75f), new Note(0.24f, 1, 0.55f) };

    /// <summary>Length of a piece in seconds. The menu piece repeats without a seam; the others die away.</summary>
    public static float Seconds(Piece piece)
    {
        switch (piece)
        {
            case Piece.Menu: return 64f * BeatOf(piece);
            case Piece.Release: return 22f;
            case Piece.Unresolved: return 18f;
            default: return 9f;
        }
    }

    public static bool Loops(Piece piece) => piece == Piece.Menu;

    private static float BeatOf(Piece piece) => piece == Piece.Menu ? 1.3125f : piece == Piece.Release ? 1.2f : 1.35f;

    /// <summary>Renders a piece as interleaved left/right samples at <see cref="Rate"/>.</summary>
    public static float[] Render(Piece piece)
    {
        int frames = (int)Math.Round(Seconds(piece) * Rate);
        bool loop = Loops(piece);
        float beat = BeatOf(piece);
        float[] left = new float[frames], right = new float[frames];
        var random = new Random(1985);

        switch (piece)
        {
            case Piece.Menu:
                Drone(left, right, 0.040f, false, loop);
                Lute(left, right, MenuLute, Hicaz, beat, 0.30f, loop, random);
                Reed(left, right, MenuReed, Hicaz, beat, 0.105f, loop, random);
                break;
            case Piece.Release:
                Drone(left, right, 0.042f, false, false);
                Lute(left, right, ReleaseLute, Rast, beat, 0.32f, false, random);
                Reed(left, right, ReleaseReed, Rast, beat, 0.120f, false, random);
                break;
            case Piece.Unresolved:
                Drone(left, right, 0.048f, false, false);
                Lute(left, right, UnresolvedLute, Hicaz, beat, 0.30f, false, random);
                Reed(left, right, UnresolvedReed, Hicaz, beat, 0.115f, false, random);
                break;
            default:
                Drone(left, right, 0.110f, true, false);
                Lute(left, right, FallLute, Hicaz, beat, 0.34f, false, random);
                break;
        }

        Room(left, right, loop);
        if (!loop) Edges(left, right, 0.6f, piece == Piece.Fall ? 4f : 6f);
        return Finish(left, right, piece == Piece.Menu ? 0.50f : 0.60f);
    }

    private static float Pitch(float[] scale, int degree)
    {
        int octave = degree / 7;
        return Tonic * (float)Math.Pow(2.0, octave + scale[degree % 7] / 1200.0);
    }

    // ---------- Instruments ----------

    /// <summary>Tonic, fifth and octave that swell against each other. In a loop every wave fits a whole number of times.</summary>
    private static void Drone(float[] left, float[] right, float level, bool sour, bool loop)
    {
        int n = left.Length;
        float seconds = n / (float)Rate;
        // frequency ratio, level, swells per piece, pan
        float[,] voices =
        {
            { 1f, 1.00f, 3f, 0.0f }, { 1.0035f, 0.70f, 4f, -0.5f }, { sour ? 1.0675f : 1.4983f, 0.55f, 5f, 0.45f },
            { 2.003f, 0.34f, 7f, 0.3f }, { sour ? 2.135f : 2.9966f, 0.16f, 6f, -0.35f }, { 0.5f, sour ? 0.9f : 0.35f, 2f, 0f }
        };
        for (int v = 0; v < voices.GetLength(0); v++)
        {
            double cycles = Tonic * voices[v, 0] * seconds;
            if (loop) cycles = Math.Round(cycles);
            double step = 2.0 * Math.PI * cycles / n;
            double swell = 2.0 * Math.PI * voices[v, 2] / n;
            float gain = level * voices[v, 1];
            float l = gain * (1f - Math.Max(0f, voices[v, 3])), r = gain * (1f + Math.Min(0f, voices[v, 3]));
            double start = v * 1.7;
            for (int i = 0; i < n; i++)
            {
                double a = step * i;
                double wave = Math.Sin(a) + 0.28 * Math.Sin(2.0 * a + 0.6) + 0.12 * Math.Sin(3.0 * a + 1.1);
                double breath = 0.62 + 0.38 * Math.Sin(swell * i + start);
                float s = (float)(wave * breath);
                left[i] += s * l;
                right[i] += s * r;
            }
        }
    }

    /// <summary>Plucked strings (Karplus-Strong), two to a course and slightly apart, as on a baglama.</summary>
    private static void Lute(float[] left, float[] right, Note[] notes, float[] scale, float beat, float level, bool loop, Random random)
    {
        foreach (Note note in notes)
        {
            float frequency = Pitch(scale, note.Degree);
            float seconds = note.Degree < 4 ? 7f : 5f;
            // The hand is never exactly on the beat.
            int start = (int)((note.Beat * beat + (float)random.NextDouble() * 0.018f) * Rate);
            float pan = -0.18f + 0.05f * (note.Degree - 7);
            for (int s = 0; s < 2; s++)
            {
                float detune = s == 0 ? 0.9991f : 1.0011f;
                float side = Math.Max(-0.6f, Math.Min(0.6f, pan + (s == 0 ? -0.12f : 0.12f)));
                Pluck(left, right, start + (int)(s * 0.006f * Rate), frequency * detune, seconds,
                    level * note.Level * 0.62f, side, 0.35f + 0.4f * note.Level, loop, random);
            }
        }
    }

    private static void Pluck(float[] left, float[] right, int start, float frequency, float seconds, float level, float pan,
        float brightness, bool loop, Random random)
    {
        // The softening filter below holds the string back by a part of a sample; the rest of the period is interpolated.
        const float Soften = 0.26f;   // 0.5 would be a dull gut string, 0 one that never loses its edge
        float period = Rate / frequency - Soften;
        int whole = (int)period;
        float part = period - whole;
        float[] line = new float[whole + 2];
        float low = 0f, mean = 0f;
        for (int i = 0; i < line.Length; i++)
        {
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            low += (noise - low) * brightness;   // a soft finger, not a plectrum
            line[i] = low;
            mean += low;
        }
        mean /= line.Length;
        for (int i = 0; i < line.Length; i++) line[i] -= mean;

        int count = (int)(seconds * Rate);
        float keep = (float)Math.Pow(0.001, 1.0 / (frequency * seconds));   // 60 dB down when the note ends
        float gl = level * (1f - Math.Max(0f, pan)), gr = level * (1f + Math.Min(0f, pan));
        int size = line.Length, write = 0;
        float previous = 0f, body = 0f;
        int n = left.Length;
        for (int i = 0; i < count; i++)
        {
            int a = write - whole; if (a < 0) a += size;
            int b = a - 1; if (b < 0) b += size;
            float delayed = i < whole + 1 ? line[i % size] : line[a] * (1f - part) + line[b] * part;
            float filtered = delayed * (1f - Soften) + previous * Soften;
            previous = delayed;
            line[write] = filtered * keep;
            if (++write == size) write = 0;

            body += (delayed - body) * 0.32f;   // the wooden bowl takes the edge off
            float s = 0.6f * delayed + 0.4f * body;
            if (i < 40) s *= i / 40f;
            int left0 = count - i;
            if (left0 < 1600) s *= left0 / 1600f;

            int at = start + i;
            if (at >= n) { if (!loop) return; at %= n; }
            left[at] += s * gl;
            right[at] += s * gr;
        }
    }

    /// <summary>A long reed note: few overtones, much air, a slow shake that comes late.</summary>
    private static void Reed(float[] left, float[] right, Note[] notes, float[] scale, float beat, float level, bool loop, Random random)
    {
        int n = left.Length;
        foreach (Note note in notes)
        {
            float frequency = Pitch(scale, note.Degree);
            int start = (int)(note.Beat * beat * Rate);
            int count = (int)(note.Length * beat * Rate);
            float attack = 0.35f * Rate, release = Math.Min(0.9f * Rate, count * 0.45f);
            double phase = random.NextDouble() * 6.28;
            float airLow = 0f, airBand = 0f;
            float cut = 2f * (float)Math.Sin(Math.PI * Math.Min(0.2, frequency * 2.0 / Rate));
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float shake = Math.Min(1f, Math.Max(0f, (t - 0.8f) / 1.2f));
                float scoop = t < 0.25f ? (0.25f - t) * 0.06f : 0f;   // each note is reached from just below
                double pitch = frequency * (1.0 - scoop) * (1.0 + 0.0065 * shake * Math.Sin(2.0 * Math.PI * 4.6 * t));
                phase += 2.0 * Math.PI * pitch / Rate;

                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                airLow += cut * airBand;
                airBand += cut * (noise - airLow - 0.45f * airBand);

                double tone = Math.Sin(phase) + 0.42 * Math.Sin(2.0 * phase) + 0.16 * Math.Sin(3.0 * phase) + 0.05 * Math.Sin(4.0 * phase);
                float envelope = Math.Min(1f, i / attack) * Math.Min(1f, (count - i) / release);
                envelope *= envelope * (3f - 2f * envelope);
                float s = ((float)tone * 0.8f + airBand * 0.33f) * envelope * level * note.Level;

                int at = start + i;
                if (at >= n) { if (!loop) return; at %= n; }
                left[at] += s * 0.82f;
                right[at] += s;
            }
        }
    }

    // ---------- Space and level ----------

    /// <summary>A small stone room: four feedback delays that feed each other. A loop is run twice, so it starts in its own echo.</summary>
    private static void Room(float[] left, float[] right, bool loop)
    {
        int n = left.Length;
        int[] lengths = { 1361, 1693, 2039, 2473 };   // 43 to 77 ms, without common divisors
        float[][] lines = new float[4][];
        for (int k = 0; k < 4; k++) lines[k] = new float[lengths[k]];
        int[] at = new int[4];
        float[] damp = new float[4], o = new float[4];
        float[] wetLeft = new float[n], wetRight = new float[n];
        for (int pass = loop ? 0 : 1; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    damp[k] += (lines[k][at[k]] - damp[k]) * 0.38f;
                    o[k] = damp[k];
                }
                float half = 0.5f * (o[0] + o[1] + o[2] + o[3]);
                float inLeft = left[i] * 0.5f, inRight = right[i] * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    lines[k][at[k]] = ((k & 1) == 0 ? inLeft : inRight) + (o[k] - half) * 0.86f;
                    if (++at[k] == lengths[k]) at[k] = 0;
                }
                if (pass == 0) continue;
                wetLeft[i] = o[0] + o[2] * 0.7f;
                wetRight[i] = o[1] + o[3] * 0.7f;
            }
        }
        for (int i = 0; i < n; i++) { left[i] += wetLeft[i] * 0.55f; right[i] += wetRight[i] * 0.55f; }
    }

    private static void Edges(float[] left, float[] right, float fadeIn, float fadeOut)
    {
        int n = left.Length, a = (int)(fadeIn * Rate), b = (int)(fadeOut * Rate);
        for (int i = 0; i < n; i++)
        {
            float g = 1f;
            if (i < a) g = i / (float)a;
            if (i > n - b) { float x = (n - i) / (float)b; g *= x * x; }
            left[i] *= g; right[i] *= g;
        }
    }

    private static float[] Finish(float[] left, float[] right, float peak)
    {
        float top = 1e-6f;
        for (int i = 0; i < left.Length; i++) top = Math.Max(top, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
        float gain = peak / top;
        float[] mixed = new float[left.Length * 2];
        for (int i = 0; i < left.Length; i++) { mixed[2 * i] = left[i] * gain; mixed[2 * i + 1] = right[i] * gain; }
        return mixed;
    }
}
