#!/usr/bin/env python3
"""Synthesise the game's SFX and music (standard library only, deterministic).

Writes 16-bit mono WAVs: effects (44.1 kHz) to game/audio/sfx/, each normalised to the same
true peak, and music loops (22.05 kHz) to game/audio/music/, levelled by RMS with a peak
ceiling. Relative loudness of effects is set in the game, not baked into the files.

One family: D major, and three materials, a bell (mallet), wood and air (filtered noise).
"""
import math
import random
import sys
import wave
from array import array
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "game" / "audio" / "sfx"
RATE = 44100
# A little under the -1 dBTP limit, so rounding to 16 bit cannot cross it.
PEAK = 10 ** (-1.2 / 20)

MUSIC_OUT = OUT.parent / "music"
# Nothing in the music reaches 11 kHz, so half the rate halves the download.
MUSIC_RATE = 22050
MUSIC_PEAK = 10 ** (-6 / 20)

SEMITONES = {"C": -9, "C#": -8, "D": -7, "D#": -6, "E": -5, "F": -4, "F#": -3, "G": -2, "A": 0, "B": 2}


def note(name):
    """Equal temperament, A4 = 440 Hz: note("F#5")."""
    return 440 * 2 ** (SEMITONES[name[:-1]] / 12 + int(name[-1]) - 4)


def count(seconds, rate=RATE):
    return round(seconds * rate)


def noise(seconds, seed, rate=RATE):
    rng = random.Random(seed)
    return [rng.random() * 2 - 1 for _ in range(count(seconds, rate))]


def band_pass(samples, start_freq, end_freq, q=2.0, rate=RATE):
    """State-variable filter whose centre frequency sweeps across the sound."""
    low = band = 0.0
    out = []
    for i, x in enumerate(samples):
        f = 2 * math.sin(math.pi * (start_freq + (end_freq - start_freq) * i / len(samples)) / rate)
        low += f * band
        band += f * (x - low - band / q)
        out.append(band)
    return out


def fade(samples, seconds_in, seconds_out, rate=RATE):
    """Raised-cosine edges, so no sound starts or ends with a step."""
    out = list(samples)
    for seconds, order in ((seconds_in, range(len(out))), (seconds_out, range(len(out) - 1, -1, -1))):
        n = min(count(seconds, rate), len(out))
        for k, i in zip(range(n), order):
            out[i] *= 0.5 - 0.5 * math.cos(math.pi * k / n)
    return out


def voice(freq, seconds, tau, partials, to=None, glide=None, attack=0.002, rate=RATE):
    """Decaying partials (ratio, gain, share of tau); the pitch slides to `to` over `glide` seconds."""
    n, a = count(seconds, rate), max(count(attack, rate), 1)
    glide = count(glide or seconds, rate)
    out, phase = [0.0] * n, 0.0
    for i in range(n):
        f = freq if to is None else freq + (to - freq) * min(i / glide, 1.0)
        phase += 2 * math.pi * f / rate
        level = min(i / a, 1.0)
        out[i] = level * sum(g * math.exp(-i / rate / (tau * d)) * math.sin(r * phase) for r, g, d in partials)
    return out


def click(seconds, gain, seed, rate=RATE):
    raw = noise(seconds, seed, rate)
    return [gain * v * (1 - i / len(raw)) ** 2 for i, v in enumerate(raw)]


def mix(*layers, rate=RATE):
    """Each layer is (start_seconds, gain, samples)."""
    out = [0.0] * max(count(start, rate) + len(s) for start, _, s in layers)
    for start, gain, samples in layers:
        offset = count(start, rate)
        for i, v in enumerate(samples):
            out[offset + i] += gain * v
    return out


BELL = ((1, 1.0, 1.0), (2, 0.35, 0.5), (3.01, 0.15, 0.25))


def bell(f, dur, partials=BELL, to=None, glide=None, echoes=((0.09, 0.25), (0.17, 0.12)),
         click_seconds=0.004, rate=RATE):
    """The shared material: a struck bar with a short room. Exactly `dur` long, echoes included."""
    dry = voice(f, dur, dur / 4, partials, to=to, glide=glide, rate=rate)
    dry = mix((0.0, 1.0, dry), (0.0, 1.0, click(click_seconds, 0.2, seed=3, rate=rate)), rate=rate)
    wet = mix((0.0, 1.0, dry), *((at, g, dry) for at, g in echoes), rate=rate)[:len(dry)]
    return fade(wet, 0.0, dur / 5, rate)


