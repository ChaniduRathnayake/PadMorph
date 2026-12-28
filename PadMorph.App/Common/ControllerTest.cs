using System;

namespace PadMorph.Common
{
    /// <summary>What the Controller Tester measures on one device: which
    /// buttons came down and went up again, buttons that repeat by themselves,
    /// how well a stick centers and how far it reaches all around, and a
    /// trigger's travel. It takes readings with their time and knows nothing
    /// of devices, threads or the interface, so a test can feed it any
    /// controller. The page's sampler feeds it from its own thread and the
    /// page reads it, so every member takes the lock.</summary>
    internal sealed class ControllerTest
    {
        /// <summary>The D-pad's four directions follow the device's buttons.</summary>
        internal const int DPadUp = 256, DPadRight = 257, DPadDown = 258, DPadLeft = 259;
        internal const int Slots = 260;

        /// <summary>A finger lifts and presses again no sooner than some 50
        /// ms. A contact that comes back sooner than this did it by itself.</summary>
        internal const int BounceMs = 25;

        /// <summary>One such repeat can be a brush of the finger. A worn
        /// contact does it again.</summary>
        internal const int BouncesToReport = 2;

        /// <summary>A button down from the first reading on is reported after
        /// this long. Before it, the user may still be letting go.</summary>
        internal const int HeldMs = 5000;

        /// <summary>A stick or trigger is at rest once it has kept still this long.</summary>
        internal const int RestMs = 400;

        /// <summary>A resting stick farther out than this is reported. Most
        /// healthy sticks rest within some 5 percent.</summary>
        internal const double DriftLimit = 0.08;

        /// <summary>A stick that reaches less than this somewhere is reported.</summary>
        internal const double ReachLimit = 0.90;

        /// <summary>A trigger counts as full from here and as let go under
        /// <see cref="TriggerRestLimit"/>.</summary>
        internal const double TriggerFull = 0.97, TriggerRestLimit = 0.03;

        /// <summary>The directions a stick's edge is measured in.</summary>
        internal const int Directions = 24;

        internal enum Verdict { ToDo, Good, Check }

        internal readonly record struct ButtonState(bool Down, int Presses, bool Works, bool Bounces, bool Held);

        /// <summary>A stick's reading: where it is, each way -1 to 1 and down
        /// positive, how far it rests from center or -1 before it has come to
        /// rest, its weakest reach or -1 before every direction was tried.</summary>
        internal readonly record struct StickState(double X, double Y, double Rest, double Weakest, Verdict Verdict)
        {
            internal bool Drifts => Rest > DriftLimit;
            internal bool FallsShort => Weakest >= 0 && Weakest < ReachLimit;
        }

        internal readonly record struct TriggerState(double Value, double Most, double Rest, Verdict Verdict)
        {
            internal bool FallsShort => Most < TriggerFull;
            internal bool StaysOn => Rest > TriggerRestLimit;
        }

        private sealed class Button
        {
            public bool Down, SinceStart;
            public int Presses, Bounces;
            public bool Released;
            public long UpAt = long.MinValue / 2;
        }

        /// <summary>Tells when a value has come to rest: it stayed near where
        /// it was for <see cref="RestMs"/>.</summary>
        private struct Settling
        {
            private double _x, _y;
            private long _since;
            private bool _any;

            public bool Rests(long ms, double x, double y)
            {
                if (!_any || Math.Abs(x - _x) > 0.02 || Math.Abs(y - _y) > 0.02)
                {
                    _x = x;
                    _y = y;
                    _since = ms;
                    _any = true;
                }
                return ms - _since >= RestMs;
            }
        }

        private sealed class Stick
        {
            public double X, Y, Rest = -1;
            public readonly double[] Reach = new double[Directions];
            public Settling Settle;
        }

        private sealed class Trigger
        {
            public double Value, Most, Rest = -1;
            public Settling Settle;
        }

        private readonly object _gate = new();
        private readonly Button[] _buttons = new Button[Slots];
        private Stick[] _sticks = Array.Empty<Stick>();
        private Trigger[] _triggers = Array.Empty<Trigger>();
        private long _startedAt;
        private long _now;
        private bool _started;

        /// <summary>Forgets everything measured and starts again.</summary>
        internal void Reset(bool gamepad)
        {
            lock (_gate)
            {
                for (int i = 0; i < Slots; i++) _buttons[i] = new Button();
                _sticks = gamepad ? new[] { new Stick(), new Stick() } : Array.Empty<Stick>();
                _triggers = gamepad ? new[] { new Trigger(), new Trigger() } : Array.Empty<Trigger>();
                _started = false;
            }
        }

        internal ControllerTest() => Reset(true);

