using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

/// <summary>Which built-in placeholder sound a scare action plays when no AudioClip is assigned.</summary>
public enum FootstepSurface { Wood, Stone, Dirt, Snow }

public enum ProceduralSound
{
    None,
    Knock,
    Thump,
    Scratch,
    Creak,
    BabyCry,
    CloseBreath,
    Whisper,
    HorrorSting
}

/// <summary>
/// Placeholder sound synthesis so every system can be tested before real recordings exist.
/// All generated AudioClips are cached by deterministic key so repeated calls (such as door knocks)
/// never leak native AudioClip allocations.
/// </summary>
[NoAutoStaticsCleanup]
public static class ProceduralAudio
{
    private const int Rate = 44100;
    private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDomain()
    {
        foreach (AudioClip c in Cache.Values)
            if (c != null) Object.Destroy(c);
        Cache.Clear();
    }

    private static AudioClip GetCached(string key, System.Func<AudioClip> factory)
    {
        if (Cache.TryGetValue(key, out AudioClip clip) && clip != null) return clip;
        clip = factory();
        Cache[key] = clip;
        return clip;
    }

    public static AudioClip Create(ProceduralSound sound)
    {
        switch (sound)
        {
            case ProceduralSound.Knock: return Knock(3, 0.42f);
            case ProceduralSound.Thump: return Thump();
            case ProceduralSound.Scratch: return Scratch();
            case ProceduralSound.Creak: return Creak();
            case ProceduralSound.BabyCry: return BabyCry();
            case ProceduralSound.CloseBreath: return CloseBreath();
            case ProceduralSound.Whisper: return Whisper();
            case ProceduralSound.HorrorSting: return HorrorSting();
            default: return null;
        }
    }

