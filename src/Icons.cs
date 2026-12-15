// Draws key images and manifest icons with the Windows icon font (Segoe Fluent Icons / MDL2 Assets).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace AudioToggle
{
    static class Icons
    {
        public const char GlyphVolume = '';
        public const char GlyphSpeakers = '';
        public const char GlyphHeadphones = '';
        public const char GlyphMonitor = '';
        public const char GlyphBluetooth = '';
        public const char GlyphSettings = '';
        public const char GlyphAlert = '';

        public const char GlyphPin = (char)0xE718;

        public const int BadgeNone = 0, BadgeOn = 1, BadgeOff = 2, BadgeBusy = 3;

        public static readonly Color ColorA = Color.FromArgb(0x4F, 0xC3, 0xF7);   // output 1: blue
        public static readonly Color ColorB = Color.FromArgb(0xB3, 0x88, 0xFF);   // output 2: violet
        public static readonly Color ColorC = Color.FromArgb(0x66, 0xD1, 0x9E);   // hold output: green
        public static readonly Color Neutral = Color.FromArgb(0x9A, 0x9A, 0xA2);
        public static readonly Color Busy = Color.FromArgb(0xFF, 0xB7, 0x4D);
        public static readonly Color Error = Color.FromArgb(0xFF, 0x6B, 0x6B);
        static readonly Color BtOn = Color.FromArgb(0x2F, 0x80, 0xED);
        static readonly Color BtOff = Color.FromArgb(0x55, 0x55, 0x5C);
        static readonly Color Background = Color.FromArgb(0x1B, 0x1B, 0x20);

        static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        static FontFamily iconFont;

        static FontFamily IconFont
        {
            get
            {
                if (iconFont == null)
                {
                    foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                    {
                        try { iconFont = new FontFamily(name); break; } catch (ArgumentException) { }
                    }
                    if (iconFont == null) iconFont = FontFamily.GenericSansSerif;
                }
                return iconFont;
            }
        }

        public static char GlyphFor(AudioDevice d)
        {
            if (d == null) return GlyphVolume;
            switch (d.FormFactor)
            {
                case 3: case 5: return GlyphHeadphones;   // headphones, headset
                case 9: return GlyphMonitor;              // HDMI / DisplayPort audio
                case 1: case 2: case 8: return GlyphSpeakers;
            }
            return d.Bluetooth ? GlyphHeadphones : GlyphVolume;
        }

        // 144x144 key image as a data URL. Results are cached because the key is redrawn often.
        // pinned draws a pin in the top-left corner: the hold output (override) is on.
        public static string Key(char glyph, Color color, int badge, bool pinned = false)
        {
            string cacheKey = ((int)glyph) + "|" + color.ToArgb() + "|" + badge + "|" + pinned;
            lock (Cache)
            {
                string hit;
                if (Cache.TryGetValue(cacheKey, out hit)) return hit;
            }
            string url;
            using (var bmp = new Bitmap(144, 144, PixelFormat.Format32bppArgb))
            using (var g = Prepare(bmp))
            {
                g.Clear(Background);
                using (var halo = new SolidBrush(Color.FromArgb(38, color)))
                    g.FillEllipse(halo, 30, 10, 84, 84);
                DrawGlyph(g, glyph, 50, color, new PointF(72, 52));
                if (pinned)
                {
                    using (var dot = new SolidBrush(color))
                        g.FillEllipse(dot, 9, 9, 30, 30);
                    DrawGlyph(g, GlyphPin, 17, Background, new PointF(24, 24));
                }
                if (badge != BadgeNone)
                {
                    Color fill = badge == BadgeOn ? BtOn : badge == BadgeBusy ? Busy : BtOff;
                    using (var ring = new SolidBrush(Background))
                        g.FillEllipse(ring, 102, 6, 36, 36);
                    using (var dot = new SolidBrush(fill))
                        g.FillEllipse(dot, 105, 9, 30, 30);
                    Color mark = badge == BadgeOff ? Color.FromArgb(0xB0, 0xB0, 0xB8) : Color.White;
                    DrawGlyph(g, GlyphBluetooth, 17, mark, new PointF(120, 24));
                    if (badge == BadgeOff)
                    {
                        using (var pen = new Pen(Color.FromArgb(0xFF, 0x6B, 0x6B), 3f))
                            g.DrawLine(pen, 111, 15, 129, 33);
                    }
                }
                url = "data:image/png;base64," + ToBase64(bmp);
            }
            lock (Cache) Cache[cacheKey] = url;
            return url;
        }

        // Icons the manifest needs: action list icon, category icon, plugin icon, default key image.
        public static void WriteManifestImages(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (int scale in new[] { 1, 2 })
            {
                string suffix = scale == 2 ? "@2x" : "";
                SaveGlyph(Path.Combine(dir, "action" + suffix + ".png"), 20 * scale, GlyphHeadphones, Color.White, Color.Transparent);
                SaveGlyph(Path.Combine(dir, "category" + suffix + ".png"), 28 * scale, GlyphHeadphones, Color.White, Color.Transparent);
                SaveGlyph(Path.Combine(dir, "plugin" + suffix + ".png"), 256 * scale, GlyphHeadphones, ColorA, Background);
                SaveGlyph(Path.Combine(dir, "key" + suffix + ".png"), 72 * scale, GlyphHeadphones, Neutral, Background);
            }
        }

        static void SaveGlyph(string path, int size, char glyph, Color color, Color background)
        {
            using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (var g = Prepare(bmp))
            {
                g.Clear(background);
                bool tile = background.A != 0;
                float glyphSize = tile ? size * 0.5f : size * 0.82f;
                float y = tile && size >= 144 && size < 256 ? size * 0.4f : size / 2f;   // key image leaves room for the title
                DrawGlyph(g, glyph, glyphSize, color, new PointF(size / 2f, y));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static Graphics Prepare(Bitmap bmp)
        {
            var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            return g;
        }

        static void DrawGlyph(Graphics g, char glyph, float pixelSize, Color color, PointF center)
        {
            using (var font = new Font(IconFont, pixelSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                var box = new RectangleF(center.X - pixelSize, center.Y - pixelSize, pixelSize * 2, pixelSize * 2);
                g.DrawString(glyph.ToString(), font, brush, box, format);
            }
        }

        static string ToBase64(Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }
        }
    }
}
