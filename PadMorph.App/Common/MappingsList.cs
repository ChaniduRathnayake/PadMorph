using System;
using System.Collections.Generic;
using System.Linq;
using PadMorph.Resources.Strings;
using PadMorph.ViewModels;

namespace PadMorph.Common
{
    /// <summary>One line of the mappings overlay: what the player presses and
    /// what it does.</summary>
    internal sealed record MappingsLine(string From, string To);

    /// <summary>One virtual controller's part of the mappings overlay.</summary>
    internal sealed record MappingsCard(string Title, IReadOnlyList<MappingsLine> Lines);

    /// <summary>What the mappings overlay says, read from the controllers'
    /// pages.</summary>
    internal static class MappingsList
    {
        public static List<MappingsCard> Of(IEnumerable<PadViewModel> pads, Func<int, bool> shows)
        {
            var cards = new List<MappingsCard>();
            foreach (var pad in pads)
            {
                if (!shows(pad.PadIndex)) continue;
                var lines = new List<MappingsLine>();
                foreach (var row in pad.Mappings)
                    if (!string.IsNullOrEmpty(row.SourceDescriptor) || !string.IsNullOrEmpty(row.NegSourceDescriptor))
                        lines.Add(new MappingsLine(row.SourceDisplayText, row.TargetLabel));
                foreach (var macro in pad.Macros)
                    if (macro.IsEnabled && macro.Actions.Count > 0)
                        lines.Add(new MappingsLine(macro.TriggerDisplayText, macro.Name));
                cards.Add(new MappingsCard(pad.SlotLabel, lines.Count > 0
                    ? lines
                    : new List<MappingsLine> { new("", Strings.Instance.Mapping_NotMapped) }));
            }
            return cards;
        }

        public static bool Same(List<MappingsCard> a, List<MappingsCard> b)
            => a != null && b != null && a.Count == b.Count
               && a.Zip(b).All(p => p.First.Title == p.Second.Title && p.First.Lines.SequenceEqual(p.Second.Lines));
    }
}