    /// <summary>Seamless looping wind: low-passed noise with slow gusts.</summary>
    public static AudioClip Wind(float seconds = 12f) => GetCached("wind_" + Mathf.RoundToInt(seconds * 10f), () =>
    {
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(11);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            // two gust cycles with integer counts so the loop point matches
            float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * 3f * t / seconds) + 0.15f * Mathf.Sin(2f * Mathf.PI * 7f * t / seconds + 1.3f);
            float cutoff = 0.012f + 0.02f * gust;
            lp1 += cutoff * (noise - lp1);
            lp2 += cutoff * (lp1 - lp2);
            d[i] = lp2 * gust * 9f;
        }
        CrossfadeLoop(d, (int)(0.5f * Rate));
        return Make("proc_wind", d);
    });

    /// <summary>Fire crackle loop: random short impulses over a faint rumble.</summary>
    public static AudioClip Crackle(float seconds = 6f) => GetCached("crackle_" + Mathf.RoundToInt(seconds * 10f), () =>
    {
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(5);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.004f * (noise - lp);
            d[i] = lp * 2.2f;
        }
        int pops = (int)(seconds * 14f);
        for (int p = 0; p < pops; p++)
        {
            int start = rng.Next(0, n - 3000);
            float amp = 0.25f + (float)rng.NextDouble() * 0.6f;
            int len = 150 + rng.Next(0, 900);
            for (int i = 0; i < len; i++)
                d[start + i] += (float)(rng.NextDouble() * 2.0 - 1.0) * amp * Mathf.Exp(-i / (len * 0.25f));
        }
        CrossfadeLoop(d, (int)(0.3f * Rate));
        return Make("proc_crackle", d);
    });

    /// <summary>Knuckles on a heavy wooden door (cached by count & spacing to prevent leaks).</summary>
    public static AudioClip Knock(int count, float spacing) => GetCached("knock_" + count + "_" + Mathf.RoundToInt(spacing * 100f), () =>
    {
        float seconds = count * spacing + 0.6f;
        float[] d = new float[(int)(seconds * Rate)];
        System.Random rng = new System.Random(3);
        for (int k = 0; k < count; k++)
        {
            int start = (int)(k * spacing * Rate);
            for (int i = 0; i < Rate / 4 && start + i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * 28f);
                float tone = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 170f * t) * 0.35f;
                float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 140f) * 0.6f;
                d[start + i] += (tone + click) * env;
            }
        }
        return Make("proc_knock_" + count, d);
    });

    /// <summary>One heavy thud (something falling / a door slam far away).</summary>
    public static AudioClip Thump() => GetCached("thump", () =>
    {
        float[] d = new float[(int)(1.2f * Rate)];
        System.Random rng = new System.Random(9);
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float tone = Mathf.Sin(2f * Mathf.PI * (58f - 18f * t) * t);
            float rumble = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 35f) * 0.5f;
            d[i] = (tone * Mathf.Exp(-t * 6f) + rumble) * 0.9f;
        }
        return Make("proc_thump", d);
    });

    /// <summary>One footstep: a short low thud plus a surface-dependent texture. Different seeds give variants.</summary>
    public static AudioClip Footstep(FootstepSurface surface, int seed) => GetCached("step_" + surface + "_" + seed, () =>
    {
        float dur = surface == FootstepSurface.Snow ? 0.32f : 0.28f;
        float[] d = new float[(int)(dur * Rate)];
        System.Random rng = new System.Random(seed * 31 + (int)surface);
        if (surface == FootstepSurface.Snow)
        {
            // Non-periodic dry snow compression crunch (heel press + toe squeak, zero robotic AM sine!)
            float lp1 = 0f, lp2 = 0f, prev = 0f;
            float turb = 0.5f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = Mathf.Clamp01(t / dur);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Smooth random grain modulation instead of periodic 28Hz sine
                turb += ((float)rng.NextDouble() - turb) * 0.015f;
                lp1 += (noise - lp1) * 0.22f;
                lp2 += (lp1 - lp2) * 0.06f;
                float bp = lp1 - lp2;
                float hi = (lp1 - prev) * 0.45f;
                prev = lp1;
                float heel = Mathf.Exp(-Mathf.Pow((u - 0.22f) / 0.16f, 2f));
                float toe = Mathf.Exp(-Mathf.Pow((u - 0.62f) / 0.22f, 2f)) * 0.72f;
                float env = (heel + toe) * (1f - u * 0.35f);
                d[i] = ((bp * 1.1f + hi * 0.35f) * (0.55f + turb * 0.9f) * env) * 0.85f;
            }
            return Make("proc_step_Snow" + seed, d);
        }

        float baseHz = surface == FootstepSurface.Stone ? 90f : surface == FootstepSurface.Wood ? 70f : 55f;
        baseHz *= 0.92f + (float)rng.NextDouble() * 0.16f;
        float lpf = 0f;
        float cutoff = surface == FootstepSurface.Stone ? 0.45f : surface == FootstepSurface.Wood ? 0.25f : 0.12f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * baseHz * t) * Mathf.Exp(-t * 28f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lpf += (noise - lpf) * cutoff;
            float texDecay = surface == FootstepSurface.Dirt ? 14f : 38f;
            float tex = lpf * Mathf.Exp(-t * texDecay) * (surface == FootstepSurface.Dirt ? 0.9f : 0.6f);
            d[i] = (thud * 0.7f + tex) * 0.8f;
        }
        return Make("proc_step_" + surface + seed, d);
    });

    /// <summary>Short crisp paper rustle when picking up or opening a note.</summary>
    public static AudioClip PaperTurn() => GetCached("paper_turn", () =>
    {
        float seconds = 0.16f;
        float[] d = new float[(int)(seconds * Rate)];
        System.Random rng = new System.Random(37);
        float lp = 0f, prev = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.28f * (noise - lp);
            float bp = lp - prev;
            prev = lp;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / seconds)) * Mathf.Exp(-t * 9f);
            d[i] = bp * env * 1.4f;
        }
        return Make("proc_paper_turn", d);
    });

    /// <summary>Slow scratching (nails or a comb dragged over wood).</summary>
    public static AudioClip Scratch() => GetCached("scratch", () =>
    {
        float seconds = 2.2f;
        float[] d = new float[(int)(seconds * Rate)];
        System.Random rng = new System.Random(21);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.35f * (noise - lp);
            float stroke = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 1.4f * t)), 2f);
            float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((seconds - t) * 4f);
            d[i] = (noise - lp) * stroke * env * 0.35f;
        }
        return Make("proc_scratch", d);
    });

    /// <summary>Muffled infant cry: three falling wails with vibrato and a breath between them. Heard through walls.</summary>
    public static AudioClip BabyCry() => GetCached("babycry", () =>
    {
        float seconds = 5.2f;
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(23);
        float phase = 0f, lp = 0f;
        float[] starts = { 0.1f, 1.85f, 3.5f };
        float[] lens = { 1.35f, 1.4f, 1.5f };
        for (int w = 0; w < 3; w++)
        {
            int s0 = (int)(starts[w] * Rate), len = (int)(lens[w] * Rate);
            float basePitch = 470f - w * 25f;
            for (int i = 0; i < len && s0 + i < n; i++)
            {
                float t = (float)i / len;
                float f = basePitch * (1.12f - 0.42f * t) * (1f + 0.035f * Mathf.Sin(2f * Mathf.PI * 6.5f * i / Rate));
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t * 14f) * Mathf.Pow(1f - t, 0.6f);
                float v = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2f * phase) + 0.45f * Mathf.Sin(3f * phase) + 0.3f * Mathf.Sin(5f * phase + 0.8f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.25f * (noise - lp);
                d[s0 + i] += (v * 0.22f + lp * 0.12f) * env;
            }
        }
        float m = 0f; for (int i = 0; i < n; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
        if (m > 0f) for (int i = 0; i < n; i++) d[i] /= m * 1.3f;
        return Make("proc_babycry", d);
    });

    /// <summary>Old wood creaking: a slow falling pitch with harmonics.</summary>
    public static AudioClip Creak() => GetCached("creak", () =>
    {
        float seconds = 1.6f;
        float[] d = new float[(int)(seconds * Rate)];
        float phase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float f = 210f - 70f * t + 12f * Mathf.Sin(t * 40f);
            phase += 2f * Mathf.PI * f / Rate;
            float env = Mathf.Sin(Mathf.PI * t / seconds);
            d[i] = (Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.3f * Mathf.Sin(3.1f * phase)) * env * 0.22f;
        }
        return Make("proc_creak", d);
    });

    /// <summary>Old bell-style phone ring: two bursts of a fast-trembling two-tone bell, then a pause (2.6 s).</summary>
    public static AudioClip PhoneRing() => GetCached("phonering", () =>
    {
        float[] d = new float[(int)(2.6f * Rate)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float cycle = Mathf.Repeat(t, 1.3f);
            float burst = cycle < 0.45f ? 1f : (cycle > 0.6f && cycle < 1.05f ? 1f : 0f);
            if (burst <= 0f) continue;
            float local = cycle < 0.45f ? cycle : cycle - 0.6f;
            float env = Mathf.Min(1f, local * 120f) * Mathf.Min(1f, (0.45f - local) * 120f);
            float trem = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            float tone = Mathf.Sin(2f * Mathf.PI * 1380f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 1720f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 2760f * t);
            d[i] = tone * trem * env * 0.22f;
        }
        return Make("proc_phonering", d);
    });

    /// <summary>Looping radio / line static used when the phone signal is bad.</summary>
    public static AudioClip StaticNoise(float seconds = 3f) => GetCached("static_" + Mathf.RoundToInt(seconds * 10f), () =>
    {
        float[] d = new float[(int)(seconds * Rate)];
        System.Random rng = new System.Random(77);
        float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float n = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * 0.55f;
            float crackle = rng.NextDouble() < 0.0008 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 2f : 0f;
            float swell = 0.55f + 0.45f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.7f);
            d[i] = (lp * 0.5f + crackle) * swell * 0.4f;
        }
        CrossfadeLoop(d, (int)(0.15f * Rate));
        return Make("proc_static", d);
    });

    /// <summary>Single heartbeat (lub-dub) of about 0.9 s; the tension system loops and speeds it up.</summary>
    public static AudioClip Heartbeat() => GetCached("heartbeat", () =>
    {
        float[] d = new float[(int)(0.9f * Rate)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = (float)i / Rate;
            float lub = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 22f);
            float t2 = t - 0.24f;
            float dub = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 44f * t2) * Mathf.Exp(-t2 * 26f) * 0.7f : 0f;
            d[i] = (lub + dub) * 0.9f;
        }
        return Make("proc_heartbeat", d);
    });

    /// <summary>Crisp mechanical brass toggle click for the retro flashlight.</summary>
    public static AudioClip SwitchClick() => GetCached("switch_click", () =>
    {
        int n = (int)(0.075f * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(101);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float snap1 = ((float)(rng.NextDouble() * 2.0 - 1.0) * 0.65f + Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.35f) * Mathf.Exp(-t * 190f);
            float t2 = t - 0.018f;
            float snap2 = t2 > 0f ? ((float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1650f * t2) * 0.5f) * Mathf.Exp(-t2 * 150f) : 0f;
            d[i] = (snap1 + snap2 * 0.85f) * 0.75f;
        }
        return Make("proc_switch_click", d);
    });

    /// <summary>Slow, organic freezing breath right behind the player's neck (2.2 s, zero sine buzz).</summary>
    public static AudioClip CloseBreath() => GetCached("close_breath", () =>
    {
        float seconds = 2.2f;
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(41);
        float lp1 = 0f, lp2 = 0f, lp3 = 0f, turb = 0.5f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            turb += ((float)rng.NextDouble() - turb) * 0.004f;
            float inh = t < 0.72f ? Mathf.Pow(Mathf.Sin(Mathf.PI * t / 0.72f), 1.3f) * 0.42f : 0f;
            float exh = (t >= 0.84f && t <= 2.12f) ? Mathf.Sin(Mathf.PI * (t - 0.84f) / 1.28f) * Mathf.Exp(-(t - 0.84f) * 0.55f) : 0f;
            float env = inh + exh;
            float cHi = t < 0.8f ? 0.16f : 0.10f;
            float cLo = t < 0.8f ? 0.035f : 0.022f;
            lp1 += cHi * (noise - lp1);
            lp2 += cHi * (lp1 - lp2);
            lp3 += cLo * (lp2 - lp3);
            float bp = lp2 - lp3;
            d[i] = bp * (0.65f + turb * 0.75f) * env * 4.5f;
        }
        return Make("proc_close_breath", d);
    });

    /// <summary>Eerie breathy wind-whisper murmuring in the dark (2.5 s, zero ring-mod artifacts).</summary>
    public static AudioClip Whisper() => GetCached("whisper", () =>
    {
        float seconds = 2.5f;
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(63);
        float lp1 = 0f, lp2 = 0f, turb = 0.5f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            turb += ((float)rng.NextDouble() - turb) * 0.005f;
            float s1 = (t > 0.15f && t < 1.05f) ? Mathf.Sin(Mathf.PI * (t - 0.15f) / 0.90f) : 0f;
            float s2 = (t > 1.25f && t < 2.30f) ? Mathf.Sin(Mathf.PI * (t - 1.25f) / 1.05f) * 0.85f : 0f;
            float env = s1 + s2;
            lp1 += 0.20f * (noise - lp1);
            lp2 += 0.055f * (lp1 - lp2);
            d[i] = (lp1 - lp2) * (0.65f + turb * 0.75f) * env * 2.8f;
        }
        return Make("proc_whisper", d);
    });

    /// <summary>Deep folk-horror sub-impact + breathy dark timber groan (1.9 s, no cheesy synth chord).</summary>
    public static AudioClip HorrorSting() => GetCached("horror_sting", () =>
    {
        float seconds = 1.9f;
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(89);
        float lp1 = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float sub = Mathf.Sin(2f * Mathf.PI * (44f - 14f * Mathf.Min(t, 1f)) * t) * Mathf.Exp(-t * 2.6f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += 0.035f * (noise - lp1);
            lp2 += 0.14f * (noise - lp2);
            float body = lp1 * Mathf.Exp(-t * 3.8f) * 3.6f;
            float rush = (lp2 - lp1) * Mathf.Exp(-t * 2.2f) * 1.4f;
            d[i] = (sub * 0.85f + body + rush) * 0.85f;
        }
        return Make("proc_horror_sting", d);
    });

    /// <summary>Seamless dark sub-bass infrasound & haunted house dread drone loop (14 s).</summary>
    public static AudioClip DreadDrone(float seconds = 14f) => GetCached("dread_drone_" + Mathf.RoundToInt(seconds), () =>
    {
        int n = (int)(seconds * Rate);
        float[] d = new float[n];
        System.Random rng = new System.Random(137);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            // Integer cycles per loop duration so loop seam is completely phase-aligned
            float base1 = Mathf.Sin(2f * Mathf.PI * (Mathf.Round(38f * seconds) / seconds) * t);
            float base2 = Mathf.Sin(2f * Mathf.PI * (Mathf.Round(41f * seconds) / seconds) * t + 0.7f);
            float fifth = Mathf.Sin(2f * Mathf.PI * (Mathf.Round(55f * seconds) / seconds) * t + 1.4f);
            float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 2f * t / seconds);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += 0.0045f * (noise - lp);
            d[i] = ((base1 * 0.52f + base2 * 0.36f + fifth * 0.16f) * swell + lp * 2.4f) * 0.65f;
        }
        CrossfadeLoop(d, (int)(0.8f * Rate));
        return Make("proc_dread_drone", d);
    });

    private static void CrossfadeLoop(float[] d, int fade)
    {
        // Blend the tail into the head so the loop point has no click.
        for (int i = 0; i < fade; i++)
        {
            float w = (float)i / fade;
            int tail = d.Length - fade + i;
            d[tail] = d[tail] * (1f - w) + d[i] * w;
        }
    }

    private static AudioClip Make(string name, float[] data)
    {
        float peak = 0.0001f;
        for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        float norm = peak > 0.95f ? 0.95f / peak : 1f;
        for (int i = 0; i < data.Length; i++) data[i] *= norm;
        AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
