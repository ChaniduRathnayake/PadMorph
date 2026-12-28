using System;
using CommunityToolkit.Mvvm.Input;

namespace PadMorph.ViewModels
{
    public partial class PadViewModel
    {
        /// <summary>Called as an edit of the active layer's rows starts, while
        /// the slot's MappingSet still holds the rows from before
        /// (MainWindow.MappingUndo).</summary>
        internal Action MappingEditCallback { get; set; }

        /// <summary>Puts back the rows from before the active layer's last
        /// edit.</summary>
        internal Action UndoMappingCallback { get; set; }

        private bool _canUndoMapping;

        /// <summary>The active layer has an edit to undo.</summary>
        public bool CanUndoMapping
        {
            get => _canUndoMapping;
            internal set
            {
                if (SetProperty(ref _canUndoMapping, value)) _undoMappingCommand?.NotifyCanExecuteChanged();
            }
        }

        private RelayCommand _undoMappingCommand;

        /// <summary>Undo in the mapping list's tools, and Ctrl+Z.</summary>
        public RelayCommand UndoMappingCommand => _undoMappingCommand ??= new RelayCommand(
            () => UndoMappingCallback?.Invoke(), () => CanUndoMapping);
    }
}
