using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;
using YuTie.Services;

namespace YuTie.UI
{
    /// <summary>
    /// Main application window: custom-painted dashboard, tray integration and hotkey paste orchestration.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private enum FilterMode
        {
            All,
            Bound,
            Unbound
        }

        public const int WindowWidth = 1120;
        public const int WindowHeight = 740;
        public const int SidebarWidth = 240;
        public const int ContentLeft = 284;
        public const int ContentWidth = 792;

        private readonly DataStore _store;
        private readonly string _configDirectory;
        private readonly HotkeyManager _hotkeys;
        private readonly ForegroundTracker _foregroundTracker;
        private readonly ToolTip _toolTip;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayAutoStartItem;
        private Icon _trayIconImage;
        private readonly System.Windows.Forms.Timer _startupTimer;
        private readonly System.Windows.Forms.Timer _pasteTimer;
        private readonly List<HotkeyFailure> _startupFailures;

        private UiButton _newButton;
        private UiButton _pinButton;
        private UiButton _minimizeButton;
        private UiButton _closeButton;
        private UiButton _settingsButton;
        private UiButton _emptyActionButton;
        private NavButton _navAll;
        private NavButton _navBound;
        private NavButton _navUnbound;
        private SearchBox _searchBox;
        private PhraseList _list;
        private ToastControl _toast;

        private FilterMode _filter = FilterMode.All;
        private int _visibleCount;
        private bool _trayHintShown;
        private bool _trayHintShownThisSession;
        private bool _allowExit;
        private bool _editorOpen;
        private bool _settingsOpen;

        private bool _pendingPaste;
        private bool _pendingNeedsFocus;
        private string _pendingPhraseId;
        private IntPtr _pasteTarget;
        private DateTime _pasteDeadlineUtc;
        private DateTime _pasteSendAfterUtc;
        private DateTime _nextFocusAttemptUtc;
        private int _focusAttempts;

        private Phrase _lastDeleted;
        private int _lastDeletedIndex;

        public MainForm(DataStore store, string configDirectory)
        {
            _store = store;
            _configDirectory = DataStore.NormalizeDirectoryPath(configDirectory);
            _store.Load(true);

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            Text = "语贴 · 短语快捷助手";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(WindowWidth, WindowHeight);
            // The window has a fixed layout and must never be resized by the user or by the shell.
            MinimumSize = new Size(WindowWidth, WindowHeight);
            MaximumSize = new Size(WindowWidth, WindowHeight);
            BackColor = Theme.MainBg;
            Font = Theme.Regular(14f);
            DoubleBuffered = true;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 500;
            _toolTip.ReshowDelay = 150;
            _toolTip.AutoPopDelay = 5000;
            _toolTip.ShowAlways = true;

            _trayHintShown = _store.Data.Settings.TrayHintShown;
            InitializeControls();
            _foregroundTracker = new ForegroundTracker();
            TopMost = _store.Data.Settings.TopMost;
            UpdatePinButton();
            InitializeTray();

            _trayMenu.Opening += delegate { _trayAutoStartItem.Checked = AutoStartManager.IsEnabled(); };
            AutoStartManager.RefreshPathIfEnabled();

            _hotkeys = new HotkeyManager();
            _hotkeys.HotkeyPressed += OnHotkeyPressed;
            _startupFailures = _hotkeys.ResumeAll(_store.Data.Phrases);

            _pasteTimer = new System.Windows.Forms.Timer();
            _pasteTimer.Interval = 15;
            _pasteTimer.Tick += OnPasteTimerTick;

            _startupTimer = new System.Windows.Forms.Timer();
            _startupTimer.Interval = 650;
            _startupTimer.Tick += OnStartupTimerTick;

            RefreshView();
            _startupTimer.Start();
        }

