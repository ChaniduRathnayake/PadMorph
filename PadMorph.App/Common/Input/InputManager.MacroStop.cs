using System;
using System.Threading;
using PadMorph.Services;
using PadMorph.ViewModels;

namespace PadMorph.Common.Input
{
    /// <summary>
    /// Stop All Macros: one shortcut, or macro step, that ends every running
    /// macro and lets go of everything it holds. The same shortcut resumes.
    ///
    /// <para>While stopped, both slot evaluators treat a macro as they treat a
    /// disabled one, so an Always macro does not start again on the next pass.
    /// A macro that carries the Stop All Macros step itself stays live, or a
    /// controller button could stop macros and never resume them.</para>
    /// </summary>
    public partial class InputManager
    {
        private const int MacroStopNone = 0, MacroStopToggle = 1, MacroStopEndRuns = 2;
        private int _macroStopRequest;

        /// <summary>True while Stop All Macros holds the macros stopped.
        /// Written by the poll thread.</summary>
        public volatile bool MacrosStopped;

        /// <summary>Stops every macro, or resumes them when they are stopped,
        /// before the next macro pass. Any thread.</summary>
        public void RequestMacroStopToggle()
            => Interlocked.CompareExchange(ref _macroStopRequest, MacroStopToggle, MacroStopNone);

        /// <summary>Ends every running macro and lets go of what it holds,
        /// without holding macros stopped afterwards. For Ctrl+Alt+Del, which
        /// turns the controllers off as well: turning them back on is all the
        /// user should have to do. Any thread.</summary>
        public void RequestEndAllMacroRuns()
            => Interlocked.Exchange(ref _macroStopRequest, MacroStopEndRuns);

        /// <summary>Poll thread, before the slot macros of a pass.</summary>
        internal void ApplyMacroStopRequest()
        {
            if (Volatile.Read(ref _macroStopRequest) == MacroStopNone) return;
            int request = Interlocked.Exchange(ref _macroStopRequest, MacroStopNone);
            if (request == MacroStopToggle)
            {
                bool stop = !MacrosStopped;
                if (stop) EndAllMacroRuns();
                else WaitForHeldTriggers();
                MacrosStopped = stop;
                PendingMacroStopNotice = true;
                PadMorph.Services.UiWake.Request();
            }
            else if (request == MacroStopEndRuns)
            {
                EndAllMacroRuns();
                WaitForHeldTriggers();
            }
        }

        private bool MacroHalted(MacroItem macro) => MacrosStopped && !CarriesStopStep(macro);

        private static bool CarriesStopStep(MacroItem macro)
        {
            var actions = macro?.Actions;
            if (actions == null) return false;
            for (int i = 0; i < actions.Count; i++)
                if (actions[i] is { Type: MacroActionType.ProfileShortcut, ProfileShortcutMode: SwitchProfileMode.StopAllMacros })
                    return true;
            return false;
        }

        private void EndAllMacroRuns()
        {
            for (int slot = 0; slot < MaxPads; slot++)
            {
                var macros = MacroSnapshots[slot];
                if (macros != null)
                    foreach (var macro in macros)
                    {
                        if (macro == null || CarriesStopStep(macro)) continue;
                        EndMacroRun(macro);
                        macro.ToggleTriggerLatched = false;
                        for (int a = 0; a < macro.Actions.Count; a++)
                            macro.Actions[a]?.ClearVolatileLatches();
                    }
                MacroRumbleOverrides[slot]?.Clear();
                MacroTriggerRumbleOverrides[slot]?.Clear();
                MacroTriggerEffects[slot]?.Clear();
                MacroKeyColors[slot]?.Clear();
                SoundMacroService.StopSlot(slot);
            }
            // Sends the releases for the latched keys and mouse buttons now.
            ReleaseAllLatchedMacroKeys();
        }

        /// <summary>A trigger held through the stop has to be let go before it
        /// starts its macro again. An Always macro has no trigger to let go.</summary>
        private void WaitForHeldTriggers()
        {
            for (int slot = 0; slot < MaxPads; slot++)
            {
                var macros = MacroSnapshots[slot];
                if (macros == null) continue;
                foreach (var macro in macros)
                {
                    if (macro == null || macro.TriggerMode == MacroTriggerMode.Always || CarriesStopStep(macro)) continue;
                    macro.AwaitReleaseAfterBreak = true;
                    // A Toggle macro latches on a rising edge, which a button
                    // still held is not.
                    if (macro.TriggerMode == MacroTriggerMode.Toggle) macro.ToggleRawWasActive = true;
                }
            }
        }
    }
}
