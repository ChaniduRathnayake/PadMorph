using System;
using System.Collections.Generic;
using PadMorph.Common.Input;
using PadMorph.Engine.Common;
using PadMorph.Engine.Common.Mapping;
using PadMorph.Engine.Data;

namespace PadMorph.Services
{
    /// <summary>
    /// Mute Mouse Movement: the pointer stays still while a mapping reads the
    /// mouse, as in mouse-to-stick aiming. The mouse hook holds the move back
    /// from the pointer. Raw Input still reports it, to PadMorph and to a game
    /// that reads raw input itself.
    /// </summary>
    public partial class InputService
    {
        private static bool MutesMovement(UserDevice ud) => ud.MuteMouseMovement && ud.IsMouse;

        /// <summary>The rows that read <paramref name="ud"/>'s movement, for
        /// the poll thread: it holds the pointer only while the engine
        /// evaluates one of them on a controller that is on
        /// (InputManager.PublishLayerGatedHookKeys), so a layer without one
        /// gives the pointer back.</summary>
        internal static void CollectMutedMovement(UserDevice ud, List<InputManager.HookRowKey> into)
        {
            var slots = SettingsManager.GetAssignedSlots(ud.InstanceGuid);
            var sets = SettingsManager.SlotMappingSets;
            if (slots == null || sets == null) return;
            string guid = ud.InstanceGuid.ToString();
            foreach (int slot in slots)
            {
                var set = (uint)slot < (uint)sets.Length ? sets[slot] : null;
                if (set?.Rows == null) continue;
                foreach (var row in set.Rows)
                    if (row?.Sources != null && row.Sources.Exists(src => ReadsMovementOf(src, guid)))
                        into.Add(new InputManager.HookRowKey(slot, set, row, InputHookManager.MouseMotionId, Mouse: true));
            }
        }

        private static bool ReadsMovementOf(MappingSource src, string deviceGuid)
            => src != null
               && (string.IsNullOrEmpty(src.DeviceGuid)
                   || string.Equals(src.DeviceGuid, deviceGuid, StringComparison.OrdinalIgnoreCase))
               && !string.Equals(src.Kind, "InvertOnHold", StringComparison.Ordinal)
               && !SourceEvaluator.UsesUpDownKeys(src)
               && (IsMovementDescriptor(src.Descriptor)
                   || (InputManager.ReadsStickPair(src.Kind) && IsMovementDescriptor(src.ParamYDescriptor)));

        /// <summary>A mouse's sideways or forward movement: its axes 0 and 1,
        /// and Mouse Travel. The wheels are no movement, and a mouse gesture
        /// reads movement only while its button is held, which is no reason to
        /// hold the pointer the rest of the time.</summary>
        internal static bool IsMovementDescriptor(string descriptor)
        {
            if (string.IsNullOrEmpty(descriptor)) return false;
            if (SourceCoercion.IsMouseTravelDescriptor(descriptor))
                return descriptor != SourceCoercion.WheelTravelDescriptor
                    && descriptor != SourceCoercion.WheelTravelSidewaysDescriptor;
            return SourceCoercion.NumberedAxesRead(descriptor, out int first, out int second) > 0
                && (first is 0 or 1 || second is 0 or 1);
        }
    }
}
