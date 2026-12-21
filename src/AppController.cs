using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DingDetective
{
    /// <summary>Owns the monitor, settings, event lists, tray icon and all windows.</summary>
    internal sealed class AppController : ApplicationContext
    {
        public readonly Settings Settings;
        public DeviceMonitor Monitor;
        public readonly List<DevEvent> Live = new List<DevEvent>();         // oldest -> newest
        public List<DevEvent> HistoryEvents = new List<DevEvent>();         // oldest -> newest
        public List<Suspect> Suspects = new List<Suspect>();
        public bool HistoryLoading;
        public string HistoryStatus = "Reading Windows event logs\u2026";
        public int HistoryRaw;
        public DateTime? HistoryOldest;
        public bool Paused;
        public readonly bool ScreenshotMode;
        public readonly DateTime StartedAt = DateTime.Now;
        public event Action StateChanged;

        readonly SynchronizationContext ui;
        NotifyIcon tray;
        MainForm main;
        SettingsForm settingsForm;
        TrayMenuForm trayMenu;
        Toast toast;

        public AppController(bool screenshotMode, bool startHidden)
        {
            ScreenshotMode = screenshotMode;
            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            // Screenshot mode always shows the default settings and never writes anything.
            Settings = screenshotMode ? new Settings { ReadOnly = true, IsNew = false } : Settings.Load();
            if (screenshotMode) return;
            if (Settings.IsNew) Settings.Save();

            LoadLiveLog();
            Monitor = new DeviceMonitor();
            Monitor.Changed += OnChanges;
            tray = new NotifyIcon { Icon = Theme.LoadIcon(SystemInformation.SmallIconSize.Width), Visible = true, Text = "DingDetective" };
            tray.MouseUp += Tray_MouseUp;
            LoadHistoryAsync();
            if (!startHidden) ShowMain();
            UpdateTray();
        }

        // ---- data ----------------------------------------------------------------------------------

        public IEnumerable<DevEvent> VisibleLive => Live.Where(e => Settings.ShowSoftware || !e.Software);
        public IEnumerable<DevEvent> VisibleHistory => HistoryEvents.Where(e => Settings.ShowSoftware || !e.Software);
        public List<Suspect> VisibleSuspects => Suspects.Where(s => Settings.ShowSoftware || !s.Software).ToList();

        public void LoadHistoryAsync()
        {
            if (HistoryLoading) return;
            HistoryLoading = true;
            HistoryStatus = "Reading Windows event logs\u2026";
            StateChanged?.Invoke();
            int days = Settings.HistoryDays;
            Task.Run(() => BuildHistory(days, Settings)).ContinueWith(t => ui.Post(_ =>
            {
                HistoryLoading = false;
                if (t.Exception != null) HistoryStatus = "Could not read the event logs: " + t.Exception.GetBaseException().Message;
                else ApplyHistory(t.Result);
                UpdateTray();
                StateChanged?.Invoke();
            }, null));
        }

        public sealed class HistoryData
        {
            public List<DevEvent> Events; public List<Suspect> Suspects; public int Raw; public DateTime? Oldest; public string Status;
        }

        /// <summary>Reads + groups + flags the event-log history. Thread-safe; also used by screenshot and self-test modes.</summary>
        public static HistoryData BuildHistory(int days, Settings s)
        {
            var r = History.Read(days);
            var events = EventPipeline.Group(r.Changes, id => DeviceCatalog.Get(id));
            EventPipeline.MarkFlapping(events, s.FlapWindow, s.FlapThreshold);
            var suspects = Suspect.Rank(events, days, DateTime.Now, true);
            string status = r.Errors.Count > 0 && r.LogsRead == 0 ? "Could not read the event logs (" + r.Errors[0] + ")"
                : $"{r.Changes.Count:N0} device events from {r.LogsRead} Windows logs";
            return new HistoryData { Events = events, Suspects = suspects, Raw = r.Changes.Count, Oldest = r.OldestAvailable, Status = status };
        }

        public void ApplyHistory(HistoryData h)
        {
            HistoryEvents = h.Events;
            Suspects = h.Suspects;
            HistoryRaw = h.Raw;
            HistoryOldest = h.Oldest;
            HistoryStatus = h.Status;
        }

        void OnChanges(List<RawChange> raw)
        {
            // Refresh what we know about arriving devices (names can change after driver install).
            foreach (var c in raw) if (c.Kind == EvKind.Connected) DeviceCatalog.Get(c.InstanceId, refresh: true);
            var events = EventPipeline.Group(raw, id => DeviceCatalog.Get(id));
            if (events.Count == 0) return;
            Live.AddRange(events);
            if (Live.Count > 5000) Live.RemoveRange(0, Live.Count - 5000);
            EventPipeline.MarkFlapping(Live, Settings.FlapWindow, Settings.FlapThreshold);
            AppendLiveLog(events);
            foreach (var e in events) Alert(e);
            UpdateTray();
            StateChanged?.Invoke();
        }

        public bool IsWatched(string groupKey) => groupKey != null && Settings.Watched.ContainsKey(groupKey);

        public void ToggleWatch(DeviceInfo d, string groupKey)
        {
            if (groupKey == null) return;
            if (Settings.Watched.ContainsKey(groupKey)) Settings.Watched.Remove(groupKey);
            else Settings.Watched[groupKey] = d?.Name ?? groupKey;
            Settings.Save();
            StateChanged?.Invoke();
        }

        public bool ShouldAlert(DevEvent e)
        {
            if (Paused) return false;
            if (e.Kind != EvKind.Connected && e.Kind != EvKind.Disconnected) return false;
            if (IsWatched(e.GroupKey)) return true;
            if (e.Software && !Settings.ShowSoftware) return false;
            switch (Settings.Alerts)
            {
                case AlertMode.Flapping: return e.Flapping;
                case AlertMode.Watched: return false;
                default: return true;
            }
        }

        void Alert(DevEvent e)
        {
            if (!ShouldAlert(e)) return;
            if (Settings.ToastOn)
            {
                if (toast == null) toast = new Toast();
                toast.Show(ToastFor(e, Settings));
            }
            if (Settings.SoundOn) PlaySound(Settings.SoundFile);
        }

        public static ToastInfo ToastFor(DevEvent e, Settings s)
        {
            var d = e.Device;
            var parts = new List<string> { d.ClassLabel };
            if (d.VendorName != null) parts.Add(d.VendorName);
            if (d.VidPid != null) parts.Add(d.VidPid);
            string sub = string.Join("  \u00B7  ", parts);
            if (e.Flapping) sub = $"{e.BurstCount}\u00D7 in {s.FlapWindowMin} min  \u00B7  " + sub;
            return new ToastInfo
            {
                Caption = (e.Flapping ? "FLAPPING \u00B7 " : "") + e.KindLabel.ToUpperInvariant() + "  \u00B7  " + e.Time.ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                Title = d.Name,
                Sub = sub,
                Glyph = DeviceNames.Glyph(d),
                Tone = e.Flapping ? Theme.Danger : e.Kind == EvKind.Connected ? Theme.Ok : Theme.Warn,
            };
        }

        public static void PlaySound(string file)
        {
            try
            {
                if (!string.IsNullOrEmpty(file) && File.Exists(file))
                {
                    var p = new SoundPlayer(file);
                    p.Play();
                }
                else SystemSounds.Asterisk.Play();
            }
            catch { SystemSounds.Asterisk.Play(); }
        }

        // ---- persisted live log ------------------------------------------------------------------------

        void AppendLiveLog(List<DevEvent> events)
        {
            if (Settings.ReadOnly) return;
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                var sb = new StringBuilder();
                foreach (var e in events)
                    sb.Append(e.Time.ToString("o", CultureInfo.InvariantCulture)).Append('\t').Append((int)e.Kind).Append('\t')
                      .Append(Clean(e.Source)).Append('\t').Append(Clean(e.Detail)).Append('\t').Append(string.Join("|", e.Members)).Append("\r\n");
                File.AppendAllText(Settings.LogPath, sb.ToString(), new UTF8Encoding(false));
                var fi = new FileInfo(Settings.LogPath);
                if (fi.Length > 2_000_000)
                {
                    var lines = File.ReadAllLines(Settings.LogPath);
                    File.WriteAllLines(Settings.LogPath, lines.Skip(lines.Length / 2), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        /// <summary>Loads the persisted live log (events seen while DingDetective was running before).</summary>
        public static List<DevEvent> ReadLiveLog(int max = 2000)
        {
            var list = new List<DevEvent>();
            try
            {
                if (!File.Exists(Settings.LogPath)) return list;
                foreach (var line in File.ReadAllLines(Settings.LogPath, Encoding.UTF8).Reverse().Take(max).Reverse())
                {
                    var f = line.Split('\t');
                    if (f.Length < 5) continue;
                    if (!DateTime.TryParse(f[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t)) continue;
                    if (!int.TryParse(f[1], out int k)) continue;
                    var members = f[4].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    if (members.Count == 0) continue;
                    var infos = members.Select(m => DeviceCatalog.Get(m)).ToList();
                    var best = infos.OrderByDescending(DeviceNames.TitleScore).First();
                    list.Add(new DevEvent
                    {
                        Time = t, Kind = (EvKind)k, Source = f[2], Detail = f[3], Members = members, Device = best,
                        GroupKey = DeviceNames.GroupKey(best), Software = infos.All(i => i.IsSoftware),
                    });
                }
            }
            catch { }
            return list;
        }

        void LoadLiveLog()
        {
            Live.AddRange(ReadLiveLog());
            EventPipeline.MarkFlapping(Live, Settings.FlapWindow, Settings.FlapThreshold);
        }

        public void ClearLive()
        {
            Live.Clear();
            try { if (!Settings.ReadOnly && File.Exists(Settings.LogPath)) File.Delete(Settings.LogPath); } catch { }
            StateChanged?.Invoke();
        }

        // ---- actions -----------------------------------------------------------------------------------

        public void ExportCsv(IEnumerable<DevEvent> events, string suggestedName)
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = suggestedName,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            })
            {
                if (dlg.ShowDialog(main) != DialogResult.OK) return;
                try { Csv.Export(dlg.FileName, events); }
                catch (Exception ex) { MessageBox.Show(main, "Could not save the file:\n" + ex.Message, "DingDetective", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        public void CopyForum()
        {
            var recent = VisibleLive.Concat(VisibleHistory).OrderByDescending(e => e.Time).Where(e => e.Kind != EvKind.Info).ToList();
            var text = ForumText.Build(VisibleSuspects, recent, Settings.HistoryDays, Settings.FlapWindowMin);
            try { Clipboard.SetText(text); } catch { }
        }

        public static void OpenInDeviceManager(DeviceInfo d)
        {
            try
            {
                // Prefer the physical device (e.g. "Xbox Wireless Controller") over one of its sub-nodes.
                var target = d?.Physical != null && d.Physical.Present ? d.Physical : d;
                if (target != null && target.Present && !string.IsNullOrEmpty(target.InstanceId))
                    Process.Start(new ProcessStartInfo("rundll32.exe", "devmgr.dll,DeviceProperties_RunDLL /DeviceID \"" + target.InstanceId + "\"") { UseShellExecute = false });
                else
                    Process.Start(new ProcessStartInfo("devmgmt.msc") { UseShellExecute = true });
            }
            catch { }
        }

        // ---- windows / tray ------------------------------------------------------------------------------

        void UpdateTray()
        {
            if (tray == null) return;
            int today = VisibleLive.Count(e => e.Time.Date == DateTime.Today && e.Kind != EvKind.Info);
            var s = Paused ? "DingDetective \u2013 alerts paused" : "DingDetective \u2013 watching";
            s += $"\n{today} device event{(today == 1 ? "" : "s")} today";
            tray.Text = s.Length > 63 ? s.Substring(0, 63) : s;
        }

        void Tray_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) ShowMain();
            else if (e.Button == MouseButtons.Right)
            {
                if (trayMenu == null) trayMenu = new TrayMenuForm(this);
                trayMenu.ShowAt(Cursor.Position);
            }
        }

        public void ShowMain()
        {
            if (main == null || main.IsDisposed) { main = new MainForm(this); main.FormClosed += (s, e) => main = null; }
            if (!main.Visible) main.Show();
            if (main.WindowState == FormWindowState.Minimized) main.WindowState = FormWindowState.Normal;
            main.Activate();
        }

        public void ShowSettings()
        {
            if (settingsForm == null || settingsForm.IsDisposed) { settingsForm = new SettingsForm(this); settingsForm.FormClosed += (s, e) => settingsForm = null; }
            if (main != null && main.Visible)
            {
                var c = main.Bounds;
                var ps = settingsForm.PixelSize;
                settingsForm.Location = new Point(c.X + (c.Width - ps.Width) / 2, c.Y + Math.Max(0, (c.Height - ps.Height) / 2));
            }
            else settingsForm.StartPosition = FormStartPosition.CenterScreen;
            settingsForm.Show();
            settingsForm.Activate();
        }

        public void SettingsChanged(bool reloadHistory)
        {
            Settings.Save();
            EventPipeline.MarkFlapping(Live, Settings.FlapWindow, Settings.FlapThreshold);
            if (reloadHistory) LoadHistoryAsync();
            UpdateTray();
            StateChanged?.Invoke();
        }

        public void TogglePause() { Paused = !Paused; UpdateTray(); StateChanged?.Invoke(); }

        public void ExitApp()
        {
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Monitor?.Dispose();
            toast?.Dispose();
            ExitThread();
        }
    }
}
