using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IcueAuraBridge
{
    // Optional %ProgramData%\IcueAuraBridge\config.ini, "key = value" lines:
    //   motherboard = true          expose the mainboard's fixed LEDs
    //   gpu = true                  expose the graphics card
    //   argb_header_1_leds = 0      LEDs on ARGB header 1 (0 = header not shown in iCUE)
    //   gpu_allow_unlisted = false  also probe ASUS cards that are not in GpuList (at your own risk)
    //   smoothing = true            fade between iCUE frames (~100 written frames/s, ~40 ms latency)
    internal sealed class Config
    {
        public bool Motherboard = true;
        public bool Gpu = true;
        public bool GpuAllowUnlisted;
        public bool Smoothing = true;
        readonly Dictionary<int, int> argbLeds = new Dictionary<int, int>();

        public int ArgbHeaderLeds(int header)
        {
            int n;
            return argbLeds.TryGetValue(header, out n) ? Math.Max(0, Math.Min(n, 240)) : 0;
        }

        public static Config Load(string path)
        {
            var c = new Config();
            try
            {
                if (!File.Exists(path))
                    return c;
                foreach (string raw in File.ReadAllLines(path))
                {
                    // One bad line must not throw away the settings after it.
                    try
                    {
                        c.ParseLine(raw);
                    }
                    catch (Exception e)
                    {
                        Log.Write("config.ini: ignoring line '" + raw.Trim() + "': " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write("Could not read config: " + e.Message);
            }
            return c;
        }

        void ParseLine(string raw)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[')
                return;
            int eq = line.IndexOf('=');
            if (eq < 0)
                return;
            string key = line.Substring(0, eq).Trim().ToLowerInvariant();
            string val = line.Substring(eq + 1).Trim();
            int hash = val.IndexOf('#');   // allow "key = value   # comment"
            if (hash >= 0)
                val = val.Substring(0, hash).Trim();
            if (key == "motherboard")
                Motherboard = ParseBool(val);
            else if (key == "gpu")
                Gpu = ParseBool(val);
            else if (key == "gpu_allow_unlisted")
                GpuAllowUnlisted = ParseBool(val);
            else if (key == "smoothing")
                Smoothing = ParseBool(val);
            else if (key.StartsWith("argb_header_") && key.EndsWith("_leds"))
                argbLeds[int.Parse(key.Substring(12, key.Length - 17))] = int.Parse(val);
            else
                throw new FormatException("unknown setting");
        }

        static bool ParseBool(string s)
        {
            s = s.ToLowerInvariant();
            if (s == "1" || s == "true" || s == "yes" || s == "on")
                return true;
            if (s == "0" || s == "false" || s == "no" || s == "off")
                return false;
            throw new FormatException("expected true or false");
        }
    }

    internal static class Log
    {
        static readonly object sync = new object();
        static readonly string LogFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "IcueAuraBridge", "bridge.log");

        public static void Write(string message)
        {
            lock (sync)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
                    var fi = new FileInfo(LogFile);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                        File.Copy(LogFile, LogFile + ".old", true);
                    if (fi.Exists && fi.Length > 1024 * 1024)
                        File.Delete(LogFile);
                    File.AppendAllText(LogFile,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + message + "\r\n", Encoding.UTF8);
                }
                catch
                {
                    // Logging must never break iCUE.
                }
            }
        }
    }
}
