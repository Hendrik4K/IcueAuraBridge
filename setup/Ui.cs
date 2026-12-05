using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IcueAuraBridge.Setup
{
    // Dark with a yellow accent, like CapellixQuiet. No vendor logos, fonts or product pictures.
    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(16, 17, 19);
        public static readonly Color Card = Color.FromArgb(27, 28, 32);
        public static readonly Color CardHi = Color.FromArgb(38, 40, 46);
        public static readonly Color Line = Color.FromArgb(48, 51, 58);
        public static readonly Color Fore = Color.FromArgb(236, 236, 236);
        public static readonly Color Muted = Color.FromArgb(160, 165, 173);
        public static readonly Color Accent = Color.FromArgb(255, 204, 0);
        public static readonly Color AccentHi = Color.FromArgb(255, 220, 70);
        public static readonly Color OnAccent = Color.FromArgb(18, 18, 18);
        public static readonly Color Ok = Color.FromArgb(76, 217, 100);
        public static readonly Color Warn = Color.FromArgb(255, 176, 32);
        public static readonly Color Bad = Color.FromArgb(255, 92, 92);
        public static readonly Color Danger = Color.FromArgb(206, 58, 58);
        public static readonly Color DangerHi = Color.FromArgb(228, 76, 76);

        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font Font(float size, bool bold)
        {
            string key = size + "|" + bold;
            Font f;
            if (!fonts.TryGetValue(key, out f))
                fonts[key] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size, FontStyle.Regular, GraphicsUnit.Point);
            return f;
        }

        public static void Init()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static void DarkTitle(Form f)
        {
            try { int on = 1; DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch { }
        }

        public static int TextHeight(string text, Font font, int width)
        {
            return TextRenderer.MeasureText(text ?? "", font, new Size(width, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
        }
    }

    enum Mark { None, Ok, Warn, Bad, Busy, Pending }

    // Pictures: the app icon (logo.ico, embedded by build.ps1), drawn status marks, flags.
    static class Art
    {
        public static Icon MakeIcon(int size)
        {
            using (var s = typeof(Art).Assembly.GetManifestResourceStream("logo.ico"))
                return s == null ? SystemIcons.Application : new Icon(s, size, size);
        }

        public static void DrawMark(Graphics g, RectangleF r, Mark m, float spin)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (m == Mark.None) return;
            if (m == Mark.Pending)
            {
                using (var pen = new Pen(Theme.Line, Math.Max(1.5f, r.Width / 10))) g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                return;
            }
            if (m == Mark.Busy)
            {
                using (var pen = new Pen(Theme.Accent, Math.Max(2f, r.Width / 8)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4, spin, 270);
                return;
            }
            Color c = m == Mark.Ok ? Theme.Ok : m == Mark.Warn ? Theme.Warn : Theme.Bad;
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
            using (var pen = new Pen(Theme.Bg, Math.Max(1.8f, r.Width / 8)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float x = r.X, y = r.Y, w = r.Width;
                if (m == Mark.Ok) g.DrawLines(pen, new[] { new PointF(x + w * .28f, y + w * .52f), new PointF(x + w * .44f, y + w * .68f), new PointF(x + w * .73f, y + w * .35f) });
                else if (m == Mark.Warn)
                {
                    g.DrawLine(pen, x + w / 2, y + w * .26f, x + w / 2, y + w * .58f);
                    g.DrawLine(pen, x + w / 2, y + w * .74f, x + w / 2, y + w * .75f);
                }
                else
                {
                    g.DrawLine(pen, x + w * .33f, y + w * .33f, x + w * .67f, y + w * .67f);
                    g.DrawLine(pen, x + w * .67f, y + w * .33f, x + w * .33f, y + w * .67f);
                }
            }
        }

        public static void Flag(Graphics g, Rectangle r, string lang)
        {
            g.SmoothingMode = SmoothingMode.None;
            if (lang == "de")
            {
                int h = r.Height / 3;
                g.FillRectangle(Brushes.Black, r.X, r.Y, r.Width, h);
                using (var red = new SolidBrush(Color.FromArgb(221, 0, 0))) g.FillRectangle(red, r.X, r.Y + h, r.Width, h);
                using (var gold = new SolidBrush(Color.FromArgb(255, 206, 0))) g.FillRectangle(gold, r.X, r.Y + 2 * h, r.Width, r.Height - 2 * h);
                return;
            }
            var state = g.Save();
            g.SetClip(r);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var blue = new SolidBrush(Color.FromArgb(1, 33, 105))) g.FillRectangle(blue, r);
            float t = r.Height / 5f;
            using (var white = new Pen(Color.White, t * 1.2f))
            {
                g.DrawLine(white, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(white, r.Right, r.Top, r.Left, r.Bottom);
            }
            using (var red = new Pen(Color.FromArgb(200, 16, 46), t * 0.45f))
            {
                g.DrawLine(red, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(red, r.Right, r.Top, r.Left, r.Bottom);
            }
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            g.FillRectangle(Brushes.White, cx - t, r.Top, 2 * t, r.Height);
            g.FillRectangle(Brushes.White, r.Left, cy - t, r.Width, 2 * t);
            using (var red = new SolidBrush(Color.FromArgb(200, 16, 46)))
            {
                g.FillRectangle(red, cx - t * 0.6f, r.Top, 1.2f * t, r.Height);
                g.FillRectangle(red, r.Left, cy - t * 0.6f, r.Width, 1.2f * t);
            }
            g.Restore(state);
        }
    }

    // Base for owner-drawn controls on the dark background.
    class DrawnControl : Control
    {
        protected bool hover, down;
        public DrawnControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            ForeColor = Theme.Fore;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected Color ParentBack { get { return Parent != null ? Parent.BackColor : Theme.Bg; } }
    }

    class Btn : DrawnControl
    {
        public bool Primary;
        public bool Danger;  // red, for "Remove"
        public Btn(string text, bool primary)
        {
            Text = text; Primary = primary; Cursor = Cursors.Hand; TabStop = true;
            Height = Theme.S(40);
        }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
            base.OnKeyUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? Theme.Card : Danger ? (hover && !down ? Theme.DangerHi : Theme.Danger)
                : Primary ? (down ? Theme.Accent : hover ? Theme.AccentHi : Theme.Accent) : (hover ? Theme.CardHi : Theme.Card);
            Color text = !Enabled ? Theme.Muted : Danger ? Color.White : Primary ? Theme.OnAccent : Theme.Fore;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(8)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if ((!Primary && !Danger) || !Enabled)
                    using (var pen = new Pen(Focused ? Theme.Accent : Theme.Line)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Theme.Font(10, true), ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // On/off switch with a short slide (about 150 ms).
    class Switch : DrawnControl
    {
        bool on;
        float pos;
        readonly Timer anim = new Timer { Interval = 15 };
        public event EventHandler Toggled;
        public bool AutoToggle = true;

        public Switch()
        {
            Size = new Size(Theme.S(52), Theme.S(28)); Cursor = Cursors.Hand; TabStop = true;
            anim.Tick += delegate
            {
                float target = on ? 1 : 0;
                pos += Math.Sign(target - pos) * 0.11f;
                if (Math.Abs(target - pos) < 0.11f) { pos = target; anim.Stop(); }
                Invalidate();
            };
        }

        public bool On
        {
            get { return on; }
            set { if (on == value) return; on = value; if (IsHandleCreated && Visible) anim.Start(); else pos = on ? 1 : 0; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            if (AutoToggle) On = !On;
            var h = Toggled; if (h != null) h(this, EventArgs.Empty);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(1, 1, Width - 2, Height - 2);
            Color track = !Enabled ? Theme.Line : Blend(Theme.Line, Theme.Accent, pos);
            using (var p = Theme.Round(r, r.Height / 2))
            using (var b = new SolidBrush(track)) g.FillPath(b, p);
            float d = r.Height - Theme.S(6);
            float x = r.X + Theme.S(3) + (r.Width - d - Theme.S(6)) * pos;
            using (var b = new SolidBrush(pos > 0.5f ? Theme.OnAccent : Theme.Fore)) g.FillEllipse(b, x, r.Y + Theme.S(3), d, d);
            if (Focused) using (var pen = new Pen(Theme.AccentHi)) using (var p = Theme.Round(r, r.Height / 2)) g.DrawPath(pen, p);
        }

        static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }

    // One check line: mark, title, a sentence. Height follows the text.
    class StatusRow : DrawnControl
    {
        public Mark Mark;
        public string Title = "", Detail = "";
        float spin;
        readonly Timer spinner = new Timer { Interval = 30 };
        public StatusRow() { spinner.Tick += delegate { spin = (spin + 12) % 360; Invalidate(); }; }

        public void Set(Mark mark, string title, string detail)
        {
            Mark = mark; Title = title ?? ""; Detail = detail ?? "";
            if (mark == Mark.Busy) spinner.Start(); else spinner.Stop();
            Fit(); Invalidate();
        }

        int TextLeft { get { return Theme.S(32); } }
        public void Fit()
        {
            int w = Math.Max(10, Width - TextLeft);
            int h = Theme.TextHeight(Title, Theme.Font(10, true), w);
            if (Detail.Length > 0) h += Theme.S(2) + Theme.TextHeight(Detail, Theme.Font(9, false), w);
            Height = Math.Max(Theme.S(24), h + Theme.S(8));
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            Art.DrawMark(g, new RectangleF(Theme.S(2), Theme.S(3), Theme.S(18), Theme.S(18)), Mark, spin);
            int w = Width - TextLeft;
            int th = Theme.TextHeight(Title, Theme.Font(10, true), w);
            TextRenderer.DrawText(g, Title, Theme.Font(10, true), new Rectangle(TextLeft, Theme.S(2), w, th), Mark == Mark.Pending ? Theme.Muted : Theme.Fore,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (Detail.Length > 0)
                TextRenderer.DrawText(g, Detail, Theme.Font(9, false), new Rectangle(TextLeft, Theme.S(4) + th, w, Height), Theme.Muted,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // Wrapping text block.
    class Para : DrawnControl
    {
        public Font TextFont = Theme.Font(9.5f, false);
        public Color Color = Theme.Muted;
        public Para(string text) { Text = text; }
        public void Fit() { Height = Theme.TextHeight(Text, TextFont, Math.Max(10, Width)) + Theme.S(2); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(ParentBack);
            TextRenderer.DrawText(e.Graphics, Text, TextFont, ClientRectangle, Color, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // DE/EN flags, top right.
    class Flags : DrawnControl
    {
        public event Action<string> Picked;
        public Flags() { Size = new Size(Theme.S(64), Theme.S(22)); Cursor = Cursors.Hand; }
        Rectangle Box(int i) { int w = Theme.S(27), h = Theme.S(18); return new Rectangle(i * (w + Theme.S(8)) + 1, Theme.S(2), w, h); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            string lang = Box(0).Contains(e.Location) ? "de" : Box(1).Contains(e.Location) ? "en" : null;
            if (lang != null && Picked != null) Picked(lang);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            string[] langs = { "de", "en" };
            for (int i = 0; i < 2; i++)
            {
                var r = Box(i);
                Art.Flag(g, r, langs[i]);
                bool active = Text_Lang == langs[i];
                if (!active) using (var dim = new SolidBrush(Color.FromArgb(140, ParentBack))) g.FillRectangle(dim, r);
                g.SmoothingMode = SmoothingMode.None;
                using (var pen = new Pen(active ? Theme.Accent : Theme.Line)) g.DrawRectangle(pen, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
            }
        }
        static string Text_Lang { get { return L.Lang; } }
    }

    // Small square icon button next to the flags: "report" (grey triangle with "!") or "refresh" (round arrow, spins while busy).
    class IconBtn : DrawnControl
    {
        public readonly string Kind;
        float spin;
        readonly Timer spinner = new Timer { Interval = 30 };
        public IconBtn(string kind)
        {
            Kind = kind; Cursor = Cursors.Hand; TabStop = true;
            Size = new Size(Theme.S(28), Theme.S(24));
            spinner.Tick += delegate { spin = (spin + 14) % 360; Invalidate(); };
        }
        public bool Spinning
        {
            get { return spinner.Enabled; }
            set { if (value) spinner.Start(); else { spinner.Stop(); spin = 0; } Invalidate(); }
        }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void Dispose(bool disposing) { if (disposing) spinner.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover || Focused)
                using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(6)))
                using (var b = new SolidBrush(Theme.CardHi)) g.FillPath(b, p);
            float cx = Width / 2f, cy = Height / 2f, s = Theme.S(8);
            if (Kind == "report")
            {
                var tri = new[] { new PointF(cx, cy - s), new PointF(cx + s * 1.1f, cy + s * 0.85f), new PointF(cx - s * 1.1f, cy + s * 0.85f) };
                using (var b = new SolidBrush(hover ? Color.FromArgb(150, 155, 164) : Color.FromArgb(112, 117, 126)))
                using (var pen = new Pen(b, Theme.S(2.5f)) { LineJoin = LineJoin.Round })
                {
                    g.FillPolygon(b, tri);
                    g.DrawPolygon(pen, tri);
                }
                using (var pen = new Pen(Color.White, Theme.S(1.9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx, cy - s * 0.42f, cx, cy + s * 0.22f);
                    g.DrawLine(pen, cx, cy + s * 0.58f, cx, cy + s * 0.6f);
                }
            }
            else
            {
                Color c = hover || Spinning ? Theme.Fore : Theme.Muted;
                float r = s * 0.8f, start = -60 + spin;
                using (var pen = new Pen(c, Theme.S(1.9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, start, 290);
                // arrow head at the end of the arc, pointing along it
                double a = (start + 290) * Math.PI / 180;
                var tip = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
                double t = a + Math.PI / 2;               // direction of travel (clockwise)
                float h = Theme.S(4.5f);
                var p1 = new PointF(tip.X + (float)(Math.Cos(t) * h), tip.Y + (float)(Math.Sin(t) * h));
                var p2 = new PointF(tip.X + (float)(Math.Cos(a) * h * 0.9 - Math.Cos(t) * h * 0.35), tip.Y + (float)(Math.Sin(a) * h * 0.9 - Math.Sin(t) * h * 0.35));
                var p3 = new PointF(tip.X - (float)(Math.Cos(a) * h * 0.9 + Math.Cos(t) * h * 0.35), tip.Y - (float)(Math.Sin(a) * h * 0.9 + Math.Sin(t) * h * 0.35));
                using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { p1, p2, p3 });
            }
        }
    }

    // A list of check lines (mark, title, detail) in a fixed-height box. It scrolls with the mouse wheel and softly fades
    // out at the edge where more lines are hidden. New or busy lines are scrolled into view, so the newest one sits at the bottom.
    class RowList : DrawnControl
    {
        public class Item
        {
            public Mark Mark;
            public string Title = "", Detail = "", Link;
            public Action LinkClick;
            internal int Top, Height;
        }

        public readonly List<Item> Items = new List<Item>();
        float scroll, target, spin;
        readonly Timer anim = new Timer { Interval = 15 };
        readonly Timer spinner = new Timer { Interval = 30 };

        public RowList()
        {
            TabStop = false;
            anim.Tick += delegate
            {
                scroll += (target - scroll) * 0.2f;
                if (Math.Abs(target - scroll) < 0.5f) { scroll = target; anim.Stop(); }
                Invalidate();
            };
            spinner.Tick += delegate { spin = (spin + 12) % 360; Invalidate(); };
        }

        static Font TitleFont { get { return Theme.Font(10, true); } }
        static Font DetailFont { get { return Theme.Font(9, false); } }
        static int Gap { get { return Theme.S(8); } }
        static int TextLeft { get { return Theme.S(32); } }
        static int Fade { get { return Theme.S(26); } }

        // Height for n lines that each have a one-line detail.
        public static int HeightFor(int n)
        {
            int row = TextRenderer.MeasureText("Ag", TitleFont, Size.Empty, TextFormatFlags.NoPadding).Height + Theme.S(2)
                    + TextRenderer.MeasureText("Ag", DetailFont, Size.Empty, TextFormatFlags.NoPadding).Height + Theme.S(8);
            return n * row + (n - 1) * Gap;
        }

        public Item Add(Mark m, string title, string detail, bool reveal = true)
        {
            var it = new Item();
            Items.Add(it);
            Set(it, m, title, detail, reveal);
            return it;
        }

        public void Set(Item it, Mark m, string title, string detail, bool reveal = true)
        {
            it.Mark = m; it.Title = title ?? ""; it.Detail = detail ?? "";
            Relayout();
            if (reveal) Reveal(it);
            if (Items.Exists(i => i.Mark == Mark.Busy)) spinner.Start(); else spinner.Stop();
            Invalidate();
        }

        int ContentHeight { get { return Items.Count == 0 ? 0 : Items[Items.Count - 1].Top + Items[Items.Count - 1].Height; } }
        float MaxScroll { get { return Math.Max(0, ContentHeight - Height); } }

        void Relayout()
        {
            int w = Math.Max(10, Width - TextLeft), top = 0;
            foreach (var it in Items)
            {
                int h = Theme.TextHeight(it.Title, TitleFont, w);
                if (it.Detail.Length > 0) h += Theme.S(2) + Theme.TextHeight(it.Detail, DetailFont, w);
                if (it.Link != null) h += Theme.S(22);
                it.Top = top; it.Height = Math.Max(Theme.S(24), h + Theme.S(8));
                top += it.Height + Gap;
            }
        }

        // Scrolls just enough to show the line completely (a line below the view ends up at the bottom).
        public void Reveal(Item it)
        {
            float t = target;
            if (it.Top + it.Height > t + Height) t = it.Top + it.Height - Height;
            if (it.Top < t) t = it.Top;
            ScrollTo(t);
        }

        void ScrollTo(float t)
        {
            target = Math.Max(0, Math.Min(MaxScroll, t));
            if (!IsHandleCreated || !Visible) { scroll = target; return; }
            anim.Start();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); ScrollTo(target); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (MaxScroll > 0 && !Focused) Focus(); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); ScrollTo(target - e.Delta / 120f * Theme.S(40)); }
        protected override void Dispose(bool disposing) { if (disposing) { anim.Dispose(); spinner.Dispose(); } base.Dispose(disposing); }

        Rectangle LinkRect(Item it)
        {
            int w = TextRenderer.MeasureText(it.Link, DetailFont, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(4);
            return new Rectangle(TextLeft, it.Top + it.Height - Theme.S(8) - Theme.S(20) - (int)scroll, w, Theme.S(20));
        }

        Item LinkAt(Point p) { return Items.Find(i => i.Link != null && LinkRect(i).Contains(p)); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = LinkAt(e.Location) != null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var it = LinkAt(e.Location);
            if (it != null && it.LinkClick != null) it.LinkClick();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            int w = Width - TextLeft, off = (int)Math.Round(scroll);
            Point mouse = PointToClient(MousePosition);
            foreach (var it in Items)
            {
                int y = it.Top - off;
                if (y + it.Height < 0 || y > Height) continue;
                Art.DrawMark(g, new RectangleF(Theme.S(2), y + Theme.S(3), Theme.S(18), Theme.S(18)), it.Mark, spin);
                int th = Theme.TextHeight(it.Title, TitleFont, w);
                TextRenderer.DrawText(g, it.Title, TitleFont, new Rectangle(TextLeft, y + Theme.S(2), w, th), it.Mark == Mark.Pending ? Theme.Muted : Theme.Fore,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (it.Detail.Length > 0)
                    TextRenderer.DrawText(g, it.Detail, DetailFont, new Rectangle(TextLeft, y + Theme.S(4) + th, w, it.Height), Theme.Muted,
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                if (it.Link != null)
                {
                    var r = LinkRect(it);
                    bool hot = hover && r.Contains(mouse);
                    using (var f = new Font(DetailFont, hot ? FontStyle.Underline : FontStyle.Regular))
                        TextRenderer.DrawText(g, it.Link, f, new Point(r.X + Theme.S(2), r.Y + Theme.S(3)), hot ? Theme.AccentHi : Theme.Accent, TextFormatFlags.NoPadding);
                }
            }
            // soft edges where more lines are hidden
            g.SmoothingMode = SmoothingMode.None;
            float above = Math.Min(1, scroll / Fade), below = Math.Min(1, (MaxScroll - scroll) / Fade);
            if (above > 0.01f) FadeEdge(g, new Rectangle(0, 0, Width, Fade), above, true);
            if (below > 0.01f) FadeEdge(g, new Rectangle(0, Height - Fade, Width, Fade), below, false);
        }

        void FadeEdge(Graphics g, Rectangle r, float strength, bool top)
        {
            Color solid = Color.FromArgb((int)(255 * strength), ParentBack), clear = Color.FromArgb(0, ParentBack);
            var band = new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2);
            using (var b = new LinearGradientBrush(band, top ? solid : clear, top ? clear : solid, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);
        }
    }

    // Small text link button.
    class LinkBtn : DrawnControl
    {
        public LinkBtn(string text) { Text = text; Cursor = Cursors.Hand; Height = Theme.S(22); TabStop = true; FitWidth(); }
        public void FitWidth() { Width = TextRenderer.MeasureText(Text, Theme.Font(9, false), Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(4); }
        protected override void OnTextChanged(EventArgs e) { FitWidth(); Invalidate(); base.OnTextChanged(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(ParentBack);
            var f = hover ? new Font(Theme.Font(9, false), FontStyle.Underline) : Theme.Font(9, false);
            TextRenderer.DrawText(e.Graphics, Text, f, new Point(Theme.S(2), Theme.S(3)), hover ? Theme.AccentHi : Theme.Muted, TextFormatFlags.NoPadding);
            if (hover) f.Dispose();
        }
    }

    // Number with - and + (hold to repeat, mouse wheel, arrow keys, or type digits).
    class Stepper : DrawnControl
    {
        int value;
        public int Min = 0, Max = 240;
        public string Unit = "";
        public event EventHandler Changed;
        readonly Timer repeat = new Timer();
        int dir;
        string typed = "";

        public Stepper()
        {
            Size = new Size(Theme.S(170), Theme.S(34));
            TabStop = true;
            Cursor = Cursors.Hand;
            repeat.Tick += delegate { repeat.Interval = 60; Step(dir); };
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(Min, Math.Min(Max, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                var h = Changed; if (h != null) h(this, EventArgs.Empty);
            }
        }

        Rectangle Minus { get { return new Rectangle(0, 0, Height, Height - 1); } }
        Rectangle Plus { get { return new Rectangle(Width - Height - 1, 0, Height, Height - 1); } }
        void Step(int d) { if (d != 0) Value = value + d; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            typed = "";
            if (!Enabled) return;
            dir = Minus.Contains(e.Location) ? -1 : Plus.Contains(e.Location) ? 1 : 0;
            if (dir == 0) return;
            Step(dir);
            repeat.Interval = 400;
            repeat.Start();
        }
        protected override void OnMouseUp(MouseEventArgs e) { repeat.Stop(); base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { repeat.Stop(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (Enabled) Step(e.Delta > 0 ? 1 : -1); base.OnMouseWheel(e); }
        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            int s = e.Shift ? 10 : 1;
            Keys k = e.KeyCode;
            if (k == Keys.Up || k == Keys.Right) Step(s);
            else if (k == Keys.Down || k == Keys.Left) Step(-s);
            else if (k == Keys.PageUp) Step(10);
            else if (k == Keys.PageDown) Step(-10);
            else if ((k >= Keys.D0 && k <= Keys.D9) || (k >= Keys.NumPad0 && k <= Keys.NumPad9))
            {
                typed += (char)('0' + (k >= Keys.NumPad0 ? k - Keys.NumPad0 : k - Keys.D0));
                if (typed.Length > 3) typed = typed.Substring(typed.Length - 3);
                Value = int.Parse(typed);
            }
            else if (k == Keys.Back)
            {
                typed = typed.Length > 0 ? typed.Substring(0, typed.Length - 1) : "";
                Value = typed.Length > 0 ? int.Parse(typed) : 0;
            }
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { typed = ""; Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(8)))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Focused ? Theme.Accent : Theme.Line)) g.DrawPath(pen, p);
            }
            Point m = PointToClient(MousePosition);
            Color fore = Enabled ? Theme.Fore : Theme.Muted;
            foreach (var r in new[] { Minus, Plus })
            {
                if (hover && Enabled && r.Contains(m))
                    using (var b = new SolidBrush(Theme.CardHi))
                    using (var p = Theme.Round(new RectangleF(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), Theme.S(6))) g.FillPath(b, p);
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, s = Theme.S(5);
                using (var pen = new Pen(fore, Theme.S(1.8f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, cx - s, cy, cx + s, cy);
                    if (r == Plus) g.DrawLine(pen, cx, cy - s, cx, cy + s);
                }
            }
            var mid = new Rectangle(Height, 0, Width - 2 * Height, Height);
            TextRenderer.DrawText(g, value + (Unit.Length > 0 ? " " + Unit : ""), Theme.Font(10, true), mid, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }
    }

    // Dark message box with up to two buttons.
    class Ask : Form
    {
        public static bool Show(IWin32Window owner, string text, string yes, string no)
        {
            using (var f = new Ask(text, yes, no)) return f.ShowDialog(owner) == DialogResult.OK;
        }

        Ask(string text, string yes, string no)
        {
            Text = Paths.AppName;
            BackColor = Theme.Bg; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            Icon = Art.MakeIcon(32);
            int w = Theme.S(380), pad = Theme.S(20);
            var p = new Para(text) { Width = w - 2 * pad, Left = pad, Top = pad, Color = Theme.Fore, TextFont = Theme.Font(10, false) };
            p.Fit();
            Controls.Add(p);
            int y = p.Bottom + Theme.S(18);
            var ok = new Btn(yes, true) { Width = Theme.S(150), Top = y };
            ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);
            if (no != null)
            {
                var cancel = new Btn(no, false) { Width = Theme.S(110), Top = y };
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                cancel.Left = w - pad - cancel.Width;
                ok.Left = cancel.Left - Theme.S(10) - ok.Width;
                Controls.Add(cancel);
            }
            else ok.Left = w - pad - ok.Width;
            ClientSize = new Size(w, ok.Bottom + pad);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }
    }
}
