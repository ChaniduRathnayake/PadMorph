using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PadMorph.Common.Input;
using PadMorph.Engine;
using PadMorph.Engine.Common;
using PadMorph.Engine.Data;
using PadMorph.Services;
using PadMorph.ViewModels;
using Xunit;

namespace PadMorph.Tests
{
    [CollectionDefinition("UpdatesOff", DisableParallelization = true)]
    public class UpdatesOffCollection { }

    /// <summary>PadMorph ships with updates off: Repo is still the project it
    /// was forked from. The flag is process-wide, so nothing runs beside
    /// these.</summary>
    [Collection("UpdatesOff")]
    public sealed class UpdatesOffTests : IDisposable
    {
        public UpdatesOffTests() => UpdateService.UpdatesAvailable = false;
        public void Dispose() => UpdateService.UpdatesAvailable = true;

        [Fact]
        public void TheSourceShipsWithUpdatesOff()
            => Assert.Contains("internal static bool UpdatesAvailable = false;",
                ExtrasPageTests.RepoText("PadMorph.App", "Services", "UpdateService.cs"));

        [Fact]
        public void NoCheckIsMade_AskedForOrNot_AndNoPendingInstallStarts()
        {
            var vm = new MainViewModel();
            using var controller = new UpdateController(vm, () => { });
            controller.Download = (_, _, _) => throw new InvalidOperationException("downloaded");
            controller.StartHelper = (_, _, _, _) => throw new InvalidOperationException("installed");
            // A request would be refused by the test host, and said on the card.
            Assert.False(UpdateService.TryStartPendingInstall(Array.Empty<string>()));
            Assert.False(vm.Settings.UpdatesAvailable);
            Assert.False(vm.Settings.ShowInstallUpdatesAutomatically);
        }

        /// <summary>About has a check button of its own.</summary>
        [Fact]
        public void AboutsCheckButton_IsHiddenWithThem()
            => Assert.Matches("CheckForUpdatesNowCommand\\}\"\\s+Visibility=\"\\{Binding UpdatesAvailable,",
                ExtrasPageTests.RepoText("PadMorph.App", "Views", "AboutPage.xaml"));
    }

    /// <summary>Stop All Macros, Ctrl+Alt+Del and Mute Mouse Movement.</summary>
    [Collection("SettingsManagerStatics")]
    public sealed class SafetyControlsTests : IDisposable
    {
        private readonly bool[] _created = (bool[])SettingsManager.SlotCreated.Clone();
        private readonly bool[] _enabled = (bool[])SettingsManager.SlotEnabled.Clone();
        private readonly InputHookManager _hooks = new();
        private readonly bool _paused = InputHookManager.ConsumePaused;

        public void Dispose()
        {
            InputHookManager.ConsumePaused = _paused;
            Array.Copy(_created, SettingsManager.SlotCreated, _created.Length);
            Array.Copy(_enabled, SettingsManager.SlotEnabled, _enabled.Length);
            SettingsManager.ResetSlotCutOffForTest();
            CtrlAltTracker.Forget();
            _hooks.SetSuppressedMouseButtons(new HashSet<int>());
        }

        // ── Stop All Macros ──

        private static MacroItem Macro(MacroTriggerMode mode, params MacroAction[] actions)
        {
            var m = new MacroItem
            {
                Name = "T", IsEnabled = true, PadIndex = 0, TriggerButtons = Gamepad.A, TriggerMode = mode,
                RepeatMode = MacroRepeatMode.Once, ConsumeTriggerButtons = false,
            };
            foreach (var a in actions) m.Actions.Add(a);
            return m;
        }

        private static MacroAction LatchX() => new()
            { Type = MacroActionType.ToggleVcButton, LatchDirection = MacroLatchDirection.On, ButtonFlags = Gamepad.X };

        private static bool X(InputManager im, bool held)
        {
            im._desiredLatchedKeys.Clear();
            im.ApplyMacroStopRequest();
            var gp = new Gamepad { Buttons = held ? Gamepad.A : (ushort)0 };
            im.EvaluateSlotMacros(ref gp, im.MacroSnapshots[0]);
            return (gp.Buttons & Gamepad.X) != 0;
        }

