"""Checks for the added effects and the music loops. They measure; they cannot listen."""
import cmath
import contextlib
import io
import math
import sys
import tempfile
import unittest
import wave
from array import array
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gen_sfx

# Upper limits in seconds.
MAX_EXTRA = {"s09_start_confirm": 0.2, "s10_hit_tick": 0.1, "s12_last_call": 0.6,
             "s13_round_intro": 0.65, "s14_first_place": 0.75}
# name: (seconds, RMS low, RMS high), both in dBFS.
LOOPS = {"s07_ambient_pad": (30.0, -25.0, -23.0), "s11_tension_layer": (15.0, -30.0, -27.5)}


def read(path, rate):
    with wave.open(str(path), "rb") as w:
        assert (w.getnchannels(), w.getsampwidth(), w.getframerate()) == (1, 2, rate), path
        pcm = array("h", w.readframes(w.getnframes()))
    if sys.byteorder == "big":
        pcm.byteswap()
    return pcm


def db(value):
    return 20 * math.log10(max(value, 1e-9) / 32767)


def rms(samples):
    return math.sqrt(sum(v * v for v in samples) / len(samples))


def fft(values):
    n = len(values)
    if n == 1:
        return values
    even, odd = fft(values[0::2]), fft(values[1::2])
    turned = [cmath.exp(-2j * math.pi * k / n) * odd[k] for k in range(n // 2)]
    return [e + t for e, t in zip(even, turned)] + [e - t for e, t in zip(even, turned)]


def high_share(samples, rate, above):
    """Share of the energy above a frequency, under a Hann window."""
    n = len(samples)
    spectrum = fft([v * (0.5 - 0.5 * math.cos(2 * math.pi * i / n)) for i, v in enumerate(samples)])
    power = [abs(x) ** 2 for x in spectrum[:n // 2]]
    return sum(power[math.ceil(above * n / rate):]) / max(sum(power), 1e-9)


class ExtraSfxTests(unittest.TestCase):
    def test_committed_wavs(self):
        self.assertEqual(set(gen_sfx.EXTRA_SFX), set(MAX_EXTRA))
        for name, limit in MAX_EXTRA.items():
            with self.subTest(name):
                pcm = read(gen_sfx.OUT / f"{name}.wav", gen_sfx.RATE)
                self.assertTrue(0 < len(pcm) / gen_sfx.RATE < limit)
                self.assertLess(max(abs(pcm[0]), abs(pcm[-1])), 100)


class FamilyTests(unittest.TestCase):
    def test_every_effect_has_the_common_true_peak(self):
        for name in (*gen_sfx.SFX, *gen_sfx.EXTRA_SFX):
            with self.subTest(name):
                peak = db(gen_sfx.true_peak(read(gen_sfx.OUT / f"{name}.wav", gen_sfx.RATE)))
                self.assertTrue(-1.5 < peak < -1.0, peak)

    def test_bells_are_in_d_major(self):
        # The strongest pitch of each tonal effect, in semitones above D.
        for name in ("s01_reveal_ping", "s02_call_correct", "s05_round_win", "s09_start_confirm",
                     "s12_last_call", "s13_round_intro", "s14_first_place"):
            with self.subTest(name):
                pcm = read(gen_sfx.OUT / f"{name}.wav", gen_sfx.RATE)
                n = 1 << 13
                piece = pcm[len(pcm) - n:] if len(pcm) >= n else pcm + array("h", [0]) * (n - len(pcm))
                power = [abs(x) for x in fft([v * (0.5 - 0.5 * math.cos(2 * math.pi * i / n))
                                              for i, v in enumerate(piece)])[:n // 2]]
                k = max(range(1, len(power) - 1), key=power.__getitem__)
                a, b, c = (math.log(power[i]) for i in (k - 1, k, k + 1))
                freq = (k + 0.5 * (a - c) / (a - 2 * b + c)) * gen_sfx.RATE / n
                semitones = 12 * math.log2(freq / gen_sfx.note("D4"))
                self.assertLess(abs(semitones - round(semitones)), 0.35, freq)
                self.assertIn(round(semitones) % 12, (0, 2, 4, 5, 6, 7, 9, 11), freq)   # 5: F# neighbours


class MusicTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.loops = {name: read(gen_sfx.MUSIC_OUT / f"{name}.wav", gen_sfx.MUSIC_RATE) for name in LOOPS}

    def test_names_lengths_and_levels(self):
        self.assertEqual(set(gen_sfx.MUSIC), set(LOOPS))
        for name, (seconds, low, high) in LOOPS.items():
            with self.subTest(name):
                pcm = self.loops[name]
                self.assertEqual(len(pcm), round(seconds * gen_sfx.MUSIC_RATE))
                self.assertLessEqual(max(map(abs, pcm)), round(gen_sfx.MUSIC_PEAK * 32767))
                self.assertTrue(low <= db(rms(pcm)) <= high, db(rms(pcm)))

    def test_layers_stay_in_step(self):
        self.assertEqual(len(self.loops["s07_ambient_pad"]) % len(self.loops["s11_tension_layer"]), 0)

    def test_loop_point_does_not_jump(self):
        for name, pcm in self.loops.items():
            with self.subTest(name):
                steps = [abs(b - a) for a, b in zip(pcm, pcm[1:])]
                self.assertLessEqual(abs(pcm[0] - pcm[-1]), max(steps))
                # The slope carries over too: a kink is a click as much as a step is.
                bends = max(abs(pcm[i + 1] - 2 * pcm[i] + pcm[i - 1]) for i in range(1, len(pcm) - 1))
                for i in (-1, 0):
                    self.assertLessEqual(abs(pcm[i + 1] - 2 * pcm[i] + pcm[i - 1]), bends)

    def test_no_broadband_click_or_gap_at_the_loop_point(self):
        for name, pcm in self.loops.items():
            with self.subTest(name):
                seam = pcm[-1024:] + pcm[:1024]
                self.assertLess(high_share(seam, gen_sfx.MUSIC_RATE, 4000), 0.001)
                window = gen_sfx.MUSIC_RATE // 2
                self.assertGreater(db(rms(pcm[-window:] + pcm[:window])), db(rms(pcm)) - 9)

    def test_energy_stays_low_so_it_sits_under_speech_consonants(self):
        for name, pcm in self.loops.items():
            with self.subTest(name):
                for start in range(0, len(pcm) - 4096, len(pcm) // 12):
                    self.assertLess(high_share(pcm[start:start + 4096], gen_sfx.MUSIC_RATE, 3000), 0.06)  # the shaker lives at 3-5 kHz

    def test_download_stays_small(self):
        files = [*gen_sfx.OUT.glob("*.wav"), *gen_sfx.MUSIC_OUT.glob("*.wav")]
        self.assertLess(sum(f.stat().st_size for f in files), 6_000_000)

    def test_import_settings_ask_for_an_uncompressed_loop(self):
        for name in LOOPS:
            with self.subTest(name):
                text = (gen_sfx.MUSIC_OUT / f"{name}.wav.import").read_text(encoding="utf-8")
                self.assertIn("edit/loop_mode=2", text)
                self.assertIn("compress/mode=0", text)


class DeterminismTests(unittest.TestCase):
    def test_new_files_are_reproduced_byte_for_byte(self):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            sfx, music = Path(tmp) / "sfx", Path(tmp) / "music"
            gen_sfx.main(sfx, music)
            pairs = [(sfx, gen_sfx.OUT, n) for n in MAX_EXTRA] + [(music, gen_sfx.MUSIC_OUT, n) for n in LOOPS]
            for made, committed, name in pairs:
                self.assertEqual((made / f"{name}.wav").read_bytes(),
                                 (committed / f"{name}.wav").read_bytes(), name)


if __name__ == "__main__":
    unittest.main()
