using System;
using System.Drawing;
using System.Windows.Forms;

namespace YuTie.UI
{
    /// <summary>
    /// Sidebar navigation row with icon, label and count badge.
    /// </summary>
    internal sealed class NavButton : Button
    {
        private bool _hover;
        private bool _active;
        private string _badgeText = "0";

        public IconKind Icon { get; set; }

        public bool Active
        {
            get { return _active; }
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        public string BadgeText
        {
            get { return _badgeText; }
            set { if (_badgeText != value) { _badgeText = value ?? ""; Invalidate(); } }
        }

        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.SideSolid;
            UseVisualStyleBackColor = false;
            Font = Theme.Regular(14f);
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(208, 46);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            Theme.Prepare(g);
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (_active)
            {
                Theme.FillRounded(g, rect, 12f, Theme.SideActive);
            }
            else if (_hover)
            {
                Theme.FillRounded(g, rect, 12f, Color.FromArgb(25, 255, 255, 255));
            }
            if (Focused && ShowFocusCues)
            {
                Theme.DrawRoundedBorder(g, new RectangleF(2f, 2f, Width - 4f, Height - 4f), 10f, Color.FromArgb(150, 255, 225, 170), 1.2f);
            }
            Color iconColor = _active ? Theme.Amber : (_hover ? Theme.SideText : Color.FromArgb(158, 197, 187));
            IconPainter.Draw(g, Icon, new RectangleF(16f, (Height - 19f) / 2f, 19f, 19f), iconColor, 1.65f);
            Color textColor = _active || _hover ? Theme.SideText : Color.FromArgb(196, 220, 212);
            StringFormat format = new StringFormat(StringFormat.GenericTypographic);
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            using (SolidBrush textBrush = new SolidBrush(textColor))
            {
                g.DrawString(Text, _active ? Theme.Bold(14f) : Theme.Regular(14f), textBrush, new RectangleF(46f, 0f, Width - 46f - 58f, Height), format);
            }
            format.Dispose();

            string badge = _badgeText ?? "";
            float badgeWidth;
            using (Graphics measure = Graphics.FromHwnd(IntPtr.Zero))
            using (StringFormat mf = new StringFormat(StringFormat.GenericTypographic))
            {
                badgeWidth = measure.MeasureString(badge, Theme.Bold(11.5f), 1000, mf).Width;
            }
            float pillWidth = Math.Max(27f, (float)Math.Ceiling(badgeWidth) + 17f);
            RectangleF pill = new RectangleF(Width - 14f - pillWidth, (Height - 23f) / 2f, pillWidth, 23f);
            Theme.FillRounded(g, pill, 11.5f, _active ? Theme.Amber : Color.FromArgb(34, 87, 77));
            using (StringFormat center = new StringFormat(StringFormat.GenericTypographic))
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush badgeBrush = new SolidBrush(_active ? Theme.SideBottom : Color.FromArgb(212, 232, 225)))
                {
                    g.DrawString(badge, Theme.Bold(11.5f), badgeBrush, pill, center);
                }
            }
        }
    }
}
