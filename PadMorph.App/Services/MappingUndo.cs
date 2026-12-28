using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using PadMorph.Engine.Data;

namespace PadMorph.Services
{
    /// <summary>
    /// Undo for mapping edits. Holds, for each slot, the rows of a layer as
    /// they were before each edit, taken from the slot's MappingSet.
    /// <para>The grid reaches the set a moment after an edit, so an edit is
    /// two calls: <see cref="Begin"/> as it starts, while the set still holds
    /// the rows from before, and <see cref="Commit"/> once the grid has been
    /// written to the set. Changes made between the two, such as a slider's
    /// drag or Clear All's walk over every row, are one step. An edit that
    /// left the rows as they were is no step.</para>
    /// <para>A step belongs to the set it was taken from. A profile switch, a
    /// copy from another slot and a delete each put another set in the slot,
    /// and the steps of the old one are then gone. UI thread only.</para>
    /// </summary>
    internal sealed class MappingUndo
    {
        /// <summary>The most steps kept for one slot.</summary>
        internal const int Depth = 50;

        private sealed record Step(MappingSet Set, string Layer, List<MappingRow> Rows);

        private readonly Dictionary<int, List<Step>> _steps = new();
        private readonly Dictionary<int, Step> _open = new();
        private readonly Func<int, MappingSet> _setOf;

        internal MappingUndo(Func<int, MappingSet> setOf) => _setOf = setOf;

        private static string LayerOf(string mask) => string.IsNullOrEmpty(mask) ? "Base" : mask;

        /// <summary>An edit of the layer starts, or goes on.</summary>
        internal void Begin(int slot, string layer)
        {
            layer = LayerOf(layer);
            var set = _setOf(slot);
            if (set == null) return;
            if (_open.TryGetValue(slot, out var open))
            {
                if (ReferenceEquals(open.Set, set) && open.Layer == layer) return;
                Commit(slot);
            }
            _open[slot] = new Step(set, layer, RowsOf(set, layer));
        }

        internal bool IsOpen(int slot) => _open.ContainsKey(slot);

        /// <summary>Ends the open edit, whose rows are in the set by now.
        /// Returns whether it became a step.</summary>
        internal bool Commit(int slot)
        {
            if (!_open.Remove(slot, out var open)) return false;
            var set = _setOf(slot);
            if (!ReferenceEquals(set, open.Set)
                || string.Equals(Text(open.Rows), Text(RowsOf(set, open.Layer)), StringComparison.Ordinal))
                return false;
            if (!_steps.TryGetValue(slot, out var steps)) _steps[slot] = steps = new List<Step>();
            steps.RemoveAll(s => !ReferenceEquals(s.Set, set));
            steps.Add(open);
            if (steps.Count > Depth) steps.RemoveAt(0);
            return true;
        }

        private int Last(int slot, string layer)
        {
            layer = LayerOf(layer);
            var set = _setOf(slot);
            return set != null && _steps.TryGetValue(slot, out var steps)
                ? steps.FindLastIndex(s => ReferenceEquals(s.Set, set) && s.Layer == layer) : -1;
        }

        internal bool CanUndo(int slot, string layer) => Last(slot, layer) >= 0;

        /// <summary>Puts the layer's rows back to before its last edit. The
        /// other layers' rows stay. The poll thread reads the list without a
        /// lock, so the finished one goes in by reference.</summary>
        internal bool Undo(int slot, string layer)
        {
            int i = Last(slot, layer);
            if (i < 0) return false;
            var step = _steps[slot][i];
            _steps[slot].RemoveAt(i);

            var back = new Dictionary<string, MappingRow>(StringComparer.Ordinal);
            foreach (var row in step.Rows) back[row.Target ?? ""] = row;
            var rows = new List<MappingRow>();
            foreach (var row in step.Set.Rows)
            {
                if (row == null || LayerOf(row.LayerMask) != step.Layer) rows.Add(row);
                else if (back.Remove(row.Target ?? "", out var old)) rows.Add(old);
            }
            foreach (var row in step.Rows)
                if (back.ContainsKey(row.Target ?? "")) rows.Add(row);
            step.Set.Rows = rows;
            return true;
        }

        private static List<MappingRow> RowsOf(MappingSet set, string layer)
        {
            var one = new MappingSet();
            if (set?.Rows != null)
                foreach (var row in set.Rows)
                    if (row != null && LayerOf(row.LayerMask) == layer) one.Rows.Add(row);
            return InputService.CloneMappingSetDeep(one).Rows;
        }

        private static readonly XmlSerializer s_rows = new(typeof(List<MappingRow>));

        private static string Text(List<MappingRow> rows)
        {
            // A row the grid adds for a target nothing is mapped to says no
            // more than its absence.
            var said = rows.FindAll(r => r.Sources is { Count: > 0 } || r.NoInherit);
            said.Sort((a, b) => string.CompareOrdinal(a.Target, b.Target));
            using var text = new StringWriter();
            s_rows.Serialize(text, said);
            return text.ToString();
        }
    }
}
