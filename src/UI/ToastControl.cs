using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace YuTie.UI
{
    internal enum ToastTone
    {
        Success,
        Info,
        Warning,
        Error
    }

    /// <summary>
    /// Small in-window snackbar, also used for the "撤销" action after deleting a phrase.
    /// </summary>
    internal sealed class ToastControl : Control
    {
        private readonly Timer _timer;
        private string _message = "";
        private string _actionText;
        private RectangleF _actionRect;
        private ToastTone _tone;
        private bool _hoverAction;
        private float _textLeft;

        public event EventHandler ActionClicked;

        public ToastControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Visible = false;
            TabStop = false;
            _timer = new Timer();
            _timer.Interval = 2600;
            _timer.Tick += OnTimerTick;
        }

        public void ShowMessage(string message, string actionText, ToastTone tone, int durationMs)
        {
            _message = message ?? "";
            _actionText = string.IsNullOrEmpty(actionText) ? null : actionText;
            _tone = tone;
            _hoverAction = false;
            Font messageFont = Theme.Bold(13f);
            Font actionFont = Theme.Bold(13f);
            float messageWidth;
            float actionWidth = 0f;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                messageWidth = g.MeasureString(_message, messageFont, 2000, StringFormat.GenericTypographic).Width;
                if (_actionText != null)
                {
                    actionWidth = g.MeasureString(_actionText, actionFont, 1000, StringFormat.GenericTypographic).Width;
                }
            }
            int height = 44;
            float iconSize = 18f;
            float padLeft = 18f;
            float iconGap = 9f;
            float padRight = 20f;
            float actionGap = _actionText == null ? 0f : 22f;
            float actionPad = _actionText == null ? 0f : 16f;
            int width = (int)Math.Ceiling(padLeft + iconSize + iconGap + messageWidth + actionGap + actionWidth + actionPad + padRight);
            width = Math.Max(width, 112);
            _textLeft = padLeft + iconSize + iconGap;
            if (_actionText != null)
            {
                float actionLeft = _textLeft + messageWidth + actionGap;
                _actionRect = new RectangleF(actionLeft - 8f, 7f, actionWidth + actionPad, height - 14f);
            }
            else
            {
                _actionRect = RectangleF.Empty;
            }
            Size = new Size(width, height);
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, width, height), height / 2f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
            _timer.Stop();
            _timer.Interval = Math.Max(800, durationMs);
            _timer.Start();
            Visible = true;
            BringToFront();
            Invalidate();
        }

        public void HideToast()
        {
            _timer.Stop();
            Visible = false;
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            HideToast();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = _actionText != null && _actionRect.Contains(e.Location);
            if (over != _hoverAction)
            {
                _hoverAction = over;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverAction)
            {
                _hoverAction = false;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _actionText != null && _actionRect.Contains(e.Location))
            {
                HideToast();
                EventHandler handler = ActionClicked;
                if (handler != null) handler(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            using (SolidBrush bg = new SolidBrush(Theme.ToastBg))
            {
                g.FillRectangle(bg, ClientRectangle);
            }
            Color iconColor = _tone == ToastTone.Success ? Theme.Mint
                : (_tone == ToastTone.Error ? Color.FromArgb(255, 154, 130) : Theme.Amber);
            IconKind icon = _tone == ToastTone.Success ? IconKind.Check : (_tone == ToastTone.Warning || _tone == ToastTone.Error ? IconKind.Warning : IconKind.Info);
            IconPainter.Draw(g, icon, new RectangleF(18f, (Height - 18f) / 2f, 18f, 18f), iconColor, 1.75f);

            StringFormat format = new StringFormat(StringFormat.GenericTypographic);
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            using (SolidBrush textBrush = new SolidBrush(Theme.ToastText))
            {
                g.DrawString(_message, Theme.Bold(13f), textBrush, new RectangleF(_textLeft, 0, Width - _textLeft, Height), format);
            }
            if (_actionText != null)
            {
                if (_hoverAction)
                {
                    Theme.FillRounded(g, _actionRect, 9f, Theme.Alpha(Theme.Amber, 26));
                }
                using (SolidBrush actionBrush = new SolidBrush(Theme.Amber))
                {
                    StringFormat centered = (StringFormat)format.Clone();
                    centered.Alignment = StringAlignment.Center;
                    g.DrawString(_actionText, Theme.Bold(13f), actionBrush, _actionRect, centered);
                    centered.Dispose();
                }
            }
            format.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
