using System;
using System.Diagnostics;
using System.Text;
using YuTie.Native;

namespace YuTie.Services
{
    /// <summary>
    /// Remembers the last foreground window that belongs to another process. Clicking a phrase
    /// activates the tool itself, so without this tracker the chat window that was just in use
    /// would be lost.
    /// </summary>
    public sealed class ForegroundTracker : IDisposable
    {
        private static readonly string[] ShellWindowClasses =
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow", "MultitaskingViewFrame"
        };

        private readonly NativeMethods.WinEventDelegate _callback;
        private IntPtr _hook;
        private IntPtr _lastExternalWindow;
        private bool _disposed;

        public ForegroundTracker()
        {
            _callback = OnForegroundChanged;
            _hook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _callback,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);
            Remember(NativeMethods.GetForegroundWindow());
        }

        public IntPtr LastExternalWindow
        {
            get { return _lastExternalWindow; }
        }

        /// <summary>
        /// Records a candidate foreground window if it is a usable, visible window from another
        /// process. Shell surfaces such as the taskbar and Start menu are deliberately ignored.
        /// </summary>
        public void Remember(IntPtr hwnd)
        {
            if (_disposed || hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd))
            {
                return;
            }
            if (IsOwnProcessWindow(hwnd)) return;

            IntPtr root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
            if (root != IntPtr.Zero) hwnd = root;

            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0
                || (exStyle & NativeMethods.WS_EX_NOACTIVATE) != 0)
            {
                return;
            }

            StringBuilder className = new StringBuilder(128);
            if (NativeMethods.GetClassName(hwnd, className, className.Capacity) > 0)
            {
                string classText = className.ToString();
                for (int i = 0; i < ShellWindowClasses.Length; i++)
                {
                    if (string.Equals(classText, ShellWindowClasses[i], StringComparison.Ordinal))
                    {
                        return;
                    }
                }
            }
            _lastExternalWindow = hwnd;
        }

        public bool IsUsableTarget(IntPtr hwnd)
        {
            return hwnd != IntPtr.Zero && NativeMethods.IsWindow(hwnd) && NativeMethods.IsWindowVisible(hwnd)
                && !IsOwnProcessWindow(hwnd);
        }

        public static bool IsOwnProcessWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            uint processId;
            NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
            return processId != 0 && processId == (uint)Process.GetCurrentProcess().Id;
        }

        private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr hwnd, int idObject,
            int idChild, uint eventThread, uint eventTime)
        {
            if (_disposed || idObject != 0 || idChild != 0) return;
            try
            {
                Remember(hwnd);
            }
            catch
            {
                // A WinEvent callback must never let an exception unwind into user32.
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_hook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
            }
            GC.KeepAlive(_callback);
        }
    }
}
