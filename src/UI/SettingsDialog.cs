using System;
using System.Drawing;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;

namespace YuTie.UI
{
    internal sealed class SettingsDialog : Form
    {
        private const int DialogWidth = 600;
        private const int DialogHeight = 684;

        private readonly AppSettings _initial;
        private readonly Func<AppSettings, bool, CommitResult> _commit;
        private OptionCard _directOption;
        private OptionCard _copyOption;
        private ToggleSwitch _autoStartToggle;
        private ToggleSwitch _trayToggle;
        private UiButton _saveButton;
        private UiButton _cancelButton;
        private UiButton _closeButton;
        private string _error;

        public bool Saved { get; private set; }

        public SettingsDialog(AppSettings current, bool autoStartEnabled, Func<AppSettings, bool, CommitResult> commit)
        {
            _initial = current == null ? new AppSettings() : current.Clone();
            _commit = commit;
            InitializeUi(autoStartEnabled);
        }

        private void InitializeUi(bool autoStartEnabled)
        {
            Text = "设置 - 语贴";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(DialogWidth, DialogHeight);
            BackColor = Theme.Surface;
            Font = Theme.Regular(14f);

            _directOption = new OptionCard();
            _directOption.Text = "自动填入上次的输入窗口（推荐）";
            _directOption.Description = "点击短语或按专属快捷键，把内容粘贴到光标所在的位置。";
            _directOption.SetBounds(38, 136, 524, 78);
            _directOption.TabIndex = 0;
            _directOption.AccessibleName = "自动填入上次的输入窗口";
            _directOption.SelectedRequested += delegate { SelectMode(true); };

            _copyOption = new OptionCard();
            _copyOption.Text = "仅复制到剪贴板";
            _copyOption.Description = "点击短语或按快捷键时只复制，之后由你手动按 Ctrl+V 粘贴。";
            _copyOption.SetBounds(38, 222, 524, 78);
            _copyOption.TabIndex = 1;
            _copyOption.AccessibleName = "仅复制到剪贴板";
            _copyOption.SelectedRequested += delegate { SelectMode(false); };

            _autoStartToggle = new ToggleSwitch();
            _autoStartToggle.BackColor = Color.FromArgb(249, 246, 238);
            _autoStartToggle.Checked = autoStartEnabled;
            _autoStartToggle.Location = new Point(492, 379);
            _autoStartToggle.TabIndex = 2;
            _autoStartToggle.AccessibleName = "开机自动启动";
            _autoStartToggle.CheckedChanged += delegate { _error = null; Invalidate(); };

            _trayToggle = new ToggleSwitch();
            _trayToggle.BackColor = Color.FromArgb(249, 246, 238);
            _trayToggle.Checked = _initial.MinimizeToTray;
            _trayToggle.Location = new Point(492, 453);
            _trayToggle.TabIndex = 3;
            _trayToggle.AccessibleName = "关闭时最小化到托盘";
            _trayToggle.CheckedChanged += delegate { _error = null; Invalidate(); };

            _saveButton = new UiButton();
            _saveButton.BackColor = Theme.Surface;
            _saveButton.Text = "保存设置";
            _saveButton.Font = Theme.Bold(14f);
            _saveButton.FillColor = Theme.Accent;
            _saveButton.HoverFillColor = Theme.AccentHover;
            _saveButton.PressedFillColor = Theme.AccentPressed;
            _saveButton.TextColor = Color.White;
            _saveButton.Icon = IconKind.Check;
            _saveButton.IconSize = 17;
            _saveButton.IconGap = 7;
            _saveButton.CornerRadius = 13;
            _saveButton.SetBounds(DialogWidth - 38 - 142, 604, 142, 46);
            _saveButton.TabIndex = 5;
            _saveButton.AccessibleName = "保存设置";
            _saveButton.Click += delegate { TrySave(); };

            _cancelButton = new UiButton();
            _cancelButton.BackColor = Theme.Surface;
            _cancelButton.Text = "取消";
            _cancelButton.Font = Theme.Regular(14f);
            _cancelButton.FillColor = Color.FromArgb(243, 239, 230);
            _cancelButton.HoverFillColor = Color.FromArgb(235, 229, 216);
            _cancelButton.PressedFillColor = Color.FromArgb(224, 217, 201);
            _cancelButton.TextColor = Theme.Ink;
            _cancelButton.CornerRadius = 13;
            _cancelButton.SetBounds(_saveButton.Left - 12 - 92, 604, 92, 46);
            _cancelButton.TabIndex = 4;
            _cancelButton.AccessibleName = "取消";
            _cancelButton.Click += delegate { Close(); };

            _closeButton = new UiButton();
            _closeButton.BackColor = Theme.Surface;
            _closeButton.Icon = IconKind.Close;
            _closeButton.IconSize = 17;
            _closeButton.FillColor = Color.Transparent;
            _closeButton.HoverFillColor = Color.FromArgb(242, 237, 227);
            _closeButton.PressedFillColor = Color.FromArgb(233, 226, 213);
            _closeButton.TextColor = Theme.Secondary;
            _closeButton.CornerRadius = 17;
            _closeButton.ShowFocusRing = false;
            _closeButton.TabStop = false;
            _closeButton.SetBounds(DialogWidth - 32 - 34, 24, 34, 34);
            _closeButton.AccessibleName = "关闭";
            _closeButton.Click += delegate { Close(); };

            Controls.Add(_directOption);
            Controls.Add(_copyOption);
            Controls.Add(_autoStartToggle);
            Controls.Add(_trayToggle);
            Controls.Add(_saveButton);
            Controls.Add(_cancelButton);
            Controls.Add(_closeButton);
            SelectMode(_initial.AutoPaste);
            Resize += delegate { Theme.ApplyRoundedRegion(this, 20); };
        }

