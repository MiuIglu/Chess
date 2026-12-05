#!/usr/bin/env python3
"""Chess Offline - Python version for Linux (also runs on Windows and macOS).

Start:  python3 chess_app.py
Needs:  pip install PySide6   (numpy optional: textured boards and the 3D pieces)
"""
import sys

from PySide6.QtGui import QIcon, QPixmap
from PySide6.QtWidgets import QApplication

from chess import dialogs, gfx, lang, theme, welcome
from chess.widgets import install_translation
from chess.window import MainWindow


def main() -> int:
    app = QApplication(sys.argv)
    if len(sys.argv) >= 3 and sys.argv[1] == "--save-icon":   # used by install.sh and build_release.py
        return 0 if gfx.icon_image(256).save(sys.argv[2], "PNG") else 1
    app.setApplicationName("Chess")
    app.setDesktopFileName("chess-offline")   # matches chess-offline.desktop from install.sh (taskbar icon)
    app.setWindowIcon(QIcon(QPixmap.fromImage(gfx.icon_image(256))))   # the chess icon on every window
    theme.load()
    lang.load()
    install_translation()
    if not lang.is_chosen():
        dialogs.choose_language(None, True)   # very first start: pick the language
    if not welcome.already_shown():
        welcome.show(None)                     # then "Welcome to Chess Offline" and the tour
    w = MainWindow()
    w.showMaximized()
    return app.exec()


if __name__ == "__main__":
    sys.exit(main())
