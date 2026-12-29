using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using PadMorph.Common.Input;
using PadMorph.Engine;
using PadMorph.Engine.Data;
using PadMorph.ViewModels;

namespace PadMorph.Services
{
    /// <summary>
    /// The keyboard, heard without being added first. A mapping recording
    /// listens to the merged keyboard (every keyboard of this PC as one) next
    /// to the slot's own devices, so a click on a control and a press of a
    /// key is the whole of mapping a key. The slot gets the merged keyboard
    /// once a key of it was recorded, and a recording that ends with no key
    /// leaves the slot as it was.
    /// </summary>
    public partial class RecorderService
    {
        internal const string AllKeyboardsPath = "aggregate://keyboards";

        /// <summary>The merged keyboard while this recording listens to it
        /// for a slot that does not have it, else empty.</summary>
        private Guid _borrowedKeyboard;

        /// <summary>The key seen on the borrowed keyboard on the last tick,
        /// or -1. It waits one tick, so a press on a keyboard the slot has
        /// records as that keyboard's.</summary>
        private int _borrowedKey = -1;

        /// <summary>The slots a key was recorded on that do not have the
        /// keyboard yet, with the keyboard.</summary>
        private readonly Dictionary<int, Guid> _keyboardOwed = new();
        private bool _keyboardOwedQueued;

        /// <summary>Gives a slot the keyboard a key of which was recorded on
        /// it. Called with no recording running.</summary>
        public Action<int, Guid> AssignKeyboard { get; set; }

        /// <summary>True while something runs that the assignment's reload of
        /// the rows would disturb: Map All, between two of its rows.</summary>
        public Func<bool> HoldAssignments { get; set; }

        /// <summary>A mapping recording listens to the keyboard, or no longer
        /// does. The engine reads keys only while it is awake, and a slot
        /// with no device connected lets it idle.</summary>
        public event Action<bool> KeyboardWanted;

        /// <summary>True while a mapping row records. Every key is then an
        /// input to record, never a command to the window.</summary>
        public bool IsRecordingMapping => _activeMapping != null;

        /// <summary>Listens to the merged keyboard too, unless the slot has it
        /// already or the row takes no key.</summary>
        private void BorrowKeyboard(MappingItem mapping, int padIndex, Guid only, ParamTarget paramTarget)
        {
            _borrowedKeyboard = Guid.Empty;
            _borrowedKey = -1;
            if (only != Guid.Empty || padIndex < 0 || padIndex >= _mainVm.Pads.Count) return;
            // A virtual keyboard's own output would come back as its input.
            if (_mainVm.Pads[padIndex].OutputType == VirtualControllerType.KeyboardMouse) return;
            if (paramTarget == ParamTarget.None
                && (MotionKindFor(mapping.TargetSettingName) != 0
                    || MappingSetMigrator.IsPressureTarget(mapping.TargetSettingName)))
                return;

            var devices = SettingsManager.UserDevices;
            if (devices?.Items == null) return;
            UserDevice keyboard;
            lock (devices.SyncRoot)
                keyboard = devices.Items.FirstOrDefault(d => d != null && d.IsOnline && d.DevicePath == AllKeyboardsPath);
            if (keyboard == null || _activeDevices.ContainsKey(keyboard.InstanceGuid)) return;

            _borrowedKeyboard = keyboard.InstanceGuid;
            _activeDevices[keyboard.InstanceGuid] = keyboard;
            // An idle engine has read no key yet: nothing is held.
            _baselines[keyboard.InstanceGuid] = keyboard.InputState?.Clone() ?? new CustomInputState();
            _isMouseByDevice[keyboard.InstanceGuid] = false;
            _axisCandidates[keyboard.InstanceGuid] = new AxisCandidate();
            KeyboardWanted?.Invoke(true);
        }

        /// <summary>One tick of the borrowed keyboard. True once a key was
        /// recorded.</summary>
        private bool PollBorrowedKeyboard(CustomInputState current, CustomInputState baseline)
        {
            if (_borrowedKey >= 0)
            {
                int key = _borrowedKey;
                Guid keyboard = _borrowedKeyboard;
                _keyboardOwed[_activePadIndex] = keyboard;
                CompleteRecording(MapType.Button, key, null, axisPositive: false, winningDevice: keyboard);
                return true;
            }
            for (int i = 0; i < CustomInputState.MaxButtons; i++)
            {
                // A key held since before the recording counts again once it
                // was let go.
                if (!current.Buttons[i]) baseline.Buttons[i] = false;
                else if (!baseline.Buttons[i] && _borrowedKey < 0) _borrowedKey = i;
            }
            return false;
        }

        /// <summary>A recording ended: the keyboard is let go, and a slot that
        /// is owed it gets it once whoever takes the result has done so.</summary>
        private void ReturnKeyboard()
        {
            if (_borrowedKeyboard != Guid.Empty)
            {
                _borrowedKeyboard = Guid.Empty;
                _borrowedKey = -1;
                KeyboardWanted?.Invoke(false);
            }
            if (_keyboardOwed.Count == 0 || _keyboardOwedQueued) return;
            _keyboardOwedQueued = true;
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
            {
                _keyboardOwedQueued = false;
                AssignOwedKeyboards();
            }));
        }

        /// <summary>Gives each slot the keyboard it is owed, unless a
        /// recording runs: the end of that one asks again.</summary>
        public void AssignOwedKeyboards()
        {
            if (_disposed || IsRecording || _keyboardOwed.Count == 0 || HoldAssignments?.Invoke() == true) return;
            var owed = _keyboardOwed.ToArray();
            _keyboardOwed.Clear();
            foreach (var (pad, keyboard) in owed)
                AssignKeyboard?.Invoke(pad, keyboard);
        }
    }
}
