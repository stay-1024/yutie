using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using YuTie.Core;

internal static class CoreTests
{
    private static int _failures;

    private static int Main(string[] args)
    {
        string root = Path.Combine(Path.GetTempPath(), "YuTie.CoreTests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            TestLimits(root);
            TestHotkeyRules();
            TestOptionalName(root);
            TestLocationResolution(root);
            TestOrderRoundTrip(root);
            TestLegacyTopMostDefault(root);
            TestBackupRecovery(root);
            TestSeededFirstRun(root);
            if (args.Length > 0)
            {
                string target = Path.GetFullPath(args[0]);
                if (Directory.Exists(target)) Directory.Delete(target, true);
                CopyDirectory(Path.Combine(root, "many"), target);
                Console.WriteLine("STRESS_DATA_COPIED=" + target);
            }
        }
        catch (Exception ex)
        {
            _failures++;
            Console.WriteLine("FAIL unexpected exception: " + ex);
        }
        finally
        {
            try { Directory.Delete(root, true); } catch { }
        }
        Console.WriteLine(_failures == 0 ? "CORE_TESTS_OK" : "CORE_TESTS_FAILED=" + _failures);
        return _failures == 0 ? 0 : 1;
    }

    private static void TestLimits(string root)
    {
        string dir = Path.Combine(root, "many");
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 2000; i++)
        {
            builder.Append("第").Append(i.ToString("D4")).Append("行：欢迎使用语贴，长度不设上限！🙂 ABC abc 12345\r\n");
        }
        string hugeContent = builder.ToString();
        string hugeTitle = new string('题', 5000);
        Check("VALIDATE_HUGE_CONTENT", PhraseRules.ValidateContent(hugeContent) == null);
        Check("VALIDATE_HUGE_TITLE", PhraseRules.ValidateTitle(hugeTitle) == null);
        Check("HUGE_CONTENT_EXCEEDS_TEN_THOUSAND", hugeContent.Length > 10000);

        DataStore store = new DataStore(dir);
        store.Load(false);
        store.Data.Settings.TopMost = false;
        Phrase longPhrase = new Phrase();
        longPhrase.Id = "long-phrase";
        longPhrase.Title = hugeTitle;
        longPhrase.Content = hugeContent;
        longPhrase.Accent = 2;
        store.Data.Phrases.Add(longPhrase);
        for (int i = 0; i < 1499; i++)
        {
            Phrase p = new Phrase();
            p.Id = "bulk-" + i.ToString();
            p.Title = "批量短语 " + i.ToString();
            p.Content = "批量测试内容 " + i.ToString();
            p.Accent = i % PhraseRules.AccentCount;
            store.Data.Phrases.Add(p);
        }
        store.Save();

