// Backend shared by all COM objects: hardware detection and the color sender.
//
// iCUE calls Apply() from its lighting loop, so Apply() only stores the frame and wakes
// a background thread. That thread owns all hardware I/O, sends only frames that
// changed, refreshes every few seconds, and re-initialises direct mode after errors
// or a sleep/resume gap. iCUE never blocks on USB or I2C.
//
// iCUE sends at most ~25 frames/s. With fast effects (a rainbow wave across the
// mainboard) each frame jumps a visible step in colour, so with smoothing on the
// sender fades from the colour on screen to each new iCUE frame over about one
// iCUE frame interval and writes in-between frames at ~100/s. Cost: ~40 ms latency.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace IcueAuraBridge
{
    internal sealed class BridgeDevice
    {
        public HardwareDevice Hardware;
        public uint AuraType { get { return Hardware.AuraType; } }
        public string Name { get { return Hardware.Name; } }
        public string[] LedNames { get { return Hardware.LedNames; } }
        public uint[] Colors;        // 0x00BBGGRR, written by iCUE through IAuraRgbLight

        // Sender state
        public uint[] PendingFrame;
        public readonly Fade Fade = new Fade();
        public double GapEma = 40;   // smoothed pause between iCUE frames, used as fade time
        public uint[] LastSent;
        public bool DirectModeSet;
        public DateTime RetryAfter;  // error back-off
        public DateTime LastWrite;
        public int Writes;

        // Statistics for the periodic log line (reset after each report)
        public int StatApplies;      // frames iCUE handed over
        public int StatWrites;       // frames written to the hardware
        public double StatWriteMs;
        public double StatMaxMs;
        public int StatDropped;      // frames replaced by a newer one before they were written
        public long LastApplyTicks;  // Stopwatch ticks of the previous Apply()
        public double StatMaxGapMs;  // longest pause between two Apply() calls
        public double StatGapSum, StatGapSqSum;
        public int StatGaps;
    }

    internal static class Bridge
    {
        static readonly object sync = new object();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static List<BridgeDevice> devices;
        static Thread sender;

        public static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "IcueAuraBridge");

        public static readonly Config Config = Config.Load(Path.Combine(DataDir, "config.ini"));

        const int RefreshMs = 5000;
        const int RetryMs = 5000;
        const int StatsFirstSeconds = 15;   // first report soon after start, then every minute
        const int StatsEverySeconds = 60;
        const double MaxFadeMs = 100;       // slow effects fade over at most this long
        const int FadeStepMs = 10;          // ~100 written frames/s while fading

        [DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")]
        static extern uint timeEndPeriod(uint ms);

        public static List<BridgeDevice> GetDevices()
        {
            lock (sync)
            {
                if (devices == null)
                {
                    devices = Detect();
                    sender = new Thread(SenderLoop);
                    sender.IsBackground = true;
                    sender.Name = "IcueAuraBridge sender";
                    sender.Start();
                }
                return devices;
            }
        }

        public static void Submit(BridgeDevice d)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            lock (sync)
            {
                if (d.PendingFrame != null)
                    d.StatDropped++;
                d.PendingFrame = (uint[])d.Colors.Clone();
                d.StatApplies++;
                if (d.LastApplyTicks != 0)
                {
                    double gap = (now - d.LastApplyTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    if (gap < 2000)   // ignore pauses where iCUE simply had nothing to send
                    {
                        d.StatGaps++;
                        d.StatGapSum += gap;
                        d.StatGapSqSum += gap * gap;
                        if (gap > d.StatMaxGapMs)
                            d.StatMaxGapMs = gap;
                        d.GapEma = d.GapEma * 0.8 + Math.Min(gap, MaxFadeMs) * 0.2;
                    }
                }
                d.LastApplyTicks = now;
            }
            wake.Set();
        }

        public static void RequestDirectMode()
        {
            lock (sync)
            {
                if (devices != null)
                    foreach (var d in devices)
                        d.DirectModeSet = false;
            }
            wake.Set();
        }

        static List<BridgeDevice> Detect()
        {
            var hw = new List<HardwareDevice>();
            if (Config.Motherboard)
                Try("mainboard", delegate { hw.AddRange(AuraUsbController.Detect(Config)); });
            if (Config.Gpu)
                Try("GPU", delegate { hw.AddRange(EneGpu.Detect(Config)); });

            var list = new List<BridgeDevice>();
            foreach (var h in hw)
            {
                var d = new BridgeDevice();
                d.Hardware = h;
                d.Colors = new uint[h.LedNames.Length];
                list.Add(d);
                Log.Write("Device: " + (h.AuraType == AuraDeviceType.Gpu ? "GPU" : "Mainboard") + " '" + h.Name + "', " + h.LedNames.Length + " LEDs");
            }
            return list;
        }

        static void Try(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.Write("Detecting " + what + " failed: " + e);
            }
        }

        static void SenderLoop()
        {
            DateTime lastLoop = DateTime.UtcNow;
            DateTime statsStart = lastLoop;
            int statsInterval = StatsFirstSeconds;
            bool smoothing = Config.Smoothing;
            Log.Write("Smoothing " + (smoothing ? "on" : "off"));
            bool fading = false;
            bool fineTimer = false;   // 1 ms Windows timer, only while a fade runs
            while (true)
            {
                wake.WaitOne(fading ? FadeStepMs : 1000);
                fading = false;

                // A long gap means the system slept; controllers may have reset to their own effects.
                DateTime now = DateTime.UtcNow;
                if ((now - lastLoop).TotalSeconds > 20)
                {
                    Log.Write("Resume detected, re-initialising direct mode");
                    RequestDirectMode();
                }
                lastLoop = now;

                List<BridgeDevice> list;
                lock (sync)
                    list = new List<BridgeDevice>(devices);

                foreach (var d in list)
                {
                    if (now < d.RetryAfter)
                        continue;
                    uint[] incoming;
                    double fadeMs;
                    lock (sync)
                    {
                        incoming = d.PendingFrame;
                        d.PendingFrame = null;
                        fadeMs = d.GapEma;
                    }
                    long ticks = System.Diagnostics.Stopwatch.GetTimestamp();
                    if (incoming != null)
                        d.Fade.Start(incoming, ticks, smoothing ? fadeMs : 0);
                    if (d.Fade.Target == null)
                        continue;   // iCUE has not sent anything for this device yet
                    bool moving;
                    uint[] frame = d.Fade.Frame(ticks, out moving);
                    if (incoming != null)
                        Trace.Add(d, "in", incoming, ticks);
                    if (moving)
                        fading = true;

                    try
                    {
                        bool init = !d.DirectModeSet;
                        if (init)
                        {
                            d.Hardware.EnterDirectMode();
                            d.DirectModeSet = true;
                        }
                        bool changed = d.LastSent == null || !Same(frame, d.LastSent);
                        bool refresh = (now - d.LastWrite).TotalMilliseconds > RefreshMs;
                        if (init || changed || refresh)
                        {
                            var sw = System.Diagnostics.Stopwatch.StartNew();
                            d.Hardware.Write(frame);
                            double ms = sw.Elapsed.TotalMilliseconds;
                            if (d.Writes++ < 3)
                                Log.Write("'" + d.Name + "': frame written in " + ms.ToString("0.0", Inv) + " ms" +
                                          (init ? " (after entering direct mode)" : ""));
                            d.StatWrites++;
                            d.StatWriteMs += ms;
                            if (ms > d.StatMaxMs)
                                d.StatMaxMs = ms;
                            Trace.Add(d, "out", frame, ticks);
                            d.LastSent = frame;
                            d.LastWrite = now;
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Write("'" + d.Name + "': " + e.Message + " - retrying in " + RetryMs / 1000 + " s");
                        d.DirectModeSet = false;
                        d.RetryAfter = now.AddMilliseconds(RetryMs);
                        try { d.Hardware.Close(); } catch { }
                    }
                }

                // Default Windows timer ticks are 15.6 ms; ask for 1 ms only while fading so the steps are even.
                // With static colours iCUE's process goes back to the coarse timer and wakes less often.
                if (fading != fineTimer)
                {
                    try { if (fading) timeBeginPeriod(1); else timeEndPeriod(1); } catch { }
                    fineTimer = fading;
                }

                Trace.Poll();
                double elapsed = (DateTime.UtcNow - statsStart).TotalSeconds;
                if (elapsed >= statsInterval)
                {
                    ReportStats(list, elapsed);
                    statsStart = DateTime.UtcNow;
                    statsInterval = StatsEverySeconds;
                }
            }
        }

        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        // One line per device: how often iCUE sends frames and how fast they reach the hardware.
        static void ReportStats(List<BridgeDevice> list, double seconds)
        {
            foreach (var d in list)
            {
                int applies, writes, dropped, gaps;
                double total, max, maxGap, gapSum, gapSq;
                lock (sync)
                {
                    applies = d.StatApplies; writes = d.StatWrites; total = d.StatWriteMs; max = d.StatMaxMs;
                    dropped = d.StatDropped; gaps = d.StatGaps; maxGap = d.StatMaxGapMs; gapSum = d.StatGapSum; gapSq = d.StatGapSqSum;
                    d.StatApplies = 0; d.StatWrites = 0; d.StatWriteMs = 0; d.StatMaxMs = 0;
                    d.StatDropped = 0; d.StatGaps = 0; d.StatMaxGapMs = 0; d.StatGapSum = 0; d.StatGapSqSum = 0;
                }
                if (applies == 0 && writes == 0)
                    continue;
                double mean = gaps > 0 ? gapSum / gaps : 0;
                double sd = gaps > 1 ? Math.Sqrt(Math.Max(0, gapSq / gaps - mean * mean)) : 0;
                Log.Write(string.Format(Inv,
                    "'{0}': iCUE {1:0.0} frames/s (gap avg {5:0} ms, sd {6:0} ms, max {7:0} ms), written {2:0.0}/s, dropped {8}, write avg {3:0.0} ms, max {4:0.0} ms",
                    d.Name, applies / seconds, writes / seconds, writes > 0 ? total / writes : 0, max, mean, sd, maxGap, dropped));
            }
        }

        static bool Same(uint[] a, uint[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }
    }

    // Linear fade per LED and channel from the colour shown when a new iCUE frame
    // arrived to that frame. Colours are 0x00BBGGRR.
    internal sealed class Fade
    {
        public uint[] Target;
        double[] from;   // R, G, B per LED at the start of the fade
        double[] to;     // the same for Target, worked out once per frame instead of on every fade step
        long start;
        double ms;

        public void Start(uint[] target, long now, double durationMs)
        {
            from = Target != null && Target.Length == target.Length ? Mix(now) : Channels(target);
            Target = target;
            to = Channels(target);
            start = now;
            ms = durationMs;
        }

        public uint[] Frame(long now, out bool moving)
        {
            moving = Progress(now) < 1;
            if (!moving)
                return Target;
            double[] c = Mix(now);
            var f = new uint[Target.Length];
            for (int i = 0; i < f.Length; i++)
                f[i] = Byte(c[i * 3]) | Byte(c[i * 3 + 1]) << 8 | Byte(c[i * 3 + 2]) << 16;
            return f;
        }

        double Progress(long now)
        {
            if (ms <= 0)
                return 1;
            double t = (now - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / ms;
            return t >= 1 ? 1 : t < 0 ? 0 : t;
        }

        double[] Mix(long now)
        {
            double t = Progress(now);
            var c = new double[to.Length];
            for (int i = 0; i < c.Length; i++)
                c[i] = from[i] + (to[i] - from[i]) * t;
            return c;
        }

        static double[] Channels(uint[] colors)
        {
            var c = new double[colors.Length * 3];
            for (int i = 0; i < colors.Length; i++)
                for (int k = 0; k < 3; k++)
                    c[i * 3 + k] = (colors[i] >> (8 * k)) & 0xFF;
            return c;
        }

        static uint Byte(double v)
        {
            return (uint)Math.Max(0, Math.Min(255, (int)Math.Round(v)));
        }
    }

    // Diagnostics: create %ProgramData%\IcueAuraBridge\trace.txt (content: seconds, default 60)
    // and the sender records every frame from iCUE ("in") and every frame written ("out")
    // to trace.csv. No admin rights or iCUE restart needed. Only the sender thread uses this.
    internal static class Trace
    {
        static readonly string Trigger = Path.Combine(Bridge.DataDir, "trace.txt");
        static readonly string Output = Path.Combine(Bridge.DataDir, "trace.csv");
        static System.Text.StringBuilder sb;
        static long startTicks;
        static DateTime until, nextCheck;

        public static void Poll()
        {
            DateTime now = DateTime.UtcNow;
            if (sb != null)
            {
                if (now < until)
                    return;
                try { File.WriteAllText(Output, sb.ToString()); } catch (Exception e) { Log.Write("Trace: " + e.Message); }
                sb = null;
                Log.Write("Trace written to " + Output);
                return;
            }
            if (now < nextCheck)
                return;
            nextCheck = now.AddSeconds(1);
            try
            {
                if (!File.Exists(Trigger))
                    return;
                int seconds;
                if (!int.TryParse(File.ReadAllText(Trigger).Trim(), out seconds))
                    seconds = 60;
                seconds = Math.Max(5, Math.Min(seconds, 600));
                File.Delete(Trigger);
                startTicks = System.Diagnostics.Stopwatch.GetTimestamp();
                sb = new System.Text.StringBuilder();
                sb.Append("# start ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("\r\n");
                sb.Append("ms,device,kind,colors (RRGGBB per LED)\r\n");
                until = now.AddSeconds(seconds);
                Log.Write("Trace started for " + seconds + " s");
            }
            catch (Exception e)
            {
                Log.Write("Trace: " + e.Message);
            }
        }

        public static void Add(BridgeDevice d, string kind, uint[] colors, long ticks)
        {
            if (sb == null)
                return;
            double ms = (ticks - startTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            sb.Append(ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(d.AuraType == AuraDeviceType.Gpu ? "gpu" : "mb").Append(',').Append(kind).Append(',');
            foreach (uint c in colors)
                sb.Append((c & 0xFF).ToString("X2")).Append(((c >> 8) & 0xFF).ToString("X2")).Append(((c >> 16) & 0xFF).ToString("X2")).Append(' ');
            sb.Append("\r\n");
        }
    }
}
