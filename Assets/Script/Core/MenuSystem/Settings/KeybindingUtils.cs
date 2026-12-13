// ============================================================================
// [CHỨC NĂNG]: KeybindingUtils — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine.InputSystem;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Shared helper for Unity New Input System keybinding parsing, formatting,
    /// live rebind capture (with ESC cancel), and polling.
    /// </summary>
    public static class KeybindingUtils
    {
        /// <summary>True while any Settings UI button is actively waiting for a key press.</summary>
        public static bool IsCapturing { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsCapturing = false;

        public static readonly Key[] DefaultManiaKeys = { Key.D, Key.F, Key.J, Key.K };
        public const Key DefaultSkillsMenuKey = Key.K;

        private static readonly Key[] BindableKeys =
        {
            Key.A, Key.B, Key.C, Key.D, Key.E, Key.F, Key.G, Key.H, Key.I, Key.J, Key.K, Key.L, Key.M,
            Key.N, Key.O, Key.P, Key.Q, Key.R, Key.S, Key.T, Key.U, Key.V, Key.W, Key.X, Key.Y, Key.Z,
            Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4,
            Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9,
            Key.Semicolon, Key.Quote, Key.Comma, Key.Period, Key.Slash,
            Key.LeftBracket, Key.RightBracket, Key.Backslash, Key.Minus, Key.Equals,
            Key.Space, Key.Tab,
            Key.LeftArrow, Key.DownArrow, Key.UpArrow, Key.RightArrow,
            Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4,
            Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9,
            Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10, Key.F11, Key.F12
        };

        public static Key ParseKey(string name, Key fallback)
        {
            if (string.IsNullOrWhiteSpace(name))
                return fallback;

            if (Enum.TryParse<Key>(name.Trim(), ignoreCase: true, out var parsed) &&
                parsed != Key.None && parsed != Key.Escape)
            {
                return parsed;
            }
            return fallback;
        }

        public static string SerializeKey(Key key, Key fallback)
        {
            if (key == Key.None || key == Key.Escape)
                key = fallback;
            return key.ToString();
        }

        public static string FormatKeyLabel(Key key)
        {
            return key switch
            {
                Key.None => "---",
                Key.Digit0 => "0",
                Key.Digit1 => "1",
                Key.Digit2 => "2",
                Key.Digit3 => "3",
                Key.Digit4 => "4",
                Key.Digit5 => "5",
                Key.Digit6 => "6",
                Key.Digit7 => "7",
                Key.Digit8 => "8",
                Key.Digit9 => "9",
                Key.Semicolon => ";",
                Key.Quote => "'",
                Key.Comma => ",",
                Key.Period => ".",
                Key.Slash => "/",
                Key.LeftBracket => "[",
                Key.RightBracket => "]",
                Key.Backslash => "\\",
                Key.Minus => "-",
                Key.Equals => "=",
                Key.Space => "SPACE",
                Key.Tab => "TAB",
                Key.LeftArrow => "←",
                Key.DownArrow => "↓",
                Key.UpArrow => "↑",
                Key.RightArrow => "→",
                Key.Numpad0 => "NUM0",
                Key.Numpad1 => "NUM1",
                Key.Numpad2 => "NUM2",
                Key.Numpad3 => "NUM3",
                Key.Numpad4 => "NUM4",
                Key.Numpad5 => "NUM5",
                Key.Numpad6 => "NUM6",
                Key.Numpad7 => "NUM7",
                Key.Numpad8 => "NUM8",
                Key.Numpad9 => "NUM9",
                _ => key.ToString().ToUpperInvariant()
            };
        }

        public static bool IsKeyPressedThisFrame(Keyboard kb, Key key)
        {
            if (kb == null || key == Key.None) return false;
            var ctrl = kb[key];
            return ctrl != null && ctrl.wasPressedThisFrame;
        }

        public static bool IsKeyHeld(Keyboard kb, Key key)
        {
            if (kb == null || key == Key.None) return false;
            var ctrl = kb[key];
            return ctrl != null && ctrl.isPressed;
        }

        /// <summary>
        /// Polls Keyboard.current for any newly pressed bindable key.
        /// Pressing ESC sets cancelledByEscape=true and returns false.
        /// </summary>
        public static bool TryCapturePressedKey(out Key captured, out bool cancelledByEscape)
        {
            captured = Key.None;
            cancelledByEscape = false;

            var kb = Keyboard.current;
            if (kb == null) return false;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                cancelledByEscape = true;
                return false;
            }

            for (int i = 0; i < BindableKeys.Length; i++)
            {
                var k = BindableKeys[i];
                var ctrl = kb[k];
                if (ctrl != null && ctrl.wasPressedThisFrame)
                {
                    captured = k;
                    return true;
                }
            }

            return false;
        }
    }
}
