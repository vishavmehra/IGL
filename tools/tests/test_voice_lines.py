"""Post-processing and --check, on generated tones in a temporary folder."""
import contextlib
import io
import json
import math
import sys
import tempfile
import unittest
import wave
from array import array
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gen_voice_lines as gen


def tone(path, hz=1000, level=0.3, seconds=0.5, silence=0.4, rate=48000, channels=2):
    quiet = [0.0] * int(rate * silence)
    body = [level * math.sin(2 * math.pi * hz * i / rate) for i in range(int(rate * seconds))]
    pcm = array("h", (round(s * 32767) for s in quiet + body + quiet for _ in range(channels)))
    if sys.byteorder == "big":
        pcm.byteswap()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm.tobytes())


class Folder(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.tmp = Path(temp.name)

    def processed(self, speaker="Rook", **shape):
        tone(self.tmp / "raw.wav", **shape)
        gen.process(self.tmp / "raw.wav", self.tmp / "out.wav", speaker)
        gen.check_wav(self.tmp / "out.wav")  # format and length
        return gen.read_wav(self.tmp / "out.wav")[0]


class ProcessTests(Folder):
    def test_trims_silence_and_fades(self):
        samples = self.processed()
        self.assertAlmostEqual(len(samples) / gen.SAMPLE_RATE, 0.54, delta=0.03)  # tone plus padding
        self.assertLess(max(abs(samples[0]), abs(samples[-1])), 0.01)

    def test_equal_loudness(self):
        for level in (0.02, 0.3, 0.99):
            with self.subTest(level):
                samples = self.processed(level=level)
                self.assertAlmostEqual(20 * math.log10(gen.rms(samples) / gen.TARGET_RMS), 0, delta=0.3)
                self.assertLessEqual(max(map(abs, samples)), gen.PEAK_CEILING)

    def test_radio_band_is_for_teammates_only(self):
        # A rumble under the voice tone: the teammate filter removes it, the commander keeps it.
        def rumble_share(speaker):
            tone(self.tmp / "a.wav", hz=50, silence=0)
            tone(self.tmp / "b.wav", hz=1000, silence=0)
            mix = [(a + b) / 2 for a, b in zip(gen.read_wav(self.tmp / "a.wav")[0],
                                               gen.read_wav(self.tmp / "b.wav")[0])]
            with wave.open(str(self.tmp / "raw.wav"), "wb") as w:
                w.setnchannels(1)
                w.setsampwidth(2)
                w.setframerate(48000)
                w.writeframes(array("h", (round(s * 32767) for s in mix)).tobytes())
            gen.process(self.tmp / "raw.wav", self.tmp / "out.wav", speaker)
            out = gen.read_wav(self.tmp / "out.wav")[0]
            turn = 2 * math.pi * 50 / gen.SAMPLE_RATE
            return abs(sum(s * complex(math.cos(turn * i), math.sin(turn * i))
                           for i, s in enumerate(out))) / len(out)

        self.assertLess(rumble_share("Rook"), rumble_share("Commander") / 4)

    def test_high_shelf_lifts_the_top_of_the_dull_voices_only(self):
        def top_to_bottom(speaker):
            levels = []
            for hz in (4000, 400):
                samples = [math.sin(2 * math.pi * hz * i / gen.SAMPLE_RATE) for i in range(4410)]
                if speaker in gen.SHELF_DB:
                    samples = gen.high_shelf(samples, gen.SAMPLE_RATE, gen.SHELF_HZ, gen.SHELF_DB[speaker])
                levels.append(20 * math.log10(gen.rms(samples[441:])))
            return levels[0] - levels[1]

        self.assertEqual(set(gen.SHELF_DB), {"Echo", "Vale", "Commander"})
        for speaker in gen.SHELF_DB:
            self.assertAlmostEqual(top_to_bottom(speaker), gen.SHELF_DB[speaker], delta=0.5)
        self.assertAlmostEqual(top_to_bottom("Rook"), 0, delta=0.1)

    def test_silence_is_refused(self):
        with self.assertRaises(ValueError):
            self.processed(level=0)


class FilesTests(Folder):
    def setUp(self):
        super().setUp()
        self.voice = self.tmp / "voice"
        self.raw = self.tmp / "recordings"
        self.voice.mkdir()
        self.raw.mkdir()
        self.manifest = self.voice / "voice_manifest.json"
        lines = [{"id": "VL_A", "file": "a.wav", "speaker": "Rook", "caption": "Go.", "durationSec": None},
                 {"id": "VC_B", "file": "b.wav", "speaker": "Commander", "caption": "Hold.", "durationSec": None}]
        gen.write_manifest({"schema": 1, "lines": lines}, self.manifest)
        self.core = self.tmp / "VoiceLines.cs"
        self.core.write_text('new("VL_A", "Rook", VoiceEvent.Hold, "Go."),\n'
                             'new("VC_B", Commander, VoiceEvent.Attract, "Hold."),\n', encoding="utf-8")
        patch = mock.patch.multiple(gen, MANIFEST=self.manifest, VOICE_LINES=self.core)
        patch.start()
        self.addCleanup(patch.stop)

    def run_main(self, *args):
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            return gen.main(list(args))

    def test_recordings_are_processed_and_pass_the_check(self):
        for name in ("a.wav", "b.wav"):
            tone(self.raw / name)
        self.assertEqual(self.run_main("--from", str(self.raw)), 0)
        self.assertEqual(gen.check(), [])
        self.assertEqual(self.run_main("--check"), 0)

    def test_existing_files_are_kept_unless_asked(self):
        for name in ("a.wav", "b.wav"):
            tone(self.raw / name)
        tone(self.voice / "a.wav", rate=gen.SAMPLE_RATE, channels=1)
        before = (self.voice / "a.wav").read_bytes()
        self.run_main("--from", str(self.raw))
        self.assertEqual((self.voice / "a.wav").read_bytes(), before)
        self.run_main("--from", str(self.raw), "--overwrite")
        self.assertNotEqual((self.voice / "a.wav").read_bytes(), before)

    def test_check_reports_missing_extra_long_and_unknown(self):
        tone(self.voice / "a.wav", seconds=2, rate=gen.SAMPLE_RATE, channels=1)
        tone(self.voice / "old.wav")
        self.core.write_text(self.core.read_text(encoding="utf-8")
                             + 'new("VL_C", "Nova", VoiceEvent.Hold, "Hi."),\n', encoding="utf-8")
        report = "\n".join(gen.check())
        for expected in ("VL_C: in VoiceLines.cs", "missing file b.wav", "extra file old.wav", "at most 1.6 s"):
            self.assertIn(expected, report)

    def test_check_reports_quiet_and_abrupt_files(self):
        for name, level in (("a.wav", 0.01), ("b.wav", 0.18)):  # b is on level but not faded
            tone(self.voice / name, level=level, silence=0, seconds=0.50025, rate=gen.SAMPLE_RATE, channels=1)
        with wave.open(str(self.voice / "b.wav"), "rb") as w:
            frames = w.readframes(w.getnframes())
        with wave.open(str(self.voice / "b.wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(gen.SAMPLE_RATE)
            w.writeframes(frames[20:])  # drop the first 10 samples: the file now starts mid-wave
        manifest = json.loads(self.manifest.read_text(encoding="utf-8"))
        for line in manifest["lines"]:
            line["durationSec"] = gen.check_wav(self.voice / line["file"])
        gen.write_manifest(manifest, self.manifest)
        report = "\n".join(gen.check())
        self.assertIn("VL_A: level is", report)
        self.assertIn("VC_B: starts or ends abruptly", report)

    def test_dry_run_writes_nothing(self):
        before = self.manifest.read_bytes()
        self.assertEqual(self.run_main("--dry-run"), 0)
        self.assertEqual(self.manifest.read_bytes(), before)
        self.assertEqual(list(self.voice.glob("*.wav")), [])


class RepositoryTests(unittest.TestCase):
    def test_demo_lines_end_before_the_next_cue(self):
        # DemoTimeline says these two at 1.6 s and the next line at 2.8 s.
        lines = json.loads(gen.MANIFEST.read_text(encoding="utf-8"))["lines"]
        seconds = {l["id"]: l["durationSec"] for l in lines}
        for line_id in ("VC_TWO_A_LONG", "VC_THREE_VENT"):
            self.assertLessEqual(seconds[line_id], 1.1, line_id)

    def test_manifest_matches_core(self):
        lines = json.loads(gen.MANIFEST.read_text(encoding="utf-8"))["lines"]
        self.assertEqual({l["id"]: (l["speaker"], l["caption"]) for l in lines}, gen.core_lines(gen.VOICE_LINES))


if __name__ == "__main__":
    unittest.main()
