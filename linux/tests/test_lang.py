"""Translation and storage tests. Player data goes to a temporary folder."""
import os
import sys
import tempfile
import unittest

_tmp = tempfile.mkdtemp(prefix="chess-test-")
os.environ["CHESS_DATA_DIR"] = _tmp
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from chess import lang, storage


class LangTests(unittest.TestCase):
    def tearDown(self):
        lang.use("en")

    def test_all_languages_load(self):
        for c in lang.CODES[1:]:
            lang.use(c)
            self.assertGreater(len(lang._exact), 100, c)

    def test_known_text(self):
        lang.use("de")
        self.assertEqual(lang.t("New Game"), "Neues Spiel")
        lang.use("en")
        self.assertEqual(lang.t("New Game"), "New Game")

    def test_unknown_stays_english(self):
        lang.use("fr")
        self.assertEqual(lang.t("zz not a real text zz"), "zz not a real text zz")

    def test_numbers_in_every_column_match(self):
        # same check as the Windows tests: each translation keeps the number count
        for line in lang.table_lines():
            if not line or line[0] == "#":
                continue
            cols = line.split("¦")
            n = len(lang._normalize(cols[0])[1])
            for c in cols[1:]:
                if c:
                    self.assertEqual(len(lang._normalize(c)[1]), n, line[:60])

    def test_choice_is_saved_in_data_dir(self):
        lang.set_language("it")
        self.assertEqual(storage.read_text("language.txt"), "it")
        self.assertIn("chess-test-", storage.data_dir())  # a temp folder, never real player data


if __name__ == "__main__":
    unittest.main()
