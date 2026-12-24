#!/usr/bin/env python3
"""Synthesise the game's SFX (standard library only, deterministic).

Writes 16-bit mono 44.1 kHz WAVs to game/audio/sfx/, each peak-normalised to
-1 dBFS. Relative loudness is set in the game, not baked into the files.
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


def render(name):
    """Return the sound as peak-normalised 16-bit samples."""
    samples = SFX[name]()
    scale = PEAK * 32767 / max(abs(v) for v in samples)
    return array("h", (round(v * scale) for v in samples))


def main(out_dir=OUT):
    out_dir.mkdir(parents=True, exist_ok=True)
    for name in SFX:
        pcm = render(name)
        peak = 20 * math.log10(max(map(abs, pcm)) / 32767)
        rms = 10 * math.log10(sum(v * v for v in pcm) / len(pcm) / 32767 ** 2)
        print(f"{name}.wav: {len(pcm) / RATE:.3f} s, peak {peak:.2f} dBFS, RMS {rms:.1f} dBFS, "
              f"first {pcm[0]}, last {pcm[-1]}")
        if sys.byteorder == "big":
            pcm.byteswap()
        with wave.open(str(out_dir / f"{name}.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(pcm.tobytes())


if __name__ == "__main__":
    main()
