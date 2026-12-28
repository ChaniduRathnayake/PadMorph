using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using PadMorph.Engine;
using PadMorph.Engine.Common.Mapping;
using PadMorph.Engine.Data;
using PadMorph.ViewModels;
using Xunit;

namespace PadMorph.Tests
{
    /// <summary>Turbo, Long Press, Short Press and Double Press in a mapping's
    /// Mode picker.</summary>
    public sealed class PressModeSourceKindTests
    {
        private readonly SourceKindRuntime _rt = new();
        private double _now = 1000;

        public PressModeSourceKindTests() => _rt.PressClock = () => _now;

        private static MappingSource Src(string kind, int ms = 0) => new() { Kind = kind, Descriptor = "Button 0", ParamPressMs = ms };

        /// <summary>One frame, <paramref name="ms"/> after the last.</summary>
        private bool At(MappingSource src, bool down, double ms = 1, params bool[] others)
        {
            _rt.FrameSeq++;
            _now += ms;
            bool on = Read(src, down);
            foreach (bool other in others) on |= Read(src, other);
            return on;
        }

        private bool Read(MappingSource src, bool down)
        {
            var s = new CustomInputState();
            s.Buttons[0] = down;
            return SourceEvaluator.EvaluateForButtonTarget(s, src, 50, 0, "ButtonA", 0, _rt, 0.001);
        }

        [Fact]
        public void Turbo_IsOnForTheFirstHalfOfEachPeriod_WhileHeld()
        {
            var src = Src("Turbo", 100);
            Assert.False(At(src, false));
            Assert.True(At(src, true));
            Assert.True(At(src, true, 49));
            Assert.False(At(src, true, 2));
            Assert.False(At(src, true, 48));
            Assert.True(At(src, true, 2));
            Assert.False(At(src, false));
            // Each press starts a period of its own.
            Assert.True(At(src, true, 60));
        }

        [Fact]
        public void LongPress_ComesOnAfterItsTime_AndEndsWithTheInput()
        {
            var src = Src("LongPress");
            At(src, false);
            Assert.False(At(src, true));
            Assert.False(At(src, true, 399));
            Assert.True(At(src, true, 1));
            Assert.True(At(src, true, 5000));
            Assert.False(At(src, false));
        }

        [Fact]
        public void ShortPress_PulsesOnceAPressEndsInTime()
        {
            var src = Src("ShortPress");
            At(src, false);
            Assert.False(At(src, true));
            Assert.False(At(src, true, 200));
            Assert.False(At(src, false));
            Assert.True(At(src, false));
            Assert.True(At(src, false, SourceKindRuntime.ShortPressPulseMs - 1));
            Assert.False(At(src, false, 2));
            // Held past its time, it is no short press.
            At(src, true);
            At(src, true, 401);
            At(src, false);
            Assert.False(At(src, false));
        }

        [Fact]
        public void ALongAndAShortPressOnOneButton_NeverBothComeOn_AndOneAlwaysDoes()
        {
            foreach (int held in new[] { 1, 200, 398, 399, 400, 401, 900 })
            {
                bool any(string kind)
                {
                    var src = Src(kind);
                    _rt.ResetForSlot(0);
                    bool on = At(src, false);
                    on |= At(src, true);
                    on |= At(src, true, held);
                    on |= At(src, false);
                    return on | At(src, false);
                }
                Assert.True(any("LongPress") ^ any("ShortPress"), held + " ms");
            }
        }

        [Fact]
        public void DoublePress_IsTheSecondPressInsideTheWindow_AndAThirdStartsANewPair()
        {
            var src = Src("DoublePress");
            At(src, false);
            Assert.False(At(src, true));
            At(src, false, 50);
            Assert.True(At(src, true, 50));
            Assert.True(At(src, true, 5000));
            Assert.False(At(src, false));
            Assert.False(At(src, true, 10));
            At(src, false);
            // Too late for a pair.
            Assert.False(At(src, true, 400));
        }