def air(seconds, start_freq, end_freq, peak_at, seed, q=1.5):
    """Filtered noise that swells to its loudest at `peak_at` (share of its length)."""
    swept = band_pass(noise(seconds, seed), start_freq, end_freq, q)
    n = len(swept)
    top = max(peak_at * n, 1)
    return [v * (i / top if i < top else (n - 1 - i) / (n - 1 - top)) ** 2 for i, v in enumerate(swept)]


def reveal_ping():
    return bell(note("E6"), 0.28, partials=((1, 1.0, 1.0), (2, 0.25, 0.6)), to=note("D6"), glide=0.06,
                echoes=((0.11, 0.2),), click_seconds=0.003)


def call_correct():
    return mix((0.0, 0.8, bell(note("A5"), 0.28)), (0.07, 1.0, bell(note("D6"), 0.21)))


def call_wrong():
    soft = ((1, 1.0, 1.0), (3, 0.33, 0.7), (5, 0.2, 0.5))
    low, lower = (fade(voice(note(n), 0.09, 0.2, soft, attack=0.008), 0.0, 0.02) for n in ("E4", "D#4"))
    return mix((0.0, 1.0, low), (0.12, 1.0, lower))


def squad_whoosh():
    """Click, thump, air, then a quiet pluck: "order accepted"."""
    thump = voice(200, 0.06, 0.04, ((1, 1.0, 1.0),), to=90)
    return mix((0.0, 0.5, click(0.008, 1.0, seed=4)),
               (0.0, 0.45, fade(thump, 0.0, 0.015)),
               (0.0, 0.8, air(0.28, 500, 2200, 0.2, seed=4)),
               (0.2, 0.3, bell(note("A5"), 0.18)))


def round_win():
    """Three bells up the D chord, then the chord held over two low Ds."""
    steps = [(i * 0.09, 0.55, bell(note(n), 0.4)) for i, n in enumerate(("D5", "F#5", "A5"))]
    held = [(0.27, g, bell(note(n), 0.85)) for n, g in (("D6", 0.55), ("F#6", 0.3), ("A5", 0.4))]
    low = [(0.27, g, fade(voice(note(n), 0.85, 0.5, ((1, 1.0, 1.0),), attack=0.02), 0.0, 0.3))
           for n, g in (("D3", 0.35), ("D4", 0.3))]
    return mix(*steps, *held, *low, (0.1, 0.12, air(0.9, 900, 2800, 0.55, seed=5, q=1.0)))


def round_lose():
    """D minor falling, each note sagging a little: sad but kind."""
    soft = ((1, 1.0, 1.0), (2, 0.2, 0.5))
    layers = []
    for i, (name, seconds) in enumerate((("A4", 0.3), ("F4", 0.3), ("D4", 0.56))):
        f = note(name)
        for detune, gain in ((1.0, 0.6), (1.01, 0.4)):
            tone = voice(f * detune, seconds, seconds / 2, soft, to=f * detune * 0.97, attack=0.012)
            layers.append((i * 0.16, gain, fade(tone, 0.0, seconds / 4)))
    thud = fade(voice(120, 0.16, 0.06, ((1, 1.0, 1.0),), to=60, attack=0.004), 0.0, 0.04)
    return mix(*layers, (0.32, 0.7, thud))


def count_tick():
    return mix((0.0, 1.0, voice(note("D6"), 0.03, 0.008, ((1, 1.0, 1.0),), attack=0.001)),
               (0.0, 0.4, click(0.002, 1.0, seed=8)))


SFX = {
    "s01_reveal_ping": reveal_ping,
    "s02_call_correct": call_correct,
    "s03_call_wrong": call_wrong,
    "s04_squad_whoosh": squad_whoosh,
    "s05_round_win": round_win,
    "s06_round_lose": round_lose,
    "s08_count_tick": count_tick,
}


