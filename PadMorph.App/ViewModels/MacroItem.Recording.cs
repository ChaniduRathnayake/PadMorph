using System;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using PadMorph.Common;
using PadMorph.Resources.Strings;

namespace PadMorph.ViewModels
{
    /// <summary>Record Actions: the macro's side of a step recording.
    /// InputService.MacroSteps reads the input.</summary>
    public partial class MacroItem
    {
        private bool _isRecordingSteps;

        /// <summary>Whether the macro is recording its steps.</summary>
        public bool IsRecordingSteps
        {
            get => _isRecordingSteps;
            set
            {
                if (SetProperty(ref _isRecordingSteps, value))
                    OnPropertyChanged(nameof(RecordStepsButtonText));
            }
        }

        public string RecordStepsButtonText
            => IsRecordingSteps ? Strings.Instance.Common_Stop : Strings.Instance.Macro_RecordActions;

        private string _stepsRecordingText = "";

        /// <summary>How long the recording is so far.</summary>
        public string StepsRecordingText
        {
            get => _stepsRecordingText;
            set => SetProperty(ref _stepsRecordingText, value ?? "");
        }

        /// <summary>Asks the window to start the recording or, while one runs,
        /// to stop it.</summary>
        public event EventHandler RecordStepsRequested;

        private RelayCommand _recordStepsCommand;
        public RelayCommand RecordStepsCommand
            => _recordStepsCommand ??= new RelayCommand(() => RecordStepsRequested?.Invoke(this, EventArgs.Empty));

        /// <summary>A new step with this macro's button names.</summary>
        internal MacroAction NewStep(MacroActionType type) => new()
        {
            Type = type,
            ButtonStyle = _buttonStyle,
            CustomButtonCount = _customButtonCount,
            RawProfileId = _extendedProfileId,
            CarriesPressure = _carriesPressure,
        };

        /// <summary>Adds what was recorded after the steps already
        /// there.</summary>
        internal void AddRecordedSteps(MacroStepRecording recording)
        {
            var steps = recording.Build(NewStep);
            foreach (var step in steps) Actions.Add(step);
            if (steps.Count > 0) SelectedAction = steps.Last();
        }
    }
}
