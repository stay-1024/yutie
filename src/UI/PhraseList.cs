using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;
using YuTie.Core;

namespace YuTie.UI
{
    internal enum PhraseAction
    {
        Paste,
        MoveUp,
        MoveDown,
        Copy,
        Edit,
        Delete
    }

    internal sealed class PhraseActionEventArgs : EventArgs
    {
        public Phrase Phrase { get; private set; }
        public PhraseAction Action { get; private set; }

        public PhraseActionEventArgs(Phrase phrase, PhraseAction action)
        {
            Phrase = phrase;
            Action = action;
        }
    }

    /// <summary>
    /// Owner-drawn, scrollable list of phrase cards. Every card exposes copy, edit and delete hit targets.
    /// </summary>
    internal sealed class PhraseList : Control
    {
        public const int CardHeight = 118;
        public const int Gap = 14;
        public const int EmptyActionTop = 342;
        private const int CardRightInset = 10;
        private const int ActionNone = -1;
        private const int ActionPaste = 0;
        private const int ActionMoveUp = 1;
        private const int ActionMoveDown = 2;
        private const int ActionCopy = 3;
        private const int ActionEdit = 4;
        private const int ActionDelete = 5;
        private const float ActionsWidth = 254f;
        private const float PrimaryActionWidth = 70f;

        private readonly List<Phrase> _items = new List<Phrase>();
        private readonly ToolTip _toolTip = new ToolTip();
        private int _scrollOffset;
        private int _hoverIndex = -1;
        private int _hoverAction = ActionNone;
        private int _pressedIndex = -1;
        private int _pressedAction = ActionNone;
        private int _selectedIndex = -1;

        public event EventHandler<PhraseActionEventArgs> ActionRequested;

        public Func<string, bool> IsHotkeyActive { get; set; }
        public string EmptyTitle { get; set; }
        public string EmptySubtitle { get; set; }

        public PhraseList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.MainBg;
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "短语列表";
            EmptyTitle = "还没有短语";
            EmptySubtitle = "创建你的第一条常用语，并为它绑定一个专属快捷键。";
        }

        public int ItemCount
        {
            get { return _items.Count; }
        }

        public IList<Phrase> Items
        {
            get { return _items.AsReadOnly(); }
        }

        public void SetItems(IList<Phrase> items, string emptyTitle, string emptySubtitle)
        {
            SetItemsInternal(items, emptyTitle, emptySubtitle, false);
        }

        public void SetItemsPreservingView(IList<Phrase> items, string emptyTitle, string emptySubtitle)
        {
            SetItemsInternal(items, emptyTitle, emptySubtitle, true);
        }

        public void ClearSelection()
        {
            if (_selectedIndex == -1) return;
            _selectedIndex = -1;
            Invalidate();
        }

        private void SetItemsInternal(IList<Phrase> items, string emptyTitle, string emptySubtitle, bool preserveView)
        {
            string selectedId = null;
            int previousScroll = _scrollOffset;
            if (preserveView && _selectedIndex >= 0 && _selectedIndex < _items.Count)
            {
                selectedId = _items[_selectedIndex].Id;
            }
            _items.Clear();
            if (items != null)
            {
                foreach (Phrase phrase in items)
                {
                    if (phrase != null) _items.Add(phrase);
                }
            }
            EmptyTitle = emptyTitle ?? "";
            EmptySubtitle = emptySubtitle ?? "";
            _hoverIndex = -1;
            _hoverAction = ActionNone;
            _pressedIndex = -1;
            _pressedAction = ActionNone;
            _selectedIndex = -1;
            _scrollOffset = 0;
            _toolTip.SetToolTip(this, "");
            Cursor = Cursors.Default;
            if (preserveView)
            {
                _scrollOffset = Math.Max(0, Math.Min(MaxScroll, previousScroll));
                if (selectedId != null)
                {
                    for (int i = 0; i < _items.Count; i++)
                    {
                        if (string.Equals(_items[i].Id, selectedId, StringComparison.Ordinal))
                        {
                            _selectedIndex = i;
                            break;
                        }
                    }
                    if (_selectedIndex >= 0) EnsureIndexVisible(_selectedIndex);
                }
            }
            Invalidate();
        }

