using System;
using System.Drawing;
using System.Windows.Forms;

namespace YuTie.UI
{
    internal sealed class ColorDotPicker : Control
    {
        private int _selectedIndex;
        private int _hoverIndex = -1;
        private const int Spacing = 36;
        private const int StartX = 14;

        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = Math.Max(0, Math.Min(Theme.AccentColors.Length - 1, value));
                if (_selectedIndex == clamped) return;
                _selectedIndex = clamped;
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public ColorDotPicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Size = new Size(StartX + Spacing * Theme.AccentColors.Length, 36);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleName = "标记颜色";
            AccessibleDescription = "使用左右方向键选择短语的标记颜色";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hit = HitTest(e.X, e.Y);
            if (hit != _hoverIndex)
            {
                _hoverIndex = hit;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                int hit = HitTest(e.X, e.Y);
                if (hit >= 0) SelectedIndex = hit;
            }
            base.OnMouseDown(e);
        }

        private int HitTest(int x, int y)
        {
            int cy = Height / 2;
            if (Math.Abs(y - cy) > 18) return -1;
            for (int i = 0; i < Theme.AccentColors.Length; i++)
            {
                int cx = StartX + i * Spacing;
                if (Math.Abs(x - cx) <= 17) return i;
            }
            return -1;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left)
            {
                SelectedIndex = (_selectedIndex + Theme.AccentColors.Length - 1) % Theme.AccentColors.Length;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                SelectedIndex = (_selectedIndex + 1) % Theme.AccentColors.Length;
                e.Handled = true;
            }
            base.OnKeyDown(e);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(BackColor);
            int cy = Height / 2;
            for (int i = 0; i < Theme.AccentColors.Length; i++)
            {
                int cx = StartX + i * Spacing;
                bool selected = i == _selectedIndex;
                bool hover = i == _hoverIndex;
                if (selected)
                {
                    using (Pen ring = new Pen(Theme.Alpha(Theme.AccentDarkColors[i], 150), 1.8f))
                    {
                        g.DrawEllipse(ring, cx - 13f, cy - 13f, 26f, 26f);
                    }
                }
                float radius = selected ? 9.5f : (hover ? 10f : 8.5f);
                using (SolidBrush b = new SolidBrush(Theme.AccentColors[i]))
                {
                    g.FillEllipse(b, cx - radius, cy - radius, radius * 2f, radius * 2f);
                }
                if (selected)
                {
                    using (Pen check = new Pen(Color.White, 1.9f))
                    {
                        check.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                        check.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                        g.DrawLines(check, new[]
                        {
                            new PointF(cx - 4f, cy + 0.2f),
                            new PointF(cx - 1.2f, cy + 3f),
                            new PointF(cx + 4.3f, cy - 3f)
                        });
                    }
                }
            }
            if (Focused && ShowFocusCues)
            {
                Theme.DrawRoundedBorder(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 9f, Theme.Alpha(Theme.Accent, 150), 1.2f);
            }
        }
    }
}
