using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Chess
{
    public class SavedGame
    {
        public string FilePath;
        public string Name = "";
        public string Opponent = "";
        public DateTime Date = DateTime.Now;
        public string Result = "";
        public bool BlackAtBottom;
        public string StartFen; // null = normal starting position
        public List<Move> Moves = new List<Move>();
        public List<int> Brilliant = new List<int>(); // move numbers (1-based) marked !!
    }

    // Games are stored as small text files in %APPDATA%\Chess\Games
    public static class Storage
    {
        const string Header = "Chess game v1";

        public static string Folder
        {
            get
            {
                string d = Path.Combine(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess"), "Games");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        static string OneLine(string s) { return (s ?? "").Replace("\r", " ").Replace("\n", " "); }

        public static void Save(SavedGame g)
        {
            if (g.FilePath == null)
            {
                string baseName = "Game_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string path = Path.Combine(Folder, baseName + ".txt");
                int n = 2;
                while (File.Exists(path)) path = Path.Combine(Folder, baseName + "_" + (n++) + ".txt");
                g.FilePath = path;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Header);
            sb.AppendLine("Name: " + OneLine(g.Name));
            sb.AppendLine("Opponent: " + OneLine(g.Opponent));
            sb.AppendLine("Date: " + g.Date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Result: " + OneLine(g.Result));
            sb.AppendLine("View: " + (g.BlackAtBottom ? "black" : "white"));
            if (!string.IsNullOrEmpty(g.StartFen)) sb.AppendLine("Start: " + g.StartFen);
            StringBuilder mv = new StringBuilder();
            foreach (Move m in g.Moves)
            {
                if (mv.Length > 0) mv.Append(' ');
                mv.Append(m.From).Append('-').Append(m.To);
                if (m.Promo != 0) mv.Append('=').Append(m.Promo);
            }
            sb.AppendLine("Moves: " + mv);
            List<string> br = new List<string>();
            foreach (int b in g.Brilliant) br.Add(b.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("Brilliant: " + string.Join(" ", br.ToArray()));
            File.WriteAllText(g.FilePath, sb.ToString(), Encoding.UTF8);
        }

        static string After(string line, string key) { return line.Substring(key.Length).Trim(); }

        public static SavedGame Load(string path)
        {
            SavedGame g = new SavedGame();
            g.FilePath = path;
            bool header = false;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line == Header) { header = true; continue; }
                if (line.StartsWith("Name:")) g.Name = After(line, "Name:");
                else if (line.StartsWith("Opponent:")) g.Opponent = After(line, "Opponent:");
                else if (line.StartsWith("Result:")) g.Result = After(line, "Result:");
                else if (line.StartsWith("View:")) g.BlackAtBottom = After(line, "View:") == "black";
                else if (line.StartsWith("Start:")) g.StartFen = After(line, "Start:");
                else if (line.StartsWith("Date:"))
                {
                    DateTime d;
                    if (DateTime.TryParseExact(After(line, "Date:"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                                               DateTimeStyles.None, out d)) g.Date = d;
                }
                else if (line.StartsWith("Brilliant:"))
                {
                    foreach (string tok in After(line, "Brilliant:").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int n;
                        if (int.TryParse(tok, out n)) g.Brilliant.Add(n);
                    }
                }
                else if (line.StartsWith("Moves:"))
                {
                    foreach (string tok in After(line, "Moves:").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] pr = tok.Split('=');
                        string[] ft = pr[0].Split('-');
                        sbyte promo = pr.Length > 1 ? sbyte.Parse(pr[1]) : (sbyte)0;
                        g.Moves.Add(new Move(int.Parse(ft[0]), int.Parse(ft[1]), promo));
                    }
                }
            }
            if (!header) throw new InvalidDataException("Not a saved chess game");
            return g;
        }

        public static List<SavedGame> All()
        {
            List<SavedGame> list = new List<SavedGame>();
            foreach (string f in Directory.GetFiles(Folder, "*.txt"))
            {
                try { list.Add(Load(f)); } catch { }
            }
            list.Sort(delegate(SavedGame a, SavedGame b) { return b.Date.CompareTo(a.Date); });
            return list;
        }

        // Replays the stored moves from the start position; stops at the first illegal move
        public static List<Position> Replay(SavedGame g)
        {
            List<Position> h = new List<Position>();
            h.Add(string.IsNullOrEmpty(g.StartFen) ? Position.Start() : Position.FromFen(g.StartFen));
            foreach (Move m in g.Moves)
            {
                Position cur = h[h.Count - 1];
                bool legal = false;
                foreach (Move l in Rules.LegalMoves(cur))
                    if (l.From == m.From && l.To == m.To && (l.Promo == m.Promo || (m.Promo == 0 && l.Promo == Rules.Q)))
                    { legal = true; break; }
                if (!legal) break;
                h.Add(Rules.Apply(cur, m));
            }
            foreach (int b in g.Brilliant)
                if (b >= 1 && b < h.Count) h[b].Brilliant = true;
            return h;
        }
    }
}
