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
    if peak > 0.93:
        data = data * (0.93 / peak)
    data = np.tanh(data * 1.12) / np.tanh(1.12)
    fade = min(int(0.008 * SR), len(data) // 12)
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
    rms = np.sqrt(np.mean((pcm / 32767.0) ** 2))
    print(f"Wrote {filename} ({len(data)/SR:.2f}s, rms={rms:.3f})")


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
    for ms, g in [(11, 0.45), (23, 0.32), (37, 0.24), (58, 0.16)]:
        idx = int(ms * 0.001 * SR)
        if idx < ir_len:
            ir[idx] += g
    ir /= (np.sqrt(np.sum(ir ** 2)) + 1e-9)
    n_conv = len(x) + ir_len - 1
    n_fft = 1 << (n_conv - 1).bit_length()
    conv = np.fft.irfft(np.fft.rfft(x, n_fft) * np.fft.rfft(ir, n_fft), n_fft)[:len(x)]
    return x * (1.0 - wet) + conv * wet


def make_candle_puff():
    rng = np.random.default_rng(1101)
    dur = 0.85
    n = int(dur * SR)
    t = np.arange(n) / SR
    puff_env = np.exp(-((t - 0.18) / 0.11) ** 2) * 0.95
    air = formant_filter(pink_noise(n, rng), [(380, 180, 0.9), (1200, 420, 0.65), (2900, 700, 0.35)]) * puff_env
    sizzle_env = np.exp(-np.maximum(0.0, t - 0.26) * 9.0) * (t >= 0.24)
    sizzle = fft_bandpass(rng.standard_normal(n), 3200, 8500, 1.5) * sizzle_env * 0.22
    out = room_reverb(air + sizzle, decay_s=0.35, wet=0.18, seed=11)
    save_wav("candle_puff.wav", out)


def make_door_knocks(filename, times, amp_scale=1.0, seed=1201):
    rng = np.random.default_rng(seed)
    dur = times[-1] + 0.65
    n = int(dur * SR)
    out = np.zeros(n)
    for idx, st in enumerate(times):
        s0 = int(st * SR)
        klen = int(0.32 * SR)
        if s0 + klen >= n:
            klen = n - s0 - 1
        tk = np.arange(klen) / SR
        # Deep hollow timber door body + sharp wooden knuckle crack
        f_body = rng.uniform(86.0, 98.0)
        f_mid = rng.uniform(195.0, 225.0)
        body = (np.sin(2 * np.pi * f_body * tk) * 0.8 + np.sin(2 * np.pi * f_mid * tk) * 0.35) * np.exp(-tk * 26.0)
        wood_thump = fft_bandpass(brown_noise(klen, rng), 55, 290, 2.0) * np.exp(-tk * 34.0) * 1.25
        crack = fft_bandpass(pink_noise(klen, rng), 650, 2600, 1.8) * np.exp(-tk * 95.0) * 0.65
        gain = amp_scale * rng.uniform(0.88, 1.05) * (1.0 + 0.08 * idx)
        out[s0:s0 + klen] += (body * 0.55 + wood_thump + crack) * gain
    out = room_reverb(out, decay_s=0.72, wet=0.32, seed=seed + 3)
    save_wav(filename, out)


def make_door_handle_rattle():
    rng = np.random.default_rng(1301)
    dur = 1.45
    n = int(dur * SR)
    out = np.zeros(n)
    # 6 metallic latch clanks as someone violently jiggles the locked front door handle
    hits = [0.06, 0.20, 0.36, 0.54, 0.78, 0.98]
    for st in hits:
        s0 = int(st * SR)
        hlen = int(0.16 * SR)
        if s0 + hlen >= n:
            continue
        th = np.arange(hlen) / SR
        # Rusted iron latch rattle (metallic noise resonances) + door frame thud
        metal = formant_filter(rng.standard_normal(hlen), [
            (720, 45, 0.7), (1480, 80, 0.9), (2640, 120, 0.8), (4350, 180, 0.5)
        ]) * np.exp(-th * 38.0)
        frame = fft_bandpass(brown_noise(hlen, rng), 50, 190, 2.0) * np.exp(-th * 28.0) * 0.85
        out[s0:s0 + hlen] += (metal * 0.65 + frame) * rng.uniform(0.75, 1.05)
    out = room_reverb(out, decay_s=0.55, wet=0.25, seed=13)
    save_wav("door_handle_rattle.wav", out)


def make_clock_tick():
    rng = np.random.default_rng(1401)
    dur = 1.0
    n = int(dur * SR)
    out = np.zeros(n)
    for st, f_hi, amp in [(0.05, 2900.0, 0.85), (0.55, 2350.0, 0.68)]:
        s0 = int(st * SR)
        clen = int(0.055 * SR)
        tc = np.arange(clen) / SR
        click = formant_filter(rng.standard_normal(clen), [(f_hi, 180, 1.0), (f_hi * 1.7, 260, 0.45)]) * np.exp(-tc * 115.0)
        wood = fft_bandpass(brown_noise(clen, rng), 180, 620, 1.8) * np.exp(-tc * 75.0) * 0.35
        out[s0:s0 + clen] += (click + wood) * amp
    save_wav("clock_tick.wav", out)


def make_clock_gong():
    rng = np.random.default_rng(1501)
    dur = 4.5
    n = int(dur * SR)
    out = np.zeros(n)
    # 3 solemn antique grandfather/wall clock chimes for 03:00
    for st in [0.10, 1.35, 2.60]:
        s0 = int(st * SR)
        glen = n - s0
        tg = np.arange(glen) / SR
        # Warm brass coil chime (slightly inharmonic antique bell partials)
        chime = (
            np.sin(2 * np.pi * 220.0 * tg) * np.exp(-tg * 1.35) * 0.85
            + np.sin(2 * np.pi * 442.5 * tg) * np.exp(-tg * 2.1) * 0.42
            + np.sin(2 * np.pi * 668.0 * tg) * np.exp(-tg * 3.2) * 0.22
            + np.sin(2 * np.pi * 110.0 * tg) * np.exp(-tg * 1.1) * 0.35
        )
        hammer = fft_bandpass(pink_noise(glen, rng), 400, 1800, 1.5) * np.exp(-tg * 55.0) * 0.30
        out[s0:s0 + glen] += (chime + hammer) * 0.62
    out = room_reverb(out, decay_s=1.2, wet=0.35, seed=15)
    save_wav("clock_gong.wav", out)


def make_tape_sfx():
    rng = np.random.default_rng(1601)
    # 1. Button clunk
    dur = 0.55
    n = int(dur * SR)
    out = np.zeros(n)
    for st, f0, amp in [(0.04, 1150, 0.9), (0.11, 2100, 0.65), (0.24, 620, 0.5)]:
        s0 = int(st * SR)
        clen = int(0.06 * SR)
        tc = np.arange(clen) / SR
        out[s0:s0 + clen] += formant_filter(rng.standard_normal(clen), [(f0, 180, 1.0), (f0 * 2.1, 250, 0.4)]) * np.exp(-tc * 90.0) * amp
    save_wav("tape_motor_click.wav", out)

    # 2. Warm analog tape hiss loop (4s)
    nh = int(4.0 * SR)
    hiss = fft_bandpass(pink_noise(nh, rng), 600, 5200, 1.5) * 0.14
    motor = fft_bandpass(brown_noise(nh, rng), 55, 130, 2.0) * 0.08
    loop = hiss + motor
    fade = int(0.2 * SR)
    w = np.linspace(0, 1, fade)
    loop[-fade:] = loop[-fade:] * (1 - w) + loop[:fade] * w
    save_wav("tape_hiss_loop.wav", loop)


def make_well_echo():
    rng = np.random.default_rng(1701)
    dur = 3.4
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Deep hollow stone tube wind resonance + eerie cold water drip + hollow echo breath
    tube = formant_filter(pink_noise(n, rng), [(138, 18, 0.9), (276, 26, 0.6), (415, 38, 0.35)])
    env = np.sin(np.pi * t / dur) ** 0.8
    breath = formant_filter(pink_noise(n, rng), [(420, 140, 0.7), (1280, 280, 0.5)]) * np.exp(-((t - 1.35) / 0.42) ** 2) * 0.75
    # Cold water drop echoing inside stone well at t=0.65s and 2.15s
    drips = np.zeros(n)
    for st, amp in [(0.65, 0.55), (2.15, 0.38)]:
        s0 = int(st * SR)
        dlen = int(0.14 * SR)
        td = np.arange(dlen) / SR
        f = 950.0 + 750.0 * (td / 0.14)
        ph = 2 * np.pi * np.cumsum(f) / SR
        drips[s0:s0 + dlen] += np.sin(ph) * np.exp(-td * 34.0) * amp
    out = room_reverb(tube * env * 0.45 + breath + drips, decay_s=1.8, wet=0.55, seed=17)
    save_wav("well_echo_eerie.wav", out)


def make_breath_hold_gasp():
    rng = np.random.default_rng(1801)
    dur = 1.65
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Sharp desperate inhale (0.05..0.68s) + shaky exhale (0.82..1.55s)
    inh = np.where((t > 0.05) & (t < 0.70), np.sin(np.pi * np.clip((t - 0.05) / 0.65, 0, 1)) ** 1.2, 0.0)
    exh = np.where((t > 0.82) & (t < 1.56), np.sin(np.pi * np.clip((t - 0.82) / 0.74, 0, 1)) ** 1.1, 0.0) * 0.55
    raw = pink_noise(n, rng)
    turb = 0.80 + 0.25 * fft_bandpass(rng.standard_normal(n), 3, 28, 2.0)
    sound = formant_filter(raw, [(520, 160, 0.9), (1550, 320, 0.8), (2950, 500, 0.45)]) * (inh + exh) * turb
    out = room_reverb(sound, decay_s=0.32, wet=0.14, seed=18)
    save_wav("breath_hold_gasp.wav", out)


def make_attic_comb_drag():
    rng = np.random.default_rng(1901)
    dur = 3.2
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Two slow heavy passes of iron comb teeth dragging across wooden ceiling beams
    p1 = np.exp(-((t - 0.85) / 0.42) ** 2)
    p2 = np.exp(-((t - 2.15) / 0.48) ** 2) * 0.88
    env = p1 + p2
    raw = pink_noise(n, rng)
    # Metallic tooth friction + wooden joist resonance
    iron = formant_filter(raw, [(820, 90, 0.65), (1950, 180, 0.85), (3450, 260, 0.60)]) * env
    wood = fft_bandpass(brown_noise(n, rng), 90, 320, 1.8) * env * 0.72
    out = room_reverb(iron * 0.7 + wood, decay_s=0.75, wet=0.32, seed=19)
    save_wav("attic_comb_drag.wav", out)


def make_dawn_wind_calm():
    rng = np.random.default_rng(2001)
    dur = 5.5
    n = int(dur * SR)
    t = np.arange(n) / SR
    # Soft thawing winter morning breeze + faint warm drone swell + soft snow-melt drips
    breeze = fft_bandpass(pink_noise(n, rng), 140, 880, 1.8) * (0.28 + 0.14 * np.sin(2 * np.pi * t / 5.5))
    # Gentle warm harmonic fifth pad (soft dawn relief)
    pad_env = np.sin(np.pi * t / dur) ** 0.7
    pad = (np.sin(2 * np.pi * 146.8 * t) * 0.45 + np.sin(2 * np.pi * 220.0 * t) * 0.35 + np.sin(2 * np.pi * 293.7 * t) * 0.18) * pad_env * 0.18
    # Melting icicle water drips off the roof eaves
    drips = np.zeros(n)
    for st in [0.9, 1.85, 2.75, 3.6, 4.45]:
        s0 = int(st * SR)
        dlen = int(0.08 * SR)
        td = np.arange(dlen) / SR
        f = 1350.0 + 620.0 * (td / 0.08)
        drips[s0:s0 + dlen] += np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-td * 48.0) * 0.25
    out = room_reverb(breeze + pad + drips, decay_s=1.1, wet=0.35, seed=20)
    save_wav("dawn_wind_calm.wav", out)


if __name__ == "__main__":
    make_candle_puff()
    make_door_knocks("door_knock_wood.wav", [0.12, 0.72, 1.32], 1.0, 1201)
    make_door_knocks("door_knock_angry.wav", [0.06, 0.32, 0.56, 0.80, 1.05], 1.15, 1255)
    make_door_handle_rattle()
    make_clock_tick()
    make_clock_gong()
    make_tape_sfx()
    make_well_echo()
    make_breath_hold_gasp()
    make_attic_comb_drag()
    make_dawn_wind_calm()
    print("All Phase 1-5 organic foley WAVs generated.")
