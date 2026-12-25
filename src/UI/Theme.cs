using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using YuTie.Native;

namespace YuTie.UI
{
    internal static class Theme
    {
        public static readonly Color MainBg = Color.FromArgb(246, 243, 235);
        public static readonly Color Surface = Color.FromArgb(255, 254, 250);
        public static readonly Color White = Color.White;
        public static readonly Color Ink = Color.FromArgb(27, 43, 40);
        public static readonly Color Secondary = Color.FromArgb(99, 113, 107);
        public static readonly Color Muted = Color.FromArgb(139, 149, 143);
        public static readonly Color Border = Color.FromArgb(231, 224, 211);
        public static readonly Color BorderStrong = Color.FromArgb(211, 202, 186);
        public static readonly Color HoverBg = Color.FromArgb(248, 245, 237);
        public static readonly Color Accent = Color.FromArgb(235, 104, 72);
        public static readonly Color AccentHover = Color.FromArgb(219, 86, 56);
        public static readonly Color AccentPressed = Color.FromArgb(196, 72, 44);
        public static readonly Color AccentSoft = Color.FromArgb(254, 238, 229);
        public static readonly Color AccentSoftHover = Color.FromArgb(252, 221, 205);
        public static readonly Color AccentText = Color.FromArgb(194, 77, 48);
        public static readonly Color Amber = Color.FromArgb(255, 197, 105);
        public static readonly Color AmberSoft = Color.FromArgb(253, 241, 215);
        public static readonly Color SideTop = Color.FromArgb(23, 69, 62);
        public static readonly Color SideBottom = Color.FromArgb(12, 46, 42);
        public static readonly Color SideSolid = Color.FromArgb(17, 58, 52);
        public static readonly Color SideText = Color.FromArgb(251, 248, 238);
        public static readonly Color SideMuted = Color.FromArgb(159, 192, 183);
        public static readonly Color SideFaint = Color.FromArgb(126, 164, 154);
        public static readonly Color SideHover = Color.FromArgb(29, 78, 70);
        public static readonly Color SideActive = Color.FromArgb(38, 92, 82);
        public static readonly Color SideCard = Color.FromArgb(29, 76, 68);
        public static readonly Color SideCardBorder = Color.FromArgb(46, 99, 89);
        public static readonly Color Mint = Color.FromArgb(100, 224, 176);
        public static readonly Color Danger = Color.FromArgb(203, 70, 62);
        public static readonly Color DangerSoft = Color.FromArgb(253, 235, 232);
        public static readonly Color ErrorBorder = Color.FromArgb(224, 104, 92);
        public static readonly Color KeyFill = Color.FromArgb(22, 66, 59);
        public static readonly Color KeyText = Color.FromArgb(255, 249, 234);
        public static readonly Color KeySeparator = Color.FromArgb(134, 154, 145);
        public static readonly Color KeyConflictFill = Color.FromArgb(146, 70, 59);
        public static readonly Color ToastBg = Color.FromArgb(23, 59, 53);
        public static readonly Color ToastText = Color.FromArgb(255, 252, 244);

        public static readonly Color[] AccentColors =
        {
            Color.FromArgb(232, 112, 76),
            Color.FromArgb(27, 139, 124),
            Color.FromArgb(61, 124, 196),
            Color.FromArgb(130, 90, 194),
            Color.FromArgb(201, 138, 39),
            Color.FromArgb(200, 87, 121)
        };

        public static readonly Color[] AccentSoftColors =
        {
            Color.FromArgb(253, 234, 223),
            Color.FromArgb(222, 243, 238),
            Color.FromArgb(229, 240, 251),
            Color.FromArgb(240, 233, 250),
            Color.FromArgb(252, 241, 214),
            Color.FromArgb(251, 232, 239)
        };

        public static readonly Color[] AccentDarkColors =
        {
            Color.FromArgb(178, 77, 44),
            Color.FromArgb(17, 104, 93),
            Color.FromArgb(38, 89, 151),
            Color.FromArgb(97, 62, 158),
            Color.FromArgb(145, 97, 23),
            Color.FromArgb(157, 57, 88)
        };

        public static readonly string[] AccentNames =
        {
            "珊瑚橙", "松石绿", "湖水蓝", "藤萝紫", "琥珀黄", "玫瑰粉"
        };

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly object FontLock = new object();

        public static Font Font(float pixels, FontStyle style)
        {
            string key = pixels.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            lock (FontLock)
            {
                Font font;
                if (!FontCache.TryGetValue(key, out font))
                {
                    font = new Font("Microsoft YaHei UI", pixels, style, GraphicsUnit.Pixel);
                    FontCache[key] = font;
                }
                return font;
            }
        }

        public static Font Regular(float pixels)
        {
            return Font(pixels, FontStyle.Regular);
        }

        public static Font Bold(float pixels)
        {
            return Font(pixels, FontStyle.Bold);
        }

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return path;
            }
            float diameter = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (diameter <= 0.01f)
            {
                path.AddRectangle(rect);
                return path;
            }
            RectangleF arc = new RectangleF(rect.X, rect.Y, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rect.X;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRoundedBorder(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Center;
                g.DrawPath(pen, path);
            }
        }

        public static Color Blend(Color a, Color b, double amount)
        {
            amount = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * amount),
                (int)(a.G + (b.G - a.G) * amount),
                (int)(a.B + (b.B - a.B) * amount));
        }

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static void ApplyRoundedRegion(Form form, int radius)
        {
            if (form.Width <= 0 || form.Height <= 0) return;
            using (GraphicsPath path = RoundRect(new RectangleF(0, 0, form.Width, form.Height), radius))
            {
                Region old = form.Region;
                form.Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        public static void BeginDrag(Form form)
        {
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(form.Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero);
        }

        public static string Ellipsize(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r", " ").Replace("\n", " ");
            while (text.IndexOf("  ", StringComparison.Ordinal) >= 0) text = text.Replace("  ", " ");
            text = text.Trim();
            if (text.Length <= maxLength) return text;
            return text.Substring(0, Math.Max(0, maxLength - 1)) + "…";
        }
    }
}