        private static InputManager Engine(params MacroItem[] macros)
        {
            var im = new InputManager();
            im.WorkOutOutputCauses();
            im.MacroSnapshots[0] = macros;
            return im;
        }

        [Fact]
        public void StopLetsALatchedButtonGo_AndResumeWaitsForAHeldTrigger()
        {
            var im = Engine(Macro(MacroTriggerMode.OnPress, LatchX()));
            Assert.True(X(im, true));
            Assert.True(X(im, false));

            im.RequestMacroStopToggle();
            Assert.False(X(im, false));
            Assert.True(im.MacrosStopped && im.PendingMacroStopNotice);
            Assert.False(X(im, true));

            // Resumed with the trigger down: nothing starts until it is let go.
            im.RequestMacroStopToggle();
            Assert.False(X(im, true));
            Assert.False(im.MacrosStopped);
            Assert.False(X(im, true));
            Assert.False(X(im, false));
            Assert.True(X(im, true));
        }

        [Fact]
        public void AnAlwaysMacroStaysStopped_AndComesBack()
        {
            var im = Engine(Macro(MacroTriggerMode.Always, LatchX()));
            Assert.True(X(im, false));
            im.RequestMacroStopToggle();
            for (int i = 0; i < 5; i++) Assert.False(X(im, false));
            im.RequestMacroStopToggle();
            X(im, false);
            Assert.True(X(im, false));
        }

        [Fact]
        public void CtrlAltDel_EndsRunsWithoutHoldingMacrosStopped()
        {
            var im = Engine(Macro(MacroTriggerMode.OnPress, LatchX()));
            Assert.True(X(im, true));
            im.RequestEndAllMacroRuns();
            Assert.False(X(im, true));
            Assert.False(im.MacrosStopped);
            Assert.False(X(im, false));
            Assert.True(X(im, true));
        }

        // ── Ctrl+Alt+Del ──

        [Fact]
        public void TheTracker_NeedsBothKeys_AndForgetsThem()
        {
            CtrlAltTracker.Forget();
            CtrlAltTracker.Note(0xA2, true);
            Assert.False(CtrlAltTracker.BothDown);
            CtrlAltTracker.Note(0xA5, true);
            Assert.True(CtrlAltTracker.BothDown);
            CtrlAltTracker.Note(0xA2, false);
            Assert.False(CtrlAltTracker.BothDown);
            CtrlAltTracker.Note(0x11, true);
            Assert.True(CtrlAltTracker.BothDown);
            CtrlAltTracker.Forget();
            Assert.False(CtrlAltTracker.BothDown);
        }

        [Theory]
        [InlineData(false, true, true, 1)]
        [InlineData(false, false, true, 0)]   // Win+L, or a User Account Control prompt
        [InlineData(true, true, true, 0)]     // back on the user's desktop
        [InlineData(false, true, false, 0)]   // the setting is off
        public void OnlyCtrlAltDel_CutsRemappingOff(bool userDesktop, bool ctrlAlt, bool setting, int cuts)
        {
            var vm = new MainViewModel();
            vm.Settings.StopRemappingOnCtrlAltDel = setting;
            using var service = new InputService(vm);
            int called = 0;
            service.CutOffRemapping = () => called++;
            service.OnDesktopSwitch(userDesktop, ctrlAlt);
            Assert.Equal(cuts, called);
        }

        [Fact]
        public void TheSetting_IsOnByDefault() => Assert.True(new SettingsViewModel().StopRemappingOnCtrlAltDel);

