using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DingDetective
{
    /// <summary>
    /// Borderless, fully owner-drawn window. Subclasses paint in 96-dpi logical units and register
    /// clickable regions while painting (immediate-mode style). The same Render() is used for the
    /// on-screen window (scaled to the monitor DPI) and for 2x screenshots.
    /// </summary>
    internal abstract class CanvasForm : Form
    {
        protected sealed class Hit
        {
            public RectangleF R;
            public string Key;
            public Action Click;
            public Action<PointF> Drag;
            public Action RightClick;
        }

        protected float UiScale = 1f;
        readonly List<Hit> hits = new List<Hit>();
        string hover;
        Hit pressed;
        /// <summary>Height of the area at the top that drags the window (0 = none).</summary>
        protected float DragHeight = 0;

        protected CanvasForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Font = Theme.Ui(12);
            Text = "DingDetective";
        }

        /// <summary>Logical (96 dpi) client size.</summary>
        public abstract SizeF LogicalSize { get; }
        protected abstract void Render(Graphics g);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { UiScale = Math.Max(1f, Native.GetDpiForWindow(Handle) / 96f); } catch { }
            Native.StyleWindow(Handle, Theme.Border);
            ApplySize();
        }

        public void SetScale(float s) { UiScale = s; ApplySize(); }

        public Size PixelSize
        {
            get { var ls = LogicalSize; return new Size((int)Math.Ceiling(ls.Width * UiScale), (int)Math.Ceiling(ls.Height * UiScale)); }
        }

        public void ApplySize()
        {
            var ps = PixelSize;
            if (ClientSize != ps) ClientSize = ps;
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_DPICHANGED)
            {
                float ns = (m.WParam.ToInt64() & 0xFFFF) / 96f;
                if (Math.Abs(ns - UiScale) > 0.01f)
                {
                    var r = (Native.RECT)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
                    UiScale = ns;
                    Location = new Point(r.Left, r.Top);
                    ApplySize();
                }
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == Native.WM_NCHITTEST && DragHeight > 0)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt32() == Native.HTCLIENT)
                {
                    var p = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
                    var lp = new PointF(p.X / UiScale, p.Y / UiScale);
                    if (lp.Y < DragHeight && HitAt(lp) == null) m.Result = (IntPtr)Native.HTCAPTION;
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Bg);
            g.ScaleTransform(UiScale, UiScale);
            hits.Clear();
            Render(g);
        }

        /// <summary>Renders the window at any scale (used for 2x screenshots) with Windows 11 style rounded corners.</summary>
        public Bitmap RenderToBitmap(float s, float cornerRadius = 8f)
        {
            var ls = LogicalSize;
            int w = (int)Math.Ceiling(ls.Width * s), h = (int)Math.Ceiling(ls.Height * s);
            var content = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(content))
            {
                Theme.Setup(g);
                g.Clear(Theme.Bg);
                g.ScaleTransform(s, s);
                var saveHover = hover; hover = null;
                hits.Clear();
                Render(g);
                hover = saveHover;
            }
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            using (var tb = new TextureBrush(content))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                using (var p = Theme.Round(new RectangleF(0, 0, w, h), cornerRadius * s)) g.FillPath(tb, p);
                using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, w - 1, h - 1), cornerRadius * s))
                using (var pen = new Pen(Theme.Border, 1f * s / 1.5f)) g.DrawPath(pen, p);
            }
            content.Dispose();
            Invalidate();
            return bmp;
        }

        // ---- hit regions -------------------------------------------------------------------------

        protected void AddHit(RectangleF r, string key, Action click, Action<PointF> drag = null, Action rightClick = null)
            => hits.Add(new Hit { R = r, Key = key, Click = click, Drag = drag, RightClick = rightClick });

        protected bool IsHover(string key) => hover == key;
        protected bool IsPressed(string key) => pressed != null && pressed.Key == key;

        Hit HitAt(PointF lp)
        {
            for (int i = hits.Count - 1; i >= 0; i--) if (hits[i].R.Contains(lp)) return hits[i];
            return null;
        }

        PointF L(Point p) => new PointF(p.X / UiScale, p.Y / UiScale);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var lp = L(e.Location);
            if (pressed?.Drag != null && e.Button == MouseButtons.Left) { pressed.Drag(lp); Invalidate(); return; }
            var h = HitAt(lp);
            var key = h?.Key;
            if (key != hover) { hover = key; Invalidate(); }
            Cursor = h != null ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != null) { hover = null; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var h = HitAt(L(e.Location));
            if (e.Button == MouseButtons.Left)
            {
                pressed = h;
                if (h?.Drag != null) { Capture = true; h.Drag(L(e.Location)); }
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var lp = L(e.Location);
            var h = HitAt(lp);
            if (e.Button == MouseButtons.Left)
            {
                var p = pressed;
                pressed = null;
                Capture = false;
                if (p != null && p.Drag == null && h != null && h.Key == p.Key) p.Click?.Invoke();
                Invalidate();
            }
            else if (e.Button == MouseButtons.Right && h?.RightClick != null) h.RightClick();
        }

        // ---- common chrome -------------------------------------------------------------------------

        /// <summary>Title bar: app icon, title, optional extra buttons, minimize/close.</summary>
        protected void DrawTitleBar(Graphics g, string title, string subtitle, bool minimize, Action onClose, params (string glyph, string key, Action act)[] extra)
        {
            float w = LogicalSize.Width;
            g.DrawImage(Theme.AppIcon, new RectangleF(16, 13, 22, 22));
            Theme.Text(g, title, Theme.Ui(15, true), Theme.Fg, new RectangleF(46, 8, 200, 32));
            if (!string.IsNullOrEmpty(subtitle))
            {
                float tw = Theme.Measure(g, title, Theme.Ui(15, true));
                Theme.Text(g, subtitle, Theme.Ui(11.5f), Theme.Faint, new RectangleF(46 + tw + 8, 9, 320, 32));
            }
            float x = w - 8;
            void Button(string glyph, string key, Action act, bool danger = false)
            {
                x -= 36;
                var r = new RectangleF(x, 8, 32, 32);
                if (IsHover(key)) Theme.Fill(g, r, 6, danger ? Color.FromArgb(0xC4, 0x2B, 0x1C) : Theme.CardHover);
                Theme.Glyph(g, glyph, 11, IsHover(key) ? Color.White : Theme.SubText, r);
                AddHit(r, key, act);
            }
            Button(Theme.GClose, "tb_close", onClose, true);
            if (minimize) Button(Theme.GMinimize, "tb_min", () => WindowState = FormWindowState.Minimized);
            foreach (var e in extra) Button(e.glyph, e.key, e.act);
        }

        protected static void SectionLabel(Graphics g, string text, float x, float y, float w)
        {
            Theme.Text(g, text.ToUpperInvariant(), Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(x, y, w, 18));
        }
    }
}
