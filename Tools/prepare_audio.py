"""
Prepares recorded sound effects and voices for the game: cuts the silence in front of the sound, keeps one hit of a
recording that holds several, brings every file to a common loudness and writes it back under the same name (so Unity
keeps every reference).

  python prepare_audio.py <pylib with miniaudio + lameenc + numpy> <folder with the untouched files> <Assets/_Project/Audio> [names,that,begin]

Always reads from the untouched files, so it can be run again after a change in the table below.
"""
import glob, os, sys, wave

sys.path.insert(0, sys.argv[1])
import lameenc
import miniaudio
import numpy as np

RATE = 44100
HOP = 441  # 10 ms


class Rule:
    """
    peak:   wanted level (dBFS) of the loudest 10 ms, for hits and creaks
    rms:    wanted average level instead, for long textures and loops
    floor:  how far below the loudest moment the sound counts as started (dB)
    start/end: seconds in the untouched file; None = found by level / until it has died away
    pre:    seconds kept in front of the found start
    """
    def __init__(self, peak=None, rms=None, floor=28, start=None, end=None, pre=0.012, trim=True, fade=0.05, out=None, wav=False):
        self.__dict__.update(locals())


HIT, SOFT, STEP, SNOW = -11, -17, -18, -21
RULES = {
    # footsteps: one step per file
    "step_wood_1": Rule(STEP, start=0.98, end=1.46), "step_wood_2": Rule(STEP, start=0.29, end=0.72),
    "step_wood_3": Rule(STEP, start=0.59, end=1.02), "step_wood_4": Rule(STEP, start=0.05, end=0.48),
    "step_wood_5": Rule(STEP, start=0.25, end=0.68),
    "step_snow_1": Rule(SNOW, start=0.72, end=1.20, fade=0.12), "step_snow_2": Rule(SNOW, start=0.72, end=1.22, fade=0.12),
    "step_snow_3": Rule(SNOW, start=0.54, end=1.02, fade=0.12),
    # doors and the house
    "door_open": Rule(-20, end=2.3, fade=0.9), "door_locked": Rule(-15), "floor_creak": Rule(-16), "house_creak": Rule(-19, floor=22),
    "door_close": Rule(-10, start=0.22),
    "heavy_thud_above_*": Rule(-8, floor=20), "stones_fall_*": Rule(-10), "wood_knock_inside_*": Rule(HIT), "phone_ring": Rule(-8),
    "nail_tap_glass_*": Rule(-14), "claws_ceiling_*": Rule(-14, floor=25, pre=0.06),
    "bone_crack_1": Rule(-10, start=3.00, end=4.10), "bone_crack_2": Rule(-10, start=3.20, end=4.0), "bone_crack_4": Rule(-10, end=1.25),
    "child_run_wood_*": Rule(-14, floor=22), "child_hum_*": Rule(-16, floor=26), "baby_cry": Rule(-17),
    "cloth_fall_*": Rule(-19, floor=24), "cloth_drag_*": Rule(rms=-30, floor=34), "breath_shiver_old_*": Rule(-16, floor=24),
    "whisper_many_*": Rule(rms=-29, floor=20),
    "stove_loop": Rule(rms=-34, trim=False, wav=True),
    # things the player handles
    "item_pickup_1": Rule(-20, floor=40, fade=0.1), "item_pickup_2": Rule(-20, floor=40, fade=0.1), "item_pickup_3": Rule(-20, floor=40, fade=0.1),
    "iron_set_down_*": Rule(-13), "bowl_set_down_*": Rule(-16, floor=20), "paper_open_*": Rule(-20, floor=22), "paper_close_*": Rule(-21, floor=22),
    "book_open_*": Rule(-21, floor=18), "book_close_*": Rule(-17, floor=22), "strongbox_open_*": Rule(-11), "boards_pry_2": Rule(-10),
    "iron_strike_*": Rule(-7, fade=0.3), "log_on_fire_*": Rule(-12), "drawer_open_*": Rule(-19, floor=22), "drawer_shut_*": Rule(-16), "knife_scratch_*": Rule(-17, floor=20),
    "mirror_lift_*": Rule(-22, floor=20), "cradle_creak_*": Rule(-18, floor=22),
    "pot_boil_loop": Rule(rms=-30, trim=False, wav=True),
    "torch_click_*": Rule(-17, floor=34), "page_turn_1": Rule(-24, start=0.10, end=1.60, fade=0.2), "page_turn_2": Rule(-21, start=1.84, fade=0.1),
    "lock_wheel_*": Rule(-21, floor=20), "lock_rattle_*": Rule(-13, end=1.75, fade=0.2), "clock_hand": Rule(-21),
    "rope_pull_*": Rule(-15, fade=0.3), "ladder_climb_*": Rule(-14, end=3.6, fade=0.3), "wardrobe_torn_open": Rule(-8),
    "match_light_*": Rule(-14, floor=60, fade=0.6), "stove_dies": Rule(-17, floor=60, fade=1.2), "stove_blown_out": Rule(-9, floor=44, fade=0.6),
    # the telephone and the front door
    "phone_lift_*": Rule(-14, floor=40, fade=0.3), "phone_hang_up_*": Rule(-12, floor=40, fade=0.3), "phone_dial_1": Rule(-19, fade=0.1),
    "knock_slow_heavy": Rule(-9, start=2.52, end=4.35, fade=0.1),
    # more floors
    "step_earth_1": Rule(-20, start=1.68, end=2.10), "step_earth_2": Rule(-20, start=2.19, end=2.56),
    "step_earth_3": Rule(-20, start=0.22, end=0.80, fade=0.15), "step_earth_4": Rule(-20, start=0.17, end=0.72, fade=0.15),
    "step_rug_1": Rule(-22, start=0.84, end=1.18, fade=0.1), "step_rug_2": Rule(-22, start=1.35, end=1.62, fade=0.08), "step_rug_3": Rule(-22, start=0.75, end=1.18, fade=0.1),
    # menus
    "ui_move_*": Rule(-30, floor=20), "ui_confirm_*": Rule(-20, floor=30),
}
# Files cut a second time from the same recording.
EXTRA = {"door_slam": ("door_close", Rule(-8, start=0.80))}

