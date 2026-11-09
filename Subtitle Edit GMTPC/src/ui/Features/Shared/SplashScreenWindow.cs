using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Logic;
using System;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Shared;

public class SplashScreenWindow : Window
{
    private readonly CircularProgressBar _circularProgress;
    private readonly TextBlock _txtStatus;
    private readonly TextBlock _txtSubStatus;

    public SplashScreenWindow()
    {
        Title = "Subtitle Edit GMTPC";
        Width = 420;
        Height = 330;
        WindowDecorations = WindowDecorations.None;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CanResize = false;
        ShowInTaskbar = true;
        Topmost = true;
        Icon = UiUtil.GetSeIcon();

        Background = new SolidColorBrush(Color.Parse("#1A1A1E"));

        var border = new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#383842")),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(14),
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Blur = 24,
                Color = Color.FromArgb(140, 0, 0, 0),
                OffsetX = 0,
                OffsetY = 8
            }),
            Padding = new Thickness(24)
        };

        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); // Header: Title & Version
        rootGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star)); // Center: Circular Progress
        rootGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); // Footer: Status Text

        // 1. Header
        var headerStack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };

        var titleBlock = new TextBlock
        {
            Text = "Subtitle Edit GMTPC",
            FontSize = 18,
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var subTitleBlock = new TextBlock
        {
            Text = "Professional Subtitle & Karaoke Editor",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        };

        headerStack.Children.Add(titleBlock);
        headerStack.Children.Add(subTitleBlock);
        Grid.SetRow(headerStack, 0);
        rootGrid.Children.Add(headerStack);

        // 2. Center: Circular Progress Bar
        _circularProgress = new CircularProgressBar
        {
            Width = 110,
            Height = 110,
            StrokeThickness = 7.5,
            ProgressBrush = new SolidColorBrush(Color.Parse("#00D2FF")),
            TrackBrush = new SolidColorBrush(Color.Parse("#27272A")),
            TextBrush = Brushes.White,
            FontSize = 21,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Value = 0
        };
        Grid.SetRow(_circularProgress, 1);
        rootGrid.Children.Add(_circularProgress);

        // 3. Footer: Status text
        var footerStack = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 10, 0, 4)
        };

        _txtStatus = new TextBlock
        {
            Text = "Đang khởi tạo ứng dụng...",
            FontSize = 12.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#F4F4F5")),
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _txtSubStatus = new TextBlock
        {
            Text = "Vui lòng chờ trong giây lát...",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#71717A")),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 0)
        };

        footerStack.Children.Add(_txtStatus);
        footerStack.Children.Add(_txtSubStatus);
        Grid.SetRow(footerStack, 2);
        rootGrid.Children.Add(footerStack);

        border.Child = rootGrid;
        Content = border;
    }

    public async Task SetProgressAsync(double targetPercent, string status, string? subStatus = null)
    {
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            _txtStatus.Text = status;
            if (subStatus != null)
            {
                _txtSubStatus.Text = subStatus;
            }

            var start = _circularProgress.Value;
            var end = Math.Clamp(targetPercent, 0.0, 100.0);
            var steps = 4;
            var step = (end - start) / steps;

            for (int i = 1; i <= steps; i++)
            {
                _circularProgress.Value = start + step * i;
                await Task.Delay(14);
            }
            _circularProgress.Value = end;
        });
    }
}
