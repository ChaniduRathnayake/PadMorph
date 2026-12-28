using PadMorph.Common;
using PadMorph.Common.Input;
using PadMorph.Views;

namespace PadMorph.Services
{
    /// <summary>The mappings overlay, which a shortcut or a macro step shows
    /// and hides.</summary>
    public partial class InputService
    {
        private MappingsOverlay _mappingsOverlay;

        private void ToggleMappingsOverlay()
        {
            _mappingsOverlay ??= new MappingsOverlay(() => (_mainVm.Settings.ActiveProfileInfo,
                MappingsList.Of(_mainVm.Pads, i => (uint)i < InputManager.MaxPads && SettingsManager.SlotCreated[i] && SettingsManager.SlotEnabled[i])));
            _mappingsOverlay.Toggle();
        }

        private void CloseMappingsOverlay()
        {
            _mappingsOverlay?.Finish();
            _mappingsOverlay = null;
        }
    }
}
