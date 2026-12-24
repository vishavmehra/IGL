#!/usr/bin/env python3
"""Generate teammate and commander voice WAVs with Piper (developer machine only).

Reads game/audio/voice/voice_manifest.json, writes one 22.05 kHz mono WAV per
line beside it and records each durationSec back into the manifest.

Environment:
  PIPER_EXE                 path to the piper executable (default: "piper" on PATH)
  PIPER_VOICE_<SPEAKER>     voice model (.onnx) for NOVA, ROOK, ECHO, VALE, COMMANDER

Voice licences must be recorded in the asset ledger before any WAV is committed.
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile
import wave
from pathlib import Path

MANIFEST = Path(__file__).resolve().parents[1] / "game" / "audio" / "voice" / "voice_manifest.json"
SAMPLE_RATE = 22050
MAX_SECONDS = 1.6
LENGTH_SCALE = {"Nova": 0.9, "Rook": 1.0, "Echo": 0.95, "Vale": 1.05, "Commander": 0.95}


def voice_var(speaker):
    return f"PIPER_VOICE_{speaker.upper()}"


def piper_command(exe, model, out, speaker):
    # The text goes in on stdin.
    # VERIFY IN PIPER: -m and -f are in the official CLI docs; text on stdin is documented
    # there only for the prebuilt binary, not for the pip "piper" command.
    # VERIFY IN PIPER: --length-scale is from the older Piper script; docs/CLI.md omits it.
    return [exe, "-m", model, "-f", str(out), "--length-scale", str(LENGTH_SCALE[speaker])]


def check_wav(path):
    """Return the duration in seconds, or raise ValueError if the file breaks the rules."""
    with wave.open(str(path), "rb") as w:
        rate, channels, frames = w.getframerate(), w.getnchannels(), w.getnframes()
    if rate != SAMPLE_RATE or channels != 1:
        raise ValueError(f"{rate} Hz / {channels} ch, need {SAMPLE_RATE} Hz mono (use a 22.05 kHz voice)")
    seconds = frames / rate
    if not 0 < seconds <= MAX_SECONDS:
        raise ValueError(f"{seconds:.2f} s, need more than 0 and at most {MAX_SECONDS} s")
    return round(seconds, 2)


def write_manifest(data, path):
    rows = ",\n    ".join(json.dumps(line, ensure_ascii=False) for line in data["lines"])
    path.write_text(f'{{\n  "schema": {data["schema"]},\n  "lines": [\n    {rows}\n  ]\n}}\n',
                    encoding="utf-8", newline="\n")


def main(argv=None):
    args = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    args.add_argument("--dry-run", action="store_true", help="print what would run; Piper not needed")
    dry_run = args.parse_args(argv).dry_run

    data = json.loads(MANIFEST.read_text(encoding="utf-8"))
    exe = os.environ.get("PIPER_EXE") or shutil.which("piper")

    if dry_run:
        for line in data["lines"]:
            model = os.environ.get(voice_var(line["speaker"]), f"<{voice_var(line['speaker'])}>")
            cmd = piper_command(exe or "piper", model, MANIFEST.parent / line["file"], line["speaker"])
            print(f"{line['id']}: {line['caption']!a}\n  {subprocess.list2cmdline(cmd)}")
        print(f"Dry run: {len(data['lines'])} lines, nothing generated.")
        return 0

    if not exe or not shutil.which(exe):
        print("Piper not found. Install it and set PIPER_EXE to its full path, or put 'piper' on PATH.\n"
              "Use --dry-run to preview without Piper.", file=sys.stderr)
        return 2
    missing = sorted({voice_var(l["speaker"]) for l in data["lines"]
                      if not Path(os.environ.get(voice_var(l["speaker"]), "")).is_file()})
    if missing:
        print("Set these to voice model files: " + ", ".join(missing), file=sys.stderr)
        return 2

    failed = []
    with tempfile.TemporaryDirectory() as tmp:
        for line in data["lines"]:
            out = Path(tmp) / line["file"]
            cmd = piper_command(exe, os.environ[voice_var(line["speaker"])], out, line["speaker"])
            try:
                subprocess.run(cmd, input=line["caption"].encode("utf-8"), check=True,
                               env={**os.environ, "PYTHONUTF8": "1"})
                line["durationSec"] = check_wav(out)
                shutil.move(out, MANIFEST.parent / line["file"])
                print(f"{line['id']}: {line['durationSec']} s")
            except (subprocess.CalledProcessError, OSError, ValueError, wave.Error) as error:
                failed.append(f"{line['id']}: {error}")
    write_manifest(data, MANIFEST)
    if failed:
        print("Failed lines:\n" + "\n".join(failed), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
