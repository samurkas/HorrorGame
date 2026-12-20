"""Old black-and-white television sounds for the living-room set: static hiss loop, power-on thunk, power-off."""
import numpy as np
from generate_horror_sfx import SR, save_wav, pink_noise, brown_noise, fft_bandpass, room_reverb


def make_tv_static_loop(seconds=6.0, seed=31):
    rng = np.random.default_rng(seed)
    n = int(seconds * SR)
    t = np.arange(n) / SR
    hiss = fft_bandpass(rng.standard_normal(n), 900, 9000) * 0.42
    body = fft_bandpass(pink_noise(n, rng), 180, 2600) * 0.22
    # The 50 Hz mains hum and its buzz, the 15.6 kHz line whistle of a CRT.
    hum = 0.05 * np.sin(2 * np.pi * 50 * t) + 0.025 * np.sign(np.sin(2 * np.pi * 100 * t))
    whine = 0.012 * np.sin(2 * np.pi * 15625 * t)
    # Slow surges as the signal tries to lock.
    surge = 0.75 + 0.25 * np.sin(2 * np.pi * 0.33 * t) * np.sin(2 * np.pi * 0.21 * t + 1.0)
    crackle = np.zeros(n)
    for _ in range(int(seconds * 14)):
        i = rng.integers(0, n - 400)
        crackle[i:i + 400] += rng.standard_normal(400) * np.exp(-np.arange(400) / 60.0) * rng.uniform(0.2, 0.7)
    x = (hiss + body) * surge + hum + whine + crackle * 0.35
    # Seamless loop: crossfade the tail into the head.
    f = int(0.25 * SR)
    x[:f] = x[:f] * np.linspace(0, 1, f) + x[-f:] * np.linspace(1, 0, f)
    x = x[:-f]
    peak = np.max(np.abs(x)) + 1e-9
    x = x * (0.8 / peak)
    import wave, os
    from generate_horror_sfx import OUT_DIR
    pcm = np.clip(x * 32767.0, -32768, 32767).astype(np.int16)
    with wave.open(os.path.join(OUT_DIR, "tv_static_loop.wav"), "wb") as wf:
        wf.setnchannels(1); wf.setsampwidth(2); wf.setframerate(SR); wf.writeframes(pcm.tobytes())
    print("Wrote tv_static_loop.wav")


def make_tv_power_on(seed=32):
    rng = np.random.default_rng(seed)
    n = int(1.6 * SR)
    t = np.arange(n) / SR
    click = np.zeros(n)
    click[:300] = rng.standard_normal(300) * np.exp(-np.arange(300) / 40.0)
    # Degauss: a low, heavy wobbling thunk that dies away.
    degauss = np.sin(2 * np.pi * 50 * t) * np.exp(-t * 2.6) * (0.6 + 0.4 * np.sin(2 * np.pi * 7 * t))
    degauss = degauss + 0.4 * fft_bandpass(brown_noise(n, rng), 30, 220) * np.exp(-t * 3.0)
    # The tube warming up: a rising whine and a rush of static.
    whine = 0.08 * np.sin(2 * np.pi * (9000 + 6000 * np.minimum(t / 0.6, 1)) * t) * np.minimum(t / 0.3, 1) * np.exp(-t * 1.5)
    rush = fft_bandpass(rng.standard_normal(n), 800, 8000) * np.clip((t - 0.25) / 0.4, 0, 1) * 0.35
    x = click * 0.9 + degauss * 0.9 + whine + rush
    save_wav("tv_power_on.wav", room_reverb(x, 0.35, 0.18))


def make_tv_power_off(seed=33):
    rng = np.random.default_rng(seed)
    n = int(1.1 * SR)
    t = np.arange(n) / SR
    click = np.zeros(n)
    click[:250] = rng.standard_normal(250) * np.exp(-np.arange(250) / 30.0)
    # The picture collapsing: a falling zap and a dying crackle.
    zap = 0.25 * np.sin(2 * np.pi * (2200 * np.exp(-t * 6) + 60) * t) * np.exp(-t * 5)
    crackle = fft_bandpass(rng.standard_normal(n), 1500, 9000) * np.exp(-t * 7) * 0.4
    thump = 0.5 * np.sin(2 * np.pi * 45 * t) * np.exp(-t * 9)
    save_wav("tv_power_off.wav", room_reverb(click + zap + crackle + thump, 0.3, 0.15))


if __name__ == "__main__":
    make_tv_static_loop()
    make_tv_power_on()
    make_tv_power_off()
