using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

/// <summary>
/// Interactive overlay control that renders 2 horizontal bars (Top, Bottom) and 
/// 2 vertical bars (Left, Right) on top of the video preview, replicating the 
/// VideoSubFinder Video Box ROI selector.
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
    }

    private DragMode _dragMode = DragMode.None;
    private Point _dragStartPoint;
    private double _dragStartTop;
    private double _dragStartBottom;
    private double _dragStartLeft;
    private double _dragStartRight;

    private static readonly IImmutableSolidColorBrush DimBrush = new ImmutableSolidColorBrush(Colors.Black, 0.55);
    private static readonly IImmutableSolidColorBrush AccentBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x00, 0xd0, 0x84));
    private static readonly IImmutableSolidColorBrush LineBrush = new ImmutableSolidColorBrush(Color.FromRgb(0x2e, 0x9b, 0xe0));
    private static readonly IImmutableSolidColorBrush HandleBrush = new ImmutableSolidColorBrush(Color.FromRgb(0xff, 0xff, 0xff));
    private static readonly ImmutablePen LinePen = new(LineBrush, 2);
    private static readonly ImmutablePen BoxPen = new(AccentBrush, 2);
    private static readonly ImmutablePen HandlePen = new(LineBrush, 1.5);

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

    static VsfCropOverlayControl()
    {
        AffectsRender<VsfCropOverlayControl>(
            VideoWidthProperty,
            VideoHeightProperty,
            TopPercentProperty,
            BottomPercentProperty,
            LeftPercentProperty,
            RightPercentProperty);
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

        // Ensure proper ordering
        if (bottomY < topY) (topY, bottomY) = (bottomY, topY);
        if (rightX < leftX) (leftX, rightX) = (rightX, leftX);

        // 1. Dim the areas outside the ROI box
        context.FillRectangle(DimBrush, new Rect(display.X, display.Y, display.Width, Math.Max(0, topY - display.Y)));
        context.FillRectangle(DimBrush, new Rect(display.X, bottomY, display.Width, Math.Max(0, display.Bottom - bottomY)));
        context.FillRectangle(DimBrush, new Rect(display.X, topY, Math.Max(0, leftX - display.X), Math.Max(0, bottomY - topY)));
        context.FillRectangle(DimBrush, new Rect(rightX, topY, Math.Max(0, display.Right - rightX), Math.Max(0, bottomY - topY)));

        // 2. Draw the 2 horizontal bars across the entire video width
        context.DrawLine(LinePen, new Point(display.Left, topY), new Point(display.Right, topY));
        context.DrawLine(LinePen, new Point(display.Left, bottomY), new Point(display.Right, bottomY));

        // 3. Draw the 2 vertical bars across the entire video height
        context.DrawLine(LinePen, new Point(leftX, display.Top), new Point(leftX, display.Bottom));
        context.DrawLine(LinePen, new Point(rightX, display.Top), new Point(rightX, display.Bottom));

        // 4. Highlight the bounded subtitle crop rectangle
        var cropRect = new Rect(leftX, topY, Math.Max(1, rightX - leftX), Math.Max(1, bottomY - topY));
        context.DrawRectangle(BoxPen, cropRect);

        // 5. Draw interactive grip handles on the 4 bars
        var midX = (leftX + rightX) / 2.0;
        var midY = (topY + bottomY) / 2.0;

        // Top horizontal grip bar
        context.FillRectangle(HandleBrush, new Rect(midX - 16, topY - 3, 32, 6));
        context.DrawRectangle(HandlePen, new Rect(midX - 16, topY - 3, 32, 6));

        // Bottom horizontal grip bar
        context.FillRectangle(HandleBrush, new Rect(midX - 16, bottomY - 3, 32, 6));
        context.DrawRectangle(HandlePen, new Rect(midX - 16, bottomY - 3, 32, 6));

        // Left vertical grip bar
        context.FillRectangle(HandleBrush, new Rect(leftX - 3, midY - 16, 6, 32));
        context.DrawRectangle(HandlePen, new Rect(leftX - 3, midY - 16, 6, 32));

        // Right vertical grip bar
        context.FillRectangle(HandleBrush, new Rect(rightX - 3, midY - 16, 6, 32));
        context.DrawRectangle(HandlePen, new Rect(rightX - 3, midY - 16, 6, 32));

        // Corner handles
        DrawCornerHandle(context, leftX, topY);
        DrawCornerHandle(context, rightX, topY);
        DrawCornerHandle(context, leftX, bottomY);
        DrawCornerHandle(context, rightX, bottomY);
    }

    private static void DrawCornerHandle(DrawingContext context, double x, double y)
    {
        var rect = new Rect(x - 4, y - 4, 8, 8);
        context.FillRectangle(AccentBrush, rect);
        context.DrawRectangle(HandlePen, rect);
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

        // Horizontal bars (allow clicking anywhere along the horizontal bar)
        if (nearTop && point.X >= display.Left - HandleHitSize && point.X <= display.Right + HandleHitSize)
            return DragMode.TopBar;

        if (nearBottom && point.X >= display.Left - HandleHitSize && point.X <= display.Right + HandleHitSize)
            return DragMode.BottomBar;

        // Vertical bars (allow clicking anywhere along the vertical bar)
        if (nearLeft && point.Y >= display.Top - HandleHitSize && point.Y <= display.Bottom + HandleHitSize)
            return DragMode.LeftBar;

        if (nearRight && point.Y >= display.Top - HandleHitSize && point.Y <= display.Bottom + HandleHitSize)
            return DragMode.RightBar;

        // Inside crop box -> move whole box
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
        _dragMode = HitTest(point);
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
            _dragMode = DragMode.None;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }
}

