using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

/// <summary>
/// Interactive overlay control that renders 2 horizontal bars (Top, Bottom) and 
/// 2 vertical bars (Left, Right) on top of the video preview, supporting multi-region
/// visualization (up to 4 ROI regions) with dedicated color accents, direct click selection,
/// and actor labels.
/// </summary>
public class VsfCropOverlayControl : Control
{
    public static readonly StyledProperty<int> VideoWidthProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, int>(nameof(VideoWidth), 1920);

    public static readonly StyledProperty<int> VideoHeightProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, int>(nameof(VideoHeight), 1080);

    public static readonly StyledProperty<double> TopPercentProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, double>(nameof(TopPercent), 0.70);

    public static readonly StyledProperty<double> BottomPercentProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, double>(nameof(BottomPercent), 0.95);

    public static readonly StyledProperty<double> LeftPercentProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, double>(nameof(LeftPercent), 0.05);

    public static readonly StyledProperty<double> RightPercentProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, double>(nameof(RightPercent), 0.95);

    public static readonly StyledProperty<ObservableCollection<HardsubRegionModel>?> RegionsProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, ObservableCollection<HardsubRegionModel>?>(nameof(Regions));

    public static readonly StyledProperty<Color> ActiveRegionColorProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, Color>(nameof(ActiveRegionColor), Color.FromRgb(0x00, 0xE5, 0xFF));

    public static readonly StyledProperty<string> ActiveRegionNameProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, string>(nameof(ActiveRegionName), "Vùng 1");

    public static readonly StyledProperty<int> ActiveRegionIdProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, int>(nameof(ActiveRegionId), 1);

    public static readonly StyledProperty<bool> IsEyedropperActiveProperty =
        AvaloniaProperty.Register<VsfCropOverlayControl, bool>(nameof(IsEyedropperActive), false);

    public bool IsEyedropperActive
    {
        get => GetValue(IsEyedropperActiveProperty);
        set => SetValue(IsEyedropperActiveProperty, value);
    }

    public event Action<HardsubRegionModel>? RegionSelected;
    public event Action<double, double>? EyedropperClicked;

    private const double HandleHitSize = 10.0;
    private const double MinPercentSpan = 0.02;

    private enum DragMode
    {
        None,
        TopBar,
        BottomBar,
        LeftBar,
        RightBar,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        Move,
        DrawNewBox,
    }

    private DragMode _dragMode = DragMode.None;
    private Point _dragStartPoint;
    private double _dragStartTop;
    private double _dragStartBottom;
    private double _dragStartLeft;
    private double _dragStartRight;
    private Point? _eyedropperPointerPoint;

    private static readonly IImmutableSolidColorBrush DimBrush = new ImmutableSolidColorBrush(Colors.Black, 0.50);
    private static readonly IImmutableSolidColorBrush WhiteBrush = new ImmutableSolidColorBrush(Colors.White);
    private static readonly IImmutableSolidColorBrush DarkTagBrush = new ImmutableSolidColorBrush(Color.FromArgb(200, 20, 20, 20));

    public int VideoWidth
    {
        get => GetValue(VideoWidthProperty);
        set => SetValue(VideoWidthProperty, value);
    }

    public int VideoHeight
    {
        get => GetValue(VideoHeightProperty);
        set => SetValue(VideoHeightProperty, value);
    }

