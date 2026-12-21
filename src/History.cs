using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace DingDetective
{
    /// <summary>
    /// Reads past device events that Windows already logged, so the culprit can be found even if the
    /// sound played before DingDetective was started. No admin rights needed.
    /// </summary>
    internal static class History
    {
        sealed class Source
        {
            public string Log; public int[] Ids;
            public Source(string log, params int[] ids) { Log = log; Ids = ids; }
        }

        static readonly Source[] Sources =
        {
            new Source("Microsoft-Windows-Kernel-PnP/Device Management", 1010, 1011),
            new Source("Microsoft-Windows-Kernel-PnP/Configuration", 410, 411, 420),
            new Source("System", 219, 225),
            new Source("Microsoft-Windows-Partition/Diagnostic", 1006),
        };

        public sealed class Result
        {
            public List<RawChange> Changes = new List<RawChange>();
            public List<string> Errors = new List<string>();
            public int LogsRead;
            public DateTime? OldestAvailable;
        }

        public static Result Read(int days)
        {
            var r = new Result();
            long ms = (long)TimeSpan.FromDays(days).TotalMilliseconds;
            foreach (var src in Sources)
            {
                string ids = string.Join(" or ", src.Ids.Select(i => "EventID=" + i));
                string xpath = $"*[System[({ids}) and TimeCreated[timediff(@SystemTime) <= {ms}]]]";
                try
                {
                    var q = new EventLogQuery(src.Log, PathType.LogName, xpath);
                    using (var reader = new EventLogReader(q))
                    {
                        r.LogsRead++;
                        for (EventRecord rec = reader.ReadEvent(); rec != null; rec = reader.ReadEvent())
                        {
                            using (rec)
                            {
                                try
                                {
                                    var c = Convert(rec);
                                    if (c.HasValue) r.Changes.Add(c.Value);
                                    if (rec.TimeCreated.HasValue && (r.OldestAvailable == null || rec.TimeCreated < r.OldestAvailable))
                                        r.OldestAvailable = rec.TimeCreated;
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    r.Errors.Add(src.Log + ": " + ex.Message);
                }
            }
            return r;
        }

        static RawChange? Convert(EventRecord rec)
        {
            var t = rec.TimeCreated ?? DateTime.Now;
            var data = Data(rec);
            string Get(string name) => data.TryGetValue(name, out var v) ? v : null;
            switch (rec.LogName.EndsWith("Device Management") ? "dm" : rec.LogName.EndsWith("Configuration") ? "cfg" : rec.LogName == "System" ? "sys" : "part")
            {
                case "dm":
                    {
                        var id = Get("DeviceInstanceId");
                        if (id == null) return null;
                        return rec.Id == 1010
                            ? new RawChange(t, id, EvKind.Disconnected, "Kernel-PnP 1010", "Dropped off the bus")
                            : new RawChange(t, id, EvKind.Disconnected, "Kernel-PnP 1011", "Removed: device reported failing");
                    }
                case "cfg":
                    {
                        var id = Get("DeviceInstanceId");
                        if (id == null) return null;
                        if (rec.Id == 410) return new RawChange(t, id, EvKind.Connected, "Kernel-PnP 410", "Driver (re)started");
                        if (rec.Id == 411) return new RawChange(t, id, EvKind.Error, "Kernel-PnP 411", "Device had a problem starting (" + (Get("Problem") ?? "?") + ")");
                        return new RawChange(t, id, EvKind.Info, "Kernel-PnP 420", "Device removed from the system (uninstalled)");
                    }
                case "sys":
                    {
                        if (rec.Id == 219)
                        {
                            var id = Get("DriverName"); // despite the name, this field holds the device instance ID
                            if (id == null || !id.Contains("\\")) return null;
                            return new RawChange(t, id, EvKind.Error, "Kernel-PnP 219", "Driver " + (Get("FailureName") ?? "") + " failed to load");
                        }
                        else
                        {
                            var id = Get("DeviceInstance");
                            if (id == null) return null;
                            var proc = Get("ProcessName") ?? "";
                            int slash = proc.LastIndexOf('\\');
                            return new RawChange(t, id, EvKind.Info, "Kernel-PnP 225", "Safe removal was blocked by " + (slash >= 0 ? proc.Substring(slash + 1) : proc));
                        }
                    }
                default:
                    {
                        // A disk arrived. Only USB disks (BusType 7) are interesting here.
                        if (Get("BusType") != "7") return null;
                        var parent = Get("ParentId");
                        if (string.IsNullOrEmpty(parent)) return null;
                        var model = (Get("Model") ?? "").Trim();
                        return new RawChange(t, parent, EvKind.Connected, "Partition 1006", "USB disk attached" + (model.Length > 0 && model != "NULL" ? ": " + model : ""));
                    }
            }
        }

        static Dictionary<string, string> Data(EventRecord rec)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var doc = new XmlDocument();
            doc.LoadXml(rec.ToXml());
            foreach (XmlNode n in doc.GetElementsByTagName("Data"))
            {
                var name = n.Attributes?["Name"]?.Value;
                if (!string.IsNullOrEmpty(name) && !d.ContainsKey(name)) d[name] = n.InnerText;
            }
            return d;
        }
    }
}
