using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PadMorph.Common;
using PadMorph.Common.Input;
using PadMorph.Controls;
using PadMorph.Engine;
using PadMorph.Engine.Data;
using PadMorph.Models2D;
using PadMorph.Resources.Strings;
using PadMorph.Services;
using PadMorph.Views;

namespace PadMorph.ViewModels
{
    /// <summary>The Controller Tester page: one device at a time, what it
    /// sends as it sends it, and what the test has found so far
    /// (<see cref="ControllerTest"/>). While the page shows, a thread reads
    /// the device's newest state about every millisecond, since a tap or a
    /// contact that repeats by itself falls between two frames, and the page
    /// draws what was found on its own timer.</summary>
    public sealed class TesterViewModel : ObservableObject
    {
        /// <summary>A device the page offers.</summary>
        public sealed class DeviceChoice
        {
            public Guid Id { get; init; }
            public string Name { get; init; }
            internal bool IsController { get; init; }
            public override string ToString() => Name;
        }

        /// <summary>One button, key or D-pad direction.</summary>
        public sealed class ButtonItem : ObservableObject
        {
            internal int Slot { get; init; }

            private string _label = string.Empty;
            public string Label { get => _label; internal set => SetProperty(ref _label, value); }

            /// <summary>Where a key stands on the keyboard's picture.</summary>
            public double X { get; init; }
            public double Y { get; init; }
            public double KeyWidth { get; init; }
            public double KeyHeight { get; init; }

            private bool _isDown, _works, _isFaulty;
            private int _presses;
            public bool IsDown { get => _isDown; private set => SetProperty(ref _isDown, value); }
            public bool Works { get => _works; private set => SetProperty(ref _works, value); }
            public bool IsFaulty { get => _isFaulty; private set => SetProperty(ref _isFaulty, value); }
            public int Presses { get => _presses; private set => SetProperty(ref _presses, value); }

            internal void Show(ControllerTest.ButtonState state)
            {
                IsDown = state.Down;
                Works = state.Works;
                IsFaulty = state.Bounces || state.Held;
                Presses = state.Presses;
            }
        }

        /// <summary>One stick or trigger: its picture's numbers and its line.</summary>
        public sealed class PartItem : ObservableObject
        {
            private string _title = string.Empty, _line = string.Empty;
            private bool _isGood, _needsCheck;
            private double _value;
            private StickPicture _picture = StickPicture.Rest;
            public string Title { get => _title; internal set => SetProperty(ref _title, value); }
            public string Line { get => _line; internal set => SetProperty(ref _line, value); }
            public bool IsGood { get => _isGood; internal set => SetProperty(ref _isGood, value); }
            public bool NeedsCheck { get => _needsCheck; internal set => SetProperty(ref _needsCheck, value); }
            public double Value { get => _value; internal set => SetProperty(ref _value, value); }
            public StickPicture Picture { get => _picture; internal set => SetProperty(ref _picture, value); }

            internal void Judge(ControllerTest.Verdict verdict, string line)
            {
                IsGood = verdict == ControllerTest.Verdict.Good;
                NeedsCheck = verdict == ControllerTest.Verdict.Check;
                Line = line;
            }
        }

        private readonly ControllerTest _test = new();
        private readonly Func<bool> _engineRuns;
        private volatile UserDevice _device;
        private volatile bool _sampling;
        private Thread _sampler;
        private bool _layoutIsGamepad;
        private ISdlInputDevice _builtFrom;

        internal TesterViewModel(Func<bool> engineRuns) => _engineRuns = engineRuns;

        public ObservableCollection<DeviceChoice> Devices { get; } = new();
        public ObservableCollection<ButtonItem> Buttons { get; } = new();
        public PartItem LeftStick { get; } = new();
        public PartItem RightStick { get; } = new();
        public PartItem LeftTrigger { get; } = new();
        public PartItem RightTrigger { get; } = new();

        private DeviceChoice _selected;
        public DeviceChoice Selected
        {
            get => _selected;
            set { if (SetProperty(ref _selected, value)) Restart(); }
        }

        private bool _hasDevice, _isKeyboard, _isGamepad, _engineOff, _hasRumble, _allGood;
        private string _progress = string.Empty, _problems = string.Empty;
        private LiveArt _art;
        private StagePose _pose;

