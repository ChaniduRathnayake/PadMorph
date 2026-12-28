using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using PadMorph.Common;
using PadMorph.Common.Input;
using PadMorph.Engine;
using PadMorph.Resources.Strings;
using PadMorph.Services;
using PadMorph.ViewModels;
using Xunit;

namespace PadMorph.Tests
{
    /// <summary>Record Actions: what was held becomes steps, and the steps
    /// play back what was held.</summary>
    [Collection("SettingsManagerStatics")]
    public class MacroRecorderTests
    {
        private static readonly int[] NoKeys = Array.Empty<int>();
        private static readonly float[] Rest = { .5f, .5f, .5f, .5f, 0, 0 };

        /// <summary>Feeds one reading each millisecond; each entry holds from
        /// its time until the next one's.</summary>
        private static List<MacroAction> Steps(double end, params (double At, ushort Buttons, int[] Keys)[] held)
        {
            var recording = new MacroStepRecording();
            recording.Feed(0, 0, null, NoKeys, Rest);
            for (double ms = 1; ms <= end; ms++)
            {
                var now = held.LastOrDefault(h => h.At <= ms);
                recording.Feed(ms, now.Buttons, null, now.Keys ?? NoKeys, Rest);
            }
            return recording.Build(type => new MacroAction { Type = type });
        }

        private static string Say(MacroAction a) => a.Type switch
        {
            MacroActionType.ButtonPress => $"press {a.ButtonFlags:X} {a.DurationMs}",
            MacroActionType.Delay => $"wait {a.DurationMs}",
            MacroActionType.KeyPress => $"key {a.KeyString} {a.DurationMs}",
            MacroActionType.ToggleKey => $"{a.LatchDirection} {(VirtualKey)a.KeyCode}",
            MacroActionType.AxisSetLatched => $"{a.AxisTarget} {a.AxisValue}",
            MacroActionType.AxisLatchRelease => $"{a.AxisTarget} rest",
            _ => a.Type.ToString(),
        };

        private static string[] Said(List<MacroAction> steps) => steps.Select(Say).ToArray();

        [Fact]
        public void PressesAndPauses_KeepTheirTimes_AndTheEndsAreTrimmed()
            => Assert.Equal(new[] { "press 1000 80", "wait 120", "press 2000 50" },
                Said(Steps(900, (300, 0x1000, null), (380, 0, null), (500, 0x2000, null), (550, 0, null))));

        [Fact]
        public void ButtonsThatOverlap_AreHeldTogetherForTheOverlap()
            => Assert.Equal(new[] { "press 1000 100", "press 3000 40", "press 2000 60" },
                Said(Steps(500, (100, 0x1000, null), (200, 0x3000, null), (240, 0x2000, null), (300, 0, null))));

        [Fact]
        public void TwoButtonsPressedTogether_AreOnePress()
            => Assert.Equal(new[] { "press 3000 96" },
                Said(Steps(500, (100, 0x1000, null), (104, 0x3000, null), (196, 0x2000, null), (200, 0, null))));

        [Fact]
        public void AKeyAlone_IsAKeyPress_AndOneHeldAcrossOthersIsSetDownThenLetGo()
        {
            int w = (int)VirtualKey.W, space = (int)VirtualKey.Space;
            Assert.Equal(new[] { "key {W} 100" }, Said(Steps(400, (100, 0, new[] { w }), (200, 0, null))));
            Assert.Equal(new[] { "On W", "wait 100", "On Space", "wait 50", "Off Space", "wait 100", "Off W" },
                Said(Steps(600, (100, 0, new[] { w }), (200, 0, new[] { space, w }), (250, 0, new[] { w }), (350, 0, null))));
        }

        [Fact]
        public void WhatWasDownWhenRecordingBegan_CountsFromItsNextPress()
        {
            var recording = new MacroStepRecording();
            int enter = (int)VirtualKey.Enter;
            for (int ms = 0; ms < 50; ms++) recording.Feed(ms, 0x1000, null, new[] { enter }, Rest);
            for (int ms = 50; ms < 100; ms++) recording.Feed(ms, 0, null, NoKeys, Rest);
            Assert.Empty(recording.Build(t => new MacroAction { Type = t }));
            Assert.Equal(0, recording.ElapsedMs);
            for (int ms = 100; ms <= 150; ms++) recording.Feed(ms, (ushort)(ms < 150 ? 0x1000 : 0), null, NoKeys, Rest);
            Assert.Equal(new[] { "press 1000 50" }, Said(recording.Build(t => new MacroAction { Type = t })));
        }

