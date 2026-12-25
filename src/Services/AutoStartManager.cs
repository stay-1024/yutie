using System;
using System.IO;
using Microsoft.Win32;

namespace YuTie.Services
{
    public static class AutoStartManager
    {
        public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "YuTie";

        public static string BuildCommand(string executablePath)
        {
            return "\"" + executablePath + "\" --minimized";
        }

        public static string BuildCommandForCurrentProcess()
        {
            string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
            return BuildCommand(path);
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object value = key.GetValue(ValueName);
                    return value is string && !string.IsNullOrWhiteSpace((string)value);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Refreshes the registered command if autostart is enabled and the executable moved.
        /// </summary>
        public static void RefreshPathIfEnabled()
        {
            try
            {
                string expected = BuildCommandForCurrentProcess();
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    string current = key.GetValue(ValueName) as string;
                    if (current != null && current.Length > 0 && !string.Equals(current, expected, StringComparison.OrdinalIgnoreCase))
                    {
                        key.SetValue(ValueName, expected, RegistryValueKind.String);
                    }
                }
            }
            catch
            {
                // Autostart is optional; a registry policy must never prevent the app from running.
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) throw new InvalidOperationException("无法打开当前用户的启动项。");
                if (enabled)
                {
                    string command = BuildCommandForCurrentProcess();
                    FileInfo file = new FileInfo(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    if (!file.Exists) throw new FileNotFoundException("找不到语贴程序文件。", file.FullName);
                    key.SetValue(ValueName, command, RegistryValueKind.String);
                }
                else
                {
                    if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
