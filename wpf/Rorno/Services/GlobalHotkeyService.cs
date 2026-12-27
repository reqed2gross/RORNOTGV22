using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Rorno.Services
{
    /// <summary>
    /// Win32 RegisterHotKey wrapper bound to an HwndSource so global hotkeys work
    /// even when the main window is hidden in the system tray.
    /// </summary>
    public sealed class GlobalHotkeyService : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly Dictionary<int, Action> _callbacks = new Dictionary<int, Action>();
        private HwndSource _hwndSource;
        private IntPtr _hwnd;
        private int _nextId = 9000;
        private bool _disposed;

        public void Attach(IntPtr hwnd, HwndSource hwndSource)
        {
            if (_disposed)
            {
                return;
            }
            Detach();
            _hwnd = hwnd;
            _hwndSource = hwndSource;
            if (_hwndSource != null)
            {
                _hwndSource.AddHook(WndProc);
            }
        }

        public void Detach()
        {
            UnregisterAll();
            if (_hwndSource != null)
            {
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
            _hwnd = IntPtr.Zero;
        }

        /// <summary>
        /// Registers a hotkey from a string like "Ctrl+Alt+L" or "Ctrl+Shift+H".
        /// Returns the hotkey id (&gt; 0) on success, or -1 if registration failed.
        /// </summary>
        public int Register(string gestureText, Action callback)
        {
            if (_disposed || _hwnd == IntPtr.Zero || callback == null || string.IsNullOrWhiteSpace(gestureText))
            {
                return -1;
            }

            uint modifiers;
            uint vk;
            if (!TryParseGesture(gestureText, out modifiers, out vk))
            {
                return -1;
            }

            int id = _nextId++;
            bool registered = RegisterHotKey(_hwnd, id, modifiers | MOD_NOREPEAT, vk);
            if (!registered)
            {
                return -1;
            }

            _callbacks[id] = callback;
            return id;
        }

        public void Unregister(int id)
        {
            if (id <= 0)
            {
                return;
            }
            if (_hwnd != IntPtr.Zero)
            {
                UnregisterHotKey(_hwnd, id);
            }
            _callbacks.Remove(id);
        }

        public void UnregisterAll()
        {
            if (_hwnd != IntPtr.Zero)
            {
                List<int> ids = new List<int>(_callbacks.Keys);
                for (int i = 0; i < ids.Count; i++)
                {
                    UnregisterHotKey(_hwnd, ids[i]);
                }
            }
            _callbacks.Clear();
        }

        public static bool TryParseGesture(string gestureText, out uint modifiers, out uint virtualKey)
        {
            modifiers = 0;
            virtualKey = 0;

            if (string.IsNullOrWhiteSpace(gestureText))
            {
                return false;
            }

            string[] parts = gestureText.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            Key key = Key.None;

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                if (string.Equals(token, "Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(token, "Control", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_CONTROL;
                }
                else if (string.Equals(token, "Alt", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_ALT;
                }
                else if (string.Equals(token, "Shift", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_SHIFT;
                }
                else if (string.Equals(token, "Win", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(token, "Windows", StringComparison.OrdinalIgnoreCase))
                {
                    modifiers |= MOD_WIN;
                }
                else
                {
                    Key parsed;
                    if (Enum.TryParse(token, true, out parsed))
                    {
                        key = parsed;
                    }
                    else
                    {
                        return false;
                    }
                }
            }

            if (key == Key.None)
            {
                return false;
            }

            int vkCode = KeyInterop.VirtualKeyFromKey(key);
            if (vkCode <= 0)
            {
                return false;
            }

            virtualKey = (uint)vkCode;
            return true;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                Action callback;
                if (_callbacks.TryGetValue(id, out callback) && callback != null)
                {
                    handled = true;
                    callback();
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Detach();
        }
    }
}
