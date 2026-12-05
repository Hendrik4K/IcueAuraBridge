using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace IcueAuraBridge.Setup
{
    // The setup and the later settings window in one exe. Runs as the normal user; the work runs elevated.
    //   (no argument)   check page, or the maintenance page when the bridge is installed
    //   --setup         maintenance page (start menu, Apps "Change")
    //   --uninstall     remove page (Apps "Uninstall")
    //   --run <job>     elevated copy: install, repair, change, update or remove straight away
    //   --write-icon    build helper: writes the .ico and exits
    //   --lang de|en    language for this start
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            int iconAt = Array.FindIndex(args, a => a.Equals("--write-icon", StringComparison.OrdinalIgnoreCase));
            if (iconAt >= 0 && iconAt + 1 < args.Length) { Art.WriteIco(args[iconAt + 1]); return 0; }

            Func<string, bool> has = name => args.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            Func<string, string> value = name =>
            {
                int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Crash(e.Exception, true);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash(e.ExceptionObject as Exception, false);
            Theme.Init();

            string job = value("--run");
            if (job != null && !new[] { "install", "repair", "change", "update", "remove" }.Contains(job)) job = null;
            if (job != null && !Paths.IsAdmin) job = null;   // never do the work without rights; show the normal page instead
            L.Init(value("--lang") ?? Prefs.Lang);

            // --page check|customize|maintenance|remove opens one page directly (for looking at it; changes still need a click).
            string mode = has("--uninstall") ? "remove" : value("--page");
            Application.Run(new SetupWindow(mode, job, job != null ? Options.FromArgs(args) : null, value("--wipe") == "1"));

            if (has("--from-temp")) DeleteSelfLater();
            return 0;
        }

        static void Crash(Exception e, bool canShow)
        {
            try { Log.Write("Unexpected error: " + e); } catch { }
            if (!canShow || e == null) return;
            try { Ask.Show(null, L.F("err", e.Message), "OK", null); } catch { }
        }

        // The temp copy used for repair, update and remove deletes itself a few seconds after it closes.
        static void DeleteSelfLater()
        {
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 4 >nul & del /f /q \"" + Paths.Self + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch { }
        }
    }
}
