using System;
using System.Collections.Generic;
using System.Linq;
using PadMorph.ViewModels;

namespace PadMorph.Common
{
    /// <summary>
    /// Turns what a player holds, moment by moment, into macro steps that
    /// play it back with the same timing. No threads and no devices, so the
    /// rules run in a test.
    ///
    /// <para>Buttons that overlap become one Button Press for each stretch in
    /// which the same buttons are down. A key pressed on its own becomes a Key
    /// Press. A key held across other input is set down, then let go by a later
    /// step. A stick or trigger counts as fully pushed or not at all.</para>
    /// </summary>
    internal sealed class MacroStepRecording
    {
        /// <summary>Two changes closer than this are one: nobody presses two
        /// buttons in the same millisecond.</summary>
        public const double MergeMs = 10;
        public const double LimitMs = 60_000;
        public const int LimitStretches = 400;

        /// <summary>How far an axis goes from its rest, on the 0 to 1 scale,
        /// to count: half of a stick's way from its middle.</summary>
        public const float AxisOn = 0.25f, AxisOff = 0.20f;

        public const int AxisCount = 6;
        private static readonly MacroAxisTarget[] Axes =
        {
            MacroAxisTarget.LeftStickX, MacroAxisTarget.LeftStickY, MacroAxisTarget.RightStickX,
            MacroAxisTarget.RightStickY, MacroAxisTarget.LeftTrigger, MacroAxisTarget.RightTrigger,
        };

        /// <summary>What is held in one stretch of time.</summary>
        private sealed class Held
        {
            public ushort Buttons;
            public uint[] Words = new uint[4];
            public int[] Keys = Array.Empty<int>();
            public sbyte[] Pushed = new sbyte[AxisCount];

            public bool Empty => !AnyButton && Keys.Length == 0 && Pushed.All(p => p == 0);
            public bool AnyButton => Buttons != 0 || Words.Any(w => w != 0);

            public bool Same(Held o) => Buttons == o.Buttons && Words.SequenceEqual(o.Words)
                && Keys.SequenceEqual(o.Keys) && Pushed.SequenceEqual(o.Pushed);

            /// <summary>Whether everything held here is held in one of the
            /// two, so leaving this stretch out loses no press.</summary>
            public bool Within(Held a, Held b)
            {
                if ((Buttons & ~(a.Buttons | b.Buttons)) != 0) return false;
                for (int i = 0; i < Words.Length; i++)
                    if ((Words[i] & ~(a.Words[i] | b.Words[i])) != 0) return false;
                for (int i = 0; i < AxisCount; i++)
                    if (Pushed[i] != 0 && Pushed[i] != a.Pushed[i] && Pushed[i] != b.Pushed[i]) return false;
                return Keys.All(k => a.Keys.Contains(k) || b.Keys.Contains(k));
            }
        }

        private readonly List<(Held State, double Start)> _stretches = new();
        private readonly float[] _rest = new float[AxisCount];
        private bool _started;
        private ushort _ignoredButtons;
        private uint[] _ignoredWords = new uint[4];
        private HashSet<int> _ignoredKeys = new();
        private double _last;

        /// <summary>Milliseconds from the first press to the last reading.</summary>
        public double ElapsedMs
            => _stretches.FirstOrDefault(s => !s.State.Empty) is { State: not null } first ? _last - first.Start : 0;

        public bool Full => _last >= LimitMs || _stretches.Count >= LimitStretches;

        /// <summary>One reading. Whatever is already held at the first one,
        /// such as the key that pressed Record, counts from its next
        /// press.</summary>
        /// <param name="ms">Time since the recording began.</param>
        /// <param name="buttons">The gamepad's buttons.</param>
        /// <param name="words">The buttons of a custom controller, or null.</param>
        /// <param name="keys">Virtual-key codes held down.</param>
        /// <param name="axes">Two sticks and two triggers, 0 to 1, or null.</param>
        public void Feed(double ms, ushort buttons, uint[] words, IReadOnlyCollection<int> keys, float[] axes)
        {
            _last = ms;
            if (!_started)
            {
                _started = true;
                _ignoredButtons = buttons;
                for (int i = 0; words != null && i < 4 && i < words.Length; i++) _ignoredWords[i] = words[i];
                _ignoredKeys = new HashSet<int>(keys);
                if (axes != null) Array.Copy(axes, _rest, Math.Min(axes.Length, AxisCount));
            }
            _ignoredButtons &= buttons;
            _ignoredKeys.IntersectWith(keys);

            var now = new Held { Buttons = (ushort)(buttons & ~_ignoredButtons) };
            for (int i = 0; words != null && i < 4 && i < words.Length; i++)
            {
                _ignoredWords[i] &= words[i];
                now.Words[i] = words[i] & ~_ignoredWords[i];
            }
            if (keys.Count > _ignoredKeys.Count)
                now.Keys = keys.Where(k => !_ignoredKeys.Contains(k)).OrderBy(k => k).ToArray();
            var before = _stretches.Count > 0 ? _stretches[^1].State : null;
            for (int i = 0; axes != null && i < AxisCount && i < axes.Length; i++)
            {
                // Exactly 0 on a stick is an axis this controller lacks.
                if (i < 4 && _rest[i] == 0f) continue;
                float way = axes[i] - _rest[i];
                bool was = before != null && before.Pushed[i] == Math.Sign(way) && before.Pushed[i] != 0;
                if (Math.Abs(way) >= (was ? AxisOff : AxisOn)) now.Pushed[i] = (sbyte)Math.Sign(way);
                if (i >= 4 && now.Pushed[i] < 0) now.Pushed[i] = 0;
            }

            if (before == null || !before.Same(now)) _stretches.Add((now, ms));
        }

