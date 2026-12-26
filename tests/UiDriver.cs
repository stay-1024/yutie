using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class UiDriver
{
    private const int SWP_NOSIZE = 0x0001;
    private const int SWP_NOZORDER = 0x0004;
    private const int SWP_NOACTIVATE = 0x0010;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const int KEYEVENTF_KEYUP = 0x0002;
    private const int MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const int MOUSEEVENTF_LEFTUP = 0x0004;
    private const byte VK_CONTROL = 0x11;
    private const byte VK_SHIFT = 0x10;
    private const byte VK_MENU = 0x12;
    private const byte VK_A = 0x41;
    private const byte VK_V = 0x56;
    private const byte VK_END = 0x23;
    private const byte VK_F9 = 0x78;
    private const byte VK_1 = 0x31;
    private const byte VK_2 = 0x32;
    private const byte VK_3 = 0x33;
    private const byte VK_J = 0x4A;
    private const string UnnamedContent = "没有名称也能保存，按 J 单键即可粘贴。";

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extraInfo);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int index);

    private static int _failures;

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: UiDriver dialog <exe> <dataDir> <shotDir> <longContentFile>");
            Console.Error.WriteLine("       UiDriver paste  <exe> <chatSim> <dataDir> <stateFile> <shotDir> <longContentFile>");
            return 2;
        }
        try
        {
            if (string.Equals(args[0], "dialog", StringComparison.OrdinalIgnoreCase))
            {
                return RunDialogScenario(args);
            }
            if (string.Equals(args[0], "paste", StringComparison.OrdinalIgnoreCase))
            {
                return RunPasteScenario(args);
            }
            if (string.Equals(args[0], "reorder", StringComparison.OrdinalIgnoreCase))
            {
                return RunReorderScenario(args);
            }
            if (string.Equals(args[0], "settings", StringComparison.OrdinalIgnoreCase))
            {
                return RunSettingsScenario(args);
            }
            Console.Error.WriteLine("unknown scenario: " + args[0]);
            return 2;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("DRIVER EXCEPTION: " + ex);
            return 99;
        }
    }

    private static int RunDialogScenario(string[] args)
    {
        if (args.Length < 5) throw new ArgumentException("dialog scenario needs 4 arguments after scenario");
        string exe = Path.GetFullPath(args[1]);
        string dataDir = Path.GetFullPath(args[2]);
        string shotDir = Path.GetFullPath(args[3]);
        string contentFile = Path.GetFullPath(args[4]);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(shotDir);
        string longContent = File.ReadAllText(contentFile, Encoding.UTF8);
        string title = "超长短语测试";
        Console.WriteLine("DIALOG_START content_chars=" + longContent.Length);

        using (Process app = StartProcess(exe, "--data-dir=\"" + dataDir + "\""))
        {
            try
            {
                IntPtr main = WaitForMainWindow(app, 9000);
                if (main == IntPtr.Zero) throw new Exception("main window not found");
                SetWindowPos(main, IntPtr.Zero, 40, 20, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(1600);
                Check("TOP_MOST_INITIAL", IsTopMost(main));

                // New phrase (rightmost header button). The coordinates are relative to the borderless window.
                ClickRelative(main, 934, 59);
                IntPtr dialog = WaitForWindow(app.Id, "新建短语", 5000);
                if (dialog == IntPtr.Zero) throw new Exception("new phrase dialog not found");
                Thread.Sleep(450);
                SaveShot(dialog, Path.Combine(shotDir, "editor-empty.png"));
                Console.WriteLine("DIALOG_RECT=" + RectText(dialog));

                ClickRelative(dialog, 180, 160);
                Thread.Sleep(120);
                SetClipboardText(title);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(200);

                ClickRelative(dialog, 190, 302);
                Thread.Sleep(150);
                SetClipboardText(longContent);
                SendCombo(true, false, false, VK_A);
                Thread.Sleep(80);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(1200);

                ClickRelative(dialog, 150, 471);
                Thread.Sleep(180);
                SendCombo(true, true, true, VK_F9);
                Thread.Sleep(350);
                SaveShot(dialog, Path.Combine(shotDir, "editor-filled.png"));

                ClickRelative(dialog, 513, 679);
                Thread.Sleep(1000);
                if (WaitForWindow(app.Id, "新建短语", 500) != IntPtr.Zero)
                {
                    SaveShot(dialog, Path.Combine(shotDir, "editor-save-failed.png"));
                    throw new Exception("editor stayed open after clicking save");
                }
                Console.WriteLine("EDITOR_SAVED");
                Thread.Sleep(350);
                SaveShot(main, Path.Combine(shotDir, "main-after-save.png"));

                bool before = IsTopMost(main);
                ClickRelative(main, 800, 59);
                Thread.Sleep(350);
                bool after = IsTopMost(main);
                ClickRelative(main, 800, 59);
                Thread.Sleep(350);
                bool restored = IsTopMost(main);
                Check("TOP_MOST_TOGGLE_OFF", before && !after && restored);
                SaveShot(main, Path.Combine(shotDir, "main-restored-topmost.png"));

                string jsonPath = Path.Combine(dataDir, "phrases.json");
                string json = File.ReadAllText(jsonPath, Encoding.UTF8);
                Check("JSON_HAS_NEW_TITLE", json.Contains(title));
                Check("JSON_HAS_F9_HOTKEY", json.Contains("\"modifiers\":7") && json.Contains("\"virtualKey\":120"));
                // DataContractJsonSerializer uses \u000d / \u000a escapes for CR/LF. The exact
                // content is also verified end-to-end by the paste scenario's Ctrl+F9 assertion.
                Check("JSON_IS_LARGE_ENOUGH_FOR_LONG_CONTENT", json.Length > longContent.Length + 1000);

                // A second phrase leaves the optional title empty and binds a bare single key.
                ClickRelative(main, 934, 59);
                IntPtr unnamedDialog = WaitForWindow(app.Id, "新建短语", 5000);
                if (unnamedDialog == IntPtr.Zero) throw new Exception("second new phrase dialog not found");
                Thread.Sleep(450);
                ClickRelative(unnamedDialog, 190, 302);
                Thread.Sleep(150);
                SetClipboardText(UnnamedContent);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(300);
                ClickRelative(unnamedDialog, 150, 471);
                Thread.Sleep(180);
                SendCombo(false, false, false, VK_J);
                Thread.Sleep(350);
                SaveShot(unnamedDialog, Path.Combine(shotDir, "editor-unnamed-singlekey.png"));
                ClickRelative(unnamedDialog, 513, 679);
                Thread.Sleep(1000);
                if (WaitForWindow(app.Id, "新建短语", 500) != IntPtr.Zero)
                {
                    SaveShot(unnamedDialog, Path.Combine(shotDir, "editor-unnamed-save-failed.png"));
                    throw new Exception("unnamed phrase editor stayed open after clicking save");
                }
                Console.WriteLine("UNNAMED_SINGLEKEY_SAVED");
                Thread.Sleep(350);

                // Filter by the phrase content so the unnamed card and its bare-key badge are visible.
                ClickRelative(main, 400, 144);
                Thread.Sleep(180);
                SetClipboardText("没有名称");
                SendCombo(true, false, false, VK_A);
                Thread.Sleep(80);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(400);
                SaveShot(main, Path.Combine(shotDir, "main-unnamed-singlekey.png"));

                json = File.ReadAllText(jsonPath, Encoding.UTF8);
                Check("JSON_HAS_EMPTY_TITLE", json.Contains("\"title\":\"\""));
                Check("JSON_HAS_BARE_J_HOTKEY", json.Contains("\"modifiers\":0") && json.Contains("\"virtualKey\":74"));
                Console.WriteLine("DIALOG_DONE json_bytes=" + Encoding.UTF8.GetByteCount(json));
            }
            finally
            {
                KillProcess(app);
            }
        }
        return _failures == 0 ? 0 : 1;
    }

    private static int RunPasteScenario(string[] args)
    {
        if (args.Length < 7) throw new ArgumentException("paste scenario needs 6 arguments after scenario");
        string exe = Path.GetFullPath(args[1]);
        string chatExe = Path.GetFullPath(args[2]);
        string dataDir = Path.GetFullPath(args[3]);
        string stateFile = Path.GetFullPath(args[4]);
        string shotDir = Path.GetFullPath(args[5]);
        string expectedFile = Path.GetFullPath(args[6]);
        Directory.CreateDirectory(Path.GetDirectoryName(stateFile));
        Directory.CreateDirectory(shotDir);
        string longContent = File.ReadAllText(expectedFile, Encoding.UTF8);
        if (File.Exists(stateFile)) File.Delete(stateFile);
        const string first = "您好，请问有什么可以帮您？";
        const string second = "请稍等，我马上为您处理。";
        const string third = "非常感谢您的支持，祝您工作顺利！";
        string prefix = ">>> ";

        using (Process chat = StartProcess(chatExe, "--state=\"" + stateFile + "\""))
        {
            try
            {
                IntPtr chatWindow = WaitForWindow(chat.Id, "ChatSim", 6000);
                if (chatWindow == IntPtr.Zero) throw new Exception("ChatSim window not found");
                SetWindowPos(chatWindow, IntPtr.Zero, 0, 0, 560, 860, SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(500);
                ClickAt(150, 140);
                Thread.Sleep(180);
                SendCombo(true, false, false, VK_END);
                SetClipboardText(prefix);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(350);
                Check("CHAT_PREFIX", ReadText(stateFile) == prefix);

                using (Process app = StartProcess(exe, "--data-dir=\"" + dataDir + "\""))
                {
                    try
                    {
                        IntPtr main = WaitForMainWindow(app, 9000);
                        if (main == IntPtr.Zero) throw new Exception("main window not found");
                        SetWindowPos(main, IntPtr.Zero, 580, 20, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                        Thread.Sleep(1400);
                        Console.WriteLine("MAIN_RECT=" + RectText(main));
                        Check("INITIAL_TOP_MOST", IsTopMost(main));

                        // Put the simulated chat in front so the foreground tracker learns its window.
                        ClickAt(150, 250);
                        Thread.Sleep(350);
                        ClickRelative(main, 700, 110);
                        Thread.Sleep(450);
                        SaveShot(main, Path.Combine(shotDir, "e2e-main.png"));

                        // Copy icon: only writes the clipboard.
                        ClickRelative(main, 952, 270);
                        Thread.Sleep(500);
                        Check("COPY_BUTTON_CLIPBOARD", GetClipboardText() == first);
                        Check("COPY_DOES_NOT_PASTE", ReadText(stateFile) == prefix);

                        // Click card body -> automatically return to the chat and paste at the caret.
                        // With rotation enabled (default), the used phrase moves to the end and the
                        // next phrase rises to the top, so clicking the same top position again
                        // inserts the next phrase.
                        ClickRelative(main, 500, 240);
                        Thread.Sleep(1100);
                        string afterFirstClick = ReadText(stateFile);
                        Check("CLICK_CARD_1", afterFirstClick == prefix + first);

                        Thread.Sleep(350);
                        ClickRelative(main, 500, 240);
                        Thread.Sleep(1100);
                        Check("CLICK_CARD_2_AFTER_AUTO_ROTATION", ReadText(stateFile) == prefix + first + second);
                        SaveShot(chatWindow, Path.Combine(shotDir, "e2e-chat-after-clicks.png"));

                        // Per-phrase global shortcut works while the simulated chat is foreground.
                        SendCombo(true, true, false, VK_3);
                        Thread.Sleep(1200);
                        Check("HOTKEY_3", ReadText(stateFile) == prefix + first + second + third);

                        // The phrase created through the editor has its own Ctrl+Alt+Shift+F9 shortcut
                        // and its unlimited-length content is inserted intact.
                        int beforeLong = ReadText(stateFile).Length;
                        SendCombo(true, true, true, VK_F9);
                        bool longArrived = WaitForStateLength(stateFile, beforeLong + longContent.Length, 7000);
                        string afterLong = ReadText(stateFile);
                        Check("HOTKEY_NEW_LONG_ARRIVED", longArrived);
                        Check("HOTKEY_NEW_LONG_EXACT_SUFFIX", afterLong.EndsWith(longContent, StringComparison.Ordinal));
                        Console.WriteLine("LONG_PASTE chars=" + (afterLong.Length - beforeLong) + " expected=" + longContent.Length);

                        // A bare non-modifier key works as a global shortcut too. The unnamed phrase
                        // created by the dialog scenario is saved without a name.
                        SendCombo(false, false, false, VK_J);
                        Thread.Sleep(1100);
                        Check("HOTKEY_BARE_J_UNNAMED", ReadText(stateFile) == afterLong + UnnamedContent);

                        // Five successful sends rotated the five used phrases to the end; the only
                        // unsent phrase (邮件结尾) is now first, followed by the used phrases in order.
                        string rotatedJson = ReadText(Path.Combine(dataDir, "phrases.json"));
                        int o1 = rotatedJson.IndexOf("\"title\":\"邮件结尾\"", StringComparison.Ordinal);
                        int o2 = rotatedJson.IndexOf("\"title\":\"问候语\"", StringComparison.Ordinal);
                        int o3 = rotatedJson.IndexOf("\"title\":\"稍等回复\"", StringComparison.Ordinal);
                        int o4 = rotatedJson.IndexOf("\"title\":\"感谢支持\"", StringComparison.Ordinal);
                        int o5 = rotatedJson.IndexOf("\"title\":\"超长短语测试\"", StringComparison.Ordinal);
                        int o6 = rotatedJson.IndexOf("\"title\":\"\"", StringComparison.Ordinal);
                        Check("AUTO_ROTATION_MOVES_USED_PHRASES_TO_END", o1 >= 0 && o1 < o2 && o2 < o3 && o3 < o4 && o4 < o5 && o5 < o6);

                        // The new phrase is also reachable from the list and from the second hotkey.
                        ClickRelative(main, 700, 110);
                        Thread.Sleep(350);
                        ClickRelative(main, 800, 59);
                        Thread.Sleep(400);
                        Check("TOP_MOST_OFF", !IsTopMost(main));
                        ClickRelative(main, 800, 59);
                        Thread.Sleep(400);
                        Check("TOP_MOST_ON_AGAIN", IsTopMost(main));
                        SaveShot(main, Path.Combine(shotDir, "e2e-main-final.png"));
                        Console.WriteLine("PASTE_SCENARIO_DONE");
                    }
                    finally
                    {
                        KillProcess(app);
                    }
                }
            }
            finally
            {
                KillProcess(chat);
            }
        }
        return _failures == 0 ? 0 : 1;
    }

    private static int RunReorderScenario(string[] args)
    {
        if (args.Length < 4) throw new ArgumentException("reorder scenario needs 3 arguments after scenario");
        string exe = Path.GetFullPath(args[1]);
        string dataDir = Path.GetFullPath(args[2]);
        string shotDir = Path.GetFullPath(args[3]);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(shotDir);
        string jsonPath = Path.Combine(dataDir, "phrases.json");

        using (Process app = StartProcess(exe, "--data-dir=\"" + dataDir + "\""))
        {
            try
            {
                IntPtr main = WaitForMainWindow(app, 9000);
                if (main == IntPtr.Zero) throw new Exception("main window not found for reorder scenario");
                SetWindowPos(main, IntPtr.Zero, 40, 20, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(1500);
                SaveShot(main, Path.Combine(shotDir, "reorder-before.png"));

                string json = ReadText(jsonPath);
                Check("REORDER_INITIAL_ORDER", TitlesInOrder(json, "问候语", "稍等回复", "感谢支持", "邮件结尾"));

                // Row 0 down arrow: move "问候语" below "稍等回复".
                ClickRelative(main, 915, 270);
                Thread.Sleep(500);
                json = ReadText(jsonPath);
                Check("MOVE_DOWN_SWAPS_NEIGHBORS", TitlesInOrder(json, "稍等回复", "问候语", "感谢支持", "邮件结尾"));
                SaveShot(main, Path.Combine(shotDir, "reorder-after-move-down.png"));

                // The moved phrase is now on row 1; its up arrow should restore the original order.
                ClickRelative(main, 881, 402);
                Thread.Sleep(500);
                json = ReadText(jsonPath);
                Check("MOVE_UP_RESTORES_ORDER", TitlesInOrder(json, "问候语", "稍等回复", "感谢支持", "邮件结尾"));

                // The selected phrase can also be moved with Alt+Down / Alt+Up.
                SendCombo(false, true, false, 0x28);
                Thread.Sleep(450);
                json = ReadText(jsonPath);
                Check("ALT_DOWN_MOVES_SELECTED_PHRASE", TitlesInOrder(json, "稍等回复", "问候语", "感谢支持", "邮件结尾"));
                SendCombo(false, true, false, 0x26);
                Thread.Sleep(450);
                json = ReadText(jsonPath);
                Check("ALT_UP_RESTORES_ORDER", TitlesInOrder(json, "问候语", "稍等回复", "感谢支持", "邮件结尾"));

                // The down arrow on the last card is disabled and must not reorder or trigger a paste.
                ClickRelative(main, 915, 666);
                Thread.Sleep(300);
                json = ReadText(jsonPath);
                Check("MOVE_DOWN_AT_LAST_IS_NOOP", TitlesInOrder(json, "问候语", "稍等回复", "感谢支持", "邮件结尾"));
                Console.WriteLine("REORDER_SCENARIO_DONE");
            }
            finally
            {
                KillProcess(app);
            }
        }
        return _failures == 0 ? 0 : 1;
    }

    private static int RunSettingsScenario(string[] args)
    {
        if (args.Length < 4) throw new ArgumentException("settings scenario needs 3 arguments after scenario");
        string exe = Path.GetFullPath(args[1]);
        string dataDir = Path.GetFullPath(args[2]);
        string shotDir = Path.GetFullPath(args[3]);
        string configDir = Environment.GetEnvironmentVariable("YUTIE_CONFIG_DIR");
        if (string.IsNullOrWhiteSpace(configDir)) throw new Exception("YUTIE_CONFIG_DIR is required for the settings scenario");
        configDir = Path.GetFullPath(configDir.Trim());
        string movedDir = dataDir + "-moved";
        if (Directory.Exists(movedDir)) Directory.Delete(movedDir, true);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(shotDir);
        string pointerPath = Path.Combine(configDir, "data-location.txt");
        if (File.Exists(pointerPath)) File.Delete(pointerPath);

        using (Process app = StartProcess(exe, "--data-dir=\"" + dataDir + "\""))
        {
            try
            {
                IntPtr main = WaitForMainWindow(app, 9000);
                if (main == IntPtr.Zero) throw new Exception("main window not found");
                SetWindowPos(main, IntPtr.Zero, 40, 20, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(1500);

                // The window must refuse attempts to change its fixed 1120x740 size.
                SetWindowPos(main, IntPtr.Zero, 40, 20, 900, 600, SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(300);
                RECT afterResizeAttempt;
                GetWindowRect(main, out afterResizeAttempt);
                Check("WINDOW_SIZE_IS_LOCKED",
                    afterResizeAttempt.Right - afterResizeAttempt.Left == 1120
                    && afterResizeAttempt.Bottom - afterResizeAttempt.Top == 740);
                SetWindowPos(main, IntPtr.Zero, 40, 20, 1120, 740, SWP_NOZORDER | SWP_NOACTIVATE);

                ClickRelative(main, 990, 270);
                IntPtr editor = WaitForWindow(app.Id, "编辑短语 - 语贴", 4000);
                Check("EDITOR_OPENS_EXISTING", editor != IntPtr.Zero);
                if (editor != IntPtr.Zero)
                {
                    Thread.Sleep(450);
                    SaveShot(editor, Path.Combine(shotDir, "editor-existing.png"));
                    SendCombo(false, false, false, 0x1B);
                    Thread.Sleep(500);
                    Check("EDITOR_ESCAPE_CLOSES", WaitForWindow(app.Id, "编辑短语 - 语贴", 400) == IntPtr.Zero);
                }

                // The top-right minimize button hides the window but keeps hotkeys alive. Launching
                // the executable again should signal the existing instance and show it again.
                ClickRelative(main, 1038, 59);
                Thread.Sleep(450);
                Check("MINIMIZE_BUTTON_HIDES", !IsWindowVisible(main));
                Check("MINIMIZE_KEEPS_PROCESS", !app.HasExited);
                using (Process second = StartProcess(exe, "--data-dir=\"" + dataDir + "\""))
                {
                    bool secondExited = second.WaitForExit(4000);
                    Check("SECOND_LAUNCH_SIGNALS_EXISTING", secondExited);
                    KillProcess(second);
                }
                Check("SECOND_LAUNCH_RESTORES_MAIN", WaitForVisibility(main, true, 4000));
                if (!IsWindowVisible(main)) throw new Exception("main window was not restored after second launch");

                ClickRelative(main, 120, 700);
                IntPtr settings = WaitForWindow(app.Id, "设置 - 语贴", 4000);
                Check("SETTINGS_OPENS", settings != IntPtr.Zero);
                if (settings == IntPtr.Zero) throw new Exception("settings dialog not found");
                Thread.Sleep(450);
                SaveShot(settings, Path.Combine(shotDir, "settings.png"));

                // Type a new folder in the location field and save. The existing phrases must be
                // written there, and the old file must remain untouched as a fallback.
                ClickRelative(settings, 180, 509);
                Thread.Sleep(200);
                SetClipboardText(movedDir);
                SendCombo(true, false, false, VK_A);
                Thread.Sleep(80);
                SendCombo(true, false, false, VK_V);
                Thread.Sleep(300);
                SaveShot(settings, Path.Combine(shotDir, "settings-location-entered.png"));

                ClickRelative(settings, 491, 637);
                Thread.Sleep(1500);
                Check("SETTINGS_SAVES_LOCATION", WaitForWindow(app.Id, "设置 - 语贴", 500) == IntPtr.Zero);
                Check("LOCATION_POINTER_WRITTEN", File.Exists(pointerPath)
                    && string.Equals(ReadText(pointerPath).Trim(), movedDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
                Check("MOVED_JSON_CREATED", File.Exists(Path.Combine(movedDir, "phrases.json")));
                Check("ORIGINAL_JSON_RETAINED", File.Exists(Path.Combine(dataDir, "phrases.json")));
                SaveShot(main, Path.Combine(shotDir, "settings-main-after-move.png"));
            }
            finally
            {
                KillProcess(app);
            }
        }

        // Relaunch without --data-dir. The pointer file in YUTIE_CONFIG_DIR must select movedDir.
        using (Process app2 = StartProcess(exe, ""))
        {
            try
            {
                IntPtr main = WaitForMainWindow(app2, 9000);
                if (main == IntPtr.Zero) throw new Exception("main window not found after location restart");
                SetWindowPos(main, IntPtr.Zero, 40, 20, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                Thread.Sleep(1500);

                // Toggling pin writes topMost=false to the active data file and proves which file
                // the restarted instance is using.
                ClickRelative(main, 800, 59);
                Thread.Sleep(500);
                string movedJson = ReadText(Path.Combine(movedDir, "phrases.json"));
                string oldJson = ReadText(Path.Combine(dataDir, "phrases.json"));
                Check("RESTART_USES_MOVED_LOCATION", movedJson.Contains("\"topMost\":false"));
                Check("RESTART_DOES_NOT_TOUCH_OLD_LOCATION", oldJson.Contains("\"topMost\":true"));
                SaveShot(main, Path.Combine(shotDir, "settings-restarted.png"));

                ClickRelative(main, 120, 700);
                IntPtr settings2 = WaitForWindow(app2.Id, "设置 - 语贴", 4000);
                Check("SETTINGS_REOPENS_AFTER_MOVE", settings2 != IntPtr.Zero);
                if (settings2 != IntPtr.Zero)
                {
                    Thread.Sleep(450);
                    SaveShot(settings2, Path.Combine(shotDir, "settings-after-move.png"));
                    ClickRelative(settings2, 515, 416);
                    Thread.Sleep(200);
                    ClickRelative(settings2, 491, 637);
                    Thread.Sleep(800);
                    Check("SETTINGS_CLOSES", WaitForWindow(app2.Id, "设置 - 语贴", 400) == IntPtr.Zero);
                    Check("ROTATE_SETTING_SAVED_OFF",
                        ReadText(Path.Combine(movedDir, "phrases.json")).Contains("\"rotateAfterPaste\":false"));
                }

                // The top-right X must exit the process directly, regardless of tray settings.
                ClickRelative(main, 1078, 59);
                bool exited = app2.WaitForExit(4000);
                Check("CLOSE_X_EXITS_DIRECTLY", exited);
                Console.WriteLine("SETTINGS_SCENARIO_DONE");
            }
            finally
            {
                KillProcess(app2);
            }
        }
        return _failures == 0 ? 0 : 1;
    }

    private static Process StartProcess(string exe, string arguments)
    {
        ProcessStartInfo info = new ProcessStartInfo(exe);
        info.Arguments = arguments;
        info.UseShellExecute = false;
        return Process.Start(info);
    }

    private static void KillProcess(Process process)
    {
        try
        {
            if (process != null && !process.HasExited)
            {
                process.Kill();
                process.WaitForExit(3000);
            }
        }
        catch
        {
        }
    }

    private static IntPtr WaitForMainWindow(Process process, int timeoutMs)
    {
        long deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            process.Refresh();
            if (process.HasExited) return IntPtr.Zero;
            if (process.MainWindowHandle != IntPtr.Zero) return process.MainWindowHandle;
            Thread.Sleep(80);
        }
        return IntPtr.Zero;
    }

    private static bool WaitForVisibility(IntPtr hWnd, bool visible, int timeoutMs)
    {
        long deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            if (IsWindowVisible(hWnd) == visible) return true;
            Thread.Sleep(100);
        }
        return IsWindowVisible(hWnd) == visible;
    }

    private static IntPtr WaitForWindow(int processId, string titlePart, int timeoutMs)
    {
        long deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid != (uint)processId || !IsWindowVisible(hWnd)) return true;
                string title = WindowTitle(hWnd);
                if (title.IndexOf(titlePart, StringComparison.Ordinal) >= 0)
                {
                    found = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            if (found != IntPtr.Zero) return found;
            Thread.Sleep(80);
        }
        return IntPtr.Zero;
    }

    private static string WindowTitle(IntPtr hWnd)
    {
        int length = GetWindowTextLength(hWnd);
        StringBuilder builder = new StringBuilder(length + 1);
        GetWindowText(hWnd, builder, builder.Capacity);
        return builder.ToString();
    }

    private static void ClickRelative(IntPtr hWnd, int x, int y)
    {
        RECT rect;
        if (!GetWindowRect(hWnd, out rect)) throw new Exception("GetWindowRect failed");
        ClickAt(rect.Left + x, rect.Top + y);
    }

    private static void ClickAt(int x, int y)
    {
        SetCursorPos(x, y);
        Thread.Sleep(55);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(45);
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(65);
    }

    private static void SendCombo(bool ctrl, bool alt, bool shift, byte virtualKey)
    {
        if (ctrl) KeyEvent(VK_CONTROL, false);
        if (alt) KeyEvent(VK_MENU, false);
        if (shift) KeyEvent(VK_SHIFT, false);
        KeyEvent(virtualKey, false);
        Thread.Sleep(35);
        KeyEvent(virtualKey, true);
        if (shift) KeyEvent(VK_SHIFT, true);
        if (alt) KeyEvent(VK_MENU, true);
        if (ctrl) KeyEvent(VK_CONTROL, true);
        Thread.Sleep(40);
    }

    private static void KeyEvent(byte virtualKey, bool keyUp)
    {
        byte scan = (byte)MapVirtualKey(virtualKey, 0);
        keybd_event(virtualKey, scan, keyUp ? (uint)KEYEVENTF_KEYUP : 0u, UIntPtr.Zero);
        Thread.Sleep(12);
    }

    private static void SetClipboardText(string text)
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return;
            }
            catch (ExternalException)
            {
                Thread.Sleep(50 + attempt * 20);
            }
        }
        throw new Exception("could not set clipboard");
    }

    private static string GetClipboardText()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                return Clipboard.GetText();
            }
            catch (ExternalException)
            {
                Thread.Sleep(50 + attempt * 20);
            }
        }
        return "";
    }

    private static bool IsTopMost(IntPtr hWnd)
    {
        return (GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
    }

    private static string RectText(IntPtr hWnd)
    {
        RECT rect;
        GetWindowRect(hWnd, out rect);
        return rect.Left + "," + rect.Top + "," + (rect.Right - rect.Left) + "x" + (rect.Bottom - rect.Top);
    }

    private static void SaveShot(IntPtr hWnd, string path)
    {
        RECT rect;
        GetWindowRect(hWnd, out rect);
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
            }
            bitmap.Save(path, ImageFormat.Png);
        }
    }

    private static string ReadText(string path)
    {
        if (!File.Exists(path)) return "";
        try
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }
        catch (IOException)
        {
            return "";
        }
    }

    private static bool TitlesInOrder(string json, params string[] titles)
    {
        int previous = -1;
        foreach (string title in titles)
        {
            string token = "\"title\":\"" + title + "\"";
            int index = json.IndexOf(token, StringComparison.Ordinal);
            if (index < 0 || index <= previous) return false;
            previous = index;
        }
        return true;
    }

    private static bool WaitForStateLength(string path, int expectedLength, int timeoutMs)
    {
        long deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            string text = ReadText(path);
            if (text.Length == expectedLength) return true;
            Thread.Sleep(120);
        }
        return false;
    }

    private static void Check(string name, bool condition)
    {
        if (condition)
        {
            Console.WriteLine("PASS " + name);
        }
        else
        {
            _failures++;
            Console.WriteLine("FAIL " + name);
        }
    }
}
