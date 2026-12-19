import os
import wave
import numpy as np

SR = 44100
# Repo-relative: this file lives in <project>/Tools/AudioSynth/.
PROJ = os.environ.get("ZEMHERI_PROJECT") or os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(PROJ, "Assets", "_Project", "Audio", "SFX")
os.makedirs(OUT_DIR, exist_ok=True)


def save_wav(filename, data):
    peak = np.max(np.abs(data)) + 1e-9
    if peak > 0.94:
        data = data * (0.94 / peak)
    # Soft saturation for warm analog character
    data = np.tanh(data * 1.15) / np.tanh(1.15)
    # Tiny 10ms fade-in/out to prevent clicks
    fade = min(int(0.01 * SR), len(data) // 10)
    if fade > 0:
        data[:fade] *= np.linspace(0, 1, fade)
        data[-fade:] *= np.linspace(1, 0, fade)
    pcm = np.clip(data * 32767.0, -32768, 32767).astype(np.int16)
    path = os.path.join(OUT_DIR, filename)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    print(f"Wrote {filename} ({len(data)/SR:.2f}s)")


def pink_noise(n, rng):
    w = rng.standard_normal(n)
    spec = np.fft.rfft(w)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(freqs, 20.0) ** 0.55
    scale[0] = 0.0
    y = np.fft.irfft(spec * scale, n=n)
    return y / (np.std(y) + 1e-9)


def brown_noise(n, rng):
    w = rng.standard_normal(n)
    spec = np.fft.rfft(w)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    scale = 1.0 / np.maximum(freqs, 18.0) ** 1.05
    scale[0] = 0.0
    y = np.fft.irfft(spec * scale, n=n)
    return y / (np.std(y) + 1e-9)


def fft_bandpass(x, f_lo, f_hi, order=2.0):
    n = len(x)
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    hp = 1.0 / (1.0 + (f_lo / np.maximum(freqs, 1e-3)) ** (2.0 * order)) if f_lo > 0 else 1.0
    lp = 1.0 / (1.0 + (freqs / max(f_hi, 1.0)) ** (2.0 * order)) if f_hi > 0 else 1.0
    filt = hp * lp
    filt[0] = 0.0
    return np.fft.irfft(spec * filt, n=n)


def formant_filter(x, formants):
    """Apply parallel vocal/cavity resonant formants: list of (freq, bandwidth, gain)."""
    n = len(x)
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    resp = np.zeros_like(freqs)
    for f0, bw, gain in formants:
        resp += gain / (1.0 + ((freqs - f0) / max(bw, 5.0)) ** 2)
    resp[0] = 0.0
    return np.fft.irfft(spec * resp, n=n)


def room_reverb(x, decay_s=0.65, wet=0.28, seed=7):
    rng = np.random.default_rng(seed)
    ir_len = int(decay_s * SR)
    t = np.arange(ir_len) / SR
    ir = pink_noise(ir_len, rng) * np.exp(-t / (decay_s * 0.28))
    ir = fft_bandpass(ir, 80, 2800, 1.5)
    # Early reflections of a timber village house
    for ms, g in [(11, 0.45), (23, 0.32), (37, 0.24), (58, 0.16)]:
        idx = int(ms * 0.001 * SR)
        if idx < ir_len:
            ir[idx] += g
    ir /= (np.sqrt(np.sum(ir ** 2)) + 1e-9)
    n_conv = len(x) + ir_len - 1
    n_fft = 1 << (n_conv - 1).bit_length()
    conv = np.fft.irfft(np.fft.rfft(x, n_fft) * np.fft.rfft(ir, n_fft), n_fft)[:len(x)]
    return x * (1.0 - wet) + conv * wet


def make_monster_pass_whoosh():
    rng = np.random.default_rng(101)
    dur = 2.6
    n = int(dur * SR)
    t = np.arange(n) / SR

    # Asymmetric rushing air envelope peaking at t=0.95s as entity sweeps past neck
    env = np.exp(-((t - 0.92) / 0.36) ** 2) + 0.42 * np.exp(-((t - 1.38) / 0.55) ** 2)
    # Slow irregular turbulence (non-periodic)
    turb = 0.72 + 0.28 * fft_bandpass(rng.standard_normal(n), 0.5, 9.0, 2.0)

    # Low air-displacement pressure wave
    low_air = fft_bandpass(brown_noise(n, rng), 32, 140, 2.0) * env * 1.15
    # Heavy fur/coat rushing mid-air
    mid_rush = fft_bandpass(pink_noise(n, rng), 180, 1450, 1.8) * env * turb * 0.85
    # High icy winter hiss peaking slightly earlier (Doppler feel)
    hi_env = np.exp(-((t - 0.82) / 0.26) ** 2)
    hi_ice = fft_bandpass(pink_noise(n, rng), 1800, 5200, 1.8) * hi_env * turb * 0.38

    # Subtle heavy floorboard groan as something tall steps past at t=0.72s and t=1.22s
    steps = np.zeros(n)
    for st, amp in [(0.68, 0.55), (1.18, 0.42)]:
        s0 = int(st * SR)
        slen = int(0.28 * SR)
        if s0 + slen < n:
            ts = np.arange(slen) / SR
            thud = fft_bandpass(brown_noise(slen, rng), 35, 110, 2.0) * np.exp(-ts * 16.0)
            grit = fft_bandpass(pink_noise(slen, rng), 250, 900, 1.5) * np.exp(-ts * 22.0) * 0.22
            steps[s0:s0 + slen] += (thud + grit) * amp

    out = low_air + mid_rush + hi_ice + steps
    out = room_reverb(out, decay_s=0.85, wet=0.30, seed=12)
    save_wav("monster_pass_whoosh.wav", out)


def make_monster_breath_close():
    rng = np.random.default_rng(202)
    dur = 2.6
    n = int(dur * SR)
    t = np.arange(n) / SR

    # Irregular breathing: sharp cold inhale (0.08..0.82s), pause, long wet raspy exhale (0.96..2.45s)
    inh = np.where((t > 0.08) & (t < 0.84), np.sin(np.pi * (t - 0.08) / 0.76) ** 1.4, 0.0) * 0.48
    exh = np.where((t > 0.94) & (t < 2.48),
                   (np.sin(np.pi * (t - 0.94) / 1.54) ** 0.9) * np.exp(-(t - 0.94) * 0.45), 0.0)

    # Organic non-periodic airflow turbulence
    raw = pink_noise(n, rng)
    turb = 0.78 + 0.35 * np.clip(fft_bandpass(rng.standard_normal(n), 2.0, 22.0, 2.0), -0.6, 0.8)

    # Vocal tract formants (hollow throat + breathy palate, zero metallic sine ring-mod!)
    inh_sound = formant_filter(raw, [(520, 180, 0.8), (1550, 320, 0.65), (3100, 500, 0.35)]) * inh * turb
    exh_sound = formant_filter(raw, [(340, 130, 1.0), (1120, 240, 0.75), (2550, 420, 0.40)]) * exh * turb

    # Subtle wet phlegm/rattle micro-impulses during exhale (stochastic, NOT periodic sine)
    rattle = np.zeros(n)
    pos = int(1.02 * SR)
    while pos < int(2.25 * SR):
        step = rng.integers(int(0.018 * SR), int(0.055 * SR))
        pos += step
        blen = rng.integers(180, 520)
        if pos + blen < n:
            tb = np.arange(blen) / SR
            burst = fft_bandpass(rng.standard_normal(blen), 140, 620, 1.5) * np.exp(-tb * 45.0)
            rattle[pos:pos + blen] += burst * rng.uniform(0.10, 0.28) * exh[pos]

    out = inh_sound + exh_sound + rattle * 0.8
    out = room_reverb(out, decay_s=0.45, wet=0.18, seed=22)
    save_wav("monster_breath_close.wav", out)


def make_monster_sting_dark():
    rng = np.random.default_rng(303)
    dur = 2.4
    n = int(dur * SR)
    t = np.arange(n) / SR

    # 1. Organic sub-impact: heavy resonant timber/earth hit (damped pitch-drop + brown noise body)
    freq = 44.0 * np.exp(-t * 1.4) + 26.0
    phase = 2.0 * np.pi * np.cumsum(freq) / SR
    sub = np.sin(phase) * np.exp(-t * 2.4) * (1.0 - np.exp(-t * 90.0)) * 0.85
    hit_noise = fft_bandpass(brown_noise(n, rng), 40, 240, 2.0) * np.exp(-t * 9.5) * 0.90

    # 2. Bowed iron/cello-like eerie dark scrape (filtered noise clusters, NO clean MIDI sine triad!)
    bow_env = (1.0 - np.exp(-t * 14.0)) * np.exp(-t * 1.55)
    bow_turb = 0.75 + 0.30 * fft_bandpass(rng.standard_normal(n), 1.5, 14.0, 2.0)
    bow_src = pink_noise(n, rng)
    # Narrowband dissonant bowed textures (noisy resonance, sounds like horror strings/iron)
    bow = formant_filter(bow_src, [
        (146.8, 12.0, 0.90),   # D3 dark cello body
        (207.6, 15.0, 0.72),   # G#3 tritone friction
        (422.0, 28.0, 0.45),   # eerie upper overtone
        (980.0, 85.0, 0.25),   # rosin scrape
    ]) * bow_env * bow_turb * 0.75

    # 3. Icy breath snap on impact
    snap = fft_bandpass(pink_noise(n, rng), 900, 3800, 1.5) * np.exp(-t * 12.0) * 0.35

    out = sub + hit_noise + bow + snap
    out = room_reverb(out, decay_s=1.35, wet=0.42, seed=33)
    save_wav("monster_sting_dark.wav", out)


def make_blood_cough(variant):
    rng = np.random.default_rng(400 + variant * 57)
    dur = 3.5
    n = int(dur * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)

    # Realistic 3-part cough -> wet retch/vomit heave -> ragged gasp
    if variant == 1:
        bursts = [
            # (start_s, length_s, kind, amp)
            (0.08, 0.34, "cough", 0.95),
            (0.52, 0.38, "cough", 1.00),
            (1.06, 0.68, "retch", 1.05),
            (1.88, 0.44, "spit", 0.82),
            (2.45, 0.85, "gasp", 0.52),
        ]
    else:
        bursts = [
            (0.06, 0.30, "cough", 0.90),
            (0.42, 0.32, "cough", 0.96),
            (0.84, 0.40, "cough", 0.88),
            (1.36, 0.74, "retch", 1.08),
            (2.26, 0.92, "gasp", 0.56),
        ]

    for start_s, blen_s, kind, amp in bursts:
        s0 = int(start_s * SR)
        blen = int(blen_s * SR)
        if s0 + blen >= n:
            blen = n - s0 - 1
        tb = np.arange(blen) / SR
        raw = pink_noise(blen, rng)

        if kind == "cough":
            # Explosive glottal onset + chest resonance + wet airway turbulence
            env = (1.0 - np.exp(-tb * 95.0)) * np.exp(-tb * 9.5)
            # Irregular low vocal-cord pulse train (105..140 Hz jittered)
            jitter = 1.0 + 0.14 * fft_bandpass(rng.standard_normal(blen), 5, 45, 1.5)
            f0 = (128.0 - 38.0 * (tb / blen_s)) * jitter
            ph = 2.0 * np.pi * np.cumsum(f0) / SR
            glottal = np.maximum(0.0, np.sin(ph)) ** 2.2 - 0.25
            src = raw * 0.78 + glottal * 0.42
            seg = formant_filter(src, [
                (410, 120, 1.15),
                (1180, 260, 0.85),
                (2350, 420, 0.48),
            ]) * env
            # Chest thump at onset
            seg += fft_bandpass(brown_noise(blen, rng), 60, 180, 2.0) * np.exp(-tb * 28.0) * 0.55

        elif kind == "retch":
            # Deep guttural throat constriction + wet liquid expulsion
            env = np.sin(np.pi * tb / blen_s) ** 0.75 * (1.0 - 0.35 * (tb / blen_s))
            f0 = 96.0 + 34.0 * np.sin(np.pi * tb / blen_s) - 24.0 * (tb / blen_s)
            f0 *= 1.0 + 0.16 * fft_bandpass(rng.standard_normal(blen), 8, 55, 1.5)
            ph = 2.0 * np.pi * np.cumsum(f0) / SR
            glottal = np.tanh(2.5 * np.sin(ph)) * 0.38
            src = raw * 0.72 + glottal
            seg = formant_filter(src, [
                (290, 95, 1.25),
                (880, 210, 0.90),
                (1950, 380, 0.45),
            ]) * env
            # Wet liquid gurgle/splatter micro-bubbles in second half
            wet = np.zeros(blen)
            p = int(0.18 * SR)
            while p < blen - 300:
                p += rng.integers(90, 420)
                wlen = rng.integers(80, 260)
                if p + wlen < blen:
                    tw = np.arange(wlen) / SR
                    bf = rng.uniform(550, 2600)
                    wet[p:p + wlen] += (np.sin(2.0 * np.pi * bf * tw) * 0.3 + rng.standard_normal(wlen) * 0.7) * np.exp(-tw * 55.0) * rng.uniform(0.18, 0.45)
            seg += fft_bandpass(wet, 450, 3400, 1.5) * 0.85

        elif kind == "spit":
            env = (1.0 - np.exp(-tb * 70.0)) * np.exp(-tb * 10.0)
            seg = formant_filter(raw, [(680, 220, 0.9), (1850, 380, 0.85), (3200, 550, 0.55)]) * env
            # Wet droplets
            seg += fft_bandpass(rng.standard_normal(blen), 1200, 4200, 1.5) * np.exp(-tb * 18.0) * 0.40

        else:  # gasp
            env = np.sin(np.pi * tb / blen_s) ** 1.3
            turb = 0.75 + 0.30 * fft_bandpass(rng.standard_normal(blen), 3, 25, 2.0)
            seg = formant_filter(raw, [(580, 190, 0.75), (1680, 340, 0.70), (3100, 520, 0.35)]) * env * turb

        out[s0:s0 + blen] += seg * amp

    out = room_reverb(out, decay_s=0.38, wet=0.16, seed=40 + variant)
    save_wav(f"blood_cough_{variant}.wav", out)


def make_blood_splat_floor():
    rng = np.random.default_rng(505)
    dur = 0.75
    n = int(dur * SR)
    out = np.zeros(n)
    # Main heavy liquid hit + 7 smaller trailing droplets hitting wooden floorboards
    drops = [(0.02, 1.0, 1.0), (0.06, 0.65, 0.75), (0.11, 0.48, 0.65),
             (0.18, 0.35, 0.55), (0.27, 0.28, 0.45), (0.38, 0.20, 0.40), (0.51, 0.14, 0.35)]
    for st, amp, size in drops:
        s0 = int(st * SR)
        dlen = int((0.06 + 0.08 * size) * SR)
        if s0 + dlen < n:
            td = np.arange(dlen) / SR
            splat = fft_bandpass(pink_noise(dlen, rng), 650, 3800, 1.5) * np.exp(-td * (38.0 / size))
            wood = fft_bandpass(brown_noise(dlen, rng), 90, 280, 2.0) * np.exp(-td * 48.0) * 0.45 * size
            out[s0:s0 + dlen] += (splat + wood) * amp
    out = room_reverb(out, decay_s=0.35, wet=0.18, seed=55)
    save_wav("blood_splat_floor.wav", out)


def make_stone_steps():
    for idx in range(1, 4):
        rng = np.random.default_rng(600 + idx * 31)
        dur = 0.28
        n = int(dur * SR)
        t = np.arange(n) / SR
        # Heel strike (0.01s) + sole grit (0.055s)
        heel = fft_bandpass(brown_noise(n, rng), 70, 320, 2.0) * np.exp(-t * 42.0) * 0.85
        grit = fft_bandpass(pink_noise(n, rng), 900, 4200, 1.5) * np.exp(-((t - 0.035) / 0.028) ** 2) * 0.38
        sole_t = np.maximum(0.0, t - 0.055)
        sole = np.where(t > 0.055, fft_bandpass(pink_noise(n, rng), 120, 750, 1.8) * np.exp(-sole_t * 34.0) * 0.50, 0.0)
        out = room_reverb(heel + grit + sole, decay_s=0.45, wet=0.26, seed=60 + idx)
        save_wav(f"step_stone_{idx}.wav", out)


def make_mirror_crack():
    rng = np.random.default_rng(707)
    dur = 1.65
    n = int(dur * SR)
    out = np.zeros(n)
    # Sharp glass fracture cascade (initial impact + spiderweb crack splits)
    cracks = [(0.05, 1.0), (0.075, 0.72), (0.11, 0.58), (0.16, 0.48),
              (0.24, 0.42), (0.36, 0.32), (0.54, 0.24), (0.78, 0.16)]
    for st, amp in cracks:
        s0 = int(st * SR)
        clen = int(0.18 * SR)
        if s0 + clen < n:
            tc = np.arange(clen) / SR
            snap = fft_bandpass(rng.standard_normal(clen), 2200, 9500, 1.5) * np.exp(-tc * 65.0)
            # Subtle crystalline glass ring (high damped harmonics)
            f1 = rng.uniform(3200, 4600)
            f2 = rng.uniform(5400, 7200)
            ring = (np.sin(2.0 * np.pi * f1 * tc) * 0.35 + np.sin(2.0 * np.pi * f2 * tc) * 0.25) * np.exp(-tc * 32.0)
            out[s0:s0 + clen] += (snap * 0.9 + ring * 0.35) * amp
    out = room_reverb(out, decay_s=0.80, wet=0.30, seed=77)
    save_wav("mirror_crack.wav", out)


def make_funeral_wind_shovel():
    rng = np.random.default_rng(808)
    dur = 7.5
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Cold solemn mountain valley wind
    gust = 0.55 + 0.30 * np.sin(2.0 * np.pi * t / 7.5) + 0.15 * fft_bandpass(rng.standard_normal(n), 0.2, 1.2, 2.0)
    wind = fft_bandpass(pink_noise(n, rng), 90, 620, 1.8) * gust * 0.55
    # Two muffled frozen-earth shovel thuds onto wooden coffin lid (at 1.8s and 4.4s)
    thuds = np.zeros(n)
    for st, amp in [(1.75, 0.72), (4.35, 0.62)]:
        s0 = int(st * SR)
        tlen = int(0.55 * SR)
        if s0 + tlen < n:
            tt = np.arange(tlen) / SR
            wood_box = fft_bandpass(brown_noise(tlen, rng), 45, 165, 2.0) * np.exp(-tt * 10.5) * 0.95
            gravel = fft_bandpass(pink_noise(tlen, rng), 450, 2600, 1.5) * np.exp(-((tt - 0.08) / 0.10) ** 2) * 0.35
            thuds[s0:s0 + tlen] += (wood_box + gravel) * amp
    out = room_reverb(wind + thuds, decay_s=1.1, wet=0.25, seed=88)
    save_wav("funeral_wind_shovel.wav", out)


if __name__ == "__main__":
    make_monster_pass_whoosh()
    make_monster_breath_close()
    make_monster_sting_dark()
    make_blood_cough(1)
    make_blood_cough(2)
    make_blood_splat_floor()
    make_stone_steps()
    make_mirror_crack()
    make_funeral_wind_shovel()
    print("All organic horror SFX generated successfully.")
