using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;

namespace YuTie.UI
{
    /// <summary>
    /// Rounded text field that hosts a borderless native TextBox plus a painted placeholder.
    /// </summary>
    internal sealed class InputPanel : Control
    {
        // A zero/negative constructor argument means unlimited. 0x7FFFFFFE is the largest
        // practical text length accepted by the native multiline edit control.
        private const int UnlimitedTextLength = 0x7FFFFFFE;
        private readonly TextBox _box;
        private readonly Label _placeholder;
        private readonly bool _multiline;
        private bool _focused;
        private bool _hasError;

        public event EventHandler ValueChanged;

        public InputPanel(bool multiline, string placeholderText, int maxLength)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Surface;
            _multiline = multiline;
            _box = new TextBox();
            _box.BorderStyle = BorderStyle.None;
            _box.Font = Theme.Regular(15f);
            _box.ForeColor = Theme.Ink;
            _box.BackColor = Color.White;
            _box.MaxLength = maxLength > 0 ? maxLength : UnlimitedTextLength;
            _box.Multiline = multiline;
            _box.AcceptsReturn = multiline;
            _box.WordWrap = multiline;
            _box.ShortcutsEnabled = true;
            if (multiline)
            {
                _box.ScrollBars = ScrollBars.Vertical;
            }
            _placeholder = new Label();
            _placeholder.AutoSize = false;
            _placeholder.BackColor = Color.White;
            _placeholder.ForeColor = Theme.Muted;
            _placeholder.Font = Theme.Regular(multiline ? 14f : 15f);
            _placeholder.Text = placeholderText ?? "";
            _placeholder.Cursor = Cursors.IBeam;
            _placeholder.TextAlign = ContentAlignment.TopLeft;
            _placeholder.Click += delegate { _box.Focus(); };
            Controls.Add(_box);
            Controls.Add(_placeholder);
            _placeholder.BringToFront();
            _box.TextChanged += OnTextChanged;
            _box.GotFocus += delegate { _focused = true; Invalidate(); };
            _box.LostFocus += delegate { _focused = false; Invalidate(); };
            TabStop = false;
        }

        public string Value
        {
            get { return _box.Text; }
            set { _box.Text = value ?? ""; }
        }

        public bool HasError
        {
            get { return _hasError; }
            set
            {
                if (_hasError == value) return;
                _hasError = value;
                Invalidate();
            }
        }

        public void FocusInput(bool selectAll)
        {
            _box.Focus();
            if (selectAll) _box.SelectAll();
            else _box.Select(_box.TextLength, 0);
        }

        public TextBox InnerTextBox
        {
            get { return _box; }
        }