        public bool HasDevice { get => _hasDevice; private set { if (SetProperty(ref _hasDevice, value)) OnPropertyChanged(nameof(NoDevice)); } }
        public bool NoDevice => !_hasDevice;
        public bool IsKeyboard { get => _isKeyboard; private set { if (SetProperty(ref _isKeyboard, value)) OnPropertyChanged(nameof(IsButtons)); } }
        public bool IsButtons => !_isKeyboard;
        public bool IsGamepad { get => _isGamepad; private set => SetProperty(ref _isGamepad, value); }
        public bool EngineOff { get => _engineOff; private set => SetProperty(ref _engineOff, value); }
        public bool HasRumble { get => _hasRumble; private set => SetProperty(ref _hasRumble, value); }
        public bool AllGood { get => _allGood; private set => SetProperty(ref _allGood, value); }

        /// <summary>How many buttons were seen to work.</summary>
        public string Progress { get => _progress; private set => SetProperty(ref _progress, value); }

        /// <summary>What was found wrong with the buttons, a line each, or nothing.</summary>
        public string Problems { get => _problems; private set { if (SetProperty(ref _problems, value)) OnPropertyChanged(nameof(HasProblems)); } }
        public bool HasProblems => _problems.Length > 0;

        public LiveArt Art { get => _art; private set { if (SetProperty(ref _art, value)) { OnPropertyChanged(nameof(Picture)); OnPropertyChanged(nameof(HasPicture)); } } }
        public System.Windows.Media.ImageSource Picture => _art?.Still;
        public bool HasPicture => _art != null;
        public StagePose Pose { get => _pose; private set => SetProperty(ref _pose, value); }

        /// <summary>The page came into view or left it. Nothing reads or
        /// draws while it is away.</summary>
        internal void SetShown(bool shown)
        {
            if (shown == _sampling) return;
            _sampling = shown;
            if (!shown) return;
            RefreshDevices();
            _sampler = new Thread(Sample) { IsBackground = true, Name = "Controller tester" };
            _sampler.Start();
        }

        private void Sample()
        {
            CustomInputState last = null;
            var me = Thread.CurrentThread;
            // Shown again before this thread saw it was hidden, another took over.
            while (_sampling && ReferenceEquals(_sampler, me))
            {
                var state = _device?.InputState;
                if (state != null && !ReferenceEquals(state, last))
                {
                    last = state;
                    lock (_test) FeedState(state);
                }
                // The same state still counts as time gone by at rest.
                Thread.Sleep(1);
            }
        }

        // Which of a keyboard's keys are down, by key. The two Shifts and the like
        // report under more than one number.
        private readonly bool[] _keys = new bool[ControllerTest.DPadUp];
        private int[] _keySlots = Array.Empty<int>();

        internal void FeedState(CustomInputState state)
        {
            long now = Environment.TickCount64;
            if (_keySlots.Length > 0)
            {
                foreach (int key in _keySlots) _keys[key] = KeyboardKeyItem.IsVKeyPressed(state.Buttons, key);
                _test.Feed(now, _keys, -1, null);
                return;
            }
            _test.Feed(now, state.Buttons, state.Povs is { Length: > 0 } hats ? hats[0] : -1, state.Axis);
        }

        /// <summary>Whether the page tests a device of this kind: one with
        /// buttons a person presses.</summary>
        internal static bool Tests(int capType) => capType is InputDeviceType.Gamepad or InputDeviceType.Joystick
            or InputDeviceType.Driving or InputDeviceType.Flight or InputDeviceType.FirstPerson
            or InputDeviceType.Supplemental or InputDeviceType.Keyboard or InputDeviceType.Program;

        /// <summary>Lists the connected devices, controllers first. The one
        /// under test stays picked while it is connected.</summary>
        internal void RefreshDevices()
        {
            var found = new List<DeviceChoice>();
            var devices = SettingsManager.UserDevices;
            if (devices?.Items != null)
                lock (devices.SyncRoot)
                    foreach (var ud in devices.Items)
                        if (ud is { IsOnline: true } && Tests(ud.CapType))
                            found.Add(new DeviceChoice
                            {
                                Id = ud.InstanceGuid,
                                Name = NameOf(ud),
                                IsController = ud.CapType != InputDeviceType.Keyboard,
                            });
            found = found.OrderByDescending(d => d.IsController).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (!found.Select(d => (d.Id, d.Name)).SequenceEqual(Devices.Select(d => (d.Id, d.Name))))
            {
                var keep = _selected?.Id;
                // The box writes null back as its list empties.
                _selected = null;
                Devices.Clear();
                foreach (var each in found) Devices.Add(each);
                var pick = found.FirstOrDefault(d => d.Id == keep);
                _selected = pick ?? found.FirstOrDefault();
                OnPropertyChanged(nameof(Selected));
                if (pick == null) Restart();
            }
            else if (_selected == null && Devices.Count > 0) Selected = Devices[0];
            HasDevice = Devices.Count > 0;
            // A device that reconnected can carry other controls.
            if (_device != null && !ReferenceEquals(_device.Device, _builtFrom)) Restart();
        }

