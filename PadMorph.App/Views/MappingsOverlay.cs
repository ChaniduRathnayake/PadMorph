using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PadMorph.Common;

namespace PadMorph.Views
{
    /// <summary>
    /// The mappings in use, over the game: what each button does, one card for
    /// each virtual controller. A shortcut or macro step shows it and the same
    /// one hides it. Clicks and focus stay with the game.
    /// </summary>
    internal sealed class MappingsOverlay : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080, WS_EX_TRANSPARENT = 0x00000020;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        /// <summary>The most of the screen it covers, before it shrinks its
        /// text to fit.</summary>
        private const double Share = 0.85;
        private const double TallestColumn = 560;

        private readonly Func<(string Title, List<MappingsCard> Cards)> _read;
        private readonly DispatcherTimer _follow;
        private readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 6, 8) };
        private readonly WrapPanel _cards = new() { Orientation = Orientation.Vertical, MaxHeight = TallestColumn };
        private readonly Viewbox _fit = new() { StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform };
        private readonly Border _ground = new() { CornerRadius = new CornerRadius(10), Padding = new Thickness(14), BorderThickness = new Thickness(1) };
        private FlyoutPlacement.WorkArea _area;
        private string _shownTitle;
        private List<MappingsCard> _shown;

        public MappingsOverlay(Func<(string, List<MappingsCard>)> read)
        {
            _read = read;
            Title = "PadMorph";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SetResourceReference(FontFamilyProperty, "BodyFontFamily");
            var stack = new StackPanel();
            stack.Children.Add(_title);
            stack.Children.Add(_cards);
            _ground.Child = stack;
            _fit.Child = _ground;
            Content = _fit;

            SourceInitialized += (_, _) =>
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT);
            };
            SizeChanged += (_, _) => { if (IsVisible) Place(); };
            // A profile switch or an edit shows within half a second.
            _follow = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
            _follow.Tick += (_, _) => Refresh();
        }

        public void Toggle()
        {
            if (IsVisible)
            {
                _follow.Stop();
                Hide();
                return;
            }
            _area = FlyoutPlacement.Front();
            MaxWidth = _area.Width / _area.Scale * Share;
            MaxHeight = _area.Height / _area.Scale * Share;
            _shown = null;
            Refresh();
            Show();
            Place();
            _follow.Start();
        }

        public void Finish()
        {
            _follow.Stop();
            Close();
        }

        private void Place() => FlyoutPlacement.PlaceAt(this, _area, ActualWidth, ActualHeight, 50, 50);

        internal void Refresh()
        {
            var (title, cards) = _read();
            if (title == _shownTitle && MappingsList.Same(cards, _shown)) return;
            _shownTitle = title;
            _shown = cards;
            Draw(title, cards);
        }

        private void Draw(string title, List<MappingsCard> cards)
        {
            bool dark = EmberTheme.DarkGround;
            var text = Solid(dark ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A));
            var quiet = Solid(dark ? Color.FromRgb(0xC8, 0xC8, 0xC8) : Color.FromRgb(0x50, 0x50, 0x50));
            _ground.Background = Solid(dark ? Color.FromArgb(0xE8, 0x20, 0x20, 0x20) : Color.FromArgb(0xF0, 0xF3, 0xF3, 0xF3));
            _ground.BorderBrush = Solid(dark ? Color.FromRgb(0x3A, 0x3A, 0x3A) : Color.FromRgb(0xD0, 0xD0, 0xD0));
            _title.Foreground = text;
            _title.Text = title;

            _cards.Children.Clear();
            foreach (var card in cards)
            {
                _cards.Children.Add(new TextBlock
                {
                    Text = card.Title, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = text,
                    Margin = new Thickness(6, 6, 6, 4),
                });
                foreach (var line in card.Lines)
                {
                    var row = new Grid { Margin = new Thickness(6, 1.5, 18, 1.5) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
                    row.Children.Add(Cell(line.From, quiet, 0));
                    row.Children.Add(Cell(line.To, text, 1));
                    _cards.Children.Add(row);
                }
            }
        }

        private static TextBlock Cell(string text, Brush brush, int column)
        {
            var cell = new TextBlock
            {
                Text = text, Foreground = brush, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 10, 0),
            };
            Grid.SetColumn(cell, column);
            return cell;
        }

        private static SolidColorBrush Solid(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