        private void OnTextChanged(object sender, EventArgs e)
        {
            _placeholder.Visible = _box.TextLength == 0;
            if (_hasError && _box.TextLength > 0) _hasError = false;
            Invalidate();
            EventHandler handler = ValueChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_box == null) return;
            if (_multiline)
            {
                int boxHeight = Math.Max(20, Height - 26);
                _box.SetBounds(17, 12, Math.Max(20, Width - 42), boxHeight);
                _placeholder.SetBounds(20, 13, Math.Max(20, Width - 46), 28);
                _placeholder.Visible = _box.TextLength == 0;
            }
            else
            {
                int boxHeight = _box.PreferredHeight;
                int top = Math.Max(4, (Height - boxHeight) / 2);
                _box.SetBounds(17, top, Math.Max(20, Width - 34), boxHeight);
                _placeholder.SetBounds(19, top + 1, Math.Max(20, Width - 42), boxHeight);
                _placeholder.Visible = _box.TextLength == 0;
            }
            _placeholder.BringToFront();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
            Color border = _hasError ? Theme.ErrorBorder : (_focused ? Theme.Accent : Theme.BorderStrong);
            Theme.FillRounded(g, rect, 12f, Color.White);
            Theme.DrawRoundedBorder(g, rect, 12f, border, _hasError || _focused ? 1.6f : 1.1f);
        }
    }

    /// <summary>
    /// Records a shortcut by intercepting keys while focused. No global hotkey is registered here.
    /// </summary>
    internal sealed class HotkeyBox : Control
    {
        private HotkeySpec _value;
        private string _errorText;
        private bool _focused;

        public event EventHandler ValueChanged;

        public HotkeyBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            TabStop = true;
            Cursor = Cursors.Hand;
            Size = new Size(548, 54);
            AccessibleName = "专属快捷键";
            AccessibleDescription = "点击此框后按下 Ctrl、Alt、Win 等修饰键与另一个按键的组合。";
        }

        public HotkeySpec Value
        {
            get { return _value == null ? null : _value.Clone(); }
            set
            {
                _value = value == null ? null : value.Clone();
                _errorText = null;
                Invalidate();
                RaiseValueChanged();
            }
        }

        public string ErrorText
        {
            get { return _errorText; }
        }

        public void ClearValue()
        {
            Value = null;
        }

        private void RaiseValueChanged()
        {
            EventHandler handler = ValueChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Focus();
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            _focused = true;
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _focused = false;
            Invalidate();
            base.OnLostFocus(e);
        }

        private static HotkeySpec CaptureShortcut(Keys keyData)
        {
            Keys modifiers = Control.ModifierKeys;
            int mods = 0;
            if ((modifiers & Keys.Control) == Keys.Control) mods |= HotkeySpec.ModControl;
            if ((modifiers & Keys.Alt) == Keys.Alt) mods |= HotkeySpec.ModAlt;
            if ((modifiers & Keys.Shift) == Keys.Shift) mods |= HotkeySpec.ModShift;
            if (NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN)) mods |= HotkeySpec.ModWindows;
            int keyCode = (int)(keyData & Keys.KeyCode);
            return new HotkeySpec(mods, keyCode);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!Focused) return base.ProcessCmdKey(ref msg, keyData);
            Keys keyCode = keyData & Keys.KeyCode;
            if (HotkeySpec.IsModifierKey((int)keyCode))
            {
                // Wait for the non-modifier half of the chord. Repaint so the focus ring is fresh.
                Invalidate();
                return true;
            }
            HotkeySpec candidate = CaptureShortcut(keyData);
            if (keyCode == Keys.Escape && (candidate.Modifiers & (HotkeySpec.ModControl | HotkeySpec.ModAlt | HotkeySpec.ModWindows)) == 0)
            {
                _errorText = null;
                Invalidate();
                RaiseValueChanged();
                return true;
            }
            string error = candidate.GetValidationError();
            if (error != null)
            {
                _errorText = error;
                Invalidate();
                RaiseValueChanged();
                return true;
            }
            _value = candidate;
            _errorText = null;
            Invalidate();
            RaiseValueChanged();
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
            Color fill = _focused ? Color.FromArgb(255, 250, 246) : Color.White;
            Color border = _errorText != null ? Theme.ErrorBorder : (_focused ? Theme.Accent : Theme.BorderStrong);
            Theme.FillRounded(g, rect, 13f, fill);
            Theme.DrawRoundedBorder(g, rect, 13f, border, _errorText != null || _focused ? 1.7f : 1.1f);

            if (_value != null)
            {
                DrawKeycaps(g, _value, 16f);
                return;
            }
            string text = _focused ? "请按下组合键…" : "未绑定 · 点击此框后直接按下快捷键";
            if (!_focused)
            {
                Color iconColor = Theme.Muted;
                IconPainter.Draw(g, IconKind.Keyboard, new RectangleF(16f, (Height - 21f) / 2f, 21f, 21f), iconColor, 1.55f);
            }
            Color textColor = _focused ? Theme.AccentText : Theme.Muted;
            StringFormat format = new StringFormat(StringFormat.GenericTypographic);
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            using (SolidBrush brush = new SolidBrush(textColor))
            {
                g.DrawString(text, _focused ? Theme.Bold(14f) : Theme.Regular(14f), brush, new RectangleF(_focused ? 18f : 46f, 0, Width - 30f, Height), format);
            }
            format.Dispose();
        }

        private void DrawKeycaps(Graphics g, HotkeySpec spec, float left)
        {
            IList<string> parts = spec.GetDisplayParts();
            Font font = Theme.Bold(12.5f);
            float x = left;
            float y = (Height - 29f) / 2f - 0.5f;
            Color fill = _focused ? Theme.KeyFill : Theme.Blend(Theme.KeyFill, Theme.SideMuted, 0.10);
            for (int i = 0; i < parts.Count; i++)
            {
                string part = parts[i];
                float textWidth;
                using (Graphics measure = Graphics.FromHwnd(IntPtr.Zero))
                using (StringFormat mf = new StringFormat(StringFormat.GenericTypographic))
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                {
                    mf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                    textWidth = measure.MeasureString(part, font, 1000, mf).Width;
                    float keyWidth = Math.Max(29f, (float)Math.Ceiling(textWidth) + 19f);
                    RectangleF keyRect = new RectangleF(x, y, keyWidth, 29f);
                    Theme.FillRounded(g, keyRect, 7.5f, fill);
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags |= StringFormatFlags.NoWrap;
                    using (SolidBrush textBrush = new SolidBrush(Theme.KeyText))
                    {
                        g.DrawString(part, font, textBrush, keyRect, sf);
                    }
                    x += keyWidth;
                }
                if (i < parts.Count - 1)
                {
                    StringFormat plus = new StringFormat(StringFormat.GenericTypographic);
                    plus.Alignment = StringAlignment.Center;
                    plus.LineAlignment = StringAlignment.Center;
                    using (SolidBrush plusBrush = new SolidBrush(Theme.Muted))
                    {
                        g.DrawString("+", Theme.Bold(12f), plusBrush, new RectangleF(x, 0, 19f, Height), plus);
                    }
                    plus.Dispose();
                    x += 19f;
                }
            }
        }
    }

    /// <summary>
    /// Rounded search input with a clear affordance.
    /// </summary>
    internal sealed class SearchBox : Control
    {
        private readonly TextBox _box;
        private readonly Label _placeholder;
        private bool _focused;
        private Rectangle _clearRect;

        public event EventHandler QueryChanged;

        public SearchBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.MainBg;
            Size = new Size(420, 44);
            _box = new TextBox();
            _box.BorderStyle = BorderStyle.None;
            _box.Font = Theme.Regular(14f);
            _box.ForeColor = Theme.Ink;
            _box.BackColor = Color.White;
            _box.MaxLength = 100;
            _placeholder = new Label();
            _placeholder.AutoSize = false;
            _placeholder.BackColor = Color.White;
            _placeholder.ForeColor = Theme.Muted;
            _placeholder.Font = Theme.Regular(14f);
            _placeholder.Text = "搜索标题或短语内容…";
            _placeholder.Cursor = Cursors.IBeam;
            _placeholder.Click += delegate { _box.Focus(); };
            Controls.Add(_box);
            Controls.Add(_placeholder);
            _placeholder.BringToFront();
            _box.TextChanged += OnTextChanged;
            _box.GotFocus += delegate { _focused = true; Invalidate(); };
            _box.LostFocus += delegate { _focused = false; Invalidate(); };
            TabStop = false;
            // Size was assigned before the child controls existed, so lay them out explicitly.
            LayoutParts();
        }

        public string Query
        {
            get { return _box.Text; }
        }

        public void FocusInput()
        {
            _box.Focus();
            _box.SelectAll();
        }

        public void ClearQuery()
        {
            _box.Text = "";
        }

        private void OnTextChanged(object sender, EventArgs e)
        {
            _placeholder.Visible = _box.TextLength == 0;
            Invalidate();
            EventHandler handler = QueryChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutParts();
        }

        private void LayoutParts()
        {
            if (_box == null) return;
            int boxHeight = _box.PreferredHeight;
            int top = Math.Max(4, (Height - boxHeight) / 2);
            _box.SetBounds(43, top, Math.Max(20, Width - 86), boxHeight);
            _placeholder.SetBounds(45, top + 1, Math.Max(20, Width - 92), boxHeight);
            _placeholder.Visible = _box.TextLength == 0;
            _placeholder.BringToFront();
            _clearRect = new Rectangle(Width - 38, (Height - 28) / 2, 28, 28);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_box.TextLength > 0 && _clearRect.Contains(e.Location))
                {
                    ClearQuery();
                    _box.Focus();
                }
                else
                {
                    _box.Focus();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
            Theme.FillRounded(g, rect, 13f, Color.White);
            Theme.DrawRoundedBorder(g, rect, 13f, _focused ? Theme.Accent : Theme.Border, _focused ? 1.6f : 1.1f);
            IconPainter.Draw(g, IconKind.Search, new RectangleF(15f, (Height - 19f) / 2f, 19f, 19f), _focused ? Theme.Ink : Theme.Secondary, 1.75f);
            if (_box.TextLength > 0)
            {
                bool hot = _clearRect.Contains(PointToClient(Cursor.Position));
                if (hot) Theme.FillRounded(g, new RectangleF(_clearRect.X, _clearRect.Y, _clearRect.Width, _clearRect.Height), 14f, Theme.HoverBg);
                IconPainter.Draw(g, IconKind.Clear, new RectangleF(_clearRect.X + 6f, _clearRect.Y + 6f, 16f, 16f), hot ? Theme.Ink : Theme.Muted, 1.9f);
            }
        }
    }

    /// <summary>
    /// Large selectable radio card used for the two paste modes in Settings.
    /// </summary>
    internal sealed class OptionCard : Control
    {
        private bool _selected;
        private bool _hover;

        public event EventHandler SelectedRequested;

        public string Description { get; set; }

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public OptionCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            Font = Theme.Regular(14f);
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
                EventHandler handler = SelectedRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                EventHandler handler = SelectedRequested;
                if (handler != null) handler(this, EventArgs.Empty);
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
            RectangleF rect = new RectangleF(0.8f, 0.8f, Width - 1.6f, Height - 1.6f);
            Color fill = _selected ? Color.FromArgb(255, 248, 243) : (_hover ? Theme.HoverBg : Color.White);
            Color border = _selected ? Theme.Accent : (_hover ? Theme.BorderStrong : Theme.Border);
            Theme.FillRounded(g, rect, 14f, fill);
            Theme.DrawRoundedBorder(g, rect, 14f, border, _selected ? 1.7f : 1.1f);
            if (Focused && ShowFocusCues)
            {
                Theme.DrawRoundedBorder(g, new RectangleF(3f, 3f, Width - 6f, Height - 6f), 11f, Theme.Alpha(Theme.Accent, 130), 1.2f);
            }
            float cy = 29f;
            float cx = 25f;
            using (Pen ring = new Pen(_selected ? Theme.Accent : Theme.BorderStrong, 1.7f))
            {
                g.DrawEllipse(ring, cx - 9f, cy - 9f, 18f, 18f);
            }
            if (_selected)
            {
                using (SolidBrush dot = new SolidBrush(Theme.Accent))
                {
                    g.FillEllipse(dot, cx - 5f, cy - 5f, 10f, 10f);
                }
            }
            StringFormat format = new StringFormat(StringFormat.GenericTypographic);
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = StringAlignment.Near;
            format.Trimming = StringTrimming.EllipsisCharacter;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            using (SolidBrush titleBrush = new SolidBrush(Theme.Ink))
            using (SolidBrush descBrush = new SolidBrush(Theme.Secondary))
            {
                g.DrawString(Text, Theme.Bold(14.5f), titleBrush, new RectangleF(48f, 10f, Width - 64f, 27f), format);
                g.DrawString(Description ?? "", Theme.Regular(12.5f), descBrush, new RectangleF(48f, 36f, Width - 64f, 25f), format);
            }
            format.Dispose();
        }
    }
}
