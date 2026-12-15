using System.Collections.Generic;
using System.Windows.Forms;

namespace Terminals.Plugins.Vnc.Rfb
{
    /// <summary>
    /// X Window System keysyms used by RFB key events (RFC 6143, section 7.5.4).
    /// </summary>
    internal static class KeySymbols
    {
        internal const uint BACKSPACE = 0xff08;
        internal const uint TAB = 0xff09;
        internal const uint RETURN = 0xff0d;
        internal const uint PAUSE = 0xff13;
        internal const uint SCROLL_LOCK = 0xff14;
        internal const uint ESCAPE = 0xff1b;
        internal const uint HOME = 0xff50;
        internal const uint LEFT = 0xff51;
        internal const uint UP = 0xff52;
        internal const uint RIGHT = 0xff53;
        internal const uint DOWN = 0xff54;
        internal const uint PAGE_UP = 0xff55;
        internal const uint PAGE_DOWN = 0xff56;
        internal const uint END = 0xff57;
        internal const uint PRINT = 0xff61;
        internal const uint INSERT = 0xff63;
        internal const uint MENU = 0xff67;
        internal const uint NUM_LOCK = 0xff7f;
        internal const uint F1 = 0xffbe;
        internal const uint F4 = 0xffc1;
        internal const uint SHIFT = 0xffe1;
        internal const uint CONTROL = 0xffe3;
        internal const uint CAPS_LOCK = 0xffe5;
        internal const uint ALT = 0xffe9;
        internal const uint SUPER_LEFT = 0xffeb;
        internal const uint SUPER_RIGHT = 0xffec;
        internal const uint DELETE = 0xffff;

        /// <summary>
        /// Keysyms of Unicode characters outside of Latin-1 are the code point plus this offset.
        /// </summary>
        private const uint UNICODE_OFFSET = 0x01000000;

        private static readonly Dictionary<Keys, uint> specialKeys = CreateSpecialKeys();

        private static Dictionary<Keys, uint> CreateSpecialKeys()
        {
            var keys = new Dictionary<Keys, uint>
            {
                { Keys.Back, BACKSPACE },
                { Keys.Tab, TAB },
                { Keys.Enter, RETURN },
                { Keys.Pause, PAUSE },
                { Keys.Scroll, SCROLL_LOCK },
                { Keys.Escape, ESCAPE },
                { Keys.Home, HOME },
                { Keys.Left, LEFT },
                { Keys.Up, UP },
                { Keys.Right, RIGHT },
                { Keys.Down, DOWN },
                { Keys.PageUp, PAGE_UP },
                { Keys.PageDown, PAGE_DOWN },
                { Keys.End, END },
                { Keys.PrintScreen, PRINT },
                { Keys.Insert, INSERT },
                { Keys.Apps, MENU },
                { Keys.NumLock, NUM_LOCK },
                { Keys.ShiftKey, SHIFT },
                { Keys.ControlKey, CONTROL },
                { Keys.CapsLock, CAPS_LOCK },
                { Keys.Menu, ALT },
                { Keys.LWin, SUPER_LEFT },
                { Keys.RWin, SUPER_RIGHT },
                { Keys.Delete, DELETE }
            };

            for (int index = 0; index < 12; index++)
                keys.Add(Keys.F1 + index, F1 + (uint)index);

            return keys;
        }

        /// <summary>
        /// Keys which don't produce characters. Returns false for character keys.
        /// </summary>
        internal static bool TryGetSpecial(Keys keyCode, out uint keysym)
        {
            return specialKeys.TryGetValue(keyCode, out keysym);
        }

        internal static uint FromCharacter(char character)
        {
            if (character <= 0xFF)
                return character;

            return UNICODE_OFFSET + character;
        }

        /// <summary>
        /// Letter or digit pressed together with Ctrl, Windows doesn't send its character.
        /// </summary>
        internal static bool TryGetControlCharacter(Keys keyCode, bool shift, out uint keysym)
        {
            if (keyCode >= Keys.A && keyCode <= Keys.Z)
            {
                char letter = (char)((shift ? 'A' : 'a') + (keyCode - Keys.A));
                keysym = letter;
                return true;
            }

            if (keyCode >= Keys.D0 && keyCode <= Keys.D9)
            {
                keysym = (uint)('0' + (keyCode - Keys.D0));
                return true;
            }

            keysym = 0;
            return false;
        }

        /// <summary>
        /// Keys pressed in this order and released in the reverse order.
        /// </summary>
        internal static uint[] GetCombination(VncSpecialKeys keys)
        {
            switch (keys)
            {
                case VncSpecialKeys.CtrlAltDel:
                    return new[] { CONTROL, ALT, DELETE };
                case VncSpecialKeys.AltF4:
                    return new[] { ALT, F4 };
                case VncSpecialKeys.CtrlEsc:
                    return new[] { CONTROL, ESCAPE };
                case VncSpecialKeys.Ctrl:
                    return new[] { CONTROL };
                default:
                    return new[] { ALT };
            }
        }
    }
}
