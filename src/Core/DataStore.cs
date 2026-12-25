using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace YuTie.Core
{
    /// <summary>
    /// JSON persistence with an atomic replace and a last-known-good backup.
    /// </summary>
    public sealed class DataStore
    {
        public string DirectoryPath { get; private set; }
        public string FilePath { get; private set; }
        public string BackupPath { get; private set; }
        public AppData Data { get; private set; }
        public string LoadWarning { get; private set; }
        public string RecoveredBackupPath { get; private set; }

        public DataStore(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath)) throw new ArgumentException("directoryPath");
            SetDirectory(directoryPath);
            Data = new AppData();
        }

        /// <summary>
        /// The folder that holds the small data-location pointer when the user moves phrases.json.
        /// It is separate from the phrases folder so its own location never moves with the data.
        /// </summary>
        public static string ResolveConfigDirectory(string[] args)
        {
            string fromArgs = GetOptionValue(args, "--config-dir=");
            if (!string.IsNullOrWhiteSpace(fromArgs)) return NormalizeDirectoryPath(fromArgs);
            string fromEnvironment = Environment.GetEnvironmentVariable("YUTIE_CONFIG_DIR");
            if (!string.IsNullOrWhiteSpace(fromEnvironment)) return NormalizeDirectoryPath(fromEnvironment);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YuTie");
        }

        public static string ResolveDataDirectory(string[] args)
        {
            return ResolveDataDirectory(args, ResolveConfigDirectory(args));
        }

        public static string ResolveDataDirectory(string[] args, string configDirectory)
        {
            string fromArgs = GetOptionValue(args, "--data-dir=");
            if (!string.IsNullOrWhiteSpace(fromArgs)) return NormalizeDirectoryPath(fromArgs);
            string fromEnvironment = Environment.GetEnvironmentVariable("YUTIE_DATA_DIR");
            if (!string.IsNullOrWhiteSpace(fromEnvironment)) return NormalizeDirectoryPath(fromEnvironment);
            string configured = ReadConfiguredDataDirectory(configDirectory);
            if (!string.IsNullOrWhiteSpace(configured)) return configured;
            return NormalizeDirectoryPath(configDirectory);
        }

        public static string NormalizeDirectoryPath(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath)) throw new ArgumentException("保存位置不能为空。", "directoryPath");
            string fullPath = Path.GetFullPath(directoryPath.Trim().Trim('"'));
            string root = Path.GetPathRoot(fullPath);
            int rootLength = string.IsNullOrEmpty(root) ? 0 : root.Length;
            while (fullPath.Length > rootLength
                && (fullPath[fullPath.Length - 1] == Path.DirectorySeparatorChar
                    || fullPath[fullPath.Length - 1] == Path.AltDirectorySeparatorChar))
            {
                fullPath = fullPath.Substring(0, fullPath.Length - 1);
            }
            return fullPath;
        }

        public static string GetLocationPointerPath(string configDirectory)
        {
            return Path.Combine(configDirectory, "data-location.txt");
        }

        public static string ReadConfiguredDataDirectory(string configDirectory)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(configDirectory)) return null;
                string pointerPath = GetLocationPointerPath(configDirectory);
                if (!File.Exists(pointerPath)) return null;
                string text = File.ReadAllText(pointerPath, Encoding.UTF8).Trim();
                if (text.Length == 0) return null;
                return NormalizeDirectoryPath(text);
            }
            catch
            {
                return null;
            }
        }

        public static void SaveConfiguredDataDirectory(string configDirectory, string dataDirectory)
        {
            if (string.IsNullOrWhiteSpace(configDirectory)) throw new ArgumentException("configDirectory");
            string normalized = NormalizeDirectoryPath(dataDirectory);
            Directory.CreateDirectory(configDirectory);
            string pointerPath = GetLocationPointerPath(configDirectory);
            string tempPath = pointerPath + ".tmp";
            File.WriteAllText(tempPath, normalized, new UTF8Encoding(false));
            try
            {
                if (File.Exists(pointerPath))
                {
                    File.Replace(tempPath, pointerPath, pointerPath + ".bak", true);
                }
                else
                {
                    File.Move(tempPath, pointerPath);
                }
            }
            catch (IOException)
            {
                File.Copy(tempPath, pointerPath, true);
                File.Delete(tempPath);
            }
            catch (UnauthorizedAccessException)
            {
                File.Copy(tempPath, pointerPath, true);
                File.Delete(tempPath);
            }
        }

        /// <summary>
        /// Moves the persistence paths only. The caller is responsible for saving the in-memory data
        /// and for restoring the previous directory if that save fails.
        /// </summary>
        public void ChangeDirectory(string directoryPath)
        {
            SetDirectory(directoryPath);
        }

        private void SetDirectory(string directoryPath)
        {
            DirectoryPath = NormalizeDirectoryPath(directoryPath);
            FilePath = Path.Combine(DirectoryPath, "phrases.json");
            BackupPath = FilePath + ".bak";
        }

        public static string GetOptionValue(string[] args, string prefix)
        {
            if (args == null) return null;
            foreach (string arg in args)
            {
                if (arg != null && arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return arg.Substring(prefix.Length);
                }
            }
            return null;
        }

        public AppData Load(bool seedWhenEmpty)
        {
            LoadWarning = null;
            RecoveredBackupPath = null;
            if (!File.Exists(FilePath))
            {
                Data = new AppData();
                if (seedWhenEmpty) Data.Phrases = PhraseFactory.CreateSamples();
                try
                {
                    Save();
                }
                catch (Exception ex)
                {
                    LoadWarning = "暂时无法保存数据：" + ex.Message;
                }
                return Data;
            }

            string primaryError;
            AppData loaded = TryRead(FilePath, out primaryError);
            if (loaded != null)
            {
                Data = loaded;
                return Data;
            }

            string backupError = null;
            if (File.Exists(BackupPath))
            {
                AppData backup = TryRead(BackupPath, out backupError);
                if (backup != null)
                {
                    Data = backup;
                    try
                    {
                        string corruptCopy = MakeCorruptCopyPath();
                        File.Copy(FilePath, corruptCopy, false);
                        // Remove the unreadable primary first so Save cannot rotate it over the good backup.
                        File.Delete(FilePath);
                        RecoveredBackupPath = BackupPath;
                        Save();
                    }
                    catch
                    {
                        // Recovery already succeeded in memory; a read-only disk must not lose data.
                    }
                    LoadWarning = "检测到短语数据文件异常，已自动从最近一次备份恢复。";
                    return Data;
                }
            }

            // Preserve the unreadable file for manual recovery instead of silently overwriting it.
            string preserved = MakeCorruptCopyPath();
            try
            {
                File.Copy(FilePath, preserved, false);
            }
            catch
            {
                preserved = null;
            }
            Data = new AppData();
            LoadWarning = "短语数据文件无法读取，已保留原文件并重新开始。" + (preserved == null ? "" : "原文件副本：" + preserved);
            return Data;
        }

        public void Save()
        {
            Save(Data);
        }

        /// <summary>
        /// Restores a previously cloned snapshot after a failed save, without touching disk.
        /// </summary>
        public void Restore(AppData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            Data = data;
        }

        public void Save(AppData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            Normalize(data);
            Directory.CreateDirectory(DirectoryPath);
            byte[] json;
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppData));
            using (MemoryStream stream = new MemoryStream())
            {
                serializer.WriteObject(stream, data);
                json = stream.ToArray();
            }

            string tempPath = FilePath + ".tmp";
            File.WriteAllBytes(tempPath, json);
            if (File.Exists(FilePath))
            {
                try
                {
                    File.Replace(tempPath, FilePath, BackupPath, true);
                }
                catch (IOException)
                {
                    File.Copy(tempPath, FilePath, true);
                    File.Delete(tempPath);
                }
                catch (UnauthorizedAccessException)
                {
                    File.Copy(tempPath, FilePath, true);
                    File.Delete(tempPath);
                }
            }
            else
            {
                File.Move(tempPath, FilePath);
            }
            Data = data;
        }

        private AppData TryRead(string path, out string error)
        {
            error = null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0) throw new InvalidDataException("文件为空");
                DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(AppData));
                AppData parsed;
                using (MemoryStream stream = new MemoryStream(bytes))
                {
                    parsed = serializer.ReadObject(stream) as AppData;
                }
                if (parsed == null) throw new InvalidDataException("数据格式无效");
                Normalize(parsed);
                return parsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        private static void Normalize(AppData data)
        {
            if (data.Version <= 0) data.Version = 1;
            if (data.Settings == null) data.Settings = new AppSettings();
            if (data.Phrases == null) data.Phrases = new System.Collections.Generic.List<Phrase>();
            for (int i = data.Phrases.Count - 1; i >= 0; i--)
            {
                Phrase phrase = data.Phrases[i];
                if (phrase == null)
                {
                    data.Phrases.RemoveAt(i);
                    continue;
                }
                if (string.IsNullOrWhiteSpace(phrase.Id)) phrase.Id = Guid.NewGuid().ToString("N");
                if (phrase.Title == null) phrase.Title = "";
                if (phrase.Content == null) phrase.Content = "";
                if (phrase.Accent < 0 || phrase.Accent >= PhraseRules.AccentCount) phrase.Accent = 0;
                if (phrase.Hotkey != null && (phrase.Hotkey.IsEmpty || phrase.Hotkey.GetValidationError() != null))
                {
                    phrase.Hotkey = null;
                }
            }
        }

        private string MakeCorruptCopyPath()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string candidate = FilePath + ".corrupt-" + stamp;
            int suffix = 1;
            while (File.Exists(candidate))
            {
                candidate = FilePath + ".corrupt-" + stamp + "-" + suffix.ToString();
                suffix++;
            }
            return candidate;
        }
    }
}
