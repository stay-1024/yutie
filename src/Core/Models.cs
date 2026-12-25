using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace YuTie.Core
{
    [DataContract]
    public sealed class Phrase
    {
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; }

        [DataMember(Name = "title", Order = 2)]
        public string Title { get; set; }

        [DataMember(Name = "content", Order = 3)]
        public string Content { get; set; }

        [DataMember(Name = "hotkey", Order = 4)]
        public HotkeySpec Hotkey { get; set; }

        [DataMember(Name = "accent", Order = 5)]
        public int Accent { get; set; }

        public Phrase Clone()
        {
            Phrase copy = new Phrase();
            copy.Id = Id;
            copy.Title = Title;
            copy.Content = Content;
            copy.Hotkey = Hotkey == null ? null : Hotkey.Clone();
            copy.Accent = Accent;
            return copy;
        }
    }

    [DataContract]
    public sealed class AppSettings
    {
        [DataMember(Name = "autoPaste", Order = 1)]
        public bool AutoPaste { get; set; }

        [DataMember(Name = "minimizeToTray", Order = 2)]
        public bool MinimizeToTray { get; set; }

        [DataMember(Name = "trayHintShown", Order = 3)]
        public bool TrayHintShown { get; set; }

        [DataMember(Name = "topMost", Order = 4)]
        public bool TopMost { get; set; }

        public AppSettings()
        {
            AutoPaste = true;
            MinimizeToTray = true;
            TrayHintShown = false;
            TopMost = true;
        }

        [OnDeserializing]
        private void BeforeDeserialization(StreamingContext context)
        {
            AutoPaste = true;
            MinimizeToTray = true;
            TrayHintShown = false;
            TopMost = true;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.AutoPaste = AutoPaste;
            copy.MinimizeToTray = MinimizeToTray;
            copy.TrayHintShown = TrayHintShown;
            copy.TopMost = TopMost;
            return copy;
        }
    }

    [DataContract]
    public sealed class AppData
    {
        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; }

        [DataMember(Name = "settings", Order = 2)]
        public AppSettings Settings { get; set; }

        [DataMember(Name = "phrases", Order = 3)]
        public List<Phrase> Phrases { get; set; }

        public AppData()
        {
            Version = 1;
            Settings = new AppSettings();
            Phrases = new List<Phrase>();
        }

        public AppData Clone()
        {
            AppData copy = new AppData();
            copy.Version = Version;
            copy.Settings = Settings == null ? new AppSettings() : Settings.Clone();
            copy.Phrases = new List<Phrase>();
            if (Phrases != null)
            {
                foreach (Phrase phrase in Phrases)
                {
                    if (phrase != null) copy.Phrases.Add(phrase.Clone());
                }
            }
            return copy;
        }
    }

    public static class PhraseRules
    {
        public const int AccentCount = 6;
        public const string UnnamedTitle = "未命名短语";

        public static string ValidateTitle(string title)
        {
            // A name is optional; phrases are identified by their content and stable ID.
            return null;
        }

        public static string DisplayTitle(string title)
        {
            return string.IsNullOrWhiteSpace(title) ? UnnamedTitle : title.Trim();
        }

        public static string ValidateContent(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return "请填写短语内容。";
            return null;
        }

        public static string FindDuplicateHotkey(IEnumerable<Phrase> phrases, HotkeySpec hotkey, string excludePhraseId)
        {
            if (hotkey == null || phrases == null) return null;
            foreach (Phrase phrase in phrases)
            {
                if (phrase == null || phrase.Hotkey == null) continue;
                if (excludePhraseId != null && string.Equals(phrase.Id, excludePhraseId, StringComparison.Ordinal)) continue;
                if (hotkey.Equals(phrase.Hotkey)) return DisplayTitle(phrase.Title);
            }
            return null;
        }

        public static int NextAccent(AppData data)
        {
            if (data == null || data.Phrases == null || data.Phrases.Count == 0) return 0;
            // Choose the least-used palette slot so new cards stay varied after deletions.
            int[] counts = new int[AccentCount];
            foreach (Phrase phrase in data.Phrases)
            {
                if (phrase != null && phrase.Accent >= 0 && phrase.Accent < AccentCount) counts[phrase.Accent]++;
            }
            int best = 0;
            for (int i = 1; i < AccentCount; i++)
            {
                if (counts[i] < counts[best]) best = i;
            }
            return best;
        }
    }

    public static class PhraseFactory
    {
        public static List<Phrase> CreateSamples()
        {
            List<Phrase> list = new List<Phrase>();
            list.Add(Sample("问候语", "您好，请问有什么可以帮您？", HotkeySpec.ModControl | HotkeySpec.ModAlt, HotkeySpec.Vk0 + 1, 0));
            list.Add(Sample("稍等回复", "请稍等，我马上为您处理。", HotkeySpec.ModControl | HotkeySpec.ModAlt, HotkeySpec.Vk0 + 2, 1));
            list.Add(Sample("感谢支持", "非常感谢您的支持，祝您工作顺利！", HotkeySpec.ModControl | HotkeySpec.ModAlt, HotkeySpec.Vk0 + 3, 2));
            list.Add(Sample("邮件结尾", "感谢您的来信，期待您的回复！\r\n\r\n此致\r\n敬礼", HotkeySpec.ModControl | HotkeySpec.ModAlt, HotkeySpec.Vk0 + 4, 3));
            return list;
        }

        private static Phrase Sample(string title, string content, int modifiers, int virtualKey, int accent)
        {
            Phrase phrase = new Phrase();
            phrase.Id = Guid.NewGuid().ToString("N");
            phrase.Title = title;
            phrase.Content = content;
            phrase.Hotkey = new HotkeySpec(modifiers, virtualKey);
            phrase.Accent = accent;
            return phrase;
        }
    }
}
