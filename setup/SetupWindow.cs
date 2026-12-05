using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace IcueAuraBridge.Setup
{
    // Big mark with a title, for the done pages.
    class Hero : DrawnControl
    {
        public Mark Mark;
        public string Title = "";
        public Hero() { Height = Theme.S(52); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            Art.DrawMark(g, new RectangleF(0, Theme.S(4), Theme.S(40), Theme.S(40)), Mark, 0);
            TextRenderer.DrawText(g, Title, Theme.Font(17, true), new Point(Theme.S(54), Theme.S(9)), Theme.Fore, TextFormatFlags.NoPadding);
        }
    }

    // One readable step on the progress page. Run gets a callback for sub-steps and returns a detail line.
    // A detail starting with "!" marks the step as a note (yellow) instead of a plain check.
    class Step
    {
        public string Key;
        public Func<Action<string>, string> Run;
        public StatusRow Row;
        public Step(string key, Func<Action<string>, string> run) { Key = key; Run = run; }
    }

    // The guided setup: check, choose (quick or customize), run, confirm.
    // Started again (or from the start menu) it shows the status and offers change, repair/update, remove.
    // The pages run as the normal user; the actual work runs in an elevated copy (job != null).
    class SetupWindow : Form
    {
        readonly Header header = new Header();
        readonly string mode;     // null = normal start, "remove" = Apps "Uninstall", or a page name from --page
        readonly string job;      // install, repair, change, update, remove: run straight away (elevated copy)
        readonly bool wipeArg;
        SystemState state;
        Options opts;
        Action page;
        bool working, langPicked, deleteData;
        int y;

        int W { get { return Theme.S(560); } }
        int Pad { get { return Theme.S(24); } }
        int Inner { get { return W - 2 * Pad; } }

        static string T(string key) { return L.T(key); }
        static string F(string key, params object[] args) { return L.F(key, args); }

        public SetupWindow(string mode, string job, Options jobOptions, bool wipe)
        {
            this.mode = mode;
            this.job = job;
            wipeArg = wipe;
            Text = Paths.AppName + " " + Paths.VersionText;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fore;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Icon = Art.MakeIcon(32, true);
            Controls.Add(header);
            header.SetBounds(Pad, Pad, Inner, Theme.S(64));
            header.Flags.Picked += lang =>
            {
                langPicked = true;
                L.Set(lang);
                header.Invalidate(); header.Flags.Invalidate();
                if (!working && page != null) ShowPage(page);
            };
            FormClosing += (s, e) => { if (working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

            state = SystemState.Read();
            Log.Write("Setup " + Paths.VersionText + " started" + (job != null ? " (job " + job + ")" : mode != null ? " (" + mode + ")" : "") +
                      " from " + Paths.Self + (Paths.IsAdmin ? " as admin" : ""));

            if (job != null)
            {
                opts = jobOptions;
                langPicked = true;
                ShowPage(() => AddTitle(T("busy")));
                Shown += delegate
                {
                    if (job == "remove") RunRemove(wipeArg);
                    else RunInstall(opts, job);
                };
            }
            else if (mode == "remove") ShowPage(RemovePage);
            else if (mode == "check") { opts = FreshOptions(); ShowPage(CheckPage); }
            else if (mode == "customize") { opts = FreshOptions(); ShowPage(() => CustomizePage("install")); }
            else if (Installer.IsInstalled || mode == "maintenance") ShowPage(MaintenancePage);
            else { opts = FreshOptions(); ShowPage(CheckPage); }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        Options FreshOptions()
        {
            // Settings from an earlier install (also the old install.ps1) are kept.
            var o = Options.Load();
            if (!File.Exists(Paths.ConfigFile))
            {
                o.Motherboard = state.AuraUsb || state.AsusGpu == null;
                o.Gpu = state.AsusGpu != null || !state.AuraUsb;
            }
            return o;
        }

        // ---------- page building ----------

        void ShowPage(Action p)
        {
            page = p;
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList())
                if (c != header) { Controls.Remove(c); c.Dispose(); }
            y = header.Bottom + Theme.S(18);
            p();
            ClientSize = new Size(W, y + Pad - Theme.S(8));
            ResumeLayout();
            header.Invalidate();
        }

        Para AddPara(string text, Font font, Color color, int gapAfter)
        {
            var p = new Para(text) { TextFont = font, Color = color };
            Controls.Add(p);
            p.SetBounds(Pad, y, Inner, 10);
            p.Fit();
            y = p.Bottom + gapAfter;
            return p;
        }

        Para AddTitle(string text) { return AddPara(text, Theme.Font(13, true), Theme.Fore, Theme.S(12)); }
        void AddHint(string text) { AddPara(text, Theme.Font(9, false), Theme.Muted, Theme.S(8)); }

        StatusRow AddRow(Mark m, string title, string detail)
        {
            var r = new StatusRow();
            Controls.Add(r);
            r.SetBounds(Pad, y, Inner, 10);
            r.Set(m, title, detail);
            y = r.Bottom + Theme.S(8);
            return r;
        }

        void AddFix(string text, Action click)
        {
            var l = new LinkBtn(text);
            Controls.Add(l);
            l.Location = new Point(Pad + Theme.S(32), y - Theme.S(6));
            l.Click += delegate { click(); };
            y = l.Bottom + Theme.S(8);
        }

        Hero AddHero(Mark m, string title)
        {
            var h = new Hero { Mark = m, Title = title };
            Controls.Add(h);
            h.SetBounds(Pad, y, Inner, Theme.S(52));
            y = h.Bottom + Theme.S(8);
            return h;
        }

        Btn AddBig(string text, string sub, bool primary, EventHandler click)
        {
            var b = new Btn(text, primary) { Sub = sub };
            Controls.Add(b);
            b.SetBounds(Pad, y, Inner, Theme.S(sub == null ? 44 : 60));
            b.Click += click;
            y = b.Bottom + Theme.S(10);
            return b;
        }

        // Buttons in one row, right-aligned; the first is the primary one.
        void AddButtons(params Tuple<string, bool, EventHandler>[] buttons)
        {
            y += Theme.S(6);
            int x = W - Pad, h = Theme.S(40);
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                var b = new Btn(buttons[i].Item1, buttons[i].Item2);
                int w = Math.Max(Theme.S(110), TextRenderer.MeasureText(b.Text, Theme.Font(10, true)).Width + Theme.S(36));
                x -= w;
                Controls.Add(b);
                b.SetBounds(x, y, w, h);
                b.Click += buttons[i].Item3;
                x -= Theme.S(10);
            }
            y += h + Theme.S(8);
        }

        static Tuple<string, bool, EventHandler> B(string text, bool primary, EventHandler click)
        {
            return Tuple.Create(text, primary, click);
        }

        // Small links in one row (left-aligned).
        void AddLinks(params Tuple<string, Action>[] links)
        {
            int x = Pad;
            foreach (var l in links)
            {
                var b = new LinkBtn(l.Item1);
                Controls.Add(b);
                b.Location = new Point(x, y);
                var a = l.Item2;
                b.Click += delegate { a(); };
                x = b.Right + Theme.S(18);
            }
            y += Theme.S(30);
        }

        Switch AddOption(string label, string hint, bool on, Action<bool> changed)
        {
            var sw = new Switch { On = on };
            Controls.Add(sw);
            sw.Location = new Point(Pad, y);
            var p = new Para(label) { TextFont = Theme.Font(10, true), Color = Theme.Fore, Cursor = Cursors.Hand };
            Controls.Add(p);
            int left = Pad + sw.Width + Theme.S(12);
            p.SetBounds(left, y + Theme.S(4), W - Pad - left, 10);
            p.Fit();
            int bottom = Math.Max(sw.Bottom, p.Bottom);
            if (hint != null)
            {
                var h = new Para(hint) { TextFont = Theme.Font(9, false) };
                Controls.Add(h);
                h.SetBounds(left, p.Bottom + Theme.S(2), p.Width, 10);
                h.Fit();
                bottom = Math.Max(bottom, h.Bottom);
            }
            sw.Toggled += delegate { changed(sw.On); };
            p.Click += delegate { sw.On = !sw.On; changed(sw.On); };
            y = bottom + Theme.S(14);
            return sw;
        }

        // ---------- 1. check ----------

        bool Blocked
        {
            get { return !state.IcueInstalled || !state.AsusPlugin || state.ComOther != null || (!state.AuraUsb && state.AsusGpu == null); }
        }

        void CheckRows()
        {
            var os = Environment.OSVersion.Version;
            AddRow(os.Major >= 10 ? Mark.Ok : Mark.Warn, T("chk_windows"), os.Major >= 10 && os.Build >= 22000 ? "Windows 11" : "Windows " + os);

            if (!state.IcueInstalled) AddRow(Mark.Bad, "iCUE", T("chk_icue_missing"));
            else if (state.IcueMajor >= 5) AddRow(Mark.Warn, "iCUE", F("chk_icue5", state.IcueVersion));
            else AddRow(Mark.Ok, "iCUE", F(state.IcueRunning ? "chk_icue_ok" : "chk_icue_off", state.IcueVersion));

            if (state.IcueInstalled)
                AddRow(state.AsusPlugin ? Mark.Ok : Mark.Bad, T("chk_plugin"), T(state.AsusPlugin ? "chk_plugin_ok" : "chk_plugin_missing"));

            if (state.ComOther != null)
            {
                AddRow(Mark.Bad, T("chk_armoury"), T("chk_com_taken"));
                AddFix(T("fix_apps"), () => Installer.OpenAsUser("ms-settings:appsfeatures"));
            }
            else if (state.LightingService) AddRow(Mark.Warn, T("chk_armoury"), T("chk_lighting_service"));
            else AddRow(Mark.Ok, T("chk_armoury"), T("chk_armoury_ok"));

            string board = state.BoardName.Length > 0 ? state.BoardName : T("chk_board_unknown");
            AddRow(state.AuraUsb ? Mark.Ok : Mark.Warn, T("chk_board"), F(state.AuraUsb ? "chk_board_ok" : "chk_board_none", board));

            var gpu = state.AsusGpu;
            if (gpu == null) AddRow(Mark.Warn, T("chk_gpu"), T("chk_gpu_none"));
            else if (gpu.Known) AddRow(Mark.Ok, T("chk_gpu"), F("chk_gpu_ok", gpu.Name));
            else AddRow(Mark.Warn, T("chk_gpu"), F("chk_gpu_unlisted", gpu.Name));
        }

        List<string> WhatHappens(Options o)
        {
            var list = new List<string> { T("wh_admin"), F("wh_copy", Paths.InstallDir), T("wh_register") };
            var on = new List<string>();
            if (o.Motherboard && state.AuraUsb) on.Add(T("dev_board"));
            if (o.Gpu && state.AsusGpu != null && (state.AsusGpu.Known || o.GpuAllowUnlisted)) on.Add(T("dev_gpu"));
            if (on.Count > 0) list.Add(F("wh_devices", string.Join(T("and"), on.ToArray())));
            if (o.Smoothing) list.Add(T("wh_smoothing"));
            if (o.StartMenu) list.Add(T("wh_startmenu"));
            list.Add(T("wh_apps"));
            list.Add(T("wh_icue_restart"));
            return list;
        }

        void CheckPage()
        {
            AddTitle(T("setup_title"));
            CheckRows();
            y += Theme.S(6);
            if (Blocked)
            {
                string why = !state.IcueInstalled ? "blocked_icue" : !state.AsusPlugin ? "blocked_plugin" : state.ComOther != null ? "blocked_com" : "blocked_hw";
                AddPara(T(why), Theme.Font(10, true), Theme.Bad, Theme.S(8));
                AddButtons(B(T("report"), false, delegate { Online.ReportProblem("Setup check: " + why); }), B(T("close"), false, delegate { Close(); }));
                return;
            }
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(4));
            foreach (string line in WhatHappens(opts)) AddPara("•  " + line, Theme.Font(9.5f, false), Theme.Muted, Theme.S(2));
            y += Theme.S(14);
            AddBig(T("quick"), null, true, delegate { Go("install", opts, false); });
            AddBig(T("customize"), null, false, delegate { ShowPage(() => CustomizePage("install")); });
        }

        // ---------- 2. customize (also "Change") ----------

        void CustomizePage(string runMode)
        {
            AddTitle(runMode == "change" ? T("change") : T("customize"));
            var argb = new List<Stepper>();
            var labels = new List<Para>();

            string board = state.AuraUsb ? (state.BoardName.Length > 0 ? state.BoardName : T("chk_board_unknown")) : T("opt_board_none");
            AddOption(T("opt_board"), board, opts.Motherboard, on =>
            {
                opts.Motherboard = on;
                foreach (var s in argb) s.Enabled = on;
            });

            if (state.AuraUsb || opts.Argb.Count > 0)
            {
                int headers = Math.Max(1, Math.Max(state.Bridge.ArgbHeaders, opts.Argb.Count > 0 ? opts.Argb.Keys.Max() : 0));
                for (int h = 1; h <= headers; h++)
                {
                    int header = h;
                    var st = new Stepper { Value = opts.ArgbLeds(h), Unit = "LEDs", Enabled = opts.Motherboard };
                    Controls.Add(st);
                    int left = Pad + Theme.S(64);
                    var lab = new Para(F("opt_argb", h)) { TextFont = Theme.Font(9.5f, true), Color = Theme.Fore };
                    Controls.Add(lab);
                    lab.SetBounds(left, y + Theme.S(8), Inner - st.Width - Theme.S(76), 10);
                    lab.Fit();
                    st.Location = new Point(W - Pad - st.Width, y);
                    st.Changed += delegate { opts.Argb[header] = st.Value; };
                    argb.Add(st);
                    labels.Add(lab);
                    y = Math.Max(st.Bottom, lab.Bottom) + Theme.S(6);
                }
                var hint = new Para(T("opt_argb_hint")) { TextFont = Theme.Font(8.5f, false) };
                Controls.Add(hint);
                hint.SetBounds(Pad + Theme.S(64), y, Inner - Theme.S(64), 10);
                hint.Fit();
                y = hint.Bottom + Theme.S(16);
            }

            var gpu = state.AsusGpu;
            AddOption(T("opt_gpu"), gpu != null ? gpu.Name : T("chk_gpu_none"), opts.Gpu, on => opts.Gpu = on);
            if (gpu != null && !gpu.Known)
                AddOption(T("opt_unlisted"), T("opt_unlisted_hint"), opts.GpuAllowUnlisted, on => opts.GpuAllowUnlisted = on);
            AddOption(T("opt_smoothing"), T("opt_smoothing_hint"), opts.Smoothing, on => opts.Smoothing = on);
            AddOption(T("opt_startmenu"), T("opt_startmenu_hint"), opts.StartMenu, on => opts.StartMenu = on);
            AddHint(T("admin_note"));
            AddButtons(
                B(T(runMode == "change" ? "btn_apply" : "btn_setup"), true, delegate { Go(runMode, opts, false); }),
                B(T("back"), false, delegate { ShowPage(runMode == "change" ? (Action)MaintenancePage : CheckPage); }));
        }

        // ---------- 5. later: status, change, repair/update, remove ----------

        void MaintenancePage()
        {
            var installed = Installer.InstalledVersion;
            AddTitle(T("maint_title"));
            var b = state.Bridge;
            if (b.Loaded)
            {
                AddRow(Mark.Ok, T("st_loaded"), F("st_loaded_detail", b.CreatedAt.ToString("HH:mm")));
                foreach (string d in b.Devices) AddRow(Mark.Ok, DeviceTitle(d), DeviceDetail(d));
                if (b.Devices.Count == 0) AddRow(Mark.Warn, T("st_no_devices"), T("st_no_devices_detail"));
            }
            else if (!state.IcueRunning && !state.ServiceRunning) AddRow(Mark.Warn, T("st_loaded"), T("st_icue_off"));
            else AddRow(Mark.Warn, T("st_loaded"), T("st_not_loaded"));
            if (state.ComOther != null) AddRow(Mark.Bad, T("chk_armoury"), T("chk_com_taken"));

            bool legacy = !File.Exists(Paths.InstalledExe);
            AddPara(F("maint_detail", installed != null ? Paths.Format(installed) : "?") + (legacy ? " " + T("maint_legacy") : ""),
                    Theme.Font(9.5f, false), Theme.Muted, Theme.S(14));
            bool newer = installed == null || Paths.Version > installed;
            AddBig(T("change"), T("change_desc"), false, delegate { opts = Options.Load(); ShowPage(() => CustomizePage("change")); });
            if (newer) AddBig(F("update_to", Paths.VersionText), T("update_desc"), true, delegate { Go("update", Options.Load(), false); });
            else AddBig(T("repair"), T("repair_desc"), false, delegate { Go("repair", Options.Load(), false); });
            AddBig(T("remove"), T("remove_desc"), false, delegate { ShowPage(RemovePage); });
            AddLinks(
                Tuple.Create(T("check_updates"), (Action)CheckUpdates),
                Tuple.Create(T("report"), (Action)(() => Online.ReportProblem(""))),
                Tuple.Create(T("open_folder"), (Action)(() => Installer.OpenAsUser(Paths.DataDir))));
            AddButtons(B(T("open_icue"), true, delegate { OpenIcue(); }), B(T("close"), false, delegate { Close(); }));
        }

        static string DeviceTitle(string d)
        {
            return d.StartsWith("GPU") ? L.T("dev_gpu_cap") : L.T("dev_board_cap");
        }

        static string DeviceDetail(string d)
        {
            int q = d.IndexOf('\'');
            return q >= 0 ? d.Substring(q).Replace("'", "") : d;
        }

        void OpenIcue()
        {
            try { if (state.IcueExe != null) Installer.OpenAsUser(state.IcueExe); }
            catch (Exception e) { Log.Write("Open iCUE failed: " + e.Message); }
        }

        void CheckUpdates()
        {
            var ui = SynchronizationContext.Current;
            Cursor = Cursors.WaitCursor;
            new Thread(() =>
            {
                Release r = null;
                Exception err = null;
                try { r = Online.Latest(); } catch (Exception e) { err = e; }
                ui.Post(_ =>
                {
                    Cursor = Cursors.Default;
                    if (err != null) { Ask.Show(this, F("upd_failed", err.Message), "OK", null); return; }
                    if (r == null || r.Version == null) { Ask.Show(this, T("upd_norelease"), "OK", null); return; }
                    var have = Installer.InstalledVersion ?? Paths.Version;
                    if (r.Version <= have) { Ask.Show(this, F("upd_none", Paths.Format(have)), "OK", null); return; }
                    if (!Ask.Show(this, F("upd_available", Paths.Format(r.Version)), T("upd_yes"), T("later"))) return;
                    Cursor = Cursors.WaitCursor;
                    new Thread(() =>
                    {
                        string file = null;
                        Exception derr = null;
                        try { file = Online.Download(r); } catch (Exception e) { derr = e; }
                        ui.Post(__ =>
                        {
                            Cursor = Cursors.Default;
                            if (derr != null) { Ask.Show(this, F("upd_failed", derr.Message), "OK", null); return; }
                            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                            Close();
                        }, null);
                    }) { IsBackground = true }.Start();
                }, null);
            }) { IsBackground = true }.Start();
        }

        // ---------- admin step ----------

        void Go(string what, Options o, bool wipe)
        {
            if (Paths.IsAdmin)
            {
                if (what == "remove") RunRemove(wipe); else RunInstall(o, what);
                return;
            }
            if (Installer.RunElevated(what, o, wipe)) Close();
            else Ask.Show(this, T("admin_denied"), "OK", null);
        }

        // ---------- 3. run ----------

        void RunSteps(string titleKey, List<Step> steps, Action<Exception> finished)
        {
            working = true;
            // Every row keeps room for one detail line, so the list doesn't jump; longer details push the rows below down.
            Action<Step, Mark, string> set = (st, m, d) => { st.Row.Set(m, T(st.Key), string.IsNullOrEmpty(d) ? " " : d); Restack(steps); };
            ShowPage(() =>
            {
                AddTitle(T(titleKey));
                foreach (var s in steps) s.Row = AddRow(Mark.Pending, T(s.Key), " ");
            });
            var ui = SynchronizationContext.Current;
            new Thread(() =>
            {
                Exception error = null;
                foreach (var s in steps)
                {
                    var step = s;
                    ui.Send(_ => set(step, Mark.Busy, ""), null);
                    Log.Write("Setup step: " + step.Key);
                    try
                    {
                        string detail = step.Run(sub => ui.Post(_ => set(step, Mark.Busy, sub + " …"), null)) ?? "";
                        bool note = detail.StartsWith("!");
                        if (note) detail = detail.Substring(1);
                        ui.Send(_ => set(step, note ? Mark.Warn : Mark.Ok, detail), null);
                    }
                    catch (Exception e)
                    {
                        error = e;
                        Log.Write("Setup step " + step.Key + " failed: " + e);
                        ui.Send(_ => set(step, Mark.Bad, e.Message), null);
                        break;
                    }
                }
                ui.Post(_ =>
                {
                    working = false;
                    finished(error);
                }, null);
            }) { IsBackground = true }.Start();
        }

        // Puts the step rows under each other again after one of them changed height, and fits the window.
        void Restack(List<Step> steps)
        {
            int top = steps[0].Row.Top;
            foreach (var s in steps) { s.Row.Top = top; top = s.Row.Bottom + Theme.S(8); }
            ClientSize = new Size(W, top + Pad - Theme.S(8));
        }

        void FailedButtons(string context)
        {
            y += Theme.S(4);
            AddPara(T("failed"), Theme.Font(10, true), Theme.Bad, Theme.S(4));
            AddButtons(B(T("report"), true, delegate { Online.ReportProblem(context); }), B(T("close"), false, delegate { Close(); }));
            ClientSize = new Size(W, y + Pad - Theme.S(8));
        }

        void RunInstall(Options o, string runMode)
        {
            bool before = Installer.IsInstalled;
            string problem = null;
            BridgeStatus after = null;
            DateTime since = DateTime.Now;
            Journal.Add("setup", runMode, Paths.VersionText);
            var steps = new List<Step>
            {
                new Step("step_backup", sub =>
                {
                    if (!File.Exists(Paths.ConfigFile)) return "–";
                    return Path.GetFileName(Backups.Save(Paths.ConfigFile, "config"));
                }),
                new Step("step_stop_icue", sub => { Installer.StopIcue(sub); return ""; }),
                new Step("step_copy", sub => { Installer.CopyFiles(); return Paths.InstallDir; }),
                new Step("step_register", sub => { Installer.Register(); return Paths.ProgId; }),
                new Step("step_config", sub =>
                {
                    Installer.WriteConfig(o);
                    if (langPicked) Prefs.Lang = L.Lang;
                    return Paths.ConfigFile;
                }),
                new Step("step_startmenu", sub => { Installer.SetStartMenu(o.StartMenu); return T(o.StartMenu ? "on" : "off"); }),
                new Step("step_apps", sub => { Installer.WriteUninstallEntry(); return ""; }),
                new Step("step_start_icue", sub =>
                {
                    since = DateTime.Now.AddSeconds(-1);
                    Installer.StartIcue(state);
                    return "";
                }),
                new Step("step_verify", sub =>
                {
                    var sw = Stopwatch.StartNew();
                    while (sw.Elapsed.TotalSeconds < 90)
                    {
                        after = BridgeStatus.Read(since);
                        if (after.Enumerated && sw.Elapsed.TotalSeconds > 3) break;
                        sub(F(after.Created ? "verify_devices" : "verify_wait", (int)sw.Elapsed.TotalSeconds));
                        Thread.Sleep(1000);
                    }
                    if (!after.Created) problem = T("verify_not_loaded");
                    else if (after.Devices.Count == 0) problem = after.Enumerated ? T("verify_no_devices") : T("verify_no_enum");
                    Log.Write("Setup check: " + (problem ?? "bridge loaded, " + string.Join("; ", after.Devices.ToArray())));
                    if (problem != null) return "!" + problem;
                    return string.Join(" · ", after.Devices.Select(DeviceDetail).ToArray());
                }),
            };
            RunSteps("working", steps, error =>
            {
                if (error != null) { FailedButtons("Setup (" + runMode + ") failed: " + error.Message); return; }
                Log.Write("Setup (" + runMode + ") finished" + (before ? " (was installed)" : "") + ".");
                ShowPage(() => DonePage(after, problem));
            });
        }

        // ---------- 4. confirm ----------

        void DonePage(BridgeStatus after, string problem)
        {
            if (problem == null)
            {
                AddHero(Mark.Ok, T("running"));
                foreach (string d in after.Devices) AddRow(Mark.Ok, DeviceTitle(d), DeviceDetail(d));
                y += Theme.S(4);
                AddPara(T("done_detail"), Theme.Font(10, false), Theme.Fore, Theme.S(8));
            }
            else
            {
                AddHero(Mark.Warn, T("done_check_title"));
                AddPara(problem, Theme.Font(10, false), Theme.Warn, Theme.S(8));
            }
            AddHint(T("done_later"));
            AddButtons(
                B(T("open_icue"), true, delegate { OpenIcue(); Close(); }),
                B(T("report"), false, delegate { Online.ReportProblem(problem != null ? "Setup check: " + problem : ""); }),
                B(T("finish"), false, delegate { Close(); }));
        }

        // ---------- remove ----------

        void RemovePage()
        {
            AddTitle(T("remove"));
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(4));
            foreach (string k in new[] { "rm_icue", "rm_register", "rm_files", "rm_icue_start" })
                AddPara("•  " + T(k), Theme.Font(9.5f, false), Theme.Muted, Theme.S(2));
            y += Theme.S(14);
            AddOption(T("delete_settings"), F("delete_settings_hint", Paths.DataDir), deleteData, on => deleteData = on);
            AddHint(T("admin_note"));
            AddButtons(
                B(T("remove"), true, delegate { Go("remove", Options.Load(), deleteData); }),
                B(mode == "remove" ? T("close") : T("back"), false, delegate { if (mode == "remove") Close(); else ShowPage(MaintenancePage); }));
        }

        void RunRemove(bool wipe)
        {
            bool complete = true;
            Journal.Add("setup", "remove", Paths.VersionText);
            var steps = new List<Step>
            {
                new Step("step_stop_icue", sub => { Installer.StopIcue(sub); return ""; }),
                new Step("step_unregister", sub => { Installer.Unregister(); Installer.RemoveEntries(); return ""; }),
                new Step("step_files", sub =>
                {
                    complete = Installer.RemoveFiles();
                    Log.Write("Bridge removed" + (complete ? "." : ", some files are deleted on next start."));
                    return complete ? "" : "!" + T("reboot_note");
                }),
            };
            if (wipe) steps.Add(new Step("step_data", sub => { Installer.RemoveData(); return Paths.DataDir; }));
            steps.Add(new Step("step_start_icue_plain", sub =>
            {
                if (!state.IcueInstalled) return "–";
                Installer.StartIcue(state);
                return "";
            }));
            RunSteps("removing", steps, error =>
            {
                if (error != null) { FailedButtons("Remove failed: " + error.Message); return; }
                Log.Write("Setup (remove) finished" + (wipe ? ", settings deleted." : ", settings kept."));
                ShowPage(() =>
                {
                    AddHero(Mark.Ok, T("removed"));
                    AddPara(T("removed_detail"), Theme.Font(10, false), Theme.Fore, Theme.S(6));
                    if (!wipe) AddPara(F("removed_kept", Paths.DataDir), Theme.Font(9, false), Theme.Muted, Theme.S(6));
                    if (!complete) AddPara(T("reboot_note"), Theme.Font(9, false), Theme.Warn, Theme.S(6));
                    AddButtons(B(T("close"), true, delegate { Close(); }));
                });
            });
        }
    }
}
