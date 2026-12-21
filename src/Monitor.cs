using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DingDetective
{
    /// <summary>
    /// Live device watcher. Three independent signals all lead to the same diff of present device nodes:
    ///  1. WM_DEVICECHANGE with RegisterDeviceNotification(DEVICE_NOTIFY_ALL_INTERFACE_CLASSES)
    ///     (interface arrival/removal + DBT_DEVNODES_CHANGED),
    ///  2. WMI Win32_DeviceChangeEvent,
    ///  3. a slow safety poll.
    /// The diff (cfgmgr32 present-device list, the same data Win32_PnPEntity exposes) yields exact
    /// device-node arrivals and removals. Interface notifications additionally catch a device that
    /// disconnects and reconnects faster than the diff can see.
    /// </summary>
    internal sealed class DeviceMonitor : NativeWindow, IDisposable
    {
        public const int WM_DEVICECHANGE = 0x0219;
        public const int DBT_DEVNODES_CHANGED = 0x0007, DBT_DEVICEARRIVAL = 0x8000, DBT_DEVICEREMOVECOMPLETE = 0x8004;
        public const int DBT_DEVTYP_DEVICEINTERFACE = 5, DBT_DEVTYP_VOLUME = 2;

        /// <summary>Raised on the UI thread with the raw device-node changes of one burst.</summary>
        public event Action<List<RawChange>> Changed;
        public string WmiStatus = "starting";
        public int Signals;

        readonly SynchronizationContext ui;
        readonly System.Windows.Forms.Timer debounce, poll;
        readonly List<(DateTime t, string id, bool arrived)> ifaceEvents = new List<(DateTime, string, bool)>();
        HashSet<string> present;
        IntPtr notifyHandle;
        ManagementEventWatcher wmi;

        public DeviceMonitor()
        {
            ui = SynchronizationContext.Current;
            present = DeviceCatalog.PresentIds();
            // Hidden top-level window: DBT_DEVNODES_CHANGED is broadcast to top-level windows only.
            CreateHandle(new CreateParams { Caption = "DingDetective device listener", Style = 0, ExStyle = 0x80 /*TOOLWINDOW*/ });

            var filter = new DEV_BROADCAST_DEVICEINTERFACE
            {
                dbcc_size = Marshal.SizeOf(typeof(DEV_BROADCAST_DEVICEINTERFACE)),
                dbcc_devicetype = DBT_DEVTYP_DEVICEINTERFACE,
            };
            notifyHandle = RegisterDeviceNotification(Handle, ref filter, 0 /*WINDOW_HANDLE*/ | 4 /*ALL_INTERFACE_CLASSES*/);

            debounce = new System.Windows.Forms.Timer { Interval = 350 };
            debounce.Tick += (s, e) => { debounce.Stop(); Process(); };
            poll = new System.Windows.Forms.Timer { Interval = 5000 };
            poll.Tick += (s, e) => Process();
            poll.Start();

            new Thread(StartWmi) { IsBackground = true, Name = "DingDetective WMI" }.Start();
        }

        public bool NotificationsRegistered => notifyHandle != IntPtr.Zero;

        void StartWmi()
        {
            try
            {
                var w = new ManagementEventWatcher(new WqlEventQuery("SELECT * FROM Win32_DeviceChangeEvent"));
                w.EventArrived += (s, e) => { Interlocked.Increment(ref Signals); ui?.Post(_ => Kick(), null); };
                w.Start();
                wmi = w;
                WmiStatus = "listening";
            }
            catch (Exception ex) { WmiStatus = "unavailable (" + ex.Message + ")"; }
        }

        void Kick() { debounce.Stop(); debounce.Start(); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DEVICECHANGE)
            {
                Interlocked.Increment(ref Signals);
                int ev = (int)m.WParam.ToInt64();
                if ((ev == DBT_DEVICEARRIVAL || ev == DBT_DEVICEREMOVECOMPLETE) && m.LParam != IntPtr.Zero)
                {
                    var b = ReadBroadcast(m.LParam);
                    Record(ev, m.LParam);
                    if (b.type == DBT_DEVTYP_DEVICEINTERFACE)
                    {
                        var id = EventPipeline.InstanceIdFromInterfacePath(b.name);
                        if (id != null) lock (ifaceEvents) ifaceEvents.Add((DateTime.Now, id, ev == DBT_DEVICEARRIVAL));
                    }
                }
                Kick();
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        static readonly string recordPath = Environment.GetEnvironmentVariable("DINGDETECTIVE_RECORD");

        /// <summary>Developer aid: with DINGDETECTIVE_RECORD=&lt;file&gt; set, raw WM_DEVICECHANGE payloads are appended as hex (for unit tests).</summary>
        static void Record(int wParam, IntPtr p)
        {
            if (string.IsNullOrEmpty(recordPath)) return;
            try
            {
                int size = Marshal.ReadInt32(p);
                if (size < 12 || size > 4096) return;
                var buf = new byte[size];
                Marshal.Copy(p, buf, 0, size);
                System.IO.File.AppendAllText(recordPath, DateTime.Now.ToString("o") + " wParam=0x" + wParam.ToString("X4") + " " + BitConverter.ToString(buf).Replace("-", "") + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>Reads a DEV_BROADCAST_* header (+ interface name) from WM_DEVICECHANGE's lParam.</summary>
        public static (int type, string name) ReadBroadcast(IntPtr p)
        {
            int size = Marshal.ReadInt32(p);
            if (size < 12 || size > 4096) return (0, null);
            var buf = new byte[size];
            Marshal.Copy(p, buf, 0, size);
            return ParseBroadcast(buf);
        }

        /// <summary>Same as <see cref="ReadBroadcast"/> on a byte copy (unit-testable with a recorded message).</summary>
        public static (int type, string name) ParseBroadcast(byte[] buf)
        {
            if (buf == null || buf.Length < 12) return (0, null);
            int size = BitConverter.ToInt32(buf, 0), type = BitConverter.ToInt32(buf, 4);
            if (type != DBT_DEVTYP_DEVICEINTERFACE) return (type, null);
            const int nameOffset = 4 + 4 + 4 + 16; // size, type, reserved, class GUID
            int len = Math.Min(size, buf.Length) - nameOffset;
            if (len <= 0) return (type, null);
            var s = System.Text.Encoding.Unicode.GetString(buf, nameOffset, len);
            int z = s.IndexOf('\0');
            return (type, z >= 0 ? s.Substring(0, z) : s);
        }

        /// <summary>Diffs the present device list against the last snapshot and reports what changed.</summary>
        public void Process()
        {
            var now = DeviceCatalog.PresentIds();
            if (now.Count == 0) return; // query failed; keep the old snapshot
            var t = DateTime.Now;
            var changes = new List<RawChange>();
            foreach (var id in now) if (!present.Contains(id)) changes.Add(new RawChange(t, id, EvKind.Connected, "Live", "Device node arrived"));
            foreach (var id in present) if (!now.Contains(id)) changes.Add(new RawChange(t, id, EvKind.Disconnected, "Live", "Device node removed"));
            List<(DateTime t, string id, bool arrived)> iface;
            lock (ifaceEvents) { iface = ifaceEvents.ToList(); ifaceEvents.Clear(); }
            changes.AddRange(QuickFlaps(iface, changes));
            present = now;
            if (changes.Count > 0) Changed?.Invoke(changes);
        }

        /// <summary>
        /// Interface notifications for a device that left and came back between two diffs: the diff sees no
        /// change, but it was a real disconnect + reconnect (the classic "ding-dong" in quick succession).
        /// </summary>
        public static List<RawChange> QuickFlaps(List<(DateTime t, string id, bool arrived)> iface, List<RawChange> diff)
        {
            var result = new List<RawChange>();
            var seen = new HashSet<string>(diff.Select(c => c.InstanceId), StringComparer.OrdinalIgnoreCase);
            foreach (var grp in iface.GroupBy(x => x.id, StringComparer.OrdinalIgnoreCase))
            {
                if (seen.Contains(grp.Key)) continue;
                var list = grp.OrderBy(x => x.t).ToList();
                // collapse repeated notifications (one per interface) into transitions
                bool? last = null;
                foreach (var x in list)
                {
                    if (last == x.arrived) continue;
                    if (last == null && x.arrived) { last = true; continue; } // arrival without a preceding removal = nothing new
                    result.Add(new RawChange(x.t, grp.Key, x.arrived ? EvKind.Connected : EvKind.Disconnected, "Live",
                        x.arrived ? "Interface arrived (quick reconnect)" : "Interface removed (quick reconnect)"));
                    last = x.arrived;
                }
                // a removal that never came back but the device is still present is not a disconnect
                if (result.Count > 0 && result[result.Count - 1].InstanceId.Equals(grp.Key, StringComparison.OrdinalIgnoreCase) &&
                    result[result.Count - 1].Kind == EvKind.Disconnected)
                    result.RemoveAt(result.Count - 1);
            }
            return result;
        }

        public void Dispose()
        {
            debounce.Dispose();
            poll.Dispose();
            if (notifyHandle != IntPtr.Zero) { UnregisterDeviceNotification(notifyHandle); notifyHandle = IntPtr.Zero; }
            try { wmi?.Stop(); wmi?.Dispose(); } catch { }
            DestroyHandle();
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEV_BROADCAST_DEVICEINTERFACE
        {
            public int dbcc_size, dbcc_devicetype, dbcc_reserved;
            public Guid dbcc_classguid;
            public short dbcc_name;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr RegisterDeviceNotification(IntPtr recipient, ref DEV_BROADCAST_DEVICEINTERFACE filter, int flags);
        [DllImport("user32.dll")]
        static extern bool UnregisterDeviceNotification(IntPtr handle);
    }
}
