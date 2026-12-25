using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YuTie.UI
{
    internal static class BrandArt
    {
        // Normalised lightning-bolt outline drawn inside a square rounded tile.
        private static readonly float[] Bolt =
        {
            0.585f, 0.105f,
            0.235f, 0.555f,
            0.455f, 0.555f,
            0.375f, 0.900f,
            0.765f, 0.425f,
            0.535f, 0.425f,
            0.645f, 0.105f
        };

        public static void DrawMark(Graphics g, RectangleF bounds, Color start, Color end, Color bolt)
        {
            SmoothingMode oldSmoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (GraphicsPath tile = Theme.RoundRect(bounds, bounds.Width * 0.285f))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new RectangleF(bounds.X - 1, bounds.Y - 1, bounds.Width + 2, bounds.Height + 2), start, end, 48f))
            {
                g.FillPath(brush, tile);
            }
            PointF[] points = new PointF[Bolt.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new PointF(bounds.X + Bolt[i * 2] * bounds.Width, bounds.Y + Bolt[i * 2 + 1] * bounds.Height);
            }
            using (SolidBrush brush = new SolidBrush(bolt))
            {
                g.FillPolygon(brush, points);
            }
            g.SmoothingMode = oldSmoothing;
        }

        public static Bitmap RenderBitmap(int size)
        {
            Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                RectangleF bounds = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                DrawMark(g, bounds,
                    Color.FromArgb(38, 162, 144),
                    Color.FromArgb(11, 78, 70),
                    Color.FromArgb(255, 221, 153));
            }
            return bitmap;
        }

        /// <summary>
        /// Build a PNG-compressed multi-resolution .ico for embedding in the executable.
        /// </summary>
        public static void WriteIconFile(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            byte[][] frames = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap bitmap = RenderBitmap(sizes[i]))
                using (System.IO.MemoryStream stream = new System.IO.MemoryStream())
                {
                    bitmap.Save(stream, ImageFormat.Png);
                    frames[i] = stream.ToArray();
                }
            }
            using (System.IO.BinaryWriter writer = new System.IO.BinaryWriter(System.IO.File.Create(path)))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write((uint)frames[i].Length);
                    writer.Write((uint)offset);
                    offset += frames[i].Length;
                }
                for (int i = 0; i < frames.Length; i++) writer.Write(frames[i]);
            }
        }
    }
}
