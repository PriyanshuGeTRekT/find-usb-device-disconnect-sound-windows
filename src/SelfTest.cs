using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DingDetective
{
    /// <summary>
    /// --selftest [report.txt]: unit tests for the event pipeline (incl. a WM_DEVICECHANGE payload recorded on a
    /// real PC) plus a read-only check against this PC's real event logs. Exit code 0 = all passed.
    /// </summary>
    internal static class SelfTest
    {
        // Real WM_DEVICECHANGE payloads (DEV_BROADCAST_DEVICEINTERFACE) captured with DINGDETECTIVE_RECORD on a
        // Windows 11 PC while an .iso file was mounted (DBT_DEVICEARRIVAL) and ejected (DBT_DEVICEREMOVECOMPLETE).
        public const string RecordedArrivalHex = "EE00000005000000000000000863F553BFB6D01194F200A0C91EFB8B5C005C003F005C00530043005300490023004300640052006F006D002600560065006E005F004D007300660074002600500072006F0064005F005600690072007400750061006C005F004400560044002D0052004F004D002300320026003100660034006100640066006600650026003000260030003000300030003000310023007B00350033006600350036003300300038002D0062003600620066002D0031003100640030002D0039003400660032002D003000300061003000630039003100650066006200380062007D0000000000";
        public const string RecordedRemovalHex = "EE00000005000000000000000863F553BFB6D01194F200A0C91EFB8B5C005C003F005C00530043005300490023004300640052006F006D002600560065006E005F004D007300660074002600500072006F0064005F005600690072007400750061006C005F004400560044002D0052004F004D002300320026003100660034006100640066006600650026003000260030003000300030003000310023007B00350033006600350036003300300038002D0062003600620066002D0031003100640030002D0039003400660032002D003000300061003000630039003100650066006200380062007D0000000000";
        public const string RecordedExpectedId = @"SCSI\CdRom&Ven_Msft&Prod_Virtual_DVD-ROM\2&1f4adffe&0&000001";

        static readonly StringBuilder log = new StringBuilder();
        static int passed, failed;

        static void Check(string name, bool ok, string info = null)
        {
            if (ok) passed++; else failed++;
            log.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (info != null ? "  (" + info + ")" : ""));
        }

        static byte[] Hex(string h) => Enumerable.Range(0, h.Length / 2).Select(i => Convert.ToByte(h.Substring(i * 2, 2), 16)).ToArray();

        static byte[] BuildBroadcast(string path)
        {
            var name = Encoding.Unicode.GetBytes(path + "\0");
            int size = 28 + name.Length;
            var b = new byte[size];
            BitConverter.GetBytes(size).CopyTo(b, 0);
            BitConverter.GetBytes(DeviceMonitor.DBT_DEVTYP_DEVICEINTERFACE).CopyTo(b, 4);
            new Guid("a5dcbf10-6530-11d2-901f-00c04fb951ed").ToByteArray().CopyTo(b, 12);
            name.CopyTo(b, 28);
            return b;
        }

        public static int Run(string reportPath)
        {
            // 1. WM_DEVICECHANGE payload parsing
            {
                var (type, name) = DeviceMonitor.ParseBroadcast(Hex(RecordedArrivalHex));
                var id = EventPipeline.InstanceIdFromInterfacePath(name);
                Check("recorded arrival payload -> interface type", type == DeviceMonitor.DBT_DEVTYP_DEVICEINTERFACE, "type=" + type);
                Check("recorded arrival payload -> instance ID", string.Equals(id, RecordedExpectedId, StringComparison.OrdinalIgnoreCase), id);
                var (_, rname) = DeviceMonitor.ParseBroadcast(Hex(RecordedRemovalHex));
                var rid = EventPipeline.InstanceIdFromInterfacePath(rname);
                // the recorded pair, fed through the quick-reconnect path and the grouping/flapping pipeline
                var t = DateTime.Now;
                var qf = DeviceMonitor.QuickFlaps(new List<(DateTime, string, bool)> { (t, rid, false), (t.AddMilliseconds(400), id, true) }, new List<RawChange>());
                var dvd = new DeviceInfo { InstanceId = id, FriendlyName = "Microsoft Virtual DVD-ROM", ClassName = "CDROM", Known = true };
                var evs = EventPipeline.Group(qf.Concat(new[] { new RawChange(t.AddMinutes(1), id, EvKind.Disconnected, "Live") }), _ => dvd);
                EventPipeline.MarkFlapping(evs, TimeSpan.FromMinutes(10), 3);
                Check("recorded removal+arrival -> disconnect, reconnect, disconnect = flapping", evs.Count == 3 && evs[2].Flapping && evs[2].BurstCount == 3 && evs[0].Name == "Microsoft Virtual DVD-ROM",
                    string.Join(",", evs.Select(e => e.KindLabel + e.BurstCount)));
            }
            var built = BuildBroadcast(@"\\?\USB#VID_046D&PID_C54D#6&2a6c1b2&0&3#{a5dcbf10-6530-11d2-901f-00c04fb951ed}");
            var parsed = DeviceMonitor.ParseBroadcast(built);
            Check("synthetic payload -> path", parsed.name == @"\\?\USB#VID_046D&PID_C54D#6&2a6c1b2&0&3#{a5dcbf10-6530-11d2-901f-00c04fb951ed}", parsed.name);
            Check("interface path -> instance ID", EventPipeline.InstanceIdFromInterfacePath(parsed.name) == @"USB\VID_046D&PID_C54D\6&2a6c1b2&0&3");
            Check("volume broadcast ignored", DeviceMonitor.ParseBroadcast(new byte[] { 18, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0 }).name == null);

            // 2. grouping of a composite device into one event
            var fake = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase)
            {
                [@"USB\VID_046D&PID_C54D\5&1"] = new DeviceInfo { InstanceId = @"USB\VID_046D&PID_C54D\5&1", DeviceDesc = "USB Composite Device", BusDesc = "USB Receiver", ClassName = "USB", Known = true },
                [@"USB\VID_046D&PID_C54D&MI_00\6&2"] = new DeviceInfo { InstanceId = @"USB\VID_046D&PID_C54D&MI_00\6&2", DeviceDesc = "USB Input Device", ClassName = "HIDClass", Known = true },
                [@"HID\VID_046D&PID_C54D&MI_00\7&3"] = new DeviceInfo { InstanceId = @"HID\VID_046D&PID_C54D&MI_00\7&3", DeviceDesc = "HID Keyboard Device", ClassName = "Keyboard", Known = true },
                [@"USB\VID_0781&PID_5581\4C530001"] = new DeviceInfo { InstanceId = @"USB\VID_0781&PID_5581\4C530001", DeviceDesc = "USB Mass Storage Device", BusDesc = "Ultra", ClassName = "USB", Known = true },
            };
            Func<string, DeviceInfo> look = id => fake.TryGetValue(id, out var d) ? d : new DeviceInfo { InstanceId = id };
            var t0 = new DateTime(2026, 12, 1, 17, 42, 3);
            var raw = new List<RawChange>
            {
                new RawChange(t0, @"HID\VID_046D&PID_C54D&MI_00\7&3", EvKind.Disconnected, "Live"),
                new RawChange(t0, @"USB\VID_046D&PID_C54D&MI_00\6&2", EvKind.Disconnected, "Live"),
                new RawChange(t0.AddMilliseconds(300), @"USB\VID_046D&PID_C54D\5&1", EvKind.Disconnected, "Live"),
                new RawChange(t0.AddSeconds(1), @"USB\VID_0781&PID_5581\4C530001", EvKind.Connected, "Live"),
            };
            var g = EventPipeline.Group(raw, look);
            Check("composite device grouped into one event", g.Count == 2, g.Count + " events");
            Check("group title = bus-reported name, not 'USB Composite Device'", g.Count > 0 && g[0].Name == "USB Receiver", g.FirstOrDefault()?.Name);
            Check("group keeps all 3 device nodes", g.Count > 0 && g[0].Members.Count == 3);
            Check("vendor from VID table", g.Count > 0 && g[0].Device.VendorName == "Logitech", g.FirstOrDefault()?.Device.VendorName);
            Check("generic mass storage name replaced", g.Count > 1 && g[1].Name == "Ultra", g.ElementAtOrDefault(1)?.Name);

            // 3. flapping detection
            var flap = new List<RawChange>();
            for (int i = 0; i < 4; i++)
                flap.Add(new RawChange(t0.AddMinutes(i * 2), @"USB\VID_046D&PID_C54D\5&1", i % 2 == 0 ? EvKind.Disconnected : EvKind.Connected, "Live"));
            flap.Add(new RawChange(t0.AddHours(2), @"USB\VID_046D&PID_C54D\5&1", EvKind.Disconnected, "Live"));
            flap.Add(new RawChange(t0.AddHours(3), @"USB\VID_0781&PID_5581\4C530001", EvKind.Disconnected, "Live"));
            flap.Add(new RawChange(t0.AddHours(3).AddMinutes(3), @"USB\VID_0781&PID_5581\4C530001", EvKind.Connected, "Live"));
            var fe = EventPipeline.Group(flap, look);
            EventPipeline.MarkFlapping(fe, TimeSpan.FromMinutes(10), 3);
            Check("4 events in 6 min = flapping", fe.Take(4).All(e => e.Flapping), string.Join(",", fe.Take(4).Select(e => e.BurstCount)));
            Check("burst count = 4", fe[3].BurstCount == 4);
            Check("lone event 2 h later is not flapping", !fe[4].Flapping && fe[4].BurstCount == 1);
            Check("2 events in 3 min (other device) is not flapping", !fe[5].Flapping && !fe[6].Flapping && fe[6].BurstCount == 2);
            var sus = Suspect.Rank(fe, 30, t0.AddHours(4), true);
            Check("suspect ranking puts the flapping receiver first", sus.Count == 2 && sus[0].Device.Name == "USB Receiver" && sus[0].Disconnects == 3 && sus[0].Flapping);

            // 4. quick reconnect seen only through interface notifications
            var q = DeviceMonitor.QuickFlaps(new List<(DateTime, string, bool)>
            {
                (t0, @"USB\VID_046D&PID_C54D\5&1", false), (t0, @"USB\VID_046D&PID_C54D\5&1", false),
                (t0.AddMilliseconds(120), @"USB\VID_046D&PID_C54D\5&1", true),
                (t0, @"USB\VID_0781&PID_5581\4C530001", true),
                (t0, @"SWD\MMDEVAPI\X", false),
            }, new List<RawChange>());
            Check("quick disconnect+reconnect -> 2 events", q.Count == 2 && q[0].Kind == EvKind.Disconnected && q[1].Kind == EvKind.Connected, q.Count + " changes");
            var q2 = DeviceMonitor.QuickFlaps(new List<(DateTime, string, bool)> { (t0, @"USB\VID_0781&PID_5581\4C530001", false) },
                new List<RawChange> { new RawChange(t0, @"USB\VID_0781&PID_5581\4C530001", EvKind.Disconnected, "Live") });
            Check("interface event already in diff is not duplicated", q2.Count == 0);

            // 5. privacy masking + CSV
            var bt = @"HID\{00001812-0000-1000-8000-00805f9b34fb}&Dev&VID_045e&PID_0b13&REV_0513&a1b2c3d4e5f6&IG_00\d&1533be2e&0&0000";
            var m = DeviceNames.Mask(bt);
            Check("mask drops Bluetooth MAC", !m.ToLowerInvariant().Contains("a1b2c3d4e5f6") && m.Contains("045E"), m);
            Check("mask drops USB serial", !DeviceNames.Mask(@"USB\VID_0781&PID_5581\4C530001234").Contains("4C530001234"));
            Check("BLE VID/PID parsed", DeviceNames.Vid(@"BTHLEDevice\{00001800-0000-1000-8000-00805f9b34fb}_Dev_VID&02045e_PID&0b13_REV&0513_x") == "045E");
            var row = Csv.Split(Csv.Row(g[0], true));
            Check("CSV row round-trips", row.Count == Csv.Header.Split(',').Length && row[2] == "USB Receiver", row.Count + " fields");
            Check("CSV escapes quotes and commas", Csv.Split(Csv.Esc("a \"b\", c"))[0] == "a \"b\", c");
            var csvPath = Path.Combine(Path.GetTempPath(), "DingDetective-selftest-" + Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                Csv.Export(csvPath, fe);
                var lines = File.ReadAllLines(csvPath, Encoding.UTF8);
                Check("CSV export writes header + one row per event", lines.Length == fe.Count + 1 && lines[0].TrimStart('\uFEFF') == Csv.Header, lines.Length + " lines");
                Check("CSV export marks flapping", lines.Skip(1).Count(l => Csv.Split(l)[9] == "yes") == 4);
            }
            finally { try { File.Delete(csvPath); } catch { } }

            // 6. real data on this PC (read-only)
            try
            {
                using (var w = new System.Management.ManagementEventWatcher(new System.Management.WqlEventQuery("SELECT * FROM Win32_DeviceChangeEvent")))
                { w.Start(); w.Stop(); }
                Check("WMI Win32_DeviceChangeEvent subscription (no admin)", true);
            }
            catch (Exception ex) { Check("WMI Win32_DeviceChangeEvent subscription (no admin)", false, ex.Message); }
            var present = DeviceCatalog.PresentIds();
            Check("present device list (cfgmgr32)", present.Count > 20, present.Count + " devices");
            var named = present.Select(id => DeviceCatalog.Get(id)).Count(d => d.Known && !string.IsNullOrEmpty(d.RawName));
            Check("SetupAPI names for present devices", named > present.Count / 2, named + " named");
            var h = AppController.BuildHistory(30, new Settings { ReadOnly = true });
            Check("event-log history readable without admin", h.Raw > 0, h.Status);
            log.AppendLine();
            log.AppendLine($"History: {h.Raw} raw events -> {h.Events.Count} grouped events, {h.Events.Count(e => e.Flapping)} flapping");
            foreach (var s in h.Suspects.Where(x => !x.Software).Take(12))
                log.AppendLine($"  {s.Device.Name}  [{s.Device.ClassLabel}; {s.Device.VidPid}; {DeviceNames.Mask(s.Device.InstanceId)}]  disc={s.Disconnects} conn={s.Connects} prob={s.Problems} peak={s.PeakBurst}{(s.Flapping ? " FLAPPING" : "")}");

            log.Insert(0, $"DingDetective self-test: {passed} passed, {failed} failed{Environment.NewLine}{Environment.NewLine}");
            if (reportPath != null) File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);
            return failed == 0 ? 0 : 1;
        }
    }
}