        [Fact]
        public void AStickAndATrigger_ArePushedThenLetGo()
        {
            var recording = new MacroStepRecording();
            for (int ms = 0; ms <= 300; ms++)
            {
                float x = ms is >= 100 and < 200 ? 0f : ms < 100 ? .5f + ms * .002f : .5f;
                recording.Feed(ms, 0, null, NoKeys, new[] { x, .5f, 0f, .5f, 0f, ms is >= 100 and < 200 ? 1f : 0f });
            }
            Assert.Equal(new[] { "LeftStickX -32768", "RightTrigger 32767", "wait 100", "LeftStickX rest", "RightTrigger rest" },
                Said(recording.Build(t => new MacroAction { Type = t })));
        }

        [Fact]
        public void ARecordingEndsByItself()
        {
            var recording = new MacroStepRecording();
            recording.Feed(0, 0, null, NoKeys, Rest);
            Assert.False(recording.Full);
            recording.Feed(MacroStepRecording.LimitMs, 0, null, NoKeys, Rest);
            Assert.True(recording.Full);
        }

        /// <summary>The recorded steps through the macro engine: the buttons,
        /// the held key and the stick come out in the recorded order, for
        /// about the recorded time, and nothing stays held.</summary>
        [Fact]
        public void PlayedBackByTheEngine_ItIsWhatWasHeld()
        {
            int w = (int)VirtualKey.W;
            var recording = new MacroStepRecording();
            for (int ms = 0; ms <= 400; ms++)
                recording.Feed(ms, (ushort)(ms is >= 100 and < 200 ? Gamepad.X : ms is >= 200 and < 260 ? Gamepad.X | Gamepad.Y : 0),
                    null, ms is >= 100 and < 320 ? new[] { w } : NoKeys,
                    new[] { ms is >= 200 and < 320 ? 1f : .5f, .5f, .5f, .5f, 0, 0 });
            var macro = new MacroItem
            {
                Name = "R", IsEnabled = true, PadIndex = 0, TriggerButtons = Gamepad.A, TriggerMode = MacroTriggerMode.OnPress,
                RepeatMode = MacroRepeatMode.Once, ConsumeTriggerButtons = false,
            };
            macro.AddRecordedSteps(recording);
            Assert.Same(macro.Actions.Last(), macro.SelectedAction);

            var engine = new InputManager();
            engine.WorkOutOutputCauses();
            engine.MacroSnapshots[0] = new[] { macro };
            var seen = new List<(string State, double At)>();
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 700)
            {
                engine._desiredLatchedKeys.Clear();
                var gp = new Gamepad { Buttons = clock.ElapsedMilliseconds < 20 ? Gamepad.A : (ushort)0 };
                engine.EvaluateSlotMacros(ref gp, engine.MacroSnapshots[0]);
                string state = $"{gp.Buttons & ~Gamepad.A:X} {(engine._desiredLatchedKeys.Contains((ushort)w) ? "W" : "-")} {gp.ThumbLX}";
                if (seen.Count == 0 || seen[^1].State != state) seen.Add((state, clock.Elapsed.TotalMilliseconds));
                Thread.Sleep(1);
            }

            // Settings that take one pass to land are left out.
            var held = seen.Select((s, i) => (s.State, Ms: (i + 1 < seen.Count ? seen[i + 1].At : 700) - s.At)).Where(s => s.Ms > 40).ToList();
            Assert.Equal(new[] { $"{Gamepad.X:X} W 0", $"{Gamepad.X | Gamepad.Y:X} W 32767", "0 W 32767", "0 - 0" }, held.Select(s => s.State));
            Assert.InRange(held[0].Ms, 80, 160);
            Assert.InRange(held[1].Ms, 45, 120);
        }