        private int MaxScroll
        {
            get
            {
                if (_items.Count == 0) return 0;
                int contentHeight = _items.Count * CardHeight + (_items.Count - 1) * Gap;
                return Math.Max(0, contentHeight - Height);
            }
        }

        private RectangleF CardRect(int index)
        {
            return new RectangleF(0f, index * (CardHeight + Gap) - _scrollOffset, Width - CardRightInset, CardHeight);
        }

        private void CardGeometry(int index, out RectangleF card, out RectangleF badge, out RectangleF actionsLeftRect)
        {
            card = CardRect(index);
            float rightEdge = card.Right - 22f;
            float badgeTop = card.Y + 19f;
            Phrase phrase = _items[index];
            float badgeWidth = 0f;
            float badgeHeight = 29f;
            if (phrase.Hotkey != null)
            {
                badgeWidth = MeasureHotkeyWidth(phrase.Hotkey);
            }
            else
            {
                badgeWidth = MeasureUnboundBadgeWidth();
            }
            badge = new RectangleF(rightEdge - badgeWidth, badgeTop, badgeWidth, badgeHeight);
            actionsLeftRect = new RectangleF(rightEdge - ActionsWidth, card.Y + 70f, ActionsWidth, 32f);
        }

        private static void GetActionRects(float left, float top, out RectangleF pasteRect,
            out RectangleF upRect, out RectangleF downRect, out RectangleF copyRect,
            out RectangleF editRect, out RectangleF deleteRect)
        {
            pasteRect = new RectangleF(left, top, PrimaryActionWidth, 32f);
            upRect = new RectangleF(left + 76f, top, 30f, 32f);
            downRect = new RectangleF(left + 110f, top, 30f, 32f);
            copyRect = new RectangleF(left + 146f, top, 32f, 32f);
            editRect = new RectangleF(left + 184f, top, 32f, 32f);
            deleteRect = new RectangleF(left + 222f, top, 32f, 32f);
        }

