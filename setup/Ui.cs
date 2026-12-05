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

    // Drawn pictures: app icon (bridge over a row of LEDs), status marks, flags.
    static class Art
    {
        static readonly Color[] LedColors =
        {
            Color.FromArgb(255, 70, 70), Color.FromArgb(255, 160, 40), Color.FromArgb(80, 220, 100),
            Color.FromArgb(40, 190, 255), Color.FromArgb(160, 100, 255)
        };

        // A yellow bridge arch with a deck, and coloured LED dots underneath.
        public static Bitmap AppIcon(int size, bool on)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (var bg = new SolidBrush(Theme.Card))
                using (var path = Theme.Round(new RectangleF(0.5f, 0.5f, size - 1, size - 1), size * 0.22f))
                    g.FillPath(bg, path);
                Color yellow = on ? Theme.Accent : Color.FromArgb(120, 124, 132);
                float w = Math.Max(1.6f, size * 0.085f);
                using (var pen = new Pen(yellow, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(pen, size * 0.20f, size * 0.24f, size * 0.60f, size * 0.60f, 180, 180);
                    g.DrawLine(pen, size * 0.13f, size * 0.54f, size * 0.87f, size * 0.54f);
                    if (size >= 32)
                        for (int i = 1; i <= 3; i++)
                        {
                            float x = size * (0.20f + 0.15f * i);
                            double dx = (x - size * 0.5f) / (size * 0.30f);
                            float top = size * 0.54f - (float)(Math.Sqrt(Math.Max(0, 1 - dx * dx)) * size * 0.30f);
                            using (var thin = new Pen(yellow, w * 0.45f)) g.DrawLine(thin, x, top + w * 0.5f, x, size * 0.54f);
                        }
                }
                int n = size >= 24 ? 5 : 3;
                float d = size * (n == 5 ? 0.10f : 0.14f), y = size * 0.70f;
                for (int i = 0; i < n; i++)
                {
                    float x = size * 0.18f + (size * 0.64f - d) * i / (n - 1);
                    Color c = on ? LedColors[n == 5 ? i : i * 2] : Color.FromArgb(90, 94, 102);
                    using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
                }
            }
            return bmp;
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        public static Icon MakeIcon(int size, bool on)
        {
            using (var bmp = AppIcon(size, on))
            {
                IntPtr h = bmp.GetHicon();
                var icon = (Icon)Icon.FromHandle(h).Clone();
                DestroyIcon(h);
                return icon;
            }
        }

        // Multi-size .ico with PNG entries (used by build.ps1 for the exe icon).
        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
            var pngs = new List<byte[]>();
            foreach (int s in sizes)
                using (var bmp = AppIcon(s, true))
                using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); pngs.Add(ms.ToArray()); }
            using (var fs = File.Create(path))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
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
        public string Sub;   // optional second line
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
            Color fill = !Enabled ? Theme.Card : Primary ? (down ? Theme.Accent : hover ? Theme.AccentHi : Theme.Accent) : (hover ? Theme.CardHi : Theme.Card);
            Color text = !Enabled ? Theme.Muted : Primary ? Theme.OnAccent : Theme.Fore;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Theme.S(8)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (!Primary || !Enabled)
                    using (var pen = new Pen(Focused ? Theme.Accent : Theme.Line)) g.DrawPath(pen, p);
            }
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (string.IsNullOrEmpty(Sub))
                TextRenderer.DrawText(g, Text, Theme.Font(10, true), ClientRectangle, text, flags);
            else
            {
                var top = new Rectangle(Theme.S(14), Theme.S(8), Width - Theme.S(28), Height / 2 - Theme.S(6));
                var bottom = new Rectangle(Theme.S(14), Height / 2, Width - Theme.S(28), Height / 2 - Theme.S(8));
                var lf = TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, Text, Theme.Font(10.5f, true), top, text, lf);
                TextRenderer.DrawText(g, Sub, Theme.Font(9, false), bottom, Primary ? Color.FromArgb(70, 60, 0) : Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
            }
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

    // DE/EN flags in the header.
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

    // Header used by app and setup: icon, name, one sentence, flags.
    class Header : DrawnControl
    {
        public readonly Flags Flags = new Flags();
        public Header()
        {
            Height = Theme.S(64);
            Controls.Add(Flags);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Flags.Location = new Point(Width - Flags.Width, Theme.S(6));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(ParentBack);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var icon = Art.AppIcon(Theme.S(48), true)) g.DrawImage(icon, 0, Theme.S(4));
            int x = Theme.S(62);
            TextRenderer.DrawText(g, Paths.AppName, Theme.Font(15, true), new Point(x, Theme.S(4)), Theme.Fore, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, L.T("tagline"), Theme.Font(9.5f, false),
                new Rectangle(x, Theme.S(36), Width - x - Flags.Width - Theme.S(8), Theme.S(24)), Theme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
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
            Icon = Art.MakeIcon(32, true);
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
