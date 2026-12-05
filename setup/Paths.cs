using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;

namespace IcueAuraBridge.Setup
{
    // Every place the setup touches, in one spot.
    // The bridge runs inside iCUE's plugin host (a SYSTEM service), so it lives in Program Files and
    // registers machine-wide. That is the only reason the setup asks for admin rights.
    static class Paths
    {
        public const string AppName = "IcueAuraBridge";
        public const string Repo = "Hendrik4K/IcueAuraBridge";

        // COM identity of the real ASUS Aura SDK that iCUE's ASUS plugin asks for.
        public const string Clsid = "{05921124-5057-483E-A037-E9497B523590}";
        public const string ProgId = "aura.sdk.1";
        public const string ComClass = "IcueAuraBridge.AuraSdk";

        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\IcueAuraBridge";
        public const string PluginHostService = "iCUEDevicePluginHost";

        public static string InstallDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppName); }
        }
        public static string InstalledDll { get { return Path.Combine(InstallDir, "IcueAuraBridge.dll"); } }
        public static string InstalledExe { get { return Path.Combine(InstallDir, "IcueAuraBridge-Setup.exe"); } }

        public static string DataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppName); }
        }
        public static string ConfigFile { get { return Path.Combine(DataDir, "config.ini"); } }
        public static string BridgeLog { get { return Path.Combine(DataDir, "bridge.log"); } }
        public static string SetupLog { get { return Path.Combine(DataDir, "setup.log"); } }
        public static string JournalFile { get { return Path.Combine(DataDir, "journal.log"); } }
        public static string PrefsFile { get { return Path.Combine(DataDir, "setup.ini"); } }
        public static string BackupDir { get { return Path.Combine(DataDir, "backups"); } }

        public static string StartMenuLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName + ".lnk"); }
        }

        // The user's own desktop, so they can delete the icon without an admin prompt.
        public static string DesktopLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); }
        }

        // CapellixQuiet's shared desktop icon: with both installed, one puzzle icon "RGB & Kühlung" opens both.
        public static string HubLink
        {
            get
            {
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                foreach (string n in new[] { "RGB & Kühlung", "RGB & Cooling" })
                {
                    string p = Path.Combine(desk, n + ".lnk");
                    if (File.Exists(p)) return p;
                }
                return null;
            }
        }
        public const string HubEventName = "Hendrik4K.CapellixQuiet.Hub";

        public static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

        public static bool IsInstalledCopy
        {
            get
            {
                try { return string.Equals(Path.GetFullPath(Self), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            }
        }

        public static bool IsAdmin
        {
            get
            {
                try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
                catch { return false; }
            }
        }

        public static Version Version { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
        public static string VersionText { get { return Format(Version); } }

        // 1.1.0.0 -> "1.1.0", 1.1.0.2 -> "1.1.0.2"
        public static string Format(Version v)
        {
            if (v == null) return "?";
            string s = v.Major + "." + v.Minor + "." + Math.Max(0, v.Build);
            if (v.Revision > 0) s += "." + v.Revision;
            return s;
        }

        // Accepts "v1.1.0", "1.1.0" and "1.1.0.2".
        public static Version Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] parts = text.Trim().TrimStart('v', 'V').Split('.');
            if (parts.Length < 2 || parts.Length > 4) return null;
            int[] n = new int[4];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], out n[i])) return null;
            return new Version(n[0], n[1], n[2], n[3]);
        }
    }
}