VOICE_TARGET = -17.0  # average level of the spoken parts; each line keeps 30 % of its own difference


def db(v): return 20 * np.log10(max(float(v), 1e-9))


def envelope(a):
    n = len(a) // HOP
    return np.sqrt((a[:n * HOP].reshape(n, HOP) ** 2).mean(1) + 1e-18)


def limit(a, ceiling=0.89):
    """Holds peaks under the ceiling with a gain that moves over 5 ms, so raised quiet sounds do not clip."""
    over = np.maximum(np.abs(a) / ceiling, 1.0)
    if over.max() <= 1.0: return a
    w = 221
    pad = np.pad(over, w, mode="edge")
    held = np.lib.stride_tricks.sliding_window_view(pad, 2 * w + 1).max(1)
    smooth = np.convolve(np.pad(held, w // 2, mode="edge"), np.ones(w) / w, "valid")[:len(a)]
    return a / np.maximum(smooth, over)


def cut(a, r):
    if not r.trim: return a
    e = envelope(a); top = e.max()
    i = int(r.start * RATE) if r.start is not None else max(0, int(np.argmax(e > top * 10 ** (-r.floor / 20)) * HOP - r.pre * RATE))
    if r.end is not None: j = int(r.end * RATE)
    else: j = min(len(a), int((len(e) - np.argmax(e[::-1] > max(top * 10 ** (-46 / 20), 1e-4))) * HOP + 0.08 * RATE))
    a = a[i:j].copy()
    n_in, n_out = int(0.004 * RATE), min(len(a) // 2, int(r.fade * RATE))
    a[:n_in] *= np.linspace(0, 1, n_in); a[-n_out:] *= np.linspace(1, 0, n_out) ** 2
    return a


def level(a, r):
    e = envelope(a)
    gain = 10 ** ((r.peak - db(e.max())) / 20) if r.rms is None else 10 ** ((r.rms - db(np.sqrt((a ** 2).mean()))) / 20)
    return limit(a * gain), db(gain)


def level_voice(a):
    e = envelope(a); spoken = e[e > e.max() * 0.05]
    now = db(np.sqrt((spoken ** 2).mean()))
    gain = 10 ** (0.7 * (VOICE_TARGET - now) / 20)
    return limit(a * gain), db(gain)


def write(path, a, wav):
    pcm = (np.clip(a, -1, 1) * 32767).astype("<i2").tobytes()
    if wav:
        with wave.open(path, "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes(pcm)
        return
    enc = lameenc.Encoder()
    enc.set_bit_rate(192); enc.set_in_sample_rate(RATE); enc.set_channels(1); enc.set_quality(2); enc.silence()
    data = enc.encode(pcm) + enc.flush()
    with open(path, "wb") as f: f.write(bytes(data))


def read(path):
    return np.asarray(miniaudio.decode_file(path, output_format=miniaudio.SampleFormat.FLOAT32, nchannels=1, sample_rate=RATE).samples, dtype=np.float32)


def main():
    raw, out = sys.argv[2], sys.argv[3]
    only = sys.argv[4].split(",") if len(sys.argv) > 4 else None      # names that begin like this, and no voices
    jobs = []
    for pattern, rule in RULES.items():
        files = sorted(glob.glob(os.path.join(raw, "SFX", pattern + ".mp3")))
        if not files: print("NO FILE for", pattern)
        jobs += [(f, os.path.splitext(os.path.basename(f))[0], rule) for f in files]
    jobs += [(os.path.join(raw, "SFX", src + ".mp3"), name, rule) for name, (src, rule) in EXTRA.items()]
    for src, name, rule in jobs:
        if only and not name.startswith(tuple(only)): continue
        a = read(src); b, gain = level(cut(a, rule), rule)
        write(os.path.join(out, "SFX", name + (".wav" if rule.wav else ".mp3")), b, rule.wav)
        print(f"{name:24s} {len(a)/RATE:5.2f}s -> {len(b)/RATE:5.2f}s  gain {gain:+5.1f} dB")
    if only: return
    for f in sorted(glob.glob(os.path.join(raw, "Voice", "*", "*.mp3"))):
        rel = os.path.relpath(f, raw); a = read(f)
        # Breathing and scraping on the telephone line are effects, not speech.
        b, gain = level(a, Rule(rms=-28, trim=False)) if "UNKNOWN" in rel else level_voice(a)
        write(os.path.join(out, rel), b, False)
        print(f"{rel:44s} gain {gain:+5.1f} dB")


main()
