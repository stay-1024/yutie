using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YuTie.UI
{
    internal class UiButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color HoverFillColor { get; set; }
        public Color PressedFillColor { get; set; }
        public Color OutlineColor { get; set; }
        public float OutlineWidth { get; set; }
        public Color TextColor { get; set; }
        public Color? HoverTextColor { get; set; }
        public IconKind Icon { get; set; }
        public int IconSize { get; set; }
        public int IconGap { get; set; }
        public bool AlignLeft { get; set; }
        public int LeftPadding { get; set; }
        public bool ShowFocusRing { get; set; }

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            // Custom-painted buttons fill their own client area. Keeping an opaque background
            // avoids stale text and black corners that transparent WinForms buttons can leave.
            BackColor = Theme.MainBg;
            FillColor = Color.Transparent;
            HoverFillColor = Color.Transparent;
            PressedFillColor = Color.Transparent;
            OutlineColor = Color.Transparent;
            TextColor = Theme.Ink;
            CornerRadius = 12;
            Icon = IconKind.None;
            IconSize = 18;
            IconGap = 8;
            LeftPadding = 16;
            ShowFocusRing = true;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Font = Theme.Regular(14f);
            TabStop = true;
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
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left) _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            Theme.Prepare(g);
            Color background = BackColor.A == 255 ? BackColor : Theme.MainBg;
            using (SolidBrush backgroundBrush = new SolidBrush(background))
            {
                g.FillRectangle(backgroundBrush, ClientRectangle);
            }
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color fill = _pressed && PressedFillColor != Color.Transparent
                ? PressedFillColor
                : (_hover && HoverFillColor != Color.Transparent ? HoverFillColor : FillColor);
            if (_pressed && PressedFillColor == Color.Transparent && fill.A > 0)
            {
                fill = Theme.Blend(fill, Color.Black, 0.10);
            }
            if (!Enabled)
            {
                fill = fill.A == 0 ? fill : Theme.Alpha(Theme.Blend(fill, Theme.Surface, 0.55), 170);
            }
            if (fill.A > 0)
            {
                Theme.FillRounded(g, rect, CornerRadius, fill);
            }
            if (OutlineWidth > 0 && OutlineColor != Color.Transparent)
            {
                Theme.DrawRoundedBorder(g, rect, CornerRadius, OutlineColor, OutlineWidth);
            }
            if (ShowFocusRing && Focused && ShowFocusCues)
            {
                RectangleF focusRect = new RectangleF(2f, 2f, Width - 4f, Height - 4f);
                Theme.DrawRoundedBorder(g, focusRect, Math.Max(4, CornerRadius - 2), Theme.Blend(TextColor == Color.White ? Color.White : Theme.Accent, Theme.Ink, 0.1), 1.4f);
            }

            Color textColor = !Enabled
                ? Theme.Alpha(TextColor, 140)
                : (_hover && HoverTextColor.HasValue ? HoverTextColor.Value : TextColor);
            bool hasText = !string.IsNullOrEmpty(Text);
            float textWidth = 0f;
            StringFormat format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            format.Trimming = StringTrimming.EllipsisCharacter;
            if (hasText)
            {
                SizeF measured = g.MeasureString(Text, Font, new SizeF(4096, 1000), format);
                textWidth = measured.Width;
            }
            float iconWidth = Icon == IconKind.None ? 0f : IconSize;
            float gap = hasText && iconWidth > 0 ? IconGap : 0f;
            float totalWidth = iconWidth + gap + textWidth;
            float startX = AlignLeft ? LeftPadding : (Width - totalWidth) / 2f;
            float iconY = (Height - iconWidth) / 2f;
            if (iconWidth > 0)
            {
                IconPainter.Draw(g, Icon, new RectangleF(startX, iconY, iconWidth, iconWidth), textColor, 1.8f, fill.A > 0 ? fill : (Color?)null);
            }
            if (hasText)
            {
                RectangleF textRect = new RectangleF(startX + iconWidth + gap, 0, textWidth + 8f, Height);
                using (SolidBrush brush = new SolidBrush(textColor))
                {
                    g.DrawString(Text, Font, brush, textRect, format);
                }
            }
            format.Dispose();
        }
    }
}