def start_confirm():
    # One rising glide, so it cannot be mistaken for the two-step "correct" chime.
    return bell(note("D5"), 0.18, to=note("A5"), glide=0.09, echoes=((0.09, 0.2),))


def hit_tick():
    """A wood block on A5; the game raises its pitch for 3, 2, 1."""
    f = note("A5")
    return mix((0.0, 0.6, click(0.003, 1.0, seed=9)),
               (0.0, 1.0, fade(voice(f, 0.08, 0.02, ((1, 1.0, 1.0), (2.4, 0.5, 0.6)), attack=0.001), 0.0, 0.02)))


def last_call():
    """Two urgent hits over a rising breath."""
    metal = ((1, 1.0, 1.0), (2, 0.4, 0.6), (2.76, 0.25, 0.4))
    hit = mix((0.0, 0.6, bell(note("D5"), 0.4, partials=metal, echoes=())),
              (0.0, 0.5, bell(note("A5"), 0.4, partials=metal, echoes=())))
    rise = fade(voice(note("D4"), 0.5, 10.0, ((1, 1.0, 1.0),), to=note("D5"), attack=0.4), 0.0, 0.08)
    return mix((0.0, 1.0, hit), (0.18, 1.0, hit), (0.0, 0.18, rise),
               (0.0, 0.3, air(0.5, 500, 3000, 0.85, seed=12)))


def round_intro():
    return mix((0.0, 1.0, bell(note("D4"), 0.6)), (0.0, 0.3, air(0.3, 400, 1800, 0.4, seed=13)))


def first_place():
    return mix(*((i * 0.07, 0.6, bell(note(n), 0.5)) for i, n in enumerate(("D5", "F#5", "A5", "D6"))))


# Kept apart from SFX, whose names and limits an older test lists exactly.
EXTRA_SFX = {
    "s09_start_confirm": start_confirm,
    "s10_hit_tick": hit_tick,
    "s12_last_call": last_call,
    "s13_round_intro": round_intro,
    "s14_first_place": first_place,
}


# Music. A loop is seamless because it is periodic: every oscillator completes a
# whole number of cycles in the loop, and everything that runs past the end wraps round.

def looped(freq, seconds):
    """The nearest frequency with a whole number of cycles in the loop."""
    return round(freq * seconds) / seconds


def add(out, start, samples, gain):
    """Lay samples into a loop at the music rate, wrapping the tail back to the start."""
    first = count(start, MUSIC_RATE)
    for i, v in enumerate(samples):
        out[(first + i) % len(out)] += gain * v


