#!/usr/bin/env python3
"""Builds the Linux release: ../release/Chess-linux.tar.gz (next to the Windows and web releases).
Works on Linux and on Windows. Like the Windows release it contains Stockfish (if engine/stockfish has the
Linux binary) with its license and source link.

    python3 build_release.py          build the release
    python3 build_release.py --test   run the tests first
"""
import os
import shutil
import subprocess
import sys
import tarfile
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "release")     # one folder for all releases (Windows, Linux, web)
NAME = "Chess-linux"
STAGE = tempfile.mkdtemp(prefix="chess-linux-")
DIR = os.path.join(STAGE, NAME)        # files are put together here, then packed
SCRIPTS = ("run.sh", "install.sh")
STOCKFISH_SOURCE = ("Stockfish is free software under the GNU GPL v3 (see Copying.txt).\n"
                    "Source code: https://github.com/official-stockfish/Stockfish/tree/sf_19\n")


def lf(src: str, dst: str) -> None:
    """Copies a text file with Linux line endings."""
    with open(src, "rb") as f:
        data = f.read().replace(b"\r\n", b"\n")
    with open(dst, "wb") as f:
        f.write(data)


def main() -> int:
    if "--test" in sys.argv:
        r = subprocess.call([sys.executable, "-m", "unittest", "discover", "tests"], cwd=HERE)
        if r != 0:
            print("Tests failed - no release built.")
            shutil.rmtree(STAGE, ignore_errors=True)
            return r
    shutil.rmtree(DIR, ignore_errors=True)
    os.makedirs(DIR)
    # program
    shutil.copytree(os.path.join(HERE, "chess"), os.path.join(DIR, "chess"),
                    ignore=shutil.ignore_patterns("__pycache__", "*.pyc"))
    for f in ("chess_app.py", "README.md") + SCRIPTS:
        lf(os.path.join(HERE, f), os.path.join(DIR, f))
    lf(os.path.join(ROOT, "LICENSE"), os.path.join(DIR, "LICENSE"))
    os.makedirs(os.path.join(DIR, "lang"))
    for f in os.listdir(os.path.join(ROOT, "lang")):
        lf(os.path.join(ROOT, "lang", f), os.path.join(DIR, "lang", f))
    # icon, drawn by the game itself
    env = dict(os.environ, QT_QPA_PLATFORM="offscreen")
    if subprocess.call([sys.executable, "chess_app.py", "--save-icon", os.path.join(DIR, "chess.png")],
                       cwd=HERE, env=env) != 0:
        print("Could not create the icon.")
        return 1
    # Stockfish for Linux (optional)
    sf = os.path.join(HERE, "engine", "stockfish")
    binary = [f for f in os.listdir(sf) if f.startswith("stockfish") and "." not in f] if os.path.isdir(sf) else []
    if binary:
        dst = os.path.join(DIR, "engine", "stockfish")
        os.makedirs(dst)
        shutil.copy2(os.path.join(sf, binary[0]), os.path.join(dst, binary[0]))
        for f in ("Copying.txt", "AUTHORS", "README.md"):
            if os.path.isfile(os.path.join(sf, f)):
                shutil.copy2(os.path.join(sf, f), os.path.join(dst, f))
        with open(os.path.join(dst, "STOCKFISH-SOURCE.txt"), "w", encoding="utf-8", newline="\n") as f:
            f.write(STOCKFISH_SOURCE)
    else:
        print("Note: no Linux Stockfish in engine/stockfish - the release uses the built-in engine "
              "or 'sudo apt install stockfish'.")
    # archive: scripts and Stockfish executable (also when built on Windows)
    archive = os.path.join(OUT, NAME + ".tar.gz")

    def mode(ti: tarfile.TarInfo) -> tarfile.TarInfo:
        base = os.path.basename(ti.name)
        ti.mode = 0o755 if ti.isdir() or base in SCRIPTS + ("chess_app.py",) or base in binary else 0o644
        ti.uid = ti.gid = 0
        ti.uname = ti.gname = ""
        return ti

    os.makedirs(OUT, exist_ok=True)
    with tarfile.open(archive, "w:gz") as tar:
        tar.add(DIR, arcname=NAME, filter=mode)
    shutil.rmtree(STAGE, ignore_errors=True)
    print(f"Done: {archive}  ({os.path.getsize(archive) // (1024 * 1024)} MB)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
