using System;
using System.Collections.Generic;
using PadMorph.Common.Input;
using PadMorph.ViewModels;

namespace PadMorph.Views
{
    /// <summary>
    /// The words on a control's tag in the picture: the control's name, and
    /// the keyboard keys that press it. A key is what the user looks for once
    /// it is mapped ("which key is X?"). A controller's own inputs stay in
    /// the tag's readout.
    /// </summary>
    internal static class ChipKeys
    {
        internal static string LabelOf(MappingItem row)
        {
            string name = (row.TargetLabel ?? string.Empty).Trim();
            var keys = KeysOf(row);
            return keys.Count == 0 ? name : name + " · " + string.Join(" / ", keys);
        }

        /// <summary>The keys, a stick's left or up before its right or
        /// down.</summary>
        private static List<string> KeysOf(MappingItem row)
        {
            var negative = new List<string>();
            var positive = new List<string>();
            void Add(string key, string device, bool inverted)
            {
                key = (key ?? string.Empty).Trim();
                if (key.Length == 0 || !IsKeyboard(device)) return;
                (inverted ? negative : positive).Add(key);
            }

            if (row.IsMapped && row.IsPrimaryDescriptor)
                Add(row.SelectedInput?.DisplayName ?? row.SourceDisplayText, row.PrimarySourceDeviceGuid, row.IsInverted);
            foreach (var source in row.ExtraSources)
                if (source != null && !source.UsesUpDownKeys && !source.IsInvertOnHoldKind)
                    Add(source.SelectedInput?.DisplayName ?? source.Descriptor, source.DeviceGuid, source.Invert);
            negative.AddRange(positive);
            return negative;
        }

        private static bool IsKeyboard(string device)
            => Guid.TryParse(device, out var guid) && guid != Guid.Empty
                && SettingsManager.FindDeviceByInstanceGuid(guid)?.IsKeyboard == true;
    }
}
