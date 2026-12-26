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

        [DataMember(Name = "rotateAfterPaste", Order = 5)]
        public bool RotateAfterPaste { get; set; }

        public AppSettings()
        {
            AutoPaste = true;
            MinimizeToTray = true;
            TrayHintShown = false;
            TopMost = true;
            RotateAfterPaste = true;
        }

        [OnDeserializing]
        private void BeforeDeserialization(StreamingContext context)
        {
            AutoPaste = true;
            MinimizeToTray = true;
            TrayHintShown = false;
            TopMost = true;
            RotateAfterPaste = true;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.AutoPaste = AutoPaste;
            copy.MinimizeToTray = MinimizeToTray;
            copy.TrayHintShown = TrayHintShown;
            copy.TopMost = TopMost;
            copy.RotateAfterPaste = RotateAfterPaste;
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

        public static string ValidateTitle(string title)
        {
            // A name is optional; phrases are identified by their content and stable ID.
            return null;
        }

        /// <summary>
        /// Returns the headline and the remaining preview text used by the phrase list.
        /// A named phrase uses its name as the headline. Without a name, the first non-empty
        /// content line becomes the headline so the list never shows a generic placeholder.
        /// </summary>
        public static void GetDisplayTexts(Phrase phrase, out string headline, out string previewSource)
        {
            headline = "";
            previewSource = "";
            if (phrase == null) return;
            string title = (phrase.Title ?? "").Trim();
            if (title.Length > 0)
            {
                headline = LimitText(title, 200);
                previewSource = phrase.Content ?? "";
                return;
            }
            GetContentHeadline(phrase.Content, out headline, out previewSource);
        }

        public static string DisplayName(Phrase phrase)
        {
            string headline;
            string preview;
            GetDisplayTexts(phrase, out headline, out preview);
            return headline;
        }

        private static void GetContentHeadline(string content, out string headline, out string previewSource)
        {
            headline = "";
            previewSource = "";
            if (string.IsNullOrEmpty(content)) return;
            int lineStart = 0;
            while (lineStart < content.Length)
            {
                int lineEnd = lineStart;
                while (lineEnd < content.Length && content[lineEnd] != '\r' && content[lineEnd] != '\n') lineEnd++;
                string line = content.Substring(lineStart, lineEnd - lineStart).Trim();
                if (line.Length > 0)
                {
                    headline = LimitText(line, 200);
                    int restStart = lineEnd;
                    while (restStart < content.Length && (content[restStart] == '\r' || content[restStart] == '\n')) restStart++;
                    int restLength = Math.Min(content.Length - restStart, 1000);
                    if (restLength > 0) previewSource = content.Substring(restStart, restLength);
                    return;
                }
                if (lineEnd >= content.Length) return;
                lineStart = lineEnd;
                while (lineStart < content.Length && (content[lineStart] == '\r' || content[lineStart] == '\n')) lineStart++;
            }
        }

        private static string LimitText(string text, int maxLength)
        {
            if (text.Length <= maxLength) return text;
            return text.Substring(0, maxLength - 1) + "…";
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
                if (hotkey.Equals(phrase.Hotkey)) return DisplayName(phrase);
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
