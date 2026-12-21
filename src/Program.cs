using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DingDetective
{
    internal static class Program
    {
        const string MutexName = "Local\\DingDetective.SingleInstance.8c41d2";
        const string ShowEventName = "Local\\DingDetective.Show.8c41d2";
        const string QuitEventName = "Local\\DingDetective.Quit.8c41d2";

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string Arg(string name)
            {
                int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
                return i < 0 ? null : i + 1 < args.Length ? args[i + 1] : "";
            }

            var shot = Arg("--screenshot");
            if (shot != null) return Screenshots.Run(Path.GetFullPath(shot.Length > 0 ? shot : "docs"));
            var test = Arg("--selftest");
            if (test != null) return SelfTest.Run(test.Length > 0 ? Path.GetFullPath(test) : null);

            bool quit = args.Any(a => a.Equals("--quit", StringComparison.OrdinalIgnoreCase));
            bool background = args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase) ||
                                            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            using (var mutex = new Mutex(true, MutexName, out bool first))
            {
                if (!first)
                {
                    try { using (var ev = EventWaitHandle.OpenExisting(quit ? QuitEventName : ShowEventName)) ev.Set(); } catch { }
                    return 0;
                }
                if (quit) return 0;

                using (var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                using (var quitEv = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName))
                {
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    var app = new AppController(false, background);
                    var ui = SynchronizationContext.Current;
                    var waiter = new Thread(() =>
                    {
                        var handles = new WaitHandle[] { showEv, quitEv };
                        while (true)
                        {
                            int i;
                            try { i = WaitHandle.WaitAny(handles); } catch { return; }
                            if (i == 0) ui.Post(_ => app.ShowMain(), null);
                            else { ui.Post(_ => app.ExitApp(), null); return; }
                        }
                    }) { IsBackground = true, Name = "DingDetective instance signal" };
                    waiter.Start();
                    Application.Run(app);
                }
            }
            return 0;
        }
    }

    /// <summary>
    /// --screenshot &lt;folder&gt;: renders the real UI at 2x with this PC's real event-log history and the real
    /// persisted live log, then exits. Device IDs are masked (no serials / MAC addresses).
    /// </summary>
    internal static class Screenshots
    {
        public static int Run(string dir)
        {
            Directory.CreateDirectory(dir);
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var app = new AppController(true, true);
            const float S = 2f;

            app.ApplyHistory(AppController.BuildHistory(app.Settings.HistoryDays, app.Settings));
            app.Live.AddRange(AppController.ReadLiveLog());
            EventPipeline.MarkFlapping(app.Live, app.Settings.FlapWindow, app.Settings.FlapThreshold);
            var top = app.VisibleSuspects.FirstOrDefault();

            using (var main = new MainForm(app))
            {
                // main.png: the "Suspects" ranking with the prime suspect selected
                main.Tab = Tab.Suspects;
                main.Rebuild();
                main.SelectSuspect(0);
                Save(main.RenderToBitmap(S), Path.Combine(dir, "main.png"));

                // history.png: the event-log history, scrolled to the latest flapping hardware event
                main.Tab = Tab.History;
                var flapEv = app.VisibleHistory.Where(e => e.Flapping && e.Kind == EvKind.Disconnected && IsUsbOrBt(e)).OrderByDescending(e => e.Time).FirstOrDefault()
                             ?? app.VisibleHistory.OrderByDescending(e => e.Time).FirstOrDefault();
                if (flapEv != null) { main.SelectEvent(flapEv); main.ScrollTo(flapEv); }
                Save(main.RenderToBitmap(S), Path.Combine(dir, "history.png"));

                main.Tab = Tab.Live;
                var firstLive = app.VisibleLive.OrderByDescending(e => e.Time).FirstOrDefault();
                if (firstLive != null) main.SelectEvent(firstLive);
                Save(main.RenderToBitmap(S), Path.Combine(dir, "live.png"));
            }

            using (var settings = new SettingsForm(app))
            {
                app.Settings.SoundOn = true;
                settings.DisplaySoundPath = @"C:\Users\You\Music\ding-detected.wav";
                settings.RenderToBitmap(1).Dispose(); // first pass measures the height
                Save(settings.RenderToBitmap(S), Path.Combine(dir, "settings.png"));
                app.Settings.SoundOn = false;
            }

            // the tray menu lists live events (as in the running app); fall back to history if the live log is empty
            var recent = app.VisibleLive.Where(e => e.Kind != EvKind.Info).OrderByDescending(e => e.Time).Take(4).ToList();
            if (recent.Count == 0) recent = app.VisibleHistory.Where(e => e.Kind != EvKind.Info).OrderByDescending(e => e.Time).Take(4).ToList();
            using (var menu = new TrayMenuForm(app) { Recent = recent }) Save(menu.RenderToBitmap(S, 8), Path.Combine(dir, "tray-menu.png"));

            // Toasts exactly as shown for real events from this PC's history: a flapping one and a plain disconnect
            var flapToast = app.VisibleHistory.Where(e => e.Flapping && e.Kind == EvKind.Disconnected && IsUsbOrBt(e))
                .OrderByDescending(e => e.BurstCount).ThenByDescending(e => e.Time).FirstOrDefault();
            if (flapToast != null) Save(Toast.Render(AppController.ToastFor(flapToast, app.Settings), S), Path.Combine(dir, "toast.png"));
            var plain = top == null ? null : app.VisibleHistory.Where(e => e.GroupKey == top.GroupKey && e.Kind == EvKind.Disconnected).OrderByDescending(e => e.Time).FirstOrDefault();
            if (plain != null) Save(Toast.Render(AppController.ToastFor(plain, app.Settings), S), Path.Combine(dir, "toast-disconnect.png"));
            return 0;
        }

        static bool IsUsbOrBt(DevEvent e) =>
            e.Device.VidPid != null && !e.Device.Top.Enumerator.StartsWith("PCI") && !e.Device.Top.Enumerator.StartsWith("DISPLAY");

        static void Save(Bitmap b, string path)
        {
            using (b) b.Save(path, ImageFormat.Png);
        }
    }
}
