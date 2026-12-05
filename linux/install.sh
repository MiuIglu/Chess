#!/bin/sh
# Adds Chess to the application menu (with its icon), for the current user only.
# The game stays in this folder: if you move the folder, run install.sh again.
#   sh install.sh           add to the menu
#   sh install.sh --remove  remove it from the menu again (your games and settings are kept)
cd "$(dirname "$0")" || exit 1
HERE="$(pwd)"
APPS="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
ICONS="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/256x256/apps"

if [ "$1" = "--remove" ]; then
    rm -f "$APPS/chess-offline.desktop" "$ICONS/chess-offline.png"
    echo "Chess was removed from the menu."
    exit 0
fi

chmod +x run.sh engine/stockfish/stockfish* 2>/dev/null
if [ ! -f chess.png ]; then   # started from the source code: let the game draw its icon
    PY=python3
    [ -x .venv/bin/python ] && PY=.venv/bin/python
    QT_QPA_PLATFORM=offscreen "$PY" chess_app.py --save-icon chess.png || { echo "Start run.sh once first."; exit 1; }
fi
mkdir -p "$APPS" "$ICONS"
cp chess.png "$ICONS/chess-offline.png"
cat > "$APPS/chess-offline.desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Chess
Comment=Offline chess: play a friend, the computer or your Personal Trainer
Exec=sh "$HERE/run.sh"
Path=$HERE
Icon=chess-offline
Terminal=false
Categories=Game;BoardGame;
StartupWMClass=chess-offline
EOF
chmod +x "$APPS/chess-offline.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$APPS" >/dev/null 2>&1
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q "${ICONS%/256x256/apps}" >/dev/null 2>&1
echo "Chess is now in your application menu."
