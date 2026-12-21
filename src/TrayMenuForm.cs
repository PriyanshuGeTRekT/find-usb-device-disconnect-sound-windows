using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DingDetective
{
    /// <summary>Owner-drawn tray menu (a ContextMenuStrip can't be themed this far or rendered for screenshots).</summary>
    internal sealed class TrayMenuForm : CanvasForm
    {
        readonly AppController app;
        const float W = 340, HeaderH = 30, EvH = 42, ItemH = 36, SepH = 11, Pad = 6;
        /// <summary>Events shown at the top (screenshot mode can inject real history events).</summary>
        public List<DevEvent> Recent;

        public TrayMenuForm(AppController app)
        {
            this.app = app;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Text = "DingDetective menu";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW;
                cp.ClassStyle |= Native.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Hide(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        List<DevEvent> RecentEvents => Recent ?? app.VisibleLive.Where(e => e.Kind != EvKind.Info).OrderByDescending(e => e.Time).Take(4).ToList();

        public void ShowAt(Point anchor)
        {
            Recent = null;
            if (!IsHandleCreated) CreateHandle();
            UiScale = Native.DpiScaleAt(anchor);
            var ps = PixelSize;
            var wa = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X - ps.Width, y = anchor.Y - ps.Height;
            if (x < wa.Left) x = anchor.X;
            if (y < wa.Top) y = anchor.Y;
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - ps.Width));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - ps.Height));
            Bounds = new Rectangle(x, y, ps.Width, ps.Height);
            Show();
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        public override SizeF LogicalSize
        {
            get
            {
                int n = Math.Max(1, RecentEvents.Count);
                return new SizeF(W, Pad * 2 + HeaderH + n * EvH + SepH * 3 + ItemH * 6);
            }
        }

        void Do(Action a) { Hide(); a(); }

        protected override void Render(Graphics g)
        {
            g.Clear(Color.FromArgb(0x16, 0x18, 0x2B));
            float y = Pad;
            Theme.Text(g, "LATEST DEVICE EVENTS", Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(18, y, 220, HeaderH));
            y += HeaderH;
            var evs = RecentEvents;
            if (evs.Count == 0)
            {
                Theme.Text(g, "Nothing yet \u2013 listening\u2026", Theme.Ui(12.5f), Theme.SubText, new RectangleF(18, y, W - 36, EvH));
                y += EvH;
            }
            foreach (var e in evs)
            {
                var r = new RectangleF(Pad, y, W - 2 * Pad, EvH);
                string key = "e_" + e.Time.Ticks + e.GroupKey;
                if (IsHover(key)) Theme.Fill(g, r, 7, Theme.CardHover);
                var c = e.Flapping ? Theme.Danger : e.Kind == EvKind.Connected ? Theme.Ok : Theme.Warn;
                Theme.Glyph(g, DeviceNames.Glyph(e.Device), 15, c, new RectangleF(r.X + 10, r.Y, 26, EvH));
                Theme.Text(g, e.Name, Theme.Ui(12.5f, true), Theme.Fg, new RectangleF(r.X + 44, r.Y + 4, r.Width - 44 - 70, 20));
                Theme.Text(g, e.KindLabel + (e.Flapping ? $" \u00B7 flapping \u00D7{e.BurstCount}" : ""), Theme.Ui(11), c, new RectangleF(r.X + 44, r.Y + 22, r.Width - 44 - 70, 16));
                Theme.Text(g, e.Time.ToString("HH:mm:ss"), Theme.Ui(11.5f), Theme.Faint, new RectangleF(r.Right - 76, r.Y, 66, EvH), StringAlignment.Far);
                AddHit(r, key, () => Do(app.ShowMain));
                y += EvH;
            }
            y = Sep(g, y);
            Item(g, ref y, Theme.GOpen, "Open DingDetective", app.ShowMain);
            Item(g, ref y, Theme.GBell, "Pause alerts", app.TogglePause, app.Paused);
            Item(g, ref y, Theme.GCopy, "Copy for forum post", app.CopyForum);
            y = Sep(g, y);
            Item(g, ref y, Theme.GSettings, "Settings", app.ShowSettings);
            bool startup = app.ScreenshotMode ? true : Startup.IsEnabled;
            Item(g, ref y, "\uE823", "Start with Windows", () => Startup.Set(!startup), startup);
            y = Sep(g, y);
            Item(g, ref y, Theme.GPower, "Exit", app.ExitApp);
        }

        float Sep(Graphics g, float y)
        {
            using (var p = new Pen(Color.FromArgb(0x2A, 0x2E, 0x4D), 1f)) g.DrawLine(p, 14, y + SepH / 2, W - 14, y + SepH / 2);
            return y + SepH;
        }

        void Item(Graphics g, ref float y, string glyph, string text, Action act, bool? toggle = null)
        {
            string key = "i_" + text;
            var r = new RectangleF(Pad, y, W - 2 * Pad, ItemH);
            if (IsHover(key)) Theme.Fill(g, r, 7, Theme.CardHover);
            Theme.Glyph(g, glyph, 14, Theme.SubText, new RectangleF(r.X + 10, r.Y, 26, ItemH));
            Theme.Text(g, text, Theme.Ui(13), Theme.Fg, new RectangleF(r.X + 44, r.Y, 200, ItemH));
            if (toggle.HasValue)
                Theme.Toggle(g, new RectangleF(r.Right - 12 - 34, r.Y + (ItemH - 18) / 2, 34, 18), toggle.Value, IsHover(key));
            AddHit(r, key, () => Do(act));
            y += ItemH;
        }
    }
}
