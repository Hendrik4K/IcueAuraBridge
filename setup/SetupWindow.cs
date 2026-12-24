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
    // Big mark with a title, for the finish pages.
    class Hero : DrawnControl
    {
        public Mark Mark;
        public string Title = "";
        public Hero() { Height = Theme.S(44); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            Art.DrawMark(g, new RectangleF(0, Theme.S(6), Theme.S(30), Theme.S(30)), Mark, 0);
            TextRenderer.DrawText(g, Title, Theme.Display(18), new Point(Theme.S(42), Theme.S(4)), Theme.Fore, TextFormatFlags.NoPadding);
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

    // The guided setup as a Windows 11 wizard (Inno Setup style): welcome, check, setup type, customize, install, finish.
    // Started again (or from the start menu / desktop icon) it shows the status and offers change, repair/update, remove.
    // The pages run as the normal user; the actual work runs in an elevated copy (job != null).
    // Layout: welcome and finish pages have the picture column on the left; inner pages a header band with title,
    // sentence and logo. At the bottom a grey footer: flags and small icons on the left, < Back / Next > / Cancel on the right.
    class SetupWindow : Form
    {
        readonly Flags flags = new Flags();
        readonly IconBtn reportBtn = new IconBtn("report"), refreshBtn = new IconBtn("refresh");
        readonly ToolTip tips = new ToolTip();
        readonly List<Control> barRight = new List<Control>(), barLeft = new List<Control>(), barLinks = new List<Control>();
        readonly string mode;     // null = normal start, "remove" = Apps "Uninstall", or a page name from --page
        readonly string job;      // install, repair, change, update, remove: run straight away (elevated copy)
        readonly bool wipeArg;
        SystemState state;
        volatile SystemState loaded;   // the check page reads the system in the background
        Options opts;
        Action page;
        bool working, showFlags, langPicked, deleteData, checkShown, showReport, showRefresh, quickChosen = true;
        string reportContext = "";
        System.Windows.Forms.Timer checkTimer;
        RowList runList;
        SidePanel side;
        Btn nextBtn;
        int y, cx, cw, checkRestY;

        int W { get { return Theme.S(600); } }
        int H { get { return Theme.S(484); } }        // fixed height, so the window doesn't jump between pages
        int HeaderH { get { return Theme.S(64); } }
        int FootH { get { return Theme.S(54); } }
        int SideW { get { return Theme.S(164); } }
        int ContentBottom { get { return H - FootH - Theme.S(18); } }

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
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            foreach (Control c in new Control[] { flags, reportBtn, refreshBtn }) { c.BackColor = Theme.Footer; Controls.Add(c); }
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

            bool wizard = job == null && (mode == "welcome" || mode == "check" || (mode == null && !Installer.IsInstalled));
            if (wizard) new Thread(() => { loaded = SystemState.Read(); }) { IsBackground = true }.Start();
            else state = SystemState.Read();

            if (job != null)
            {
                opts = jobOptions;
                langPicked = true;
                ShowPage(() => Header(T("busy"), ""));
                Shown += delegate
                {
                    if (job == "remove") RunRemove(wipeArg);
                    else RunInstall(opts, job);
                };
            }
            else if (mode == "remove") ShowPage(RemovePage);
            else if (mode == "check") ShowPage(CheckPage);
            else if (wizard) ShowPage(WelcomePage);
            else if (mode == "choose") { opts = FreshOptions(); checkShown = true; ShowPage(ChoosePage); }
            else if (mode == "customize") { opts = FreshOptions(); ShowPage(() => CustomizePage("install")); }
            else if (mode == "done") ShowPage(() => DonePage(state.Bridge, null));
            else if (mode == "run") { opts = FreshOptions(); ShowPage(() => Header(T("busy"), "")); Shown += delegate { PreviewRun(); }; }
            else ShowPage(MaintenancePage);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }

        // The grey footer with a line above it.
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int fy = ClientSize.Height - FootH;
            using (var b = new SolidBrush(Theme.Footer)) e.Graphics.FillRectangle(b, 0, fy, ClientSize.Width, FootH);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, fy, ClientSize.Width, fy);
        }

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
            barRight.Clear(); barLeft.Clear(); barLinks.Clear();
            showFlags = false;
            runList = null; side = null; nextBtn = null;
            reportContext = "";
            ShowIcons(false, false);
            cx = Theme.S(32); cw = W - 2 * cx; y = Theme.S(24);
            p();
            FitPage();
            ResumeLayout();
            Invalidate();
            if (nextBtn != null && nextBtn.Enabled) nextBtn.Focus();
        }

        // Inner page: header band with title, sentence and logo.
        void Header(string title, string sub)
        {
            var h = new HeaderBand { Title = title, Sub = sub };
            Controls.Add(h);
            h.SetBounds(0, 0, W, HeaderH);
            cx = Theme.S(32); cw = W - 2 * cx;
            y = HeaderH + Theme.S(18);
        }

        // Welcome or finish page: picture column on the left, text on the right.
        void Side()
        {
            side = new SidePanel();
            Controls.Add(side);
            side.SetBounds(0, 0, SideW, H - FootH);
            cx = SideW + Theme.S(26); cw = W - cx - Theme.S(26);
            y = Theme.S(30);
        }

        // Window height: the fixed one, unless a page really needs more.
        void FitPage()
        {
            int need = y + Theme.S(18) + FootH;
            ClientSize = new Size(W, Math.Max(H, need));
            if (side != null) side.Height = ClientSize.Height - FootH;
            LayoutFooter();
        }

        void ShowIcons(bool report, bool refresh)
        {
            showReport = report; showRefresh = refresh;
            reportBtn.Visible = report; refreshBtn.Visible = refresh;
            LayoutFooter();
        }

        // Footer. Right: the main buttons, the first one added sits in the corner. Left: on a first page the flags,
        // otherwise "Cancel"; then icon buttons and links. On pages with the picture column the left group sits centred below it.
        void LayoutFooter()
        {
            int fy = ClientSize.Height - FootH;
            flags.Visible = showFlags;
            var left = new List<Control>();
            if (showFlags) left.Add(flags);
            left.AddRange(barLeft);
            if (showReport) left.Add(reportBtn);
            if (showRefresh) left.Add(refreshBtn);
            left.AddRange(barLinks);
            int gap = Theme.S(10), total = left.Sum(c => c.Width) + gap * Math.Max(0, left.Count - 1);
            int x = side != null ? Math.Max(Theme.S(8), (SideW - total) / 2) : Theme.S(16);
            foreach (var c in left) { c.Location = new Point(x, fy + (FootH - c.Height) / 2); x = c.Right + gap; }
            tips.SetToolTip(reportBtn, T("report"));
            tips.SetToolTip(refreshBtn, T("check_updates"));
            int bx = W - Theme.S(16);
            foreach (var c in barRight)
            {
                bx -= c.Width;
                c.Location = new Point(bx, fy + (FootH - c.Height) / 2);
                bx -= Theme.S(8);
            }
        }

        Btn BarBtn(string text, bool primary, Action click, bool left = false)
        {
            var b = new Btn(text, primary) { BackColor = Theme.Footer };
            b.Width = Math.Max(Theme.S(92), TextRenderer.MeasureText(text, Theme.Font(9.5f, false)).Width + Theme.S(28));
            Controls.Add(b);
            b.Click += delegate { click(); };
            (left ? barLeft : barRight).Add(b);
            return b;
        }

        void BarLink(string text, Action click)
        {
            var l = new LinkBtn(text) { BackColor = Theme.Footer };
            Controls.Add(l);
            l.Click += delegate { click(); };
            barLinks.Add(l);
        }

        void ClearBar()
        {
            foreach (var c in barRight.Concat(barLeft)) { Controls.Remove(c); c.Dispose(); }
            barRight.Clear(); barLeft.Clear();
        }

        // The wizard buttons. First page (back == null): [Cancel] [Next >] in the corner.
        // Later pages: [Cancel] left, [< Back] [Next >] in the corner. cancel == null leaves out Cancel.
        // The flags are only on the welcome page; after that the left side is free for Cancel, icons and links.
        Btn Nav(Action back, string nextText, Action next, string cancel)
        {
            nextBtn = BarBtn(nextText, true, next);
            if (back != null) BarBtn(T("back_btn"), false, back);
            if (cancel != null) BarBtn(cancel, false, () => Close(), back != null);
            return nextBtn;
        }

        Para AddPara(string text, Font font, Color color, int gapAfter)
        {
            var p = new Para(text) { TextFont = font, Color = color };
            Controls.Add(p);
            p.SetBounds(cx, y, cw, 10);
            p.Fit();
            y = p.Bottom + gapAfter;
            return p;
        }

        void AddHint(string text) { AddPara(text, Theme.Font(9, false), Theme.Muted, Theme.S(8)); }

        // A blue line at the bottom of the page, right above the buttons: something is about to happen (admin prompt).
        void AddBottomNote(string text)
        {
            var p = new Para(text) { TextFont = Theme.Font(9, false), Color = Theme.Accent };
            Controls.Add(p);
            p.SetBounds(cx, 0, cw, 10);
            p.Fit();
            p.Top = Math.Max(y, H - FootH - Theme.S(18) - p.Height);
            y = p.Bottom;
        }

        void AddBullets(IEnumerable<string> lines)
        {
            foreach (string line in lines) AddPara("•  " + line, Theme.Font(9.5f, false), Theme.Muted, Theme.S(3));
        }

        StatusRow AddRow(Mark m, string title, string detail)
        {
            var r = new StatusRow();
            Controls.Add(r);
            r.SetBounds(cx, y, cw, 10);
            r.Set(m, title, detail);
            y = r.Bottom + Theme.S(4);
            return r;
        }

        Hero AddHero(Mark m, string title)
        {
            var h = new Hero { Mark = m, Title = title };
            Controls.Add(h);
            h.SetBounds(cx, y, cw, Theme.S(44));
            y = h.Bottom + Theme.S(14);
            return h;
        }

        Tick AddTick(int left, int width, string label, string hint, bool on, Action<bool> changed)
        {
            var t = new Tick(label, hint, on);
            Controls.Add(t);
            t.SetBounds(left, y, width, 10);
            t.Fit();
            t.Toggled += changed;
            y = t.Bottom + Theme.S(10);
            return t;
        }

        Choice AddChoice(List<Choice> group, string title, string desc, bool selected, Action picked)
        {
            var c = new Choice(title, desc) { Group = group, Selected = selected };
            group.Add(c);
            Controls.Add(c);
            c.SetBounds(cx, y, cw, 10);
            c.Fit();
            c.Picked += delegate { picked(); };
            y = c.Bottom + Theme.S(8);
            return c;
        }

        // ---------- 1. welcome ----------

        void WelcomePage()
        {
            Side();
            AddPara(T("welcome_title"), Theme.Display(15), Theme.Fore, Theme.S(18));
            AddPara(T("welcome_text"), Theme.Font(10, false), Theme.Fore, Theme.S(10));
            AddPara(T("welcome_text2"), Theme.Font(10, false), Theme.Fore, Theme.S(10));
            AddPara(T("welcome_next"), Theme.Font(10, false), Theme.Muted, Theme.S(10));
            Nav(null, T("next"), () => ShowPage(CheckPage), T("cancel"));
            showFlags = true;
        }

        // ---------- 2. check ----------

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

        // The lines appear one after another: title with a spinner, then the result. "Next" works once all are done.
        void CheckPage()
        {
            Header(T("check_title"), T("check_sub"));
            var list = new RowList();
            Controls.Add(list);
            list.SetBounds(cx, y, cw, Math.Min(RowList.HeightFor(6), ContentBottom - y));
            checkRestY = list.Bottom + Theme.S(12);
            y = list.Bottom;
            Nav(() => ShowPage(WelcomePage), T("next"), () => ShowPage(ChoosePage), T("cancel")).Enabled = false;
            var defs = CheckDefs();

            if (checkShown)   // language switched or back from the next page: no second round of spinners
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
            if (opts == null) opts = FreshOptions();
            if (Blocked)
            {
                SuspendLayout();
                y = checkRestY;
                string why = !state.IcueInstalled ? "blocked_icue" : !state.AsusPlugin ? "blocked_plugin" : state.ComOther != null ? "blocked_com" : "blocked_hw";
                AddPara(T(why), Theme.Font(10, true), Theme.Bad, Theme.S(8));
                reportContext = "Setup check: " + why;
                ShowIcons(true, false);
                FitPage();
                ResumeLayout();
                return;
            }
            nextBtn.Enabled = true;
            nextBtn.Focus();
        }

        // ---------- 3. setup type: quick or customize ----------

        void ChoosePage()
        {
            Header(T("choose_title"), T("choose_sub"));
            var group = new List<Choice>();
            AddChoice(group, T("quick"), T("quick_desc"), quickChosen, () => { quickChosen = true; ShowPage(ChoosePage); });
            AddChoice(group, T("customize"), T("customize_desc"), !quickChosen, () => { quickChosen = false; ShowPage(ChoosePage); });
            if (quickChosen)
            {
                y += Theme.S(6);
                AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(5));
                AddBullets(WhatHappens(opts));
            }
            Nav(() => ShowPage(CheckPage), quickChosen ? T("install") : T("next"),
                () => { if (quickChosen) Go("install", opts, false); else ShowPage(() => CustomizePage("install")); }, T("cancel"));
        }

        // ---------- 4. customize (also "Change") ----------

        void CustomizePage(string runMode)
        {
            Header(runMode == "change" ? T("change") : T("customize"), T("customize_sub"));
            var argb = new List<Stepper>();
            int indent = cx + Theme.S(28), inner = cw - Theme.S(28);

            string board = state.AuraUsb ? (state.BoardName.Length > 0 ? state.BoardName : T("chk_board_unknown")) : T("opt_board_none");
            bool argbShown = state.AuraUsb || opts.Argb.Count > 0;
            int stepW = new Stepper().Width, boardTop = y;
            var boardTick = AddTick(cx, argbShown ? cw - stepW - Theme.S(12) : cw, T("opt_board"), board, opts.Motherboard, on =>
            {
                opts.Motherboard = on;
                foreach (var s in argb) s.Enabled = on;
            });

            // ARGB header 1: the LED counter sits to the right of the mainboard line, its name and a short hint below.
            // Further headers (rare) get a line each with the counter on the right.
            if (argbShown)
            {
                y -= Theme.S(4);
                int headers = Math.Max(1, Math.Max(state.Bridge.ArgbHeaders, opts.Argb.Count > 0 ? opts.Argb.Keys.Max() : 0));
                for (int h = 1; h <= headers; h++)
                {
                    int header = h;
                    var st = new Stepper { Value = opts.ArgbLeds(h), Unit = "LEDs", Enabled = opts.Motherboard };
                    Controls.Add(st);
                    st.Changed += delegate { opts.Argb[header] = st.Value; };
                    argb.Add(st);
                    var lab = new Para(F("opt_argb", h)) { TextFont = Theme.Font(9.5f, false), Color = Theme.Fore };
                    Controls.Add(lab);
                    lab.SetBounds(indent, 0, Theme.S(140), 10);
                    lab.Fit();
                    lab.Width = TextRenderer.MeasureText(lab.Text, lab.TextFont).Width + Theme.S(2);
                    if (h == 1)
                    {
                        st.Location = new Point(cx + cw - st.Width, boardTop + Math.Max(0, (boardTick.Height - st.Height) / 2));
                        lab.Top = y;
                        var hint = new Para(T("opt_argb_hint")) { TextFont = Theme.Font(9, false) };
                        Controls.Add(hint);
                        int hx = lab.Right + Theme.S(10);
                        hint.SetBounds(hx, y + Theme.S(1), cx + cw - hx, 10);
                        hint.Fit();
                        y = Math.Max(lab.Bottom, hint.Bottom) + Theme.S(4);
                    }
                    else
                    {
                        st.Location = new Point(cx + cw - st.Width, y);
                        lab.Top = y + (st.Height - lab.Height) / 2;
                        y = st.Bottom + Theme.S(4);
                    }
                }
                y += Theme.S(8);
            }

            var gpu = state.AsusGpu;
            AddTick(cx, cw, T("opt_gpu"), gpu != null ? gpu.Name : T("chk_gpu_none"), opts.Gpu, on => opts.Gpu = on);
            if (gpu != null && !gpu.Known)
                AddTick(indent, inner, T("opt_unlisted"), T("opt_unlisted_hint"), opts.GpuAllowUnlisted, on => opts.GpuAllowUnlisted = on);
            AddTick(cx, cw, T("opt_smoothing"), T("opt_smoothing_hint"), opts.Smoothing, on => opts.Smoothing = on);

            AddTick(cx, cw, T("opt_desktop"), null, opts.Desktop, on => opts.Desktop = on);
            AddTick(cx, cw, T("opt_startmenu"), null, opts.StartMenu, on => opts.StartMenu = on);
            y += Theme.S(2);

            AddBottomNote(T("admin_note"));
            Nav(() => ShowPage(runMode == "change" ? (Action)MaintenancePage : ChoosePage),
                T(runMode == "change" ? "btn_apply" : "install"), () => Go(runMode, opts, false), T("cancel"));
        }

        // ---------- later: status, change, repair/update, remove ----------

        void MaintenancePage()
        {
            var installed = Installer.InstalledVersion;
            bool legacy = !File.Exists(Paths.InstalledExe);
            bool newer = installed == null || Paths.Version > installed;
            Header(T("maint_title"), F("maint_detail", installed != null ? Paths.Format(installed) : "?"));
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
            if (legacy) AddHint(T("maint_legacy"));

            y += Theme.S(6);
            AddPara(T("maint_ask"), Theme.Font(10, true), Theme.Fore, Theme.S(8));
            string pick = newer ? "update" : "change";
            var group = new List<Choice>();
            AddChoice(group, T("change"), T("change_desc"), pick == "change", () => pick = "change");
            AddChoice(group, newer ? F("update_to", Paths.VersionText) : T("repair"), T(newer ? "update_desc" : "repair_desc"), pick == "update",
                      () => pick = newer ? "update" : "repair");
            AddChoice(group, T("remove"), T("remove_desc"), false, () => pick = "remove");
            if (!newer && pick == "update") pick = "change";

            ShowIcons(false, true);
            BarLink(T("open_icue"), OpenIcue);
            BarLink(T("open_folder"), () => Installer.OpenAsUser(Paths.DataDir));
            Nav(null, T("next"), () =>
            {
                if (pick == "change") { opts = Options.Load(); ShowPage(() => CustomizePage("change")); }
                else if (pick == "remove") ShowPage(RemovePage);
                else Go(pick, Options.Load(), false);
            }, T("close"));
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

        // ---------- 5. install ----------

        void RunSteps(string titleKey, List<Step> steps, Action<Exception> finished)
        {
            working = true;
            ProgressLine bar = null;
            // A thin progress bar, below it every step with a check. Each line keeps room for one detail line,
            // so the list doesn't jump; it scrolls to the step that is running.
            ShowPage(() =>
            {
                Header(T(titleKey), T(titleKey + "_sub"));
                bar = new ProgressLine();
                Controls.Add(bar);
                bar.SetBounds(cx, y, cw, Theme.S(4));
                y = bar.Bottom + Theme.S(16);
                runList = new RowList();
                Controls.Add(runList);
                runList.SetBounds(cx, y, cw, ContentBottom - y);
                foreach (var s in steps) s.Row = runList.Add(Mark.Pending, T(s.Key), " ", false);
                y = runList.Bottom;
                Nav(() => { }, T("next"), () => { }, T("cancel"));
                foreach (var c in barRight.Concat(barLeft)) c.Enabled = false;
            });
            var list = runList;
            Action<Step, Mark, string> set = (st, m, d) => list.Set(st.Row, m, T(st.Key), string.IsNullOrEmpty(d) ? " " : d);
            var ui = SynchronizationContext.Current;
            new Thread(() =>
            {
                Exception error = null;
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    float done = (float)i / steps.Count;
                    ui.Send(_ => { set(step, Mark.Busy, ""); bar.Value = done + 0.3f / steps.Count; }, null);
                    Log.Write("Setup step: " + step.Key);
                    try
                    {
                        string detail = step.Run(sub => ui.Post(_ => set(step, Mark.Busy, sub + " …"), null)) ?? "";
                        bool note = detail.StartsWith("!");
                        if (note) detail = detail.Substring(1);
                        float now = (float)(i + 1) / steps.Count;
                        ui.Send(_ => { set(step, note ? Mark.Warn : Mark.Ok, detail); bar.Value = now; }, null);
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

        // The red sentence goes under the step list (which gets shorter), "Report a problem" and "Close" into the footer.
        void FailedButtons(string context)
        {
            var p = new Para(T("failed")) { TextFont = Theme.Font(10, true), Color = Theme.Bad };
            Controls.Add(p);
            p.SetBounds(cx, 0, cw, 10);
            p.Fit();
            runList.Height = Math.Max(Theme.S(60), runList.Height - p.Height - Theme.S(12));
            p.Top = runList.Bottom + Theme.S(12);
            y = p.Bottom;
            ClearBar();
            BarBtn(T("report"), true, () => Online.ReportProblem(context));
            BarBtn(T("close"), false, () => Close(), true);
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

        // ---------- 6. finish ----------

        void DonePage(BridgeStatus after, string problem)
        {
            Side();
            if (problem == null)
            {
                AddHero(Mark.Ok, T("running"));
                foreach (string d in after.Devices) AddRow(Mark.Ok, DeviceTitle(d), DeviceDetail(d));
                y += Theme.S(8);
                AddPara(T("done_detail"), Theme.Font(10, false), Theme.Fore, Theme.S(8));
            }
            else
            {
                AddHero(Mark.Warn, T("done_check_title"));
                AddPara(problem, Theme.Font(10, false), Theme.Warn, Theme.S(8));
            }
            AddHint(T("done_later"));
            Tick open = null;
            if (state.IcueExe != null)
            {
                y += Theme.S(6);
                open = AddTick(cx, cw, T("open_icue"), null, true, on => { });
            }
            reportContext = problem != null ? "Setup check: " + problem : "";
            ShowIcons(true, false);
            Nav(null, T("finish"), () => { if (open != null && open.On) OpenIcue(); Close(); }, null);
        }

        // ---------- remove ----------

        void RemovePage()
        {
            Header(T("remove"), T("remove_sub"));
            AddPara(T("what_happens"), Theme.Font(10, true), Theme.Fore, Theme.S(5));
            AddBullets(new[] { "rm_icue", "rm_register", "rm_files", "rm_icue_start" }.Select(T));
            y += Theme.S(14);
            AddTick(cx, cw, T("delete_settings"), F("delete_settings_hint", Paths.DataDir), deleteData, on => deleteData = on);
            AddBottomNote(T("admin_note"));
            Nav(mode == "remove" ? null : (Action)(() => ShowPage(MaintenancePage)), T("remove"),
                () => Go("remove", Options.Load(), deleteData), T("cancel"));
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
                    Side();
                    AddHero(Mark.Ok, T("removed"));
                    AddPara(T("removed_detail"), Theme.Font(10, false), Theme.Fore, Theme.S(8));
                    if (!wipe) AddPara(F("removed_kept", Paths.DataDir), Theme.Font(9, false), Theme.Muted, Theme.S(8));
                    if (!complete) AddPara(T("reboot_note"), Theme.Font(9, false), Theme.Warn, Theme.S(8));
                    Nav(null, T("finish"), () => Close(), null);
                });
            });
        }
    }
}
