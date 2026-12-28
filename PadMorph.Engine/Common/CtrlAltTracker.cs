using System.Threading;

namespace PadMorph.Engine.Common
{
    /// <summary>
    /// Whether Ctrl and Alt are held on a physical keyboard, kept from the key
    /// events themselves.
    ///
    /// <para>Ctrl+Alt+Del moves Windows to its own desktop before PadMorph
    /// hears of it, and there GetAsyncKeyState answers nothing for a program
    /// on the user's desktop. The two keys went down before the switch, so
    /// Raw Input and the keyboard hook have both seen them. Their releases
    /// happen on the other desktop, where neither does, so
    /// <see cref="Forget"/> runs when the user's desktop returns.</para>
    /// </summary>
    public static class CtrlAltTracker
    {
        private const int CtrlLeft = 1, CtrlRight = 2, AltLeft = 4, AltRight = 8;
        private static int s_held;

        /// <summary>True while a Ctrl key and an Alt key are both down.</summary>
        public static bool BothDown
        {
            get
            {
                int held = Volatile.Read(ref s_held);
                return (held & (CtrlLeft | CtrlRight)) != 0 && (held & (AltLeft | AltRight)) != 0;
            }
        }

        /// <summary>One physical key event, by its virtual-key code. Raw Input
        /// names a modifier without its side, the hook with it: the neutral
        /// code counts as the left one and lets both go.</summary>
        public static void Note(int vk, bool isDown)
        {
            int down, up;
            switch (vk)
            {
                case 0x11: down = CtrlLeft; up = CtrlLeft | CtrlRight; break;
                case 0xA2: down = up = CtrlLeft; break;
                case 0xA3: down = up = CtrlRight; break;
                case 0x12: down = AltLeft; up = AltLeft | AltRight; break;
                case 0xA4: down = up = AltLeft; break;
                case 0xA5: down = up = AltRight; break;
                default: return;
            }
            if (isDown) Interlocked.Or(ref s_held, down);
            else Interlocked.And(ref s_held, ~up);
        }

        /// <summary>Nothing is known to be held.</summary>
        public static void Forget() => Volatile.Write(ref s_held, 0);
    }
}
