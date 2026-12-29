using System;
using System.Linq;
using System.Reflection;
using PadMorph.Common.Input;
using PadMorph.Engine;
using PadMorph.Engine.Data;
using PadMorph.Services;
using PadMorph.ViewModels;
using PadMorph.Views;
using Xunit;

namespace PadMorph.Tests
{
    /// <summary>Click a control, press a key: the whole of mapping a key,
    /// with no keyboard added to the controller first.</summary>
    [Collection("SettingsManagerStatics")]
    public class KeyboardClickToMapTests
    {
        private const int KeyI = 0x49, KeyA = 0x41, KeyD = 0x44, KeyJ = 0x4A;

        private sealed class Session : IDisposable
        {
            private readonly DeviceCollection _devices = SettingsManager.UserDevices;
            private readonly SettingsCollection _settings = SettingsManager.UserSettings;
            private static readonly MethodInfo Poll = typeof(RecorderService).GetMethod("PollTick", BindingFlags.Instance | BindingFlags.NonPublic);
            public MainViewModel ViewModel { get; } = new();
            public RecorderService Recorder { get; }
            public UserDevice All { get; }
            public PadViewModel Pad => ViewModel.Pads[0];
            public List<(int Pad, Guid Keyboard)> Assigned { get; } = new();

            public Session(VirtualControllerType type = VirtualControllerType.Xbox)
            {
                SettingsManager.UserDevices = new DeviceCollection();
                SettingsManager.UserSettings = new SettingsCollection();
                All = Keyboard(RecorderService.AllKeyboardsPath);
                Pad.OutputType = type;
                Recorder = new RecorderService(ViewModel) { AssignKeyboard = (pad, guid) => Assigned.Add((pad, guid)) };
            }

            public UserDevice Keyboard(string path)
            {
                var ud = new UserDevice
                {
                    InstanceGuid = Guid.NewGuid(), ProductName = "Keyboard", DevicePath = path, IsOnline = true,
                    CapType = InputDeviceType.Keyboard, InputState = new CustomInputState(),
                };
                lock (SettingsManager.UserDevices.SyncRoot) SettingsManager.UserDevices.Items.Add(ud);
                return ud;
            }

            public void OnSlot(UserDevice ud)
                => Pad.MappedDevices.Add(new PadViewModel.MappedDeviceInfo { InstanceGuid = ud.InstanceGuid, Name = "Keyboard", IsOnline = true });

            public MappingItem Row(string target) => Pad.Mappings.Single(m => m.TargetSettingName == target);
            public void Tick() => Poll.Invoke(Recorder, new object[] { null, EventArgs.Empty });

            public void Dispose()
            {
                if (Recorder.IsRecording) Recorder.CancelRecording();
                SettingsManager.UserDevices = _devices;
                SettingsManager.UserSettings = _settings;
            }
        }

        [Fact]
        public void AKeyMapsAControlOfAControllerWithNoDevice()
        {
            using var s = new Session();
            var wanted = new List<bool>();
            s.Recorder.KeyboardWanted += wanted.Add;
            var row = s.Row("ButtonX");
            s.Recorder.StartRecording(row, 0);
            Assert.True(s.Recorder.IsRecordingMapping);
            s.Tick();
            s.All.InputState.Buttons[KeyI] = true;
            s.Tick();
            // A quick tap is let go before the next look.
            s.All.InputState.Buttons[KeyI] = false;
            s.Tick();

            Assert.False(s.Recorder.IsRecording);
            Assert.Equal("Button " + KeyI, row.SourceDescriptor);
            Assert.Equal(s.All.InstanceGuid.ToString(), row.PrimarySourceDeviceGuid);
            s.Recorder.AssignOwedKeyboards();
            s.Recorder.AssignOwedKeyboards();
            Assert.Equal(new[] { (0, s.All.InstanceGuid) }, s.Assigned);
            Assert.Equal(new[] { true, false }, wanted);
        }

        [Fact]
        public void AKeyMapsWhenTheEngineHasReadNoneYet()
        {
            using var s = new Session();
            s.All.InputState = null;
            var row = s.Row("ButtonX");
            s.Recorder.StartRecording(row, 0);
            s.Tick();
            s.All.InputState = new CustomInputState();
            s.All.InputState.Buttons[KeyI] = true;
            s.Tick();
            s.Tick();
            Assert.Equal("Button " + KeyI, row.SourceDescriptor);
        }

