#!/usr/bin/env python3
"""Castle Wars 3D sound: every clip is synthesised here from oscillators, noise and plucked strings (no samples,
no recordings, no third-party audio). Released by the project under CC0 1.0. Run:

    python3 tools/make_audio.py client/Assets/Resources/Audio

Writes mono Ogg Vorbis files (ffmpeg + libvorbis). Deterministic: the same seed gives the same files.
"""
import os, subprocess, sys, tempfile, wave
import numpy as np

SR = 22050
rng = np.random.default_rng(1215)


def t(seconds):
    return np.arange(int(seconds * SR)) / SR


def env(n, attack=0.005, decay=0.2):
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    return a * np.exp(-x / max(decay, 1e-4))


def lowpass(x, cutoff):
    # one-pole low-pass, run twice for a softer slope
    a = np.exp(-2 * np.pi * cutoff / SR)
    for _ in range(2):
        y = np.empty_like(x)
        acc = 0.0
        # vectorised via lfilter-like recursion in chunks would need scipy; scipy is optional, so try it first
        try:
            from scipy.signal import lfilter
            y = lfilter([1 - a], [1, -a], x)
        except ImportError:
            for i, v in enumerate(x):
                acc = (1 - a) * v + a * acc
                y[i] = acc
        x = y
    return x


def highpass(x, cutoff):
    return x - lowpass(x, cutoff)


def bandpass(x, lo, hi):
    return lowpass(highpass(x, lo), hi)


def noise(seconds):
    return rng.standard_normal(int(seconds * SR))


def pluck(freq, seconds, bright=0.5, decay=0.996):
    """Karplus-Strong plucked string (a lute / harp voice), vectorised one delay length at a time."""
    n = int(seconds * SR)
    L = max(2, int(round(SR / freq)))
    y = np.zeros(n + L + 1)
    burst = rng.uniform(-1, 1, L)
    burst = lowpass(burst, 1500 + 6000 * bright)
    y[:L] = burst
    i = L
    while i < n + L:
        j = min(i + L, n + L)
        prev = y[i - L:j - L]
        prev1 = y[i - L - 1:j - L - 1] if i - L - 1 >= 0 else np.concatenate(([0.0], y[i - L:j - L - 1]))
        if len(prev1) < len(prev):
            prev1 = np.concatenate((prev1, np.zeros(len(prev) - len(prev1))))
        y[i:j] = decay * 0.5 * (prev + prev1)
        i = j
    out = y[L:L + n]
    return out / (np.max(np.abs(out)) + 1e-9)


def tone(freq, seconds, kind="sine", vibrato=0.0):
    x = t(seconds)
    ph = 2 * np.pi * freq * x + (vibrato * np.sin(2 * np.pi * 5.2 * x) if vibrato else 0)
    if kind == "sine":
        return np.sin(ph)
    if kind == "flute":
        return np.sin(ph) + 0.25 * np.sin(2 * ph) + 0.08 * np.sin(3 * ph)
    if kind == "brass":
        return sum(np.sin(k * ph) / k ** 0.9 for k in range(1, 9))
    raise ValueError(kind)


def norm(x, peak=0.89):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def place(buf, clip, at):
    i = int(at * SR)
    j = min(len(buf), i + len(clip))
    buf[i:j] += clip[:j - i]


def fade(x, fin=0.003, fout=0.02):
    n = len(x)
    a, b = int(fin * SR), int(fout * SR)
    if a: x[:a] *= np.linspace(0, 1, a)
    if b: x[-b:] *= np.linspace(1, 0, b)
    return x


def wrap(buf, length):
    """Fold the tail past the loop end back onto the start so the loop is seamless."""
    n = int(length * SR)
    out = buf[:n].copy()
    tail = buf[n:]
    while len(tail):
        k = min(n, len(tail))
        out[:k] += tail[:k]
        tail = tail[k:]
    return out


# ---------------------------------------------------------------- one-shots

def click():
    n = int(0.06 * SR)
    knock = lowpass(noise(0.06), 3500) * env(n, 0.0005, 0.008)
    body = np.sin(2 * np.pi * 1250 * t(0.06)) * env(n, 0.0005, 0.012) * 0.6
    return fade(norm(knock + body, 0.6))


def hammer_knock():
    n = int(0.25 * SR)
    thud = np.sin(2 * np.pi * 150 * t(0.25) * (1 - 0.3 * t(0.25))) * env(n, 0.001, 0.05)
    crack = bandpass(noise(0.25), 800, 5000) * env(n, 0.0005, 0.015)
    ring = np.sin(2 * np.pi * 2350 * t(0.25)) * env(n, 0.0005, 0.06) * 0.15
    return thud + 0.8 * crack + ring


def build():
    buf = np.zeros(int(0.9 * SR))
    for k, at in enumerate((0.0, 0.2, 0.42)):
        place(buf, hammer_knock() * (1 - 0.1 * k), at)
    return fade(norm(buf, 0.8))


