#!/usr/bin/env python3
"""AT-12: run an --auto=voice session and fail if the game left audio in user:// or temp.

The game gets its own empty TEMP and APPDATA (user:// lives under APPDATA), so every file found
there afterwards is its own doing, whatever other programs write meanwhile. A file that is written
and deleted again during the run is not seen. Build the game first. Windows only.

Usage: python tools/check_voice_files.py <godot.exe> <clips folder> [--project game]
Exit 0 clean, 1 audio found, 2 the check could not run.
"""

import argparse
import array
import math
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

AUDIO_EXTENSIONS = {".wav", ".mp3", ".ogg", ".oga", ".opus", ".flac", ".m4a", ".aac", ".wma",
                    ".aif", ".aiff", ".caf", ".webm", ".pcm", ".raw"}
MAGIC = (b"OggS", b"fLaC", b"ID3", b"caff")
MIN_SAMPLES = 800       # 50 ms at 16 kHz
LIKE_SOUND = 0.7        # neighbouring samples of speech agree; text and compressed data do not


def follows_itself(samples):
    """Correlation of each sample with the next one."""
    if len(samples) < MIN_SAMPLES:
        return 0.0
    mean = sum(samples) / len(samples)
    spread = sum((s - mean) ** 2 for s in samples)
    if spread == 0:
        return 0.0
    return sum((a - mean) * (b - mean) for a, b in zip(samples, samples[1:])) / spread


def why_audio(path):
    """Why the file counts as audio, or None. Headerless PCM can only be judged by its shape."""
    if path.suffix.lower() in AUDIO_EXTENSIONS:
        return "extension"
    with open(path, "rb") as f:
        data = f.read(1 << 20)
    if data[:4] == b"RIFF" and data[8:12] == b"WAVE":
        return "RIFF/WAVE header"
    if data.startswith(MAGIC):
        return "audio header"
    if follows_itself(array.array("h", data[:len(data) // 2 * 2])) > LIKE_SOUND:
        return "looks like 16-bit PCM"
    floats = array.array("f", data[:len(data) // 4 * 4])
    if all(math.isfinite(x) and abs(x) <= 1 for x in floats) and follows_itself(floats) > LIKE_SOUND:
        return "looks like float PCM"
    return None


def scan(root):
    """(relative path, reason) for every audio file under root."""
    files = sorted(p for p in Path(root).rglob("*") if p.is_file())
    return [(p.relative_to(root).as_posix(), why) for p in files if (why := why_audio(p))]


def main(argv=None):
    args = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    args.add_argument("godot")
    args.add_argument("clips")
    args.add_argument("--project", default="game")
    a = args.parse_args(argv)

    root = Path(tempfile.mkdtemp(prefix="igl-at12-"))
    try:
        env = dict(os.environ)
        for name in ("TEMP", "TMP", "APPDATA", "LOCALAPPDATA"):
            folder = root / name
            folder.mkdir()
            env[name] = str(folder)
        run = subprocess.run(
            [a.godot, "--headless", "--audio-driver", "Dummy", "--path", a.project, "--",
             "--auto=voice", f"--wav={Path(a.clips).resolve()}"],
            env=env, stdin=subprocess.DEVNULL, capture_output=True, text=True, errors="replace", timeout=600)
        lines = run.stdout.splitlines()
        summary = next((line for line in lines if line.startswith("CHECKS ")), None)
        sessions = sum(line.endswith(" done") and line.startswith("session ") for line in lines)
        files = [p for p in root.rglob("*") if p.is_file()]
        print(f"game: exit {run.returncode}, {summary}, {sessions} sessions finished, {len(files)} files written")
        for p in sorted(files):
            print(f"  {p.relative_to(root).as_posix()} ({p.stat().st_size} B)")

        for line in lines:
            if line.startswith(("FAIL ", "NOT MEASURABLE", "release to movement")):
                print(line)
        # No board in the private APPDATA means user:// was somewhere else and nothing was checked.
        if summary is None or sessions == 0 or not any(p.name == "leaderboard_auto.json" for p in files):
            print("NOT CHECKED: no finished voice session wrote to the private folders")
            print("\n".join(lines[-20:]), run.stderr[-2000:], sep="\n")
            return 2

        found = scan(root)
        for name, why in found:
            print(f"AUDIO {name}: {why}")
        print("FAIL: audio on disk" if found else "PASS: no audio file in user:// or temp")
        return 1 if found else 0
    finally:
        shutil.rmtree(root, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main())
