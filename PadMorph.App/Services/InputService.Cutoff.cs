using System;
using System.Runtime.InteropServices;
using System.Text;
using PadMorph.Common.Input;
using PadMorph.Engine.Common;
using PadMorph.Resources.Strings;

namespace PadMorph.Services
{
    /// <summary>
    /// Ctrl+Alt+Del as a way out: it ends every macro, turns the virtual
    /// controllers off and so gives back the pointer and any blocked input.
    ///
    /// <para>Windows keeps Ctrl+Alt+Del from every program, so the switch to
    /// its own desktop is what is watched, and only with Ctrl and Alt held.
    /// Win+L and a User Account Control prompt switch desktops too, and leave
    /// remapping on.</para>
    /// </summary>
    public partial class InputService
    {
        private IntPtr _desktopHook;
        private WinEventDelegate _desktopHookProc;
        private bool _cutoffNoticeOwed;

        private void HookDesktopSwitches()
        {
            if (_desktopHook != IntPtr.Zero) return;
            _desktopHookProc = (hook, evt, hwnd, idObject, idChild, thread, time)
                => OnDesktopSwitch(IsUserDesktopUp(), CtrlAltTracker.BothDown);
            _desktopHook = SetWinEventHook(EventSystemDesktopSwitch, EventSystemDesktopSwitch, IntPtr.Zero,
                _desktopHookProc, 0, 0, WinEventOutOfContext);
        }

        private void UnhookDesktopSwitches()
        {
            if (_desktopHook == IntPtr.Zero) return;
            UnhookWinEvent(_desktopHook);
            _desktopHook = IntPtr.Zero;
            _desktopHookProc = null;
        }

        /// <summary>One desktop switch. Split from the hook so it runs
        /// without one.</summary>
        internal void OnDesktopSwitch(bool userDesktop, bool ctrlAltHeld)
        {
            if (userDesktop)
            {
                // Their releases went to the other desktop.
                CtrlAltTracker.Forget();
                if (!_cutoffNoticeOwed) return;
                _cutoffNoticeOwed = false;
                if (_mainVm.Dashboard.EnableControllersOverlay && SettingsManager.SlotsCutOff != null)
                    ShowVCsToggleOverlay(false);
                return;
            }
            if (!ctrlAltHeld || !_mainVm.Settings.StopRemappingOnCtrlAltDel) return;

            _inputManager?.RequestEndAllMacroRuns();
            CutOffRemapping?.Invoke();
            if (SettingsManager.SlotsCutOff == null) return;
            _cutoffNoticeOwed = true;
            _mainVm.SetStatus(Strings.Instance.Status_CtrlAltDelStopped, persist: true);
        }

        private void SayMacrosStopped(bool stopped)
        {
            _mainVm.SetStatus(stopped ? Strings.Instance.Main_MacrosStopped : Strings.Instance.Main_MacrosResumed,
                persist: stopped);
            if (_mainVm.Dashboard.EnableControllersOverlay)
                SwitchOverlay().ShowMacrosStopped(stopped);
        }

        /// <summary>Whether the desktop on screen is the user's own. A desktop
        /// this program may not open is Windows' own.</summary>
        private static bool IsUserDesktopUp()
        {
            IntPtr desktop = OpenInputDesktop(0, false, DesktopReadObjects);
            if (desktop == IntPtr.Zero) return false;
            try
            {
                var name = new StringBuilder(64);
                return GetUserObjectInformation(desktop, UoiName, name, name.Capacity * sizeof(char), out _)
                    && string.Equals(name.ToString(), "Default", StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseDesktop(desktop); }
        }

        private const uint EventSystemDesktopSwitch = 0x0020;
        private const uint DesktopReadObjects = 0x0001;
        private const int UoiName = 2;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool CloseDesktop(IntPtr desktop);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetUserObjectInformationW")]
        private static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder info, int length, out int needed);
    }
}
