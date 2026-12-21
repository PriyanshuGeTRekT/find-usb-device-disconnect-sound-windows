using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DingDetective
{
    internal sealed class ToastInfo
    {
        public string Caption, Title, Sub, Glyph;
        public Color Tone = Theme.Accent;
    }

    /// <summary>
    /// Click-through, non-activating, per-pixel-alpha popup in the bottom-right corner.
    /// Fades in, stays ~4 s, fades out.
    /// </summary>
    internal sealed class Toast : Form
    {
        const float CardW = 420, CardH = 84, Shadow = 14;
        const int FadeInMs = 120, HoldMs = 4000, FadeOutMs = 350;

        readonly Timer timer = new Timer { Interval = 15 };
        Bitmap frame;
        DateTime start;
        Point pos;

        public Toast()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "DingDetective toast";
            timer.Tick += (s, e) => Step();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST |
                              Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public void Show(ToastInfo info)
        {
            if (!IsHandleCreated) CreateHandle();
            var cursor = Cursor.Position;
            float s = Native.DpiScaleAt(cursor);
            frame?.Dispose();
            frame = Render(info, s);
            var wa = Screen.FromPoint(cursor).WorkingArea;
            int margin = (int)(18 * s), sh = (int)(Shadow * s);
            pos = new Point(wa.Right - frame.Width + sh - margin, wa.Bottom - frame.Height + sh - margin);
            start = DateTime.UtcNow;
            Native.SetWindowPos(Handle, (IntPtr)(-1) /*HWND_TOPMOST*/, pos.X, pos.Y, frame.Width, frame.Height, 0x0010 | 0x0040 /*NOACTIVATE|SHOWWINDOW*/);
            Apply(0);
            timer.Start();
        }

        void Step()
        {
            double t = (DateTime.UtcNow - start).TotalMilliseconds;
            double a;
            if (t < FadeInMs) a = t / FadeInMs;
            else if (t < FadeInMs + HoldMs) a = 1;
            else if (t < FadeInMs + HoldMs + FadeOutMs) a = 1 - (t - FadeInMs - HoldMs) / FadeOutMs;
            else { timer.Stop(); Native.ShowWindow(Handle, 0); return; }
            // ease
            a = a * a * (3 - 2 * a);
            Apply((byte)Math.Round(255 * a));
        }

        void Apply(byte alpha)
        {
            if (frame == null) return;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero), memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = frame.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(memDc, hBmp);
            try
            {
                var size = new Native.SIZE(frame.Width, frame.Height);
                var src = new Native.POINT(0, 0);
                var dst = new Native.POINT(pos.X, pos.Y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 /*AC_SRC_ALPHA*/ };
                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
            }
            finally
            {
                Native.SelectObject(memDc, old);
                Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); frame?.Dispose(); }
            base.Dispose(disposing);
        }

        /// <summary>Renders the toast (with soft shadow) at the given scale. Also used for screenshots.</summary>
        public static Bitmap Render(ToastInfo info, float s)
        {
            int w = (int)Math.Ceiling((CardW + Shadow * 2) * s), h = (int)Math.Ceiling((CardH + Shadow * 2) * s);
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                Theme.Setup(g, transparentTarget: true);
                g.Clear(Color.Transparent);
                g.ScaleTransform(s, s);
                var card = new RectangleF(Shadow, Shadow, CardW, CardH);

                // soft shadow
                for (int i = 10; i >= 1; i--)
                {
                    var sr = new RectangleF(card.X - i, card.Y - i + 4, card.Width + 2 * i, card.Height + 2 * i);
                    Theme.Fill(g, sr, 14 + i, Color.FromArgb((int)(3 + (10 - i) * 1.2), 0, 0, 0));
                }

                Theme.Fill(g, card, 14, Color.FromArgb(250, 0x17, 0x1A, 0x2E));
                Theme.FillGradient(g, card, 14, Color.FromArgb(46, info.Tone), Color.FromArgb(18, info.Tone), 15f);
                Theme.Stroke(g, card, 14, Color.FromArgb(110, info.Tone), 1f);

                var ic = new RectangleF(card.X + 16, card.Y + 16, 52, 52);
                Theme.FillCircleGradient(g, ic, info.Tone, Theme.Mix(info.Tone, Color.Black, 0.35f));
                Theme.Glyph(g, info.Glyph ?? Theme.GUsb, 23, Color.FromArgb(0x10, 0x12, 0x1F), ic);

                float tx = card.X + 82, tw = card.Width - 82 - 16;
                bool hasSub = !string.IsNullOrEmpty(info.Sub);
                float ty = hasSub ? card.Y + 13 : card.Y + 21;
                Theme.Text(g, info.Caption, Theme.Ui(10.5f, true), Theme.Mix(info.Tone, Color.White, 0.35f), new RectangleF(tx, ty, tw, 16));
                Theme.Text(g, info.Title, Theme.Ui(15.5f, true), Theme.Fg, new RectangleF(tx, ty + 16, tw, 24));
                if (hasSub) Theme.Text(g, info.Sub, Theme.Ui(11.5f), Theme.SubText, new RectangleF(tx, ty + 41, tw, 18));
            }
            return bmp;
        }
    }
}
