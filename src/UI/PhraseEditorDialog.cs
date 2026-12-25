using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;

namespace YuTie.UI
{
    /// <summary>
    /// Modal editor for a single phrase. Global hotkeys are suspended by the owner for its lifetime.
    /// </summary>
    internal sealed class PhraseEditorDialog : Form
    {
        private const int DialogWidth = 620;
        private const int DialogHeight = 732;

        private readonly bool _isNew;
        private readonly Phrase _original;
        private readonly IList<Phrase> _existing;
        private readonly Func<Phrase, CommitResult> _commit;

        private InputPanel _titleInput;
        private InputPanel _contentInput;
        private HotkeyBox _hotkeyBox;
        private ColorDotPicker _palette;
        private UiButton _saveButton;
        private UiButton _cancelButton;
        private UiButton _closeButton;
        private UiButton _clearHotkeyButton;

        private string _titleError;
        private string _contentError;
        private string _hotkeyError;
        private string _formError;

        public bool Saved { get; private set; }

        public PhraseEditorDialog(Phrase existing, IList<Phrase> existingPhrases, int newAccent, Func<Phrase, CommitResult> commit)
        {
            _original = existing == null ? null : existing.Clone();
            _isNew = _original == null;
            _existing = existingPhrases;
            _commit = commit;
            InitializeUi(newAccent);
        }

