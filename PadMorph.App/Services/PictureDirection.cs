using System;
using System.Linq;
using PadMorph.Engine;
using PadMorph.Engine.Common.Mapping;
using PadMorph.ViewModels;

namespace PadMorph.Services
{
    /// <summary>
    /// One direction of a stick, mapped by a click on the picture: the click
    /// names the direction, one press fills it, and the other direction keeps
    /// what it has. A second press for the same direction takes the first
    /// one's place.
    /// </summary>
    internal static class PictureDirection
    {
        /// <summary>Puts <paramref name="recorded"/> on the row for the
        /// direction clicked.</summary>
        internal static void Place(MappingItem row, MappingSourceItem recorded, MapType type, bool negative)
        {
            string primary = row.SourceDescriptor ?? "";
            string clean = SourceCoercion.StripLegacyPrefix(primary, out bool primaryNegative, out _);
            bool direct = row.IsPrimaryDescriptor;
            bool analogPrimary = primary.Length > 0 && SourceCoercion.IsGenericSensitivityDescriptor(clean);

            // A whole stick covers both directions. It joins a row that has
            // an axis or a mode of its own, and is the row's input otherwise.
            if (type == MapType.Axis)
            {
                if (direct && !analogPrimary) SetPrimary(row, recorded);
                else row.ExtraSources.Add(recorded);
                return;
            }

            if (direct && (primary.Length == 0 || (!analogPrimary && primaryNegative == negative)))
            {
                // The same direction may also stand among the row's other
                // inputs, where an earlier version put it.
                if (primary.Length == 0) RemoveSameDirection(row, recorded, negative);
                SetPrimary(row, recorded);
                return;
            }
            RemoveSameDirection(row, recorded, negative);
            row.ExtraSources.Add(recorded);
        }

        /// <summary>Takes out the press this device gave the direction
        /// before. Another device's press stays.</summary>
        private static void RemoveSameDirection(MappingItem row, MappingSourceItem recorded, bool negative)
        {
            var old = row.ExtraSources.FirstOrDefault(s => s != null && !ReferenceEquals(s, recorded)
                && s.Kind == "Direct" && s.Invert == negative
                && !string.IsNullOrEmpty(s.Descriptor)
                && !SourceCoercion.IsGenericSensitivityDescriptor(s.Descriptor)
                && string.Equals(s.DeviceGuid ?? "", recorded.DeviceGuid ?? "", StringComparison.OrdinalIgnoreCase));
            if (old != null) row.ExtraSources.Remove(old);
        }

        private static void SetPrimary(MappingItem row, MappingSourceItem recorded)
        {
            row.PrimarySourceDeviceGuid = recorded.DeviceGuid;
            row.PrimarySourceDeviceLabel = recorded.DeviceLabel;
            row.NegSourceDescriptor = string.Empty;
            row.LoadDescriptor((recorded.Invert ? "I" : "") + (recorded.HalfAxis ? "H" : "") + recorded.Descriptor);
        }
    }
}