def complete():
    # a short brass fanfare: D - F# - A - D', the last note held
    notes = [(293.66, 0.0, 0.16), (369.99, 0.14, 0.16), (440.0, 0.28, 0.16), (587.33, 0.42, 0.9)]
    buf = np.zeros(int(1.5 * SR))
    for f, at, d in notes:
        x = lowpass(tone(f, d + 0.2, "brass", vibrato=0.6 if d > 0.5 else 0), 3200)
        x *= env(len(x), 0.02, d * 0.9)
        place(buf, x, at)
    place(buf, 0.35 * lowpass(tone(146.83, 1.3, "brass"), 1200) * env(int(1.3 * SR), 0.05, 0.6), 0.42)
    return fade(norm(buf, 0.75), 0.003, 0.15)


def coin():
    n = int(0.22 * SR)
    x = t(0.22)
    partials = [(2093, 1.0), (3135, 0.5), (4186, 0.35), (5274, 0.2)]
    return sum(a * np.sin(2 * np.pi * f * (1 + rng.uniform(-0.01, 0.01)) * x) for f, a in partials) * env(n, 0.0005, 0.06)


def collect():
    buf = np.zeros(int(0.8 * SR))
    for k in range(6):
        place(buf, coin() * (0.9 - 0.08 * k), 0.07 * k + rng.uniform(0, 0.02))
    place(buf, 0.3 * lowpass(noise(0.3), 2000) * env(int(0.3 * SR), 0.01, 0.08), 0.0)  # the sack
    return fade(norm(buf, 0.7), 0.002, 0.1)


def drum(freq=95, decay=0.18, snare=0.0):
    n = int(0.5 * SR)
    x = t(0.5)
    body = np.sin(2 * np.pi * freq * x * (1 - 0.4 * x)) * env(n, 0.001, decay)
    skin = bandpass(noise(0.5), 200, 2500) * env(n, 0.001, 0.04) * (0.5 + snare)
    return body + skin


def march():
    # a war drum cadence with boots on the road
    buf = np.zeros(int(1.8 * SR))
    for at, f, s in [(0, 90, 0), (0.3, 90, 0), (0.6, 120, 0.4), (0.75, 120, 0.4), (0.9, 90, 0), (1.2, 90, 0), (1.5, 120, 0.4)]:
        place(buf, drum(f, 0.2, s), at)
    for k in range(12):
        step = lowpass(noise(0.08), 900) * env(int(0.08 * SR), 0.002, 0.02)
        place(buf, 0.35 * step, 0.15 * k + 0.05)
    return fade(norm(buf, 0.8), 0.002, 0.2)


def clash():
    n = int(0.6 * SR)
    x = t(0.6)
    metal = sum(np.sin(2 * np.pi * f * x) * a for f, a in [(1830, 1), (2710, 0.8), (3950, 0.6), (5120, 0.4), (6570, 0.3)])
    return metal * env(n, 0.0005, 0.12) + 1.2 * highpass(noise(0.6), 2500) * env(n, 0.0005, 0.02)


def battle():
    buf = np.zeros(int(2.0 * SR))
    for at in (0.0, 0.32, 0.55, 1.05, 1.3):
        place(buf, clash() * rng.uniform(0.6, 1.0), at)
    roar = lowpass(noise(2.0), 600) * np.clip(np.sin(np.pi * t(2.0) / 2.0), 0, 1) * 0.5
    buf += roar
    for at in (0.1, 0.8, 1.5):
        place(buf, 0.7 * drum(70, 0.3, 0.2), at)
    return fade(norm(buf, 0.8), 0.002, 0.25)


def demolish():
    buf = np.zeros(int(1.4 * SR))
    rumble = lowpass(noise(1.4), 260) * env(int(1.4 * SR), 0.02, 0.5)
    buf += 1.5 * rumble
    for k in range(14):
        stone = bandpass(noise(0.12), 400, 3000) * env(int(0.12 * SR), 0.001, 0.03)
        place(buf, stone * rng.uniform(0.2, 0.6), 0.05 + rng.uniform(0, 1.0))
    return fade(norm(buf, 0.8), 0.003, 0.2)


def error():
    x = t(0.25)
    return fade(norm(lowpass(tone(110, 0.25, "brass"), 900) * env(len(x), 0.005, 0.1), 0.5))


# ---------------------------------------------------------------- loops

def ambience(length=24.0):
    n = int(length * SR)
    wind = lowpass(noise(length + 2), 380)
    w = np.linspace(0, 1, SR)
    wind[:SR] = wind[:SR] * w + wind[n:n + SR] * (1 - w)   # crossfade the end into the start: no click at the seam
    wind = wind[:n]
    swell = 0.55 + 0.45 * np.sin(2 * np.pi * t(length) / length * 3) ** 2
    buf = np.concatenate((wind * swell * 0.6, np.zeros(SR * 3)))
    # birds: little rising and falling chirps
    for _ in range(18):
        at = rng.uniform(0, length)
        f0 = rng.uniform(2600, 4200)
        for c in range(rng.integers(2, 5)):
            d = rng.uniform(0.05, 0.11)
            x = t(d)
            sweep = f0 * (1 + 0.35 * np.sin(np.pi * x / d) * rng.choice([-1, 1]))
            chirp = np.sin(2 * np.pi * np.cumsum(sweep) / SR) * np.sin(np.pi * x / d) ** 2
            place(buf, chirp * 0.12, at + c * (d + 0.04))
    # the town: a far-off smith and a cart
    for at in np.arange(1.5, length, 5.3):
        for k in range(3):
            place(buf, lowpass(hammer_knock(), 1800) * 0.12, at + k * 0.45)
    for at in (7.0, 19.0):
        cart = lowpass(noise(2.5), 500) * np.abs(np.sin(2 * np.pi * 3.1 * t(2.5))) * np.sin(np.pi * t(2.5) / 2.5) * 0.25
        place(buf, cart, at)
    return norm(wrap(buf, length), 0.5)


