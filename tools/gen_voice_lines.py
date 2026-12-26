#!/usr/bin/env python3
"""Generate and post-process teammate and commander voice WAVs (developer machine only).

Speaks each line of game/audio/voice/voice_manifest.json with Piper (or, with --from,
takes the owner's own recordings), trims, equalises and saves 22.05 kHz mono 16-bit WAVs
beside the manifest, then records each durationSec in it. Existing WAVs are kept unless
--overwrite is given.

Environment:
  PIPER_EXE                 path to the piper executable (default: "piper" on PATH)
  PIPER_VOICE_<SPEAKER>     voice model (.onnx) for NOVA, ROOK, ECHO, VALE, COMMANDER

Piper is the "piper-tts" package in a local virtual environment; it is never shipped or run by
the game. Voices used for the committed WAVs (all from huggingface.co/rhasspy/piper-voices):

  NOVA       en_US-kristin-medium  LibriVox recordings, public domain
  ROOK       en_US-joe-medium      OHF-Voice/voice-datasets, CC0
  ECHO       en_US-mike-medium     OHF-Voice/voice-datasets, CC0
  VALE       en_GB-alba-medium     Edinburgh DataShare 10283/3270, CC BY 4.0 (attribute)
  COMMANDER  en_US-norman-medium   LibriVox recordings, public domain

Voice licences must be recorded in the asset ledger before any WAV is committed.
"""
import argparse
import json
import math
import os
import re
import shutil
import subprocess
import sys
import tempfile
import wave
from array import array
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "game" / "audio" / "voice" / "voice_manifest.json"
VOICE_LINES = ROOT / "src" / "IGL.Core" / "Config" / "VoiceLines.cs"
SAMPLE_RATE = 22050
MAX_SECONDS = 1.6
# A line that comes out too long is spoken again slightly faster; the text never changes.
SPEED_STEPS = (1.0, 0.93, 0.86)
LEVEL_TOLERANCE_DB = 1.0
EDGE_LIMIT = 0.02               # a file that starts or ends louder than this clicks on playback
LENGTH_SCALE = {"Nova": 0.9, "Rook": 1.0, "Echo": 0.95, "Vale": 1.05, "Commander": 1.09}
# The commander's longer lines: the attract demo has its next cue 1.2 s after some of them.
LINE_SPEED = {"VC_TWO_A_LONG": 0.87, "VC_ROTATE_B": 0.87, "VC_THREE_VENT": 0.8}
# RMS, not LUFS: the standard library has no loudness meter, and on short speech RMS is close enough.
TARGET_RMS = 10 ** (-18 / 20)
PEAK_CEILING = 10 ** (-1 / 20)
TRIM_FLOOR = 10 ** (-40 / 20)   # relative to the line's own peak
RADIO_HZ = (200, 6000)          # teammates only; the commander is a person in the room
# Echo and Vale are dull next to the others (1-4 kHz against 200-1000 Hz), so their top is lifted;
# the commander gets a little, to sound livelier.
SHELF_HZ = 1500
SHELF_DB = {"Echo": 7.0, "Vale": 7.0, "Commander": 3.0}
# Piper runs a repeated word together whatever the punctuation, so these are spoken apart and joined.
TAKES_APART = {"VC_HOLD": ("Hold.", "hold.")}
PAUSE_SECONDS = 0.11            # plus the 20 ms trim() leaves on each side


def voice_var(speaker):
    return f"PIPER_VOICE_{speaker.upper()}"


def piper_command(exe, model, out, speaker, speed=1.0):
    # The text goes in on stdin: piper-tts 1.9.2 reads it when no text argument or file is given.
    return [exe, "-m", model, "-f", str(out), "--length-scale",
            str(round(LENGTH_SCALE[speaker] * speed, 3))]


def read_wav(path):
    """Return (mono samples in -1..1, sample rate) of a 16-bit PCM WAV."""
    with wave.open(str(path), "rb") as w:
        if w.getsampwidth() != 2:
            raise ValueError("need 16-bit PCM")
        channels, rate = w.getnchannels(), w.getframerate()
        pcm = array("h", w.readframes(w.getnframes()))
    if sys.byteorder == "big":
        pcm.byteswap()
    return [sum(pcm[i:i + channels]) / (channels * 32768) for i in range(0, len(pcm), channels)], rate


