#!/usr/bin/env python3
"""Synthesise the game's SFX and music (standard library only, deterministic).

Writes 16-bit mono WAVs: effects (44.1 kHz) to game/audio/sfx/, each peak-normalised
to -1 dBFS, and music loops (22.05 kHz) to game/audio/music/, levelled by RMS with a
peak ceiling. Relative loudness of effects is set in the game, not baked into the files.
"""
import math
import random
import sys
import wave
from array import array
from pathlib import Path

OUT = Path(__file__).resolve().parents[1] / "game" / "audio" / "sfx"
RATE = 44100
PEAK = 10 ** (-1 / 20)

MUSIC_OUT = OUT.parent / "music"
# Pads and pulses have nothing near 11 kHz, so half the rate halves the download.
MUSIC_RATE = 22050
MUSIC_PEAK = 10 ** (-6 / 20)


def count(seconds):
    return round(seconds * RATE)


def envelope(i, n, attack, decay_power=2.0):
    """Linear attack, then a power-curve decay that ends exactly at zero."""
    a = max(count(attack), 1)
    if i < a:
        return i / a
    return ((n - 1 - i) / max(n - 1 - a, 1)) ** decay_power


def tone(freq, seconds, attack=0.005, end_freq=None, square=False, decay_power=2.0):
    n = count(seconds)
    phase, out = 0.0, []
    for i in range(n):
        phase += 2 * math.pi * (freq + ((end_freq or freq) - freq) * i / n) / RATE
        v = math.sin(phase)
        if square:
            v = 1.0 if v >= 0 else -1.0
        out.append(v * envelope(i, n, attack, decay_power))
    return out


def noise(seconds, seed):
    rng = random.Random(seed)
    return [rng.random() * 2 - 1 for _ in range(count(seconds))]


def band_pass(samples, start_freq, end_freq, q=2.0):
    """State-variable filter whose centre frequency sweeps across the sound."""
    low = band = 0.0
    out = []
    for i, x in enumerate(samples):
        f = 2 * math.sin(math.pi * (start_freq + (end_freq - start_freq) * i / len(samples)) / RATE)
        low += f * band
        band += f * (x - low - band / q)
        out.append(band)
    return out


def mix(*layers):
    """Each layer is (start_seconds, gain, samples)."""
    out = [0.0] * max(count(start) + len(s) for start, _, s in layers)
    for start, gain, samples in layers:
        offset = count(start)
        for i, v in enumerate(samples):
            out[offset + i] += gain * v
    return out


def reveal_ping():
    return tone(1600, 0.2, end_freq=1300, decay_power=3)


def call_correct():
    return tone(880, 0.08, attack=0.015, decay_power=1) + tone(1175, 0.08, attack=0.015, decay_power=1)


def call_wrong():
    return tone(180, 0.12, square=True)


def squad_whoosh():
    swept = band_pass(noise(0.3, seed=4), 400, 2000)
    return [v * math.sin(math.pi * i / (len(swept) - 1)) for i, v in enumerate(swept)]


def round_win():
    notes = [(i * 0.09, 0.6, tone(f, 0.45 if i == 3 else 0.18))
             for i, f in enumerate((523.25, 659.25, 783.99, 1046.50))]  # C5 E5 G5 C6
    swell = band_pass(noise(0.9, seed=5), 800, 2500, q=1.0)
    swell = [v * math.sin(math.pi * i / (len(swell) - 1)) ** 2 for i, v in enumerate(swell)]
    return mix(*notes, (0.1, 0.15, swell))


def round_lose():
    return mix((0.0, 1.0, tone(392.00, 0.3, attack=0.02, decay_power=1)),  # G4
               (0.28, 1.0, tone(293.66, 0.45, attack=0.02)))  # D4


def count_tick():
    raw = noise(0.01, seed=8)
    # First difference is the high-pass.
    return [(raw[i] - (raw[i - 1] if i else 0)) * envelope(i, len(raw), 0.0005) for i in range(len(raw))]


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
    low = tone(520, 0.12, attack=0.01, end_freq=780)
    high = tone(1040, 0.12, attack=0.01, end_freq=1560, decay_power=3)
    return mix((0.0, 1.0, low), (0.0, 0.25, high))


def hit_tick():
    # Pitched and longer than the count-up click: it has to carry over the round music.
    return tone(990, 0.07, attack=0.002, decay_power=3)


# Kept apart from SFX, whose names and limits an older test lists exactly.
EXTRA_SFX = {
    "s09_start_confirm": start_confirm,
    "s10_hit_tick": hit_tick,
}


# Music. A loop is seamless because it is periodic: every oscillator completes a
# whole number of cycles in the loop, and every envelope wraps round the end.

def looped(freq, seconds):
    """The nearest frequency with a whole number of cycles in the loop."""
    return round(freq * seconds) / seconds


def add_note(out, start, seconds, freq, gain, attack, decay):
    """Add a decaying sine, wrapping whatever passes the end back to the start."""
    first = round(start * MUSIC_RATE)
    n = round(seconds * MUSIC_RATE)
    a = max(round(attack * MUSIC_RATE), 1)
    step = 2 * math.pi * freq / MUSIC_RATE
    for i in range(n):
        level = i / a if i < a else math.exp(-(i - a) / (decay * MUSIC_RATE))
        # The last tenth is faded so the cut-off tail cannot click.
        level *= min(1.0, (n - 1 - i) / (n / 10))
        out[(first + i) % len(out)] += gain * level * math.sin(step * i)