    public double TopPercent
    {
        get => GetValue(TopPercentProperty);
        set => SetValue(TopPercentProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public double BottomPercent
    {
        get => GetValue(BottomPercentProperty);
        set => SetValue(BottomPercentProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public double LeftPercent
    {
        get => GetValue(LeftPercentProperty);
        set => SetValue(LeftPercentProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public double RightPercent
    {
        get => GetValue(RightPercentProperty);
        set => SetValue(RightPercentProperty, Math.Clamp(value, 0.0, 1.0));
    }

    public ObservableCollection<HardsubRegionModel>? Regions
    {
        get => GetValue(RegionsProperty);
        set => SetValue(RegionsProperty, value);
    }

    public Color ActiveRegionColor
    {
        get => GetValue(ActiveRegionColorProperty);
        set => SetValue(ActiveRegionColorProperty, value);
    }

    public string ActiveRegionName
    {
        get => GetValue(ActiveRegionNameProperty);
        set => SetValue(ActiveRegionNameProperty, value);
    }

    public int ActiveRegionId
    {
        get => GetValue(ActiveRegionIdProperty);
        set => SetValue(ActiveRegionIdProperty, value);
    }

    static VsfCropOverlayControl()
    {
        AffectsRender<VsfCropOverlayControl>(
            VideoWidthProperty,
            VideoHeightProperty,
            TopPercentProperty,
            BottomPercentProperty,
            LeftPercentProperty,
            RightPercentProperty,
            RegionsProperty,
            ActiveRegionColorProperty,
            ActiveRegionNameProperty,
            ActiveRegionIdProperty,
            IsEyedropperActiveProperty);
    }

    public VsfCropOverlayControl()
    {
        ClipToBounds = true;
    }

    public Rect GetDisplayRect()
    {
        if (VideoWidth <= 0 || VideoHeight <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return new Rect();
        }

        var scale = Math.Min(Bounds.Width / VideoWidth, Bounds.Height / VideoHeight);
        var width = VideoWidth * scale;
        var height = VideoHeight * scale;
        return new Rect((Bounds.Width - width) / 2.0, (Bounds.Height - height) / 2.0, width, height);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var display = GetDisplayRect();
        if (display.Width <= 0 || display.Height <= 0)
        {
            return;
        }

        var topY = display.Y + TopPercent * display.Height;
        var bottomY = display.Y + BottomPercent * display.Height;
        var leftX = display.X + LeftPercent * display.Width;
        var rightX = display.X + RightPercent * display.Width;

        if (bottomY < topY) (topY, bottomY) = (bottomY, topY);
        if (rightX < leftX) (leftX, rightX) = (rightX, leftX);

        // 1. Dim the areas outside the active ROI box
        context.FillRectangle(DimBrush, new Rect(display.X, display.Y, display.Width, Math.Max(0, topY - display.Y)));
        context.FillRectangle(DimBrush, new Rect(display.X, bottomY, display.Width, Math.Max(0, display.Bottom - bottomY)));
        context.FillRectangle(DimBrush, new Rect(display.X, topY, Math.Max(0, leftX - display.X), Math.Max(0, bottomY - topY)));
        context.FillRectangle(DimBrush, new Rect(rightX, topY, Math.Max(0, display.Right - rightX), Math.Max(0, bottomY - topY)));

        // 2. Render other enabled regions with dashed borders and badges
        if (Regions != null)
        {
            foreach (var r in Regions)
            {
                if (!r.IsEnabled || r.Id == ActiveRegionId)
                {
                    continue;
                }

                var rTop = display.Y + r.TopPercent * display.Height;
                var rBottom = display.Y + r.BottomPercent * display.Height;
                var rLeft = display.X + r.LeftPercent * display.Width;
                var rRight = display.X + r.RightPercent * display.Width;

                if (rBottom < rTop) (rTop, rBottom) = (rBottom, rTop);
                if (rRight < rLeft) (rLeft, rRight) = (rRight, rLeft);

                var rRect = new Rect(rLeft, rTop, Math.Max(2, rRight - rLeft), Math.Max(2, rBottom - rTop));
                var rBrush = new ImmutableSolidColorBrush(r.Color);
                var rPen = new Pen(rBrush, 1.5, DashStyle.Dash);
                context.DrawRectangle(rPen, rRect);

                // Draw label badge for inactive enabled region
                var labelText = $"V{r.Id}: {(string.IsNullOrWhiteSpace(r.Actor) ? r.Name : r.Actor)}";
                DrawRegionBadge(context, rLeft, rTop, labelText, r.Color, false);
            }
        }

        // 3. Draw 4 guide lines across the entire preview for active region
        var activeBrush = new ImmutableSolidColorBrush(ActiveRegionColor);
        var activePen = new ImmutablePen(activeBrush, 2.0);
        var linePen = new ImmutablePen(new ImmutableSolidColorBrush(ActiveRegionColor, 0.65), 1.0);

        context.DrawLine(linePen, new Point(display.Left, topY), new Point(display.Right, topY));
        context.DrawLine(linePen, new Point(display.Left, bottomY), new Point(display.Right, bottomY));
        context.DrawLine(linePen, new Point(leftX, display.Top), new Point(leftX, display.Bottom));
        context.DrawLine(linePen, new Point(rightX, display.Top), new Point(rightX, display.Bottom));

        // 4. Highlight the bounded active subtitle crop rectangle
        var cropRect = new Rect(leftX, topY, Math.Max(2, rightX - leftX), Math.Max(2, bottomY - topY));
        context.DrawRectangle(activePen, cropRect);

        // 5. Draw active region badge
        var activeLabelText = $"{ActiveRegionName}";
        DrawRegionBadge(context, leftX, topY, activeLabelText, ActiveRegionColor, true);

        // 6. Draw interactive grip handles on the 4 bars
        var midX = (leftX + rightX) / 2.0;
        var midY = (topY + bottomY) / 2.0;
        var handleBrush = WhiteBrush;
        var handlePen = new ImmutablePen(activeBrush, 1.5);

        // Top horizontal grip bar
        context.FillRectangle(handleBrush, new Rect(midX - 16, topY - 3, 32, 6));
        context.DrawRectangle(handlePen, new Rect(midX - 16, topY - 3, 32, 6));

        // Bottom horizontal grip bar
        context.FillRectangle(handleBrush, new Rect(midX - 16, bottomY - 3, 32, 6));
        context.DrawRectangle(handlePen, new Rect(midX - 16, bottomY - 3, 32, 6));

        // Left vertical grip bar
        context.FillRectangle(handleBrush, new Rect(leftX - 3, midY - 16, 6, 32));
        context.DrawRectangle(handlePen, new Rect(leftX - 3, midY - 16, 6, 32));

        // Right vertical grip bar
        context.FillRectangle(handleBrush, new Rect(rightX - 3, midY - 16, 6, 32));
        context.DrawRectangle(handlePen, new Rect(rightX - 3, midY - 16, 6, 32));

        // Corner handles
        DrawCornerHandle(context, leftX, topY, activeBrush, handlePen);
        DrawCornerHandle(context, rightX, topY, activeBrush, handlePen);
        DrawCornerHandle(context, leftX, bottomY, activeBrush, handlePen);
        DrawCornerHandle(context, rightX, bottomY, activeBrush, handlePen);

        // 7. If Eyedropper mode is active, render precision crosshair at mouse pointer
        if (IsEyedropperActive && _eyedropperPointerPoint.HasValue && display.Contains(_eyedropperPointerPoint.Value))
        {
            var pt = _eyedropperPointerPoint.Value;
            var crossWhite = new ImmutablePen(Brushes.White, 1.5);
            var crossBlack = new ImmutablePen(Brushes.Black, 1.0);
            context.DrawLine(crossWhite, new Point(pt.X - 12, pt.Y), new Point(pt.X + 12, pt.Y));
            context.DrawLine(crossWhite, new Point(pt.X, pt.Y - 12), new Point(pt.X, pt.Y + 12));
            context.DrawEllipse(null, crossBlack, pt, 6, 6);
            context.DrawEllipse(null, crossWhite, pt, 7, 7);
        }
    }

    private static void DrawRegionBadge(DrawingContext context, double x, double y, string text, Color color, bool isActive)
    {
        var typeface = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);
        var formattedText = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            typeface,
            10.5,
            isActive ? Brushes.Black : Brushes.White);

        var padX = 5.0;
        var padY = 2.0;
        var badgeW = formattedText.Width + padX * 2;
        var badgeH = formattedText.Height + padY * 2;
        var badgeY = Math.Max(0, y - badgeH - 2);
        var badgeRect = new Rect(x, badgeY, badgeW, badgeH);

        var bgBrush = isActive ? new ImmutableSolidColorBrush(color) : DarkTagBrush;
        var borderPen = new ImmutablePen(new ImmutableSolidColorBrush(color), 1.0);

        context.DrawRectangle(bgBrush, borderPen, new RoundedRect(badgeRect, 3));
        context.DrawText(formattedText, new Point(x + padX, badgeY + padY));
    }

    private static void DrawCornerHandle(DrawingContext context, double x, double y, IBrush fillBrush, IPen borderPen)
    {
        var rect = new Rect(x - 4, y - 4, 8, 8);
        context.FillRectangle(fillBrush, rect);
        context.DrawRectangle(borderPen, rect);
    }

    private DragMode HitTest(Point point)
    {
        var display = GetDisplayRect();
        if (display.Width <= 0 || display.Height <= 0)
        {
            return DragMode.None;
        }

        var topY = display.Y + TopPercent * display.Height;
        var bottomY = display.Y + BottomPercent * display.Height;
        var leftX = display.X + LeftPercent * display.Width;
        var rightX = display.X + RightPercent * display.Width;

        bool Near(double a, double b) => Math.Abs(a - b) <= HandleHitSize;

        var nearTop = Near(point.Y, topY);
        var nearBottom = Near(point.Y, bottomY);
        var nearLeft = Near(point.X, leftX);
        var nearRight = Near(point.X, rightX);

        if (nearTop && nearLeft) return DragMode.TopLeft;
        if (nearTop && nearRight) return DragMode.TopRight;
        if (nearBottom && nearLeft) return DragMode.BottomLeft;
        if (nearBottom && nearRight) return DragMode.BottomRight;

        if (nearTop && point.X >= display.Left - HandleHitSize && point.X <= display.Right + HandleHitSize)
            return DragMode.TopBar;

        if (nearBottom && point.X >= display.Left - HandleHitSize && point.X <= display.Right + HandleHitSize)
            return DragMode.BottomBar;

        if (nearLeft && point.Y >= display.Top - HandleHitSize && point.Y <= display.Bottom + HandleHitSize)
            return DragMode.LeftBar;

        if (nearRight && point.Y >= display.Top - HandleHitSize && point.Y <= display.Bottom + HandleHitSize)
            return DragMode.RightBar;

        if (point.X > leftX && point.X < rightX && point.Y > topY && point.Y < bottomY)
        {
            return DragMode.Move;
        }

        return DragMode.None;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        var display = GetDisplayRect();
        if (display.Width <= 0 || display.Height <= 0)
        {
            return;
        }

        if (IsEyedropperActive)
        {
            _eyedropperPointerPoint = point;
            Cursor = new Cursor(StandardCursorType.Cross);
            InvalidateVisual();
            return;
        }
        else if (_eyedropperPointerPoint.HasValue)
        {
            _eyedropperPointerPoint = null;
            InvalidateVisual();
        }

        if (_dragMode == DragMode.DrawNewBox)
        {
            var curPx = Math.Clamp((point.X - display.X) / display.Width, 0.0, 1.0);
            var curPy = Math.Clamp((point.Y - display.Y) / display.Height, 0.0, 1.0);
            var startPx = Math.Clamp((_dragStartPoint.X - display.X) / display.Width, 0.0, 1.0);
            var startPy = Math.Clamp((_dragStartPoint.Y - display.Y) / display.Height, 0.0, 1.0);

            LeftPercent = Math.Min(startPx, curPx);
            RightPercent = Math.Max(startPx, curPx);
            TopPercent = Math.Min(startPy, curPy);
            BottomPercent = Math.Max(startPy, curPy);
            InvalidateVisual();
            return;
        }

        if (_dragMode == DragMode.None)
        {
            var hit = HitTest(point);
            Cursor = hit switch
            {
                DragMode.TopBar or DragMode.BottomBar => new Cursor(StandardCursorType.SizeNorthSouth),
                DragMode.LeftBar or DragMode.RightBar => new Cursor(StandardCursorType.SizeWestEast),
                DragMode.TopLeft or DragMode.BottomRight => new Cursor(StandardCursorType.TopLeftCorner),
                DragMode.TopRight or DragMode.BottomLeft => new Cursor(StandardCursorType.TopRightCorner),
                DragMode.Move => new Cursor(StandardCursorType.SizeAll),
                _ => Cursor.Default,
            };
            return;
        }

        var deltaX = (point.X - _dragStartPoint.X) / display.Width;
        var deltaY = (point.Y - _dragStartPoint.Y) / display.Height;

        switch (_dragMode)
        {
            case DragMode.TopBar:
                TopPercent = Math.Clamp(_dragStartTop + deltaY, 0.0, BottomPercent - MinPercentSpan);
                break;

            case DragMode.BottomBar:
                BottomPercent = Math.Clamp(_dragStartBottom + deltaY, TopPercent + MinPercentSpan, 1.0);
                break;

            case DragMode.LeftBar:
                LeftPercent = Math.Clamp(_dragStartLeft + deltaX, 0.0, RightPercent - MinPercentSpan);
                break;

            case DragMode.RightBar:
                RightPercent = Math.Clamp(_dragStartRight + deltaX, LeftPercent + MinPercentSpan, 1.0);
                break;

            case DragMode.TopLeft:
                TopPercent = Math.Clamp(_dragStartTop + deltaY, 0.0, BottomPercent - MinPercentSpan);
                LeftPercent = Math.Clamp(_dragStartLeft + deltaX, 0.0, RightPercent - MinPercentSpan);
                break;

            case DragMode.TopRight:
                TopPercent = Math.Clamp(_dragStartTop + deltaY, 0.0, BottomPercent - MinPercentSpan);
                RightPercent = Math.Clamp(_dragStartRight + deltaX, LeftPercent + MinPercentSpan, 1.0);
                break;

            case DragMode.BottomLeft:
                BottomPercent = Math.Clamp(_dragStartBottom + deltaY, TopPercent + MinPercentSpan, 1.0);
                LeftPercent = Math.Clamp(_dragStartLeft + deltaX, 0.0, RightPercent - MinPercentSpan);
                break;

            case DragMode.BottomRight:
                BottomPercent = Math.Clamp(_dragStartBottom + deltaY, TopPercent + MinPercentSpan, 1.0);
                RightPercent = Math.Clamp(_dragStartRight + deltaX, LeftPercent + MinPercentSpan, 1.0);
                break;

            case DragMode.Move:
                var width = _dragStartRight - _dragStartLeft;
                var height = _dragStartBottom - _dragStartTop;
                var newLeft = Math.Clamp(_dragStartLeft + deltaX, 0.0, 1.0 - width);
                var newTop = Math.Clamp(_dragStartTop + deltaY, 0.0, 1.0 - height);
                LeftPercent = newLeft;
                RightPercent = newLeft + width;
                TopPercent = newTop;
                BottomPercent = newTop + height;
                break;
        }

        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var point = e.GetPosition(this);
        var display = GetDisplayRect();

        // 1. Eyedropper mode intercept
        if (IsEyedropperActive && display.Width > 0 && display.Height > 0)
        {
            if (display.Contains(point))
            {
                var px = (point.X - display.X) / display.Width;
                var py = (point.Y - display.Y) / display.Height;
                EyedropperClicked?.Invoke(px, py);
            }
            _eyedropperPointerPoint = null;
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        _dragMode = HitTest(point);

        // 2. If not dragging any handle of active region, check if clicking inside any other enabled region
        if (_dragMode == DragMode.None && Regions != null && display.Width > 0 && display.Height > 0)
        {
            foreach (var r in Regions)
            {
                if (!r.IsEnabled || r.Id == ActiveRegionId)
                {
                    continue;
                }

                var rTop = display.Y + r.TopPercent * display.Height;
                var rBottom = display.Y + r.BottomPercent * display.Height;
                var rLeft = display.X + r.LeftPercent * display.Width;
                var rRight = display.X + r.RightPercent * display.Width;

                if (rBottom < rTop) (rTop, rBottom) = (rBottom, rTop);
                if (rRight < rLeft) (rLeft, rRight) = (rRight, rLeft);

                if (point.X >= rLeft && point.X <= rRight && point.Y >= rTop && point.Y <= rBottom)
                {
                    RegionSelected?.Invoke(r);
                    e.Handled = true;
                    return;
                }
            }
        }

        // 3. If still DragMode.None and inside video display area: start interactive Drag-to-Draw!
        if (_dragMode == DragMode.None && display.Width > 0 && display.Height > 0 && display.Contains(point))
        {
            _dragMode = DragMode.DrawNewBox;
            _dragStartPoint = point;
            var px = Math.Clamp((point.X - display.X) / display.Width, 0.0, 1.0);
            var py = Math.Clamp((point.Y - display.Y) / display.Height, 0.0, 1.0);
            TopPercent = py;
            BottomPercent = Math.Min(1.0, py + MinPercentSpan);
            LeftPercent = px;
            RightPercent = Math.Min(1.0, px + MinPercentSpan);
            e.Pointer.Capture(this);
            e.Handled = true;
            InvalidateVisual();
            return;
        }

        if (_dragMode != DragMode.None)
        {
            _dragStartPoint = point;
            _dragStartTop = TopPercent;
            _dragStartBottom = BottomPercent;
            _dragStartLeft = LeftPercent;
            _dragStartRight = RightPercent;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragMode != DragMode.None)
        {
            if (_dragMode == DragMode.DrawNewBox)
            {
                if (RightPercent - LeftPercent < MinPercentSpan)
                {
                    RightPercent = Math.Clamp(LeftPercent + MinPercentSpan, 0.0, 1.0);
                }
                if (BottomPercent - TopPercent < MinPercentSpan)
                {
                    BottomPercent = Math.Clamp(TopPercent + MinPercentSpan, 0.0, 1.0);
                }
            }
            _dragMode = DragMode.None;
            e.Pointer.Capture(null);
            e.Handled = true;
            InvalidateVisual();
        }
    }
}