        private void InitializeUi(int newAccent)
        {
            Text = _isNew ? "新建短语 - 语贴" : "编辑短语 - 语贴";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = false;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(DialogWidth, DialogHeight);
            BackColor = Theme.Surface;
            Font = Theme.Regular(14f);

            _titleInput = new InputPanel(false, "可留空，例如：会议邀约", 0);
            _titleInput.SetBounds(36, 136, 548, 50);
            _titleInput.TabIndex = 0;
            _titleInput.AccessibleName = "名称（可选）";

            _contentInput = new InputPanel(true, "输入要复用的短语内容，支持换行，不限长度…", 0);
            _contentInput.SetBounds(36, 244, 548, 138);
            _contentInput.TabIndex = 1;
            _contentInput.AccessibleName = "短语内容";

            _hotkeyBox = new HotkeyBox();
            _hotkeyBox.SetBounds(36, 444, 548, 54);
            _hotkeyBox.TabIndex = 2;

            _clearHotkeyButton = new UiButton();
            _clearHotkeyButton.BackColor = Theme.Surface;
            _clearHotkeyButton.Text = "清除";
            _clearHotkeyButton.Font = Theme.Regular(12f);
            _clearHotkeyButton.TextColor = Theme.Secondary;
            _clearHotkeyButton.HoverFillColor = Color.FromArgb(241, 235, 224);
            _clearHotkeyButton.PressedFillColor = Color.FromArgb(231, 223, 208);
            _clearHotkeyButton.FillColor = Color.Transparent;
            _clearHotkeyButton.CornerRadius = 8;
            _clearHotkeyButton.ShowFocusRing = true;
            _clearHotkeyButton.SetBounds(36 + 548 - 66, 444 + 13, 56, 28);
            _clearHotkeyButton.TabIndex = 3;
            _clearHotkeyButton.AccessibleName = "清除快捷键";
            _clearHotkeyButton.Click += OnClearHotkey;

            _palette = new ColorDotPicker();
            _palette.Location = new Point(36 - 14, 560);
            _palette.TabIndex = 4;
            _palette.AccessibleName = "标记颜色";

            _saveButton = new UiButton();
            _saveButton.BackColor = Theme.Surface;
            _saveButton.Text = "保存短语";
            _saveButton.Font = Theme.Bold(14f);
            _saveButton.FillColor = Theme.Accent;
            _saveButton.HoverFillColor = Theme.AccentHover;
            _saveButton.PressedFillColor = Theme.AccentPressed;
            _saveButton.TextColor = Color.White;
            _saveButton.Icon = IconKind.Check;
            _saveButton.IconSize = 17;
            _saveButton.IconGap = 7;
            _saveButton.CornerRadius = 13;
            _saveButton.SetBounds(DialogWidth - 36 - 142, 656, 142, 46);
            _saveButton.TabIndex = 5;
            _saveButton.AccessibleName = "保存短语";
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
            _cancelButton.SetBounds(_saveButton.Left - 12 - 92, 656, 92, 46);
            _cancelButton.TabIndex = 6;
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

            Controls.Add(_titleInput);
            Controls.Add(_contentInput);
            Controls.Add(_hotkeyBox);
            Controls.Add(_clearHotkeyButton);
            Controls.Add(_palette);
            Controls.Add(_saveButton);
            Controls.Add(_cancelButton);
            Controls.Add(_closeButton);

            if (_isNew)
            {
                _titleInput.Value = "";
                _contentInput.Value = "";
                _hotkeyBox.Value = null;
                _palette.SelectedIndex = newAccent;
            }
            else
            {
                _titleInput.Value = _original.Title;
                _contentInput.Value = _original.Content;
                _hotkeyBox.Value = _original.Hotkey;
                _palette.SelectedIndex = _original.Accent;
            }
            _clearHotkeyButton.Visible = _hotkeyBox.Value != null;

            _titleInput.ValueChanged += OnTitleChanged;
            _contentInput.ValueChanged += OnContentChanged;
            _hotkeyBox.ValueChanged += OnHotkeyChanged;
            _palette.SelectedIndexChanged += delegate { _formError = null; Invalidate(); };
            Shown += delegate { _titleInput.FocusInput(false); };
            Resize += delegate { Theme.ApplyRoundedRegion(this, 20); };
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

        private void OnTitleChanged(object sender, EventArgs e)
        {
            _titleError = null;
            _titleInput.HasError = false;
            _formError = null;
            Invalidate();
        }

        private void OnContentChanged(object sender, EventArgs e)
        {
            _contentError = null;
            _contentInput.HasError = false;
            _formError = null;
            Invalidate();
        }

        private void OnHotkeyChanged(object sender, EventArgs e)
        {
            _hotkeyError = _hotkeyBox.ErrorText;
            _formError = null;
            _clearHotkeyButton.Visible = _hotkeyBox.Value != null;
            Invalidate();
        }

        private void OnClearHotkey(object sender, EventArgs e)
        {
            _hotkeyBox.ClearValue();
            _hotkeyBox.Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Theme.BeginDrag(this);
            }
            base.OnMouseDown(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Close();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Enter) || keyData == (Keys.Control | Keys.S))
            {
                TrySave();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void TrySave()
        {
            if (!Visible) return;
            _formError = null;
            string title = _titleInput.Value.Trim();
            string content = _contentInput.Value;
            _titleError = PhraseRules.ValidateTitle(title);
            _contentError = PhraseRules.ValidateContent(content);
            _titleInput.HasError = _titleError != null;
            _contentInput.HasError = _contentError != null;
            _hotkeyError = _hotkeyBox.ErrorText;
            if (_titleError != null)
            {
                Invalidate();
                _titleInput.FocusInput(true);
                return;
            }
            if (_contentError != null)
            {
                Invalidate();
                _contentInput.FocusInput(true);
                return;
            }
            HotkeySpec spec = _hotkeyBox.Value;
            if (spec != null)
            {
                string duplicate = PhraseRules.FindDuplicateHotkey(_existing, spec, _isNew ? null : _original.Id);
                if (duplicate != null)
                {
                    _hotkeyError = "该快捷键已绑定给「" + Theme.Ellipsize(duplicate, 14) + "」，请更换快捷键或先修改那条短语。";
                    _hotkeyBox.Focus();
                    Invalidate();
                    return;
                }
            }
            if (_hotkeyError != null)
            {
                _hotkeyBox.Focus();
                Invalidate();
                return;
            }

            Phrase draft = _isNew ? new Phrase() : _original.Clone();
            if (_isNew) draft.Id = Guid.NewGuid().ToString("N");
            draft.Title = title;
            draft.Content = content;
            draft.Hotkey = spec == null ? null : spec.Clone();
            draft.Accent = _palette.SelectedIndex;

            CommitResult result = _commit(draft);
            if (result != null && result.Success)
            {
                Saved = true;
                Close();
                return;
            }
            if (result != null && result.Kind == CommitErrorKind.Hotkey)
            {
                _hotkeyError = result.Message;
                _hotkeyBox.Focus();
            }
            else
            {
                _formError = result == null ? "保存失败，请重试。" : result.Message;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(Theme.Surface);

            DrawLabel(g, _isNew ? "新建短语" : "编辑短语", Theme.Bold(22f), Theme.Ink, new RectangleF(36f, 25f, 500f, 34f), StringAlignment.Near);
            DrawLabel(g, _isNew ? "创建一条常用语，并为它设置专属快捷键。" : "修改短语内容、快捷键或标记颜色。", Theme.Regular(13f), Theme.Secondary, new RectangleF(36f, 64f, 520f, 24f), StringAlignment.Near);

            DrawLabel(g, "名称（可选）", Theme.Bold(13.5f), Theme.Ink, new RectangleF(36f, 110f, 300f, 22f), StringAlignment.Near);
            if (_titleError != null)
            {
                DrawLabel(g, _titleError, Theme.Regular(12f), Theme.Danger, new RectangleF(36f, 190f, 548f, 20f), StringAlignment.Near);
            }

            DrawLabel(g, "短语内容", Theme.Bold(13.5f), Theme.Ink, new RectangleF(36f, 218f, 200f, 22f), StringAlignment.Near);
            string countText = "已输入 " + _contentInput.Value.Length.ToString("N0") + " 字符 · 不限长度";
            DrawLabel(g, countText, Theme.Regular(12f), Theme.Muted, new RectangleF(314f, 218f, 270f, 22f), StringAlignment.Far);
            if (_contentError != null)
            {
                DrawLabel(g, _contentError, Theme.Regular(12f), Theme.Danger, new RectangleF(36f, 386f, 548f, 20f), StringAlignment.Near);
            }

            DrawLabel(g, "专属快捷键", Theme.Bold(13.5f), Theme.Ink, new RectangleF(36f, 419f, 200f, 22f), StringAlignment.Near);
            DrawLabel(g, "可选 · 设置后，按下快捷键即可直接填入", Theme.Regular(12f), Theme.Muted, new RectangleF(200f, 419f, 384f, 22f), StringAlignment.Far);
            if (_hotkeyError != null)
            {
                DrawLabel(g, _hotkeyError, Theme.Regular(12f), Theme.Danger, new RectangleF(36f, 504f, 548f, 21f), StringAlignment.Near);
            }
            else if (_hotkeyBox.Value != null
                && (_hotkeyBox.Value.Modifiers & (HotkeySpec.ModControl | HotkeySpec.ModAlt | HotkeySpec.ModWindows)) == 0)
            {
                DrawLabel(g, "已绑定单键或 Shift 组合：语贴运行期间，该按键会优先触发这条短语", Theme.Regular(12f), Theme.AccentText, new RectangleF(36f, 504f, 548f, 21f), StringAlignment.Near);
            }
            else
            {
                DrawLabel(g, "直接按任意非修饰键即可绑定，也可搭配 Ctrl / Alt / Shift / Win", Theme.Regular(12f), Theme.Secondary, new RectangleF(36f, 504f, 548f, 21f), StringAlignment.Near);
            }

            DrawLabel(g, "标记颜色", Theme.Bold(13.5f), Theme.Ink, new RectangleF(36f, 540f, 200f, 22f), StringAlignment.Near);
            DrawLabel(g, "用于区分列表中的短语 · " + Theme.AccentNames[_palette.SelectedIndex], Theme.Regular(12f), Theme.Muted, new RectangleF(300f, 540f, 284f, 22f), StringAlignment.Far);

            using (Pen divider = new Pen(Color.FromArgb(238, 232, 222), 1f))
            {
                g.DrawLine(divider, 36f, 614f, DialogWidth - 36f, 614f);
            }
            DrawLabel(g, "Ctrl + Enter 快速保存", Theme.Regular(12f), Theme.Muted, new RectangleF(36f, 656f, 260f, 46f), StringAlignment.Near);
            if (_formError != null)
            {
                DrawLabel(g, _formError, Theme.Regular(12f), Theme.Danger, new RectangleF(36f, 618f, 548f, 22f), StringAlignment.Near);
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
