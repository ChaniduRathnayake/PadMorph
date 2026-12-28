using System;
using System.Linq;
using PadMorph.Common;
using PadMorph.Engine;
using PadMorph.Engine.Data;
using PadMorph.Resources.Strings;
using PadMorph.ViewModels;
using Xunit;
using Verdict = PadMorph.Common.ControllerTest.Verdict;

namespace PadMorph.Tests
{
    /// <summary>The Controller Tester: what it finds in a controller's
    /// readings, and what its page says of it.</summary>
    public class ControllerTesterTests
    {
        private static void RunSta(Action body)
        {
            Exception error = null;
            var thread = new System.Threading.Thread(() => { try { body(); } catch (Exception e) { error = e; } });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        }

        private sealed class Pad
        {
            public readonly ControllerTest Test = new();
            public readonly bool[] Buttons = new bool[CustomInputState.MaxButtons];
            public readonly int[] Axes = { 32768, 32768, 0, 32768, 32768, 0 };
            public int Hat = -1;
            public long Ms;

            public Pad() => For(1);

            public void For(int ms)
            {
                for (int i = 0; i < ms; i++) Test.Feed(++Ms, Buttons, Hat, Axes);
            }

            public void Press(int button, int down, int after)
            {
                Buttons[button] = true;
                For(down);
                Buttons[button] = false;
                For(after);
            }

            public void Tilt(double x, double y)
            {
                Axes[0] = (int)Math.Clamp(32767.5 + x * 32767.5, 0, 65535);
                Axes[1] = (int)Math.Clamp(32767.5 + y * 32767.5, 0, 65535);
            }

            public void Circle(Func<double, double> reach)
            {
                for (int i = 0; i <= 360; i++)
                {
                    double turn = i * Math.PI / 180;
                    Tilt(Math.Cos(turn) * reach(turn), Math.Sin(turn) * reach(turn));
                    For(1);
                }
            }
        }

        [Fact]
        public void AButtonWorks_OncePressedAndLetGo()
        {
            var pad = new Pad();
            Assert.False(pad.Test.ButtonAt(0).Works);
            pad.Buttons[0] = true;
            pad.For(50);
            Assert.True(pad.Test.ButtonAt(0).Down);
            Assert.False(pad.Test.ButtonAt(0).Works);
            pad.Buttons[0] = false;
            pad.For(1);
            var done = pad.Test.ButtonAt(0);
            Assert.True(done.Works);
            Assert.False(done.Down);
            Assert.Equal(1, done.Presses);
            Assert.False(pad.Test.ButtonAt(1).Works);
        }

        [Fact]
        public void AWornContact_IsReported_AndFastPressingIsNot()
        {
            var fast = new Pad();
            for (int i = 0; i < 20; i++) fast.Press(0, 40, 45);
            Assert.False(fast.Test.ButtonAt(0).Bounces);

            var worn = new Pad();
            for (int i = 0; i < 2; i++)
            {
                worn.Press(0, 60, 8);
                worn.Press(0, 60, 300);
            }
            Assert.True(worn.Test.ButtonAt(0).Bounces);

            // Once can be a brush of the finger.
            var once = new Pad();
            once.Press(0, 60, 8);
            once.Press(0, 60, 300);
            Assert.False(once.Test.ButtonAt(0).Bounces);
        }

        [Fact]
        public void AStuckButton_IsReported_AndNeverCountsAsWorking()
        {
            var pad = new Pad();
            pad.Test.Reset(true);
            pad.Buttons[3] = true;
            pad.For(ControllerTest.HeldMs - 100);
            Assert.False(pad.Test.ButtonAt(3).Held);
            pad.For(200);
            Assert.True(pad.Test.ButtonAt(3).Held);
            pad.Buttons[3] = false;
            pad.For(10);
            var up = pad.Test.ButtonAt(3);
            Assert.False(up.Held);
            Assert.False(up.Works);
            pad.Press(3, 50, 50);
            Assert.True(pad.Test.ButtonAt(3).Works);
        }