        DataStore loadedStore = new DataStore(dir);
        AppData loaded = loadedStore.Load(false);
        Check("PHRASE_COUNT_NO_UI_LIMIT", loaded.Phrases.Count == 1500);
        Check("PHRASE_LARGE_CONTENT_ROUND_TRIP", loaded.Phrases[0].Content == hugeContent);
        Check("PHRASE_LARGE_TITLE_ROUND_TRIP", loaded.Phrases[0].Title == hugeTitle);
        Check("TOP_MOST_FALSE_PERSISTS", loaded.Settings.TopMost == false);
        Check("LOAD_HAS_NO_WARNING", loadedStore.LoadWarning == null);
        Console.WriteLine("PERSISTED chars=" + hugeContent.Length + " phrases=" + loaded.Phrases.Count
            + " jsonBytes=" + new FileInfo(loadedStore.FilePath).Length);
    }

    private static void TestHotkeyRules()
    {
        HotkeySpec valid = new HotkeySpec(HotkeySpec.ModControl | HotkeySpec.ModAlt, HotkeySpec.VkA);
        Check("HOTKEY_VALID_COMBINATION", valid.GetValidationError() == null);
        Check("HOTKEY_DISPLAY_ORDER", valid.ToString() == "Ctrl + Alt + A");
        Check("HOTKEY_FUNCTION_KEY_ALONE", new HotkeySpec(0, HotkeySpec.VkF1).GetValidationError() == null);
        Check("HOTKEY_BARE_LETTER_VALID", new HotkeySpec(0, HotkeySpec.VkA).GetValidationError() == null);
        Check("HOTKEY_BARE_DIGIT_VALID", new HotkeySpec(0, HotkeySpec.Vk0 + 7).GetValidationError() == null);
        Check("HOTKEY_BARE_PUNCTUATION_VALID", new HotkeySpec(0, HotkeySpec.VkOem1).GetValidationError() == null);
        Check("HOTKEY_BARE_NAVIGATION_VALID", new HotkeySpec(0, HotkeySpec.VkLeft).GetValidationError() == null);
        Check("HOTKEY_BARE_ESCAPE_VALID", new HotkeySpec(0, HotkeySpec.VkEscape).GetValidationError() == null);
        Check("HOTKEY_BARE_TAB_VALID", new HotkeySpec(0, HotkeySpec.VkTab).GetValidationError() == null);
        Check("HOTKEY_BARE_SPACE_VALID", new HotkeySpec(0, HotkeySpec.VkSpace).GetValidationError() == null);
        Check("HOTKEY_BARE_PRINT_SCREEN_VALID", new HotkeySpec(0, HotkeySpec.VkSnapshot).GetValidationError() == null);
        Check("HOTKEY_F13_TO_F24_VALID", new HotkeySpec(0, HotkeySpec.VkF24).GetValidationError() == null
            && HotkeySpec.GetKeyName(HotkeySpec.VkF24) == "F24");
        Check("HOTKEY_MEDIA_KEY_VALID", new HotkeySpec(0, HotkeySpec.VkMediaPlayPause).GetValidationError() == null);
        Check("HOTKEY_SHIFT_LETTER_VALID", new HotkeySpec(HotkeySpec.ModShift, HotkeySpec.VkA).GetValidationError() == null);
        Check("HOTKEY_MODIFIER_ONLY_REJECTED", new HotkeySpec(0, 0x10).GetValidationError() != null);
        Check("HOTKEY_MODIFIER_WITHOUT_KEY_REJECTED", new HotkeySpec(HotkeySpec.ModControl, 0).GetValidationError() != null);
        Check("HOTKEY_UNKNOWN_KEY_REJECTED", new HotkeySpec(HotkeySpec.ModControl, 0xFF).GetValidationError() != null);
        Check("HOTKEY_SHIFT_FUNCTION_KEY_VALID", new HotkeySpec(HotkeySpec.ModShift, HotkeySpec.VkF12).GetValidationError() == null);
        Check("HOTKEY_BARE_KEY_DISPLAY", new HotkeySpec(0, HotkeySpec.VkEscape).ToString() == "Escape"
            && new HotkeySpec(0, HotkeySpec.VkMediaPlayPause).ToString() == "Media Play/Pause");
        Check("HOTKEY_EQUALS_AND_HASH", valid.Equals(valid.Clone()) && valid.GetHashCode() == valid.Clone().GetHashCode());

        List<Phrase> phrases = new List<Phrase>();
        Phrase a = new Phrase();
        a.Id = "a";
        a.Title = "第一条";
        a.Hotkey = valid;
        phrases.Add(a);
        Phrase b = new Phrase();
        b.Id = "b";
        b.Title = "第二条";
        b.Hotkey = valid.Clone();
        phrases.Add(b);
        Check("HOTKEY_DUPLICATE_DETECTED", PhraseRules.FindDuplicateHotkey(phrases, valid, "b") == "第一条");
        Check("HOTKEY_SELF_NOT_DUPLICATE", PhraseRules.FindDuplicateHotkey(phrases, valid, "a") == "第二条");
        b.Title = "";
        b.Content = "第二条短语的正文";
        Check("HOTKEY_DUPLICATE_UNTITLED_CONTENT_FALLBACK", PhraseRules.FindDuplicateHotkey(phrases, valid, "a") == "第二条短语的正文");
    }

    private static void TestOptionalName(string root)
    {
        Check("EMPTY_TITLE_VALID", PhraseRules.ValidateTitle("") == null);
        Check("WHITESPACE_TITLE_VALID", PhraseRules.ValidateTitle("   ") == null);
        Phrase untitled = new Phrase();
        untitled.Title = "";
        untitled.Content = "第一行正文\r\n第二行正文";
        string headline;
        string preview;
        PhraseRules.GetDisplayTexts(untitled, out headline, out preview);
        Check("UNTITLED_USES_CONTENT_HEADLINE", headline == "第一行正文");
        Check("UNTITLED_PREVIEW_USES_REMAINING_LINES", preview == "第二行正文");
        untitled.Title = "   ";
        PhraseRules.GetDisplayTexts(untitled, out headline, out preview);
        Check("WHITESPACE_TITLE_USES_CONTENT_HEADLINE", headline == "第一行正文");
        untitled.Title = "  正常名称  ";
        PhraseRules.GetDisplayTexts(untitled, out headline, out preview);
        Check("TITLE_TRIM_FOR_DISPLAY", headline == "正常名称" && preview == "第一行正文\r\n第二行正文");
        Phrase blankLeadingLines = new Phrase();
        blankLeadingLines.Title = "";
        blankLeadingLines.Content = "\r\n  \r\n  第一行  \r\n\r\n第二行";
        PhraseRules.GetDisplayTexts(blankLeadingLines, out headline, out preview);
        Check("UNTITLED_SKIPS_BLANK_LEADING_LINES", headline == "第一行" && preview == "第二行");
        Phrase singleLine = new Phrase();
        singleLine.Title = "";
        singleLine.Content = "单行正文";
        PhraseRules.GetDisplayTexts(singleLine, out headline, out preview);
        Check("UNTITLED_SINGLE_LINE_HAS_NO_DUPLICATE_PREVIEW", headline == "单行正文" && preview == "");

        string dir = Path.Combine(root, "optional-name");
        DataStore store = new DataStore(dir);
        store.Load(false);
        Phrase unnamed = Make("unnamed", "不需要名称也能保存的短语");
        unnamed.Title = "";
        unnamed.Hotkey = new HotkeySpec(0, HotkeySpec.VkA);
        store.Data.Phrases.Add(unnamed);
        store.Save();
        DataStore reloaded = new DataStore(dir);
        AppData data = reloaded.Load(false);
        Check("UNNAMED_PHRASE_ROUND_TRIP", data.Phrases.Count == 1 && data.Phrases[0].Title == ""
            && data.Phrases[0].Content == unnamed.Content);
        Check("UNTITLED_ROUND_TRIP_DISPLAY", PhraseRules.DisplayName(data.Phrases[0]) == "不需要名称也能保存的短语");
        Check("BARE_KEY_HOTKEY_ROUND_TRIP", data.Phrases[0].Hotkey != null
            && data.Phrases[0].Hotkey.Modifiers == 0
            && data.Phrases[0].Hotkey.VirtualKey == HotkeySpec.VkA);
    }

    private static void TestLegacyTopMostDefault(string root)
    {
        string dir = Path.Combine(root, "legacy");
        Directory.CreateDirectory(dir);
        string legacy = "{\"version\":1,\"settings\":{\"autoPaste\":true,\"minimizeToTray\":true,\"trayHintShown\":false},\"phrases\":[]}";
        File.WriteAllText(Path.Combine(dir, "phrases.json"), legacy, new UTF8Encoding(false));
        DataStore store = new DataStore(dir);
        store.Load(false);
        Check("MISSING_TOP_MOST_DEFAULTS_ON", store.Data.Settings.TopMost == true);
        Check("MISSING_ROTATE_SETTING_DEFAULTS_ON", store.Data.Settings.RotateAfterPaste == true);
        store.Data.Settings.TopMost = false;
        store.Save();
        DataStore reloaded = new DataStore(dir);
        reloaded.Load(false);
        Check("EXPLICIT_TOP_MOST_FALSE_SURVIVES", reloaded.Data.Settings.TopMost == false);
        Check("ROTATE_SETTING_SURVIVES_ROUND_TRIP", reloaded.Data.Settings.RotateAfterPaste == true);
    }

    private static void TestOrderRoundTrip(string root)
    {
        string dir = Path.Combine(root, "order");
        DataStore store = new DataStore(dir);
        store.Load(false);
        store.Data.Phrases.Add(Make("one", "第一条"));
        store.Data.Phrases.Add(Make("two", "第二条"));
        store.Data.Phrases.Add(Make("three", "第三条"));
        store.Save();
        Phrase moved = store.Data.Phrases[2];
        store.Data.Phrases.RemoveAt(2);
        store.Data.Phrases.Insert(0, moved);
        store.Data.Settings.RotateAfterPaste = false;
        store.Save();
        DataStore reloaded = new DataStore(dir);
        AppData data = reloaded.Load(false);
        Check("PHRASE_ORDER_SURVIVES_ROUND_TRIP",
            data.Phrases.Count == 3 && data.Phrases[0].Id == "three"
            && data.Phrases[1].Id == "one" && data.Phrases[2].Id == "two");
        Check("ROTATE_SETTING_FALSE_SURVIVES_ROUND_TRIP", data.Settings.RotateAfterPaste == false);
    }

    private static void TestLocationResolution(string root)
    {
        string configDir = Path.Combine(root, "location-config");
        string dataDirA = Path.Combine(root, "location-data-a");
        string dataDirB = Path.Combine(root, "location-data-b");
        string[] noArgs = new string[0];

        Check("CONFIG_DIR_FROM_ARGUMENT",
            string.Equals(DataStore.ResolveConfigDirectory(new[] { "--config-dir=" + configDir }),
                DataStore.NormalizeDirectoryPath(configDir), StringComparison.OrdinalIgnoreCase));
        Check("LOCATION_DEFAULT_IS_CONFIG_DIR",
            string.Equals(DataStore.ResolveDataDirectory(noArgs, configDir),
                DataStore.NormalizeDirectoryPath(configDir), StringComparison.OrdinalIgnoreCase));

        DataStore.SaveConfiguredDataDirectory(configDir, dataDirA);
        Check("LOCATION_POINTER_FILE_EXISTS", File.Exists(DataStore.GetLocationPointerPath(configDir)));
        Check("LOCATION_POINTER_READ",
            string.Equals(DataStore.ResolveDataDirectory(noArgs, configDir),
                DataStore.NormalizeDirectoryPath(dataDirA), StringComparison.OrdinalIgnoreCase));
        DataStore.SaveConfiguredDataDirectory(configDir, dataDirB);
        Check("LOCATION_POINTER_CAN_UPDATE_TWICE",
            string.Equals(DataStore.ResolveDataDirectory(noArgs, configDir),
                DataStore.NormalizeDirectoryPath(dataDirB), StringComparison.OrdinalIgnoreCase));
        DataStore.SaveConfiguredDataDirectory(configDir, dataDirA);
        Check("LOCATION_POINTER_CAN_REVERT",
            string.Equals(DataStore.ResolveDataDirectory(noArgs, configDir),
                DataStore.NormalizeDirectoryPath(dataDirA), StringComparison.OrdinalIgnoreCase));
        Check("LOCATION_EXPLICIT_DATA_OVERRIDES_POINTER",
            string.Equals(DataStore.ResolveDataDirectory(new[] { "--data-dir=" + dataDirB }, configDir),
                DataStore.NormalizeDirectoryPath(dataDirB), StringComparison.OrdinalIgnoreCase));

        DataStore store = new DataStore(dataDirA);
        store.Load(false);
        store.Data.Phrases.Add(Make("moved", "切换保存位置后仍然存在的短语"));
        store.Save();
        store.ChangeDirectory(dataDirB);
        store.Save();
        DataStore moved = new DataStore(dataDirB);
        AppData movedData = moved.Load(false);
        Check("CHANGE_DIRECTORY_WRITES_NEW_LOCATION",
            movedData.Phrases.Count == 1 && movedData.Phrases[0].Id == "moved");
        Check("CHANGE_DIRECTORY_KEEPS_OLD_FILE", File.Exists(Path.Combine(dataDirA, "phrases.json")));
        Check("CHANGE_DIRECTORY_UPDATES_PATHS",
            string.Equals(store.DirectoryPath, DataStore.NormalizeDirectoryPath(dataDirB), StringComparison.OrdinalIgnoreCase)
            && string.Equals(store.FilePath, Path.Combine(DataStore.NormalizeDirectoryPath(dataDirB), "phrases.json"), StringComparison.OrdinalIgnoreCase));
    }

    private static void TestBackupRecovery(string root)
    {
        string dir = Path.Combine(root, "recovery");
        DataStore store = new DataStore(dir);
        store.Load(false);
        Phrase first = Make("first", "可恢复的短语");
        store.Data.Phrases.Add(first);
        store.Save();
        Phrase second = Make("second", "第二次保存");
        store.Data.Phrases.Add(second);
        store.Save();
        Check("BACKUP_EXISTS", File.Exists(store.BackupPath));
        File.WriteAllText(store.FilePath, "{ this is not valid json", Encoding.UTF8);
        DataStore recovered = new DataStore(dir);
        AppData data = recovered.Load(false);
        Check("RECOVERY_LOADS_BACKUP", data.Phrases.Count == 1 && data.Phrases[0].Id == "first");
        Check("RECOVERY_REPORTS_WARNING", !string.IsNullOrEmpty(recovered.LoadWarning));
        Check("RECOVERY_KEEPS_CORRUPT_COPY", File.Exists(store.FilePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
    }

    private static void TestSeededFirstRun(string root)
    {
        string dir = Path.Combine(root, "seeded");
        DataStore store = new DataStore(dir);
        AppData data = store.Load(true);
        Check("FIRST_RUN_SEEDS_SAMPLES", data.Phrases.Count == 4);
        Check("FIRST_RUN_TOP_MOST_ON", data.Settings.TopMost == true);
        Check("FIRST_RUN_WRITES_JSON", File.Exists(store.FilePath));
        AppData clone = data.Clone();
        clone.Settings.TopMost = false;
        clone.Settings.RotateAfterPaste = false;
        Check("CLONE_IS_INDEPENDENT", data.Settings.TopMost == true && clone.Settings.TopMost == false
            && data.Settings.RotateAfterPaste == true && clone.Settings.RotateAfterPaste == false);
        Check("ROTATE_SETTING_DEFAULTS_ON", data.Settings.RotateAfterPaste == true);
    }

    private static Phrase Make(string id, string content)
    {
        Phrase p = new Phrase();
        p.Id = id;
        p.Title = id;
        p.Content = content;
        return p;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (string directory in Directory.GetDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }

    private static void Check(string name, bool condition)
    {
        if (condition) Console.WriteLine("PASS " + name);
        else
        {
            _failures++;
            Console.WriteLine("FAIL " + name);
        }
    }
}
