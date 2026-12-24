using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IcueAuraBridge.Setup
{
    // The bridge's settings (config.ini, read by the bridge when iCUE starts) plus the shortcut choices.
    class Options
    {
        public bool Motherboard = true, Gpu = true, Smoothing = true, GpuAllowUnlisted, StartMenu = true, Desktop = true;
        public readonly SortedDictionary<int, int> Argb = new SortedDictionary<int, int>();

        public int ArgbLeds(int header)
        {
            int n;
            return Argb.TryGetValue(header, out n) ? n : 0;
        }

        public Options Clone()
        {
            var copy = new Options { Motherboard = Motherboard, Gpu = Gpu, Smoothing = Smoothing, GpuAllowUnlisted = GpuAllowUnlisted, StartMenu = StartMenu, Desktop = Desktop };
            foreach (var kv in Argb) copy.Argb[kv.Key] = kv.Value;
            return copy;
        }

        // Same rules as the bridge: broken lines are skipped one by one.
        public static Options Load()
        {
            var o = new Options();
            // New installs and the old script install (no setup exe yet) get the entry; later the user's choice stays.
            o.StartMenu = !File.Exists(Paths.InstalledExe) || File.Exists(Paths.StartMenuLink);
            // Desktop icon: on unless the user already chose (journal "desktop") and the icon is gone (turned off or deleted).
            o.Desktop = !File.Exists(Paths.InstalledExe) || File.Exists(Paths.DesktopLink) || Paths.HubLink != null || !Journal.Read().Any(e => e[0] == "desktop");
            if (!File.Exists(Paths.ConfigFile)) return o;
            string[] lines;
            try { lines = File.ReadAllLines(Paths.ConfigFile, Encoding.UTF8); }
            catch (Exception e) { Log.Write("config.ini could not be read: " + e.Message); return o; }
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = line.Substring(eq + 1).Trim();
                int hash = val.IndexOf('#');
                if (hash >= 0) val = val.Substring(0, hash).Trim();
                bool b;
                int n;
                if (key == "motherboard" && Bool(val, out b)) o.Motherboard = b;
                else if (key == "gpu" && Bool(val, out b)) o.Gpu = b;
                else if (key == "smoothing" && Bool(val, out b)) o.Smoothing = b;
                else if (key == "gpu_allow_unlisted" && Bool(val, out b)) o.GpuAllowUnlisted = b;
                else if (key.StartsWith("argb_header_") && key.EndsWith("_leds") && key.Length > 17
                         && int.TryParse(key.Substring(12, key.Length - 17), out n) && n >= 1 && n <= 8)
                {
                    int leds;
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out leds))
                        o.Argb[n] = Math.Max(0, Math.Min(240, leds));
                }
            }
            return o;
        }

        static bool Bool(string s, out bool value)
        {
            s = s.ToLowerInvariant();
            value = s == "1" || s == "true" || s == "yes" || s == "on";
            return value || s == "0" || s == "false" || s == "no" || s == "off";
        }

        // config.ini exactly as the README shows it.
        public string ConfigText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# IcueAuraBridge settings. Easiest to change with \"IcueAuraBridge\" in the start menu;");
            sb.AppendLine("# after editing by hand, restart iCUE. Broken lines are skipped and named in bridge.log.");
            sb.AppendLine("motherboard = " + B(Motherboard));
            sb.AppendLine("gpu = " + B(Gpu));
            sb.AppendLine("# LEDs on the mainboard's ARGB headers (0 = header not shown in iCUE)");
            if (Argb.Count == 0) sb.AppendLine("argb_header_1_leds = 0");
            foreach (var kv in Argb) sb.AppendLine("argb_header_" + kv.Key + "_leds = " + kv.Value);
            sb.AppendLine("# Also try ASUS graphics cards that are not on the known list (at your own risk)");
            sb.AppendLine("gpu_allow_unlisted = " + B(GpuAllowUnlisted));
            sb.AppendLine("# Fade between iCUE's ~25 frames/s for smooth fast effects (~40 ms delay)");
            sb.AppendLine("smoothing = " + B(Smoothing));
            return sb.ToString();
        }

        static string B(bool b) { return b ? "true" : "false"; }

        // Handed to the elevated copy of the setup on its command line.
        public string ToArgs()
        {
            var argb = string.Join(",", Argb.Select(kv => kv.Key + ":" + kv.Value).ToArray());
            return "--mb " + N(Motherboard) + " --gpu " + N(Gpu) + " --smooth " + N(Smoothing) + " --unlisted " + N(GpuAllowUnlisted) +
                   " --startmenu " + N(StartMenu) + " --desktop " + N(Desktop) + (argb.Length > 0 ? " --argb " + argb : "");
        }

        static string N(bool b) { return b ? "1" : "0"; }

        public static Options FromArgs(string[] args)
        {
            var o = new Options();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant(), v = args[i + 1];
                if (a == "--mb") o.Motherboard = v == "1";
                else if (a == "--gpu") o.Gpu = v == "1";
                else if (a == "--smooth") o.Smoothing = v == "1";
                else if (a == "--unlisted") o.GpuAllowUnlisted = v == "1";
                else if (a == "--startmenu") o.StartMenu = v == "1";
                else if (a == "--desktop") o.Desktop = v == "1";
                else if (a == "--argb")
                    foreach (string pair in v.Split(','))
                    {
                        string[] p = pair.Split(':');
                        int h, n;
                        if (p.Length == 2 && int.TryParse(p[0], out h) && int.TryParse(p[1], out n) && h >= 1 && h <= 8)
                            o.Argb[h] = Math.Max(0, Math.Min(240, n));
                    }
            }
            return o;
        }
    }

    // setup.ini: only the language picked with the flags.
    static class Prefs
    {
        public static string Lang
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.PrefsFile)) return "";
                    foreach (string line in File.ReadAllLines(Paths.PrefsFile))
                        if (line.Trim().StartsWith("language", StringComparison.OrdinalIgnoreCase) && line.Contains("="))
                            return line.Substring(line.IndexOf('=') + 1).Trim();
                }
                catch { }
                return "";
            }
            set
            {
                try
                {
                    Directory.CreateDirectory(Paths.DataDir);
                    File.WriteAllText(Paths.PrefsFile, "# Language of the IcueAuraBridge setup (de or en)\r\nlanguage = " + value + "\r\n");
                }
                catch (Exception e) { Log.Write("setup.ini: " + e.Message); }
            }
        }
    }

    static class Log
    {
        static readonly object gate = new object();
        public static bool Off;   // set after the data folder was deleted on purpose

        public static void Write(string message)
        {
            if (Off) return;
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Paths.DataDir);
                    var fi = new FileInfo(Paths.SetupLog);
                    if (fi.Exists && fi.Length > 256 * 1024)
                    {
                        string[] all = File.ReadAllLines(Paths.SetupLog);
                        File.WriteAllLines(Paths.SetupLog, all.Skip(all.Length / 2).ToArray());
                    }
                    File.AppendAllText(Paths.SetupLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
                catch { }   // as a normal user the file may belong to an earlier admin run
            }
        }

        public static string Tail(string file, int count)
        {
            try
            {
                if (!File.Exists(file)) return "";
                string[] all = ReadShared(file);
                return Clean(string.Join("\n", all.Skip(Math.Max(0, all.Length - count)).ToArray()));
            }
            catch { return ""; }
        }

        // The bridge appends to its log while we read it.
        public static string[] ReadShared(string file)
        {
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs, Encoding.UTF8))
            {
                var lines = new List<string>();
                string line;
                while ((line = r.ReadLine()) != null) lines.Add(line);
                return lines.ToArray();
            }
        }

        public static string Clean(string text)
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile)) text = text.Replace(profile, "%USERPROFILE%");
            return text.Replace(Environment.UserName, "<user>");
        }
    }

    // Every change outside our own folders, with place and old value. "Remove" works from it.
    static class Journal
    {
        public static void Add(params string[] fields)
        {
            try
            {
                Directory.CreateDirectory(Paths.DataDir);
                File.AppendAllText(Paths.JournalFile,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + string.Join(" | ", fields) + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (Exception e) { Log.Write("journal write failed: " + e.Message); }
        }

        public static List<string[]> Read()
        {
            var list = new List<string[]>();
            try
            {
                if (!File.Exists(Paths.JournalFile)) return list;
                foreach (string line in File.ReadAllLines(Paths.JournalFile, Encoding.UTF8))
                {
                    string[] f = line.Split(new[] { " | " }, StringSplitOptions.None);
                    if (f.Length >= 2) list.Add(f.Skip(1).ToArray());
                }
            }
            catch { }
            return list;
        }
    }

    static class Backups
    {
        public const int Keep = 5;

        // Copies the file into backups\ and checks the copy. Keeps the newest five.
        public static string Save(string file, string kind)
        {
            if (!File.Exists(file)) return null;
            Directory.CreateDirectory(Paths.BackupDir);
            string target = Path.Combine(Paths.BackupDir, kind + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".bak");
            File.Copy(file, target, true);
            if (!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(target)))
                throw new IOException("Backup of " + Path.GetFileName(file) + " could not be verified.");
            var old = new DirectoryInfo(Paths.BackupDir).GetFiles(kind + "-*.bak").OrderByDescending(f => f.Name).Skip(Keep).ToList();
            foreach (var f in old)
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f.FullName,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }
                catch { }
            }
            if (old.Count > 0) Log.Write("Backups: kept the newest " + Keep + " of '" + kind + "', " + old.Count + " moved to the recycle bin.");
            return target;
        }
    }
}
