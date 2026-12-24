using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32;

namespace IcueAuraBridge.Setup
{
    // The pieces of installing and removing. Everything except IsInstalled/InstalledVersion needs admin rights.
    static class Installer
    {
        static RegistryKey Hklm { get { return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64); } }

        // Also true for an install made with the old install.ps1 (no setup, no Apps entry yet).
        public static bool IsInstalled
        {
            get
            {
                if (File.Exists(Paths.InstalledDll)) return true;
                using (var k = Hklm.OpenSubKey(Paths.UninstallKey)) return k != null;
            }
        }

        public static Version InstalledVersion
        {
            get
            {
                try
                {
                    if (!File.Exists(Paths.InstalledDll)) return null;
                    return Paths.Parse(FileVersionInfo.GetVersionInfo(Paths.InstalledDll).FileVersion);
                }
                catch { return null; }
            }
        }

        // ---------- elevation ----------

        // Starts an elevated copy of this exe that runs the given job. Returns false if the user said no.
        public static bool RunElevated(string job, Options o, bool wipe)
        {
            string exe = Paths.Self, extra = "";
            if (Paths.IsInstalledCopy)
            {
                // The installed file has to be replaceable and deletable, so run from a temp copy.
                exe = Path.Combine(Path.GetTempPath(), "IcueAuraBridge-Setup-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                File.Copy(Paths.Self, exe, true);
                extra = " --from-temp";
            }
            string args = "--run " + job + " " + o.ToArgs() + " --wipe " + (wipe ? "1" : "0") + " --lang " + L.Lang + extra;
            try
            {
                Log.Write("Asking for admin rights: " + args);
                Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetTempPath() });
                return true;
            }
            catch (Win32Exception e)
            {
                Log.Write("Admin rights not granted: " + e.Message);
                if (extra.Length > 0) try { File.Delete(exe); } catch { }
                return false;
            }
        }

        // Opens a file or URL as the logged-on user, also from the elevated setup.
        public static void OpenAsUser(string target)
        {
            if (!Paths.IsAdmin) Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else Process.Start(new ProcessStartInfo("explorer.exe", "\"" + target + "\"") { UseShellExecute = false });
        }

        // ---------- iCUE ----------

        public static void StopIcue(Action<string> sub)
        {
            foreach (var p in Process.GetProcessesByName("iCUE"))
            {
                try { p.Kill(); p.WaitForExit(10000); } catch (Exception e) { Log.Write("Could not end iCUE: " + e.Message); }
            }
            sub(Paths.PluginHostService);
            try
            {
                using (var sc = new ServiceController(Paths.PluginHostService))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending) sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
            }
            catch (Exception e) { Log.Write("Stopping the plugin host service: " + e.Message); }
            foreach (var p in Process.GetProcessesByName(Paths.PluginHostService))
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
            }
            Thread.Sleep(1000);
        }

        public static void StartIcue(SystemState s)
        {
            using (var sc = new ServiceController(Paths.PluginHostService))
            {
                sc.Refresh();
                if (sc.Status != ServiceControllerStatus.Running && sc.Status != ServiceControllerStatus.StartPending) sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
            }
            // iCUE itself runs as the logged-on user, not elevated.
            if (s.IcueExe != null && File.Exists(s.IcueExe)) OpenAsUser(s.IcueExe);
        }

        // ---------- files ----------

        public static void CopyFiles()
        {
            Directory.CreateDirectory(Paths.InstallDir);
            Retry(delegate
            {
                using (var src = Assembly.GetExecutingAssembly().GetManifestResourceStream("IcueAuraBridge.dll"))
                using (var dst = File.Create(Paths.InstalledDll))
                    src.CopyTo(dst);
            });
            Journal.Add("file", Paths.InstalledDll);
            if (!Paths.IsInstalledCopy)
            {
                Retry(delegate { File.Copy(Paths.Self, Paths.InstalledExe, true); });
                DeleteFile(Paths.InstalledExe + ":Zone.Identifier");   // like Unblock-File
                Journal.Add("file", Paths.InstalledExe);
            }
        }

        static void Retry(Action a)
        {
            for (int i = 0; ; i++)
            {
                try { a(); return; }
                catch (IOException) { if (i >= 10) throw; Thread.Sleep(500); }
                catch (UnauthorizedAccessException) { if (i >= 10) throw; Thread.Sleep(500); }
            }
        }

        public static bool RemoveFiles()
        {
            bool complete = true;
            if (!Directory.Exists(Paths.InstallDir)) return true;
            foreach (string f in Directory.GetFiles(Paths.InstallDir, "*", SearchOption.AllDirectories))
            {
                bool gone = false;
                for (int i = 0; i < 10 && !gone; i++)
                {
                    try { File.Delete(f); gone = true; } catch { Thread.Sleep(300); }
                }
                if (!gone) { MoveFileEx(f, null, 4 /* MOVEFILE_DELAY_UNTIL_REBOOT */); complete = false; }
            }
            try { Directory.Delete(Paths.InstallDir, true); }
            catch { complete = false; MoveFileEx(Paths.InstallDir, null, 4); }
            return complete;
        }

        // ---------- COM registration (what RegAsm /codebase would write) ----------

        public static void Register()
        {
            using (var check = Hklm.OpenSubKey(@"SOFTWARE\Classes\CLSID\" + Paths.Clsid + @"\InprocServer32"))
            {
                if (check != null && !string.Equals(check.GetValue("Class") as string, Paths.ComClass, StringComparison.Ordinal))
                    throw new InvalidOperationException(L.T("err_com_taken"));
            }
            var asm = AssemblyName.GetAssemblyName(Paths.InstalledDll);
            string codeBase = "file:///" + Paths.InstalledDll.Replace('\\', '/');
            using (var classes = Hklm.OpenSubKey(@"SOFTWARE\Classes", true))
            {
                using (var p = classes.CreateSubKey(Paths.ProgId))
                {
                    p.SetValue("", Paths.ComClass);
                    using (var c = p.CreateSubKey("CLSID")) c.SetValue("", Paths.Clsid);
                }
                using (var clsid = classes.CreateSubKey(@"CLSID\" + Paths.Clsid))
                {
                    clsid.SetValue("", Paths.ComClass);
                    using (var pid = clsid.CreateSubKey("ProgId")) pid.SetValue("", Paths.ProgId);
                    clsid.DeleteSubKeyTree("InprocServer32", false);   // drops the subkey of an older version
                    using (var ip = clsid.CreateSubKey("InprocServer32"))
                    {
                        ip.SetValue("", "mscoree.dll");
                        ip.SetValue("ThreadingModel", "Both");
                        Fill(ip, asm, codeBase);
                        using (var ver = ip.CreateSubKey(asm.Version.ToString())) Fill(ver, asm, codeBase);
                    }
                }
            }
            Journal.Add("regkey", @"HKLM\SOFTWARE\Classes\CLSID\" + Paths.Clsid);
            Journal.Add("regkey", @"HKLM\SOFTWARE\Classes\" + Paths.ProgId);
        }

        static void Fill(RegistryKey k, AssemblyName asm, string codeBase)
        {
            k.SetValue("Class", Paths.ComClass);
            k.SetValue("Assembly", asm.FullName);
            k.SetValue("RuntimeVersion", "v4.0.30319");
            k.SetValue("CodeBase", codeBase);
        }

        // Only removes the registration if it is ours; someone else's stays untouched.
        public static void Unregister()
        {
            using (var classes = Hklm.OpenSubKey(@"SOFTWARE\Classes", true))
            {
                bool ours;
                using (var ip = classes.OpenSubKey(@"CLSID\" + Paths.Clsid + @"\InprocServer32"))
                    ours = ip == null || string.Equals(ip.GetValue("Class") as string, Paths.ComClass, StringComparison.Ordinal);
                if (!ours) { Log.Write("aura.sdk.1 belongs to other software now, left as it is."); return; }
                classes.DeleteSubKeyTree(@"CLSID\" + Paths.Clsid, false);
                classes.DeleteSubKeyTree(Paths.ProgId, false);
            }
        }

        // ---------- config, start menu, Apps entry ----------

        public static void WriteConfig(Options o)
        {
            Directory.CreateDirectory(Paths.DataDir);
            File.WriteAllText(Paths.ConfigFile, o.ConfigText(), new System.Text.UTF8Encoding(false));
        }

        // Start menu entry (found by Windows search) and desktop icon; both open this setup window.
        public static string SetShortcuts(Options o)
        {
            SetLink(Paths.StartMenuLink, o.StartMenu);
            // With CapellixQuiet installed too, its puzzle icon "RGB & Kühlung" opens both, so no second icon.
            SetLink(Paths.DesktopLink, o.Desktop && Paths.HubLink == null);
            Journal.Add("desktop", o.Desktop ? "1" : "0");
            RingHub();
            var on = new List<string>();
            if (o.StartMenu) on.Add(L.T("link_startmenu"));
            if (o.Desktop) on.Add(L.T("link_desktop"));
            return on.Count > 0 ? string.Join(" · ", on.ToArray()) : L.T("off");
        }

        static void SetLink(string link, bool on)
        {
            if (!on) { if (File.Exists(link)) File.Delete(link); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(link));
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstalledExe });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstallDir });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { L.T("tagline") });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { Paths.InstalledExe + ",0" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
            Journal.Add("link", link);
        }

        public static void WriteUninstallEntry()
        {
            using (var k = Hklm.CreateSubKey(Paths.UninstallKey))
            {
                string exe = "\"" + Paths.InstalledExe + "\"";
                k.SetValue("DisplayName", Paths.AppName);
                k.SetValue("DisplayVersion", Paths.VersionText);
                k.SetValue("Publisher", "Hendrik4K");
                k.SetValue("DisplayIcon", Paths.InstalledExe + ",0");
                k.SetValue("InstallLocation", Paths.InstallDir);
                k.SetValue("UninstallString", exe + " --uninstall");
                k.SetValue("ModifyPath", exe + " --setup");
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("URLInfoAbout", "https://github.com/" + Paths.Repo);
                k.SetValue("HelpLink", "https://github.com/" + Paths.Repo + "/issues");
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                long size = new[] { Paths.InstalledExe, Paths.InstalledDll }.Where(File.Exists).Sum(f => new FileInfo(f).Length);
                k.SetValue("EstimatedSize", (int)Math.Max(1, size / 1024), RegistryValueKind.DWord);
            }
            Journal.Add("regkey", @"HKLM\" + Paths.UninstallKey);
        }

        public static void RemoveEntries()
        {
            Hklm.DeleteSubKeyTree(Paths.UninstallKey, false);
            foreach (var f in Journal.Read().Where(e => e[0] == "link" && e.Length >= 2))
                if (File.Exists(f[1])) File.Delete(f[1]);
            if (File.Exists(Paths.StartMenuLink)) File.Delete(Paths.StartMenuLink);
            if (File.Exists(Paths.DesktopLink)) File.Delete(Paths.DesktopLink);
            RingHub();
        }

        // Tells a running CapellixQuiet to look again, so its icon and window follow right away.
        public static void RingHub()
        {
            try
            {
                System.Threading.EventWaitHandle ev;
                if (System.Threading.EventWaitHandle.TryOpenExisting(Paths.HubEventName, out ev)) { ev.Set(); ev.Dispose(); }
            }
            catch (Exception e) { Log.Write("CapellixQuiet not told: " + e.Message); }
        }

        public static void RemoveData()
        {
            Log.Off = true;
            if (Directory.Exists(Paths.DataDir)) Directory.Delete(Paths.DataDir, true);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFile(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string existing, string newName, int flags);
    }
}