# D dorian: D E F G A B C
NOTE = {}
for octave in range(1, 7):
    for name, semis in zip(["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"], range(12)):
        NOTE[name + str(octave)] = 440.0 * 2 ** ((semis - 9) / 12 + (octave - 4))


def music():
    bpm = 76.0
    beat = 60.0 / bpm
    bar = 3 * beat                       # a slow waltz in 3
    chords = ["Dm", "C", "Dm", "Am", "F", "C", "G", "Dm"] * 4
    triads = {"Dm": ["D3", "A3", "D4", "F4"], "C": ["C3", "G3", "C4", "E4"], "Am": ["A2", "E3", "A3", "C4"],
              "F": ["F2", "C3", "F3", "A3"], "G": ["G2", "D3", "G3", "B3"]}
    length = bar * len(chords)
    buf = np.zeros(int((length + 4) * SR))
    # drone: a soft open fifth under everything (a hurdy-gurdy hum)
    whole = lambda f: round(f * length) / length   # whole cycles per loop, so the drone has no seam
    drone = (tone(whole(NOTE["D2"]), length + 4, "flute") + 0.6 * tone(whole(NOTE["A2"]), length + 4, "flute")) * 0.05
    buf[:int(length * SR)] += lowpass(drone, 700)[:int(length * SR)]
    # harp: the chord broken across each bar
    for i, ch in enumerate(chords):
        notes = triads[ch]
        pattern = [0, 1, 2, 3, 2, 1]
        for k, p in enumerate(pattern):
            at = i * bar + k * beat / 2
            place(buf, pluck(NOTE[notes[p]], 2.2, bright=0.35, decay=0.997) * env(int(2.2 * SR), 0.002, 1.2) * 0.22, at)
    # lute melody over the second half of each 8 bars, a recorder answering in the repeat
    melody = [
        ("A4", 1), ("D5", 1), ("C5", 1), ("A4", 2), ("G4", 1), ("F4", 1), ("E4", 1), ("D4", 1), ("E4", 2), ("C4", 1),
        ("D4", 1), ("F4", 1), ("A4", 1), ("G4", 2), ("F4", 1), ("A4", 1), ("C5", 1), ("B4", 1), ("G4", 1), ("A4", 2),
    ]
    assert sum(b for _, b in melody) == 24  # eight bars of three
    def lute(start, shift=1.0, gain=0.32):
        at = start
        for name, beats in melody:
            d = beats * beat
            place(buf, pluck(NOTE[name] * shift, d + 1.2, bright=0.6, decay=0.996) * env(int((d + 1.2) * SR), 0.002, 0.9) * gain, at)
            at += d
    lute(0.0)
    lute(16 * bar, 0.5, 0.36)            # the third pass: the tune an octave down
    lute(24 * bar, 1.0, 0.22)            # the last pass: lute and recorder together
    for start in (8 * bar, 24 * bar):
      at = start
      for name, beats in melody:
        d = beats * beat
        x = lowpass(tone(NOTE[name], d * 0.95, "flute", vibrato=0.25), 2500)
        x *= np.clip(t(d * 0.95) / 0.06, 0, 1) * np.clip((d * 0.95 - t(d * 0.95)) / 0.12, 0, 1)
        place(buf, x * 0.16, at)
        at += d
    # a frame drum on the downbeat, very soft
    for i in range(len(chords)):
        place(buf, lowpass(drum(80, 0.25, 0.1), 1200) * 0.14, i * bar)
    return norm(wrap(buf, length), 0.7), length


def write_ogg(path, x, quality):
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as f:
        tmp = f.name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", str(quality), path], check=True)
    os.unlink(tmp)


def main(out):
    os.makedirs(out, exist_ok=True)
    clips = {"ui_click": click(), "build": build(), "build_complete": complete(), "collect": collect(),
             "march": march(), "battle": battle(), "demolish": demolish(), "error": error()}
    for name, x in clips.items():
        write_ogg(os.path.join(out, name + ".ogg"), x, 4)
    write_ogg(os.path.join(out, "city_ambience.ogg"), ambience(), 2)
    tune, length = music()
    write_ogg(os.path.join(out, "music_calm.ogg"), tune, 3)
    for f in sorted(os.listdir(out)):
        if f.endswith(".ogg"):
            print(f, os.path.getsize(os.path.join(out, f)))
    print("music loop seconds", round(length, 2))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "client/Assets/Resources/Audio")
