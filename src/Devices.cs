using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace DingDetective
{
    /// <summary>Everything we know about one PnP device node (present or not).</summary>
    internal sealed class DeviceInfo
    {
        public string InstanceId = "";
        public string FriendlyName, DeviceDesc, BusDesc, ClassName, Manufacturer, Location, ParentId, ContainerId;
        public DateTime? LastArrival, LastRemoval;
        public bool Known;          // the device exists in the PnP database (registry)
        public bool Present;
        /// <summary>Top-most ancestor that is still part of the same physical device (same container), e.g. the
        /// Bluetooth "Xbox Wireless Controller" node above its HID child, or the USB device above its MI_xx interface.</summary>
        public DeviceInfo Physical;
        public DeviceInfo Top => Physical ?? this;

        public string Vid => DeviceNames.Vid(InstanceId) ?? (Physical != null ? DeviceNames.Vid(Physical.InstanceId) : null);
        public string Pid => DeviceNames.Pid(InstanceId) ?? (Physical != null ? DeviceNames.Pid(Physical.InstanceId) : null);
        public string VidPid => Vid != null && Pid != null ? Vid + ":" + Pid : null;
        public string Enumerator { get { int i = InstanceId.IndexOf('\\'); return i > 0 ? InstanceId.Substring(0, i).ToUpperInvariant() : InstanceId.ToUpperInvariant(); } }

        /// <summary>Raw Windows name (FriendlyName, else DeviceDesc).</summary>
        public string RawName => !string.IsNullOrWhiteSpace(FriendlyName) ? FriendlyName : DeviceDesc;

        /// <summary>Best human name: avoids "USB Input Device" when the device reports something better.</summary>
        public string Name
        {
            get
            {
                string raw = RawName;
                if (Physical != null && Physical != this)
                {
                    var praw = Physical.RawName;
                    if (!DeviceNames.IsGeneric(praw)) return praw;
                    if (!string.IsNullOrWhiteSpace(raw) && !DeviceNames.IsGeneric(raw)) return raw;
                    if (!DeviceNames.IsGeneric(Physical.BusDesc)) return Physical.BusDesc.Trim();
                }
                if (!string.IsNullOrWhiteSpace(raw) && !DeviceNames.IsGeneric(raw)) return raw;
                if (!string.IsNullOrWhiteSpace(BusDesc) && !DeviceNames.IsGeneric(BusDesc)) return BusDesc.Trim();
                if (!string.IsNullOrWhiteSpace(raw)) return raw;
                return DeviceNames.FallbackName(InstanceId);
            }
        }

        public string VendorName
        {
            get
            {
                var v = UsbVendors.Lookup(Vid);
                if (v != null) return v;
                if (!string.IsNullOrWhiteSpace(Manufacturer) && !Manufacturer.StartsWith("(") && !DeviceNames.IsGenericVendor(Manufacturer)) return Manufacturer;
                return null;
            }
        }

        public string ClassLabel => Physical != null && Physical.Enumerator.StartsWith("BTH") ? "Bluetooth" : DeviceNames.ClassLabel(ClassName, InstanceId);
        public bool IsSoftware => DeviceNames.IsSoftware(InstanceId, ClassName);
        public bool HasRealContainer => !string.IsNullOrEmpty(ContainerId) && !ContainerId.Equals(DeviceNames.SystemContainer, StringComparison.OrdinalIgnoreCase)
                                        && !ContainerId.Equals("{00000000-0000-0000-0000-000000000000}", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads device properties through SetupAPI / cfgmgr32. Works without admin, also for unplugged ("phantom") devices.</summary>
    internal static class DeviceCatalog
    {
        static readonly Dictionary<string, DeviceInfo> cache = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();

        public static DeviceInfo Get(string instanceId, bool refresh = false)
        {
            if (string.IsNullOrEmpty(instanceId)) return new DeviceInfo();
            lock (gate)
            {
                if (!refresh && cache.TryGetValue(instanceId, out var c)) return c;
            }
            var d = Query(instanceId);
            lock (gate)
            {
                // A device that vanished from the registry keeps its last known description.
                if (!d.Known && cache.TryGetValue(instanceId, out var old) && old.Known) { old.Present = false; return old; }
                cache[instanceId] = d;
            }
            d.Physical = FindPhysical(d);
            return d;
        }

        /// <summary>Walks up the parent chain while the parent belongs to the same physical device (same container ID).</summary>
        static DeviceInfo FindPhysical(DeviceInfo d)
        {
            if (!d.Known || !d.HasRealContainer) return null;
            DeviceInfo best = null, cur = d;
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(cur.ParentId); depth++)
            {
                var p = Get(cur.ParentId);
                if (!p.Known || !string.Equals(p.ContainerId, d.ContainerId, StringComparison.OrdinalIgnoreCase)) break;
                var en = p.Enumerator;
                if (en == "ROOT" || en == "HTREE" || en == "ACPI" || en == "PCI" || en == "BTH") break;
                best = p;
                cur = p;
            }
            return best;
        }

        /// <summary>Instance IDs of all devices that are currently present.</summary>
        public static HashSet<string> PresentIds()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            const int flags = 0x100; // CM_GETIDLIST_FILTER_PRESENT
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (CM_Get_Device_ID_List_Size(out int len, null, flags) != 0 || len <= 0) return set;
                var buf = new char[len + 64];
                int cr = CM_Get_Device_ID_List(null, buf, buf.Length, flags);
                if (cr == 0x1A /*CR_BUFFER_SMALL*/) continue;
                if (cr != 0) return set;
                int start = 0;
                for (int i = 0; i < buf.Length; i++)
                {
                    if (buf[i] != '\0') continue;
                    if (i == start) break;
                    set.Add(new string(buf, start, i - start));
                    start = i + 1;
                }
                return set;
            }
            return set;
        }

        static DeviceInfo Query(string id)
        {
            var d = new DeviceInfo { InstanceId = id };
            IntPtr set = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
            if (set == INVALID) return d;
            try
            {
                var data = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                if (!SetupDiOpenDeviceInfo(set, id, IntPtr.Zero, 0, ref data)) return d;
                d.Known = true;
                d.FriendlyName = RegString(set, ref data, 0x0C);
                d.DeviceDesc = RegString(set, ref data, 0x00);
                d.ClassName = RegString(set, ref data, 0x07);
                d.Manufacturer = RegString(set, ref data, 0x0B);
                d.Location = RegString(set, ref data, 0x0D);
                d.BusDesc = PropString(set, ref data, DEVPKEY_Device_BusReportedDeviceDesc);
                d.ParentId = PropString(set, ref data, DEVPKEY_Device_Parent);
                d.ContainerId = PropGuid(set, ref data, DEVPKEY_Device_ContainerId);
                d.LastArrival = PropFileTime(set, ref data, DEVPKEY_Device_LastArrivalDate);
                d.LastRemoval = PropFileTime(set, ref data, DEVPKEY_Device_LastRemovalDate);
                d.Present = PropBool(set, ref data, DEVPKEY_Device_IsPresent) ?? false;
            }
            catch { }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return d;
        }

        static string RegString(IntPtr set, ref SP_DEVINFO_DATA data, int prop)
        {
            var buf = new byte[1024];
            if (!SetupDiGetDeviceRegistryProperty(set, ref data, prop, out int type, buf, buf.Length, out int req))
            {
                if (req <= buf.Length) return null;
                buf = new byte[req];
                if (!SetupDiGetDeviceRegistryProperty(set, ref data, prop, out type, buf, buf.Length, out req)) return null;
            }
            if (type != 1 && type != 2 && type != 7) return null; // REG_SZ / EXPAND_SZ / MULTI_SZ (first string)
            var s = Encoding.Unicode.GetString(buf, 0, Math.Max(0, Math.Min(req, buf.Length)));
            int z = s.IndexOf('\0');
            return (z >= 0 ? s.Substring(0, z) : s).Trim();
        }

        static byte[] Prop(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key, out uint type)
        {
            var buf = new byte[512];
            if (!SetupDiGetDeviceProperty(set, ref data, ref key, out type, buf, buf.Length, out int req, 0))
            {
                if (req <= buf.Length) return null;
                buf = new byte[req];
                if (!SetupDiGetDeviceProperty(set, ref data, ref key, out type, buf, buf.Length, out req, 0)) return null;
            }
            if (req < buf.Length) Array.Resize(ref buf, req);
            return buf;
        }

        static string PropString(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key)
        {
            var b = Prop(set, ref data, key, out uint type);
            if (b == null || type != 0x12 /*DEVPROP_TYPE_STRING*/) return null;
            var s = Encoding.Unicode.GetString(b);
            int z = s.IndexOf('\0');
            return (z >= 0 ? s.Substring(0, z) : s).Trim();
        }

        static string PropGuid(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key)
        {
            var b = Prop(set, ref data, key, out uint type);
            if (b == null || type != 0x0D /*GUID*/ || b.Length < 16) return null;
            return new Guid(b.Take(16).ToArray()).ToString("B");
        }

        static DateTime? PropFileTime(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key)
        {
            var b = Prop(set, ref data, key, out uint type);
            if (b == null || type != 0x10 /*FILETIME*/ || b.Length < 8) return null;
            try { return DateTime.FromFileTimeUtc(BitConverter.ToInt64(b, 0)).ToLocalTime(); } catch { return null; }
        }

        static bool? PropBool(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key)
        {
            var b = Prop(set, ref data, key, out uint type);
            if (b == null || type != 0x11 /*BOOLEAN*/ || b.Length < 1) return null;
            return b[0] != 0;
        }

        // ---- interop ---------------------------------------------------------------------------------

        static readonly IntPtr INVALID = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct DEVPROPKEY { public Guid fmtid; public uint pid; public DEVPROPKEY(string g, uint p) { fmtid = new Guid(g); pid = p; } }

        static readonly DEVPROPKEY DEVPKEY_Device_BusReportedDeviceDesc = new DEVPROPKEY("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4);
        static readonly DEVPROPKEY DEVPKEY_Device_IsPresent = new DEVPROPKEY("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 5);
        static readonly DEVPROPKEY DEVPKEY_Device_Parent = new DEVPROPKEY("4340a6c5-93fa-4706-972c-7b648008a5a7", 8);
        static readonly DEVPROPKEY DEVPKEY_Device_ContainerId = new DEVPROPKEY("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c", 2);
        static readonly DEVPROPKEY DEVPKEY_Device_LastArrivalDate = new DEVPROPKEY("83da6326-97a6-4088-9453-a1923f573b29", 102);
        static readonly DEVPROPKEY DEVPKEY_Device_LastRemovalDate = new DEVPROPKEY("83da6326-97a6-4088-9453-a1923f573b29", 103);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr classGuid, IntPtr hwndParent);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool SetupDiOpenDeviceInfo(IntPtr set, string instanceId, IntPtr hwndParent, int flags, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceRegistryPropertyW")]
        static extern bool SetupDiGetDeviceRegistryProperty(IntPtr set, ref SP_DEVINFO_DATA data, int property, out int regType, byte[] buf, int size, out int required);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDevicePropertyW")]
        static extern bool SetupDiGetDeviceProperty(IntPtr set, ref SP_DEVINFO_DATA data, ref DEVPROPKEY key, out uint type, byte[] buf, int size, out int required, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_List_SizeW")]
        static extern int CM_Get_Device_ID_List_Size(out int len, string filter, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_ListW")]
        static extern int CM_Get_Device_ID_List(string filter, char[] buffer, int len, int flags);
    }

    /// <summary>Name heuristics, class labels, ID parsing and privacy masking.</summary>
    internal static class DeviceNames
    {
        public const string SystemContainer = "{00000000-0000-0000-ffff-ffffffffffff}";

        static readonly string[] GenericNames =
        {
            "usb composite device", "usb input device", "hid-compliant device", "hid-compliant vendor-defined device",
            "hid-compliant consumer control device", "hid-compliant system controller", "hid keyboard device",
            "hid-compliant mouse", "usb mass storage device", "generic usb hub", "usb root hub", "usb root hub (usb 3.0)",
            "generic superspeed usb hub", "usb serial device", "usb audio device", "usb video device", "usb device",
            "generic attribute profile", "generic access profile", "device information service", "bluetooth le generic attribute service",
            "battery service", "hid over gatt", "bluetooth le device", "unknown usb device", "usb printing support",
            "hid-compliant game controller", "hid-compliant pen", "hid-compliant touch screen", "microsoft input configuration device",
            "portable device control device", "generic bluetooth radio", "generic volume", "generic non-pnp monitor",
            "generic pnp monitor", "disk drive", "volume", "usb attached scsi (uas) mass storage device",
        };

        public static bool IsGeneric(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            var n = name.Trim().ToLowerInvariant();
            if (Array.IndexOf(GenericNames, n) >= 0) return true;
            if (n.StartsWith("unknown usb device")) return true;
            if (n.StartsWith("hid-compliant ") && !n.Contains("(")) return true;
            if (n.StartsWith("bluetooth le generic") || n.StartsWith("generic attribute")) return true;
            if (n.StartsWith("@") || n.StartsWith("{")) return true; // unresolved resource strings
            return false;
        }

        public static bool IsGenericVendor(string m)
        {
            var n = m.Trim().ToLowerInvariant();
            return n.StartsWith("(standard") || n == "microsoft" || n == "generic" || n.StartsWith("(generic") || n == "compatible usb storage device";
        }

        public static string Vid(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var m = Regex.Match(id, @"VID[_&](?:02)?([0-9A-Fa-f]{4})(?![0-9A-Fa-f])", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
            m = Regex.Match(id, @"VEN_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        public static string Pid(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var m = Regex.Match(id, @"PID[_&]([0-9A-Fa-f]{4})(?![0-9A-Fa-f])", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
            m = Regex.Match(id, @"DEV_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        /// <summary>Software / virtual device nodes that never make Windows play the hardware sound.</summary>
        public static bool IsSoftware(string id, string cls)
        {
            if (string.IsNullOrEmpty(id)) return true;
            var u = id.ToUpperInvariant();
            if (u.StartsWith("SWD\\") || u.StartsWith("ROOT\\") || u.StartsWith("HTREE\\") || u.StartsWith("{") ||
                u.StartsWith("STORAGE\\VOLUMESNAPSHOT") || u.StartsWith("STORAGE\\VOLUME\\") || u.StartsWith("SW\\") ||
                u.StartsWith("UMB\\") || u.StartsWith("TS_") || u.StartsWith("VMS_") || u.StartsWith("ACPI_HAL\\"))
                return true;
            var c = (cls ?? "").ToLowerInvariant();
            return c == "softwaredevice" || c == "softwarecomponent" || c == "volumesnapshot" || c == "audioendpoint" || c == "printqueue";
        }

        public static string FallbackName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Unknown device";
            var parts = id.Split('\\');
            var vid = Vid(id); var pid = Pid(id);
            var vend = UsbVendors.Lookup(vid);
            if (vid != null && pid != null) return (vend ?? (parts[0].ToUpperInvariant() + " device")) + " " + vid + ":" + pid;
            if (parts.Length >= 2) return parts[0].ToUpperInvariant() + " " + parts[1];
            return id;
        }

        public static string ClassLabel(string cls, string id)
        {
            var c = (cls ?? "").ToLowerInvariant();
            switch (c)
            {
                case "hidclass": return "Input (HID)";
                case "keyboard": return "Keyboard";
                case "mouse": return "Mouse";
                case "usb": return "USB";
                case "usbdevice": return "USB device";
                case "bluetooth": return "Bluetooth";
                case "media": return "Audio";
                case "audioendpoint": return "Audio endpoint";
                case "camera": case "image": return "Camera";
                case "diskdrive": return "Disk";
                case "volume": return "Volume";
                case "cdrom": return "DVD / CD drive";
                case "wpd": return "Phone / portable";
                case "monitor": return "Monitor";
                case "display": return "Display adapter";
                case "net": return "Network";
                case "ports": return "COM port";
                case "printer": return "Printer";
                case "softwaredevice": return "Software device";
                case "softwarecomponent": return "Software component";
                case "xnacomposite": case "xboxcomposite": return "Controller";
                case "hdc": case "scsiadapter": return "Storage controller";
                case "biometric": return "Biometric";
                case "smartcardreader": return "Card reader";
                case "battery": return "Battery";
                case "system": return "System";
                case "": break;
                default: return cls;
            }
            var u = (id ?? "").ToUpperInvariant();
            if (u.StartsWith("USB")) return "USB";
            if (u.StartsWith("HID")) return "Input (HID)";
            if (u.StartsWith("BTH")) return "Bluetooth";
            return "Device";
        }

        public static string Glyph(DeviceInfo d)
        {
            var c = (d.ClassName ?? "").ToLowerInvariant();
            var n = (d.Name ?? "").ToLowerInvariant();
            var u = (d.InstanceId ?? "").ToUpperInvariant();
            if (n.Contains("controller") && (n.Contains("xbox") || n.Contains("game") || n.Contains("dualsense") || n.Contains("gamepad"))) return Theme.GGamepad;
            if (c == "xnacomposite" || c == "xboxcomposite" || n.Contains("gamepad") || n.Contains("joystick")) return Theme.GGamepad;
            if (c == "keyboard" || n.Contains("keyboard")) return Theme.GKeyboard;
            if (c == "mouse" || n.Contains("mouse") || n.Contains("receiver")) return Theme.GMouse;
            if (n.Contains("headset") || n.Contains("headphone") || n.Contains("earbuds") || n.Contains("buds")) return Theme.GHeadset;
            if (c == "media" || c == "audioendpoint" || n.Contains("speaker") || n.Contains("audio")) return Theme.GSpeaker;
            if (c == "camera" || c == "image" || n.Contains("webcam") || n.Contains("camera")) return Theme.GCamera;
            if (c == "diskdrive" || c == "volume" || c == "cdrom" || n.Contains("storage") || n.Contains("drive")) return Theme.GDrive;
            if (c == "wpd" || n.Contains("phone") || n.Contains("iphone") || n.Contains("android")) return Theme.GPhone;
            if (c == "monitor" || c == "display" || u.StartsWith("DISPLAY\\")) return Theme.GMonitor;
            if (c == "bluetooth" || u.StartsWith("BTH")) return Theme.GBluetooth;
            if (c == "net") return Theme.GNetwork;
            if (c == "printer") return Theme.GPrinter;
            if (d.IsSoftware) return Theme.GSoftware;
            if (u.StartsWith("USB")) return Theme.GUsb;
            if (u.StartsWith("PCI")) return Theme.GChip;
            return Theme.GDevices;
        }

        /// <summary>
        /// Privacy-safe form of an instance ID: keeps the bus and VID/PID, drops serial numbers, MAC addresses
        /// and instance suffixes. e.g. USB\VID_046D&amp;PID_C54D\…  or  BTHLE\…
        /// </summary>
        public static string Mask(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var parts = id.Split('\\');
            var en = parts[0].StartsWith("{") ? "{…}" : parts[0].ToUpperInvariant();
            var vid = Vid(id); var pid = Pid(id);
            if (vid != null && pid != null)
            {
                bool pci = Regex.IsMatch(id, "VEN_", RegexOptions.IgnoreCase) && !Regex.IsMatch(id, "VID", RegexOptions.IgnoreCase);
                return en + "\\" + (pci ? "VEN_" + vid + "&DEV_" + pid : "VID_" + vid + "&PID_" + pid) + "\\…";
            }
            if (parts.Length >= 2)
            {
                // Keep only short, non-hex-looking device type tokens (e.g. MMDEVAPI, LEN67E1); hide anything serial-like.
                var dev = parts[1];
                if (dev.Length <= 24 && !Regex.IsMatch(dev, "[0-9A-Fa-f]{8,}") && !dev.Contains("{")) return en + "\\" + dev + "\\…";
            }
            return en + "\\…";
        }

        /// <summary>Key that groups all device nodes of one physical device (USB composite children, BLE services, ...).</summary>
        public static string GroupKey(DeviceInfo d)
        {
            // Same VID:PID = same model, even if Windows gave it a new container on another port.
            var vid = d.Vid; var pid = d.Pid;
            var en = d.Top.Enumerator;
            if (vid != null && pid != null && en != "PCI" && en != "DISPLAY") return "V" + vid + ":" + pid;
            if (d.HasRealContainer) return "C" + d.ContainerId.ToLowerInvariant();
            // Strip the instance suffix so the same device on the same port maps to one key.
            int last = d.InstanceId.LastIndexOf('\\');
            return "I" + (last > 0 ? d.InstanceId.Substring(0, last) : d.InstanceId).ToUpperInvariant();
        }

        /// <summary>How good a member is as the title of its group (higher = better).</summary>
        public static int TitleScore(DeviceInfo d)
        {
            int s = 0;
            if (!d.Known) s -= 50;
            if (!IsGeneric(d.RawName)) s += 40;
            else if (!IsGeneric(d.BusDesc)) s += 25;
            var u = d.InstanceId.ToUpperInvariant();
            if (u.StartsWith("BTHLE\\DEV_") || u.StartsWith("BTHENUM\\DEV_")) s += 30;
            if (u.StartsWith("USB\\") && !u.Contains("&MI_")) s += 20;
            if (u.StartsWith("SWD\\MMDEVAPI")) s += 5; // audio endpoints carry the headset's real name
            if (d.IsSoftware) s -= 10;
            if (u.Contains("&COL0") || u.Contains("&MI_")) s -= 5;
            return s;
        }
    }
}
