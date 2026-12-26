#!/usr/bin/env python3
"""Runs START-BOOTH.cmd against a stub IGL.exe with a temporary user folder. Windows only.

Usage: python tools/test_start_booth.py
"""

import os
import shutil
import subprocess
import tempfile
from pathlib import Path

# Exits with the next code listed in codes.txt, repeating the last one.
STUB = """class Stub {
    static int Main() {
        string dir = System.AppDomain.CurrentDomain.BaseDirectory;
        string[] codes = System.IO.File.ReadAllText(dir + "codes.txt").Split(' ');
        System.IO.File.AppendAllText(dir + "runs.txt", "x");
        int run = System.IO.File.ReadAllText(dir + "runs.txt").Length;
        return int.Parse(codes[System.Math.Min(run, codes.Length) - 1]);
    }
}
"""
CRASH = "-1073741819"  # 0xC0000005


def run(stub, codes, old_log=""):
    with tempfile.TemporaryDirectory(prefix="igl booth (test) ") as temp:
        folder = Path(temp)
        shutil.copy(Path(__file__).with_name("START-BOOTH.cmd"), folder)
        shutil.copy(stub, folder / "IGL.exe")
        (folder / "codes.txt").write_text(codes)
        if old_log:
            (folder / "Godot/app_userdata/IGL").mkdir(parents=True)
            (folder / "Godot/app_userdata/IGL/booth.log").write_text(old_log)
        done = subprocess.run(["cmd", "/c", str(folder / "START-BOOTH.cmd")], stdin=subprocess.DEVNULL,
                              capture_output=True, text=True, timeout=120,
                              env={**os.environ, "APPDATA": temp})
        log = (folder / "Godot/app_userdata/IGL/booth.log").read_text().splitlines()
        return done, len((folder / "runs.txt").read_text()), [line.split()[-1] for line in log]


def main():
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    with tempfile.TemporaryDirectory() as temp:
        source = Path(temp) / "stub.cs"
        source.write_text(STUB)
        stub = Path(temp) / "stub.exe"
        subprocess.run([str(csc), "/nologo", f"/out:{stub}", str(source)], check=True)

        done, runs, codes = run(stub, "0")
        assert (done.returncode, runs, codes) == (0, 1, ["0"]), (done, runs, codes)
        print("PASS exit 0 stops")

        done, runs, codes = run(stub, f"{CRASH} 0")
        assert (done.returncode, runs, codes) == (0, 2, [CRASH, "0"]), (done, runs, codes)
        assert "CALL STAFF" not in done.stdout
        print("PASS one crash is started again")

        done, runs, codes = run(stub, CRASH)
        assert (done.returncode, runs, codes) == (1, 5, [CRASH] * 5), (done, runs, codes)
        assert "CALL STAFF" in done.stdout
        print("PASS five crashes stop and call staff")

        done, runs, codes = run(stub, "0", old_log="old exit 1\n" * 2000)
        assert codes == ["0"], codes
        print("PASS a full log starts again")


if __name__ == "__main__":
    main()
