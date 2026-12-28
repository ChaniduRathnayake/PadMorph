using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PadMorph.Common;
using PadMorph.Resources.Strings;
using PadMorph.ViewModels;

namespace PadMorph.Views
{
    /// <summary>The Controller Tester page (<see cref="TesterViewModel"/>).
    /// It reads and draws only while it is on screen.</summary>
    public partial class TesterPage : UserControl
    {
        /// <summary>Raised by Start, on the line that says the engine is off.</summary>
        public event EventHandler EngineStartRequested;

        /// <summary>Raised by Test Rumble with the device to rumble.</summary>
        public event EventHandler<Guid> RumbleRequested;

        private readonly DispatcherTimer _draw;
        private int _ticks;

        public TesterPage()
        {
            InitializeComponent();
            _draw = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _draw.Tick += (s, e) => Draw();
            IsVisibleChanged += (s, e) => Follow();
            Loaded += (s, e) =>
            {
                AmbientMotionProbe.Instance.RenderabilityChanged += OnRenderabilityChanged;
                Strings.CultureChanged += OnCultureChanged;
                Follow();
            };
            Unloaded += (s, e) =>
            {
                AmbientMotionProbe.Instance.RenderabilityChanged -= OnRenderabilityChanged;
                Strings.CultureChanged -= OnCultureChanged;
                Follow();
            };
        }

        private TesterViewModel Vm => DataContext as TesterViewModel;

        private void OnRenderabilityChanged(object sender, EventArgs e) => Follow();

        private void OnCultureChanged()
        {
            Vm?.Rename();
            Vm?.Show();
        }

        private void Follow()
        {
            bool shown = IsLoaded && IsVisible && !AmbientMotionProbe.Instance.IsWindowMinimized;
            Vm?.SetShown(shown);
            _draw.IsEnabled = shown;
        }

        private void Draw()
        {
            if (Vm is not { } vm) return;
            // Devices come and go far slower than they are drawn.
            if (++_ticks % 30 == 0) vm.RefreshDevices();
            vm.Show();
        }

        private void StartOver_Click(object sender, RoutedEventArgs e) => Vm?.Restart();

        private void Start_Click(object sender, RoutedEventArgs e) => EngineStartRequested?.Invoke(this, EventArgs.Empty);

        private void Rumble_Click(object sender, RoutedEventArgs e)
        {
            if (Vm?.Selected is { } device) RumbleRequested?.Invoke(this, device.Id);
        }

        /// <summary>Space and Enter are keys under test while a keyboard is,
        /// and would press the button that has the focus.</summary>
        protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
        {
            if (Vm is { IsKeyboard: true } && e.Key is System.Windows.Input.Key.Space or System.Windows.Input.Key.Enter
                && e.OriginalSource is not ComboBoxItem)
                e.Handled = true;
            base.OnPreviewKeyDown(e);
        }
    }
}
