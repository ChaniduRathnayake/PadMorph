using System;
using System.Windows.Threading;
using PadMorph.Common.Input;
using PadMorph.Services;
using PadMorph.ViewModels;

namespace PadMorph
{
    public partial class MainWindow
    {
        // Undo for mapping edits. An edit ends once nothing has changed for
        // this long, so a slider's drag and a recording are one step each.
        private static readonly TimeSpan MappingEditEnds = TimeSpan.FromMilliseconds(600);

        private readonly MappingUndo _mappingUndo = new(slot =>
        {
            var sets = SettingsManager.SlotMappingSets;
            return sets != null && slot >= 0 && slot < sets.Length ? sets[slot] : null;
        });
        private DispatcherTimer _mappingEditTimer;

        private void WireMappingUndo(PadViewModel pad)
        {
            pad.MappingEditCallback = () => NoteMappingEdit(pad);
            pad.UndoMappingCallback = () => UndoMappingEdit(pad);
            // A layer switch writes the outgoing layer to the set before the
            // grid shows the next one, so the edit is over.
            pad.LayerActivated += (_, _) =>
            {
                _mappingUndo.Commit(pad.PadIndex);
                RaiseMappingUndo();
            };
        }

        private void NoteMappingEdit(PadViewModel pad)
        {
            // A reload sets the same properties and is no edit.
            if (InputService.SuppressMappingEditPush || InputService.VmMappingsStale || !pad.MappingsViewLoaded) return;
            _mappingUndo.Begin(pad.PadIndex, pad.ActiveLayerMask);
            if (_mappingEditTimer == null)
            {
                _mappingEditTimer = new DispatcherTimer { Interval = MappingEditEnds };
                _mappingEditTimer.Tick += (_, _) => EndMappingEdits();
            }
            _mappingEditTimer.Stop();
            _mappingEditTimer.Start();
        }

        private void EndMappingEdits()
        {
            _mappingEditTimer?.Stop();
            _settingsService?.PushUiExtraSourcesIntoSlotMappingSets();
            foreach (var pad in _viewModel.Pads) _mappingUndo.Commit(pad.PadIndex);
            RaiseMappingUndo();
        }

        private void RaiseMappingUndo()
        {
            foreach (var pad in _viewModel.Pads)
                pad.CanUndoMapping = _mappingUndo.CanUndo(pad.PadIndex, pad.ActiveLayerMask);
        }

        private void UndoMappingEdit(PadViewModel pad)
        {
            if (InputService.VmMappingsStale) return;
            if (_mappingUndo.IsOpen(pad.PadIndex)) EndMappingEdits();
            if (_mappingUndo.Undo(pad.PadIndex, pad.ActiveLayerMask))
            {
                pad.ReloadActiveLayerRows();
                _settingsService.MarkDirty();
            }
            RaiseMappingUndo();
        }
    }
}
