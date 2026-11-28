using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Chess
{
    // Your personal statistics, saved in %APPDATA%\Chess\stats.txt.
    // Games against a friend are not counted (they could easily be faked).
    public class PlayerStats
    {
        public int Brilliant;
        public int MiddleWins, EndWins;
        public int TrainerWins, TrainerLosses;   // full games against the Personal Trainer
        public int WhiteGames, BlackGames;       // finished games vs computer / trainer, by your color

        public string FavoriteColor
        {
            get
            {
                if (WhiteGames == 0 && BlackGames == 0) return "–";
                if (WhiteGames == BlackGames) return "Both equal";
                return WhiteGames > BlackGames ? "White" : "Black";
            }
        }
        public readonly SortedDictionary<int, int> CpuWins = new SortedDictionary<int, int>();
        public readonly SortedDictionary<int, int> CpuLosses = new SortedDictionary<int, int>();

        static PlayerStats current;
        public static PlayerStats Current { get { if (current == null) current = Load(); return current; } }

        public static string FilePath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chess");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "stats.txt");
            }
        }

        public int TotalCpuWins { get { int s = 0; foreach (int v in CpuWins.Values) s += v; return s; } }
        public int TotalCpuLosses { get { int s = 0; foreach (int v in CpuLosses.Values) s += v; return s; } }
        public int WinsAt(int elo) { int v; return CpuWins.TryGetValue(elo, out v) ? v : 0; }
        public int LossesAt(int elo) { int v; return CpuLosses.TryGetValue(elo, out v) ? v : 0; }

        // outcome from your point of view: +1 win, -1 loss (draws are not counted)
        public void AddComputerGame(int elo, int outcome)
        {
            SortedDictionary<int, int> d = outcome > 0 ? CpuWins : outcome < 0 ? CpuLosses : null;
            if (d == null) return;
            d[elo] = (d.ContainsKey(elo) ? d[elo] : 0) + 1;
        }

        public static PlayerStats Parse(string[] lines)
        {
            PlayerStats s = new PlayerStats();
            foreach (string raw in lines)
            {
                string[] kv = raw.Split(new[] { ':' }, 2);
                if (kv.Length != 2) continue;
                string k = kv[0].Trim();
                int n;
                if (!int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0) continue;
                int lvl;
                if (k == "Brilliant") s.Brilliant = n;
                else if (k == "MiddlegameWins") s.MiddleWins = n;
                else if (k == "EndgameWins") s.EndWins = n;
                else if (k == "TrainerWins") s.TrainerWins = n;
                else if (k == "TrainerLosses") s.TrainerLosses = n;
                else if (k == "WhiteGames") s.WhiteGames = n;
                else if (k == "BlackGames") s.BlackGames = n;
                else if (k.StartsWith("CpuWins ") && int.TryParse(k.Substring(8), out lvl)) s.CpuWins[lvl] = n;
                else if (k.StartsWith("CpuLosses ") && int.TryParse(k.Substring(10), out lvl)) s.CpuLosses[lvl] = n;
            }
            return s;
        }

        public string Serialize()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Brilliant: " + Brilliant);
            sb.AppendLine("MiddlegameWins: " + MiddleWins);
            sb.AppendLine("EndgameWins: " + EndWins);
            sb.AppendLine("TrainerWins: " + TrainerWins);
            sb.AppendLine("TrainerLosses: " + TrainerLosses);
            sb.AppendLine("WhiteGames: " + WhiteGames);
            sb.AppendLine("BlackGames: " + BlackGames);
            foreach (KeyValuePair<int, int> p in CpuWins) sb.AppendLine("CpuWins " + p.Key + ": " + p.Value);
            foreach (KeyValuePair<int, int> p in CpuLosses) sb.AppendLine("CpuLosses " + p.Key + ": " + p.Value);
            return sb.ToString();
        }

        static PlayerStats Load()
        {
            try
            {
                if (File.Exists(FilePath)) return Parse(File.ReadAllLines(FilePath, Encoding.UTF8));
            }
            catch { }
            return new PlayerStats();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, Serialize(), Encoding.UTF8); }
            catch { }
        }
    }
}