        private static string NameOf(UserDevice ud)
            => !string.IsNullOrWhiteSpace(ud.DisplayName) ? ud.DisplayName
                : !string.IsNullOrWhiteSpace(ud.ProductName) ? ud.ProductName : ud.InstanceName;

        /// <summary>Starts the test over for the picked device.</summary>
        internal void Restart()
        {
            UserDevice ud = null;
            var devices = SettingsManager.UserDevices;
            if (_selected != null && devices?.Items != null)
                lock (devices.SyncRoot) ud = devices.Items.FirstOrDefault(d => d.InstanceGuid == _selected.Id);
            Build(ud);
        }

        internal void Build(UserDevice ud)
        {
            lock (_test)
            {
                _device = ud;
                _builtFrom = ud?.Device;
                IsKeyboard = ud?.CapType == InputDeviceType.Keyboard;
                _layoutIsGamepad = ud != null && !IsKeyboard && InputService.ShowsGamepadTest(ud);
                _test.Reset(_layoutIsGamepad);
                _keySlots = IsKeyboard ? KeyboardKeyItem.BuildLayout().Select(k => k.VKeyIndex).Where(k => k is >= 0 and < ControllerTest.DPadUp).Distinct().ToArray() : Array.Empty<int>();
            }
            IsGamepad = _layoutIsGamepad;
            HasRumble = ud?.Device is { HasRumble: true };
            Buttons.Clear();
            if (IsKeyboard)
                foreach (var key in KeyboardKeyItem.BuildLayout())
                    Buttons.Add(new ButtonItem { Slot = key.VKeyIndex, Label = key.Label, X = key.X, Y = key.Y, KeyWidth = key.KeyWidth, KeyHeight = key.KeyHeight });
            else if (ud != null)
            {
                foreach (int index in InputService.ResolveButtonIndices(ud))
                    if (index < ControllerTest.DPadUp) Buttons.Add(new ButtonItem { Slot = index });
                if (ud.CapPovCount > 0)
                    foreach (int way in new[] { ControllerTest.DPadUp, ControllerTest.DPadDown, ControllerTest.DPadLeft, ControllerTest.DPadRight })
                        Buttons.Add(new ButtonItem { Slot = way });
            }
            Art = _layoutIsGamepad ? ArtOf(ud) : null;
            Rename();
            Show();
        }

