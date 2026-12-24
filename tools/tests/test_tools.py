import contextlib
import io
import json
import sys
import tempfile
import unittest
import wave
from array import array
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gen_sfx
import gen_voice_lines

# Upper limits from the audio asset list, in seconds.
MAX_SFX = {"s01_reveal_ping": 0.3, "s02_call_correct": 0.3, "s03_call_wrong": 0.3,
           "s04_squad_whoosh": 0.4, "s05_round_win": 1.2, "s06_round_lose": 1.0, "s08_count_tick": 0.1}


class ManifestTests(unittest.TestCase):
    def setUp(self):
        self.data = json.loads(gen_voice_lines.MANIFEST.read_text(encoding="utf-8"))
        self.lines = self.data["lines"]

    def test_schema_and_count(self):
        self.assertEqual(self.data["schema"], 1)
        self.assertEqual(sum(l["id"].startswith("VL_") for l in self.lines), 29)
        self.assertEqual(sum(l["id"].startswith("VC_") for l in self.lines), 6)

    def test_ids_and_files_are_unique(self):
        for key in ("id", "file"):
            values = [l[key] for l in self.lines]
            self.assertEqual(len(values), len(set(values)), key)

    def test_fields(self):
        for line in self.lines:
            with self.subTest(line["id"]):
                self.assertEqual(set(line), {"id", "file", "speaker", "caption", "durationSec", "event"})
                self.assertIn(line["speaker"], gen_voice_lines.LENGTH_SCALE)
                self.assertTrue(line["event"])
                self.assertRegex(line["file"], r"^v\d\d_[a-z0-9_]+\.wav$")
                # 40 is the HUD text limit; the docs give no separate caption limit.
                self.assertTrue(0 < len(line["caption"]) <= 40)

    def test_generated_files_match_durations(self):
        # durationSec stays null until the WAV has been generated.
        for line in self.lines:
            path = gen_voice_lines.MANIFEST.parent / line["file"]
            with self.subTest(line["id"]):
                if line["durationSec"] is None:
                    self.assertFalse(path.exists(), "WAV without a recorded duration")
                else:
                    self.assertEqual(gen_voice_lines.check_wav(path), line["durationSec"])

    def test_dry_run(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(gen_voice_lines.main(["--dry-run"]), 0)
        self.assertIn("35 lines", out.getvalue())


class SfxTests(unittest.TestCase):
    def test_committed_wavs(self):
        self.assertEqual(set(gen_sfx.SFX), set(MAX_SFX))
        for name, limit in MAX_SFX.items():
            with self.subTest(name), wave.open(str(gen_sfx.OUT / f"{name}.wav"), "rb") as w:
                self.assertEqual((w.getnchannels(), w.getsampwidth(), w.getframerate()), (1, 2, gen_sfx.RATE))
                pcm = array("h", w.readframes(w.getnframes()))
                if sys.byteorder == "big":
                    pcm.byteswap()
                self.assertTrue(0 < len(pcm) / gen_sfx.RATE < limit)
                peak = max(map(abs, pcm))
                self.assertTrue(29000 < peak <= round(gen_sfx.PEAK * 32767), peak)
                # Starting or ending away from zero is heard as a click.
                self.assertLess(max(abs(pcm[0]), abs(pcm[-1])), 100)

    def test_output_is_deterministic(self):
        with tempfile.TemporaryDirectory() as tmp, contextlib.redirect_stdout(io.StringIO()):
            gen_sfx.main(Path(tmp))
            for name in MAX_SFX:
                self.assertEqual((Path(tmp) / f"{name}.wav").read_bytes(),
                                 (gen_sfx.OUT / f"{name}.wav").read_bytes(), name)


if __name__ == "__main__":
    unittest.main()
