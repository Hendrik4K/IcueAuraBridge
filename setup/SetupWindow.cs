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
        public RowList.Item Row;
        public Step(string key, Func<Action<string>, string> run) { Key = key; Run = run; }
    }

    // One line of the check list: its title is shown with a spinner first, Resolve fills in the result.
    class CheckDef
    {
        public string Title;
        public bool NeedsState;
        public Func<bool> Include;      // null = always; otherwise asked once the system state is known
        public Action<RowList, RowList.Item> Resolve;
        public CheckDef(string title, bool needsState, Func<bool> include, Action<RowList, RowList.Item> resolve)
        { Title = title; NeedsState = needsState; Include = include; Resolve = resolve; }
    }

    // The guided setup: check, choose (quick or customize), run, confirm.
    // Started again (or from the start menu) it shows the status and offers change, repair/update, remove.
    // The pages run as the normal user; the actual work runs in an elevated copy (job != null).
    // Layout: no header (the title bar has name, version and icon); title top left, icon buttons and flags top right,
    // buttons in a bar at the bottom: main action yellow on the right, back/close on the left. The window keeps one size.
    class SetupWindow : Form
    {
        readonly Flags flags = new Flags();
        readonly IconBtn reportBtn = new IconBtn("report"), refreshBtn = new IconBtn("refresh");
        readonly ToolTip tips = new ToolTip();
        readonly List<Control> barLeft = new List<Control>(), barRight = new List<Control>(), barLinks = new List<Control>();
        readonly string mode;     // null = normal start, "remove" = Apps "Uninstall", or a page name from --page
        readonly string job;      // install, repair, change, update, remove: run straight away (elevated copy)
        readonly bool wipeArg;
        SystemState state;
        volatile SystemState loaded;   // the check page reads the system in the background
        Options opts;
        Action page;
        bool working, langPicked, deleteData, checkShown, showReport, showRefresh;
        string reportContext = "";
        System.Windows.Forms.Timer checkTimer;
        RowList runList;
        int y, checkRestY;

        int W { get { return Theme.S(560); } }
        int H { get { return Theme.S(540); } }        // fixed height, so the window doesn't jump between pages
        int Pad { get { return Theme.S(24); } }
        int Top0 { get { return Theme.S(20); } }
        int Inner { get { return W - 2 * Pad; } }
        int BarH { get { return Theme.S(40); } }
        int BarTop { get { return H - Pad - BarH; } }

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
            Icon = Art.MakeIcon(32);
            Controls.Add(flags);
            Controls.Add(reportBtn);
            Controls.Add(refreshBtn);
            flags.Picked += lang =>
            {
                langPicked = true;
                L.Set(lang);
                flags.Invalidate();
                if (!working && page != null) ShowPage(page);
            };
            reportBtn.Click += delegate { Online.ReportProblem(reportContext); };
            refreshBtn.Click += delegate { if (!refreshBtn.Spinning) CheckUpdates(); };
            FormClosing += (s, e) => { if (working && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

            Log.Write("Setup " + Paths.VersionText + " started" + (job != null ? " (job " + job + ")" : mode != null ? " (" + mode + ")" : "") +
                      " from " + Paths.Self + (Paths.IsAdmin ? " as admin" : ""));

            bool checkFirst = job == null && (mode == "check" || (mode == null && !Installer.IsInstalled));
            if (checkFirst) new Thread(() => { loaded = SystemState.Read(); }) { IsBackground = true }.Start();
            else state = SystemState.Read();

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
            else if (checkFirst) ShowPage(CheckPage);
            else if (mode == "customize") { opts = FreshOptions(); ShowPage(() => CustomizePage("install")); }
            else if (mode == "done") ShowPage(() => DonePage(state.Bridge, null));
            else if (mode == "run") { opts = FreshOptions(); ShowPage(() => AddTitle(T("busy"))); Shown += delegate { PreviewRun(); }; }
            else ShowPage(MaintenancePage);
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
            if (checkTimer != null) { checkTimer.Stop(); checkTimer.Dispose(); checkTimer = null; }
            SuspendLayout();
            foreach (Control c in Controls.Cast<Control>().ToList())
                if (c != flags && c != reportBtn && c != refreshBtn) { Controls.Remove(c); c.Dispose(); }
            barLeft.Clear(); barRight.Clear(); barLinks.Clear();
            runList = null;
            reportContext = "";
            ShowIcons(false, false);
            y = Top0;
            p();
            FitPage();
            ResumeLayout();
        }

        // Window height: the fixed one, unless a page really needs more. Then the bar goes to the bottom.
        void FitPage()
        {
            bool bar = barLeft.Count + barRight.Count > 0;
            int need = y + (bar ? Theme.S(16) + BarH + Pad : Pad - Theme.S(8));
            ClientSize = new Size(W, Math.Max(H, need));
            LayoutTop();
            LayoutBar();
        }

        void ShowIcons(bool report, bool refresh)
        {
            showReport = report; showRefresh = refresh;
            reportBtn.Visible = report; refreshBtn.Visible = refresh;
            LayoutTop();
        }

        void LayoutTop()
        {
            flags.Location = new Point(W - Pad - flags.Width, Top0 + Theme.S(2));
            int x = flags.Left - Theme.S(12);
            if (showReport) { x -= reportBtn.Width; reportBtn.Location = new Point(x, Top0); x -= Theme.S(4); }
            if (showRefresh) { x -= refreshBtn.Width; refreshBtn.Location = new Point(x, Top0); }
            tips.SetToolTip(reportBtn, T("report"));
            tips.SetToolTip(refreshBtn, T("check_updates"));
        }

        // Bottom bar: right-hand buttons from the right edge inwards (the first is the rightmost), left-hand ones from the left.
        Btn BarBtn(bool right, string text, bool primary, EventHandler click)
        {
            var b = new Btn(text, primary);
            b.Width = Math.Max(Theme.S(110), TextRenderer.MeasureText(text, Theme.Font(10, true)).Width + Theme.S(36));
            b.Height = BarH;
            Controls.Add(b);
            b.Click += click;
            (right ? barRight : barLeft).Add(b);
            return b;
        }

        // Small links stacked left of the right-hand buttons.
        void BarLink(string text, Action click)
        {
            var l = new LinkBtn(text);
            Controls.Add(l);
            l.Click += delegate { click(); };
            barLinks.Add(l);
        }

        void LayoutBar()
        {
            int by = ClientSize.Height - Pad - BarH, x = W - Pad;
            foreach (var c in barRight) { x -= c.Width; c.Location = new Point(x, by); x -= Theme.S(10); }
            int ly = by + (BarH - barLinks.Count * Theme.S(19)) / 2 - Theme.S(2);
            foreach (var l in barLinks) { l.Location = new Point(x - Theme.S(6) - l.Width, ly); ly += Theme.S(19); }
            x = Pad;
            foreach (var c in barLeft) { c.Location = new Point(x, by); x += c.Width + Theme.S(10); }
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

        // Page title, top left; the icon buttons and flags sit to its right.
        Para AddTitle(string text)
        {
            var p = new Para(text) { TextFont = Theme.Font(13, true), Color = Theme.Fore };
            Controls.Add(p);
            p.SetBounds(Pad, y, Inner - Theme.S(130), 10);
            p.Fit();
            y = p.Bottom + Theme.S(16);
            return p;
        }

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

        Hero AddHero(Mark m, string title)
        {
            var h = new Hero { Mark = m, Title = title };
            Controls.Add(h);
            h.SetBounds(Pad, y - Theme.S(6), Inner - Theme.S(130), Theme.S(52));
            y = h.Bottom + Theme.S(18);
            return h;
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

        List<CheckDef> CheckDefs()
        {
            var os = Environment.OSVersion.Version;
            return new List<CheckDef>
            {
                new CheckDef(T("chk_windows"), false, null, (l, it) =>
                    l.Set(it, os.Major >= 10 ? Mark.Ok : Mark.Warn, it.Title, os.Major >= 10 && os.Build >= 22000 ? "Windows 11" : "Windows " + os)),
                new CheckDef("iCUE", true, null, (l, it) =>
                {
                    if (!state.IcueInstalled) l.Set(it, Mark.Bad, it.Title, T("chk_icue_missing"));
                    else if (state.IcueMajor >= 5) l.Set(it, Mark.Warn, it.Title, F("chk_icue5", state.IcueVersion));
                    else l.Set(it, Mark.Ok, it.Title, F(state.IcueRunning ? "chk_icue_ok" : "chk_icue_off", state.IcueVersion));
                }),
                new CheckDef(T("chk_plugin"), true, () => state.IcueInstalled, (l, it) =>
                    l.Set(it, state.AsusPlugin ? Mark.Ok : Mark.Bad, it.Title, T(state.AsusPlugin ? "chk_plugin_ok" : "chk_plugin_missing"))),
                new CheckDef(T("chk_armoury"), true, null, (l, it) =>
                {
                    if (state.ComOther != null)
                    {
                        it.Link = T("fix_apps");
                        it.LinkClick = () => Installer.OpenAsUser("ms-settings:appsfeatures");
                        l.Set(it, Mark.Bad, it.Title, T("chk_com_taken"));
                    }
                    else if (state.LightingService) l.Set(it, Mark.Warn, it.Title, T("chk_lighting_service"));
                    else l.Set(it, Mark.Ok, it.Title, T("chk_armoury_ok"));
                }),
                new CheckDef(T("chk_board"), true, null, (l, it) =>
                {
                    string board = state.BoardName.Length > 0 ? state.BoardName : T("chk_board_unknown");
                    l.Set(it, state.AuraUsb ? Mark.Ok : Mark.Warn, it.Title, F(state.AuraUsb ? "chk_board_ok" : "chk_board_none", board));
                }),
                new CheckDef(T("chk_gpu"), true, null, (l, it) =>
                {
                    var gpu = state.AsusGpu;
                    if (gpu == null) l.Set(it, Mark.Warn, it.Title, T("chk_gpu_none"));
                    else if (gpu.Known) l.Set(it, Mark.Ok, it.Title, F("chk_gpu_ok", gpu.Name));
                    else l.Set(it, Mark.Warn, it.Title, F("chk_gpu_unlisted", gpu.Name));
                }),
            };
        }

        List<string> WhatHappens(Options o)
        {
            var list = new List<string> { T("wh_admin"), F("wh_copy", Paths.InstallDir), T("wh_register") };
            var on = new List<string>();
            if (o.Motherboard && state.AuraUsb) on.Add(T("dev_board"));
            if (o.Gpu && state.AsusGpu != null && (state.AsusGpu.Known || o.GpuAllowUnlisted)) on.Add(T("dev_gpu"));
            if (on.Count > 0) list.Add(F("wh_devices", string.Join(T("and"), on.ToArray())));
            if (o.Smoothing) list.Add(T("wh_smoothing"));
            if (o.StartMenu && o.Desktop) list.Add(T("wh_links_both"));
            else if (o.StartMenu) list.Add(T("wh_startmenu"));
            else if (o.Desktop) list.Add(T("wh_desktop"));
            list.Add(T("wh_apps"));
            list.Add(T("wh_icue_restart"));
            return list;
        }

        const int CheckBusyMs = 380, CheckPauseMs = 90;

        // The lines appear one after another: title with a spinner, then the result. Three lines are visible,
        // the list scrolls so the newest is at the bottom. "Here's what will happen" and the buttons come last.
        void CheckPage()
        {
            AddTitle(T("setup_title"));
            var list = new RowList();
            Controls.Add(list);
            list.SetBounds(Pad, y, Inner, RowList.HeightFor(3));
            y = checkRestY = list.Bottom + Theme.S(20);
            var defs = CheckDefs();

            if (checkShown)   // language switched: no second round of spinners
            {
                foreach (var d in defs)
                    if (d.Include == null || d.Include()) d.Resolve(list, list.Add(Mark.Busy, d.Title, ""));
                CheckRest();
                return;
            }

            int next = 0;
            RowList.Item cur = null;
            CheckDef curDef = null;
            var clock = Stopwatch.StartNew();
            checkTimer = new System.Windows.Forms.Timer { Interval = 30 };
            checkTimer.Tick += delegate
            {
                if (state == null && loaded != null) { state = loaded; if (opts == null) opts = FreshOptions(); }
                if (cur != null)
                {
                    if (clock.ElapsedMilliseconds < CheckBusyMs || (curDef.NeedsState && state == null)) return;
                    curDef.Resolve(list, cur);
                    cur = null;
                    clock.Restart();
                    return;
                }
                if (clock.ElapsedMilliseconds < CheckPauseMs) return;
                while (next < defs.Count)
                {
                    var d = defs[next];
                    if (d.Include != null && state == null) return;   // not known yet whether this line applies
                    next++;
                    if (d.Include == null || d.Include())
                    {
                        cur = list.Add(Mark.Busy, d.Title, "");
                        curDef = d;
                        clock.Restart();
                        return;
                    }
                }
                checkTimer.Stop();
                checkShown = true;
                CheckRest();
            };
            checkTimer.Start();
        }

        void CheckRest()
        {
            SuspendLayout();
            y = checkRestY;
            if (Blocked)
            {
                string why = !state.IcueInstalled ? "blocked_icue" : !state.AsusPlugin ? "blocked_plugin" : state.ComOther != null ? "blocked_com" : "blocked_hw";
                AddPara(T(why), Theme.Font(10, true), Theme.Bad, Theme.S(8));
                reportContext = "Setup check: " + why;
                ShowIcons(true, false);
                BarBtn(true, T("close"), true, delegate { Close(); });
            }
            else
            {
                AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(4));
                foreach (string line in WhatHappens(opts)) AddPara("•  " + line, Theme.Font(9.5f, false), Theme.Muted, Theme.S(2));
                BarBtn(true, T("quick"), true, delegate { Go("install", opts, false); });
                BarBtn(false, T("customize"), false, delegate { ShowPage(() => CustomizePage("install")); });
            }
            FitPage();
            ResumeLayout();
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
            AddOption(T("opt_desktop"), T("opt_desktop_hint"), opts.Desktop, on => opts.Desktop = on);
            AddHint(T("admin_note"));
            BarBtn(true, T(runMode == "change" ? "btn_apply" : "btn_setup"), true, delegate { Go(runMode, opts, false); });
            BarBtn(false, T("back"), false, delegate { ShowPage(runMode == "change" ? (Action)MaintenancePage : CheckPage); });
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
            bool newer = installed == null || Paths.Version > installed;
            ShowIcons(false, true);

            // The line under the status explains whichever button the mouse is on.
            string info = F("maint_detail", installed != null ? Paths.Format(installed) : "?") + (legacy ? " " + T("maint_legacy") : "");
            y += Theme.S(6);
            var font = Theme.Font(9.5f, false);
            var texts = new[] { info, T("change_desc"), T(newer ? "update_desc" : "repair_desc"), T("remove_desc") };
            var explain = new Para(info) { TextFont = font, Color = Theme.Muted };
            Controls.Add(explain);
            explain.SetBounds(Pad, y, Inner, texts.Max(t => Theme.TextHeight(t, font, Inner)) + Theme.S(2));
            y = explain.Bottom + Theme.S(16);
            Action<Control, string> explains = (c, text) =>
            {
                c.MouseEnter += delegate { explain.Text = text; explain.Color = Theme.Fore; explain.Invalidate(); };
                c.MouseLeave += delegate { explain.Text = info; explain.Color = Theme.Muted; explain.Invalidate(); };
            };

            int half = (Inner - Theme.S(10)) / 2, bh = Theme.S(44);
            var change = new Btn(T("change"), false);
            var act = newer ? new Btn(F("update_to", Paths.VersionText), true) : new Btn(T("repair"), false);
            Controls.Add(change); Controls.Add(act);
            change.SetBounds(Pad, y, half, bh);
            act.SetBounds(Pad + half + Theme.S(10), y, Inner - half - Theme.S(10), bh);
            change.Click += delegate { opts = Options.Load(); ShowPage(() => CustomizePage("change")); };
            act.Click += delegate { Go(newer ? "update" : "repair", Options.Load(), false); };
            explains(change, texts[1]);
            explains(act, texts[2]);
            y += bh + Theme.S(8);

            var remove = BarBtn(false, T("remove"), false, delegate { ShowPage(RemovePage); });
            remove.Danger = true;
            explains(remove, texts[3]);
            BarBtn(true, T("open_icue"), !newer, delegate { OpenIcue(); });
            BarBtn(true, T("close"), false, delegate { Close(); });
            BarLink(T("report"), () => Online.ReportProblem(""));
            BarLink(T("open_folder"), () => Installer.OpenAsUser(Paths.DataDir));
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
            refreshBtn.Spinning = true;
            new Thread(() =>
            {
                Release r = null;
                Exception err = null;
                try { r = Online.Latest(); } catch (Exception e) { err = e; }
                ui.Post(_ =>
                {
                    Cursor = Cursors.Default;
                    refreshBtn.Spinning = false;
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
            // Every line keeps room for one detail line, so the list doesn't jump. It fills the page down to the
            // button bar and scrolls to the step that is running.
            ShowPage(() =>
            {
                AddTitle(T(titleKey));
                runList = new RowList();
                Controls.Add(runList);
                runList.SetBounds(Pad, y, Inner, BarTop - Theme.S(16) - y);
                foreach (var s in steps) s.Row = runList.Add(Mark.Pending, T(s.Key), " ", false);
                y = runList.Bottom;
            });
            var list = runList;
            Action<Step, Mark, string> set = (st, m, d) => list.Set(st.Row, m, T(st.Key), string.IsNullOrEmpty(d) ? " " : d);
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

        // The red sentence goes under the step list (which gets shorter), the buttons into the bar.
        void FailedButtons(string context)
        {
            var p = new Para(T("failed")) { TextFont = Theme.Font(10, true), Color = Theme.Bad };
            Controls.Add(p);
            p.SetBounds(Pad, 0, Inner, 10);
            p.Fit();
            runList.Height = Math.Max(Theme.S(60), runList.Height - p.Height - Theme.S(12));
            p.Top = runList.Bottom + Theme.S(12);
            y = p.Bottom;
            BarBtn(true, T("report"), true, delegate { Online.ReportProblem(context); });
            BarBtn(false, T("close"), false, delegate { Close(); });
            FitPage();
            var bad = runList.Items.LastOrDefault(i => i.Mark == Mark.Bad);
            if (bad != null) runList.Reveal(bad);
        }

        // --page run: walks through the install steps without changing anything (for screenshots and the demo).
        void PreviewRun()
        {
            var b = state.Bridge;
            var keys = new[] { "step_backup", "step_stop_icue", "step_copy", "step_register", "step_config", "step_links", "step_apps", "step_start_icue", "step_verify" };
            var details = new[] { "config-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".bak", "", Paths.InstallDir, Paths.ProgId, Paths.ConfigFile,
                                  T("link_startmenu") + " · " + T("link_desktop"), "", "", string.Join(" · ", b.Devices.Select(DeviceDetail).ToArray()) };
            var steps = keys.Select((k, i) => new Step(k, sub =>
            {
                // the same live lines as a real run: closing iCUE, then waiting for iCUE to load the bridge
                if (k == "step_stop_icue") { sub("iCUEDevicePluginHost"); Thread.Sleep(900); }
                else if (k == "step_verify")
                    for (int s = 0; s < 5; s++) { sub(F(s < 3 ? "verify_wait" : "verify_devices", s)); Thread.Sleep(1000); }
                else Thread.Sleep(450);
                return details[i];
            })).ToList();
            RunSteps("working", steps, error => ShowPage(() => DonePage(b, null)));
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
                new Step("step_links", sub => Installer.SetShortcuts(o)),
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
                y += Theme.S(6);
                AddPara(T("done_detail"), Theme.Font(10, false), Theme.Fore, Theme.S(8));
            }
            else
            {
                AddHero(Mark.Warn, T("done_check_title"));
                AddPara(problem, Theme.Font(10, false), Theme.Warn, Theme.S(8));
            }
            AddHint(T("done_later"));
            reportContext = problem != null ? "Setup check: " + problem : "";
            ShowIcons(true, false);
            BarBtn(true, T("finish"), true, delegate { Close(); });
            BarBtn(true, T("open_icue"), false, delegate { OpenIcue(); Close(); });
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
            BarBtn(true, T("remove"), true, delegate { Go("remove", Options.Load(), deleteData); }).Danger = true;
            BarBtn(false, mode == "remove" ? T("close") : T("back"), false, delegate { if (mode == "remove") Close(); else ShowPage(MaintenancePage); });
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
                    BarBtn(true, T("close"), true, delegate { Close(); });
                });
            });
        }
    }
}
