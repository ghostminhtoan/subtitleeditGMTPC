using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;
using System.Globalization;

namespace Nikse.SubtitleEdit.Controls;

public class CircularProgressBar : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<CircularProgressBar, double>(nameof(Value), 0.0);

    public static readonly StyledProperty<double> MaximumProperty =
        AvaloniaProperty.Register<CircularProgressBar, double>(nameof(Maximum), 100.0);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<CircularProgressBar, double>(nameof(StrokeThickness), 7.5);

    public static readonly StyledProperty<IBrush> TrackBrushProperty =
        AvaloniaProperty.Register<CircularProgressBar, IBrush>(nameof(TrackBrush), new SolidColorBrush(Color.Parse("#27272A")));

    public static readonly StyledProperty<IBrush> ProgressBrushProperty =
        AvaloniaProperty.Register<CircularProgressBar, IBrush>(nameof(ProgressBrush), new SolidColorBrush(Color.Parse("#00D2FF")));

    public static readonly StyledProperty<bool> ShowTextProperty =
        AvaloniaProperty.Register<CircularProgressBar, bool>(nameof(ShowText), true);

    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<CircularProgressBar, IBrush>(nameof(TextBrush), Brushes.White);

    public static readonly StyledProperty<double> FontSizeProperty =
        AvaloniaProperty.Register<CircularProgressBar, double>(nameof(FontSize), 21.0);

    static CircularProgressBar()
    {
        AffectsRender<CircularProgressBar>(
            ValueProperty,
            MaximumProperty,
            StrokeThicknessProperty,
            TrackBrushProperty,
            ProgressBrushProperty,
            ShowTextProperty,
            TextBrushProperty,
            FontSizeProperty);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public IBrush TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public IBrush ProgressBrush
    {
        get => GetValue(ProgressBrushProperty);
        set => SetValue(ProgressBrushProperty, value);
    }

    public bool ShowText
    {
        get => GetValue(ShowTextProperty);
        set => SetValue(ShowTextProperty, value);
    }

    public IBrush TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var bounds = Bounds;
        var minDim = Math.Min(bounds.Width, bounds.Height);
        if (minDim <= 0) return;

        var thickness = StrokeThickness;
        var radius = (minDim - thickness) / 2.0;
        if (radius <= 0) return;

        var center = new Point(bounds.Width / 2.0, bounds.Height / 2.0);

        // 1. Draw background circular track
        var trackPen = new Pen(TrackBrush, thickness, lineCap: PenLineCap.Round);
        context.DrawEllipse(null, trackPen, center, radius, radius);

        // 2. Draw progress arc
        var max = Maximum > 0 ? Maximum : 100.0;
        var pct = Math.Clamp(Value / max, 0.0, 1.0);
        var sweepAngle = pct * 360.0;

        if (sweepAngle >= 359.99)
        {
            var fullPen = new Pen(ProgressBrush, thickness, lineCap: PenLineCap.Round);
            context.DrawEllipse(null, fullPen, center, radius, radius);
        }
        else if (sweepAngle > 0.5)
        {
            var startRad = -90.0 * (Math.PI / 180.0);
            var endRad = (-90.0 + sweepAngle) * (Math.PI / 180.0);

            var p0 = new Point(center.X + radius * Math.Cos(startRad), center.Y + radius * Math.Sin(startRad));
            var p1 = new Point(center.X + radius * Math.Cos(endRad), center.Y + radius * Math.Sin(endRad));

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(p0, isFilled: false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, sweepAngle > 180.0, SweepDirection.Clockwise);
            }

            var progressPen = new Pen(ProgressBrush, thickness, lineCap: PenLineCap.Round);
            context.DrawGeometry(null, progressPen, geom);
        }

        // 3. Draw percentage text in center of circle
        if (ShowText)
        {
            var text = $"{(int)Math.Round(pct * 100.0)}%";
            var formattedText = new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
                FontSize,
                TextBrush);

            var textPos = new Point(center.X - formattedText.Width / 2.0, center.Y - formattedText.Height / 2.0);
            context.DrawText(formattedText, textPos);
        }
    }
}
