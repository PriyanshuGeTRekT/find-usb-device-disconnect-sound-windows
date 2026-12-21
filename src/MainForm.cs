using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DingDetective
{
    internal enum Tab { Live, History, Suspects }

    internal sealed class MainForm : CanvasForm
    {
        readonly AppController app;
        SizeF logical = new SizeF(1120, 724);
        bool applying;

        public Tab Tab = Tab.History;
        readonly Dictionary<Tab, float> scroll = new Dictionary<Tab, float> { [Tab.Live] = 0, [Tab.History] = 0, [Tab.Suspects] = 0 };
        List<DevEvent> liveRows = new List<DevEvent>(), histRows = new List<DevEvent>();
        List<Suspect> suspects = new List<Suspect>();
        public string SelectedKey;
        public DevEvent SelectedEvent;
        Suspect selStats;
        DeviceInfo selLive;
        string selStatsKey;
        RectangleF listRect;
        float contentH;
        string flash; DateTime flashUntil;
        readonly Timer ticker = new Timer { Interval = 1000 };

        const float Pad = 16, TitleH = 48, HeroH = 92, TabsH = 36, DetailW = 344, HeadH = 30, RowH = 48, SusH = 66;

        public MainForm(AppController app)
        {
            this.app = app;
            Text = "DingDetective";
            DragHeight = TitleH;
            Icon = Theme.LoadIcon(32);
            ShowInTaskbar = true;
            KeyPreview = true;
            app.StateChanged += OnState;
            ticker.Tick += (s, e) => Invalidate();
            ticker.Start();
            Rebuild();
        }

        public override SizeF LogicalSize => logical;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Fit the default size to the screen and center it.
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            float maxW = wa.Width / UiScale - 40, maxH = wa.Height / UiScale - 40;
            applying = true;
            logical = new SizeF(Math.Min(logical.Width, maxW), Math.Min(logical.Height, maxH));
            ApplySize();
            applying = false;
            MinimumSize = new Size((int)(900 * UiScale), (int)(560 * UiScale));
            var ps = PixelSize;
            Location = new Point(wa.X + (wa.Width - ps.Width) / 2, wa.Y + (wa.Height - ps.Height) / 2);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!applying && IsHandleCreated && WindowState == FormWindowState.Normal && ClientSize.Width > 0)
            {
                logical = new SizeF(ClientSize.Width / UiScale, ClientSize.Height / UiScale);
                ClampScroll();
                Invalidate();
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                var p = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
                int b = (int)(6 * UiScale);
                bool l = p.X < b, r = p.X >= ClientSize.Width - b, t = p.Y < b, bo = p.Y >= ClientSize.Height - b;
                int hit = t && l ? 13 : t && r ? 14 : bo && l ? 16 : bo && r ? 17 : l ? 10 : r ? 11 : t ? 12 : bo ? 15 : 0;
                if (hit != 0) { m.Result = (IntPtr)hit; return; }
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && app.Settings.CloseToTray && !app.ScreenshotMode)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { app.StateChanged -= OnState; ticker.Dispose(); }
            base.Dispose(disposing);
        }

        void OnState() { Rebuild(); Invalidate(); }

        public void Rebuild()
        {
            liveRows = app.VisibleLive.OrderByDescending(e => e.Time).ToList();
            histRows = app.VisibleHistory.OrderByDescending(e => e.Time).ToList();
            suspects = app.VisibleSuspects;
            selStatsKey = null;
            if (SelectedKey == null && suspects.Count > 0) SelectedKey = suspects[0].GroupKey;
            ClampScroll();
        }

        public void SelectSuspect(int index)
        {
            if (index < suspects.Count) { SelectedKey = suspects[index].GroupKey; SelectedEvent = null; selStatsKey = null; }
        }

        public void SelectEvent(DevEvent e) { SelectedEvent = e; SelectedKey = e.GroupKey; selStatsKey = null; }

        /// <summary>Scrolls the current event list so the event is the second visible row.</summary>
        public void ScrollTo(DevEvent e)
        {
            var rows = Tab == Tab.Live ? liveRows : histRows;
            int i = rows.IndexOf(e);
            if (i >= 0) scroll[Tab] = Math.Max(0, (i - 1) * RowH);
        }

        void Flash(string s) { flash = s; flashUntil = DateTime.Now.AddSeconds(2.5); Invalidate(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.C)) { app.CopyForum(); Flash("Copied a forum-ready summary"); return true; }
            if (keyData == Keys.F5) { app.LoadHistoryAsync(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- scrolling -----------------------------------------------------------------------------

        float RowHeight => Tab == Tab.Suspects ? SusH : RowH;
        int RowCount => Tab == Tab.Live ? liveRows.Count : Tab == Tab.History ? histRows.Count : suspects.Count;

        void ClampScroll()
        {
            foreach (var t in scroll.Keys.ToList())
            {
                int n = t == Tab.Live ? liveRows.Count : t == Tab.History ? histRows.Count : suspects.Count;
                float h = (t == Tab.Suspects ? SusH : RowH) * n;
                float view = Math.Max(0, listRect.Height - (t == Tab.Suspects ? 0 : HeadH));
                scroll[t] = Math.Max(0, Math.Min(scroll[t], Math.Max(0, h - view)));
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            var lp = new PointF(e.X / UiScale, e.Y / UiScale);
            if (!listRect.Contains(lp)) return;
            scroll[Tab] -= e.Delta / 120f * RowHeight * 3;
            ClampScroll();
            Invalidate();
        }

        // ---- render --------------------------------------------------------------------------------

        protected override void Render(Graphics g)
        {
            float W = LogicalSize.Width, H = LogicalSize.Height;
            DrawTitleBar(g, "DingDetective", "find the device behind the ding", true, Close,
                (Theme.GSettings, "tb_settings", app.ShowSettings));

            DrawHero(g, new RectangleF(Pad, TitleH + 6, W - 2 * Pad, HeroH));

            float ty = TitleH + 6 + HeroH + 16;
            DrawTabs(g, ty, W);

            float cy = ty + TabsH + 12;
            var detail = new RectangleF(W - Pad - DetailW, cy, DetailW, H - cy - Pad);
            listRect = new RectangleF(Pad, cy, W - 3 * Pad + 4 - DetailW, H - cy - Pad);
            ClampScroll();
            Theme.Fill(g, listRect, 10, Theme.Card);
            if (Tab == Tab.Suspects) DrawSuspects(g, listRect); else DrawEvents(g, listRect, Tab == Tab.Live ? liveRows : histRows);
            DrawDetail(g, detail);

            if (flash != null && DateTime.Now < flashUntil)
            {
                var f = Theme.Ui(13, true);
                float fw = Theme.Measure(g, flash, f) + 44;
                var r = new RectangleF(listRect.X + (listRect.Width - fw) / 2, listRect.Bottom - 54, fw, 36);
                Theme.Fill(g, r, 18, Color.FromArgb(0x23, 0x5B, 0x55));
                Theme.Stroke(g, r, 18, Color.FromArgb(0x2D, 0xD4, 0xBF));
                Theme.Text(g, flash, f, Theme.Fg, r, StringAlignment.Center, StringAlignment.Center, false);
            }
        }

        void DrawHero(Graphics g, RectangleF r)
        {
            var top = suspects.FirstOrDefault(s => s.Disconnects + s.Connects > 0);
            bool flap = top?.Flapping ?? false;
            Theme.Fill(g, r, 12, Theme.Card);
            var tone = top == null ? Theme.Ok : flap ? Theme.Danger : Theme.Warn;
            Theme.FillGradient(g, r, 12, Color.FromArgb(38, tone), Color.FromArgb(0, tone), 0f);
            Theme.Stroke(g, r, 12, Color.FromArgb(70, tone));

            var ic = new RectangleF(r.X + 18, r.Y + (r.Height - 54) / 2, 54, 54);
            Theme.FillCircleGradient(g, ic, tone, Theme.Mix(tone, Color.Black, 0.35f));
            Theme.Glyph(g, top != null ? DeviceNames.Glyph(top.Device) : Theme.GCheck, 24, Theme.Bg, ic);

            float tx = ic.Right + 16;
            float statsW = 270;
            float tw = r.Right - tx - statsW - 210;
            if (app.HistoryLoading && top == null)
            {
                Theme.Text(g, "INVESTIGATING", Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(tx, r.Y + 18, tw, 16));
                Theme.Text(g, "Reading the Windows device logs\u2026", Theme.Ui(19, true), Theme.Fg, new RectangleF(tx, r.Y + 34, tw, 30));
            }
            else if (top == null)
            {
                Theme.Text(g, $"NO SUSPECTS IN THE LAST {app.Settings.HistoryDays} DAYS", Theme.Ui(10.5f, true), Theme.Ok, new RectangleF(tx, r.Y + 18, tw, 16));
                Theme.Text(g, "No hardware disconnects logged", Theme.Ui(19, true), Theme.Fg, new RectangleF(tx, r.Y + 34, tw, 30));
                Theme.Text(g, "DingDetective keeps watching live. The next ding will be caught.", Theme.Ui(12), Theme.SubText, new RectangleF(tx, r.Y + 62, tw, 18));
            }
            else
            {
                Theme.Text(g, $"PRIME SUSPECT \u00B7 LAST {app.Settings.HistoryDays} DAYS", Theme.Ui(10.5f, true), Theme.Mix(tone, Color.White, 0.3f), new RectangleF(tx, r.Y + 16, tw, 16));
                Theme.Text(g, top.Device.Name, Theme.Ui(20, true), Theme.Fg, new RectangleF(tx, r.Y + 32, tw, 30));
                var sb = new StringBuilder();
                sb.Append(Plural(top.Disconnects, "disconnect")).Append(" \u00B7 ").Append(Plural(top.Connects, "reconnect"));
                if (flap) sb.Append($" \u00B7 up to {top.PeakBurst} in {app.Settings.FlapWindowMin} min");
                sb.Append(" \u00B7 last ").Append(When(top.Last));
                Theme.Text(g, sb.ToString(), Theme.Ui(12.5f), Theme.SubText, new RectangleF(tx, r.Y + 62, tw, 18));
                AddHit(new RectangleF(r.X, r.Y, tx + tw - r.X, r.Height), "hero", () => { SelectedKey = top.GroupKey; SelectedEvent = null; selStatsKey = null; Tab = Tab.Suspects; });

                // 30-day sparkline of that device
                var sp = new RectangleF(r.Right - statsW - 200, r.Y + 18, 180, r.Height - 36);
                DrawSpark(g, sp, top.PerDay, tone);
                Theme.Text(g, $"per day, last {top.PerDay.Length} days", Theme.Ui(10), Theme.Faint, new RectangleF(sp.X, sp.Bottom - 2, sp.Width, 14), StringAlignment.Center);
            }

            // live status block
            var st = new RectangleF(r.Right - statsW - 8, r.Y + 12, statsW - 8, r.Height - 24);
            Theme.Fill(g, st, 9, Color.FromArgb(0x14, 0x17, 0x2A));
            bool watching = app.ScreenshotMode || app.Monitor != null;
            var dotC = app.Paused ? Theme.Warn : Theme.Ok;
            float pulse = (float)(0.5 + 0.5 * Math.Sin(DateTime.Now.Millisecond / 1000.0 * Math.PI * 2));
            Theme.Circle(g, new RectangleF(st.X + 14, st.Y + 15, 9, 9), dotC);
            if (!app.Paused) Theme.Circle(g, new RectangleF(st.X + 11 - pulse * 2, st.Y + 12 - pulse * 2, 15 + pulse * 4, 15 + pulse * 4), Color.FromArgb(40, dotC));
            Theme.Text(g, app.Paused ? "Alerts paused" : watching ? "Watching all devices live" : "Starting\u2026", Theme.Ui(12.5f, true), Theme.Fg, new RectangleF(st.X + 32, st.Y + 8, st.Width - 40, 22));
            int today = liveRows.Count(e => e.Time.Date == DateTime.Today);
            Theme.Text(g, $"{Plural(today, "live event")} today \u00B7 {liveRows.Count:N0} in the live log", Theme.Ui(11.5f), Theme.SubText, new RectangleF(st.X + 32, st.Y + 30, st.Width - 40, 18));
            Theme.Text(g, app.HistoryLoading ? "Reading event logs\u2026" : app.HistoryStatus, Theme.Ui(11), Theme.Faint, new RectangleF(st.X + 32, st.Y + 48, st.Width - 40, 16));
        }

        void DrawSpark(Graphics g, RectangleF r, int[] perDay, Color tone)
        {
            if (perDay == null || perDay.Length == 0) return;
            int max = Math.Max(1, perDay.Max());
            float bw = r.Width / perDay.Length;
            float h = r.Height - 14;
            using (var p = new Pen(Color.FromArgb(40, Theme.SubText), 1)) g.DrawLine(p, r.X, r.Y + h, r.Right, r.Y + h);
            for (int i = 0; i < perDay.Length; i++)
            {
                if (perDay[i] == 0) continue;
                float bh = Math.Max(2.5f, h * (float)Math.Sqrt(perDay[i] / (double)max));
                var b = new RectangleF(r.X + i * bw + 1, r.Y + h - bh, Math.Max(1.5f, bw - 2), bh);
                Theme.Fill(g, b, 1.5f, i == perDay.Length - 1 ? tone : Color.FromArgb(170, tone));
            }
        }

        void DrawTabs(Graphics g, float y, float W)
        {
            float x = Pad;
            void TabBtn(Tab t, string label, string count)
            {
                var f = Theme.Ui(13, true);
                float w = Theme.Measure(g, label, f) + Theme.Measure(g, count, Theme.Ui(11.5f, true)) + 48;
                var r = new RectangleF(x, y, w, TabsH);
                bool on = Tab == t;
                string key = "tab_" + t;
                if (on) { Theme.Fill(g, r, 9, Theme.CardActive); Theme.Stroke(g, r, 9, Color.FromArgb(90, Theme.Accent)); }
                else if (IsHover(key)) Theme.Fill(g, r, 9, Theme.CardHover);
                float lw = Theme.Measure(g, label, f);
                Theme.Text(g, label, f, on ? Theme.Fg : Theme.SubText, new RectangleF(r.X + 14, r.Y, lw + 10, r.Height), StringAlignment.Near, StringAlignment.Center, false);
                var cr = new RectangleF(r.X + 14 + lw + 8, r.Y + 9, Theme.Measure(g, count, Theme.Ui(11.5f, true)) + 12, 18);
                Theme.Fill(g, cr, 9, on ? Color.FromArgb(60, Theme.Accent) : Theme.Chip);
                Theme.Text(g, count, Theme.Ui(11.5f, true), on ? Color.FromArgb(0xB8, 0xF5, 0xEC) : Theme.SubText, cr, StringAlignment.Center, StringAlignment.Center, false);
                AddHit(r, key, () => { Tab = t; Invalidate(); });
                x += w + 6;
            }
            TabBtn(Tab.Live, "Live", liveRows.Count.ToString("N0"));
            TabBtn(Tab.History, $"History \u00B7 {app.Settings.HistoryDays} days", app.HistoryLoading ? "\u2026" : histRows.Count.ToString("N0"));
            TabBtn(Tab.Suspects, "Suspects", suspects.Count.ToString("N0"));

            // right side actions
            float rx = W - Pad;
            void Action(string glyph, string label, string key, Action act, bool accent = false)
            {
                var f = Theme.Ui(12.5f, true);
                float w = Theme.Measure(g, label, f) + 46;
                rx -= w;
                var r = new RectangleF(rx, y, w, TabsH);
                if (accent) Theme.FillGradient(g, r, 9, IsHover(key) ? Theme.Mix(Theme.Accent, Color.White, 0.15f) : Theme.Accent, Theme.Accent2, 0f);
                else { Theme.Fill(g, r, 9, IsHover(key) ? Theme.CardHover : Theme.Card); Theme.Stroke(g, r, 9, Theme.Border); }
                var c = accent ? Theme.Bg : Theme.Fg;
                Theme.Glyph(g, glyph, 13, c, new RectangleF(r.X + 10, r.Y, 20, r.Height));
                Theme.Text(g, label, f, c, new RectangleF(r.X + 34, r.Y, w - 38, r.Height), StringAlignment.Near, StringAlignment.Center, false);
                AddHit(r, key, act);
                rx -= 8;
            }
            Action(Theme.GSave, "Export CSV", "a_csv", () =>
            {
                if (Tab == Tab.Live) app.ExportCsv(liveRows.AsEnumerable().Reverse(), "DingDetective-live.csv");
                else app.ExportCsv(histRows.AsEnumerable().Reverse(), "DingDetective-history.csv");
            }, true);
            Action(Theme.GCopy, "Copy for forum", "a_forum", () => { app.CopyForum(); Flash("Copied a forum-ready summary (no serial numbers)"); });
            if (Tab == Tab.Live && liveRows.Count > 0) Action(Theme.GClear, "Clear", "a_clear", () => app.ClearLive());
            else if (Tab != Tab.Live) Action(Theme.GRefresh, "Reload", "a_reload", () => app.LoadHistoryAsync());

            // software filter toggle
            {
                string label = "Software devices";
                var f = Theme.Ui(12);
                float w = Theme.Measure(g, label, f) + 60;
                rx -= w;
                var r = new RectangleF(rx, y, w, TabsH);
                if (IsHover("a_sw")) Theme.Fill(g, r, 9, Theme.CardHover);
                Theme.Text(g, label, f, Theme.SubText, new RectangleF(r.X + 8, r.Y, w - 50, r.Height), StringAlignment.Near, StringAlignment.Center, false);
                Theme.Toggle(g, new RectangleF(r.Right - 44, r.Y + 9, 34, 18), app.Settings.ShowSoftware, IsHover("a_sw"));
                AddHit(r, "a_sw", () => { app.Settings.ShowSoftware = !app.Settings.ShowSoftware; app.SettingsChanged(false); });
            }
        }

        // ---- event list ----------------------------------------------------------------------------

        static readonly float[] ColX = { 18, 106, 230 };

        void DrawEvents(Graphics g, RectangleF r, List<DevEvent> rows)
        {
            float classW = 112, burstW = 108;
            float burstX = r.Right - 16 - burstW, classX = burstX - 10 - classW;
            // header
            var hf = Theme.Ui(10.5f, true);
            Theme.Text(g, "TIME", hf, Theme.Faint, new RectangleF(r.X + ColX[0], r.Y, 90, HeadH));
            Theme.Text(g, "EVENT", hf, Theme.Faint, new RectangleF(r.X + ColX[1], r.Y, 120, HeadH));
            Theme.Text(g, "DEVICE", hf, Theme.Faint, new RectangleF(r.X + ColX[2], r.Y, 200, HeadH));
            Theme.Text(g, "TYPE", hf, Theme.Faint, new RectangleF(classX, r.Y, classW, HeadH));
            Theme.Text(g, $"IN {app.Settings.FlapWindowMin} MIN", hf, Theme.Faint, new RectangleF(burstX, r.Y, burstW, HeadH), StringAlignment.Far);
            using (var p = new Pen(Theme.Border, 1)) g.DrawLine(p, r.X + 12, r.Y + HeadH, r.Right - 12, r.Y + HeadH);

            var body = new RectangleF(r.X, r.Y + HeadH + 1, r.Width, r.Height - HeadH - 2);
            contentH = rows.Count * RowH;
            if (rows.Count == 0)
            {
                DrawEmpty(g, body);
                return;
            }
            var saved = g.Clip;
            g.SetClip(body);
            float off = scroll[Tab];
            int first = Math.Max(0, (int)(off / RowH));
            int last = Math.Min(rows.Count - 1, (int)((off + body.Height) / RowH) + 1);
            DateTime? prevDate = null;
            for (int i = first; i <= last; i++)
            {
                var e = rows[i];
                float y = body.Y + i * RowH - off;
                var rr = new RectangleF(r.X + 6, y + 2, r.Width - 12, RowH - 4);
                string key = "row_" + i;
                bool sel = SelectedEvent == e;
                if (e.Flapping)
                {
                    Theme.Fill(g, rr, 8, Color.FromArgb(sel ? 70 : IsHover(key) ? 55 : 34, Theme.Danger));
                    Theme.Fill(g, new RectangleF(rr.X, rr.Y + 8, 3, rr.Height - 16), 1.5f, Theme.Danger);
                }
                else if (sel) Theme.Fill(g, rr, 8, Theme.CardActive);
                else if (IsHover(key)) Theme.Fill(g, rr, 8, Theme.CardHover);
                if (sel) Theme.Stroke(g, rr, 8, Color.FromArgb(120, e.Flapping ? Theme.Danger : Theme.Accent));

                // time
                bool showDate = Tab == Tab.History || e.Time.Date != DateTime.Today;
                Theme.Text(g, e.Time.ToString("HH:mm:ss"), Theme.Ui(13, true), Theme.Fg, new RectangleF(rr.X + 12, rr.Y + (showDate ? 4 : 0), 96, showDate ? 22 : rr.Height));
                if (showDate) Theme.Text(g, ShortDate(e.Time), Theme.Ui(11), Theme.Faint, new RectangleF(rr.X + 12, rr.Y + 23, 96, 16));
                prevDate = e.Time.Date;

                // kind
                var kc = KindColor(e);
                Theme.Circle(g, new RectangleF(r.X + ColX[1], rr.Y + rr.Height / 2 - 4, 8, 8), kc);
                Theme.Text(g, e.KindLabel, Theme.Ui(12.5f, true), kc, new RectangleF(r.X + ColX[1] + 14, rr.Y, 124, rr.Height));

                // device
                float nx = r.X + ColX[2];
                var gc = new RectangleF(nx, rr.Y + 7, 30, 30);
                Theme.Fill(g, gc, 8, Theme.Chip);
                Theme.Glyph(g, DeviceNames.Glyph(e.Device), 15, e.Flapping ? Theme.Danger : Theme.SubText, gc);
                float nw = classX - nx - 46;
                Theme.Text(g, e.Name, Theme.Ui(13, true), Theme.Fg, new RectangleF(nx + 40, rr.Y + 4, nw, 22));
                Theme.Text(g, SubLine(e), Theme.Ui(11.5f), Theme.Faint, new RectangleF(nx + 40, rr.Y + 23, nw, 17));

                // class chip
                var cl = e.Device.ClassLabel;
                var cf = Theme.Ui(11, true);
                float cw = Math.Min(classW, Theme.Measure(g, cl, cf) + 16);
                var cr = new RectangleF(classX, rr.Y + (rr.Height - 20) / 2, cw, 20);
                Theme.Fill(g, cr, 10, Theme.Chip);
                Theme.Text(g, cl, cf, Theme.SubText, cr, StringAlignment.Center, StringAlignment.Center);

                // burst
                if (e.BurstCount > 0)
                {
                    string bt = e.Flapping ? $"\u00D7{e.BurstCount}  flapping" : $"\u00D7{e.BurstCount}";
                    var bf = Theme.Ui(11.5f, true);
                    float bw = Theme.Measure(g, bt, bf) + 18;
                    var br = new RectangleF(burstX + burstW - bw, rr.Y + (rr.Height - 22) / 2, bw, 22);
                    if (e.Flapping) Theme.Fill(g, br, 11, Theme.Danger);
                    else Theme.Fill(g, br, 11, Theme.Chip);
                    Theme.Text(g, bt, bf, e.Flapping ? Theme.Bg : Theme.SubText, br, StringAlignment.Center, StringAlignment.Center, false);
                }

                var hit = RectangleF.Intersect(rr, body);
                if (hit.Height > 0) AddHit(hit, key, () => SelectEvent(e));
            }
            g.Clip = saved;
            DrawScrollbar(g, body, contentH, scroll[Tab]);
        }

        static string SubLine(DevEvent e)
        {
            var parts = new List<string>();
            var v = e.Device.VendorName;
            if (v != null) parts.Add(v);
            if (e.Device.VidPid != null) parts.Add(e.Device.VidPid);
            if (e.Members.Count > 1) parts.Add($"{e.Members.Count} device nodes");
            if (!string.IsNullOrEmpty(e.Detail)) parts.Add(e.Detail);
            return string.Join("  \u00B7  ", parts);
        }

        static Color KindColor(DevEvent e) =>
            e.Flapping ? Theme.Danger : e.Kind == EvKind.Connected ? Theme.Ok : e.Kind == EvKind.Disconnected ? Theme.Warn : e.Kind == EvKind.Error ? Theme.Danger : Theme.InfoC;

        void DrawEmpty(Graphics g, RectangleF body)
        {
            string title, sub;
            if (Tab == Tab.Live)
            {
                title = "Listening for devices\u2026";
                sub = "Leave DingDetective running (it lives in the tray). The next time Windows plays the connect or disconnect sound, the device shows up here.";
            }
            else if (app.HistoryLoading) { title = "Reading the Windows event logs\u2026"; sub = "Kernel-PnP Device Management, Kernel-PnP Configuration, System and Partition logs."; }
            else { title = $"No device events in the last {app.Settings.HistoryDays} days"; sub = app.HistoryStatus; }
            var ic = new RectangleF(body.X + body.Width / 2 - 32, body.Y + body.Height / 2 - 90, 64, 64);
            Theme.Fill(g, ic, 32, Theme.Chip);
            Theme.Glyph(g, Tab == Tab.Live ? Theme.GSearch : Theme.GHistory, 26, Theme.Accent, ic);
            Theme.Text(g, title, Theme.Ui(16, true), Theme.Fg, new RectangleF(body.X, ic.Bottom + 14, body.Width, 26), StringAlignment.Center);
            DrawWrapped(g, sub, Theme.Ui(12.5f), Theme.SubText, new RectangleF(body.X + 60, ic.Bottom + 44, body.Width - 120, 60), StringAlignment.Center);
        }

        void DrawScrollbar(Graphics g, RectangleF body, float total, float off)
        {
            if (total <= body.Height) return;
            float th = Math.Max(30, body.Height * body.Height / total);
            float ty = body.Y + (body.Height - th) * (off / (total - body.Height));
            Theme.Fill(g, new RectangleF(body.Right - 7, ty, 4, th), 2, Color.FromArgb(90, Theme.SubText));
        }

        // ---- suspects ------------------------------------------------------------------------------

        void DrawSuspects(Graphics g, RectangleF r)
        {
            var body = new RectangleF(r.X, r.Y + 4, r.Width, r.Height - 8);
            if (suspects.Count == 0) { DrawEmpty(g, body); return; }
            contentH = suspects.Count * SusH;
            var saved = g.Clip;
            g.SetClip(body);
            float off = scroll[Tab];
            int first = Math.Max(0, (int)(off / SusH));
            int last = Math.Min(suspects.Count - 1, (int)((off + body.Height) / SusH) + 1);
            int days = app.Settings.HistoryDays;
            for (int i = first; i <= last; i++)
            {
                var s = suspects[i];
                float y = body.Y + i * SusH - off;
                var rr = new RectangleF(r.X + 6, y + 3, r.Width - 12, SusH - 6);
                string key = "sus_" + i;
                bool sel = s.GroupKey == SelectedKey;
                if (s.Flapping) Theme.Fill(g, rr, 9, Color.FromArgb(sel ? 66 : IsHover(key) ? 50 : 30, Theme.Danger));
                else if (sel) Theme.Fill(g, rr, 9, Theme.CardActive);
                else if (IsHover(key)) Theme.Fill(g, rr, 9, Theme.CardHover);
                if (sel) Theme.Stroke(g, rr, 9, Color.FromArgb(120, s.Flapping ? Theme.Danger : Theme.Accent));
                if (s.Flapping) Theme.Fill(g, new RectangleF(rr.X, rr.Y + 10, 3, rr.Height - 20), 1.5f, Theme.Danger);

                Theme.Text(g, "#" + (i + 1), Theme.Ui(15, true), i == 0 ? Theme.Fg : Theme.Faint, new RectangleF(rr.X + 12, rr.Y, 44, rr.Height));
                var gc = new RectangleF(rr.X + 56, rr.Y + (rr.Height - 38) / 2, 38, 38);
                var tone = s.Flapping ? Theme.Danger : Theme.Warn;
                Theme.Fill(g, gc, 10, Color.FromArgb(46, tone));
                Theme.Glyph(g, DeviceNames.Glyph(s.Device), 18, tone, gc);

                float sparkW = 150, statW = 118;
                float sx = rr.Right - 14 - sparkW;
                float statX = sx - 16 - statW;
                float nx = gc.Right + 14, nw = statX - nx - 10;
                Theme.Text(g, s.Device.Name, Theme.Ui(14, true), Theme.Fg, new RectangleF(nx, rr.Y + 8, nw, 24));
                var parts = new List<string> { s.Device.ClassLabel };
                if (s.Device.VendorName != null) parts.Add(s.Device.VendorName);
                if (s.Device.VidPid != null) parts.Add(s.Device.VidPid);
                parts.Add("last " + When(s.Last));
                Theme.Text(g, string.Join("  \u00B7  ", parts), Theme.Ui(11.5f), Theme.Faint, new RectangleF(nx, rr.Y + 31, nw, 18));

                Theme.Text(g, s.Disconnects.ToString("N0"), Theme.Ui(19, true), s.Flapping ? Theme.Danger : Theme.Fg, new RectangleF(statX, rr.Y + 5, statW, 28), StringAlignment.Far);
                Theme.Text(g, s.Flapping ? $"disconnects \u00B7 peak {s.PeakBurst}" : "disconnects", Theme.Ui(11), Theme.Faint, new RectangleF(statX - 30, rr.Y + 33, statW + 30, 16), StringAlignment.Far);
                DrawSpark(g, new RectangleF(sx, rr.Y + 10, sparkW, rr.Height - 6), s.PerDay, tone);

                var hit = RectangleF.Intersect(rr, body);
                if (hit.Height > 0) AddHit(hit, key, () => { SelectedKey = s.GroupKey; SelectedEvent = null; selStatsKey = null; });
            }
            g.Clip = saved;
            DrawScrollbar(g, body, contentH, off);
        }

        // ---- detail panel ----------------------------------------------------------------------------

        Suspect StatsFor(string key)
        {
            if (selStatsKey == key) return selStats;
            selStatsKey = key;
            selLive = null;
            selStats = Suspect.Rank(app.HistoryEvents.Where(e => e.GroupKey == key), app.Settings.HistoryDays, DateTime.Now, true).FirstOrDefault();
            return selStats;
        }

        void DrawDetail(Graphics g, RectangleF r)
        {
            Theme.Fill(g, r, 10, Theme.Card);
            var stats = SelectedKey != null ? StatsFor(SelectedKey) : null;
            var d = SelectedEvent?.Device ?? stats?.Device ?? suspects.FirstOrDefault(s => s.GroupKey == SelectedKey)?.Device
                    ?? liveRows.FirstOrDefault(e => e.GroupKey == SelectedKey)?.Device;
            if (d == null)
            {
                Theme.Text(g, "Select a device", Theme.Ui(15, true), Theme.Fg, new RectangleF(r.X, r.Y + r.Height / 2 - 30, r.Width, 24), StringAlignment.Center);
                Theme.Text(g, "Its details and fixes show up here.", Theme.Ui(12), Theme.SubText, new RectangleF(r.X, r.Y + r.Height / 2 - 4, r.Width, 20), StringAlignment.Center);
                return;
            }
            // refresh "connected now" + timestamps for the selected device
            bool flapping = (SelectedEvent?.Flapping ?? false) || (stats?.Flapping ?? false) || liveRows.Any(e => e.GroupKey == SelectedKey && e.Flapping);
            float x = r.X + 18, w = r.Width - 36, y = r.Y + 18;
            var tone = flapping ? Theme.Danger : Theme.Accent;
            var ic = new RectangleF(x, y, 48, 48);
            Theme.FillCircleGradient(g, ic, tone, Theme.Mix(tone, Color.Black, 0.35f));
            Theme.Glyph(g, DeviceNames.Glyph(d), 21, Theme.Bg, ic);
            float h2 = DrawWrapped(g, d.Name, Theme.Ui(16, true), Theme.Fg, new RectangleF(x + 60, y - 1, w - 60, 44), StringAlignment.Near, 2);
            float py = y + Math.Max(h2, 22) + 3;
            float px = x + 60;
            Theme.Pill(g, d.ClassLabel, px, py, Theme.SubText, Theme.Chip, out float pw);
            px += pw + 6;
            if (selLive == null || !selLive.InstanceId.Equals(d.InstanceId, StringComparison.OrdinalIgnoreCase))
                selLive = DeviceCatalog.Get(d.InstanceId, refresh: !app.ScreenshotMode); // fresh "connected now" state
            var live = selLive;
            bool connected = app.ScreenshotMode ? d.Present : live.Present;
            Theme.Pill(g, connected ? "Connected now" : "Not connected", px, py, connected ? Theme.Bg : Theme.SubText, connected ? Theme.Ok : Theme.Chip, out _);
            y = Math.Max(ic.Bottom, py + 18) + 16;

            if (flapping)
            {
                int peak = Math.Max(stats?.PeakBurst ?? 0, SelectedEvent?.BurstCount ?? 0);
                var fr = new RectangleF(x, y, w, 52);
                Theme.Fill(g, fr, 9, Color.FromArgb(40, Theme.Danger));
                Theme.Stroke(g, fr, 9, Color.FromArgb(110, Theme.Danger));
                Theme.Glyph(g, Theme.GWarning, 16, Theme.Danger, new RectangleF(fr.X + 8, fr.Y, 28, fr.Height));
                Theme.Text(g, "Flapping", Theme.Ui(13, true), Theme.Fg, new RectangleF(fr.X + 40, fr.Y + 7, fr.Width - 50, 20));
                Theme.Text(g, $"Up to {peak} connect/disconnect events in {app.Settings.FlapWindowMin} minutes", Theme.Ui(11.5f), Color.FromArgb(0xFF, 0xC9, 0xC9), new RectangleF(fr.X + 40, fr.Y + 26, fr.Width - 50, 18));
                y = fr.Bottom + 12;
            }

            float kvY = y;
            void KV(string k, string v)
            {
                if (string.IsNullOrEmpty(v)) return;
                Theme.Text(g, k, Theme.Ui(11.5f), Theme.Faint, new RectangleF(x, kvY, 104, 24));
                Theme.Text(g, v, Theme.Ui(12, true), Theme.Fg, new RectangleF(x + 106, kvY, w - 106, 24));
                kvY += 24;
            }
            KV("Vendor", d.VendorName);
            KV("VID : PID", d.VidPid);
            KV("Location", PrettyLocation(d.Top.Location ?? d.Location));
            if (!string.IsNullOrEmpty(d.Top.ParentId))
            {
                var parent = DeviceCatalog.Get(d.Top.ParentId);
                KV("Plugged into", parent.Known ? parent.Name : null);
            }
            if (stats != null)
                KV($"Last {app.Settings.HistoryDays} days", $"{Plural(stats.Disconnects, "disconnect")}, {Plural(stats.Connects, "connect")}");
            var la = live.LastArrival ?? d.LastArrival; var lr = live.LastRemoval ?? d.LastRemoval;
            KV("Last arrived", la.HasValue ? When(la.Value) : null);
            KV("Last removed", lr.HasValue ? When(lr.Value) : null);
            KV("Device ID", app.ScreenshotMode ? DeviceNames.Mask(d.InstanceId) : d.InstanceId);
            if (SelectedEvent != null) KV("Logged by", SelectedEvent.Source + (SelectedEvent.Members.Count > 1 ? $" ({SelectedEvent.Members.Count} nodes)" : ""));
            y = kvY + 12;

            // buttons
            float bw = (w - 8) / 2;
            Button(g, new RectangleF(x, y, bw, 34), Theme.GOpen, "Device Manager", "d_devmgr", () => AppController.OpenInDeviceManager(live.Known ? live : d));
            Button(g, new RectangleF(x + bw + 8, y, bw, 34), Theme.GCopy, "Copy details", "d_copy", () =>
            {
                try { Clipboard.SetText(DetailsText(d, stats)); } catch { }
                Flash("Device details copied");
            });
            y += 42;
            bool watched = app.IsWatched(SelectedKey);
            var wr = new RectangleF(x, y, w, 38);
            if (IsHover("d_watch")) Theme.Fill(g, wr, 9, Theme.CardHover);
            Theme.Stroke(g, wr, 9, watched ? Color.FromArgb(120, Theme.Accent) : Theme.Border);
            Theme.Glyph(g, Theme.GBell, 14, watched ? Theme.Accent : Theme.SubText, new RectangleF(wr.X + 8, wr.Y, 26, wr.Height));
            Theme.Text(g, "Alert me about this device", Theme.Ui(12), Theme.Fg, new RectangleF(wr.X + 38, wr.Y, wr.Width - 90, wr.Height));
            Theme.Toggle(g, new RectangleF(wr.Right - 46, wr.Y + 10, 36, 18), watched, IsHover("d_watch"));
            var key = SelectedKey;
            AddHit(wr, "d_watch", () => app.ToggleWatch(d, key));
            y = wr.Bottom + 14;

            // tips
            if (r.Bottom - y > 70)
            {
                var tr = new RectangleF(x, y, w, r.Bottom - 16 - y);
                Theme.Fill(g, tr, 9, Color.FromArgb(0x14, 0x17, 0x2A));
                Theme.Text(g, "HOW TO STOP THE DING", Theme.Ui(10.5f, true), Theme.Faint, new RectangleF(tr.X + 12, tr.Y + 8, tr.Width - 24, 18));
                float ty = tr.Y + 30;
                foreach (var tip in Tips(d, flapping))
                {
                    if (ty + 18 > tr.Bottom - 4) break;
                    Theme.Circle(g, new RectangleF(tr.X + 14, ty + 7, 4, 4), Theme.Accent);
                    float th = DrawWrapped(g, tip, Theme.Ui(11.5f), Theme.SubText, new RectangleF(tr.X + 26, ty, tr.Width - 38, tr.Bottom - 4 - ty), StringAlignment.Near, 2);
                    ty += th + 4;
                }
            }
        }

        static IEnumerable<string> Tips(DeviceInfo d, bool flapping)
        {
            var u = d.InstanceId.ToUpperInvariant();
            var n = d.Name.ToLowerInvariant();
            if (u.StartsWith("BTH") || d.ClassName == "Bluetooth" || u.Contains("{00001812"))
            {
                yield return "Wireless device dropping out: charge it, move it closer, or turn it off when not in use.";
                yield return "Remove it in Settings \u203A Bluetooth & devices and pair it again.";
            }
            else if (u.StartsWith("USB") || u.StartsWith("HID"))
            {
                yield return "Try another USB port (rear ports on the motherboard are best) and another cable.";
                yield return "Turn off USB selective suspend: Power Options \u203A Change plan settings \u203A Advanced.";
                if (n.Contains("hub") || n.Contains("receiver")) yield return "Avoid unpowered hubs and long extension cables.";
            }
            else if (u.StartsWith("DISPLAY"))
            {
                yield return "A monitor waking up or sleeping counts as a reconnect. Try another cable or input.";
            }
            if (flapping) yield return "Phones on charge and failing cables reconnect constantly. Unplug it to confirm.";
            yield return "Still unsure? Unplug it for a day and see whether the ding stops.";
        }

        string DetailsText(DeviceInfo d, Suspect s)
        {
            var sb = new StringBuilder();
            sb.AppendLine(d.Name);
            sb.AppendLine("Type: " + d.ClassLabel);
            if (d.VendorName != null) sb.AppendLine("Vendor: " + d.VendorName);
            if (d.VidPid != null) sb.AppendLine("VID:PID: " + d.VidPid);
            var loc = PrettyLocation(d.Top.Location ?? d.Location);
            if (loc != null) sb.AppendLine("Location: " + loc);
            if (s != null) sb.AppendLine($"Last {app.Settings.HistoryDays} days: {s.Disconnects} disconnects, {s.Connects} connects" + (s.Flapping ? $", flapping (peak {s.PeakBurst} in {app.Settings.FlapWindowMin} min)" : ""));
            sb.AppendLine("Device ID: " + d.InstanceId);
            return sb.ToString();
        }

        void Button(Graphics g, RectangleF r, string glyph, string text, string key, Action act)
        {
            Theme.Fill(g, r, 9, IsHover(key) ? Theme.CardHover : Theme.Chip);
            Theme.Stroke(g, r, 9, Theme.Border);
            var f = Theme.Ui(12, true);
            float tw = Theme.Measure(g, text, f) + 22;
            float sx = r.X + (r.Width - tw) / 2;
            Theme.Glyph(g, glyph, 12, Theme.Accent, new RectangleF(sx - 4, r.Y, 18, r.Height));
            Theme.Text(g, text, f, Theme.Fg, new RectangleF(sx + 18, r.Y, tw, r.Height), StringAlignment.Near, StringAlignment.Center, false);
            AddHit(r, key, act);
        }

        // ---- helpers -------------------------------------------------------------------------------

        public static string PrettyLocation(string loc)
        {
            if (string.IsNullOrEmpty(loc)) return null;
            var m = Regex.Match(loc, @"Port_#0*(\d+)\.Hub_#0*(\d+)", RegexOptions.IgnoreCase);
            if (m.Success) return $"USB port {m.Groups[1].Value} on hub {m.Groups[2].Value}";
            if (loc.Length > 48) return null;
            return loc;
        }

        public static string Plural(int n, string word) => n.ToString("N0") + " " + word + (n == 1 ? "" : "s");

        public static string ShortDate(DateTime t)
        {
            if (t.Date == DateTime.Today) return "today";
            if (t.Date == DateTime.Today.AddDays(-1)) return "yesterday";
            return t.ToString("ddd d MMM", CultureInfo.InvariantCulture);
        }

        public static string When(DateTime t)
        {
            if (t.Date == DateTime.Today) return "today " + t.ToString("HH:mm");
            if (t.Date == DateTime.Today.AddDays(-1)) return "yesterday " + t.ToString("HH:mm");
            return t.ToString("d MMM HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>Word-wrapped text (max lines, last one ellipsized). Returns the height used.</summary>
        public static float DrawWrapped(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, int maxLines = 4)
        {
            var words = (s ?? "").Split(' ');
            var lines = new List<string>();
            var cur = "";
            foreach (var w in words)
            {
                var t = cur.Length == 0 ? w : cur + " " + w;
                if (Theme.Measure(g, t, f) > r.Width - 6 && cur.Length > 0) { lines.Add(cur); cur = w; }
                else cur = t;
            }
            if (cur.Length > 0) lines.Add(cur);
            if (lines.Count > maxLines)
            {
                lines[maxLines - 1] = string.Join(" ", lines.Skip(maxLines - 1));
                lines.RemoveRange(maxLines, lines.Count - maxLines);
            }
            float lh = f.Size * 1.38f;
            for (int i = 0; i < lines.Count; i++)
                Theme.Text(g, lines[i], f, c, new RectangleF(r.X, r.Y + i * lh, r.Width, lh), h, StringAlignment.Near);
            return lines.Count * lh;
        }
    }
}