        /// <summary>The device's own picture, or a plain Xbox controller for
        /// one PadMorph has no art of.</summary>
        private static LiveArt ArtOf(UserDevice ud)
        {
            try
            {
                var (folder, _) = StagePictures.ForDevice(ud.VendorId, ud.ProdId);
                return StagePictures.LiveArtFor(StagePictures.FirstPath(string.IsNullOrEmpty(folder) ? "XBOXSERIES" : folder));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Every name in the interface's language.</summary>
        internal void Rename()
        {
            var s = Strings.Instance;
            LeftStick.Title = s.Home_Stage_LeftStick;
            RightStick.Title = s.Home_Stage_RightStick;
            LeftTrigger.Title = s.Btn_LeftTrigger;
            RightTrigger.Title = s.Btn_RightTrigger;
            if (IsKeyboard) return;
            bool sony = _device?.VendorId == 0x054C;
            foreach (var button in Buttons) button.Label = LabelOf(button.Slot, _layoutIsGamepad, sony);
        }

        internal static string LabelOf(int slot, bool gamepad, bool sony)
        {
            var s = Strings.Instance;
            switch (slot)
            {
                case ControllerTest.DPadUp: return s.Btn_DPadUp;
                case ControllerTest.DPadDown: return s.Btn_DPadDown;
                case ControllerTest.DPadLeft: return s.Btn_DPadLeft;
                case ControllerTest.DPadRight: return s.Btn_DPadRight;
            }
            // A PlayStation pad's buttons go by what is printed on them.
            if (gamepad && sony)
                switch (slot)
                {
                    case 0: return s.Btn_Cross;
                    case 1: return s.Btn_Circle;
                    case 2: return s.Btn_Square;
                    case 3: return s.Btn_Triangle;
                    case 4: return s.Btn_L1;
                    case 5: return s.Btn_R1;
                    case 6: return s.Btn_Share;
                    case 7: return s.Btn_Options;
                    case 8: return s.Btn_L3;
                    case 9: return s.Btn_R3;
                    case 10: return s.Btn_PS;
                }
            return gamepad ? MappingDisplayResolver.LocalizeObjectName(GamepadObjectNames.Button(slot))
                : (slot + 1).ToString(CultureInfo.CurrentCulture);
        }

        /// <summary>The role each of SDL's buttons lights on the picture.</summary>
        private static readonly string[] s_roles =
        {
            "ButtonA", "ButtonB", "ButtonX", "ButtonY", "LeftShoulder", "RightShoulder", "ButtonBack", "ButtonStart",
            "LeftThumbButton", "RightThumbButton", "ButtonGuide", "ButtonShare",
        };

        private static ulong BitOf(string role)
        {
            var roles = ControllerModelView.ButtonRoles;
            for (int i = 0; i < roles.Count; i++) if (roles[i] == role) return 1UL << i;
            return 0;
        }

        /// <summary>Draws what the test holds now.</summary>
        internal void Show()
        {
            var s = Strings.Instance;
            EngineOff = HasDevice && !_engineRuns();
            int works = 0;
            ulong held = 0;
            List<string> problems = null;
            foreach (var item in Buttons)
            {
                var state = _test.ButtonAt(item.Slot);
                item.Show(state);
                if (state.Works) works++;
                if (state.Bounces) (problems ??= new()).Add(string.Format(CultureInfo.CurrentCulture, s.Tester_Bounce_Format, item.Label));
                if (state.Held) (problems ??= new()).Add(string.Format(CultureInfo.CurrentCulture, s.Tester_Held_Format, item.Label));
                if (state.Down && _layoutIsGamepad)
                    held |= item.Slot switch
                    {
                        ControllerTest.DPadUp => BitOf("DPadUp"),
                        ControllerTest.DPadDown => BitOf("DPadDown"),
                        ControllerTest.DPadLeft => BitOf("DPadLeft"),
                        ControllerTest.DPadRight => BitOf("DPadRight"),
                        int at when at < s_roles.Length => BitOf(s_roles[at]),
                        _ => 0,
                    };
            }
            Progress = string.Format(CultureInfo.CurrentCulture, s.Tester_Progress_Format, works, Buttons.Count);
            Problems = problems == null ? string.Empty : string.Join(Environment.NewLine, problems);
            bool sound = Buttons.Count > 0 && works == Buttons.Count && problems == null;
            if (_layoutIsGamepad)
            {
                var left = _test.StickAt(0);
                var right = _test.StickAt(1);
                var pullLeft = _test.TriggerAt(0);
                var pullRight = _test.TriggerAt(1);
                ShowStick(LeftStick, left, 0);
                ShowStick(RightStick, right, 1);
                ShowTrigger(LeftTrigger, pullLeft);
                ShowTrigger(RightTrigger, pullRight);
                sound &= LeftStick.IsGood && RightStick.IsGood && LeftTrigger.IsGood && RightTrigger.IsGood;
                static short Tilt(double way) => (short)Math.Round(way * 32767);
                Pose = new StagePose(Tilt(left.X), Tilt(-left.Y), Tilt(right.X), Tilt(-right.Y), pullLeft.Value, pullRight.Value, held);
            }
            AllGood = sound;
        }

        private void ShowStick(PartItem item, ControllerTest.StickState state, int index)
        {
            item.Picture = new StickPicture(state.X, state.Y, _test.ReachOf(index));
            item.Judge(state.Verdict, StickLine(state));
        }

        private static void ShowTrigger(PartItem item, ControllerTest.TriggerState state)
        {
            item.Value = state.Value;
            item.Judge(state.Verdict, TriggerLine(state));
        }

        private static int Percent(double part) => (int)Math.Round(part * 100);

        internal static string StickLine(ControllerTest.StickState state)
        {
            var s = Strings.Instance;
            string drift = state.Drifts
                ? string.Format(CultureInfo.CurrentCulture, s.Tester_StickDrift_Format, Percent(state.Rest), Percent(state.Rest) + 2) : null;
            string reach = state.FallsShort
                ? string.Format(CultureInfo.CurrentCulture, s.Tester_StickReach_Format, Percent(state.Weakest)) : null;
            if (drift != null && reach != null) return drift + " " + reach;
            return drift ?? reach ?? (state.Verdict == ControllerTest.Verdict.Good ? s.Tester_StickGood : s.Tester_StickToDo);
        }

        internal static string TriggerLine(ControllerTest.TriggerState state)
        {
            var s = Strings.Instance;
            return state.Verdict switch
            {
                ControllerTest.Verdict.Good => s.Tester_TriggerGood,
                ControllerTest.Verdict.Check when state.StaysOn => string.Format(CultureInfo.CurrentCulture, s.Tester_TriggerRest_Format, Percent(state.Rest)),
                ControllerTest.Verdict.Check => string.Format(CultureInfo.CurrentCulture, s.Tester_TriggerReach_Format, Percent(state.Most)),
                _ => s.Tester_TriggerToDo,
            };
        }
    }
}