        [Theory]
        [InlineData(0, new[] { ControllerTest.DPadUp })]
        [InlineData(4500, new[] { ControllerTest.DPadUp, ControllerTest.DPadRight })]
        [InlineData(9000, new[] { ControllerTest.DPadRight })]
        [InlineData(13500, new[] { ControllerTest.DPadRight, ControllerTest.DPadDown })]
        [InlineData(18000, new[] { ControllerTest.DPadDown })]
        [InlineData(27000, new[] { ControllerTest.DPadLeft })]
        [InlineData(31500, new[] { ControllerTest.DPadLeft, ControllerTest.DPadUp })]
        [InlineData(36000, new[] { ControllerTest.DPadUp })]
        [InlineData(-1, new int[0])]
        public void TheHat_HoldsTheDirectionsItPointsIn(int hat, int[] held)
        {
            var pad = new Pad { Hat = hat };
            pad.For(5);
            Assert.Equal(held.OrderBy(d => d), new[] { ControllerTest.DPadUp, ControllerTest.DPadRight, ControllerTest.DPadDown, ControllerTest.DPadLeft }
                .Where(d => pad.Test.ButtonAt(d).Down));
        }

        [Fact]
        public void ASoundStick_IsGood_OnceItWentAroundAndCameToRest()
        {
            var pad = new Pad();
            pad.For(500);
            Assert.Equal(Verdict.ToDo, pad.Test.StickAt(0).Verdict);
            pad.Circle(_ => 1);
            pad.Tilt(0.03, 0.02);
            pad.For(500);
            var stick = pad.Test.StickAt(0);
            Assert.Equal(Verdict.Good, stick.Verdict);
            Assert.InRange(stick.Weakest, 0.99, 1.0);
            Assert.Equal(Strings.Instance.Tester_StickGood, TesterViewModel.StickLine(stick));
            // The other stick was never touched.
            Assert.Equal(Verdict.ToDo, pad.Test.StickAt(1).Verdict);
        }

        [Fact]
        public void ADriftingStick_SaysHowFar_AndWhatHidesIt()
        {
            var pad = new Pad();
            pad.Tilt(0.12, 0);
            pad.For(500);
            var stick = pad.Test.StickAt(0);
            Assert.Equal(Verdict.Check, stick.Verdict);
            Assert.Equal(string.Format(Strings.Instance.Tester_StickDrift_Format, 12, 14), TesterViewModel.StickLine(stick));
            // A thumb holding the stick out is not its rest.
            pad.Tilt(0.8, 0);
            pad.For(800);
            Assert.InRange(pad.Test.StickAt(0).Rest, 0.11, 0.13);
        }

        [Fact]
        public void AStickThatFallsShortOneWay_SaysByHowMuch()
        {
            var pad = new Pad();
            pad.Circle(turn => Math.Cos(turn) < -0.9 ? 0.7 : 1);
            pad.Tilt(0, 0);
            pad.For(500);
            var stick = pad.Test.StickAt(0);
            Assert.Equal(Verdict.Check, stick.Verdict);
            Assert.InRange(stick.Weakest, 0.69, 0.71);
            Assert.Contains("70", TesterViewModel.StickLine(stick));
        }

        [Fact]
        public void ATrigger_IsJudgedOnceItIsLetGo()
        {
            var pad = new Pad();
            pad.For(500);
            Assert.Equal(Verdict.ToDo, pad.Test.TriggerAt(0).Verdict);
            pad.Axes[2] = 65535;
            pad.For(600);
            Assert.Equal(Verdict.ToDo, pad.Test.TriggerAt(0).Verdict);
            pad.Axes[2] = 0;
            pad.For(500);
            Assert.Equal(Verdict.Good, pad.Test.TriggerAt(0).Verdict);

            pad.Axes[5] = (int)(65535 * 0.8);
            pad.For(100);
            pad.Axes[5] = 0;
            pad.For(500);
            var weak = pad.Test.TriggerAt(1);
            Assert.Equal(Verdict.Check, weak.Verdict);
            Assert.Equal(string.Format(Strings.Instance.Tester_TriggerReach_Format, 80), TesterViewModel.TriggerLine(weak));

            pad.Axes[2] = (int)(65535 * 0.1);
            pad.For(500);
            var stuck = pad.Test.TriggerAt(0);
            Assert.Equal(Verdict.Check, stuck.Verdict);
            Assert.Equal(string.Format(Strings.Instance.Tester_TriggerRest_Format, 10), TesterViewModel.TriggerLine(stuck));
        }

        [Fact]
        public void StartingOver_ForgetsEverything()
        {
            var pad = new Pad();
            pad.Press(0, 60, 60);
            pad.Circle(_ => 1);
            pad.Test.Reset(true);
            Assert.False(pad.Test.ButtonAt(0).Works);
            Assert.All(pad.Test.ReachOf(0), reach => Assert.Equal(0, reach));
        }

