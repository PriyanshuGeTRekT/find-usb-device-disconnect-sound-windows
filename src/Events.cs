using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DingDetective
{
    internal enum EvKind { Connected, Disconnected, Error, Info }

    /// <summary>One user-visible event: one physical device connecting / disconnecting (all its sub-devices merged).</summary>
    internal sealed class DevEvent
    {
        public DateTime Time;
        public EvKind Kind;
        public DeviceInfo Device;              // the best-named member of the group
        public string GroupKey;
        public string Source;                   // "Live", "Kernel-PnP 1010", ...
        public string Detail;                   // short human explanation of the source event
        public List<string> Members = new List<string>();
        public int BurstCount;                  // events of this device within the flapping window (incl. this one)
        public bool Flapping;
        public bool Software;                   // every member is a software / virtual device node

        public string Name => Device?.Name ?? "Unknown device";
        public string KindLabel => Kind == EvKind.Connected ? "Connected" : Kind == EvKind.Disconnected ? "Disconnected" : Kind == EvKind.Error ? "Problem" : "Info";
    }

    /// <summary>One raw device-node change as reported by Windows (before grouping).</summary>
    internal struct RawChange
    {
        public DateTime Time;
        public string InstanceId;
        public EvKind Kind;
        public string Source, Detail;
        public RawChange(DateTime t, string id, EvKind k, string source, string detail = null) { Time = t; InstanceId = id; Kind = k; Source = source; Detail = detail; }
    }

    /// <summary>Pure functions that turn raw device-node changes into readable, grouped, flap-annotated events.</summary>
    internal static class EventPipeline
    {
        /// <summary>
        /// Groups raw changes that belong to the same physical device and happened at (almost) the same time
        /// into one event titled with the best available name.
        /// </summary>
        public static List<DevEvent> Group(IEnumerable<RawChange> changes, Func<string, DeviceInfo> lookup, double windowSeconds = 2.0)
        {
            var result = new List<DevEvent>();
            var open = new Dictionary<string, DevEvent>();
            foreach (var c in changes.OrderBy(c => c.Time))
            {
                var info = lookup(c.InstanceId);
                string key = DeviceNames.GroupKey(info);
                string slot = key + "|" + c.Kind;
                if (open.TryGetValue(slot, out var ev) && (c.Time - ev.Time).TotalSeconds <= windowSeconds)
                {
                    if (!ev.Members.Contains(c.InstanceId, StringComparer.OrdinalIgnoreCase)) ev.Members.Add(c.InstanceId);
                    if (DeviceNames.TitleScore(info) > DeviceNames.TitleScore(ev.Device)) ev.Device = info;
                    ev.Software &= info.IsSoftware;
                    if (ev.Detail == null) ev.Detail = c.Detail;
                    continue;
                }
                ev = new DevEvent
                {
                    Time = c.Time, Kind = c.Kind, Device = info, GroupKey = key, Source = c.Source, Detail = c.Detail,
                    Software = info.IsSoftware,
                };
                ev.Members.Add(c.InstanceId);
                open[slot] = ev;
                result.Add(ev);
            }
            return result;
        }

        /// <summary>Marks events whose device connected/disconnected more than <paramref name="threshold"/>-1 times within the window.</summary>
        public static void MarkFlapping(IList<DevEvent> events, TimeSpan window, int threshold)
        {
            var byKey = new Dictionary<string, List<DevEvent>>();
            foreach (var e in events.OrderBy(e => e.Time))
            {
                if (e.Kind != EvKind.Connected && e.Kind != EvKind.Disconnected) continue;
                if (!byKey.TryGetValue(e.GroupKey, out var list)) byKey[e.GroupKey] = list = new List<DevEvent>();
                list.Add(e);
                int n = 0;
                for (int i = list.Count - 1; i >= 0 && e.Time - list[i].Time <= window; i--) n++;
                e.BurstCount = n;
                e.Flapping = n >= threshold;
                if (e.Flapping)
                {
                    // the earlier events of the same burst are part of the flapping too
                    for (int i = list.Count - 1; i >= 0 && e.Time - list[i].Time <= window; i--) list[i].Flapping = true;
                }
            }
        }

        /// <summary>Parses a WM_DEVICECHANGE interface path (\\?\USB#VID_046D&amp;PID_C52B#5&amp;1a2b#{guid}) into a device instance ID.</summary>
        public static string InstanceIdFromInterfacePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var p = path;
            if (p.StartsWith(@"\\?\") || p.StartsWith(@"\??\") || p.StartsWith(@"\\.\")) p = p.Substring(4);
            int g = p.LastIndexOf("#{", StringComparison.Ordinal);
            if (g > 0) p = p.Substring(0, g);
            else return null;
            return p.Replace('#', '\\');
        }
    }

    /// <summary>One device's totals over a period: used for the "Suspects" ranking.</summary>
    internal sealed class Suspect
    {
        public string GroupKey;
        public DeviceInfo Device;
        public int Disconnects, Connects, Problems, PeakBurst;
        public DateTime First, Last;
        public bool Flapping, Software;
        public int[] PerDay;   // oldest -> newest
        public int Score => Disconnects * 2 + Connects + Problems + (Flapping ? 10 : 0);

        public static List<Suspect> Rank(IEnumerable<DevEvent> events, int days, DateTime now, bool includeSoftware)
        {
            var map = new Dictionary<string, Suspect>();
            foreach (var e in events)
            {
                if (e.Software && !includeSoftware) continue;
                if (e.Kind == EvKind.Info) continue;
                if (!map.TryGetValue(e.GroupKey, out var s))
                    map[e.GroupKey] = s = new Suspect { GroupKey = e.GroupKey, Device = e.Device, First = e.Time, Last = e.Time, PerDay = new int[days], Software = e.Software };
                if (DeviceNames.TitleScore(e.Device) > DeviceNames.TitleScore(s.Device)) s.Device = e.Device;
                if (e.Kind == EvKind.Disconnected) s.Disconnects++;
                else if (e.Kind == EvKind.Connected) s.Connects++;
                else s.Problems++;
                if (e.Time < s.First) s.First = e.Time;
                if (e.Time > s.Last) s.Last = e.Time;
                s.PeakBurst = Math.Max(s.PeakBurst, e.BurstCount);
                s.Flapping |= e.Flapping;
                int d = (int)Math.Floor((now.Date - e.Time.Date).TotalDays);
                if (d >= 0 && d < days) s.PerDay[days - 1 - d]++;
            }
            return map.Values.OrderByDescending(s => s.Score).ThenByDescending(s => s.Last).ToList();
        }
    }

    internal static class Csv
    {
        public const string Header = "Time,Event,Device,Class,Vendor,VID:PID,Location,Sub-devices,Burst in window,Flapping,Source,Detail,Instance ID";

        public static string Esc(string s)
        {
            s = s ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public static string Row(DevEvent e, bool mask)
        {
            var d = e.Device ?? new DeviceInfo();
            return string.Join(",", new[]
            {
                e.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), e.KindLabel, Esc(d.Name), Esc(d.ClassLabel), Esc(d.VendorName),
                d.VidPid ?? "", Esc(mask ? "" : d.Location), e.Members.Count.ToString(CultureInfo.InvariantCulture),
                e.BurstCount.ToString(CultureInfo.InvariantCulture), e.Flapping ? "yes" : "no", Esc(e.Source), Esc(e.Detail),
                Esc(mask ? DeviceNames.Mask(d.InstanceId) : d.InstanceId),
            });
        }

        public static void Export(string path, IEnumerable<DevEvent> events, bool mask = false)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Header);
            foreach (var e in events) sb.AppendLine(Row(e, mask));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>Splits one CSV line (RFC 4180 quoting).</summary>
        public static List<string> Split(string line)
        {
            var r = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (q)
                {
                    if (c == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else q = false; }
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { r.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            r.Add(sb.ToString());
            return r;
        }
    }

    /// <summary>"Copy for forum post": a short, privacy-safe plain-text summary.</summary>
    internal static class ForumText
    {
        public static string Build(IList<Suspect> suspects, IList<DevEvent> recent, int days, int windowMin)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Device connect/disconnect log (DingDetective, serial numbers removed)");
            sb.AppendLine("Windows " + Environment.OSVersion.Version);
            sb.AppendLine();
            sb.AppendLine($"Top devices in the last {days} days:");
            int i = 1;
            foreach (var s in suspects.Take(5))
            {
                sb.Append($"{i++}. {s.Device.Name}");
                if (s.Device.VidPid != null) sb.Append($" [{s.Device.VidPid}]");
                sb.Append($" ({s.Device.ClassLabel}): {N(s.Disconnects, "disconnect")}, {N(s.Connects, "connect")}");
                if (s.Flapping) sb.Append($", FLAPPING (up to {s.PeakBurst} events within {windowMin} min)");
                sb.AppendLine($", last {s.Last:yyyy-MM-dd HH:mm}");
            }
            if (recent.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Latest events:");
                foreach (var e in recent.Take(12))
                    sb.AppendLine($"{e.Time:yyyy-MM-dd HH:mm:ss}  {e.KindLabel,-12}  {e.Name}" + (e.Device.VidPid != null ? $" [{e.Device.VidPid}]" : "") + $"  ({DeviceNames.Mask(e.Device.InstanceId)})");
            }
            return sb.ToString();
        }

        static string N(int n, string w) => n + " " + w + (n == 1 ? "" : "s");
    }
}
