using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using PadMorph.Common;
using PadMorph.Common.Input;
using PadMorph.ViewModels;

namespace PadMorph.Services
{
    /// <summary>
    /// Record Actions: plays a sequence once on the controller or keyboard and
    /// gets it back as macro steps. It reads the virtual controller, so what it
    /// records is what the game saw, and the keys Windows sees.
    ///
    /// <para>Its own thread reads once a millisecond, since the window's timer
    /// is 33 ms apart. Esc stops it from anywhere, a game included.</para>
    /// </summary>
    public partial class InputService
    {
        private sealed class StepRecorder
        {
            public MacroItem Macro;
            public int Pad;
            public MacroStepRecording Recording = new();
            public Thread Thread;
            public volatile bool Stop;
        }

        private volatile StepRecorder _stepRecorder;

        /// <summary>Test seam: the virtual keys held, in place of what Windows
        /// says. Null in the app.</summary>
        internal Func<IReadOnlyCollection<int>> HeldKeysSeam;

        public void StartMacroStepRecording(MacroItem macro, int padIndex)
        {
            StopMacroStepRecording();
            if (_inputManager == null || (uint)padIndex >= InputManager.MaxPads)
            {
                macro.IsRecordingSteps = false;
                return;
            }
            var recorder = new StepRecorder { Macro = macro, Pad = padIndex };
            macro.StepsRecordingText = "";
            macro.IsRecordingSteps = true;
            recorder.Thread = new Thread(() => RunStepRecorder(recorder, _inputManager))
            {
                IsBackground = true,
                Name = "PadMorph macro recorder",
            };
            _stepRecorder = recorder;
            recorder.Thread.Start();
        }

        /// <summary>Ends the recording and adds its steps after the macro's
        /// own. UI thread.</summary>
        public void StopMacroStepRecording()
        {
            var recorder = _stepRecorder;
            if (recorder == null) return;
            _stepRecorder = null;
            recorder.Stop = true;
            recorder.Thread.Join();
            recorder.Macro.IsRecordingSteps = false;
            recorder.Macro.AddRecordedSteps(recorder.Recording);
        }

        private void RunStepRecorder(StepRecorder recorder, InputManager manager)
        {
            var clock = Stopwatch.StartNew();
            var style = recorder.Macro.ButtonStyle;
            long nextWord = 0;
            IReadOnlyCollection<int> keys = Array.Empty<int>();
            // Esc has to be pressed after the recording began.
            bool escapeWasDown = true;
            for (long pass = 0; !recorder.Stop; pass++)
            {
                // 250 keys, so every fourth millisecond.
                if (pass % 4 == 0)
                {
                    keys = HeldKeysSeam?.Invoke() ?? HeldKeys();
                    bool escape = HeldKeysSeam == null && KeyDown((int)VirtualKey.Escape);
                    if (escape && !escapeWasDown) { Ask(recorder); return; }
                    escapeWasDown = escape;
                }
                double ms = clock.Elapsed.TotalMilliseconds;
                bool numbered = style == MacroButtonStyle.Numbered;
                recorder.Recording.Feed(ms,
                    numbered ? (ushort)0 : manager.CombinedOutputStates[recorder.Pad].Buttons,
                    numbered ? manager.CombinedRawHidStates[recorder.Pad].Buttons : null,
                    keys, ReadCurrentAxes(recorder.Pad, MacroTriggerSource.OutputController, style));
                if (recorder.Recording.Full) { Ask(recorder); return; }

                long tenth = (long)(ms / 100);
                if (tenth != nextWord)
                {
                    nextWord = tenth;
                    string text = (recorder.Recording.ElapsedMs / 1000).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture) + " s";
                    _dispatcher.BeginInvoke(() => { if (_stepRecorder == recorder) recorder.Macro.StepsRecordingText = text; });
                }
                Thread.Sleep(1);
            }
        }

        private void Ask(StepRecorder recorder)
            => _dispatcher.BeginInvoke(() => { if (_stepRecorder == recorder) StopMacroStepRecording(); });

        /// <summary>The keys down now. Shift, Ctrl and Alt are read as their
        /// left and right keys. Mouse buttons are left out, since one presses
        /// Stop, and so is Esc, which ends the recording.</summary>
        private static IReadOnlyCollection<int> HeldKeys()
        {
            List<int> down = null;
            foreach (int key in RecordableKeys)
                if (KeyDown(key)) (down ??= new List<int>()).Add(key);
            return down ?? (IReadOnlyCollection<int>)Array.Empty<int>();
        }

        private static readonly int[] RecordableKeys = BuildRecordableKeys();

        private static int[] BuildRecordableKeys()
        {
            var keys = new SortedSet<int>();
            foreach (VirtualKey key in Enum.GetValues<VirtualKey>())
                if ((int)key is > 6 and < 255
                    && key is not (VirtualKey.Shift or VirtualKey.Control or VirtualKey.Alt or VirtualKey.Escape))
                    keys.Add((int)key);
            var list = new int[keys.Count];
            keys.CopyTo(list);
            return list;
        }

        private static bool KeyDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
    }
}
