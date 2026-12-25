using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

internal static class UiProbe
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        if (args.Length < 3)
        {
            Console.Error.WriteLine("usage: UiProbe <exe> <dataDir> <pngPath> [--extra-arg=...]");
            return 2;
        }
        string exe = Path.GetFullPath(args[0]);
        string dataDir = Path.GetFullPath(args[1]);
        string pngPath = Path.GetFullPath(args[2]);
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(Path.GetDirectoryName(pngPath));

        ProcessStartInfo start = new ProcessStartInfo(exe);
        start.UseShellExecute = false;
        start.Arguments = "--data-dir=\"" + dataDir + "\"";
        for (int i = 3; i < args.Length; i++) start.Arguments += " " + args[i];
        using (Process process = Process.Start(start))
        {
            try
            {
                IntPtr handle = IntPtr.Zero;
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    Thread.Sleep(125);
                    process.Refresh();
                    if (process.HasExited) break;
                    handle = process.MainWindowHandle;
                    if (handle != IntPtr.Zero) break;
                }
                if (handle == IntPtr.Zero)
                {
                    Console.Error.WriteLine("No main window. HasExited=" + process.HasExited);
                    return 3;
                }
                Thread.Sleep(1600);
                SetForegroundWindow(handle);
                Thread.Sleep(250);
                RECT rect;
                GetWindowRect(handle, out rect);
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
                    }
                    bitmap.Save(pngPath, ImageFormat.Png);
                }
                Console.WriteLine("Captured " + width + "x" + height + " -> " + pngPath);
                return 0;
            }
            finally
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(3000);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
