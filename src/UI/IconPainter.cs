using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace YuTie.UI
{
    internal enum IconKind
    {
        None,
        Plus,
        Search,
        Settings,
        Copy,
        Edit,
        Trash,
        Close,
        Check,
        Bolt,
        Grid,
        Key,
        CirclePlus,
        Keyboard,
        Warning,
        Info,
        Clear,
        Pin,
        Send,
        Minimize,
        MoveUp,
        MoveDown
    }

    internal static class IconPainter
    {
        public static void Draw(Graphics g, IconKind kind, RectangleF area, Color color, float stroke, Color? background = null)
        {
            if (kind == IconKind.None || area.Width <= 0 || area.Height <= 0) return;
            GraphicsState saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = Math.Min(area.Width, area.Height) / 24f;
            g.TranslateTransform(area.X + (area.Width - 24f * scale) / 2f, area.Y + (area.Height - 24f * scale) / 2f);
            g.ScaleTransform(scale, scale);
            using (Pen pen = new Pen(color, stroke / scale))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case IconKind.Plus:
                        g.DrawLine(pen, 12f, 5f, 12f, 19f);
                        g.DrawLine(pen, 5f, 12f, 19f, 12f);
                        break;
                    case IconKind.Search:
                        g.DrawEllipse(pen, 4f, 4f, 12.5f, 12.5f);
                        g.DrawLine(pen, 15.2f, 15.2f, 20f, 20f);
                        break;
                    case IconKind.Settings:
                        g.DrawLine(pen, 3.5f, 6.5f, 7f, 6.5f);
                        g.DrawLine(pen, 11.3f, 6.5f, 20.5f, 6.5f);
                        g.DrawEllipse(pen, 7f, 4.1f, 4.8f, 4.8f);
                        g.DrawLine(pen, 3.5f, 12f, 13f, 12f);
                        g.DrawLine(pen, 17.3f, 12f, 20.5f, 12f);
                        g.DrawEllipse(pen, 13f, 9.6f, 4.8f, 4.8f);
                        g.DrawLine(pen, 3.5f, 17.5f, 6f, 17.5f);
                        g.DrawLine(pen, 10.3f, 17.5f, 20.5f, 17.5f);
                        g.DrawEllipse(pen, 6f, 15.1f, 4.8f, 4.8f);
                        break;
                    case IconKind.Copy:
                        using (GraphicsPath back = Theme.RoundRect(new RectangleF(4.5f, 4.5f, 11f, 11f), 2.6f))
                        {
                            g.DrawPath(pen, back);
                        }
                        using (GraphicsPath front = Theme.RoundRect(new RectangleF(8.5f, 8.5f, 11f, 11f), 2.6f))
                        {
                            if (background.HasValue)
                            {
                                using (SolidBrush cover = new SolidBrush(background.Value))
                                {
                                    g.FillPath(cover, front);
                                }
                            }
                            g.DrawPath(pen, front);
                        }
                        break;
                    case IconKind.Edit:
                        g.DrawPolygon(pen, new[]
                        {
                            new PointF(4f, 20f), new PointF(5.3f, 15f), new PointF(15.6f, 4.7f),
                            new PointF(19.3f, 8.4f), new PointF(9f, 18.7f)
                        });
                        g.DrawLine(pen, 13.9f, 6.4f, 17.6f, 10.1f);
                        g.DrawLine(pen, 5.3f, 15f, 9f, 18.7f);
                        break;
                    case IconKind.Trash:
                        g.DrawLine(pen, 3.8f, 6.8f, 20.2f, 6.8f);
                        g.DrawLine(pen, 9f, 6.8f, 9f, 4.3f);
                        g.DrawLine(pen, 9f, 4.3f, 15f, 4.3f);
                        g.DrawLine(pen, 15f, 4.3f, 15f, 6.8f);
                        g.DrawLine(pen, 6.2f, 6.8f, 7.4f, 20f);
                        g.DrawLine(pen, 7.4f, 20f, 16.6f, 20f);
                        g.DrawLine(pen, 16.6f, 20f, 17.8f, 6.8f);
                        g.DrawLine(pen, 10.3f, 10.6f, 10.7f, 16.5f);
                        g.DrawLine(pen, 13.7f, 10.6f, 13.3f, 16.5f);
                        break;
                    case IconKind.Close:
                        g.DrawLine(pen, 6f, 6f, 18f, 18f);
                        g.DrawLine(pen, 18f, 6f, 6f, 18f);
                        break;
                    case IconKind.Check:
                        g.DrawLines(pen, new[] { new PointF(4.8f, 12.5f), new PointF(9.7f, 17.4f), new PointF(19.2f, 7f) });
                        break;
                    case IconKind.Clear:
                        g.DrawLine(pen, 5.5f, 5.5f, 18.5f, 18.5f);
                        g.DrawLine(pen, 18.5f, 5.5f, 5.5f, 18.5f);
                        break;
                    case IconKind.Bolt:
                        g.FillPolygon(brush, new[]
                        {
                            new PointF(13.6f, 1.8f), new PointF(4.7f, 13.3f), new PointF(10.7f, 13.3f),
                            new PointF(8.9f, 22.2f), new PointF(19.2f, 10f), new PointF(12.9f, 10f)
                        });
                        break;
                    case IconKind.Grid:
                        using (GraphicsPath p1 = Theme.RoundRect(new RectangleF(3.5f, 3.5f, 6.8f, 6.8f), 1.8f))
                        using (GraphicsPath p2 = Theme.RoundRect(new RectangleF(13.7f, 3.5f, 6.8f, 6.8f), 1.8f))
                        using (GraphicsPath p3 = Theme.RoundRect(new RectangleF(3.5f, 13.7f, 6.8f, 6.8f), 1.8f))
                        using (GraphicsPath p4 = Theme.RoundRect(new RectangleF(13.7f, 13.7f, 6.8f, 6.8f), 1.8f))
                        {
                            g.DrawPath(pen, p1);
                            g.DrawPath(pen, p2);
                            g.DrawPath(pen, p3);
                            g.DrawPath(pen, p4);
                        }
                        break;
                    case IconKind.Key:
                        g.DrawEllipse(pen, 2.6f, 7.1f, 9.2f, 9.2f);
                        g.DrawLine(pen, 11.4f, 12f, 21.3f, 12f);
                        g.DrawLine(pen, 17.2f, 12f, 17.2f, 15.8f);
                        g.DrawLine(pen, 20.5f, 12f, 20.5f, 15.1f);
                        break;
                    case IconKind.CirclePlus:
                        g.DrawEllipse(pen, 3.3f, 3.3f, 17.4f, 17.4f);
                        g.DrawLine(pen, 12f, 7.8f, 12f, 16.2f);
                        g.DrawLine(pen, 7.8f, 12f, 16.2f, 12f);
                        break;
                    case IconKind.Keyboard:
                        using (GraphicsPath body = Theme.RoundRect(new RectangleF(2.5f, 5.2f, 19f, 13.6f), 3f))
                        {
                            g.DrawPath(pen, body);
                        }
                        for (int i = 0; i < 4; i++) g.FillEllipse(brush, 6.1f + i * 3.05f, 8.9f, 1.6f, 1.6f);
                        g.DrawLine(pen, 7.2f, 14.8f, 16.8f, 14.8f);
                        break;
                    case IconKind.Warning:
                        g.DrawEllipse(pen, 3f, 3f, 18f, 18f);
                        g.DrawLine(pen, 12f, 7f, 12f, 13f);
                        g.FillEllipse(brush, 11f, 16.1f, 2f, 2f);
                        break;
                    case IconKind.Info:
                        g.DrawEllipse(pen, 3f, 3f, 18f, 18f);
                        g.FillEllipse(brush, 11f, 6.6f, 2f, 2f);
                        g.DrawLine(pen, 12f, 11f, 12f, 17f);
                        break;
                    case IconKind.Pin:
                        g.DrawPolygon(pen, new[]
                        {
                            new PointF(8f, 3.8f), new PointF(16f, 3.8f), new PointF(14.8f, 8.5f),
                            new PointF(18.4f, 12.1f), new PointF(18.4f, 13.6f), new PointF(5.6f, 13.6f),
                            new PointF(5.6f, 12.1f), new PointF(9.2f, 8.5f)
                        });
                        g.DrawLine(pen, 12f, 13.6f, 12f, 20.4f);
                        break;
                    case IconKind.Send:
                        g.DrawLine(pen, 3.6f, 11.6f, 20.4f, 4f);
                        g.DrawLine(pen, 20.4f, 4f, 13.2f, 20.4f);
                        g.DrawLine(pen, 13.2f, 20.4f, 10.4f, 13.2f);
                        g.DrawLine(pen, 10.4f, 13.2f, 3.6f, 11.6f);
                        break;
                    case IconKind.Minimize:
                        g.DrawLine(pen, 5.5f, 16.5f, 18.5f, 16.5f);
                        break;
                    case IconKind.MoveUp:
                        g.DrawLine(pen, 12f, 19f, 12f, 5.5f);
                        g.DrawLines(pen, new[] { new PointF(5.8f, 11.5f), new PointF(12f, 5.3f), new PointF(18.2f, 11.5f) });
                        break;
                    case IconKind.MoveDown:
                        g.DrawLine(pen, 12f, 5f, 12f, 18.5f);
                        g.DrawLines(pen, new[] { new PointF(5.8f, 12.5f), new PointF(12f, 18.7f), new PointF(18.2f, 12.5f) });
                        break;
                }
            }
            g.Restore(saved);
        }
    }
}