def write_wav(path, samples):
    pcm = array("h", (round(max(-1.0, min(1.0, s)) * 32767) for s in samples))
    if sys.byteorder == "big":
        pcm.byteswap()
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(pcm.tobytes())


def biquad(samples, rate, cutoff, highpass):
    """Second-order Butterworth filter (RBJ cookbook)."""
    w = 2 * math.pi * cutoff / rate
    cos, alpha = math.cos(w), math.sin(w) / math.sqrt(2)
    edge = (1 + cos) / 2 if highpass else (1 - cos) / 2
    mid = -(1 + cos) if highpass else 1 - cos
    a0, a1, a2 = 1 + alpha, -2 * cos, 1 - alpha
    out, x1, x2, y1, y2 = [], 0.0, 0.0, 0.0, 0.0
    for x in samples:
        y = (edge * x + mid * x1 + edge * x2 - a1 * y1 - a2 * y2) / a0
        out.append(y)
        x1, x2, y1, y2 = x, x1, y, y1
    return out


def high_shelf(samples, rate, cutoff, db):
    """Raise (or lower) everything above the cutoff by `db` (RBJ cookbook, slope 1)."""
    w, a = 2 * math.pi * cutoff / rate, 10 ** (db / 40)
    cos, beta = math.cos(w), math.sin(w) * math.sqrt(2 * a)
    b0 = a * ((a + 1) + (a - 1) * cos + beta)
    b1 = -2 * a * ((a - 1) + (a + 1) * cos)
    b2 = a * ((a + 1) + (a - 1) * cos - beta)
    a0 = (a + 1) - (a - 1) * cos + beta
    a1 = 2 * ((a - 1) - (a + 1) * cos)
    a2 = (a + 1) - (a - 1) * cos - beta
    out, x1, x2, y1, y2 = [], 0.0, 0.0, 0.0, 0.0
    for x in samples:
        y = (b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        out.append(y)
        x1, x2, y1, y2 = x, x1, y, y1
    return out


def resample(samples, rate):
    if rate == SAMPLE_RATE:
        return samples
    if rate > SAMPLE_RATE:  # remove what the lower rate cannot hold, or it folds back as noise
        for _ in range(2):
            samples = biquad(samples, rate, SAMPLE_RATE * 0.45, False)
    step = rate / SAMPLE_RATE
    last = len(samples) - 1
    out = []
    for i in range(int(len(samples) / step)):
        pos = i * step
        low = int(pos)
        high = min(low + 1, last)
        out.append(samples[low] + (samples[high] - samples[low]) * (pos - low))
    return out


def trim(samples):
    peak = max(map(abs, samples), default=0)
    if peak < 0.001:
        raise ValueError("the audio is silent")
    floor = peak * TRIM_FLOOR
    first = next(i for i, s in enumerate(samples) if abs(s) > floor)
    last = next(i for i in range(len(samples) - 1, -1, -1) if abs(samples[i]) > floor)
    pad = SAMPLE_RATE // 50  # 20 ms, so soft consonants are not clipped off
    return samples[max(0, first - pad):last + pad + 1]


def rms(samples):
    return math.sqrt(sum(s * s for s in samples) / len(samples))


def equalise(samples):
    """Bring the line to the common loudness; peaks are soft-limited rather than clipped."""
    knee = PEAK_CEILING * 0.7
    room = PEAK_CEILING - knee

    def limit(x):
        return x if abs(x) <= knee else math.copysign(knee + room * math.tanh((abs(x) - knee) / room), x)

    gain = TARGET_RMS / rms(samples)
    for _ in range(4):  # limiting removes some energy, so the gain is corrected a few times
        gain *= TARGET_RMS / rms([limit(s * gain) for s in samples])
    return [limit(s * gain) for s in samples]


def fade(samples):
    out = list(samples)
    for seconds, indices in ((0.005, range(len(out))), (0.015, range(len(out) - 1, -1, -1))):
        length = min(int(SAMPLE_RATE * seconds), len(out))
        for step, i in zip(range(length), indices):
            out[i] *= step / length
    return out


def process(source, target, speaker):
    """Turn a raw voice WAV into the game's format."""
    samples, rate = read_wav(source)
    samples = resample(samples, rate)
    if speaker != "Commander":
        samples = biquad(biquad(samples, SAMPLE_RATE, RADIO_HZ[0], True), SAMPLE_RATE, RADIO_HZ[1], False)
    if speaker in SHELF_DB:
        samples = high_shelf(samples, SAMPLE_RATE, SHELF_HZ, SHELF_DB[speaker])
    write_wav(target, fade(equalise(trim(samples))))


def check_wav(path):
    """Return the duration in seconds, or raise ValueError if the file breaks the rules."""
    with wave.open(str(path), "rb") as w:
        rate, channels, frames, width = w.getframerate(), w.getnchannels(), w.getnframes(), w.getsampwidth()
    if (rate, channels, width) != (SAMPLE_RATE, 1, 2):
        raise ValueError(f"{rate} Hz / {channels} ch / {8 * width} bit, need {SAMPLE_RATE} Hz mono 16 bit")
    seconds = frames / rate
    if not 0 < seconds <= MAX_SECONDS:
        raise ValueError(f"{seconds:.2f} s, need more than 0 and at most {MAX_SECONDS} s")
    return round(seconds, 2)


def check_sound(path):
    """Raise ValueError if a finished line is off the common level or would click."""
    samples = read_wav(path)[0]
    level = 20 * math.log10(max(rms(samples), 1e-9) / TARGET_RMS)
    if abs(level) > LEVEL_TOLERANCE_DB:
        raise ValueError(f"level is {level:+.1f} dB from the common loudness")
    if max(map(abs, samples)) > PEAK_CEILING + 1 / 32767:
        raise ValueError("peaks above the ceiling")
    if max(abs(samples[0]), abs(samples[-1])) > EDGE_LIMIT:
        raise ValueError("starts or ends abruptly (click)")


def core_lines(source):
    """id -> (speaker, text) as written in VoiceLines.cs."""
    found = re.findall(r'new\("(\w+)",\s*("\w+"|Commander),\s*VoiceEvent\.\w+,\s*"([^"]*)"\)',
                       source.read_text(encoding="utf-8"))
    return {line_id: (speaker.strip('"'), text) for line_id, speaker, text in found}


def check(manifest=None, voice_lines=None):
    """Return every way the manifest, VoiceLines.cs and the WAV folder disagree."""
    manifest, voice_lines = manifest or MANIFEST, voice_lines or VOICE_LINES
    lines = json.loads(manifest.read_text(encoding="utf-8"))["lines"]
    core = core_lines(voice_lines)
    listed = {line["id"]: line for line in lines}
    problems = [] if core else [f"no lines found in {voice_lines.name}"]
    problems += [f"{i}: in VoiceLines.cs but not in the manifest" for i in core if i not in listed]
    problems += [f"{i}: in the manifest but not in VoiceLines.cs" for i in listed if i not in core]
    problems += [f"{i}: speaker or text differs from VoiceLines.cs" for i, line in listed.items()
                 if i in core and core[i] != (line["speaker"], line["caption"])]
    for line in lines:
        path = manifest.parent / line["file"]
        if not path.is_file():
            problems.append(f"{line['id']}: missing file {line['file']}")
            continue
        try:
            if check_wav(path) != line["durationSec"]:
                problems.append(f"{line['id']}: durationSec in the manifest does not match the file")
            check_sound(path)
        except (ValueError, wave.Error, EOFError) as error:
            problems.append(f"{line['id']}: {error}")
    wanted = {line["file"] for line in lines}
    problems += [f"extra file {p.name}" for p in sorted(manifest.parent.glob("*.wav")) if p.name not in wanted]
    return problems


def speak(exe, model, line, raw, out):
    """Synthesise and process one line, a little faster each time it comes out too long."""
    for speed in SPEED_STEPS:
        cmd = piper_command(exe, model, raw, line["speaker"], speed * LINE_SPEED.get(line["id"], 1.0))
        takes = []
        for text in TAKES_APART.get(line["id"], (line["caption"],)):
            subprocess.run(cmd, input=text.encode("utf-8"), check=True,
                           env={**os.environ, "PYTHONUTF8": "1"})
            if line["id"] in TAKES_APART:
                samples, rate = read_wav(raw)
                takes.append(trim(resample(samples, rate)))
        if takes:
            silence = [0.0] * round(PAUSE_SECONDS * SAMPLE_RATE)
            write_wav(raw, takes[0] + [s for take in takes[1:] for s in silence + take])
        process(raw, out, line["speaker"])
        if len(read_wav(out)[0]) <= MAX_SECONDS * SAMPLE_RATE:
            if speed != 1.0:
                print(f"{line['id']}: spoken at length scale x{speed} to fit")
            return


def write_manifest(data, path):
    rows = ",\n    ".join(json.dumps(line, ensure_ascii=False) for line in data["lines"])
    path.write_text(f'{{\n  "schema": {data["schema"]},\n  "lines": [\n    {rows}\n  ]\n}}\n',
                    encoding="utf-8", newline="\n")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--dry-run", action="store_true", help="print what would run; Piper not needed")
    parser.add_argument("--check", action="store_true", help="verify the files; Piper not needed")
    parser.add_argument("--from", dest="source", type=Path, metavar="DIR",
                        help="process your own 16-bit recordings (same file names) instead of using Piper")
    parser.add_argument("--overwrite", action="store_true", help="replace WAVs that already exist")
    args = parser.parse_args(argv)

    if args.check:
        problems = check()
        print("\n".join(problems) if problems else "All voice lines are present and valid.")
        return 1 if problems else 0

    data = json.loads(MANIFEST.read_text(encoding="utf-8"))
    exe = os.environ.get("PIPER_EXE") or shutil.which("piper")
    todo = [l for l in data["lines"] if args.overwrite or not (MANIFEST.parent / l["file"]).exists()]

    if args.dry_run:
        for line in data["lines"]:
            if args.source:
                how = f"process {args.source / line['file']}"
            else:
                model = os.environ.get(voice_var(line["speaker"]), f"<{voice_var(line['speaker'])}>")
                how = subprocess.list2cmdline(
                    piper_command(exe or "piper", model, MANIFEST.parent / line["file"], line["speaker"]))
            skip = "" if line in todo else " (exists, kept)"
            print(f"{line['id']}: {line['caption']!a}{skip}\n  {how}")
        print(f"Dry run: {len(data['lines'])} lines, nothing generated.")
        return 0

    if args.source:
        if args.source.resolve() == MANIFEST.parent.resolve():
            print("--from must not be the game's voice folder: keep your recordings elsewhere.", file=sys.stderr)
            return 2
    elif todo:
        if not exe or not shutil.which(exe):
            print("Piper not found. Install it and set PIPER_EXE to its full path, or put 'piper' on PATH.\n"
                  "Use --dry-run to preview without Piper.", file=sys.stderr)
            return 2
        missing = sorted({voice_var(l["speaker"]) for l in todo
                          if not Path(os.environ.get(voice_var(l["speaker"]), "")).is_file()})
        if missing:
            print("Set these to voice model files: " + ", ".join(missing), file=sys.stderr)
            return 2

    failed = []
    with tempfile.TemporaryDirectory() as tmp:
        for line in todo:
            raw, out = Path(tmp) / "raw.wav", Path(tmp) / line["file"]
            try:
                if args.source:
                    process(args.source / line["file"], out, line["speaker"])
                else:
                    speak(exe, os.environ[voice_var(line["speaker"])], line, raw, out)
                line["durationSec"] = check_wav(out)
                shutil.move(out, MANIFEST.parent / line["file"])
                print(f"{line['id']}: {line['durationSec']} s")
            except (subprocess.CalledProcessError, OSError, ValueError, wave.Error, EOFError) as error:
                failed.append(f"{line['id']}: {error}")
    print(f"{len(data['lines']) - len(todo)} existing files kept.")
    if len(failed) < len(todo):
        write_manifest(data, MANIFEST)
    if failed:
        print("Failed lines:\n" + "\n".join(failed), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
