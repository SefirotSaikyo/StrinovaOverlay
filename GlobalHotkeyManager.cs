using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace StrinovaOverlay
{
    public class GlobalHotkeyManager : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private IntPtr _handle;
        private HwndSource _source;
        private Dictionary<int, Action> _hotkeys = new Dictionary<int, Action>();
        private int _currentId = 9001;

        public GlobalHotkeyManager(Window window)
        {
            _handle = new WindowInteropHelper(window).Handle;
            if (_handle == IntPtr.Zero)
                throw new InvalidOperationException("Окно должно быть загружено перед созданием GlobalHotkeyManager.");
            _source = HwndSource.FromHwnd(_handle);
            _source.AddHook(HwndHook);
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (_hotkeys.TryGetValue(id, out var action))
                {
                    action?.Invoke();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void RegisterHotkey(Action action, ModifierKeys modifiers, Key key)
        {
            int id = _currentId++;
            uint mod = (uint)modifiers;
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            if (RegisterHotKey(_handle, id, mod, vk))
            {
                _hotkeys[id] = action;
            }
            else
            {
                throw new InvalidOperationException($"Не удалось зарегистрировать горячую клавишу {modifiers}+{key}. Возможно, она уже занята другой программой.");
            }
        }

        public void UnregisterAll()
        {
            foreach (int id in _hotkeys.Keys)
            {
                UnregisterHotKey(_handle, id);
            }
            _hotkeys.Clear();
        }

        public void Dispose()
        {
            UnregisterAll();
            _source.RemoveHook(HwndHook);
        }
    }
}