        private void SelectMode(bool directPaste)
        {
            _directOption.Selected = directPaste;
            _copyOption.Selected = !directPaste;
            _error = null;
            Invalidate();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyRoundedRegion(this, 20);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_directOption.Selected) _directOption.Focus();
            else _copyOption.Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Theme.BeginDrag(this);
            base.OnMouseDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            if (keyData == (Keys.Control | Keys.S))
            {
                TrySave();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void TrySave()
        {
            if (!Visible) return;
            _error = null;
            AppSettings updated = _initial.Clone();
            updated.AutoPaste = _directOption.Selected;
            updated.MinimizeToTray = _trayToggle.Checked;
            CommitResult result = _commit(updated, _autoStartToggle.Checked);
            if (result != null && result.Success)
            {
                Saved = true;
                Close();
                return;
            }
            _error = result == null ? "设置保存失败，请重试。" : result.Message;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(Theme.Surface);
            DrawLabel(g, "设置", Theme.Bold(22f), Theme.Ink, new RectangleF(38f, 25f, 480f, 34f), StringAlignment.Near);
            DrawLabel(g, "调整快捷键触发后的行为与启动方式。", Theme.Regular(13f), Theme.Secondary, new RectangleF(38f, 64f, 500f, 24f), StringAlignment.Near);
            DrawLabel(g, "点击短语 / 按下快捷键时", Theme.Bold(13.5f), Theme.Ink, new RectangleF(38f, 109f, 400f, 22f), StringAlignment.Near);

            DrawLabel(g, "启动与后台", Theme.Bold(13.5f), Theme.Ink, new RectangleF(38f, 326f, 300f, 22f), StringAlignment.Near);
            RectangleF panel = new RectangleF(38f, 356f, 524f, 150f);
            Theme.FillRounded(g, panel, 15f, Color.FromArgb(249, 246, 238));
            Theme.DrawRoundedBorder(g, new RectangleF(panel.X + 0.6f, panel.Y + 0.6f, panel.Width - 1.2f, panel.Height - 1.2f), 15f, Color.FromArgb(237, 231, 219), 1.1f);
            using (Pen divider = new Pen(Color.FromArgb(235, 228, 215), 1f))
            {
                g.DrawLine(divider, 58f, 431f, 542f, 431f);
            }
            DrawLabel(g, "开机自动启动", Theme.Bold(14f), Theme.Ink, new RectangleF(58f, 370f, 380f, 25f), StringAlignment.Near);
            DrawLabel(g, "登录 Windows 后自动在后台运行，随时响应快捷键。", Theme.Regular(12.5f), Theme.Secondary, new RectangleF(58f, 395f, 405f, 22f), StringAlignment.Near);
            DrawLabel(g, "关闭时最小化到托盘", Theme.Bold(14f), Theme.Ink, new RectangleF(58f, 446f, 380f, 25f), StringAlignment.Near);
            DrawLabel(g, "点关闭按钮后继续在后台响应快捷键；退出请用托盘菜单。", Theme.Regular(12.5f), Theme.Secondary, new RectangleF(58f, 471f, 420f, 22f), StringAlignment.Near);
            DrawLabel(g, "开机启动后语贴会静默驻留托盘，不弹出主窗口。", Theme.Regular(12f), Theme.Muted, new RectangleF(38f, 516f, 524f, 22f), StringAlignment.Near);

            using (Pen divider = new Pen(Color.FromArgb(238, 232, 222), 1f))
            {
                g.DrawLine(divider, 38f, 560f, DialogWidth - 38f, 560f);
            }
            if (_error != null)
            {
                DrawLabel(g, _error, Theme.Regular(12f), Theme.Danger, new RectangleF(38f, 568f, 524f, 22f), StringAlignment.Near);
            }
        }

        private static void DrawLabel(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment horizontal)
        {
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = horizontal;
                format.LineAlignment = StringAlignment.Center;
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush brush = new SolidBrush(color))
                {
                    g.DrawString(text, font, brush, rect, format);
                }
            }
        }
    }
}
