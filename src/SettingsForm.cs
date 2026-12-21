using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace DingDetective
{
    internal sealed class SettingsForm : CanvasForm
    {
        readonly AppController app;
        const float W = 560, Pad = 22;
        float height = 690;
        /// <summary>Screenshot mode shows this instead of the real path (keeps user names out of public images).</summary>
        public string DisplaySoundPath;

        public SettingsForm(AppController app)
        {
            this.app = app;
            Text = "DingDetective settings";
            DragHeight = 48;
            ShowInTaskbar = false;
            Icon = Theme.LoadIcon(32);
            KeyPreview = true;
        }

        public override SizeF LogicalSize => new SizeF(W, height);

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        Settings S => app.Settings;
        void Changed(bool reload = false) { app.SettingsChanged(reload); Invalidate(); }

        protected override void Render(Graphics g)
        {
            DrawTitleBar(g, "Settings", null, false, Close);
            float y = 60;

            y = Section(g, "Alerts", y);
            var card = new RectangleF(Pad, y, W - 2 * Pad, 0);
            float cy = y;
            cy = ToggleRow(g, cy, "Pop-up when a device connects or disconnects", "Small card in the corner with the device name and time", S.ToastOn, () => { S.ToastOn = !S.ToastOn; Changed(); });
            cy = SegRow(g, cy, "Alert for", new[] { "Every device", "Only flapping", "Only watched" }, (int)S.Alerts, i => { S.Alerts = (AlertMode)i; Changed(); });
            cy = ToggleRow(g, cy, "Play my own sound", "A .wav file of your choice (or the Windows chime)", S.SoundOn, () => { S.SoundOn = !S.SoundOn; Changed(); });
            // sound file row
            {
                var r = new RectangleF(Pad + 16, cy + 2, W - 2 * Pad - 32, 34);
                string shown = DisplaySoundPath ?? (string.IsNullOrEmpty(S.SoundFile) ? "Windows chime (no file chosen)" : S.SoundFile);
                var box = new RectangleF(r.X, r.Y, r.Width - 172, r.Height);
                Theme.Fill(g, box, 8, Theme.Bg);
                Theme.Stroke(g, box, 8, Theme.Border);
                Theme.Glyph(g, Theme.GVolume, 13, Theme.Faint, new RectangleF(box.X + 6, box.Y, 24, box.Height));
                Theme.Text(g, shown, Theme.Ui(12), S.SoundOn ? Theme.Fg : Theme.Faint, new RectangleF(box.X + 32, box.Y, box.Width - 38, box.Height));
                SmallBtn(g, new RectangleF(box.Right + 8, r.Y, 78, r.Height), "Browse", "s_browse", Browse);
                SmallBtn(g, new RectangleF(box.Right + 94, r.Y, 78, r.Height), "Test", "s_test", () => AppController.PlaySound(S.SoundFile));
                cy = r.Bottom + 14;
            }
            card.Height = cy - y;
            y = cy + 10;

            y = Section(g, "Detection", y);
            y = SegRow(g, y, "Flapping = this many events", new[] { "3", "4", "5", "8" }, Array.IndexOf(new[] { 3, 4, 5, 8 }, S.FlapThreshold),
                i => { S.FlapThreshold = new[] { 3, 4, 5, 8 }[i]; Changed(true); });
            y = SegRow(g, y, "\u2026within", new[] { "2 min", "10 min", "30 min", "60 min" }, Array.IndexOf(new[] { 2, 10, 30, 60 }, S.FlapWindowMin),
                i => { S.FlapWindowMin = new[] { 2, 10, 30, 60 }[i]; Changed(true); });
            y = SegRow(g, y, "History to read", new[] { "7 days", "30 days", "90 days" }, Array.IndexOf(new[] { 7, 30, 90 }, S.HistoryDays),
                i => { S.HistoryDays = new[] { 7, 30, 90 }[i]; Changed(true); });
            y = ToggleRow(g, y, "Show software and virtual devices", "Audio endpoints, volume snapshots, virtual adapters (no sound)", S.ShowSoftware, () => { S.ShowSoftware = !S.ShowSoftware; Changed(); });
            y += 10;

            y = Section(g, "App", y);
            bool startup = app.ScreenshotMode ? true : Startup.IsEnabled;
            y = ToggleRow(g, y, "Start with Windows", "Starts quietly in the tray, so no ding goes unrecorded", startup, () => { Startup.Set(!startup); Invalidate(); });
            y = ToggleRow(g, y, "Keep watching in the tray when closed", "The \u00D7 button hides the window instead of exiting", S.CloseToTray, () => { S.CloseToTray = !S.CloseToTray; Changed(); });

            y += 8;
            Theme.Text(g, app.ScreenshotMode ? @"Settings: C:\Users\You\AppData\Roaming\DingDetective\settings.ini" : "Settings: " + Settings.FilePath,
                Theme.Ui(11), Theme.Faint, new RectangleF(Pad, y, W - 2 * Pad, 18));
            Theme.Text(g, "DingDetective 1.0  \u00B7  free & open source (MIT)", Theme.Ui(11), Theme.Faint, new RectangleF(Pad, y + 18, W - 2 * Pad, 18));
            y += 48;
            if (Math.Abs(y - height) > 1) { height = y; if (IsHandleCreated) BeginInvoke((Action)ApplySize); }
        }

        void Browse()
        {
            using (var dlg = new OpenFileDialog { Filter = "WAV sound (*.wav)|*.wav", Title = "Choose the alert sound" })
            {
                try { dlg.InitialDirectory = File.Exists(S.SoundFile) ? Path.GetDirectoryName(S.SoundFile) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media"); } catch { }
                if (dlg.ShowDialog(this) == DialogResult.OK) { S.SoundFile = dlg.FileName; S.SoundOn = true; Changed(); }
            }
        }

        float Section(Graphics g, string title, float y)
        {
            SectionLabel(g, title, Pad, y, 300);
            return y + 24;
        }

        float ToggleRow(Graphics g, float y, string title, string sub, bool on, Action toggle)
        {
            var r = new RectangleF(Pad, y, W - 2 * Pad, 52);
            string key = "t_" + title;
            Theme.Fill(g, r, 9, IsHover(key) ? Theme.CardHover : Theme.Card);
            Theme.Text(g, title, Theme.Ui(13, true), Theme.Fg, new RectangleF(r.X + 16, r.Y + 7, r.Width - 90, 20));
            Theme.Text(g, sub, Theme.Ui(11.5f), Theme.Faint, new RectangleF(r.X + 16, r.Y + 27, r.Width - 90, 18));
            Theme.Toggle(g, new RectangleF(r.Right - 16 - 40, r.Y + 16, 40, 20), on, IsHover(key));
            AddHit(r, key, toggle);
            return r.Bottom + 6;
        }

        float SegRow(Graphics g, float y, string title, string[] options, int sel, Action<int> pick)
        {
            var r = new RectangleF(Pad, y, W - 2 * Pad, 48);
            Theme.Fill(g, r, 9, Theme.Card);
            Theme.Text(g, title, Theme.Ui(13, true), Theme.Fg, new RectangleF(r.X + 16, r.Y, 190, r.Height));
            float segW = r.Width - 16 - 196;
            var seg = new RectangleF(r.Right - 10 - segW, r.Y + 8, segW, 32);
            Theme.Fill(g, seg, 8, Theme.Bg);
            float ow = segW / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                var o = new RectangleF(seg.X + i * ow + 3, seg.Y + 3, ow - 6, seg.Height - 6);
                string key = "seg_" + title + i;
                if (i == sel) Theme.FillGradient(g, o, 6, Theme.Accent, Theme.Accent2, 0f);
                else if (IsHover(key)) Theme.Fill(g, o, 6, Theme.CardHover);
                Theme.Text(g, options[i], Theme.Ui(11.5f, true), i == sel ? Theme.Bg : Theme.SubText, o, StringAlignment.Center, StringAlignment.Center);
                int idx = i;
                AddHit(o, key, () => pick(idx));
            }
            return r.Bottom + 6;
        }

        void SmallBtn(Graphics g, RectangleF r, string text, string key, Action act)
        {
            Theme.Fill(g, r, 8, IsHover(key) ? Theme.CardHover : Theme.Chip);
            Theme.Stroke(g, r, 8, Theme.Border);
            Theme.Text(g, text, Theme.Ui(12, true), Theme.Fg, r, StringAlignment.Center, StringAlignment.Center, false);
            AddHit(r, key, act);
        }
    }
}
