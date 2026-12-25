using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using YuTie.Core;
using YuTie.Native;

namespace YuTie.Services
{
    public sealed class HotkeyPressedEventArgs : EventArgs
    {
        public string PhraseId { get; private set; }
        public HotkeySpec Hotkey { get; private set; }

        public HotkeyPressedEventArgs(string phraseId, HotkeySpec hotkey)
        {
            PhraseId = phraseId;
            Hotkey = hotkey;
        }
    }

    public sealed class HotkeyFailure
    {
        public string PhraseId { get; private set; }
        public string Title { get; private set; }
        public string Hotkey { get; private set; }
        public string Message { get; private set; }

        public HotkeyFailure(string phraseId, string title, string hotkey, string message)
        {
            PhraseId = phraseId;
            Title = title;
            Hotkey = hotkey;
            Message = message;
        }
    }

    /// <summary>
    /// Owns a hidden message window and registers one native global hotkey per phrase.
    /// All methods must be called on the thread that created this object.
    /// </summary>
    public sealed class HotkeyManager : NativeWindow, IDisposable
    {
        private readonly Dictionary<int, string> _idToPhrase = new Dictionary<int, string>();
        private readonly Dictionary<string, int> _phraseToId = new Dictionary<string, int>();
        private readonly Dictionary<string, HotkeySpec> _active = new Dictionary<string, HotkeySpec>();
        private int _nextId = 1;
        private bool _disposed;

        public event EventHandler<HotkeyPressedEventArgs> HotkeyPressed;

        public HotkeyManager()
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "YuTie.HotkeyWindow";
            CreateHandle(cp);
        }

        public int ActiveCount
        {
            get { return _active.Count; }
        }

        public IntPtr MessageWindowHandle
        {
            get { return Handle; }
        }

        public bool IsActive(string phraseId)
        {
            return phraseId != null && _active.ContainsKey(phraseId);
        }

        public HotkeySpec GetActiveHotkey(string phraseId)
        {
            HotkeySpec spec;
            if (phraseId != null && _active.TryGetValue(phraseId, out spec)) return spec;
            return null;
        }

        /// <summary>
        /// Register a shortcut for a phrase. Returns false and a user-facing reason if Windows rejects it.
        /// </summary>
        public bool TryRegister(string phraseId, HotkeySpec spec, out string error)
        {
            error = null;
            if (_disposed)
            {
                error = "快捷键服务已经关闭。";
                return false;
            }
            if (string.IsNullOrEmpty(phraseId))
            {
                error = "短语标识无效。";
                return false;
            }
            if (spec == null)
            {
                error = "快捷键为空。";
                return false;
            }
            string validation = spec.GetValidationError();
            if (validation != null)
            {
                error = validation;
                return false;
            }

            HotkeySpec existing;
            if (_active.TryGetValue(phraseId, out existing))
            {
                if (existing.Equals(spec)) return true;
                Unregister(phraseId);
            }

            int id = AllocateId();
            int fsModifiers = spec.Modifiers | NativeMethods.MOD_NOREPEAT;
            if (!NativeMethods.RegisterHotKey(Handle, id, fsModifiers, (uint)spec.VirtualKey))
            {
                int code = Marshal.GetLastWin32Error();
                if (code == 1409)
                {
                    error = "这个快捷键已被其他程序占用，请换一个组合。";
                }
                else
                {
                    string reason = new Win32Exception(code).Message;
                    error = "Windows 无法注册这个快捷键（" + reason + "），它可能被系统或其他程序保留，请换一个组合。";
                }
                return false;
            }
            _idToPhrase[id] = phraseId;
            _phraseToId[phraseId] = id;
            _active[phraseId] = spec.Clone();
            return true;
        }

        public bool Unregister(string phraseId)
        {
            if (phraseId == null) return false;
            int id;
            if (!_phraseToId.TryGetValue(phraseId, out id)) return false;
            _phraseToId.Remove(phraseId);
            _active.Remove(phraseId);
            _idToPhrase.Remove(id);
            if (!_disposed && Handle != IntPtr.Zero)
            {
                NativeMethods.UnregisterHotKey(Handle, id);
            }
            return true;
        }

        public void UnregisterAll()
        {
            foreach (KeyValuePair<string, int> pair in new List<KeyValuePair<string, int>>(_phraseToId))
            {
                if (!_disposed && Handle != IntPtr.Zero) NativeMethods.UnregisterHotKey(Handle, pair.Value);
            }
            _phraseToId.Clear();
            _idToPhrase.Clear();
            _active.Clear();
        }

        /// <summary>
        /// Temporarily release every shortcut, e.g. while the user is recording a new combination.
        /// </summary>
        public void SuspendAll()
        {
            UnregisterAll();
        }

        /// <summary>
        /// Reconcile Windows registrations with the saved phrases.
        /// Returns one failure per phrase whose shortcut could not be activated.
        /// </summary>
        public List<HotkeyFailure> ResumeAll(IEnumerable<Phrase> phrases)
        {
            List<Phrase> desired = new List<Phrase>();
            if (phrases != null)
            {
                foreach (Phrase p in phrases)
                {
                    if (p != null && p.Hotkey != null) desired.Add(p);
                }
            }

            // Remove stale registrations (deleted phrases or changed shortcuts).
            List<string> activeIds = new List<string>(_active.Keys);
            foreach (string activeId in activeIds)
            {
                Phrase match = null;
                foreach (Phrase p in desired)
                {
                    if (string.Equals(p.Id, activeId, StringComparison.Ordinal)) { match = p; break; }
                }
                if (match == null || !_active[activeId].Equals(match.Hotkey)) Unregister(activeId);
            }

            List<HotkeyFailure> failures = new List<HotkeyFailure>();
            foreach (Phrase p in desired)
            {
                if (_active.ContainsKey(p.Id)) continue;
                string error;
                if (!TryRegister(p.Id, p.Hotkey, out error))
                {
                    failures.Add(new HotkeyFailure(p.Id, PhraseRules.DisplayName(p), p.Hotkey.ToString(), error));
                }
            }
            return failures;
        }

        private int AllocateId()
        {
            // Application hotkey identifiers must stay in 0x0000..0xBFFF.
            for (int attempt = 0; attempt < 0xBFFF; attempt++)
            {
                if (_nextId > 0xBFFF) _nextId = 1;
                int candidate = _nextId++;
                if (!_idToPhrase.ContainsKey(candidate)) return candidate;
            }
            throw new InvalidOperationException("No hotkey identifiers available.");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                string phraseId;
                if (_idToPhrase.TryGetValue(id, out phraseId))
                {
                    HotkeySpec spec;
                    if (_active.TryGetValue(phraseId, out spec))
                    {
                        EventHandler<HotkeyPressedEventArgs> handler = HotkeyPressed;
                        if (handler != null)
                        {
                            // Copy the spec so a handler can safely edit or delete the phrase.
                            handler(this, new HotkeyPressedEventArgs(phraseId, spec.Clone()));
                        }
                    }
                    return;
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed) return;
            UnregisterAll();
            _disposed = true;
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
