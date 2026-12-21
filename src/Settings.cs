using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DingDetective
{
    internal enum AlertMode { All, Flapping, Watched }

    /// <summary>Plain-text settings in %APPDATA%\DingDetective\settings.ini.</summary>
    internal sealed class Settings
    {
        public bool ToastOn = true;
        public AlertMode Alerts = AlertMode.All;
        public bool SoundOn = false;
        public string SoundFile = "";
        public bool ShowSoftware = false;
        public int HistoryDays = 30;
        public int FlapWindowMin = 10;
        public int FlapThreshold = 3;
        public bool CloseToTray = true;
        /// <summary>Watched devices: group key -> display name.</summary>
        public readonly Dictionary<string, string> Watched = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool IsNew = true;
        /// <summary>Screenshot / test modes never write to disk.</summary>
        public bool ReadOnly;

        public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DingDetective");
        public static string FilePath => Path.Combine(Dir, "settings.ini");
        public static string LogPath => Path.Combine(Dir, "live-log.tsv");

        public TimeSpan FlapWindow => TimeSpan.FromMinutes(FlapWindowMin);

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                s.IsNew = false;
                foreach (var raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    switch (k.ToLowerInvariant())
                    {
                        case "toast": s.ToastOn = Bool(v, true); break;
                        case "alerts":
                            s.Alerts = v.Equals("flapping", StringComparison.OrdinalIgnoreCase) ? AlertMode.Flapping
                                     : v.Equals("watched", StringComparison.OrdinalIgnoreCase) ? AlertMode.Watched : AlertMode.All; break;
                        case "sound": s.SoundOn = Bool(v, false); break;
                        case "soundfile": s.SoundFile = v; break;
                        case "showsoftware": s.ShowSoftware = Bool(v, false); break;
                        case "historydays": s.HistoryDays = Clamp(v, 1, 365, 30); break;
                        case "flapwindowminutes": s.FlapWindowMin = Clamp(v, 1, 120, 10); break;
                        case "flapthreshold": s.FlapThreshold = Clamp(v, 2, 50, 3); break;
                        case "closetotray": s.CloseToTray = Bool(v, true); break;
                        case "watch":
                            int bar = v.IndexOf('|');
                            if (bar > 0) s.Watched[v.Substring(0, bar)] = v.Substring(bar + 1);
                            break;
                    }
                }
            }
            catch { }
            return s;
        }

        static int Clamp(string v, int lo, int hi, int def) =>
            int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Math.Max(lo, Math.Min(hi, n)) : def;

        static bool Bool(string v, bool def)
        {
            if (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase)) return true;
            if (v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase) || v.Equals("no", StringComparison.OrdinalIgnoreCase)) return false;
            return def;
        }

        public void Save()
        {
            if (ReadOnly) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("; DingDetective settings - edit while DingDetective is closed, or use the Settings window.");
                sb.AppendLine("[DingDetective]");
                sb.AppendLine("Toast=" + (ToastOn ? "true" : "false"));
                sb.AppendLine("Alerts=" + Alerts.ToString().ToLowerInvariant());
                sb.AppendLine("Sound=" + (SoundOn ? "true" : "false"));
                sb.AppendLine("SoundFile=" + SoundFile);
                sb.AppendLine("ShowSoftware=" + (ShowSoftware ? "true" : "false"));
                sb.AppendLine("HistoryDays=" + HistoryDays.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("FlapWindowMinutes=" + FlapWindowMin.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("FlapThreshold=" + FlapThreshold.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("CloseToTray=" + (CloseToTray ? "true" : "false"));
                sb.AppendLine("; Watched devices: Watch=<group key>|<name>");
                foreach (var kv in Watched) sb.AppendLine("Watch=" + kv.Key + "|" + kv.Value);
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
                IsNew = false;
            }
            catch { }
        }
    }

    internal static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "DingDetective";

        public static bool IsEnabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k?.GetValue(ValueName) != null; }
                catch { return false; }
            }
        }

        public static void Set(bool enable)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (enable) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --background");
                    else k.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }
    }
}
