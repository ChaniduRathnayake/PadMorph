using System;
using System.Windows;
using System.Windows.Media;

namespace PadMorph.Controls
{
    /// <summary>A stick under test: where it is, each way -1 to 1 with down
    /// positive, and how far it has reached in each direction, from right and
    /// turning down the page.</summary>
    public sealed record StickPicture(double X, double Y, double[] Reach)
    {
        public static readonly StickPicture Rest = new(0, 0, Array.Empty<double>());
    }

    /// <summary>Draws a <see cref="StickPicture"/>: the full circle, the area
    /// the stick has covered in it and a dot where the stick is now. The page
    /// names it to a screen reader.</summary>
    public sealed class StickPictureView : FrameworkElement
    {
        private static DependencyProperty Drawn(string name, Type type, object value = null)
            => DependencyProperty.Register(name, type, typeof(StickPictureView),
                new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty PictureProperty = Drawn(nameof(Picture), typeof(StickPicture), StickPicture.Rest);
        public static readonly DependencyProperty GroundProperty = Drawn(nameof(Ground), typeof(Brush));
        public static readonly DependencyProperty LineProperty = Drawn(nameof(Line), typeof(Brush));
        public static readonly DependencyProperty AreaProperty = Drawn(nameof(Area), typeof(Brush));
        public static readonly DependencyProperty DotProperty = Drawn(nameof(Dot), typeof(Brush));

        public StickPictureView()
        {
            IsHitTestVisible = false;
            // Right on the stick is right on the picture in every language.
            FlowDirection = FlowDirection.LeftToRight;
        }

        public StickPicture Picture { get => (StickPicture)GetValue(PictureProperty); set => SetValue(PictureProperty, value); }
        public Brush Ground { get => (Brush)GetValue(GroundProperty); set => SetValue(GroundProperty, value); }
        public Brush Line { get => (Brush)GetValue(LineProperty); set => SetValue(LineProperty, value); }
        public Brush Area { get => (Brush)GetValue(AreaProperty); set => SetValue(AreaProperty, value); }
        public Brush Dot { get => (Brush)GetValue(DotProperty); set => SetValue(DotProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            double half = Math.Min(ActualWidth, ActualHeight) / 2, radius = half - 8;
            if (radius <= 0) return;
            var middle = new Point(ActualWidth / 2, ActualHeight / 2);
            dc.DrawEllipse(Ground, new Pen(Line, 1.5), middle, radius, radius);
            var picture = Picture ?? StickPicture.Rest;
            var reach = picture.Reach;
            if (reach is { Length: > 2 } && Array.Exists(reach, r => r > 0))
            {
                var shape = new StreamGeometry();
                using (var pen = shape.Open())
                    for (int i = 0; i < reach.Length; i++)
                    {
                        double turn = 2 * Math.PI * i / reach.Length, far = Math.Min(reach[i], 1) * radius;
                        var at = new Point(middle.X + Math.Cos(turn) * far, middle.Y + Math.Sin(turn) * far);
                        if (i == 0) pen.BeginFigure(at, true, true);
                        else pen.LineTo(at, true, true);
                    }
                shape.Freeze();
                dc.DrawGeometry(Area, new Pen(Dot, 1.5), shape);
            }
            var cross = new Pen(Line, 1);
            dc.DrawLine(cross, new Point(middle.X - radius, middle.Y), new Point(middle.X + radius, middle.Y));
            dc.DrawLine(cross, new Point(middle.X, middle.Y - radius), new Point(middle.X, middle.Y + radius));
            dc.DrawEllipse(Dot, null, new Point(middle.X + Math.Clamp(picture.X, -1, 1) * radius, middle.Y + Math.Clamp(picture.Y, -1, 1) * radius), 6, 6);
        }
    }
}
