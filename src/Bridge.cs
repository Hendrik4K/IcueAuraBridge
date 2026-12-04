// Backend shared by all COM objects: hardware detection and the color sender.
//
// iCUE calls Apply() from its lighting loop, so Apply() only stores the frame and wakes
// a background thread. That thread owns all hardware I/O, sends only frames that
// changed, refreshes every few seconds, and re-initialises direct mode after errors
// or a sleep/resume gap. iCUE never blocks on USB or I2C.

using System;
using System.Collections.Generic;
using System.IO;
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
            lock (sync)
            {
                d.PendingFrame = (uint[])d.Colors.Clone();
                d.StatApplies++;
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
            while (true)
            {
                wake.WaitOne(1000);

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
                    uint[] frame;
                    lock (sync)
                    {
                        frame = d.PendingFrame;
                        d.PendingFrame = null;
                    }
                    if (frame == null && d.LastSent == null)
                        continue;   // iCUE has not sent anything for this device yet
                    if (frame == null)
                        frame = d.LastSent;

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
                int applies, writes;
                double total, max;
                lock (sync)
                {
                    applies = d.StatApplies; writes = d.StatWrites; total = d.StatWriteMs; max = d.StatMaxMs;
                    d.StatApplies = 0; d.StatWrites = 0; d.StatWriteMs = 0; d.StatMaxMs = 0;
                }
                if (applies == 0 && writes == 0)
                    continue;
                Log.Write(string.Format(Inv,
                    "'{0}': iCUE {1:0.0} frames/s, written {2:0.0}/s (unchanged frames skipped), write avg {3:0.0} ms, max {4:0.0} ms",
                    d.Name, applies / seconds, writes / seconds, writes > 0 ? total / writes : 0, max));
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
}