def biquad(samples, b0, b1, b2, a0, a1, a2):
    """Filter a loop: the last second is run through first, so the seam is already settled."""
    x1 = x2 = y1 = y2 = 0.0
    lead = samples[-MUSIC_RATE:]
    out = []
    for x in lead + samples:
        y = (b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        x2, x1, y2, y1 = x1, x, y1, y
        out.append(y)
    return out[len(lead):]


def high_pass(samples, freq=120.0, q=0.707):
    w = 2 * math.pi * freq / MUSIC_RATE
    c, alpha = math.cos(w), math.sin(w) / (2 * q)
    return biquad(samples, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + alpha, -2 * c, 1 - alpha)


def dip(samples, freq, db, q=0.7):
    """A peaking filter, used to leave room for a narrator."""
    w = 2 * math.pi * freq / MUSIC_RATE
    c, alpha, a = math.cos(w), math.sin(w) / (2 * q), 10 ** (db / 40)
    return biquad(samples, 1 + alpha * a, -2 * c, 1 - alpha * a, 1 + alpha / a, -2 * c, 1 - alpha / a)


def chord(*names):
    return tuple(note(n) for n in names)


# D, B minor, G, A suspended
D = chord("D4", "A4", "E5", "F#5")
BM = chord("B3", "F#4", "D5", "A5")
G = chord("G3", "D4", "B4", "A5")
ASUS = chord("A3", "E4", "B4", "D5")
PAD_CHORDS = (D, BM, G, ASUS)


def pad(chords, seconds):
    """Open chords that cross-fade into each other, the last one into the first."""
    n = count(seconds, MUSIC_RATE)
    out = [0.0] * n
    part = n // len(chords)
    cross = count(2.5, MUSIC_RATE)
    for c, notes in enumerate(chords):
        voices = []
        for k, freq in enumerate(notes):
            gain = (0.5 if k == 0 else 1.0) / (1 + 0.3 * k)   # the low note at half, for the small speakers' sake
            voices.append((looped(freq, seconds), gain))
            # A second oscillator a fraction of a hertz away gives the slow movement.
            voices.append((looped(freq + (2 + k) / 30, seconds), 0.6 * gain))
            voices.append((looped(2 * freq, seconds), 0.22 * gain))
        steps = [(2 * math.pi * f / MUSIC_RATE, g) for f, g in voices]
        for j in range(part + cross):
            # Rising and falling halves of neighbouring chords add up to one.
            if j < cross:
                level = math.sin(math.pi / 2 * j / cross) ** 2
            elif j >= part:
                level = math.cos(math.pi / 2 * (j - part) / cross) ** 2
            else:
                level = 1.0
            i = (c * part - cross // 2 + j) % n
            v = 0.0
            for step, gain in steps:
                v += gain * math.sin(step * i)
            out[i] += level * v
    return out


BEAT = 0.75   # 80 a minute
PLUCKS = ("D4", "A4", "D5", "E5")


def plucks(out, first_beat, beats, gain=1.0):
    """Eighth notes."""
    sounds = [fade(voice(note(n), 0.4, 0.12, ((1, 1.0, 1.0), (2, 0.4, 1.0), (3, 0.15, 1.0)), rate=MUSIC_RATE),
                   0.0, 0.08, MUSIC_RATE) for n in PLUCKS]
    for e in range(2 * beats):
        add(out, (first_beat + e / 2) * BEAT, sounds[e % len(sounds)], gain * (1.0 if e % 2 == 0 else 0.75))


def drums(out, first_beat, beats, gain=1.0, shaker=0.0):
    """A soft kick on the beat; `shaker` adds off-beat noise, which only the video bed has room for."""
    kick = fade(voice(160, 0.25, 0.07, ((1, 1.0, 1.0), (2, 0.5, 1.0)), to=60, glide=0.08,
                      attack=0.004, rate=MUSIC_RATE), 0.0, 0.06, MUSIC_RATE)
    shake = band_pass(noise(0.03, 14, MUSIC_RATE), 3900, 3900, q=2.5, rate=MUSIC_RATE)
    shake = [v * math.sin(math.pi * i / (len(shake) - 1)) ** 2 for i, v in enumerate(shake)]
    for b in range(beats):
        add(out, (first_beat + b) * BEAT, kick, 1.4 * gain)
        add(out, (first_beat + b + 0.5) * BEAT, shake, shaker * gain)


def ambient_pad(seconds=30.0):
    """The pad with a few soft bell notes."""
    out = pad(PAD_CHORDS, seconds)
    rng = random.Random(12)
    notes = ("D5", "E5", "F#5", "A5", "B5")
    bells = {n: bell(note(n), 2.0, rate=MUSIC_RATE) for n in notes}
    for b in range(10):
        add(out, 3.0 * b + 1.5 * rng.random(), bells[notes[int(rng.random() * len(notes))]], 0.5)
    return high_pass(out)


def tension_layer(seconds=15.0):
    """Plucks and kick to sit over the pad, under speech."""
    out = [0.0] * count(seconds, MUSIC_RATE)
    beats = round(seconds / BEAT)
    plucks(out, 0, beats)
    drums(out, 0, beats)
    return out


MELODY = ("D5", "F#5", "A5", "B5", "A5", "F#5", "E5", "D5")


def video_bed():
    """M-01, three minutes for the demo video (not shipped in the game). Six half minutes: pad; plucks;
    drums; breakdown with a bell tune; everything; outro that comes home to D."""
    section = 40   # beats in half a minute
    out = pad(PAD_CHORDS * 5 + (D, BM, G, D), 180.0)
    plucks(out, section, 2 * section, 0.5)
    drums(out, 2 * section, section, 0.6, shaker=0.2)
    plucks(out, 4 * section, section, 0.5)
    drums(out, 4 * section, section, 0.6, shaker=0.2)
    tune = {n: bell(note(n), 2.0, rate=MUSIC_RATE) for n in MELODY}
    for start in (90.0, 120.0):
        for k in range(18):
            add(out, start + 1.5 * k, tune[MELODY[k % len(MELODY)]], 1.0)
    for k, name in enumerate(("A5", "F#5", "E5")):
        add(out, 156.0 + 6 * k, tune[name], 0.7)
    for name in ("D4", "A4", "F#5"):
        add(out, 173.0, bell(note(name), 5.0, rate=MUSIC_RATE), 0.8)
    out = dip(high_pass(out), 2000, -7.0)
    head, tail = 2 * MUSIC_RATE, 6 * MUSIC_RATE
    for i in range(head):
        out[i] *= i / head
    for i in range(tail):
        out[-1 - i] *= i / tail
    return out


# RMS that measures as about -20 LUFS (ffmpeg's ebur128 filter).
VIDEO_BED_RMS = -19.4


def write_video_bed(path):
    path.parent.mkdir(parents=True, exist_ok=True)
    write(path, level(video_bed(), VIDEO_BED_RMS), MUSIC_RATE)


# name: (generator, target RMS in dBFS)
MUSIC = {
    "s07_ambient_pad": (ambient_pad, -24.0),
    "s11_tension_layer": (tension_layer, -29.5),
}


def true_peak(samples):
    """Largest value of the reconstructed wave, looked for four times between the loudest samples."""
    peak = max(map(abs, samples))
    taps = range(-15, 17)
    kernels = [[math.sin(math.pi * (k - s)) / (math.pi * (k - s)) * (0.5 + 0.5 * math.cos(math.pi * (k - s) / 17))
                for k in taps] for s in (0.25, 0.5, 0.75)]
    top, n = peak, len(samples)
    for i in range(n - 1):
        if max(abs(samples[i]), abs(samples[i + 1])) > 0.6 * peak:
            near = [samples[i + k] if 0 <= i + k < n else 0 for k in taps]
            top = max(top, *(abs(sum(a * b for a, b in zip(kernel, near))) for kernel in kernels))
    return top


def level(samples, target):
    """16-bit samples at a target RMS in dBFS, turned down if that would pass the peak ceiling."""
    rms = math.sqrt(sum(v * v for v in samples) / len(samples))
    scale = 32767 * min(10 ** (target / 20) / rms, MUSIC_PEAK / true_peak(samples))
    return array("h", (round(v * scale) for v in samples))


def render(name):
    """Return the sound as 16-bit samples at the common true peak."""
    samples = fade((SFX.get(name) or EXTRA_SFX[name])(), 0.0005, 0.004)
    scale = PEAK * 32767 / true_peak(samples)
    return array("h", (round(v * scale) for v in samples))


def render_music(name):
    make, target = MUSIC[name]
    return level(make(), target)


def write(path, pcm, rate):
    peak = 20 * math.log10(max(map(abs, pcm)) / 32767)
    rms = 10 * math.log10(sum(v * v for v in pcm) / len(pcm) / 32767 ** 2)
    print(f"{path.name}: {len(pcm) / rate:.3f} s, peak {peak:.2f} dBFS, RMS {rms:.1f} dBFS, "
          f"first {pcm[0]}, last {pcm[-1]}")
    if sys.byteorder == "big":
        pcm.byteswap()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm.tobytes())


def main(out_dir=OUT, music_dir=None):
    # Music is written only for the real tree or when a folder is named, so that a
    # caller redirecting the effects never drops files beside its folder.
    if music_dir is None and out_dir == OUT:
        music_dir = MUSIC_OUT
    out_dir.mkdir(parents=True, exist_ok=True)
    for name in (*SFX, *EXTRA_SFX):
        write(out_dir / f"{name}.wav", render(name), RATE)
    if music_dir is not None:
        music_dir.mkdir(parents=True, exist_ok=True)
        for name in MUSIC:
            write(music_dir / f"{name}.wav", render_music(name), MUSIC_RATE)


if __name__ == "__main__":
    # --video-bed [file.wav] writes only the music for the demo video, outside game/.
    if sys.argv[1:2] == ["--video-bed"]:
        default = OUT.parents[2] / "export" / "video" / "m01_video_bed.wav"
        write_video_bed(Path(sys.argv[2]) if len(sys.argv) > 2 else default)
    else:
        main()
