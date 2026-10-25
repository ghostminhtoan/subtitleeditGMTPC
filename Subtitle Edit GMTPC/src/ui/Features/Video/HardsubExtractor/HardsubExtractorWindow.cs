using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.Logic.Config.Language.Main;
using Nikse.SubtitleEdit.Logic.ValueConverters;
using System;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public class HardsubExtractorWindow : Window
{
    public HardsubExtractorWindow(HardsubExtractorViewModel vm)
    {
        Title = "Hardcode Subtitle Video to Subtitle (VideoSubFinder)";
        Width = 1180;
        Height = 840;
        MinWidth = 980;
        MinHeight = 700;
        CanResize = true;
        DataContext = vm;
        vm.Window = this;
        EditorChrome.ApplyWindow(this, EditorWindowStyles.VideoTool);

        var videoBoxView = MakeVideoBoxView(vm);
        var imageBoxView = MakeImageBoxView(vm);

        var topSplit = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Video Box
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Image Box
            },
            Margin = new Thickness(10, 10, 10, 5),
        };
        topSplit.Add(videoBoxView, 0, 0);
        topSplit.Add(imageBoxView, 0, 1);

        var bottomSettingsView = MakeBottomSettingsView(vm);
        var progressView = MakeProgressView(vm);
        var buttonBar = MakeButtonBar(vm);

        var mainLayout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Video Box & Image Box
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) }, // Settings & Paths
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) }, // Progress & Log
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) }, // Buttons
            },
        };

        mainLayout.Add(topSplit, 0, 0);
        mainLayout.Add(bottomSettingsView, 1, 0);
        mainLayout.Add(progressView, 2, 0);
        mainLayout.Add(buttonBar, 3, 0);

        Content = mainLayout;

        Loaded += delegate { UiUtil.RestoreWindowPosition(this); };
        Closing += delegate { UiUtil.SaveWindowPosition(this); };
    }

    private static Border MakeVideoBoxView(HardsubExtractorViewModel vm)
    {
        var header = new TextBlock
        {
            Text = "\u25B6 Video Box (Crop Subtitle Area)",
            FontWeight = FontWeight.Bold,
            FontSize = EditorChrome.ScaledFont(14),
            Margin = new Thickness(0, 0, 0, 6),
            Foreground = EditorChrome.AccentBrush,
        };

        // Video preview frame + 4-bar ROI overlay
        var previewImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            [!Image.SourceProperty] = new Binding(nameof(vm.PreviewBitmap)),
        };

        var cropOverlay = new VsfCropOverlayControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            [!VsfCropOverlayControl.VideoWidthProperty] = new Binding(nameof(vm.VideoWidth)),
            [!VsfCropOverlayControl.VideoHeightProperty] = new Binding(nameof(vm.VideoHeight)),
            [!VsfCropOverlayControl.TopPercentProperty] = new Binding(nameof(vm.TopLinePercent)) { Mode = BindingMode.TwoWay },
            [!VsfCropOverlayControl.BottomPercentProperty] = new Binding(nameof(vm.BottomLinePercent)) { Mode = BindingMode.TwoWay },
            [!VsfCropOverlayControl.LeftPercentProperty] = new Binding(nameof(vm.LeftLinePercent)) { Mode = BindingMode.TwoWay },
            [!VsfCropOverlayControl.RightPercentProperty] = new Binding(nameof(vm.RightLinePercent)) { Mode = BindingMode.TwoWay },
        };

        var videoFramePanel = new Panel
        {
            Background = Brushes.Black,
            Children = { previewImage, cropOverlay },
            Height = 280,
        };

        var videoFrameBorder = new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Child = videoFramePanel,
        };

        // Video timeline seek slider
        var timeSlider = new Slider
        {
            Minimum = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            [!Slider.MaximumProperty] = new Binding(nameof(vm.DurationSeconds)),
            [!Slider.ValueProperty] = new Binding(nameof(vm.PreviewPositionSeconds)) { Mode = BindingMode.TwoWay },
        };

        var timeText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 11,
            MinWidth = 130,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewPositionText)),
        };

        var timeRow = new Grid
        {
            ColumnSpacing = 6,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) },
            },
            Margin = new Thickness(0, 4, 0, 4),
        };
        timeRow.Add(timeSlider, 0, 0);
        timeRow.Add(timeText, 0, 1);

        // 4 Guide Lines Controls (2 Horizontal, 2 Vertical)
        var slidersGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) },
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
            Margin = new Thickness(0, 2),
        };

        // Horizontal bars (Top / Bottom)
        var topSlider = MakePercentSlider(vm, nameof(vm.TopLinePercent), "Top bar (Thanh ngang trên)");
        var bottomSlider = MakePercentSlider(vm, nameof(vm.BottomLinePercent), "Bottom bar (Thanh ngang dưới)");

        // Vertical bars (Left / Right)
        var leftSlider = MakePercentSlider(vm, nameof(vm.LeftLinePercent), "Left bar (Thanh dọc trái)");
        var rightSlider = MakePercentSlider(vm, nameof(vm.RightLinePercent), "Right bar (Thanh dọc phải)");

        slidersGrid.Add(topSlider, 0, 0);
        slidersGrid.Add(bottomSlider, 0, 1);
        slidersGrid.Add(leftSlider, 1, 0);
        slidersGrid.Add(rightSlider, 1, 1);

        // Presets & info
        var presetBottomBtn = UiUtil.MakeButton("Bottom Third (70%-95%)", vm.PresetBottomThirdCommand);
        var presetTopBtn = UiUtil.MakeButton("Top Third (5%-30%)", vm.PresetTopThirdCommand);
        var presetFullBtn = UiUtil.MakeButton("Full Frame", vm.PresetFullVideoCommand);

        var presetsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 2),
            Children = { presetBottomBtn, presetTopBtn, presetFullBtn },
        };

        var scanInfoText = new TextBlock
        {
            FontSize = 11,
            Foreground = EditorChrome.DimTextBrush,
            Margin = new Thickness(0, 2, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ScanAreaInfoText)),
        };

        var contentStack = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                header,
                videoFrameBorder,
                timeRow,
                slidersGrid,
                presetsRow,
                scanInfoText,
            },
        };

        return new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10),
            Child = contentStack,
        };
    }

    private static StackPanel MakePercentSlider(HardsubExtractorViewModel vm, string propertyName, string label)
    {
        var lbl = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = EditorChrome.DimTextBrush,
        };

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 1.0,
            SmallChange = 0.01,
            LargeChange = 0.05,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            [!Slider.ValueProperty] = new Binding(propertyName) { Source = vm, Mode = BindingMode.TwoWay },
        };

        return new StackPanel
        {
            Margin = new Thickness(2, 1),
            Children = { lbl, slider },
        };
    }

    private static Border MakeImageBoxView(HardsubExtractorViewModel vm)
    {
        var header = new TextBlock
        {
            Text = "\u25A3 Image Box (Captured Subtitle Frames)",
            FontWeight = FontWeight.Bold,
            FontSize = EditorChrome.ScaledFont(14),
            Margin = new Thickness(0, 0, 0, 6),
            Foreground = EditorChrome.AccentBrush,
        };

        // Large preview of selected captured image
        var selectedImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            [!Image.SourceProperty] = new Binding($"{nameof(vm.SelectedExtractedImage)}.{nameof(ExtractedImageModel.Bitmap)}"),
        };

        var placeholderText = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 12,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ImageBoxStatusText)),
        };

        var imageContainer = new Panel
        {
            Background = Brushes.Black,
            Children = { selectedImage, placeholderText },
            Height = 160,
        };

        var previewBorder = new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Child = imageContainer,
        };

        // List of extracted subtitle images
        var listBox = new ListBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Height = 190,
            [!ListBox.ItemsSourceProperty] = new Binding(nameof(vm.ExtractedImageItems)),
            [!ListBox.SelectedItemProperty] = new Binding(nameof(vm.SelectedExtractedImage)) { Mode = BindingMode.TwoWay },
            ItemTemplate = new FuncDataTemplate<ExtractedImageModel>((item, namescope) =>
            {
                var grid = new Grid
                {
                    ColumnSpacing = 8,
                    ColumnDefinitions =
                    {
                        new ColumnDefinition { Width = new GridLength(90, GridUnitType.Pixel) },
                        new ColumnDefinition { Width = new GridLength(45, GridUnitType.Pixel) },
                        new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                        new ColumnDefinition { Width = new GridLength(55, GridUnitType.Pixel) },
                    },
                    Margin = new Thickness(2, 2),
                    Height = 38,
                };

                var thumb = new Image
                {
                    Stretch = Stretch.Uniform,
                    MaxHeight = 36,
                    MaxWidth = 85,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    [!Image.SourceProperty] = new Binding(nameof(ExtractedImageModel.Bitmap)),
                };

                var indexBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeight.Bold,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.Index)) { StringFormat = "#{0}" },
                };

                var timeBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 11,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.TimeString)),
                };

                var durBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Foreground = EditorChrome.DimTextBrush,
                    FontSize = 11,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.DurationString)),
                };

                grid.Add(thumb, 0, 0);
                grid.Add(indexBlock, 0, 1);
                grid.Add(timeBlock, 0, 2);
                grid.Add(durBlock, 0, 3);

                return grid;
            }),
        };

        var contentStack = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                header,
                previewBorder,
                listBox,
            },
        };

        return new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10),
            Child = contentStack,
        };
    }

    private static Border MakeBottomSettingsView(HardsubExtractorViewModel vm)
    {
        // Video file picker row
        var videoBox = UiUtil.MakeTextBox(360, vm, nameof(vm.VideoFileName));
        var videoBrowseBtn = UiUtil.MakeButtonBrowse(vm.BrowseVideoCommand);
        var videoRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { videoBox, videoBrowseBtn },
        };

        // VSF binary picker row
        var vsfBox = UiUtil.MakeTextBox(360, vm, nameof(vm.VsfPath));
        var vsfBrowseBtn = UiUtil.MakeButtonBrowse(vm.BrowseVsfCommand);
        var vsfRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { vsfBox, vsfBrowseBtn },
        };

        // Time range row
        var beginBox = UiUtil.MakeTextBox(110, vm, nameof(vm.BeginTime));
        var endBox = UiUtil.MakeTextBox(110, vm, nameof(vm.EndTime));
        var timeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                UiUtil.MakeLabel("Begin:"),
                beginBox,
                UiUtil.MakeLabel("End:"),
                endBox,
            },
        };

        // Switches
        var checkCuda = UiUtil.MakeCheckBox("Enable NVIDIA CUDA GPU Acceleration (-uc)", vm, nameof(vm.UseCuda));
        var checkAutoOcr = UiUtil.MakeCheckBox("Automatically open OCR window after image extraction", vm, nameof(vm.AutoOpenOcr));

        // Text filtering & binarization controls
        var checkBinarize = UiUtil.MakeCheckBox("Lọc sạch nền chữ (Binarize Clean Background)", vm, nameof(vm.FilterBinarize));
        var thresholdLabel = UiUtil.MakeLabel("Ngưỡng:");
        var thresholdBox = UiUtil.MakeTextBox(50, vm, nameof(vm.FilterThreshold));
        var checkInvert = UiUtil.MakeCheckBox("Đảo màu (chữ đen nền trắng)", vm, nameof(vm.InvertBinarizeColors));

        var filterRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                checkBinarize,
                thresholdLabel,
                thresholdBox,
                checkInvert,
            },
        };

        var grid = new Grid
        {
            RowSpacing = 6,
            ColumnSpacing = 16,
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Auto) },
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
            Margin = new Thickness(10, 4, 10, 4),
        };

        var leftStack = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { UiUtil.MakeLabel("Video file:").WithWidth(100), videoRow } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { UiUtil.MakeLabel("VideoSubFinder:").WithWidth(100), vsfRow } },
            },
        };

        var rightStack = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                timeRow,
                filterRow,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { checkCuda, checkAutoOcr } },
            },
        };

        grid.Add(leftStack, 0, 0);
        grid.Add(rightStack, 0, 1);

        return new Border
        {
            Child = grid,
        };
    }

    private static Border MakeProgressView(HardsubExtractorViewModel vm)
    {
        var statusText = new TextBlock
        {
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressText)),
        };

        var percentBadge = new TextBlock
        {
            FontSize = 13,
            FontWeight = FontWeight.Bold,
            Foreground = EditorChrome.AccentBrush,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressPercentText)),
            [!TextBlock.IsVisibleProperty] = new Binding(nameof(vm.IsRunning)),
        };

        var headerGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) },
            },
            Children = { statusText, percentBadge },
        };
        Grid.SetColumn(statusText, 0);
        Grid.SetColumn(percentBadge, 1);

        var progressBar = new ProgressBar
        {
            Height = 20,
            Minimum = 0,
            Maximum = 100,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            [!ProgressBar.ValueProperty] = new Binding(nameof(vm.ProgressValue)),
            [!ProgressBar.IsVisibleProperty] = new Binding(nameof(vm.IsRunning)),
            CornerRadius = new CornerRadius(4),
        };

        var percentCenterText = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressPercentText)),
            [!TextBlock.IsVisibleProperty] = new Binding(nameof(vm.IsRunning)),
        };

        var progressPanel = new Grid
        {
            Children = { progressBar, percentCenterText },
        };

        var stack = new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(10, 4, 10, 4),
            Children = { headerGrid, progressPanel },
        };

        return new Border { Child = stack };
    }

    private static Border MakeButtonBar(HardsubExtractorViewModel vm)
    {
        var btnClear = UiUtil.MakeButton("Clear Folders", vm.ClearFoldersCommand);
        var btnCancel = UiUtil.MakeButtonCancel(vm.CancelCommand);

        var btnOcr = UiUtil.MakeButton("OCR Images", vm.OkCommand)
            .WithBindEnabled(nameof(vm.HasExtractedImages));

        var btnSearch = UiUtil.MakeButton("Run Search", vm.StartExtractionCommand)
            .WithBindEnabled(nameof(vm.IsRunning), InverseBooleanConverter.Instance)
            .AsPrimary();

        return EditorChrome.MakeButtonBar(
            null,
            btnClear,
            btnCancel,
            btnOcr,
            btnSearch);
    }
}
