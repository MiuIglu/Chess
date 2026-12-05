#!/bin/sh
# Starts Chess. On the first start PySide6 (and the optional numpy) are installed if they are missing:
# into a private folder (.venv) next to the game, so the system Python is not changed.
cd "$(dirname "$0")" || exit 1

PY=python3
if [ -x .venv/bin/python ]; then
    PY=.venv/bin/python
elif ! python3 -c "import PySide6" 2>/dev/null; then
    echo "First start: installing PySide6 (about 200 MB, only once) ..."
    if python3 -m venv .venv 2>/dev/null && .venv/bin/python -m pip install --quiet PySide6; then
        PY=.venv/bin/python
        .venv/bin/python -m pip install --quiet numpy >/dev/null 2>&1 || true
    else
        rm -rf .venv
        echo "Could not install PySide6. Please install it first, e.g.:"
        echo "  Ubuntu / Debian:  sudo apt install python3-venv     (then start again)"
        echo "  or:               sudo apt install python3-pyside6.qtwidgets python3-pyside6.qtmultimedia"
        echo "  Fedora:           sudo dnf install python3-pyside6"
        exit 1
    fi
fi
exec "$PY" chess_app.py "$@"