        private void InitializeControls()
        {
            _list = new PhraseList();
            _list.SetBounds(ContentLeft, 184, ContentWidth, 520);
            _list.IsHotkeyActive = delegate(string id) { return _hotkeys != null && _hotkeys.IsActive(id); };
            _list.ActionRequested += OnPhraseAction;
            _list.TabIndex = 5;

            _searchBox = new SearchBox();
            _searchBox.Location = new Point(ContentLeft, 122);
            _searchBox.QueryChanged += delegate { RefreshView(); };
            _searchBox.TabIndex = 4;

            _newButton = new UiButton();
            _newButton.BackColor = Theme.MainBg;
            _newButton.Text = "新建短语";
            _newButton.Font = Theme.Bold(14f);
            _newButton.FillColor = Theme.Accent;
            _newButton.HoverFillColor = Theme.AccentHover;
            _newButton.PressedFillColor = Theme.AccentPressed;
            _newButton.TextColor = Color.White;
            _newButton.Icon = IconKind.Plus;
            _newButton.IconSize = 18;
            _newButton.IconGap = 6;
            _newButton.CornerRadius = 13;
            _newButton.SetBounds(860, 36, 148, 46);
            _newButton.TabIndex = 3;
            _newButton.AccessibleName = "新建短语";
            _newButton.Click += delegate { OpenNewEditor(); };
            _toolTip.SetToolTip(_newButton, "新建短语 (Ctrl+N)");

            _pinButton = new UiButton();
            _pinButton.BackColor = Theme.MainBg;
            _pinButton.Font = Theme.Bold(13.5f);
            _pinButton.Icon = IconKind.Pin;
            _pinButton.IconSize = 17;
            _pinButton.IconGap = 6;
            _pinButton.CornerRadius = 13;
            _pinButton.SetBounds(752, 36, 96, 46);
            _pinButton.TabIndex = 2;
            _pinButton.Click += delegate { ToggleTopMost(); };
            Controls.Add(_pinButton);

            _minimizeButton = new UiButton();
            _minimizeButton.BackColor = Theme.MainBg;
            _minimizeButton.Icon = IconKind.Minimize;
            _minimizeButton.IconSize = 17;
            _minimizeButton.FillColor = Color.Transparent;
            _minimizeButton.HoverFillColor = Theme.HoverBg;
            _minimizeButton.PressedFillColor = Color.FromArgb(236, 230, 217);
            _minimizeButton.HoverTextColor = Theme.Ink;
            _minimizeButton.TextColor = Theme.Secondary;
            _minimizeButton.CornerRadius = 10;
            _minimizeButton.SetBounds(1020, 41, 36, 36);
            _minimizeButton.TabIndex = 8;
            _minimizeButton.AccessibleName = "最小化到系统托盘";
            _minimizeButton.Click += delegate { HideMainWindowToTray(); };
            Controls.Add(_minimizeButton);
            _toolTip.SetToolTip(_minimizeButton, "最小化到系统托盘（继续响应快捷键）");

            _closeButton = new UiButton();
            _closeButton.BackColor = Theme.MainBg;
            _closeButton.Icon = IconKind.Close;
            _closeButton.IconSize = 16;
            _closeButton.FillColor = Color.Transparent;
            _closeButton.HoverFillColor = Theme.DangerSoft;
            _closeButton.PressedFillColor = Color.FromArgb(246, 208, 203);
            _closeButton.HoverTextColor = Theme.Danger;
            _closeButton.TextColor = Theme.Secondary;
            _closeButton.CornerRadius = 10;
            _closeButton.SetBounds(1060, 41, 36, 36);
            _closeButton.TabIndex = 9;
            _closeButton.AccessibleName = "退出语贴";
            _closeButton.Click += delegate { ExitFromWindowButton(); };
            Controls.Add(_closeButton);
            _toolTip.SetToolTip(_closeButton, "退出语贴");

            _navAll = CreateNavButton("全部短语", IconKind.Grid, 148, 0, FilterMode.All);
            _navBound = CreateNavButton("已绑定", IconKind.Key, 200, 1, FilterMode.Bound);
            _navUnbound = CreateNavButton("未绑定", IconKind.CirclePlus, 252, 2, FilterMode.Unbound);

            _settingsButton = new UiButton();
            _settingsButton.BackColor = Theme.SideBottom;
            _settingsButton.Text = "设置";
            _settingsButton.Font = Theme.Regular(14f);
            _settingsButton.FillColor = Color.Transparent;
            _settingsButton.HoverFillColor = Color.FromArgb(26, 255, 255, 255);
            _settingsButton.PressedFillColor = Color.FromArgb(38, 255, 255, 255);
            _settingsButton.TextColor = Color.FromArgb(191, 216, 207);
            _settingsButton.Icon = IconKind.Settings;
            _settingsButton.IconSize = 19;
            _settingsButton.IconGap = 11;
            _settingsButton.AlignLeft = true;
            _settingsButton.LeftPadding = 16;
            _settingsButton.CornerRadius = 12;
            _settingsButton.SetBounds(16, WindowHeight - 18 - 44, 208, 44);
            _settingsButton.TabIndex = 6;
            _settingsButton.AccessibleName = "设置";
            _settingsButton.Click += delegate { OpenSettings(); };
            _toolTip.SetToolTip(_settingsButton, "设置");

            _emptyActionButton = new UiButton();
            _emptyActionButton.BackColor = Theme.MainBg;
            _emptyActionButton.Font = Theme.Bold(14f);
            _emptyActionButton.FillColor = Theme.Accent;
            _emptyActionButton.HoverFillColor = Theme.AccentHover;
            _emptyActionButton.PressedFillColor = Theme.AccentPressed;
            _emptyActionButton.TextColor = Color.White;
            _emptyActionButton.IconSize = 17;
            _emptyActionButton.IconGap = 6;
            _emptyActionButton.CornerRadius = 13;
            _emptyActionButton.Visible = false;
            _emptyActionButton.TabIndex = 7;
            _emptyActionButton.Click += OnEmptyActionClicked;

            _toast = new ToastControl();
            _toast.ActionClicked += delegate { UndoDelete(); };

            Controls.Add(_list);
            Controls.Add(_searchBox);
            Controls.Add(_newButton);
            Controls.Add(_settingsButton);
            Controls.Add(_emptyActionButton);
            Controls.Add(_toast);
            Resize += delegate { Theme.ApplyRoundedRegion(this, 18); };
        }