        /// <summary>The steps, each made by <paramref name="step"/>, which
        /// gives a blank one its macro's button names.</summary>
        public List<MacroAction> Build(Func<MacroActionType, MacroAction> step)
        {
            var all = Stretches();
            var steps = new List<MacroAction>();
            var down = new List<int>();
            var none = new Held();
            var before = none;

            for (int i = 0; i < all.Count; i++)
            {
                var (now, ms) = all[i];
                var next = i + 1 < all.Count ? all[i + 1].State : none;
                LetGo(down, k => !now.Keys.Contains(k), steps, step);
                for (int x = 0; x < AxisCount; x++)
                    if (now.Pushed[x] != before.Pushed[x]) steps.Add(Push(step, Axes[x], now.Pushed[x]));

                int hold = Math.Max(1, (int)Math.Round(ms));
                bool alone = now.Keys.Length == 1 && !now.AnyButton
                    && !before.Keys.Contains(now.Keys[0]) && !next.Keys.Contains(now.Keys[0]);
                if (alone)
                {
                    var press = step(MacroActionType.KeyPress);
                    press.KeyString = $"{{{(VirtualKey)now.Keys[0]}}}";
                    press.DurationMs = hold;
                    steps.Add(press);
                }
                else
                {
                    foreach (int k in now.Keys)
                    {
                        if (down.Contains(k)) continue;
                        down.Add(k);
                        steps.Add(Latch(step, k, MacroLatchDirection.On));
                    }
                    var stretch = step(now.AnyButton ? MacroActionType.ButtonPress : MacroActionType.Delay);
                    if (now.AnyButton)
                    {
                        stretch.ButtonFlags = now.Buttons;
                        stretch.CustomButtonWords = (uint[])now.Words.Clone();
                    }
                    stretch.DurationMs = hold;
                    steps.Add(stretch);
                }
                before = now;
            }

            LetGo(down, _ => true, steps, step);
            for (int x = 0; x < AxisCount; x++)
                if (before.Pushed[x] != 0) steps.Add(Push(step, Axes[x], 0));
            return steps;
        }

        private static void LetGo(List<int> down, Func<int, bool> which, List<MacroAction> steps, Func<MacroActionType, MacroAction> step)
        {
            foreach (int k in down.Where(which).ToList())
            {
                down.Remove(k);
                steps.Add(Latch(step, k, MacroLatchDirection.Off));
            }
        }

        private static MacroAction Latch(Func<MacroActionType, MacroAction> step, int key, MacroLatchDirection direction)
        {
            // An Off finds its On by KeyCode (InputManager.ClearMatchingLatches).
            var latch = step(MacroActionType.ToggleKey);
            latch.KeyCode = key;
            latch.LatchDirection = direction;
            return latch;
        }

        private static MacroAction Push(Func<MacroActionType, MacroAction> step, MacroAxisTarget axis, sbyte way)
        {
            var push = step(way == 0 ? MacroActionType.AxisLatchRelease : MacroActionType.AxisSetLatched);
            push.AxisTarget = axis;
            if (way != 0) push.AxisValue = way > 0 ? short.MaxValue : short.MinValue;
            return push;
        }

        /// <summary>The recording from its first press to its last release,
        /// with changes that belong together put together.</summary>
        private List<(Held State, double Ms)> Stretches()
        {
            var list = new List<(Held State, double Start, double End)>();
            for (int i = 0; i < _stretches.Count; i++)
                list.Add((_stretches[i].State, _stretches[i].Start, i + 1 < _stretches.Count ? _stretches[i + 1].Start : _last));

            var none = new Held();
            for (int i = 0; i < list.Count;)
            {
                var (state, start, end) = list[i];
                var before = i > 0 ? list[i - 1].State : none;
                bool brief = end - start < MergeMs && i + 1 < list.Count && state.Within(before, list[i + 1].State);
                if (brief)
                {
                    list[i + 1] = (list[i + 1].State, start, list[i + 1].End);
                    list.RemoveAt(i);
                    continue;
                }
                if (i > 0 && before.Same(state))
                {
                    list[i - 1] = (before, list[i - 1].Start, end);
                    list.RemoveAt(i);
                    continue;
                }
                i++;
            }

            while (list.Count > 0 && list[0].State.Empty) list.RemoveAt(0);
            while (list.Count > 0 && list[^1].State.Empty) list.RemoveAt(list.Count - 1);
            return list.ConvertAll(s => (s.State, s.End - s.Start));
        }
    }
}