        /// <summary>The recorder's own thread, from Record to Stop: it reads
        /// the virtual controller and the keys while they change.</summary>
        [Fact]
        public void TheRecorder_ReadsTheControllerAndTheKeys_UntilStop()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var vm = new MainViewModel();
                    using var service = new InputService(vm);
                    var engine = new InputManager();
                    typeof(InputService).GetField("_inputManager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .SetValue(service, engine);
                    IReadOnlyCollection<int> keys = NoKeys;
                    service.HeldKeysSeam = () => Volatile.Read(ref keys);
                    var macro = new MacroItem { Name = "R" };
                    service.StartMacroStepRecording(macro, 0);
                    Assert.True(macro.IsRecordingSteps);
                    Assert.Equal(Strings.Instance.Common_Stop, macro.RecordStepsButtonText);
                    Thread.Sleep(60);
                    engine.CombinedOutputStates[0].Buttons = Gamepad.X;
                    Thread.Sleep(120);
                    engine.CombinedOutputStates[0].Buttons = 0;
                    Thread.Sleep(80);
                    Volatile.Write(ref keys, new[] { (int)VirtualKey.W });
                    Thread.Sleep(80);
                    Volatile.Write(ref keys, NoKeys);
                    Thread.Sleep(40);
                    service.StopMacroStepRecording();

                    Assert.False(macro.IsRecordingSteps);
                    Assert.Equal(new[] { MacroActionType.ButtonPress, MacroActionType.Delay, MacroActionType.KeyPress }, macro.Actions.Select(a => a.Type));
                    Assert.Equal(Gamepad.X, macro.Actions[0].ButtonFlags);
                    Assert.InRange(macro.Actions[0].DurationMs, 100, 200);
                    Assert.Equal("{W}", macro.Actions[2].KeyString);
                    // A second Stop, or one with nothing recording, adds nothing.
                    service.StopMacroStepRecording();
                    Assert.Equal(3, macro.Actions.Count);
                    typeof(InputService).GetField("_inputManager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .SetValue(service, null);
                }
                catch (Exception e) { failure = e; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        // ── The mappings overlay ──

        [Fact]
        public void TheOverlay_ListsWhatIsMapped_AndTheMacrosThatCanRun()
        {
            var vm = new MainViewModel();
            var pad = vm.Pads[0];
            pad.Mappings[0].SourceDescriptor = "Button 3";
            pad.Macros.Add(new MacroItem { Name = "Combo", IsEnabled = true, Actions = { new MacroAction() } });
            pad.Macros.Add(new MacroItem { Name = "Off", IsEnabled = false, Actions = { new MacroAction() } });

            var cards = MappingsList.Of(vm.Pads, i => i < 2);
            Assert.Equal(2, cards.Count);
            Assert.Contains(cards[0].Lines, l => l.To == pad.Mappings[0].TargetLabel && l.From == pad.Mappings[0].SourceDisplayText);
            Assert.Contains(cards[0].Lines, l => l.To == "Combo");
            Assert.DoesNotContain(cards[0].Lines, l => l.To == "Off");
            Assert.Equal(Strings.Instance.Mapping_NotMapped, Assert.Single(cards[1].Lines).To);
            Assert.True(MappingsList.Same(cards, MappingsList.Of(vm.Pads, i => i < 2)));
            pad.Mappings[0].SourceDescriptor = "Button 4";
            Assert.False(MappingsList.Same(cards, MappingsList.Of(vm.Pads, i => i < 2)));
        }

        /// <summary>The macro step's box is by position, so it has to list the
        /// modes in the enum's order.</summary>
        [Fact]
        public void TheStepsBox_ListsTheModesInOrder()
        {
            string page = ExtrasPageTests.RepoText("PadMorph.App", "Views", "PadPage.xaml");
            string box = page[page.IndexOf("SelectedIndex=\"{Binding ProfileShortcutModeIndex}\"", StringComparison.Ordinal)..];
            box = box[..box.IndexOf("</ComboBox>", StringComparison.Ordinal)];
            var modes = System.Text.RegularExpressions.Regex.Matches(box, @"Profiles_ShortcutMode_(\w+)").Select(m => m.Groups[1].Value);
            Assert.Equal(Enum.GetNames<SwitchProfileMode>(), modes);
        }
    }
}