        private static float KeycapWidth(Graphics g, string part, Font font)
        {
            float width;
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                width = g.MeasureString(part, font, 1000, format).Width;
            }
            return Math.Max(29f, (float)Math.Ceiling(width) + 19f);
        }

        private static float MeasureHotkeyWidth(HotkeySpec spec)
        {
            IList<string> parts = spec.GetDisplayParts();
            if (parts.Count == 0) return 0f;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                float total = 0f;
                for (int i = 0; i < parts.Count; i++)
                {
                    total += KeycapWidth(g, parts[i], Theme.Bold(12.5f));
                    if (i < parts.Count - 1) total += 19f;
                }
                return total;
            }
        }

        private static float MeasureUnboundBadgeWidth()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                float text = g.MeasureString("未绑定快捷键", Theme.Regular(12f), 1000, format).Width;
                return Math.Max(108f, (float)Math.Ceiling(text) + 44f);
            }
        }

        private int HitTest(Point point, out int action)
        {
            action = ActionNone;
            for (int i = 0; i < _items.Count; i++)
            {
                RectangleF card;
                RectangleF badge;
                RectangleF actionsLeftRect;
                CardGeometry(i, out card, out badge, out actionsLeftRect);
                if (!card.Contains(point)) continue;
                // Clicking the pill or anywhere else on the card inserts the phrase into the
                // previously used window. Move, copy, edit and delete remain separate buttons.
                RectangleF pasteRect;
                RectangleF upRect;
                RectangleF downRect;
                RectangleF copyRect;
                RectangleF editRect;
                RectangleF deleteRect;
                GetActionRects(actionsLeftRect.X, actionsLeftRect.Y, out pasteRect, out upRect,
                    out downRect, out copyRect, out editRect, out deleteRect);
                if (pasteRect.Contains(point)) action = ActionPaste;
                else if (upRect.Contains(point)) action = ActionMoveUp;
                else if (downRect.Contains(point)) action = ActionMoveDown;
                else if (copyRect.Contains(point)) action = ActionCopy;
                else if (editRect.Contains(point)) action = ActionEdit;
                else if (deleteRect.Contains(point)) action = ActionDelete;
                else action = ActionPaste;
                return i;
            }
            return -1;
        }

        private string TooltipForAction(int index, int action)
        {
            if (action == ActionPaste) return "点击卡片即可填入上次使用的窗口";
            if (action == ActionMoveUp) return index <= 0 ? "已经是第一条" : "上移一位";
            if (action == ActionMoveDown) return index >= _items.Count - 1 ? "已经是最后一条" : "下移一位";
            if (action == ActionCopy) return "仅复制到剪贴板";
            if (action == ActionEdit) return "编辑短语";
            if (action == ActionDelete) return "删除短语";
            return "";
        }

        private bool IsActionEnabled(int index, int action)
        {
            if (action == ActionNone || index < 0 || index >= _items.Count) return false;
            if (action == ActionMoveUp) return index > 0;
            if (action == ActionMoveDown) return index < _items.Count - 1;
            return true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int action;
            int index = HitTest(e.Location, out action);
            if (index != _hoverIndex || action != _hoverAction)
            {
                _hoverIndex = index;
                _hoverAction = action;
                Cursor = IsActionEnabled(index, action) ? Cursors.Hand : Cursors.Default;
                _toolTip.SetToolTip(this, TooltipForAction(index, action));
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIndex != -1 || _hoverAction != ActionNone)
            {
                _hoverIndex = -1;
                _hoverAction = ActionNone;
                Cursor = Cursors.Default;
                _toolTip.SetToolTip(this, "");
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                int action;
                int index = HitTest(e.Location, out action);
                _selectedIndex = index;
                _pressedIndex = index;
                _pressedAction = action;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int action;
                int index = HitTest(e.Location, out action);
                int pressedIndex = _pressedIndex;
                int pressedAction = _pressedAction;
                _pressedIndex = -1;
                _pressedAction = ActionNone;
                if (pressedIndex >= 0 && pressedIndex == index && pressedAction != ActionNone && pressedAction == action)
                {
                    RaiseAction(pressedIndex, pressedAction);
                }
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int max = MaxScroll;
            if (max > 0)
            {
                int lines = SystemInformation.MouseWheelScrollLines;
                if (lines <= 0) lines = 3;
                lines = Math.Min(lines, 5);
                int delta = -(e.Delta / 120) * lines * 40;
                int next = Math.Max(0, Math.Min(max, _scrollOffset + delta));
                if (next != _scrollOffset)
                {
                    _scrollOffset = next;
                    int action;
                    _hoverIndex = HitTest(PointToClient(Cursor.Position), out action);
                    _hoverAction = action;
                    Invalidate();
                }
            }
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.Home || key == Keys.End || key == Keys.Enter || key == Keys.Delete) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_items.Count == 0)
            {
                base.OnKeyDown(e);
                return;
            }
            if (e.Alt && _selectedIndex >= 0 && _selectedIndex < _items.Count)
            {
                if (e.KeyCode == Keys.Up)
                {
                    RaiseAction(_selectedIndex, ActionMoveUp);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.KeyCode == Keys.Down)
                {
                    RaiseAction(_selectedIndex, ActionMoveDown);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
            }
            if (e.KeyCode == Keys.Down)
            {
                SelectRelative(1);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Up)
            {
                SelectRelative(-1);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Home)
            {
                SelectIndex(0);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.End)
            {
                SelectIndex(_items.Count - 1);
                e.Handled = true;
                return;
            }
            if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    RaiseAction(_selectedIndex, ActionPaste);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.Control && e.KeyCode == Keys.C)
                {
                    RaiseAction(_selectedIndex, ActionCopy);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.Control && e.KeyCode == Keys.E)
                {
                    RaiseAction(_selectedIndex, ActionEdit);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
                if (e.KeyCode == Keys.Delete)
                {
                    RaiseAction(_selectedIndex, ActionDelete);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        private void SelectRelative(int delta)
        {
            if (_selectedIndex < 0) SelectIndex(delta > 0 ? 0 : _items.Count - 1);
            else SelectIndex(_selectedIndex + delta);
        }

        private void SelectIndex(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            _selectedIndex = index;
            EnsureIndexVisible(index);
            Invalidate();
        }

        private void EnsureIndexVisible(int index)
        {
            if (index < 0 || index >= _items.Count) return;
            int top = index * (CardHeight + Gap);
            int bottom = top + CardHeight;
            if (top < _scrollOffset) _scrollOffset = top;
            else if (bottom > _scrollOffset + Height) _scrollOffset = bottom - Height;
            _scrollOffset = Math.Max(0, Math.Min(MaxScroll, _scrollOffset));
        }

        private void RaiseAction(int index, int action)
        {
            if (index < 0 || index >= _items.Count || !IsActionEnabled(index, action)) return;
            Phrase phrase = _items[index];
            PhraseAction mapped;
            if (action == ActionPaste) mapped = PhraseAction.Paste;
            else if (action == ActionMoveUp) mapped = PhraseAction.MoveUp;
            else if (action == ActionMoveDown) mapped = PhraseAction.MoveDown;
            else if (action == ActionCopy) mapped = PhraseAction.Copy;
            else if (action == ActionEdit) mapped = PhraseAction.Edit;
            else mapped = PhraseAction.Delete;
            EventHandler<PhraseActionEventArgs> handler = ActionRequested;
            if (handler != null) handler(this, new PhraseActionEventArgs(phrase, mapped));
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
            g.Clear(Theme.MainBg);
            if (_items.Count == 0)
            {
                DrawEmptyState(g);
                return;
            }
            for (int i = 0; i < _items.Count; i++)
            {
                RectangleF card = CardRect(i);
                if (card.Bottom < -4f || card.Top > Height + 4f) continue;
                DrawCard(g, i, card);
            }
            DrawScrollBar(g);
        }

        private void DrawScrollBar(Graphics g)
        {
            int max = MaxScroll;
            if (max <= 0) return;
            float trackX = Width - 6f;
            RectangleF track = new RectangleF(trackX, 2f, 4f, Height - 4f);
            Theme.FillRounded(g, track, 2f, Color.FromArgb(235, 229, 216));
            int contentHeight = _items.Count * CardHeight + (_items.Count - 1) * Gap;
            float thumbHeight = Math.Max(34f, track.Height * Height / (float)contentHeight);
            float travel = track.Height - thumbHeight;
            float thumbY = track.Y + (max <= 0 ? 0f : travel * _scrollOffset / max);
            Theme.FillRounded(g, new RectangleF(trackX, thumbY, 4f, thumbHeight), 2f, Color.FromArgb(179, 171, 153));
        }

        private void DrawCard(Graphics g, int index, RectangleF card)
        {
            Phrase phrase = _items[index];
            string headline;
            string previewSource;
            PhraseRules.GetDisplayTexts(phrase, out headline, out previewSource);
            bool hovered = index == _hoverIndex;
            bool focused = Focused && index == _selectedIndex;
            RectangleF shadow = new RectangleF(card.X + 1f, card.Y + 3.5f, card.Width - 2f, card.Height);
            Theme.FillRounded(g, shadow, 16f, Color.FromArgb(hovered ? 26 : 15, 70, 65, 48));
            Color fill = hovered ? Color.White : Color.FromArgb(255, 254, 251);
            Theme.FillRounded(g, card, 16f, fill);
            Color border = focused ? Theme.Accent : (hovered ? Color.FromArgb(232, 188, 172) : Theme.Border);
            Theme.DrawRoundedBorder(g, new RectangleF(card.X + 0.7f, card.Y + 0.7f, card.Width - 1.4f, card.Height - 1.4f), 16f, border, focused ? 1.7f : 1.15f);

            int accent = Math.Max(0, Math.Min(Theme.AccentColors.Length - 1, phrase.Accent));
            RectangleF tile = new RectangleF(card.X + 20f, card.Y + 32f, 54f, 54f);
            Theme.FillRounded(g, tile, 16f, Theme.AccentSoftColors[accent]);
            string initial = FirstLetter(headline);
            using (StringFormat center = new StringFormat(StringFormat.GenericTypographic))
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush initialBrush = new SolidBrush(Theme.AccentDarkColors[accent]))
                {
                    g.DrawString(initial, Theme.Bold(23f), initialBrush, tile, center);
                }
            }

            float rightEdge = card.Right - 22f;
            IList<string> parts = phrase.Hotkey == null ? null : phrase.Hotkey.GetDisplayParts();
            float badgeWidth = phrase.Hotkey == null ? MeasureUnboundBadgeWidth() : MeasureHotkeyWidth(phrase.Hotkey);
            float badgeLeft = rightEdge - badgeWidth;
            float actionsLeft = rightEdge - ActionsWidth;
            float zoneLeft = Math.Min(badgeLeft, actionsLeft);

            float titleLeft = card.X + 92f;
            float titleRight = badgeLeft - 18f;
            float titleWidth = Math.Max(40f, titleRight - titleLeft);
            StringFormat titleFormat = new StringFormat(StringFormat.GenericTypographic);
            titleFormat.Alignment = StringAlignment.Near;
            titleFormat.LineAlignment = StringAlignment.Center;
            titleFormat.Trimming = StringTrimming.EllipsisCharacter;
            titleFormat.FormatFlags |= StringFormatFlags.NoWrap;
            using (SolidBrush titleBrush = new SolidBrush(Theme.Ink))
            {
                g.DrawString(headline, Theme.Bold(17f), titleBrush, new RectangleF(titleLeft, card.Y + 18f, titleWidth, 32f), titleFormat);
            }
            titleFormat.Dispose();

            float previewWidth = Math.Max(80f, zoneLeft - 16f - titleLeft);
            RectangleF previewRect = new RectangleF(titleLeft, card.Y + 51f, previewWidth, 46f);
            StringFormat previewFormat = new StringFormat(StringFormat.GenericDefault);
            previewFormat.Alignment = StringAlignment.Near;
            previewFormat.LineAlignment = StringAlignment.Near;
            previewFormat.Trimming = StringTrimming.EllipsisCharacter;
            previewFormat.FormatFlags = StringFormatFlags.LineLimit;
            using (SolidBrush previewBrush = new SolidBrush(Theme.Secondary))
            {
                g.DrawString(PreviewText(previewSource), Theme.Regular(14f), previewBrush, previewRect, previewFormat);
            }
            previewFormat.Dispose();

            if (phrase.Hotkey != null)
            {
                bool active = IsHotkeyActive == null || IsHotkeyActive(phrase.Id);
                DrawKeycaps(g, phrase.Hotkey, badgeLeft, card.Y + 19f, active);
            }
            else
            {
                DrawUnboundBadge(g, badgeLeft, card.Y + 19f);
            }
            DrawActions(g, index, actionsLeft, card.Y + 70f);
        }

        private static string FirstLetter(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "语";
            string trimmed = title.Trim();
            try
            {
                string element = StringInfo.GetNextTextElement(trimmed);
                if (element.Length > 2) element = element.Substring(0, 1);
                return element.ToUpperInvariant();
            }
            catch
            {
                return trimmed.Substring(0, 1).ToUpperInvariant();
            }
        }

        private static string PreviewText(string content)
        {
            if (string.IsNullOrEmpty(content)) return "";
            int length = Math.Min(content.Length, 360);
            string s = content.Substring(0, length).Replace("\r\n", " ↵ ").Replace("\r", " ↵ ").Replace('\n', ' ').Replace('\t', ' ');
            while (s.IndexOf("  ", StringComparison.Ordinal) >= 0) s = s.Replace("  ", " ");
            return s.Trim();
        }

        private static void DrawKeycaps(Graphics g, HotkeySpec hotkey, float left, float top, bool active)
        {
            IList<string> parts = hotkey.GetDisplayParts();
            Font font = Theme.Bold(12.5f);
            Color fill = active ? Theme.KeyFill : Theme.KeyConflictFill;
            float x = left;
            float textHeight = 29f;
            for (int i = 0; i < parts.Count; i++)
            {
                float keyWidth = KeycapWidth(g, parts[i], font);
                RectangleF keyRect = new RectangleF(x, top, keyWidth, textHeight);
                Theme.FillRounded(g, keyRect, 7.5f, fill);
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags |= StringFormatFlags.NoWrap;
                    using (SolidBrush brush = new SolidBrush(Theme.KeyText))
                    {
                        g.DrawString(parts[i], font, brush, keyRect, sf);
                    }
                }
                x += keyWidth;
                if (i < parts.Count - 1)
                {
                    using (StringFormat plus = new StringFormat(StringFormat.GenericTypographic))
                    {
                        plus.Alignment = StringAlignment.Center;
                        plus.LineAlignment = StringAlignment.Center;
                        using (SolidBrush plusBrush = new SolidBrush(active ? Theme.KeySeparator : Color.FromArgb(226, 178, 164)))
                        {
                            g.DrawString("+", Theme.Bold(12f), plusBrush, new RectangleF(x, top, 19f, textHeight), plus);
                        }
                    }
                    x += 19f;
                }
            }
        }

        private static void DrawUnboundBadge(Graphics g, float left, float top)
        {
            float width = MeasureUnboundBadgeWidth();
            RectangleF pill = new RectangleF(left, top, width, 29f);
            Theme.FillRounded(g, pill, 9f, Color.FromArgb(247, 244, 236));
            Theme.DrawRoundedBorder(g, new RectangleF(pill.X + 0.5f, pill.Y + 0.5f, pill.Width - 1f, pill.Height - 1f), 9f, Color.FromArgb(232, 225, 212), 1f);
            IconPainter.Draw(g, IconKind.CirclePlus, new RectangleF(left + 11f, top + 7.5f, 14f, 14f), Theme.Muted, 1.45f);
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.LineAlignment = StringAlignment.Center;
                format.Alignment = StringAlignment.Near;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(119, 130, 123)))
                {
                    g.DrawString("未绑定快捷键", Theme.Regular(12f), brush, new RectangleF(left + 31f, top, width - 34f, 29f), format);
                }
            }
        }

        private void DrawActions(Graphics g, int index, float left, float top)
        {
            bool hovered = index == _hoverIndex;
            bool isPasteHover = hovered && _hoverAction == ActionPaste;
            bool canMoveUp = IsActionEnabled(index, ActionMoveUp);
            bool canMoveDown = IsActionEnabled(index, ActionMoveDown);
            bool isUpHover = hovered && _hoverAction == ActionMoveUp && canMoveUp;
            bool isDownHover = hovered && _hoverAction == ActionMoveDown && canMoveDown;
            bool isCopyHover = hovered && _hoverAction == ActionCopy;
            bool isEditHover = hovered && _hoverAction == ActionEdit;
            bool isDeleteHover = hovered && _hoverAction == ActionDelete;
            bool pressedHere = index == _pressedIndex;

            RectangleF pasteRect;
            RectangleF upRect;
            RectangleF downRect;
            RectangleF copyRect;
            RectangleF editRect;
            RectangleF deleteRect;
            GetActionRects(left, top, out pasteRect, out upRect, out downRect, out copyRect, out editRect, out deleteRect);

            Color pasteFill = isPasteHover ? Theme.AccentSoftHover : Theme.AccentSoft;
            if (pressedHere && _pressedAction == ActionPaste) pasteFill = Color.FromArgb(249, 205, 186);
            Theme.FillRounded(g, pasteRect, 9f, pasteFill);
            Color pasteText = isPasteHover ? Color.FromArgb(166, 61, 35) : Theme.AccentText;
            IconPainter.Draw(g, IconKind.Send, new RectangleF(pasteRect.X + 9f, top + 8.5f, 15f, 15f), pasteText, 1.55f, pasteFill);
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.LineAlignment = StringAlignment.Center;
                format.Alignment = StringAlignment.Near;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                using (SolidBrush brush = new SolidBrush(pasteText))
                {
                    g.DrawString("填入", Theme.Bold(12.5f), brush, new RectangleF(pasteRect.X + 29f, top, 38f, 32f), format);
                }
            }

            if (isUpHover) Theme.FillRounded(g, upRect, 8f, Theme.HoverBg);
            if (pressedHere && _pressedAction == ActionMoveUp && canMoveUp) Theme.FillRounded(g, upRect, 8f, Color.FromArgb(236, 230, 217));
            Color upColor = canMoveUp ? (isUpHover ? Theme.Ink : Theme.Secondary) : Color.FromArgb(205, 199, 188);
            IconPainter.Draw(g, IconKind.MoveUp, new RectangleF(upRect.X + 7f, upRect.Y + 8f, 16f, 16f), upColor, 1.7f);

            if (isDownHover) Theme.FillRounded(g, downRect, 8f, Theme.HoverBg);
            if (pressedHere && _pressedAction == ActionMoveDown && canMoveDown) Theme.FillRounded(g, downRect, 8f, Color.FromArgb(236, 230, 217));
            Color downColor = canMoveDown ? (isDownHover ? Theme.Ink : Theme.Secondary) : Color.FromArgb(205, 199, 188);
            IconPainter.Draw(g, IconKind.MoveDown, new RectangleF(downRect.X + 7f, downRect.Y + 8f, 16f, 16f), downColor, 1.7f);

            if (isCopyHover) Theme.FillRounded(g, copyRect, 9f, Theme.HoverBg);
            if (pressedHere && _pressedAction == ActionCopy) Theme.FillRounded(g, copyRect, 9f, Color.FromArgb(236, 230, 217));
            IconPainter.Draw(g, IconKind.Copy, new RectangleF(copyRect.X + 7f, copyRect.Y + 7f, 18f, 18f), isCopyHover ? Theme.Ink : Theme.Secondary, 1.55f);

            if (isEditHover) Theme.FillRounded(g, editRect, 9f, Color.FromArgb(239, 243, 237));
            if (pressedHere && _pressedAction == ActionEdit) Theme.FillRounded(g, editRect, 9f, Color.FromArgb(225, 234, 226));
            IconPainter.Draw(g, IconKind.Edit, new RectangleF(editRect.X + 7f, editRect.Y + 7f, 18f, 18f), isEditHover ? Theme.Ink : Theme.Secondary, 1.65f);

            if (isDeleteHover) Theme.FillRounded(g, deleteRect, 9f, Theme.DangerSoft);
            if (pressedHere && _pressedAction == ActionDelete) Theme.FillRounded(g, deleteRect, 9f, Color.FromArgb(249, 216, 211));
            IconPainter.Draw(g, IconKind.Trash, new RectangleF(deleteRect.X + 7f, deleteRect.Y + 7f, 18f, 18f), isDeleteHover ? Theme.Danger : Theme.Secondary, 1.6f);
        }

        private void DrawEmptyState(Graphics g)
        {
            float cx = Width / 2f;
            float cy = 132f;
            using (SolidBrush outer = new SolidBrush(Color.FromArgb(252, 232, 216)))
            {
                g.FillEllipse(outer, cx - 60f, cy - 60f, 120f, 120f);
            }
            using (SolidBrush inner = new SolidBrush(Color.FromArgb(255, 243, 232)))
            {
                g.FillEllipse(inner, cx - 47f, cy - 47f, 94f, 94f);
            }
            RectangleF paperShadow = new RectangleF(cx - 24f, cy - 27f, 48f, 60f);
            Theme.FillRounded(g, paperShadow, 10f, Color.FromArgb(37, 120, 73, 43));
            RectangleF paper = new RectangleF(cx - 25f, cy - 34f, 48f, 60f);
            Theme.FillRounded(g, paper, 10f, Color.White);
            Theme.FillRounded(g, new RectangleF(cx - 15f, cy - 24f, 22f, 4f), 2f, Theme.Accent);
            Theme.FillRounded(g, new RectangleF(cx - 15f, cy - 14f, 28f, 3f), 1.5f, Color.FromArgb(211, 214, 207));
            Theme.FillRounded(g, new RectangleF(cx - 15f, cy - 6f, 18f, 3f), 1.5f, Color.FromArgb(211, 214, 207));
            using (SolidBrush dot = new SolidBrush(Theme.Amber))
            {
                g.FillEllipse(dot, cx + 17f, cy + 11f, 24f, 24f);
            }
            IconPainter.Draw(g, IconKind.Bolt, new RectangleF(cx + 20f, cy + 13.5f, 18f, 20f), Theme.KeyFill, 1f);
            using (SolidBrush smallDot = new SolidBrush(Color.FromArgb(255, 201, 141)))
            {
                g.FillEllipse(smallDot, cx - 76f, cy - 36f, 7f, 7f);
                g.FillEllipse(smallDot, cx + 67f, cy + 24f, 5f, 5f);
            }

            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;
            using (SolidBrush titleBrush = new SolidBrush(Theme.Ink))
            using (SolidBrush subBrush = new SolidBrush(Theme.Secondary))
            {
                g.DrawString(EmptyTitle, Theme.Bold(21f), titleBrush, new RectangleF(20f, 218f, Width - 40f, 38f), center);
                g.DrawString(EmptySubtitle, Theme.Regular(14f), subBrush, new RectangleF(20f, 264f, Width - 40f, 28f), center);
            }
            center.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