        [Fact]
        public void ACanceledRecordingAddsNoKeyboard()
        {
            using var s = new Session();
            s.Recorder.StartRecording(s.Row("ButtonX"), 0);
            s.Tick();
            s.Recorder.CancelRecording();
            s.Recorder.AssignOwedKeyboards();
            Assert.Empty(s.Assigned);
        }

        [Fact]
        public void AKeyboardTheControllerHasKeepsItsOwnKeys()
        {
            using var s = new Session();
            var own = s.Keyboard(@"\\?\HID#own");
            s.OnSlot(own);
            var row = s.Row("ButtonX");
            s.Recorder.StartRecording(row, 0);
            s.All.InputState.Buttons[KeyI] = true;   // the merged one is read first
            s.Tick();
            own.InputState.Buttons[KeyI] = true;
            s.Tick();
            Assert.Equal(own.InstanceGuid.ToString(), row.PrimarySourceDeviceGuid);
            s.Recorder.AssignOwedKeyboards();
            Assert.Empty(s.Assigned);
        }

        [Fact]
        public void TheAssignmentWaitsForMapAll()
        {
            using var s = new Session();
            bool mapAll = true;
            s.Recorder.HoldAssignments = () => mapAll;
            s.Recorder.StartRecording(s.Row("ButtonX"), 0);
            s.All.InputState.Buttons[KeyI] = true;
            s.Tick(); s.Tick();
            s.Recorder.AssignOwedKeyboards();
            Assert.Empty(s.Assigned);
            mapAll = false;
            s.Recorder.AssignOwedKeyboards();
            Assert.Single(s.Assigned);
        }

        [Fact]
        public void AVirtualKeyboardDoesNotHearTheKeyboardUnasked()
        {
            using var s = new Session(VirtualControllerType.KeyboardMouse);
            s.Recorder.StartRecording(s.Pad.Mappings.First(), 0);
            Assert.False(s.Recorder.IsRecording);
        }

        private static void Press(Session s, MappingItem row, int key, bool negative)
        {
            MappingSourceItem extra = new() { Kind = "Direct" };
            void Done(object _, RecordingResult r) => PictureDirection.Place(r.Mapping, r.ExtraSource, r.Type, negative);
            s.Recorder.RecordingCompleted += Done;
            s.Recorder.StartRecordingExtraSource(row, extra, 0, negRecording: negative);
            s.All.InputState.Buttons[key] = true;
            s.Tick(); s.Tick();
            s.All.InputState.Buttons[key] = false;
            s.Recorder.RecordingCompleted -= Done;
        }

        /// <summary>Every direction the row holds, as key and sign.</summary>
        private static string[] Directions(MappingItem row)
        {
            var found = new List<string>();
            if (!string.IsNullOrEmpty(row.SourceDescriptor)) found.Add(row.SourceDescriptor);
            found.AddRange(row.ExtraSources.Select(x => (x.Invert ? "I" : "") + x.Descriptor));
            return found.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void EachStickDirectionTakesOneKeyInEitherOrder(bool negativeFirst)
        {
            using var s = new Session();
            var row = s.Row("LeftThumbAxisX");
            Press(s, row, negativeFirst ? KeyA : KeyD, negativeFirst);
            Press(s, row, negativeFirst ? KeyD : KeyA, !negativeFirst);
            Assert.Equal(new[] { "Button " + KeyD, "IButton " + KeyA }, Directions(row));
            // A direction mapped again drops its old key, not the other's.
            Press(s, row, KeyJ, negative: true);
            Assert.Equal(new[] { "Button " + KeyD, "IButton " + KeyJ }, Directions(row));
            Press(s, row, KeyI, negative: false);
            Assert.Equal(new[] { "Button " + KeyI, "IButton " + KeyJ }, Directions(row));
        }

        [Fact]
        public void AKeyJoinsAStickAndLeavesTheStick()
        {
            using var s = new Session();
            var row = s.Row("LeftThumbAxisX");
            row.LoadDescriptor("Axis 0");
            Press(s, row, KeyA, negative: true);
            Press(s, row, KeyD, negative: false);
            Press(s, row, KeyJ, negative: true);
            Assert.Equal(new[] { "Axis 0", "Button " + KeyD, "IButton " + KeyJ }, Directions(row));
        }

        [Fact]
        public void TheTagSaysTheKey()
        {
            using var s = new Session();
            var row = s.Row("ButtonX");
            Assert.Equal("X", ChipKeys.LabelOf(row));
            s.Recorder.StartRecording(row, 0);
            s.All.InputState.Buttons[KeyI] = true;
            s.Tick(); s.Tick();
            row.SetResolvedSourceText("I");
            Assert.Equal("X · I", ChipKeys.LabelOf(row));
        }
    }
}
