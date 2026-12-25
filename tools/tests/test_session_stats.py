import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import session_stats


def line(time="2027-01-20T14:00:00+05:30", **changes):
    play = {"schema": 1, "time": time, "score": 100, "roundsWon": 1, "mode": "voice", "durationSec": 90.0,
            "heard": 4, "recognised": 3, "recognisedPct": 75, "avgReactionMs": 900,
            "finished": True, "abandonedIn": None}
    play.update(changes)
    return json.dumps(play)


class SessionStatsTests(unittest.TestCase):
    def run_tool(self, *logs):
        with tempfile.TemporaryDirectory() as tmp:
            paths = []
            for i, data in enumerate(logs):
                path = Path(tmp) / f"{i}.log"
                path.write_bytes(data if isinstance(data, bytes) else data.encode("utf-8"))
                paths.append(str(path))
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                self.assertEqual(session_stats.main(paths), 0)
            return out.getvalue()

    def cells(self, text, label):
        row = next(r for r in text.splitlines() if r.startswith(label + " "))
        return [c.strip() for c in row.split("  ") if c.strip()]

    def test_metrics_per_day_over_two_logs(self):
        first = "\n".join([
            line(roundWins=[True, False, True]),
            line("2027-01-20T14:30:00+05:30", score=300, durationSec=100.0, heard=6, recognised=6, roundWins=[False, True]),
            line("2027-01-20T16:00:00+05:30", finished=False, score=5, durationSec=20.0, heard=0, recognised=0),
        ])
        second = line("2027-01-21T10:00:00+05:30", mode="keyboard", heard=2, recognised=0, score=500, roundWins=[True])

        out = self.run_tool(first, second)

        self.assertEqual(self.cells(out, "2027-01-20"),
                         ["2027-01-20", "3", "1.5", "90 s", "67%", "90%", "0%", "200", "50%"])
        self.assertEqual(self.cells(out, "2027-01-21"),
                         ["2027-01-21", "1", "1.0", "90 s", "100%", "-", "100%", "500", "100%"])
        self.assertEqual(self.cells(out, "all"), ["all", "4", "1.3", "90 s", "75%", "90%", "25%", "300", "67%"])
        self.assertIn("Damaged lines skipped: 0", out)

    def test_damaged_lines_are_skipped_and_counted(self):
        bad = [line()[:40], "[1]", line(schema=2), line(score="12"), line(time="yesterday"), line(roundWins=[1])]
        data = ("\n".join([line(), "", *bad]) + "\n").encode("utf-8") + b"\xff\xfe\n"

        out = self.run_tool(data)

        self.assertEqual(self.cells(out, "all")[1], "1")
        self.assertIn("Damaged lines skipped: 7", out)

    def test_empty_log(self):
        out = self.run_tool("")
        self.assertIn("No plays found.", out)

    def test_missing_file(self):
        err = io.StringIO()
        with contextlib.redirect_stderr(err):
            self.assertEqual(session_stats.main(["no-such-file.log"]), 1)
        self.assertIn("Cannot read log", err.getvalue())


if __name__ == "__main__":
    unittest.main()
