using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;

namespace DingDetective
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(0x10, 0x12, 0x1F);
        public static readonly Color Card = Color.FromArgb(0x1A, 0x1D, 0x33);
        public static readonly Color CardHover = Color.FromArgb(0x22, 0x26, 0x42);
        public static readonly Color CardActive = Color.FromArgb(0x1C, 0x2A, 0x45);
        public static readonly Color Border = Color.FromArgb(0x2A, 0x2E, 0x4D);
        public static readonly Color Chip = Color.FromArgb(0x26, 0x2A, 0x48);
        public static readonly Color Fg = Color.FromArgb(0xED, 0xEF, 0xFF);
        public static readonly Color SubText = Color.FromArgb(0x9A, 0xA0, 0xC3);
        public static readonly Color Faint = Color.FromArgb(0x6B, 0x71, 0x98);
        public static readonly Color Accent = Color.FromArgb(0x2D, 0xD4, 0xBF);   // teal
        public static readonly Color Accent2 = Color.FromArgb(0x63, 0x8C, 0xF8);  // indigo-blue
        public static readonly Color Danger = Color.FromArgb(0xF8, 0x71, 0x71);   // flapping
        public static readonly Color Ok = Color.FromArgb(0x4A, 0xDE, 0x80);       // connected
        public static readonly Color Warn = Color.FromArgb(0xFB, 0xBF, 0x24);     // disconnected
        public static readonly Color InfoC = Color.FromArgb(0x93, 0xA4, 0xF5);    // driver / info

        // Segoe Fluent Icons (Windows 11) / Segoe MDL2 Assets (Windows 10) glyphs
        public const string GSettings = "\uE713", GMinimize = "\uE921", GClose = "\uE8BB", GCheck = "\uE73E",
            GOpen = "\uE8A7", GPower = "\uE7E8", GFolder = "\uE838", GInfo = "\uE946", GClear = "\uE894",
            GUsb = "\uE88E", GKeyboard = "\uE765", GMouse = "\uE962", GBluetooth = "\uE702", GSpeaker = "\uE7F5",
            GHeadset = "\uE7F6", GCamera = "\uE722", GDrive = "\uEDA2", GPhone = "\uE8EA", GMonitor = "\uE7F4",
            GGamepad = "\uE7FC", GNetwork = "\uE839", GPrinter = "\uE749", GChip = "\uE950", GDevices = "\uE772",
            GPlugIn = "\uE710", GPlugOut = "\uE738", GWarning = "\uE7BA", GSearch = "\uE721", GSave = "\uE74E",
            GCopy = "\uE8C8", GBell = "\uEA8F", GHistory = "\uE81C", GLive = "\uE9D9", GPlay = "\uE768",
            GRefresh = "\uE72C", GEye = "\uE7B3", GFilter = "\uE71C", GVolume = "\uE767", GChevron = "\uE76C",
            GPin = "\uE718", GSoftware = "\uE74C";

        static readonly string IconFamily = FontExists("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        static bool FontExists(string name)
        {
            using (var f = new Font(name, 10)) return f.Name == name;
        }

        /// <summary>Fonts are sized in logical pixels; the canvas scale transform does the DPI work.</summary>
        public static Font Ui(float px, bool semibold = false, bool bold = false)
        {
            string fam = semibold ? "Segoe UI Semibold" : "Segoe UI";
            var key = fam + px + bold;
            if (!fonts.TryGetValue(key, out var f))
                fonts[key] = f = new Font(fam, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }

        public static Font Icons(float px)
        {
            var key = "icons" + px;
            if (!fonts.TryGetValue(key, out var f)) fonts[key] = f = new Font(IconFamily, px, GraphicsUnit.Pixel);
            return f;
        }

        static Bitmap appIcon;
        public static Bitmap AppIcon
        {
            get
            {
                if (appIcon == null)
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DingDetective.ico"))
                    using (var ico = new Icon(s, 256, 256))
                        appIcon = ico.ToBitmap();
                }
                return appIcon;
            }
        }

        public static Icon LoadIcon(int size)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DingDetective.ico"))
                return new Icon(s, size, size);
        }

        public static void Setup(Graphics g, bool transparentTarget = false)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = transparentTarget ? TextRenderingHint.AntiAlias : TextRenderingHint.AntiAliasGridFit;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w = 1f)
        {
            using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static void FillGradient(Graphics g, RectangleF r, float rad, Color a, Color b, float angle = 45f)
        {
            using (var p = Round(r, rad))
            using (var br = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), a, b, angle))
                g.FillPath(br, p);
        }

        public static void FillCircleGradient(Graphics g, RectangleF r, Color a, Color b)
        {
            using (var br = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), a, b, 45f))
                g.FillEllipse(br, r);
        }

        public static void Circle(Graphics g, RectangleF r, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r);
        }

        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r,
            StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool ellipsis = true)
        {
            s = s ?? "";
            // GDI+'s own ellipsis trimming stretches word spacing, so trim manually.
            if (ellipsis && s.Length > 1 && Measure(g, s, f) > r.Width - 6)
            {
                int lo = 0, hi = s.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (Measure(g, s.Substring(0, mid).TrimEnd() + "\u2026", f) <= r.Width - 6) lo = mid; else hi = mid - 1;
                }
                s = s.Substring(0, lo).TrimEnd() + "\u2026";
            }
            using (var sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip))
            using (var b = new SolidBrush(c))
            {
                sf.Alignment = h; sf.LineAlignment = v;
                sf.Trimming = StringTrimming.None;
                g.DrawString(s, f, b, r, sf);
            }
        }

        public static void Glyph(Graphics g, string glyph, float px, Color c, RectangleF r)
        {
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
            using (var b = new SolidBrush(c))
            {
                sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                // Icon fonts sit slightly high in their em box; nudge to optical center.
                g.DrawString(glyph, Icons(px), b, new RectangleF(r.X, r.Y + px * 0.04f, r.Width, r.Height), sf);
            }
        }

        public static float Measure(Graphics g, string s, Font f)
        {
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces })
                return g.MeasureString(s, f, 10000, sf).Width;
        }

        public static void Toggle(Graphics g, RectangleF r, bool on, bool hover)
        {
            float rad = r.Height / 2;
            if (on) FillGradient(g, r, rad, Accent, Accent2, 0f);
            else
            {
                Fill(g, r, rad, hover ? Color.FromArgb(0x30, 0x35, 0x5A) : Color.FromArgb(0x26, 0x2A, 0x48));
                Stroke(g, r, rad, Color.FromArgb(0x3A, 0x40, 0x68));
            }
            float k = r.Height - 6;
            float x = on ? r.Right - 3 - k : r.X + 3;
            Circle(g, new RectangleF(x, r.Y + 3, k, k), on ? Color.White : SubText);
        }

        /// <summary>Draws a keyboard key cap; returns its width.</summary>
        public static float Keycap(Graphics g, string text, float x, float y, float h = 22, float px = 11.5f, bool accent = false)
        {
            var f = Ui(px, true);
            float w = Math.Max(h, Measure(g, text, f) + 14);
            var r = new RectangleF(x, y, w, h);
            Fill(g, new RectangleF(r.X, r.Y + 1.5f, r.Width, r.Height), 5, Color.FromArgb(0x0C, 0x0E, 0x1A));
            Fill(g, r, 5, accent ? Color.FromArgb(0x23, 0x35, 0x5C) : Chip);
            Stroke(g, r, 5, accent ? Color.FromArgb(0x3B, 0x6E, 0x9E) : Color.FromArgb(0x38, 0x3D, 0x63));
            Text(g, text, f, accent ? Color.FromArgb(0xBF, 0xE8, 0xFF) : Fg, r, StringAlignment.Center, StringAlignment.Center, false);
            return w;
        }

        public static float Keycaps(Graphics g, string[] parts, float x, float y, float h = 22, float px = 11.5f, bool accent = false)
        {
            float x0 = x;
            for (int i = 0; i < parts.Length; i++)
            {
                x += Keycap(g, parts[i], x, y, h, px, accent);
                if (i < parts.Length - 1)
                {
                    Text(g, "+", Ui(px), Faint, new RectangleF(x, y, 12, h), StringAlignment.Center, StringAlignment.Center, false);
                    x += 12;
                }
            }
            return x - x0;
        }

        public static void Pill(Graphics g, string text, float x, float y, Color fg, Color bg, out float width, float px = 10.5f)
        {
            var f = Ui(px, true);
            width = Measure(g, text, f) + 14;
            var r = new RectangleF(x, y, width, 18);
            Fill(g, r, 9, bg);
            Text(g, text, f, fg, r, StringAlignment.Center, StringAlignment.Center, false);
        }

        public static Color Mix(Color a, Color b, float t) =>
            Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
}