# D, B minor, G, A suspended
PAD_CHORDS = ((146.83, 220.00, 329.63, 369.99),
              (123.47, 185.00, 293.66, 440.00),
              (98.00, 146.83, 246.94, 440.00),
              (110.00, 164.81, 246.94, 293.66))


def pad(chords, seconds):
    """Open chords that cross-fade into each other, the last one into the first."""
    n = round(seconds * MUSIC_RATE)
    out = [0.0] * n
    part = n // len(chords)
    fade = round(2.5 * MUSIC_RATE)
    for c, chord in enumerate(chords):
        voices = []
        for k, freq in enumerate(chord):
            base = looped(freq, seconds)
            # A second oscillator a few cycles per loop away gives the slow movement.
            voices.append((base, 1.0 / (1 + 0.3 * k)))
            voices.append((base + (2 + k) / seconds, 0.6 / (1 + 0.3 * k)))
            voices.append((2 * base, 0.12 / (1 + k)))
        steps = [(2 * math.pi * f / MUSIC_RATE, g) for f, g in voices]
        for j in range(part + fade):
            # Rising and falling halves of neighbouring chords add up to one.
            if j < fade:
                level = math.sin(math.pi / 2 * j / fade) ** 2
            elif j >= part:
                level = math.cos(math.pi / 2 * (j - part) / fade) ** 2
            else:
                level = 1.0
            i = (c * part - fade // 2 + j) % n
            v = 0.0
            for step, gain in steps:
                v += gain * math.sin(step * i)
            out[i] += level * v
    return out


def ambient_pad(seconds=30.0):
    """The pad with a few soft bell notes."""
    out = pad(PAD_CHORDS, seconds)
    rng = random.Random(12)
    bells = (587.33, 659.25, 739.99, 880.00, 987.77)
    for b in range(10):
        start = 3.0 * b + 1.5 * rng.random()
        add_note(out, start, 2.5, bells[int(rng.random() * len(bells))], 0.45, 0.02, 0.6)
    return out


def tension_layer(seconds=15.0):
    """A low pulse on every beat (80 per minute) and a faint off-beat tick, to sit over the pad."""
    n = round(seconds * MUSIC_RATE)
    drone = 2 * math.pi * looped(73.42, seconds) / MUSIC_RATE
    swell = 2 * math.pi * (2 / seconds) / MUSIC_RATE
    out = [0.18 * (0.6 - 0.4 * math.cos(swell * i)) * math.sin(drone * i) for i in range(n)]
    beat = 0.75
    for b in range(round(seconds / beat)):
        root = 55.00 if b % 8 >= 6 else 73.42
        add_note(out, b * beat, 0.6, root, 1.0, 0.012, 0.14)
        add_note(out, b * beat, 0.4, 2 * root, 0.35, 0.012, 0.09)
        add_note(out, (b + 0.5) * beat, 0.08, 880.00, 0.08, 0.004, 0.015)
    return out


def video_bed():
    """M-01, three minutes for the demo video (not shipped in the game): the pad, its middle chords
    swapped every other half minute, with sparser and quieter bells so speech stays clear."""
    d, b, g, a = PAD_CHORDS
    # Both orders start on D and end on A, so their half minutes join without a seam.
    plain, turned = pad(PAD_CHORDS, 30.0), pad((d, g, b, a), 30.0)
    out = (plain + turned) * 3
    rng = random.Random(1)
    bells = (587.33, 659.25, 739.99, 880.00)
    for n in range(27):
        add_note(out, 6.0 + 6.0 * n + 2.0 * rng.random(), 3.0, bells[int(rng.random() * len(bells))],
                 0.25, 0.05, 0.8)
    fade_in, fade_out = 2 * MUSIC_RATE, 6 * MUSIC_RATE
    for i in range(fade_in):
        out[i] *= i / fade_in
    for i in range(fade_out):
        out[-1 - i] *= i / fade_out
    return out


# RMS that measures as about -20 LUFS (ffmpeg's ebur128 filter).
VIDEO_BED_RMS = -18.9


def write_video_bed(path):
    samples = video_bed()
    rms = math.sqrt(sum(v * v for v in samples) / len(samples))
    scale = 32767 * min(10 ** (VIDEO_BED_RMS / 20) / rms, MUSIC_PEAK / max(abs(v) for v in samples))
    path.parent.mkdir(parents=True, exist_ok=True)
    write(path, array("h", (round(v * scale) for v in samples)), MUSIC_RATE)


# name: (generator, target RMS in dBFS)
MUSIC = {
    "s07_ambient_pad": (ambient_pad, -24.0),
    "s11_tension_layer": (tension_layer, -26.0),
}


def render(name):
    """Return the sound as peak-normalised 16-bit samples."""
    samples = (SFX.get(name) or EXTRA_SFX[name])()
    scale = PEAK * 32767 / max(abs(v) for v in samples)
    return array("h", (round(v * scale) for v in samples))


def render_music(name):
    """Return a loop at its target RMS, turned down if that would pass the peak ceiling."""
    make, target = MUSIC[name]
    samples = make()
    rms = math.sqrt(sum(v * v for v in samples) / len(samples))
    scale = 32767 * min(10 ** (target / 20) / rms, MUSIC_PEAK / max(abs(v) for v in samples))
    return array("h", (round(v * scale) for v in samples))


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
