using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;
using YuTie.UI;

namespace YuTie
{
    /// <summary>
    /// Application lifetime for the tray-resident tool. The main window can be hidden without stopping hotkeys.
    /// </summary>
    internal sealed class YuTieContext : ApplicationContext
    {
        private readonly MainForm _form;

        public YuTieContext(string dataDirectory, string configDirectory)
        {
            DataStore store = new DataStore(dataDirectory);
            _form = new MainForm(store, configDirectory);
            // Create the window handle on the UI thread so a second instance can post a show request.
            IntPtr handle = _form.Handle;
            _form.FormClosed += delegate { ExitThread(); };
        }

        public void StartVisible()
        {
            _form.ShowMain();
        }

        public void PostShow()
        {
            try
            {
                if (_form.IsDisposed) return;
                _form.BeginInvoke(new MethodInvoker(delegate { _form.ShowMain(); }));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string exportIcon = DataStore.GetOptionValue(args, "--export-icon=");
            if (!string.IsNullOrEmpty(exportIcon))
            {
                string fullPath = Path.GetFullPath(exportIcon);
                string parent = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                BrandArt.WriteIconFile(fullPath);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { NativeMethods.SetProcessDPIAware(); }
            catch { }

            string configDirectory = DataStore.ResolveConfigDirectory(args);
            string dataDirectory = DataStore.ResolveDataDirectory(args, configDirectory);
            bool startMinimized = HasFlag(args, "--minimized");
            // The configuration folder is stable even after the user moves phrases.json to a new
            // folder, so a second launch still reaches the already-running instance.
            string instanceKey = ShortHash(configDirectory.ToLowerInvariant());
            string mutexName = @"Local\YuTie.Instance." + instanceKey;
            string eventName = @"Local\YuTie.Show." + instanceKey;

            bool createdNew;
            using (Mutex instanceMutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalExistingInstance(eventName);
                    return 0;
                }
                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName))
                {
                    YuTieContext context = new YuTieContext(dataDirectory, configDirectory);
                    Thread listener = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                if (!showEvent.WaitOne()) break;
                                context.PostShow();
                            }
                            catch (ObjectDisposedException)
                            {
                                break;
                            }
                            catch (InvalidOperationException)
                            {
                                break;
                            }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Start();

                    if (!startMinimized) context.StartVisible();
                    Application.Run(context);
                }
            }
            return 0;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string ShortHash(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < 8; i++) builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }

        private static void SignalExistingInstance(string eventName)
        {
            try
            {
                using (EventWaitHandle existing = EventWaitHandle.OpenExisting(eventName))
                {
                    existing.Set();
                }
            }
            catch
            {
                // The first instance may still be starting or shutting down; nothing else to do.
            }
        }
    }
}