        [Fact]
        public void CutOffSlots_AreSavedAsOn_AndAProfileDoesNotStartThem()
        {
            Array.Clear(SettingsManager.SlotCreated);
            Array.Clear(SettingsManager.SlotEnabled);
            SettingsManager.ResetSlotCutOffForTest();
            SettingsManager.SlotCreated[0] = SettingsManager.SlotCreated[1] = true;
            SettingsManager.SlotEnabled[0] = true;

            Assert.True(SettingsManager.CutOffSlots());
            Assert.False(SettingsManager.SlotEnabled[0]);
            Assert.True(SettingsManager.SlotEnabledToSave()[0]);
            Assert.False(SettingsManager.SlotEnabledToSave()[1]);

            SettingsManager.SetSlotEnabledFromProfile(1, true);
            Assert.False(SettingsManager.SlotEnabled[1]);
            Assert.True(SettingsManager.SlotsCutOff[1]);

            SettingsManager.ForgetSlotCutOff(0);
            SettingsManager.ForgetSlotCutOff(1);
            Assert.Null(SettingsManager.SlotsCutOff);
        }

        // ── A shared profile that runs programs ──

        [Fact]
        public void AProfileFilesPrograms_AreNamedBeforeItIsImported()
        {
            ActionData Step(MacroActionType type, string program = null, string sound = null)
                => new() { Type = type, ProgramPath = program, SoundFilePath = sound };
            var profile = new ProfileData
            {
                Macros = new[]
                {
                    new MacroData { Actions = new[] { Step(MacroActionType.RunProgram, "cmd.exe"), Step(MacroActionType.RunProgram, "cmd.exe") } },
                    new MacroData { Actions = new[] { Step(MacroActionType.PlaySound, sound: @"\\host\share\a.wav"), Step(MacroActionType.PlaySound, sound: @"C:\a.wav") } },
                    new MacroData { Actions = new[] { Step(MacroActionType.MouseMove) } },
                },
            };
            var lines = PadMorph.Services.Automation.AssistantScan.Programs(profile);
            Assert.Equal(2, lines.Count);
            Assert.Contains("cmd.exe", lines[0]);
            Assert.Contains(@"\\host\share\a.wav", lines[1]);
            Assert.Empty(PadMorph.Services.Automation.AssistantScan.Programs(null));

            string source = ExtrasPageTests.RepoText("PadMorph.App", "MainWindow.xaml.cs");
            Assert.True(source.IndexOf("AssistantScan.Programs(", StringComparison.Ordinal)
                < source.IndexOf("ProfileTransfer.Import(filePath", StringComparison.Ordinal));
        }

        // ── Mute Mouse Movement ──

        [Fact]
        public void Mute_HoldsOnlyAMousesOwnMovement()
        {
            InputHookManager.ConsumePaused = false; // as while the engine evaluates
            OwnHidOutput.TakeOwnMotion();
            Assert.False(InputHookManager.HandleMouseMove(IntPtr.Zero, 0));
            _hooks.SetSuppressedMouseButtons(new HashSet<int> { InputHookManager.MouseMotionId });
            Assert.True(InputHookManager.HandleMouseMove(IntPtr.Zero, 0));
            Assert.False(InputHookManager.HandleMouseMove(InputHookManager.OutputTag, 0));
            Assert.False(InputHookManager.HandleMouseMove(unchecked((IntPtr)0xFF515780L), 0));
            Assert.False(InputHookManager.HandleMouseMove(IntPtr.Zero, 1));
            InputHookManager.ConsumePaused = true;
            Assert.False(InputHookManager.HandleMouseMove(IntPtr.Zero, 0));
            InputHookManager.ConsumePaused = false;
            // Its buttons stay as they were.
            Assert.False(InputHookManager.HandleMouseButton(0, true, IntPtr.Zero, 0));
            InputHookManager.HandleMouseButton(0, false, IntPtr.Zero, 0);
        }

        [Theory]
        [InlineData("Axis 0", true)]
        [InlineData("Axis 1", true)]
        [InlineData("Mouse Travel X", true)]
        [InlineData("Wheel Travel", false)]
        [InlineData("Axis 2", false)]
        [InlineData("Button 0", false)]
        [InlineData("", false)]
        public void OnlyAMappingOfTheMovement_Counts(string descriptor, bool movement)
            => Assert.Equal(movement, InputService.IsMovementDescriptor(descriptor));
    }
}
