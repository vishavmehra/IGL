"""The audio detector of check_voice_files.py, on planted files."""

import array
import math
import os
import tempfile
import unittest
from pathlib import Path

from check_voice_files import scan


def tone(kind, scale):
    wave = (math.sin(i / 8) * scale for i in range(4000))
    return array.array(kind, map(int, wave) if kind == "h" else wave).tobytes()


class ScanTests(unittest.TestCase):
    def found(self, name, data):
        with tempfile.TemporaryDirectory() as root:
            Path(root, name).write_bytes(data)
            return [why for _, why in scan(root)]

    def test_audio_is_found_by_name_header_or_shape(self):
        self.assertEqual(["extension"], self.found("a.WAV", b""))
        self.assertEqual(["RIFF/WAVE header"], self.found("a.tmp", b"RIFF\0\0\0\0WAVEfmt "))
        self.assertEqual(["audio header"], self.found("a.bin", b"OggS\0\0"))
        self.assertEqual(["looks like 16-bit PCM"], self.found("a.dat", tone("h", 9000)))
        self.assertEqual(["looks like float PCM"], self.found("a.dat", tone("f", 0.3)))

    def test_ordinary_files_are_not(self):
        self.assertEqual([], self.found("leaderboard.json", b'{"schema":1,"entries":[]}' * 200))
        self.assertEqual([], self.found("sessions.log", b"2027-01-01 12:00 score=900 voice\n" * 200))
        self.assertEqual([], self.found("cache.bin", os.urandom(8000)))
        self.assertEqual([], self.found("zeros", bytes(8000)))


if __name__ == "__main__":
    unittest.main()
