"""Booth metrics from one or more session logs (user://sessions.log and its rotated copy).

    python tools/session_stats.py sessions.log sessions.old.log
"""
import argparse
import json
import statistics
import sys
from datetime import datetime
from pathlib import Path

NUMBERS = ("score", "durationSec", "heard", "recognised")
HEADER = ("day", "plays", "plays/hour", "median length", "finish rate",
          "recognised", "keyboard", "avg score", "round 1 won")


def parse(line):
    """One play, or None when the line is damaged."""
    try:
        play = json.loads(line)
        if play["schema"] != 1 or play["mode"] not in ("voice", "keyboard") or type(play["finished"]) is not bool:
            return None
        if any(type(play[key]) not in (int, float) for key in NUMBERS):
            return None
        wins = play.get("roundWins", [])   # absent in lines written before it was logged
        if type(wins) is not list or any(type(won) is not bool for won in wins):
            return None
        play["roundWins"] = wins
        play["time"] = datetime.fromisoformat(play["time"])
        return play
    except (ValueError, KeyError, TypeError):
        return None


def read(paths):
    plays, damaged = [], 0
    for path in paths:
        # A line cut off by a power loss may hold broken bytes; it must not stop the report.
        for line in Path(path).read_text(encoding="utf-8", errors="replace").splitlines():
            if not line.strip():
                continue
            play = parse(line)
            if play is None:
                damaged += 1
            else:
                plays.append(play)
    return plays, damaged


def percent(part, whole):
    return f"{100 * part / whole:.0f}%" if whole else "-"


def row(label, plays):
    # Hours in which someone played, so nights and breaks do not dilute the throughput.
    hours = len({(p["time"].date(), p["time"].hour) for p in plays})
    finished = [p["score"] for p in plays if p["finished"]]
    voice = [p for p in plays if p["mode"] == "voice"]
    first = [p["roundWins"][0] for p in plays if p["roundWins"]]
    return (label,
            str(len(plays)),
            f"{len(plays) / hours:.1f}",
            f"{statistics.median(p['durationSec'] for p in plays):.0f} s",
            percent(len(finished), len(plays)),
            percent(sum(p["recognised"] for p in voice), sum(p["heard"] for p in voice)),
            percent(len(plays) - len(voice), len(plays)),
            f"{statistics.mean(finished):.0f}" if finished else "-",
            percent(sum(first), len(first)))


def table(plays):
    days = sorted({p["time"].date() for p in plays})
    rows = [HEADER] + [row(d.isoformat(), [p for p in plays if p["time"].date() == d]) for d in days]
    rows.append(row("all", plays))
    widths = [max(map(len, column)) for column in zip(*rows)]
    return "\n".join("  ".join(cell.ljust(w) for cell, w in zip(r, widths)).rstrip() for r in rows)


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("logs", nargs="+", type=Path)
    args = ap.parse_args(argv)
    try:
        plays, damaged = read(args.logs)
    except OSError as error:
        print(f"Cannot read log: {error}", file=sys.stderr)
        return 1
    print(table(plays) if plays else "No plays found.")
    if plays:
        print("\nplays/hour: per clock hour with at least one play. recognised: voice plays only."
              " avg score: finished plays only. round 1 won: plays in which round 1 ended.")
    print(f"Damaged lines skipped: {damaged}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
