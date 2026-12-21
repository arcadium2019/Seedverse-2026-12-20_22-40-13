"""Synthesises every Seedverse sound: music, ambience and effects. No samples, everything is computed.

Run:  blender --background --python build_audio.py -- <output folder>
(Blender is only used for its bundled numpy and its OGG encoder.)

Output: <folder>/Music/*.ogg, <folder>/Ambience/*.ogg, <folder>/Sfx/*.wav, loaded by name in AudioLibrary.cs.
A sound with variants is named name0, name1, name2...
Loops are rendered on a circular buffer: note tails wrap around to the start, so there is no audible seam.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
OUT = sys.argv[sys.argv.index("--") + 1]
for d in ("Music", "Ambience", "Sfx"):
    os.makedirs(os.path.join(OUT, d), exist_ok=True)


# ---------------------------------------------------------------- helpers

def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def times(seconds):
    return np.arange(int(seconds * SR)) / SR


def db(x):
    return 10 ** (x / 20)


def fade(x, a=0.002, r=0.01):
    x = x.copy()
    na, nr = max(1, int(a * SR)), max(1, int(r * SR))
    x[:na] *= np.linspace(0, 1, na)
    x[-nr:] *= np.linspace(1, 0, nr)
    return x


def band(x, lo, hi, order=2):
    """Smooth circular band-pass (keeps loops seamless)."""
    f = np.fft.rfftfreq(len(x), 1 / SR) + 1e-6
    h = 1 / (1 + (lo / f) ** (2 * order)) / (1 + (f / hi) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x) * np.sqrt(h), len(x))


def noise(rng, n, lo, hi, order=2):
    x = band(rng.standard_normal(n), lo, hi, order)
    return x / (np.max(np.abs(x)) + 1e-9)


def bump(u):
    """0 -> 1 -> 0 over u in 0..1, never negative (safe with fractional powers)."""
    return np.maximum(0, np.sin(np.pi * u))


def phase(freq):
    return 2 * np.pi * np.cumsum(freq) / SR


def norm(x, peak=0.8):
    return x * (peak / (np.max(np.abs(x)) + 1e-9))


def write_wav(path, x):
    assert np.all(np.isfinite(x)), path
    x = np.atleast_2d(x.T).T if x.ndim == 1 else x
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(data.shape[1])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def write_ogg(folder, name, x, kbps):
    import aud
    wav = os.path.join(OUT, folder, name + ".tmp.wav")
    write_wav(wav, x)
    aud.Sound.file(wav).write(os.path.join(OUT, folder, name + ".ogg"), SR, x.shape[1], aud.FORMAT_S16,
                              aud.CONTAINER_OGG, aud.CODEC_VORBIS, kbps * 1000, 4096)
    os.remove(wav)


def sfx(name, x, peak=0.8):
    write_wav(os.path.join(OUT, "Sfx", name + ".wav"), norm(x, peak))


# ---------------------------------------------------------------- instruments

_cache = {}


def guitar(midi):
    """Nylon string: harmonics with a pluck-position comb, high ones dying first, plus a soft finger noise."""
    if ("g", midi) in _cache:
        return _cache["g", midi]
    f0, t = hz(midi), times(4.0)
    out = np.zeros_like(t)
    for n in range(1, 26):
        f = f0 * n * np.sqrt(1 + 0.00006 * n * n)
        if f > 9000:
            break
        amp = np.sin(np.pi * n * 0.21) / n ** 1.25
        decay = 0.75 + 0.0011 * f + 0.10 * n
        out += amp * np.sin(2 * np.pi * f * t) * np.exp(-t * decay)
    rng = np.random.default_rng(midi)
    out += 0.05 * noise(rng, len(t), 300, 2500) * np.exp(-t * 90)
    _cache["g", midi] = fade(norm(out, 1), 0.003, 0.3)
    return _cache["g", midi]


def marimba(midi):
    """Wooden bar tuned like the real one: 1, 4 and about 9.9 times the fundamental."""
    if ("m", midi) in _cache:
        return _cache["m", midi]
    f0, t = hz(midi), times(1.8)
    k = f0 / 440
    out = (np.sin(2 * np.pi * f0 * t) * np.exp(-t * (3.0 + 1.6 * k))
           + 0.22 * np.sin(2 * np.pi * f0 * 4 * t) * np.exp(-t * (13 + 5 * k))
           + 0.05 * np.sin(2 * np.pi * f0 * 9.9 * t) * np.exp(-t * 45))
    rng = np.random.default_rng(midi + 500)
    out += 0.06 * noise(rng, len(t), 200, 1800) * np.exp(-t * 130)
    _cache["m", midi] = fade(norm(out, 1), 0.004, 0.1)
    return _cache["m", midi]


def bell(midi):
    """Small music box for the night."""
    if ("b", midi) in _cache:
        return _cache["b", midi]
    f0, t = hz(midi), times(4.0)
    out = (np.sin(2 * np.pi * f0 * t) * np.exp(-t * 1.5)
           + 0.18 * np.sin(2 * np.pi * f0 * 2.0 * t) * np.exp(-t * 3)
           + 0.08 * np.sin(2 * np.pi * f0 * 5.4 * t) * np.exp(-t * 11))
    _cache["b", midi] = fade(norm(out, 1), 0.006, 0.4)
    return _cache["b", midi]


def pad(midis, seconds, bright=1.9):
    """Warm chord, stereo, slowly swelling in and out."""
    t = times(seconds + 1.6)
    out = np.zeros((len(t), 2))
    for i, m in enumerate(midis):
        for ch, det in ((0, -0.0016), (1, 0.0016)):
            f = hz(m) * (1 + det + 0.0008 * np.sin(2 * np.pi * (0.17 + 0.03 * i) * t + i))
            p = phase(f)
            out[:, ch] += sum(np.sin(n * p + i * n) / n ** bright for n in range(1, 6))
    env = np.minimum(1, t / 1.6) * np.minimum(1, (t[-1] - t) / 1.6)
    return out * (np.sin(env * np.pi / 2) ** 2)[:, None] / len(midis)


def loop_length(seconds):
    """Multiple of 64 samples: with any other length the OGG encoder damages the last few samples (click in the loop)."""
    return int(round(seconds * SR / 64)) * 64


class Track:
    """Circular stereo mix, measured in beats."""

    def __init__(self, bpm, beats, seed):
        self.beat = 60 / bpm
        self.n = loop_length(beats * self.beat)
        self.dry = np.zeros((self.n, 2))
        self.wet = np.zeros((self.n, 2))
        self.rng = np.random.default_rng(seed)

    def add(self, x, beat, gain, pan=0.0, send=0.3, human=0.008):
        start = int((beat * self.beat + self.rng.uniform(0, human)) * SR)
        if x.ndim == 1:
            a = (pan + 1) * np.pi / 4
            x = np.stack([x * np.cos(a), x * np.sin(a)], axis=1)
        idx = (start + np.arange(len(x))) % self.n
        np.add.at(self.dry, idx, x * gain)
        np.add.at(self.wet, idx, x * gain * send)

    def render(self, room=2.2, rms=-21.0):
        t = times(room * 1.4)
        out = self.dry.copy()
        for ch in range(2):
            rng = np.random.default_rng(90 + ch)
            ir = rng.standard_normal(len(t)) * np.exp(-t * 6.9 / room) * np.minimum(1, t / 0.02)
            ir = band(ir, 180, 4200, 1)
            ir /= np.sqrt(np.sum(ir ** 2))
            spec = np.fft.rfft(self.wet[:, ch]) * np.fft.rfft(ir, self.n)
            out[:, ch] += np.fft.irfft(spec, self.n)
        for ch in range(2):
            out[:, ch] = band(out[:, ch], 45, 15000, 1)
        out *= db(rms) / np.sqrt(np.mean(out ** 2))
        # Soft limiter, only touches the few loudest peaks.
        return np.tanh(out / 0.85) * 0.85


# ---------------------------------------------------------------- music

CHORDS = {  # guitar voicings, bass first
    "G": (43, 50, 59, 62, 66, 67), "Em": (40, 47, 55, 59, 62, 66), "C": (48, 55, 59, 62, 64, 67),
    "D": (50, 57, 62, 64, 66, 69), "Am": (45, 52, 55, 60, 64, 67), "Bm": (47, 54, 57, 62, 66, 69),
    "G/B": (47, 55, 59, 62, 67, 71),
}


def music_day():
    bars = 32
    tr = Track(74, bars * 4, 1)
    a, b = ["G", "Em", "C", "D", "G", "Em", "Am", "D"], ["C", "D", "Bm", "Em", "C", "G/B", "Am", "D"]
    chords = a + a + b + a
    patterns = [(0, 2, 3, 4, 5, 4, 3, 2), (0, 2, 4, 3, 5, 3, 4, 1), (0, 3, 2, 4, 3, 5, 4, 3)]
    for bar, name in enumerate(chords):
        notes = CHORDS[name]
        pat = patterns[bar % 3 if bar % 8 != 7 else 0]
        for i, idx in enumerate(pat):
            if bar < 8 and i in (3, 7):
                continue  # airy intro
            vel = (1.0 if i == 0 else 0.62 + 0.12 * (i % 2 == 0)) * tr.rng.uniform(0.88, 1.0)
            tr.add(guitar(notes[idx]), bar * 4 + i * 0.5, 0.42 * vel, -0.28, 0.28)
        tr.add(pad([notes[1] + 12 if notes[1] < 52 else notes[1], notes[2], notes[3], notes[4]], 4 * tr.beat), bar * 4, 0.16, send=0.5)

    mel_a = [(0, 74), (1.5, 76), (2.5, 74), (4, 71), (5.5, 69), (6, 67), (8, 64), (9.5, 67), (10, 69), (12, 69), (13.5, 71),
             (14, 74), (16, 79), (17.5, 76), (18, 74), (20, 71), (21, 74), (22.5, 71), (24, 72), (25.5, 71), (26, 69),
             (28, 69), (29.5, 67), (30, 66)]
    mel_b = [(0, 76), (1, 79), (2.5, 76), (4, 78), (5.5, 74), (6, 69), (8, 74), (9.5, 78), (10, 74), (12, 71), (13, 67),
             (14.5, 71), (16, 76), (17.5, 74), (18, 72), (20, 74), (21.5, 71), (22, 67), (24, 69), (25, 72), (26.5, 76),
             (28, 74), (29.5, 71), (30, 69)]
    # Sparse call in the intro, then the tune, a contrasting part, and the tune again with a lower voice.
    for beat, m in [(14, 74), (15, 71), (30, 69), (31, 71)]:
        tr.add(marimba(m), beat, 0.26, 0.3, 0.5)
    for start, mel in ((32, mel_a), (64, mel_b), (96, mel_a)):
        for beat, m in mel:
            tr.add(marimba(m), start + beat, 0.36 * tr.rng.uniform(0.85, 1), 0.3, 0.45)
    for bar in range(24, 32):
        notes = CHORDS[chords[bar]]
        for beat, idx in ((1, 2), (2, 3), (3.5, 2)):
            tr.add(marimba(notes[idx]), bar * 4 + beat, 0.17, 0.55, 0.4)
    write_ogg("Music", "day", tr.render(), 192)


def music_night():
    bars = 24
    tr = Track(60, bars * 4, 2)
    chords = ["C", "Em", "Am", "Em", "C", "G/B", "Am", "D"] * 3
    for bar, name in enumerate(chords):
        notes = CHORDS[name]
        for beat, idx in ((0, 0), (1, 2), (2, 3), (3, 4)) if bar % 2 == 0 else ((0, 0), (1.5, 3), (3, 2)):
            tr.add(guitar(notes[idx]), bar * 4 + beat, 0.30 * tr.rng.uniform(0.8, 1), -0.2, 0.55, 0.02)
        tr.add(pad([notes[1], notes[2], notes[3], notes[4]], 4 * tr.beat, 2.3), bar * 4, 0.30, send=0.7)
    song = [(1, 83), (3, 79), (6, 78), (9, 76), (11, 79), (14, 74), (17, 79), (18.5, 76), (22, 74), (25, 72), (26.5, 76), (29, 74)]
    for start, dyn in ((32, 0.17), (64, 0.20)):
        for beat, m in song:
            tr.add(bell(m), start + beat, dyn * tr.rng.uniform(0.85, 1), 0.25, 0.8, 0.02)
    for beat, m in [(65, 59), (69, 59), (73, 60), (77, 59), (81, 59), (85, 59), (89, 60), (93, 62)]:
        tr.add(marimba(m), beat, 0.18, 0.45, 0.6, 0.02)
    write_ogg("Music", "night", tr.render(3.2, -23.5), 192)


# ---------------------------------------------------------------- ambience

def swell(n, rng, waves, lo=0.35):
    """Slow periodic modulation that loops."""
    t = np.arange(n) / n
    x = sum(np.sin(2 * np.pi * (k * t + rng.random())) / (i + 1) for i, k in enumerate(waves))
    x = (x - x.min()) / (x.max() - x.min())
    return lo + (1 - lo) * x


def place(buf, x, start, gain, pan):
    a = (pan + 1) * np.pi / 4
    idx = (int(start * SR) + np.arange(len(x))) % len(buf)
    buf[idx, 0] += x * gain * np.cos(a)
    buf[idx, 1] += x * gain * np.sin(a)


def chirp(rng):
    """One small songbird phrase."""
    base, parts = rng.uniform(2600, 4200), []
    for _ in range(rng.integers(2, 6)):
        t = times(rng.uniform(0.05, 0.13))
        u = t / t[-1]
        f = base * (1 + rng.uniform(-0.22, 0.22) * u + 0.10 * np.sin(np.pi * u) * rng.choice([-1, 1]))
        parts += [np.sin(phase(f)) * bump(u) ** 1.3, np.zeros(int(rng.uniform(0.03, 0.09) * SR))]
    return np.concatenate(parts)


def ambience():
    n = loop_length(40)
    rng = np.random.default_rng(11)
    wind = np.stack([noise(rng, n, 120, 700, 1) * swell(n, rng, (3, 5, 11)) for _ in range(2)], axis=1)
    leaves = np.stack([noise(rng, n, 1800, 6000, 1) * swell(n, rng, (4, 7, 13), 0.1) for _ in range(2)], axis=1)
    day = wind * 0.30 + leaves * 0.07
    for i in range(15):
        place(day, chirp(rng), i * 40 / 15 + rng.uniform(0, 1.8), rng.uniform(0.015, 0.06), rng.uniform(-0.9, 0.9))
    write_ogg("Ambience", "day", norm(day, 0.5), 128)

    night = np.stack([noise(rng, n, 90, 420, 1) * swell(n, rng, (2, 5, 9)) for _ in range(2)], axis=1) * 0.25
    for k in range(4):  # crickets, each with its own rhythm
        f, pan, gain = rng.uniform(3900, 4700), rng.uniform(-0.9, 0.9), rng.uniform(0.012, 0.03)
        for start in np.arange(rng.random(), 40, rng.choice([1.0, 1.25, 1.6, 2.0])):
            t = times(0.32)
            x = np.sin(2 * np.pi * f * t) * np.maximum(0, np.sin(2 * np.pi * 28 * t)) ** 2 * np.sin(np.pi * t / t[-1])
            place(night, x, start, gain * rng.uniform(0.7, 1), pan)
    write_ogg("Ambience", "night", norm(night, 0.45), 128)

    t = np.arange(n) / n
    sea = np.zeros((n, 2))
    for ch in range(2):
        for k, off in ((5, 0.0), (4, 0.37)):  # two overlapping trains of waves
            u = (k * t + off + ch * 0.02) % 1
            env = np.where(u < 0.35, (u / 0.35) ** 2, np.exp(-(u - 0.35) * 5))
            env *= np.minimum(1, (1 - u) / 0.1)
            sea[:, ch] += noise(rng, n, 250, 1600, 1) * env * 0.5 + noise(rng, n, 2000, 7000, 1) * env ** 2 * 0.22
        sea[:, ch] += noise(rng, n, 80, 350, 1) * 0.12
    write_ogg("Ambience", "sea", norm(sea, 0.6), 128)


# ---------------------------------------------------------------- effects

def thud(rng, f, seconds, drop=0.5, body=1.0, lo=200, hi=2000, grit=0.5, grit_decay=60, decay=22):
    """Pitched low hit + filtered noise: base of most impacts."""
    t = times(seconds)
    freq = f * (drop + (1 - drop) * np.exp(-t * 30))
    x = body * np.sin(phase(freq)) * np.exp(-t * decay) + grit * noise(rng, len(t), lo, hi) * np.exp(-t * grit_decay)
    return fade(x)


def later(*parts):
    """parts: (start seconds, signal, gain)"""
    n = max(int(s * SR) + len(x) for s, x, _ in parts)
    out = np.zeros(n)
    for s, x, g in parts:
        i = int(s * SR)
        out[i:i + len(x)] += x * g
    return out


def rustle(rng, seconds, lo, hi, grains, decay=14):
    t = times(seconds)
    env = np.zeros_like(t)
    for _ in range(grains):
        s = rng.uniform(0, seconds * 0.55)
        env += np.where(t > s, rng.uniform(0.4, 1) * np.minimum(1, (t - s) / 0.005) * np.exp(-(t - s) * rng.uniform(40, 90)), 0)
    return fade(noise(rng, len(t), lo, hi, 2) * env * np.exp(-t * decay * 0.3), 0.004, 0.03)


def notes(seq, inst, gap, gain=0.6):
    return later(*[(i * gap, inst(m), gain) for i, m in enumerate(seq)])


def steps():
    for i in range(4):
        rng = np.random.default_rng(100 + i)
        k = 1 + 0.06 * (i - 1.5)
        low = thud(rng, 95 * k, 0.16, grit=0, decay=45)
        sfx(f"step_grass{i}", later((0, low, 0.5), (0.0, rustle(rng, 0.17, 900 * k, 4500, 5), 0.8)), 0.55)
        t = times(0.2)
        sand = noise(rng, len(t), 500 * k, 3200, 1) * bump(np.minimum(1, t / 0.19)) ** 1.5 * np.exp(-t * 9)
        sfx(f"step_sand{i}", later((0, low, 0.4), (0, fade(sand), 0.9)), 0.5)
        sfx(f"step_wood{i}", later((0, thud(rng, 185 * k, 0.16, 0.8, lo=300, hi=1800, grit=0.35, decay=38), 1),
                                   (0.0, thud(rng, 420 * k, 0.1, 0.95, grit=0, decay=70), 0.35)), 0.55)
        sfx(f"step_stone{i}", later((0, thud(rng, 130 * k, 0.12, grit=0.9, lo=700, hi=3500, grit_decay=75, decay=60), 1),
                                    (0.045, rustle(rng, 0.1, 1500, 5000, 3), 0.35)), 0.5)
        sfx(f"step_water{i}", splash(rng, 0.32, 5, k), 0.5)


def splash(rng, seconds, drops, k=1.0):
    t = times(seconds)
    parts = [(0, fade(noise(rng, len(t), 400, 3500, 1) * np.exp(-t * 14) * np.minimum(1, t / 0.02)), 0.6)]
    for _ in range(drops):
        d = times(rng.uniform(0.04, 0.09))
        f = rng.uniform(500, 1100) * k * (1 + 1.2 * d / d[-1])
        parts.append((rng.uniform(0.02, seconds * 0.7), np.sin(phase(f)) * bump(d / d[-1]) ** 1.2, rng.uniform(0.15, 0.45)))
    return later(*parts)


def gather():
    for i in range(3):
        rng = np.random.default_rng(200 + i)
        k = 1 + 0.08 * (i - 1)
        sfx(f"hit_wood{i}", later((0, thud(rng, 230 * k, 0.28, 0.75, lo=400, hi=2600, grit=0.6, decay=24), 1),
                                  (0, thud(rng, 610 * k, 0.12, 0.95, grit=0, decay=55), 0.45),
                                  (0.05, rustle(rng, 0.25, 2000, 6500, 5), 0.18)))
        t = times(0.35)
        ring = sum(a * np.sin(2 * np.pi * f * k * t) * np.exp(-t * d) for f, a, d in ((1240, 0.4, 28), (2090, 0.28, 38), (3370, 0.15, 55)))
        sfx(f"hit_stone{i}", later((0, thud(rng, 170 * k, 0.2, grit=0.8, lo=800, hi=4500, decay=45), 1), (0, fade(ring, 0.001), 0.8),
                                   (0.06, rustle(rng, 0.2, 1500, 5000, 5), 0.25)), 0.75)
        sfx(f"hit_leaf{i}", rustle(rng, 0.35, 1100 * k, 4200, 12, 10), 0.6)

    rng = np.random.default_rng(230)
    t = times(0.5)
    creak = np.sin(phase(260 - 120 * t / 0.5 + 25 * np.sin(2 * np.pi * 23 * t))) * np.maximum(0, np.sin(2 * np.pi * 23 * t)) * np.sin(np.pi * t / 0.5)
    sfx("break_wood", later((0, thud(rng, 260, 0.25, lo=400, hi=3000, grit=0.8), 0.8), (0.02, creak, 0.22),
                            (0.12, rustle(rng, 0.7, 1200, 6000, 26, 6), 0.55), (0.34, thud(rng, 90, 0.4, decay=12, grit=0.3), 0.9)))
    parts = [(0, thud(rng, 120, 0.3, grit=1, lo=500, hi=4000, grit_decay=22), 1)]
    for _ in range(9):
        parts.append((rng.uniform(0.05, 0.45), thud(rng, rng.uniform(200, 520), 0.09, 0.9, grit=0.7, lo=900, hi=4500, decay=60), rng.uniform(0.15, 0.5)))
    sfx("break_stone", later(*parts))

    t = times(0.13)
    for i in range(3):
        f = (520 + 60 * i) * (1 + 0.9 * (t / t[-1]) ** 0.6)
        sfx(f"pickup{i}", fade(np.sin(phase(f)) * np.exp(-t * 20) + 0.2 * np.sin(2 * phase(f)) * np.exp(-t * 35)), 0.5)


def farm_and_build():
    rng = np.random.default_rng(300)
    sfx("plant", later((0, thud(rng, 110, 0.2, grit=0.7, lo=200, hi=1500, grit_decay=30), 0.8), (0.08, rustle(rng, 0.25, 500, 2500, 8), 0.6),
                       (0.16, marimba(74), 0.25), (0.26, marimba(79), 0.25)), 0.65)
    pour = splash(rng, 1.1, 34)
    t = times(1.1)
    pour[:len(t)] += noise(rng, len(t), 1200, 6000, 1) * np.sin(np.pi * t / 1.1) * 0.35
    sfx("water", fade(pour, 0.03, 0.15), 0.55)
    sfx("harvest", later((0, rustle(rng, 0.4, 1000, 5500, 14), 0.8), (0.08, marimba(67), 0.35), (0.17, marimba(71), 0.35), (0.26, marimba(76), 0.4)), 0.7)

    knock = lambda k: thud(rng, 210 * k, 0.22, 0.85, lo=300, hi=2500, grit=0.6, decay=30)
    sfx("build", later((0, knock(1), 1), (0.13, knock(1.12), 0.8)), 0.75)
    sfx("demolish", later((0, knock(0.8), 1), (0.07, knock(0.65), 0.8), (0.16, knock(0.9), 0.5), (0.1, rustle(rng, 0.45, 700, 4000, 12), 0.5)), 0.7)
    sfx("craft", later((0, knock(1.3), 0.7), (0.14, knock(1.45), 0.7), (0.30, marimba(72), 0.35), (0.38, marimba(76), 0.35), (0.46, marimba(79), 0.4)), 0.7)

    for name, up in (("door_open", 1), ("door_close", -1)):
        t = times(0.34)
        u = t / t[-1]
        f = 300 + up * 90 * u + 14 * np.sin(2 * np.pi * 31 * t)
        creak = sum(np.sin(n * phase(f)) / n for n in range(1, 7)) * np.maximum(0, np.sin(2 * np.pi * 31 * t)) ** 1.5 * np.sin(np.pi * u)
        creak = band(creak, 300, 1800, 1)
        latch = thud(rng, 240 if up > 0 else 150, 0.16, 0.9, lo=500, hi=3000, grit=0.6, decay=40)
        sfx(name, later((0.04, creak, 0.16), (0.0 if up > 0 else 0.32, latch, 0.8 if up < 0 else 0.45)), 0.55 if up > 0 else 0.65)


def interface():
    rng = np.random.default_rng(400)
    short = lambda m: fade(marimba(m)[:int(0.4 * SR)], 0.004, 0.15)
    sfx("ui_open", later((0, rustle(rng, 0.16, 700, 3500, 5), 0.4), (0.0, short(76), 0.3), (0.06, short(81), 0.3)), 0.4)
    sfx("ui_close", later((0, rustle(rng, 0.16, 600, 3000, 4), 0.4), (0.0, short(81), 0.25), (0.06, short(74), 0.3)), 0.35)
    beep = lambda f: fade(np.sign(np.sin(2 * np.pi * f * times(0.055))) * 0.5, 0.002, 0.01)
    sfx("terminal", later(*[(i * 0.07, band(beep(f), 200, 5000), 1) for i, f in enumerate((660, 990, 880, 1320))]), 0.3)
    sfx("objective", later((0, notes((67, 71, 74, 79), marimba, 0.11, 0.5), 1), (0.33, bell(86), 0.25), (0.33, bell(91), 0.12)), 0.7)
    crunch = [(i * 0.17, thud(rng, 150, 0.12, grit=1, lo=700, hi=4200, grit_decay=38, decay=60), 0.9 - 0.15 * i) for i in range(3)]
    sfx("eat", later(*crunch, (0.5, marimba(79), 0.18)), 0.6)
    sfx("sleep", notes((76, 74, 71, 67, 64), bell, 0.36, 0.5), 0.5)
    sfx("wake", notes((62, 67, 71, 74), bell, 0.17, 0.5), 0.5)


def voice(f0, formants, amp):
    """Cute animal voice: harmonics shaped by moving formants [(freq curve, width, gain)]."""
    p, out = phase(f0), np.zeros_like(f0)
    for n in range(1, 24):
        f = n * f0
        env = sum(g * np.exp(-((f - c) / w) ** 2) for c, w, g in formants) + 0.03
        out += np.where(f < 9000, np.sin(n * p) * env / n ** 0.35, 0)
    return fade(out * amp, 0.01, 0.04)


def animals():
    # Moumou: a round, slightly wobbly "mou-êê".
    for i, (pitch, length) in enumerate(((300, 0.62), (330, 0.48), (275, 0.75))):
        t = times(length)
        u = t / length
        f0 = pitch * (0.92 + 0.16 * np.sin(np.pi * u ** 0.7)) * (1 + 0.018 * np.sin(2 * np.pi * 8.5 * t) * u)
        opening = 1 / (1 + np.exp(-(u - 0.28) * 18))
        x = voice(f0, [(380 + 240 * opening, 170, 1.0), (850 + 900 * opening, 260, 0.45 * opening + 0.08), (2700, 400, 0.10 * opening)],
                  bump(u ** 0.6) ** 0.8 * (1 + 0.16 * np.sin(2 * np.pi * 8.5 * t)))
        sfx(f"moumou{i}", x, 0.6)
    t = times(0.24)
    hop = lambda p: voice(p * (1 + 0.45 * t / 0.24), [(600, 220, 1), (1700, 300, 0.4), (2800, 400, 0.12)], np.sin(np.pi * t / 0.24))
    sfx("moumou_happy", later((0, hop(340), 0.9), (0.27, hop(400), 1), (0.54, hop(470), 0.8)), 0.65)

    # Picoti: soft clucks and peeps.
    def peep(p, length, bend):
        t = times(length)
        u = t / length
        f0 = p * (1 + bend * np.sin(np.pi * u) - 0.12 * u)
        return voice(f0, [(1500, 500, 1), (3000, 700, 0.35)], bump(u ** 0.55) ** 1.3)
    sfx("picoti0", later((0, peep(720, 0.07, 0.25), 0.7), (0.13, peep(760, 0.07, 0.25), 0.7), (0.27, peep(900, 0.19, 0.35), 1)), 0.5)
    sfx("picoti1", later((0, peep(1150, 0.10, 0.3), 0.9), (0.16, peep(1050, 0.12, 0.2), 0.8)), 0.45)
    sfx("picoti2", later(*[(j * 0.115, peep(700 + 25 * j, 0.06, 0.2), 0.7 + 0.08 * j) for j in range(4)]), 0.45)
    sfx("picoti_happy", later(*[(j * 0.12, peep(p, 0.11, 0.35), 0.9) for j, p in enumerate((950, 1120, 1300, 1120, 1450))]), 0.55)


def glitches():
    for i in range(3):
        rng = np.random.default_rng(600 + i)
        parts, s = [], 0.0
        for _ in range(9):
            length = rng.choice([0.02, 0.035, 0.05, 0.08])
            t = times(length)
            f = rng.choice([110, 220, 330, 880, 1760, 2640])
            x = np.sign(np.sin(2 * np.pi * f * t)) if rng.random() < 0.6 else rng.choice([-1.0, 1.0], len(t) // 16 + 1).repeat(16)[:len(t)]
            parts.append((s, fade(x, 0.001, 0.002), rng.uniform(0.25, 0.8)))
            s += length + rng.choice([0, 0, 0.02, 0.04])
        x = later(*parts)
        sfx(f"glitch{i}", band(np.concatenate([x, np.zeros(2000)]), 120, 6000, 1), 0.45)

    # Hum around a glitched object: electric drone with short digital holes, loops every 4 s.
    n, rng = 4 * SR, np.random.default_rng(650)
    t = np.arange(n) / SR
    x = sum(np.sin(2 * np.pi * f * t) * a for f, a in ((110, 1), (110.5, 0.8), (220.25, 0.4), (329.75, 0.35), (1318.5, 0.05)))
    x += 0.25 * np.sign(np.sin(2 * np.pi * 55 * t)) * (0.5 + 0.5 * np.sin(2 * np.pi * 0.75 * t))
    gate = np.ones(n)
    for _ in range(9):
        a = rng.integers(0, n - 6000)
        gate[a:a + rng.integers(900, 4500)] = rng.uniform(0, 0.3)
    k = np.hanning(200)
    x *= np.convolve(np.r_[gate[-100:], gate, gate[:99]], k / k.sum(), "valid")[:n]
    sfx("glitch_loop", band(x, 60, 4000, 1), 0.5)


music_day()
music_night()
ambience()
steps()
gather()
farm_and_build()
interface()
animals()
glitches()
print("AUDIO DONE")