        private void ToggleTopMost()
        {
            bool pinned = !TopMost;
            TopMost = pinned;
            UpdatePinButton();
            bool previous = _store.Data.Settings.TopMost;
            _store.Data.Settings.TopMost = pinned;
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Data.Settings.TopMost = previous;
                ShowToast("置顶已切换，但设置未能保存：" + Theme.Ellipsize(ex.Message, 36), null, ToastTone.Warning, 3600);
            }
        }

        private void UpdatePinButton()
        {
            if (_pinButton == null) return;
            bool pinned = TopMost;
            _pinButton.Text = pinned ? "已置顶" : "置顶";
            _pinButton.Icon = IconKind.Pin;
            _pinButton.FillColor = pinned ? Color.FromArgb(255, 237, 218) : Theme.Surface;
            _pinButton.HoverFillColor = pinned ? Color.FromArgb(252, 220, 198) : Theme.HoverBg;
            _pinButton.PressedFillColor = pinned ? Color.FromArgb(247, 204, 179) : Color.FromArgb(236, 230, 217);
            _pinButton.OutlineColor = pinned ? Color.FromArgb(240, 173, 143) : Theme.Border;
            _pinButton.OutlineWidth = pinned ? 1.35f : 1.05f;
            _pinButton.TextColor = pinned ? Theme.AccentText : Theme.Secondary;
            _pinButton.AccessibleName = pinned ? "已置顶，点击取消置顶" : "置顶窗口";
            if (_toolTip != null)
            {
                _toolTip.SetToolTip(_pinButton, pinned ? "已置顶：点击取消置顶" : "置顶窗口：点击后始终显示在其他窗口上方");
            }
            _pinButton.Invalidate();
        }

        private NavButton CreateNavButton(string text, IconKind icon, int top, int tabIndex, FilterMode mode)
        {
            NavButton button = new NavButton();
            button.Text = text;
            button.Icon = icon;
            button.SetBounds(16, top, 208, 46);
            button.TabIndex = tabIndex;
            button.Click += delegate { SetFilter(mode); };
            Controls.Add(button);
            return button;
        }

        private void InitializeTray()
        {
            Icon icon = null;
            try
            {
                icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                icon = null;
            }
            if (icon == null)
            {
                using (Bitmap bitmap = BrandArt.RenderBitmap(32))
                {
                    IntPtr handle = bitmap.GetHicon();
                    try
                    {
                        using (Icon temporary = Icon.FromHandle(handle))
                        {
                            icon = (Icon)temporary.Clone();
                        }
                    }
                    finally
                    {
                        NativeMethods.DestroyIcon(handle);
                    }
                }
            }
            _trayIconImage = icon;

            _trayMenu = new ContextMenuStrip();
            _trayMenu.ShowImageMargin = false;
            _trayMenu.ShowCheckMargin = true;
            _trayMenu.Font = Theme.Regular(13.5f);
            _trayMenu.BackColor = Theme.Surface;
            _trayMenu.ForeColor = Theme.Ink;
            _trayMenu.Renderer = new ToolStripProfessionalRenderer(new TrayColorTable());
            _trayMenu.Padding = new Padding(4, 5, 4, 5);

            ToolStripMenuItem showItem = new ToolStripMenuItem("显示主界面");
            showItem.Font = Theme.Bold(13.5f);
            showItem.Click += delegate { ShowMain(); };
            _trayAutoStartItem = new ToolStripMenuItem("开机自动启动");
            _trayAutoStartItem.Click += delegate { ToggleAutoStartFromTray(); };
            ToolStripMenuItem settingsItem = new ToolStripMenuItem("设置…");
            settingsItem.Click += delegate { OpenSettingsFromTray(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出语贴");
            exitItem.Click += delegate { ExitFromTray(); };
            _trayMenu.Items.Add(showItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_trayAutoStartItem);
            _trayMenu.Items.Add(settingsItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _trayIconImage;
            _trayIcon.Text = "语贴 · 短语快捷助手";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowMain();
            };
            _trayIcon.BalloonTipClicked += delegate { ShowMain(); };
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

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            // Keep the layout pixel-exact and make accidental programmatic resizing a no-op too.
            base.SetBoundsCore(x, y, WindowWidth, WindowHeight, specified | BoundsSpecified.Size);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyRoundedRegion(this, 18);
        }

        public void ShowMain()
        {
            if (IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        public bool IsEditorOpen
        {
            get { return _editorOpen || _settingsOpen; }
        }

        private void SetFilter(FilterMode mode)
        {
            if (_filter == mode) return;
            _filter = mode;
            RefreshView();
        }

        private void OnEmptyActionClicked(object sender, EventArgs e)
        {
            if (_store.Data.Phrases.Count == 0)
            {
                OpenNewEditor();
            }
            else
            {
                _filter = FilterMode.All;
                _searchBox.ClearQuery();
                RefreshView();
            }
        }

        private void RefreshView(bool preserveView = false)
        {
            List<Phrase> visible = new List<Phrase>();
            string query = (_searchBox == null ? "" : _searchBox.Query).Trim();
            int total = _store.Data.Phrases.Count;
            int bound = 0;
            int unbound = 0;
            foreach (Phrase phrase in _store.Data.Phrases)
            {
                bool hasHotkey = phrase.Hotkey != null;
                if (hasHotkey) bound++; else unbound++;
                bool filterMatch = _filter == FilterMode.All
                    || (_filter == FilterMode.Bound && hasHotkey)
                    || (_filter == FilterMode.Unbound && !hasHotkey);
                if (!filterMatch) continue;
                bool queryMatch = query.Length == 0
                    || (phrase.Title ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (phrase.Content ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (phrase.Hotkey != null && phrase.Hotkey.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                if (queryMatch) visible.Add(phrase);
            }
            _visibleCount = visible.Count;

            string emptyTitle = "";
            string emptySubtitle = "";
            if (total == 0)
            {
                emptyTitle = "还没有短语";
                emptySubtitle = "创建你的第一条常用语，并为它绑定一个专属快捷键。";
            }
            else if (visible.Count == 0)
            {
                emptyTitle = "没有找到匹配的短语";
                emptySubtitle = query.Length > 0 ? "换个关键词试试，或清除搜索与筛选条件。" : "当前分类下没有短语，切换筛选条件看看吧。";
            }
            if (_list != null)
            {
                if (preserveView) _list.SetItemsPreservingView(visible, emptyTitle, emptySubtitle);
                else _list.SetItems(visible, emptyTitle, emptySubtitle);
            }

            if (_navAll != null)
            {
                _navAll.BadgeText = total.ToString();
                _navBound.BadgeText = bound.ToString();
                _navUnbound.BadgeText = unbound.ToString();
                _navAll.Active = _filter == FilterMode.All;
                _navBound.Active = _filter == FilterMode.Bound;
                _navUnbound.Active = _filter == FilterMode.Unbound;
            }

            bool empty = visible.Count == 0;
            if (_emptyActionButton != null)
            {
                _emptyActionButton.Visible = empty;
                if (empty)
                {
                    bool noData = total == 0;
                    _emptyActionButton.Text = noData ? "新建第一条短语" : "清除筛选条件";
                    _emptyActionButton.Icon = noData ? IconKind.Plus : IconKind.Clear;
                    int width = noData ? 172 : 156;
                    _emptyActionButton.SetBounds(_list.Left + (_list.Width - width) / 2, _list.Top + PhraseList.EmptyActionTop, width, 44);
                    _emptyActionButton.BringToFront();
                }
            }
            if (_trayIcon != null)
            {
                int active = _hotkeys == null ? 0 : _hotkeys.ActiveCount;
                string trayText = "语贴 · " + total + " 条短语 · " + active + " 个快捷键生效";
                if (trayText.Length > 63) trayText = trayText.Substring(0, 62) + "…";
                _trayIcon.Text = trayText;
            }
            Invalidate();
        }

        private void OnStartupTimerTick(object sender, EventArgs e)
        {
            _startupTimer.Stop();
            // Re-announce the icon once the message loop is running. This also covers a
            // --minimized start, where the main form is never shown.
            EnsureTrayIconVisible();
            string message = "";
            if (!string.IsNullOrEmpty(_store.LoadWarning)) message += _store.LoadWarning;
            if (_startupFailures != null && _startupFailures.Count > 0)
            {
                if (message.Length > 0) message += "\r\n";
                if (_startupFailures.Count == 1)
                {
                    HotkeyFailure failure = _startupFailures[0];
                    message += "「" + Theme.Ellipsize(failure.Title, 16) + "」的快捷键 " + failure.Hotkey + " 未能生效：可能已被其他程序占用。点击该短语的编辑按钮即可更换。";
                }
                else
                {
                    message += "有 " + _startupFailures.Count.ToString() + " 条短语的快捷键被其他程序占用而未能生效，请点击卡片上的编辑按钮更换组合。";
                }
            }
            if (message.Length > 0 && _trayIcon != null && _trayIcon.Visible)
            {
                if (message.Length > 250) message = message.Substring(0, 248) + "…";
                _trayIcon.ShowBalloonTip(6000, "语贴提醒", message, ToolTipIcon.Warning);
            }
        }

        private void ReportResumeFailures(List<HotkeyFailure> failures)
        {
            if (failures == null || failures.Count == 0) return;
            string message = "有 " + failures.Count.ToString() + " 条短语的快捷键暂时不可用，请编辑对应短语更换组合。";
            if (Visible) ShowToast(message, null, ToastTone.Warning, 4200);
            else ShowTrayBalloon("语贴提醒", message, ToolTipIcon.Warning);
        }

        private void OnPhraseAction(object sender, PhraseActionEventArgs e)
        {
            if (e.Action == PhraseAction.Paste)
            {
                PastePhrase(e.Phrase);
            }
            else if (e.Action == PhraseAction.MoveUp)
            {
                MovePhrase(e.Phrase, -1);
            }
            else if (e.Action == PhraseAction.MoveDown)
            {
                MovePhrase(e.Phrase, 1);
            }
            else if (e.Action == PhraseAction.Copy)
            {
                CopyPhraseToClipboard(e.Phrase);
            }
            else if (e.Action == PhraseAction.Edit)
            {
                OpenEdit(e.Phrase.Id);
            }
            else if (e.Action == PhraseAction.Delete)
            {
                DeletePhrase(e.Phrase.Id);
            }
        }

        private void MovePhrase(Phrase phrase, int direction)
        {
            if (phrase == null || _list == null) return;
            IList<Phrase> visible = _list.Items;
            int visibleIndex = -1;
            for (int i = 0; i < visible.Count; i++)
            {
                if (string.Equals(visible[i].Id, phrase.Id, StringComparison.Ordinal)) { visibleIndex = i; break; }
            }
            int neighborVisibleIndex = visibleIndex + direction;
            if (visibleIndex < 0 || neighborVisibleIndex < 0 || neighborVisibleIndex >= visible.Count) return;
            Phrase neighbor = visible[neighborVisibleIndex];
            int phraseIndex = FindPhraseIndex(phrase.Id);
            int neighborIndex = FindPhraseIndex(neighbor.Id);
            if (phraseIndex < 0 || neighborIndex < 0 || phraseIndex == neighborIndex) return;

            Phrase moved = _store.Data.Phrases[phraseIndex];
            _store.Data.Phrases[phraseIndex] = _store.Data.Phrases[neighborIndex];
            _store.Data.Phrases[neighborIndex] = moved;
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                Phrase swapped = _store.Data.Phrases[phraseIndex];
                _store.Data.Phrases[phraseIndex] = _store.Data.Phrases[neighborIndex];
                _store.Data.Phrases[neighborIndex] = swapped;
                ShowToast("调整顺序失败：" + Theme.Ellipsize(ex.Message, 40), null, ToastTone.Error, 3600);
                return;
            }
            RefreshView(true);
        }

        private void RotateUsedPhraseToEnd(string phraseId)
        {
            if (!_store.Data.Settings.RotateAfterPaste || string.IsNullOrEmpty(phraseId)) return;
            int index = FindPhraseIndex(phraseId);
            if (index < 0 || index >= _store.Data.Phrases.Count - 1) return;
            Phrase used = _store.Data.Phrases[index];
            _store.Data.Phrases.RemoveAt(index);
            _store.Data.Phrases.Add(used);
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Data.Phrases.RemoveAt(_store.Data.Phrases.Count - 1);
                _store.Data.Phrases.Insert(index, used);
                ShowToast("短语顺序更新失败：" + Theme.Ellipsize(ex.Message, 36), null, ToastTone.Warning, 3200);
                return;
            }
            if (_list != null) _list.ClearSelection();
            RefreshView(true);
        }

        private void OpenNewEditor()
        {
            if (_editorOpen || _settingsOpen) return;
            CancelPendingPaste();
            _editorOpen = true;
            _hotkeys.SuspendAll();
            try
            {
                int accent = PhraseRules.NextAccent(_store.Data);
                using (PhraseEditorDialog dialog = new PhraseEditorDialog(null, _store.Data.Phrases, accent, CommitPhrase))
                {
                    dialog.ShowDialog(this);
                }
            }
            finally
            {
                _editorOpen = false;
                List<HotkeyFailure> failures = _hotkeys.ResumeAll(_store.Data.Phrases);
                RefreshView();
                ReportResumeFailures(failures);
            }
        }

        private void OpenEdit(string phraseId)
        {
            if (_editorOpen || _settingsOpen) return;
            Phrase current = FindPhrase(phraseId);
            if (current == null) return;
            CancelPendingPaste();
            _editorOpen = true;
            _hotkeys.SuspendAll();
            try
            {
                using (PhraseEditorDialog dialog = new PhraseEditorDialog(current, _store.Data.Phrases, current.Accent, CommitPhrase))
                {
                    dialog.ShowDialog(this);
                }
            }
            finally
            {
                _editorOpen = false;
                List<HotkeyFailure> failures = _hotkeys.ResumeAll(_store.Data.Phrases);
                RefreshView();
                ReportResumeFailures(failures);
            }
        }

        private CommitResult CommitPhrase(Phrase candidate)
        {
            if (candidate.Hotkey != null)
            {
                string error;
                if (!_hotkeys.TryRegister(candidate.Id, candidate.Hotkey, out error))
                {
                    return CommitResult.FailHotkey(error);
                }
            }
            AppData before = _store.Data.Clone();
            int index = FindPhraseIndex(candidate.Id);
            if (index >= 0) _store.Data.Phrases[index] = candidate.Clone();
            else _store.Data.Phrases.Add(candidate.Clone());
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Restore(before);
                if (candidate.Hotkey != null) _hotkeys.Unregister(candidate.Id);
                return CommitResult.FailGeneral("保存失败：" + ex.Message);
            }
            RefreshView();
            return CommitResult.Ok();
        }

        private void DeletePhrase(string phraseId)
        {
            int index = FindPhraseIndex(phraseId);
            if (index < 0) return;
            AppData before = _store.Data.Clone();
            Phrase removed = _store.Data.Phrases[index].Clone();
            _store.Data.Phrases.RemoveAt(index);
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Restore(before);
                ShowToast("删除失败：" + Theme.Ellipsize(ex.Message, 48), null, ToastTone.Error, 3600);
                return;
            }
            _hotkeys.Unregister(removed.Id);
            _lastDeleted = removed;
            _lastDeletedIndex = index;
            RefreshView();
            ShowToast("已删除「" + Theme.Ellipsize(PhraseRules.DisplayName(removed), 16) + "」", "撤销", ToastTone.Info, 6500);
        }

        private void UndoDelete()
        {
            if (_lastDeleted == null) return;
            Phrase restored = _lastDeleted.Clone();
            if (restored.Hotkey != null)
            {
                string error;
                if (!_hotkeys.TryRegister(restored.Id, restored.Hotkey, out error))
                {
                    ShowToast("无法撤销：快捷键 " + restored.Hotkey + " 已被占用。", null, ToastTone.Error, 3800);
                    return;
                }
            }
            AppData before = _store.Data.Clone();
            int index = Math.Max(0, Math.Min(_lastDeletedIndex, _store.Data.Phrases.Count));
            _store.Data.Phrases.Insert(index, restored);
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Restore(before);
                if (restored.Hotkey != null) _hotkeys.Unregister(restored.Id);
                ShowToast("撤销失败：" + Theme.Ellipsize(ex.Message, 48), null, ToastTone.Error, 3600);
                return;
            }
            _lastDeleted = null;
            RefreshView();
            ShowToast("已恢复「" + Theme.Ellipsize(PhraseRules.DisplayName(restored), 16) + "」", null, ToastTone.Success, 2400);
        }

        private void OpenSettingsFromTray()
        {
            ShowMain();
            OpenSettings();
        }

        private void OpenSettings()
        {
            if (_editorOpen || _settingsOpen) return;
            CancelPendingPaste();
            _settingsOpen = true;
            _hotkeys.SuspendAll();
            try
            {
                bool autoStart = AutoStartManager.IsEnabled();
                using (SettingsDialog dialog = new SettingsDialog(_store.Data.Settings, autoStart, _store.DirectoryPath, CommitSettings))
                {
                    dialog.ShowDialog(this);
                }
            }
            finally
            {
                _settingsOpen = false;
                List<HotkeyFailure> failures = _hotkeys.ResumeAll(_store.Data.Phrases);
                RefreshView();
                ReportResumeFailures(failures);
            }
        }

        private CommitResult CommitSettings(AppSettings updated, bool autoStartEnabled, string selectedDirectory)
        {
            AppSettings before = _store.Data.Settings.Clone();
            bool oldAutoStart = AutoStartManager.IsEnabled();
            updated.TrayHintShown = before.TrayHintShown;
            string oldDirectory = _store.DirectoryPath;
            string newDirectory;
            try
            {
                newDirectory = DataStore.NormalizeDirectoryPath(selectedDirectory);
            }
            catch (Exception ex)
            {
                return CommitResult.FailGeneral("保存位置无效：" + ex.Message);
            }
            bool changingDirectory = !string.Equals(oldDirectory, newDirectory, StringComparison.OrdinalIgnoreCase);
            bool autoStartChanged = autoStartEnabled != oldAutoStart;
            if (autoStartChanged)
            {
                try { AutoStartManager.SetEnabled(autoStartEnabled); }
                catch (Exception ex) { return CommitResult.FailGeneral("开机启动设置失败：" + ex.Message); }
            }
            if (changingDirectory)
            {
                try
                {
                    Directory.CreateDirectory(newDirectory);
                }
                catch (Exception ex)
                {
                    RestoreAutoStartAfterFailure(autoStartChanged, oldAutoStart);
                    return CommitResult.FailGeneral("无法使用所选保存位置：" + ex.Message);
                }
                _store.ChangeDirectory(newDirectory);
                _store.Data.Settings = updated.Clone();
                try
                {
                    _store.Save();
                }
                catch (Exception ex)
                {
                    _store.ChangeDirectory(oldDirectory);
                    _store.Data.Settings = before;
                    RestoreAutoStartAfterFailure(autoStartChanged, oldAutoStart);
                    return CommitResult.FailGeneral("无法保存到所选位置：" + ex.Message);
                }
                try
                {
                    DataStore.SaveConfiguredDataDirectory(_configDirectory, newDirectory);
                }
                catch (Exception ex)
                {
                    _store.ChangeDirectory(oldDirectory);
                    _store.Data.Settings = before;
                    RestoreAutoStartAfterFailure(autoStartChanged, oldAutoStart);
                    return CommitResult.FailGeneral("短语已写入新位置，但无法记住保存位置，已保留原位置：" + ex.Message);
                }
                return CommitResult.Ok();
            }
            _store.Data.Settings = updated.Clone();
            try
            {
                _store.Save();
            }
            catch (Exception ex)
            {
                _store.Data.Settings = before;
                RestoreAutoStartAfterFailure(autoStartChanged, oldAutoStart);
                return CommitResult.FailGeneral("设置保存失败：" + ex.Message);
            }
            return CommitResult.Ok();
        }

        private static void RestoreAutoStartAfterFailure(bool changed, bool oldAutoStart)
        {
            if (!changed) return;
            try { AutoStartManager.SetEnabled(oldAutoStart); }
            catch { }
        }

        private void ToggleAutoStartFromTray()
        {
            bool current = AutoStartManager.IsEnabled();
            try
            {
                AutoStartManager.SetEnabled(!current);
            }
            catch (Exception ex)
            {
                ShowTrayBalloon("无法修改开机启动", ex.Message, ToolTipIcon.Warning);
            }
            _trayAutoStartItem.Checked = AutoStartManager.IsEnabled();
        }

        private void ExitFromTray()
        {
            if (_editorOpen || _settingsOpen)
            {
                ShowMain();
                return;
            }
            _allowExit = true;
            CancelPendingPaste();
            Close();
        }

        private void ExitFromWindowButton()
        {
            if (_editorOpen || _settingsOpen) return;
            _allowExit = true;
            CancelPendingPaste();
            _toast.HideToast();
            Close();
        }

        private void HideMainWindowToTray()
        {
            if (_editorOpen || _settingsOpen) return;
            CancelPendingPaste();
            Hide();
            _toast.HideToast();
            EnsureTrayIconVisible();
            if (_trayHintShownThisSession) return;
            _trayHintShownThisSession = true;
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _store.Data.Settings.TrayHintShown = true;
                try { _store.Save(); }
                catch { }
            }
            ShowTrayBalloon("语贴已最小化到系统托盘",
                "点击任务栏通知区域里的语贴图标可恢复或退出；如果没有看到，请点击任务栏右下角的 ^ 展开隐藏图标。",
                ToolTipIcon.Info);
        }

        private Phrase FindPhrase(string id)
        {
            int index = FindPhraseIndex(id);
            return index < 0 ? null : _store.Data.Phrases[index];
        }

        private int FindPhraseIndex(string id)
        {
            for (int i = 0; i < _store.Data.Phrases.Count; i++)
            {
                if (string.Equals(_store.Data.Phrases[i].Id, id, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        private bool TrySetClipboard(string text)
        {
            for (int attempt = 0; attempt < 7; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    return true;
                }
                catch (ExternalException)
                {
                    Thread.Sleep(22 + attempt * 16);
                }
                catch (ThreadStateException)
                {
                    Thread.Sleep(22 + attempt * 16);
                }
            }
            return false;
        }

        private void CopyPhraseToClipboard(Phrase phrase)
        {
            if (phrase == null) return;
            if (TrySetClipboard(phrase.Content))
            {
                NotifyCopied(PhraseRules.DisplayName(phrase));
            }
            else
            {
                ShowToast("剪贴板正被其他程序占用，请稍后重试。", null, ToastTone.Error, 3400);
            }
        }

        private void NotifyCopied(string title)
        {
            string shortTitle = Theme.Ellipsize(title, 16);
            if (Visible) ShowToast("已复制「" + shortTitle + "」到剪贴板", null, ToastTone.Success, 2500);
            else ShowTrayBalloon("已复制短语", "「" + shortTitle + "」已复制到剪贴板，按 Ctrl+V 即可粘贴。", ToolTipIcon.Info);
        }

        private void OnHotkeyPressed(object sender, HotkeyPressedEventArgs e)
        {
            if (_editorOpen || _settingsOpen) return;
            Phrase phrase = FindPhrase(e.PhraseId);
            if (phrase == null) return;
            PastePhrase(phrase);
        }

        /// <summary>
        /// Inserts a phrase at the caret of the last usable window. When this tool is foreground
        /// (a card click, or a shortcut pressed while the tool is active), the chat window that
        /// was in use before the tool is brought back first.
        /// </summary>
        private void PastePhrase(Phrase phrase)
        {
            if (phrase == null) return;
            if (!TrySetClipboard(phrase.Content))
            {
                NotifyPasteFallback("剪贴板正被其他程序占用，暂时无法复制短语，请稍后重试。", true);
                return;
            }
            if (!_store.Data.Settings.AutoPaste)
            {
                NotifyCopied(PhraseRules.DisplayName(phrase));
                return;
            }

            IntPtr foreground = NativeMethods.GetForegroundWindow();
            bool needsFocus = ForegroundTracker.IsOwnProcessWindow(foreground);
            IntPtr target = needsFocus ? _foregroundTracker.LastExternalWindow : foreground;
            if (target != IntPtr.Zero)
            {
                IntPtr root = NativeMethods.GetAncestor(target, NativeMethods.GA_ROOT);
                if (root != IntPtr.Zero) target = root;
            }
            if (!_foregroundTracker.IsUsableTarget(target))
            {
                // Never inject Ctrl+V into our own search box or an open dialog.
                string message = needsFocus
                    ? "还没有可填入的聊天窗口：请先打开聊天窗口并点一下输入框，再回来点击短语。短语已复制到剪贴板。"
                    : "没有找到可自动粘贴的输入窗口。短语已复制到剪贴板，请手动按 Ctrl+V 粘贴。";
                NotifyPasteFallback(message, false);
                return;
            }

            CancelPendingPaste();
            _pendingPaste = true;
            _pendingPhraseId = phrase.Id;
            _pasteTarget = target;
            _pendingNeedsFocus = needsFocus;
            _focusAttempts = 0;
            _nextFocusAttemptUtc = DateTime.UtcNow;
            // After activating another window, give it a moment to restore focus to its input
            // control before injecting Ctrl+V. Some apps complete activation asynchronously.
            _pasteSendAfterUtc = needsFocus ? DateTime.MaxValue : DateTime.UtcNow;
            _pasteDeadlineUtc = DateTime.UtcNow.AddMilliseconds(needsFocus ? 2400 : 1600);
            _pasteTimer.Start();
        }

        private void OnPasteTimerTick(object sender, EventArgs e)
        {
            if (!_pendingPaste)
            {
                _pasteTimer.Stop();
                return;
            }
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (_pendingNeedsFocus)
            {
                if (foreground == _pasteTarget)
                {
                    _pendingNeedsFocus = false;
                    _pasteSendAfterUtc = DateTime.UtcNow.AddMilliseconds(200);
                }
                else if (ForegroundTracker.IsOwnProcessWindow(foreground))
                {
                    DateTime now = DateTime.UtcNow;
                    if (now >= _nextFocusAttemptUtc && _focusAttempts < 5)
                    {
                        _focusAttempts++;
                        _nextFocusAttemptUtc = now.AddMilliseconds(130);
                        NativeMethods.ActivateWindow(_pasteTarget);
                        foreground = NativeMethods.GetForegroundWindow();
                        if (foreground == _pasteTarget)
                        {
                            _pendingNeedsFocus = false;
                            _pasteSendAfterUtc = DateTime.UtcNow.AddMilliseconds(200);
                        }
                    }
                    if (_pendingNeedsFocus)
                    {
                        if (DateTime.UtcNow >= _pasteDeadlineUtc)
                        {
                            CancelPendingPaste();
                            NotifyPasteFallback("未能自动切回上一个窗口。短语已复制到剪贴板，请切到聊天窗口后按 Ctrl+V 粘贴。", false);
                        }
                        return;
                    }
                }
                else
                {
                    CancelPendingPaste();
                    NotifyPasteFallback("目标窗口已切换，短语已复制到剪贴板，可按 Ctrl+V 粘贴。", false);
                    return;
                }
            }
            if (foreground != _pasteTarget || ForegroundTracker.IsOwnProcessWindow(foreground))
            {
                CancelPendingPaste();
                NotifyPasteFallback("目标窗口已切换，短语已复制到剪贴板，可按 Ctrl+V 粘贴。", false);
                return;
            }
            if (DateTime.UtcNow < _pasteSendAfterUtc) return;
            if (NativeMethods.IsAnyModifierDown())
            {
                if (DateTime.UtcNow >= _pasteDeadlineUtc)
                {
                    CancelPendingPaste();
                    NotifyPasteFallback("快捷键仍被按住，短语已复制到剪贴板；松开后按 Ctrl+V 即可粘贴。", false);
                }
                return;
            }
            string completedPhraseId = _pendingPhraseId;
            CancelPendingPaste();
            if (!NativeMethods.SendCtrlV())
            {
                NotifyPasteFallback("自动粘贴未成功，短语已复制到剪贴板，请手动按 Ctrl+V 粘贴。", true);
                return;
            }
            RotateUsedPhraseToEnd(completedPhraseId);
        }

        private void CancelPendingPaste()
        {
            _pendingPaste = false;
            _pendingNeedsFocus = false;
            _pendingPhraseId = null;
            _pasteTarget = IntPtr.Zero;
            _focusAttempts = 0;
            _nextFocusAttemptUtc = DateTime.MinValue;
            _pasteSendAfterUtc = DateTime.MinValue;
            if (_pasteTimer != null) _pasteTimer.Stop();
        }

        private void NotifyPasteFallback(string message, bool warning)
        {
            if (Visible && (ContainsFocus || TopMost))
            {
                ShowToast(message, null, warning ? ToastTone.Error : ToastTone.Info, 4800);
            }
            else
            {
                ShowTrayBalloon("语贴", message, warning ? ToolTipIcon.Warning : ToolTipIcon.Info);
            }
        }

        private void ShowToast(string message, string actionText, ToastTone tone, int durationMs)
        {
            _toast.ShowMessage(message, actionText, tone, durationMs);
            int contentWidth = WindowWidth - SidebarWidth;
            int x = SidebarWidth + Math.Max(12, (contentWidth - _toast.Width) / 2);
            int y = WindowHeight - 68;
            _toast.Location = new Point(x, y);
            _toast.BringToFront();
        }

        private void ShowTrayBalloon(string title, string text, ToolTipIcon icon)
        {
            if (_trayIcon == null || !_trayIcon.Visible) return;
            if (text != null && text.Length > 250) text = text.Substring(0, 248) + "…";
            _trayIcon.ShowBalloonTip(4500, title, text ?? "", icon);
        }

        private void EnsureTrayIconVisible()
        {
            if (_trayIcon == null) return;
            try
            {
                _trayIcon.Icon = _trayIconImage;
                _trayIcon.ContextMenuStrip = _trayMenu;
                if (_trayIcon.Visible) _trayIcon.Visible = false;
                _trayIcon.Visible = true;
            }
            catch
            {
                // The notification area can be temporarily unavailable; the main window and its
                // direct close button remain usable.
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Theme.BeginDrag(this);
            base.OnMouseDown(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_foregroundTracker == null) return;
            try
            {
                _foregroundTracker.Remember(NativeMethods.GetForegroundWindow());
            }
            catch
            {
                // Foreground tracking is best-effort; paste validation still checks every target.
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.N))
            {
                OpenNewEditor();
                return true;
            }
            if (keyData == (Keys.Control | Keys.F))
            {
                _searchBox.FocusInput();
                return true;
            }
            if (keyData == Keys.Escape && _searchBox.ContainsFocus)
            {
                _searchBox.ClearQuery();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing && _store.Data.Settings.MinimizeToTray)
            {
                e.Cancel = true;
                HideMainWindowToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            g.Clear(Theme.MainBg);
            DrawSidebar(g);
            DrawHeader(g);
        }

        private void DrawSidebar(Graphics g)
        {
            Rectangle sidebar = new Rectangle(0, 0, SidebarWidth, Height);
            using (LinearGradientBrush brush = new LinearGradientBrush(sidebar, Theme.SideTop, Theme.SideBottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(brush, sidebar);
            }
            GraphicsState state = g.Save();
            g.SetClip(sidebar);
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(16, 128, 226, 190)))
            {
                g.FillEllipse(glow, 104, -96, 270, 270);
            }
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(12, 255, 191, 112)))
            {
                g.FillEllipse(glow, -116, Height - 206, 250, 250);
            }
            g.Restore(state);

            RectangleF mark = new RectangleF(26f, 28f, 44f, 44f);
            using (SolidBrush markShadow = new SolidBrush(Color.FromArgb(42, 0, 0, 0)))
            {
                g.FillEllipse(markShadow, 26f, 73f, 44f, 5f);
            }
            BrandArt.DrawMark(g, mark, Color.FromArgb(255, 210, 125), Color.FromArgb(244, 151, 75), Color.FromArgb(19, 59, 52));
            DrawLabel(g, "语贴", Theme.Bold(26f), Theme.SideText, new RectangleF(82f, 25f, 130f, 36f), StringAlignment.Near);
            DrawLabel(g, "短语快捷助手", Theme.Regular(11.5f), Theme.SideMuted, new RectangleF(84f, 59f, 140f, 20f), StringAlignment.Near);

            DrawLabel(g, "短 语 库", Theme.Bold(11.5f), Theme.SideFaint, new RectangleF(28f, 120f, 180f, 22f), StringAlignment.Near);

            int top = Height - 18 - 44 - 12 - 112;
            RectangleF card = new RectangleF(16f, top, 208f, 112f);
            Theme.FillRounded(g, card, 16f, Theme.SideCard);
            Theme.DrawRoundedBorder(g, new RectangleF(card.X + 0.5f, card.Y + 0.5f, card.Width - 1f, card.Height - 1f), 16f, Theme.SideCardBorder, 1f);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(42, Theme.Mint)))
            {
                g.FillEllipse(halo, 28f, top + 15f, 15f, 15f);
            }
            using (SolidBrush dot = new SolidBrush(Theme.Mint))
            {
                g.FillEllipse(dot, 31.5f, top + 18.5f, 8f, 8f);
            }
            DrawLabel(g, "快捷键服务运行中", Theme.Bold(13f), Theme.SideText, new RectangleF(48f, top + 11f, 154f, 24f), StringAlignment.Near);

            int bound = 0;
            foreach (Phrase p in _store.Data.Phrases) if (p.Hotkey != null) bound++;
            int active = _hotkeys == null ? 0 : _hotkeys.ActiveCount;
            string status;
            if (bound == 0) status = "还没有绑定快捷键";
            else if (active >= bound) status = bound.ToString() + " 条快捷键正在生效";
            else status = active.ToString() + " / " + bound.ToString() + " 条快捷键正在生效";
            DrawLabel(g, status, Theme.Regular(12.5f), Color.FromArgb(196, 222, 214), new RectangleF(31f, top + 42f, 180f, 23f), StringAlignment.Near);
            string hint = _store.Data.Settings.AutoPaste ? "最小化到托盘后仍响应快捷键" : "当前模式：仅复制到剪贴板";
            DrawLabel(g, hint, Theme.Regular(11.5f), Theme.SideFaint, new RectangleF(31f, top + 69f, 180f, 21f), StringAlignment.Near);
        }

        private void DrawHeader(Graphics g)
        {
            string title;
            string subtitle;
            if (_filter == FilterMode.All)
            {
                title = "我的短语";
                subtitle = _store.Data.Settings.AutoPaste
                    ? "先在聊天输入框点一下光标，再点短语或按快捷键，自动填回聊天框。"
                    : "按下快捷键复制短语，再粘贴到需要的位置。";
            }
            else if (_filter == FilterMode.Bound)
            {
                title = "已绑定快捷键";
                subtitle = _store.Data.Settings.AutoPaste ? "点击卡片或按下专属快捷键，都能把短语直接填入。" : "专属快捷键已就绪，按下即可复制短语。";
            }
            else
            {
                title = "未绑定短语";
                subtitle = "点击卡片也能直接填入，编辑短语即可为它添加专属快捷键。";
            }
            DrawLabel(g, title, Theme.Bold(28f), Theme.Ink, new RectangleF(ContentLeft, 32f, 620f, 40f), StringAlignment.Near);
            DrawLabel(g, subtitle, Theme.Regular(13f), Theme.Secondary, new RectangleF(ContentLeft, 77f, 680f, 24f), StringAlignment.Near);

            int total = _store.Data.Phrases.Count;
            string countText = (_visibleCount != total || _filter != FilterMode.All)
                ? "显示 " + _visibleCount.ToString() + " 条 · 共 " + total.ToString() + " 条"
                : "共 " + total.ToString() + " 条短语";
            DrawLabel(g, countText, Theme.Regular(12.5f), Theme.Secondary, new RectangleF(WindowWidth - 44f - 300f, 128f, 300f, 32f), StringAlignment.Far);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_pasteTimer != null)
                {
                    _pasteTimer.Stop();
                    _pasteTimer.Dispose();
                }
                if (_startupTimer != null)
                {
                    _startupTimer.Stop();
                    _startupTimer.Dispose();
                }
                if (_foregroundTracker != null) _foregroundTracker.Dispose();
                if (_hotkeys != null) _hotkeys.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_trayMenu != null) _trayMenu.Dispose();
                if (_trayIconImage != null) _trayIconImage.Dispose();
                if (_toolTip != null) _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class TrayColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
            public override Color MenuItemSelected { get { return Color.FromArgb(246, 238, 228); } }
            public override Color MenuItemBorder { get { return Color.FromArgb(246, 238, 228); } }
            public override Color MenuBorder { get { return Color.FromArgb(222, 214, 198); } }
            public override Color SeparatorDark { get { return Color.FromArgb(232, 225, 212); } }
            public override Color SeparatorLight { get { return Theme.Surface; } }
            public override Color CheckBackground { get { return Color.Transparent; } }
            public override Color CheckSelectedBackground { get { return Color.Transparent; } }
            public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        }
    }
}
