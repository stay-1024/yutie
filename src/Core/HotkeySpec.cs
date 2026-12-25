using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace YuTie.Core
{
    /// <summary>
    /// A keyboard shortcut stored as Win32 modifier flags and a virtual-key code.
    /// Kept free of UI dependencies so it can be persisted and tested directly.
    /// </summary>
    [DataContract]
    public sealed class HotkeySpec : IEquatable<HotkeySpec>
    {
        public const int ModAlt = 0x0001;
        public const int ModControl = 0x0002;
        public const int ModShift = 0x0004;
        public const int ModWindows = 0x0008;
        public const int SupportedModifiers = ModAlt | ModControl | ModShift | ModWindows;

        // Virtual-key codes used by the recorder and display formatter.
        public const int VkBack = 0x08;
        public const int VkTab = 0x09;
        public const int VkReturn = 0x0D;
        public const int VkEscape = 0x1B;
        public const int VkSpace = 0x20;
        public const int VkPrior = 0x21;
        public const int VkNext = 0x22;
        public const int VkEnd = 0x23;
        public const int VkHome = 0x24;
        public const int VkLeft = 0x25;
        public const int VkUp = 0x26;
        public const int VkRight = 0x27;
        public const int VkDown = 0x28;
        public const int VkInsert = 0x2D;
        public const int VkDelete = 0x2E;
        public const int Vk0 = 0x30;
        public const int VkA = 0x41;
        public const int VkLWin = 0x5B;
        public const int VkRWin = 0x5C;
        public const int VkNumPad0 = 0x60;
        public const int VkMultiply = 0x6A;
        public const int VkAdd = 0x6B;
        public const int VkSubtract = 0x6D;
        public const int VkDecimal = 0x6E;
        public const int VkDivide = 0x6F;
        public const int VkF1 = 0x70;
        public const int VkF12 = 0x7B;
        public const int VkOem1 = 0xBA;
        public const int VkOemPlus = 0xBB;
        public const int VkOemComma = 0xBC;
        public const int VkOemMinus = 0xBD;
        public const int VkOemPeriod = 0xBE;
        public const int VkOem2 = 0xBF;
        public const int VkOem3 = 0xC0;
        public const int VkOem4 = 0xDB;
        public const int VkOem5 = 0xDC;
        public const int VkOem6 = 0xDD;
        public const int VkOem7 = 0xDE;
        public const int VkOem102 = 0xE2;

        [DataMember(Name = "modifiers", Order = 1)]
        public int Modifiers { get; set; }

        [DataMember(Name = "virtualKey", Order = 2)]
        public int VirtualKey { get; set; }

        public HotkeySpec()
        {
        }

        public HotkeySpec(int modifiers, int virtualKey)
        {
            Modifiers = modifiers & SupportedModifiers;
            VirtualKey = virtualKey;
        }

        public bool IsEmpty
        {
            get { return VirtualKey == 0 && Modifiers == 0; }
        }

        public static bool IsModifierKey(int virtualKey)
        {
            return virtualKey == 0x10 || virtualKey == 0x11 || virtualKey == 0x12
                || virtualKey == 0x5B || virtualKey == 0x5C
                || virtualKey == 0xA0 || virtualKey == 0xA1
                || virtualKey == 0xA2 || virtualKey == 0xA3
                || virtualKey == 0xA4 || virtualKey == 0xA5;
        }

        public static bool IsFunctionKey(int virtualKey)
        {
            return virtualKey >= VkF1 && virtualKey <= 0x87;
        }

        /// <summary>
        /// Returns a Chinese validation message, or null when this is a safe, registrable shortcut.
        /// </summary>
        public string GetValidationError()
        {
            if (VirtualKey == 0)
            {
                return "请按下一个非修饰键，例如字母、数字或 F1–F12。";
            }
            if (IsModifierKey(VirtualKey))
            {
                return "还需要按下一个非修饰键，例如字母、数字或 F1–F12。";
            }
            if (GetKeyName(VirtualKey) == null)
            {
                return "暂不支持这个按键，请换用字母、数字、F1–F12 或常用符号键。";
            }
            bool hasPrimaryModifier = (Modifiers & (ModControl | ModAlt | ModWindows)) != 0;
            if (!hasPrimaryModifier && !IsFunctionKey(VirtualKey))
            {
                return "请同时按住 Ctrl、Alt 或 Win 键；F1–F12 可以单独使用。";
            }
            if ((Modifiers & ~SupportedModifiers) != 0)
            {
                return "包含不支持的修饰键。";
            }
            return null;
        }

        /// <summary>
        /// Display tokens in the order used on keycaps, e.g. ["Ctrl", "Alt", "1"].
        /// </summary>
        public IList<string> GetDisplayParts()
        {
            List<string> parts = new List<string>();
            if ((Modifiers & ModControl) != 0) parts.Add("Ctrl");
            if ((Modifiers & ModAlt) != 0) parts.Add("Alt");
            if ((Modifiers & ModShift) != 0) parts.Add("Shift");
            if ((Modifiers & ModWindows) != 0) parts.Add("Win");
            string key = GetKeyName(VirtualKey);
            if (key != null) parts.Add(key);
            return parts;
        }

        public override string ToString()
        {
            return string.Join(" + ", GetDisplayParts().ToArray());
        }

        public static string GetKeyName(int virtualKey)
        {
            if (virtualKey >= VkA && virtualKey <= VkA + 25)
            {
                return ((char)('A' + (virtualKey - VkA))).ToString();
            }
            if (virtualKey >= Vk0 && virtualKey <= Vk0 + 9)
            {
                return ((char)('0' + (virtualKey - Vk0))).ToString();
            }
            if (virtualKey >= VkF1 && virtualKey <= VkF12)
            {
                return "F" + (virtualKey - VkF1 + 1).ToString();
            }
            if (virtualKey >= VkNumPad0 && virtualKey <= VkNumPad0 + 9)
            {
                return "Num " + (virtualKey - VkNumPad0).ToString();
            }
            switch (virtualKey)
            {
                case VkBack: return "Backspace";
                case VkTab: return "Tab";
                case VkReturn: return "Enter";
                case VkSpace: return "Space";
                case VkPrior: return "Page Up";
                case VkNext: return "Page Down";
                case VkEnd: return "End";
                case VkHome: return "Home";
                case VkLeft: return "Left";
                case VkUp: return "Up";
                case VkRight: return "Right";
                case VkDown: return "Down";
                case VkInsert: return "Insert";
                case VkDelete: return "Delete";
                case VkMultiply: return "Num *";
                case VkAdd: return "Num +";
                case VkSubtract: return "Num -";
                case VkDecimal: return "Num .";
                case VkDivide: return "Num /";
                case VkOem1: return ";";
                case VkOemPlus: return "=";
                case VkOemComma: return ",";
                case VkOemMinus: return "-";
                case VkOemPeriod: return ".";
                case VkOem2: return "/";
                case VkOem3: return "`";
                case VkOem4: return "[";
                case VkOem5: return "\\";
                case VkOem6: return "]";
                case VkOem7: return "'";
                case VkOem102: return "\\";
                default: return null;
            }
        }

        public bool Equals(HotkeySpec other)
        {
            return other != null && Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as HotkeySpec);
        }

        public override int GetHashCode()
        {
            return unchecked((Modifiers * 397) ^ VirtualKey);
        }

        public HotkeySpec Clone()
        {
            return new HotkeySpec(Modifiers, VirtualKey);
        }
    }
}
