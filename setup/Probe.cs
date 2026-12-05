using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace IcueAuraBridge.Setup
{
    class GpuFound
    {
        public string Name, Id;
        public bool Asus, Known;
    }

    // What the bridge wrote into bridge.log since a point in time.
    class BridgeStatus
    {
        public bool Created, Enumerated, Loaded;
        public DateTime CreatedAt;
        public int Pid;
        public readonly List<string> Devices = new List<string>();   // "Mainboard 'ROG STRIX B550-F GAMING', 5 LEDs"
        public int ArgbHeaders = -1;
        public string LastError;

        static readonly Regex Created_ = new Regex(@"AuraSdk created in process (\d+)");
        static readonly Regex Device_ = new Regex(@"Device: (Mainboard|GPU) '(.*)', (\d+) LEDs");
        static readonly Regex Argb_ = new Regex(@", (\d+) ARGB headers");

        public static BridgeStatus Read(DateTime since)
        {
            var s = new BridgeStatus();
            string[] lines;
            try { lines = File.Exists(Paths.BridgeLog) ? Log.ReadShared(Paths.BridgeLog) : new string[0]; }
            catch { return s; }
            foreach (string line in lines)
            {
                var a = Argb_.Match(line);
                if (a.Success) s.ArgbHeaders = int.Parse(a.Groups[1].Value);
                DateTime t;
                if (line.Length < 25 || !DateTime.TryParseExact(line.Substring(0, 23), "yyyy-MM-dd HH:mm:ss.fff",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out t) || t < since)
                    continue;
                var c = Created_.Match(line);
                if (c.Success)
                {
                    // A new start: forget what the previous one found.
                    s.Created = true; s.CreatedAt = t; s.Pid = int.Parse(c.Groups[1].Value);
                    s.Enumerated = false; s.Devices.Clear(); s.LastError = null;
                    continue;
                }
                if (!s.Created) continue;
                var d = Device_.Match(line);
                if (d.Success) s.Devices.Add(d.Groups[1].Value + " '" + d.Groups[2].Value + "', " + d.Groups[3].Value + " LEDs");
                else if (line.Contains("Enumerate(")) s.Enumerated = true;
                else if (line.Contains("failed") || line.Contains("Cannot open")) s.LastError = line.Substring(25);
            }
            if (s.Created)
            {
                try
                {
                    string name = Process.GetProcessById(s.Pid).ProcessName;
                    s.Loaded = name.StartsWith("iCUE", StringComparison.OrdinalIgnoreCase);
                }
                catch { s.Loaded = false; }
            }
            return s;
        }
    }

    // Looks around without changing anything and without admin rights.
    class SystemState
    {
        public bool IcueInstalled, IcueRunning, ServiceRunning, AsusPlugin;
        public string IcueDir, IcueExe, IcueVersion = "";
        public bool ComFree = true, ComOurs;
        public string ComOther;               // DLL path of whoever else registered aura.sdk.1
        public bool LightingService;          // Armoury Crate / ASUS lighting service is installed
        public bool AuraUsb;
        public string AuraPid = "", BoardName = "", BoardMaker = "";
        public readonly List<GpuFound> Gpus = new List<GpuFound>();
        public BridgeStatus Bridge;

        // Same list as AuraUsbController.MainboardPids in src\Devices.cs.
        static readonly ushort[] MainboardPids = { 0x18F3, 0x1939, 0x19AF, 0x1AA6, 0x1BED };

        public int IcueMajor
        {
            get
            {
                int n;
                string v = IcueVersion ?? "";
                int dot = v.IndexOf('.');
                return int.TryParse(dot > 0 ? v.Substring(0, dot) : v, out n) ? n : 0;
            }
        }

        public bool AsusGpuKnown { get { return Gpus.Any(g => g.Asus && g.Known); } }
        public GpuFound AsusGpu { get { return Gpus.FirstOrDefault(g => g.Asus && g.Known) ?? Gpus.FirstOrDefault(g => g.Asus); } }

        public static SystemState Read()
        {
            var s = new SystemState();
            Try(s.ReadIcue);
            Try(s.ReadCom);
            Try(delegate { s.LightingService = KeyExists(@"SYSTEM\CurrentControlSet\Services\LightingService"); });
            Try(s.ReadBoard);
            Try(s.ReadGpus);
            s.Bridge = BridgeStatus.Read(DateTime.MinValue);
            return s;
        }

        static void Try(Action a)
        {
            try { a(); } catch (Exception e) { Log.Write("Check failed: " + e.Message); }
        }

        static bool KeyExists(string sub)
        {
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(sub)) return k != null;
        }

        void ReadIcue()
        {
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Paths.PluginHostService))
            {
                string image = k == null ? null : k.GetValue("ImagePath") as string;
                if (!string.IsNullOrEmpty(image))
                {
                    image = Environment.ExpandEnvironmentVariables(image.Trim());
                    string exe = image.StartsWith("\"") ? image.Substring(1, Math.Max(0, image.IndexOf('"', 1) - 1))
                        : image.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) > 0 ? image.Substring(0, image.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) + 4)
                        : image;
                    IcueDir = Path.GetDirectoryName(exe);
                }
            }
            if (IcueDir == null) return;
            IcueExe = Path.Combine(IcueDir, "iCUE.exe");
            IcueInstalled = File.Exists(IcueExe) || Directory.Exists(IcueDir);
            if (File.Exists(IcueExe))
            {
                var vi = FileVersionInfo.GetVersionInfo(IcueExe);
                IcueVersion = (vi.ProductVersion ?? vi.FileVersion ?? "").Trim();
            }
            AsusPlugin = File.Exists(Path.Combine(IcueDir, @"plugins\ASUS\asus_plugin.dll"));
            IcueRunning = Process.GetProcessesByName("iCUE").Length > 0;
            try { using (var sc = new ServiceController(Paths.PluginHostService)) ServiceRunning = sc.Status == ServiceControllerStatus.Running; }
            catch { }
        }

        void ReadCom()
        {
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                .OpenSubKey(@"SOFTWARE\Classes\CLSID\" + Paths.Clsid + @"\InprocServer32"))
            {
                if (k == null) return;
                ComFree = false;
                if (string.Equals(k.GetValue("Class") as string, Paths.ComClass, StringComparison.Ordinal)) { ComOurs = true; return; }
                ComOther = (k.GetValue("") as string) ?? "?";
            }
        }

        void ReadBoard()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
            {
                if (k != null)
                {
                    BoardName = ((k.GetValue("BaseBoardProduct") as string) ?? "").Trim();
                    BoardMaker = ((k.GetValue("BaseBoardManufacturer") as string) ?? "").Trim();
                }
            }
            // Only reads the device list and its descriptors (access 0), nothing is sent to the controller.
            foreach (var info in IcueAuraBridge.HidDevice.Enumerate(0x0B05))
            {
                if (Array.IndexOf(MainboardPids, info.ProductId) < 0 || info.UsagePage != 0xFF72) continue;
                AuraUsb = true;
                AuraPid = info.ProductId.ToString("X4");
            }
        }

        static readonly Regex Pci = new Regex(@"VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})&SUBSYS_([0-9A-F]{4})([0-9A-F]{4})", RegexOptions.IgnoreCase);

        void ReadGpus()
        {
            using (var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
            using (var all = q.Get())
                foreach (ManagementObject mo in all)
                {
                    string name = (mo["Name"] as string) ?? "?";
                    var m = Pci.Match((mo["PNPDeviceID"] as string) ?? "");
                    mo.Dispose();
                    if (!m.Success) continue;
                    ushort dev = Convert.ToUInt16(m.Groups[2].Value, 16), subDev = Convert.ToUInt16(m.Groups[3].Value, 16), subVen = Convert.ToUInt16(m.Groups[4].Value, 16);
                    var g = new GpuFound
                    {
                        Name = name.StartsWith("NVIDIA ") ? name.Substring(7) : name,
                        Id = m.Groups[2].Value.ToUpperInvariant() + " / " + m.Groups[4].Value.ToUpperInvariant() + ":" + m.Groups[3].Value.ToUpperInvariant(),
                        Asus = subVen == 0x1043,
                        Known = m.Groups[1].Value.Equals("10DE", StringComparison.OrdinalIgnoreCase) && IcueAuraBridge.GpuList.Contains(dev, subVen, subDev)
                    };
                    Gpus.Add(g);
                }
        }
    }
}