        [Theory]
        [InlineData(InputDeviceType.Gamepad, true)]
        [InlineData(InputDeviceType.Joystick, true)]
        [InlineData(InputDeviceType.Keyboard, true)]
        [InlineData(InputDeviceType.Mouse, false)]
        [InlineData(InputDeviceType.Microphone, false)]
        [InlineData(InputDeviceType.PeripheralLighting, false)]
        public void OnlyDevicesWithButtonsToPress_AreOffered(int capType, bool offered)
            => Assert.Equal(offered, TesterViewModel.Tests(capType));

        [Fact]
        public void APlayStationPad_IsNamedByWhatIsPrintedOnIt()
        {
            var s = Strings.Instance;
            Assert.Equal(s.Btn_Cross, TesterViewModel.LabelOf(0, true, true));
            Assert.Equal("A", TesterViewModel.LabelOf(0, true, false));
            Assert.Equal(s.Btn_DPadUp, TesterViewModel.LabelOf(ControllerTest.DPadUp, true, true));
            // A joystick counts its buttons from 1, as its maker prints them.
            Assert.Equal("1", TesterViewModel.LabelOf(0, false, false));
        }

        private static UserDevice Device(int kind) => new()
        {
            InstanceGuid = Guid.NewGuid(), CapType = kind, IsOnline = true, CapPovCount = kind == InputDeviceType.Gamepad ? 1 : 0,
            Device = new PadMorph.Engine.WebControllerDevice("tester", "Tester probe"),
        };

        [Fact]
        public void ThePage_FollowsAController_ToEverythingWorks()
        {
            RunSta(() =>
            {
                var vm = new TesterViewModel(() => true);
                vm.Build(Device(InputDeviceType.Gamepad));
                Assert.True(vm.IsGamepad);
                Assert.True(vm.IsButtons);
                Assert.NotNull(vm.Art);
                Assert.Equal(Strings.Instance.Btn_LeftTrigger, vm.LeftTrigger.Title);
                Assert.True(vm.Buttons.Count >= 15);
                Assert.All(vm.Buttons, b => Assert.False(string.IsNullOrWhiteSpace(b.Label)));
                Assert.Equal(string.Format(Strings.Instance.Tester_Progress_Format, 0, vm.Buttons.Count), vm.Progress);

                var state = new CustomInputState();
                state.Axis[0] = state.Axis[1] = state.Axis[3] = state.Axis[4] = 32768;
                state.Povs[0] = -1;
                vm.FeedState(state);
                state.Buttons[0] = true;
                vm.FeedState(state);
                vm.Show();
                Assert.True(vm.Buttons[0].IsDown);
                Assert.NotEqual(0UL, vm.Pose.Held);
                state.Buttons[0] = false;
                vm.FeedState(state);
                vm.Show();
                Assert.True(vm.Buttons[0].Works);
                Assert.False(vm.AllGood);
                Assert.Equal(string.Format(Strings.Instance.Tester_Progress_Format, 1, vm.Buttons.Count), vm.Progress);
                vm.Restart();
                Assert.Empty(vm.Buttons);
            });
        }

        [Fact]
        public void AKeyboard_ShowsItsKeys_AndSpaceMarksSpace()
        {
            RunSta(() =>
            {
                var vm = new TesterViewModel(() => false);
                vm.Build(Device(InputDeviceType.Keyboard));
                Assert.True(vm.IsKeyboard);
                Assert.False(vm.IsGamepad);
                Assert.Null(vm.Art);
                var space = vm.Buttons.Single(b => b.Slot == 0x20);
                var state = new CustomInputState();
                vm.FeedState(state);
                state.Buttons[0x20] = true;
                vm.FeedState(state);
                state.Buttons[0x20] = false;
                vm.FeedState(state);
                vm.Show();
                Assert.True(space.Works);
                Assert.Equal(1, vm.Buttons.Count(b => b.Works));
            });
        }

        [Fact]
        public void EveryChoiceABoxShowsByATemplate_HasAWordForAScreenReader()
        {
            // UI Automation reads a box's pick by ToString, and an assistant
            // reads its choices the same way. Without one both hear the
            // class's name (seen 2026-12-27 on Opposite Buttons' mode).
            Assert.Equal("Neutral", new SocdModeOption { Value = "Neutral", Name = "Neutral" }.ToString());
            Assert.All(MappingSourceItem.KindOptions, kind => Assert.Equal(kind.Name, kind.ToString()));
        }
    }
}