        [Theory]
        [InlineData("ShortPress")]
        [InlineData("DoublePress")]
        public void AnInputDownBeforeReadsBegin_IsNoPress(string kind)
        {
            var src = Src(kind);
            Assert.False(At(src, true));
            Assert.False(At(src, false));
            Assert.False(At(src, false));
            // The first press since is the first of a pair.
            Assert.False(At(src, true));
        }

        [Fact]
        public void AFrameWithNoRead_PutsTheModeAtRest()
        {
            var src = Src("LongPress");
            At(src, false);
            At(src, true);
            Assert.True(At(src, true, 500));
            _rt.FrameSeq++;
            Assert.False(At(src, true));
            Assert.True(At(src, true, 400));
        }

        [Fact]
        public void TwoDevicesReadInOneFrame_AreOnePress()
        {
            var src = Src("DoublePress");
            At(src, false, 1, false);
            Assert.False(At(src, true, 1, true));
            Assert.False(At(src, false, 1, true));
            Assert.False(At(src, false, 1, false));
            Assert.True(At(src, false, 1, true));
        }

        [Fact]
        public void AStickAndATriggerRow_GoToFullScale()
        {
            var down = new CustomInputState();
            down.Buttons[0] = true;
            var src = Src("LongPress", 20);
            float axis() => SourceEvaluator.EvaluateForBipolarAxisTarget(down, src, 0, "LeftThumbAxisX", 0, _rt, 0.001);
            float pull() => SourceEvaluator.EvaluateForTriggerTarget(down, src, 0, "LeftTrigger", 0, _rt, 0.001);
            _rt.FrameSeq++;
            Assert.Equal((0f, 0f), (axis(), pull()));
            _rt.FrameSeq++;
            _now += 30;
            Assert.Equal((1f, 1f), (Math.Abs(axis()), pull()));
        }

        [Fact]
        public void TheEditorKeepsTheModeAndItsTime_AndAnotherModeStartsAtItsOwn()
        {
            var item = MappingSourceItem.FromDomain(Src("Turbo", 60));
            Assert.Equal(60, item.ParamPressMs);
            Assert.Equal(60, item.ToDomain().ParamPressMs);
            Assert.Equal("Turbo", item.ToDomain().Kind);
            item.Kind = "LongPress";
            Assert.Equal(400, item.ParamPressMs);
            Assert.Equal(0, item.ToDomain().ParamPressMs);
            item.ParamPressMs = 3;
            Assert.Equal(MappingSource.MinPressMs, item.ParamPressMs);
            item.ResetSettingCommand.Execute(nameof(MappingSourceItem.ParamPressMs));
            Assert.Equal(400, item.ParamPressMs);
            foreach (string kind in new[] { "Turbo", "LongPress", "ShortPress", "DoublePress" })
                Assert.Contains(MappingSourceItem.KindOptions, k => k.Value == kind);
        }

        [Fact]
        public void ARowsFirstSource_LoadsItsModeAndTime()
        {
            var item = new MappingItem("A", "ButtonA", MappingCategory.Buttons);
            item.LoadPrimaryKind(Src("DoublePress", 250));
            Assert.Equal(("DoublePress", 250), (item.PrimaryKindSource.Kind, item.PrimaryKindSource.ParamPressMs));
            item.LoadPrimaryKind(null);
            Assert.Equal("Direct", item.PrimaryKindSource.Kind);
        }

        [Fact]
        public void TheTimeIsWrittenOnlyWhenSet()
        {
            string Xml(MappingSource s)
            {
                using var w = new StringWriter();
                new XmlSerializer(typeof(MappingSource)).Serialize(w, s);
                return w.ToString();
            }
            Assert.DoesNotContain("ParamPressMs", Xml(new MappingSource()));
            Assert.Contains("ParamPressMs=\"60\"", Xml(Src("Turbo", 60)));
        }
    }
}
