using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YuTie.UI
{
    internal sealed class ToggleSwitch : Control
    {
        private bool _checked;
        private bool _hover;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Size = new Size(46, 26);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = "切换";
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                Checked = !Checked;
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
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
            RectangleF track = new RectangleF(1f, 2f, Width - 2f, Height - 4f);
            Color trackColor = _checked
                ? (_hover ? Theme.AccentHover : Theme.Accent)
                : (_hover ? Color.FromArgb(204, 198, 185) : Color.FromArgb(220, 214, 201));
            Theme.FillRounded(g, track, track.Height / 2f, trackColor);
            float knobSize = Height - 9f;
            float knobX = _checked ? Width - knobSize - 4.5f : 4.5f;
            RectangleF shadow = new RectangleF(knobX, 5.4f, knobSize, knobSize);
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(26, 0, 0, 0)))
            {
                g.FillEllipse(shadowBrush, shadow);
            }
            using (SolidBrush knobBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(knobBrush, knobX, 4.5f, knobSize, knobSize);
            }
            if (Focused && ShowFocusCues)
            {
                Theme.DrawRoundedBorder(g, new RectangleF(0f, 0f, Width - 0.5f, Height - 0.5f), Height / 2f, Theme.Alpha(Theme.Ink, 90), 1.2f);
            }
        }
    }
}