        /// <summary>One reading. The axes are in SDL's gamepad layout, each 0
        /// to 65535: left stick across and down, left trigger, right stick
        /// across and down, right trigger. The hat is in hundredths of a
        /// degree, negative while centered.</summary>
        internal void Feed(long ms, bool[] buttons, int hat, int[] axes)
        {
            lock (_gate)
            {
                bool first = !_started;
                if (first) { _started = true; _startedAt = ms; }
                _now = ms;
                int count = Math.Min(buttons?.Length ?? 0, DPadUp);
                for (int i = 0; i < count; i++) Take(_buttons[i], ms, buttons[i], first);
                bool on = hat >= 0;
                int way = on ? hat % 36000 : 0;
                Take(_buttons[DPadUp], ms, on && (way > 27000 || way < 9000), first);
                Take(_buttons[DPadRight], ms, on && way > 0 && way < 18000, first);
                Take(_buttons[DPadDown], ms, on && way > 9000 && way < 27000, first);
                Take(_buttons[DPadLeft], ms, on && way > 18000, first);
                if (_sticks.Length == 0 || axes == null || axes.Length < 6) return;
                Take(_sticks[0], ms, axes[0], axes[1]);
                Take(_triggers[0], ms, axes[2]);
                Take(_sticks[1], ms, axes[3], axes[4]);
                Take(_triggers[1], ms, axes[5]);
            }
        }

        private static void Take(Button button, long ms, bool down, bool first)
        {
            if (first)
            {
                button.Down = button.SinceStart = down;
                return;
            }
            if (down == button.Down) return;
            button.Down = down;
            if (down)
            {
                button.Presses++;
                if (ms - button.UpAt < BounceMs) button.Bounces++;
            }
            else
            {
                button.UpAt = ms;
                button.SinceStart = false;
                // A button held since before the test has come up: it works
                // once it goes down again under the test's eye.
                if (button.Presses > 0) button.Released = true;
            }
        }

        private static double Way(int raw) => Math.Clamp((raw - 32767.5) / 32767.5, -1, 1);

        private static void Take(Stick stick, long ms, int across, int down)
        {
            double x = Way(across), y = Way(down), out_ = Math.Sqrt(x * x + y * y);
            stick.X = x;
            stick.Y = y;
            // Near the middle a reading's direction says nothing.
            if (out_ > 0.3)
            {
                int at = (int)Math.Floor((Math.Atan2(y, x) / (2 * Math.PI) + 1) * Directions + 0.5) % Directions;
                if (out_ > stick.Reach[at]) stick.Reach[at] = out_;
            }
            // A stick held still far out is a thumb and not its rest.
            if (stick.Settle.Rests(ms, x, y) && out_ < 0.35) stick.Rest = out_;
        }

        private static void Take(Trigger trigger, long ms, int raw)
        {
            double value = Math.Clamp(raw / 65535.0, 0, 1);
            trigger.Value = value;
            if (value > trigger.Most) trigger.Most = value;
            if (trigger.Settle.Rests(ms, value, 0) && value < 0.35) trigger.Rest = value;
        }

        internal ButtonState ButtonAt(int slot)
        {
            lock (_gate)
            {
                var b = _buttons[slot];
                return new ButtonState(b.Down, b.Presses, b.Released, b.Bounces >= BouncesToReport,
                    b.SinceStart && _now - _startedAt >= HeldMs);
            }
        }

        internal StickState StickAt(int index)
        {
            lock (_gate)
            {
                if (index >= _sticks.Length) return new StickState(0, 0, -1, -1, Verdict.ToDo);
                var s = _sticks[index];
                double weakest = double.MaxValue;
                foreach (double reach in s.Reach) weakest = Math.Min(weakest, reach);
                if (weakest <= 0) weakest = -1;
                var state = new StickState(s.X, s.Y, s.Rest, Math.Min(weakest, 1), Verdict.ToDo);
                return state with
                {
                    Verdict = state.Drifts || state.FallsShort ? Verdict.Check
                        : state.Weakest >= 0 && state.Rest >= 0 ? Verdict.Good : Verdict.ToDo,
                };
            }
        }

        /// <summary>How far a stick has reached in each direction, from right
        /// and turning down the page.</summary>
        internal double[] ReachOf(int index)
        {
            lock (_gate) return index < _sticks.Length ? (double[])_sticks[index].Reach.Clone() : new double[Directions];
        }

        internal TriggerState TriggerAt(int index)
        {
            lock (_gate)
            {
                if (index >= _triggers.Length) return new TriggerState(0, 0, -1, Verdict.ToDo);
                var t = _triggers[index];
                var state = new TriggerState(t.Value, t.Most, t.Rest, Verdict.ToDo);
                // A light touch is no pull, and a pull is judged once the
                // finger is off it.
                bool letGo = t.Value < 0.35;
                return state with
                {
                    Verdict = state.StaysOn && letGo ? Verdict.Check
                        : t.Most < 0.2 || !letGo || t.Rest < 0 ? Verdict.ToDo
                        : state.FallsShort ? Verdict.Check : Verdict.Good,
                };
            }
        }
    }
}
