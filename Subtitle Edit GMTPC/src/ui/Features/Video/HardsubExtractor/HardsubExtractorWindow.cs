using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.Logic.ValueConverters;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public class HardsubExtractorWindow : Window
{
    private readonly HardsubExtractorViewModel _vm;

    public HardsubExtractorWindow(HardsubExtractorViewModel vm)
    {
        _vm = vm;
        UiUtil.InitializeWindow(this, GetType().Name);
        Title = Se.Language.Video.HardcodeSubtitleVideoToSubtitleTitle;
        CanResize = true;
        Width = 780;
        Height = 700;
        MinWidth = 650;
        MinHeight = 550;
        Background = EditorChrome.WindowBrush;
        vm.Window = this;
        DataContext = vm;

        var fileView = MakeFileView(vm);
        var vsfView = MakeVsfView(vm);
        var cropRoiView = MakeCropRoiView(vm);
        var performanceView = MakePerformanceView(vm);
        var progressView = MakeProgressView(vm);
        var logView = MakeLogView(vm);

        var buttonStart = UiUtil.MakeButton("Start Extraction", vm.StartExtractionCommand)
            .WithBindEnabled(nameof(vm.IsRunning), InverseBooleanConverter.Instance)
            .AsPrimary();

        var buttonOk = UiUtil.MakeButtonOk(vm.OkCommand)
            .WithBindEnabled(nameof(vm.IsRunning), InverseBooleanConverter.Instance);

        var buttonCancel = UiUtil.MakeButtonCancel(vm.CancelCommand);

        var buttonBar = UiUtil.MakeButtonBar(buttonStart, buttonOk, buttonCancel);

        var mainLayout = new StackPanel
        {
            Spacing = 10,
            Margin = UiUtil.MakeWindowMargin(),
            Children =
            {
                fileView,
                vsfView,
                cropRoiView,
                performanceView,
                progressView,
                logView,
                buttonBar
            }
        };

        Content = new ScrollViewer
        {
            Content = mainLayout
        };
    }

    private Border MakeFileView(HardsubExtractorViewModel vm)
    {
        var label = UiUtil.MakeLabel("Input Video:");
        var textBox = new TextBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            [!TextBox.TextProperty] = new Binding(nameof(vm.VideoFileName))
            {
                Mode = BindingMode.TwoWay
            }
        };
        var buttonBrowse = UiUtil.MakeButtonBrowse(vm.BrowseVideoCommand);

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(110) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            ColumnSpacing = 8
        };
        grid.Add(label, 0, 0);
        grid.Add(textBox, 1, 0);
        grid.Add(buttonBrowse, 2, 0);

        return new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = grid
        };
    }

    private Border MakeVsfView(HardsubExtractorViewModel vm)
    {
        var label = UiUtil.MakeLabel("VideoSubFinder:");
        var textBox = new TextBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            [!TextBox.TextProperty] = new Binding(nameof(vm.VsfPath))
            {
                Mode = BindingMode.TwoWay
            }
        };
        var buttonBrowse = UiUtil.MakeButtonBrowse(vm.BrowseVsfCommand);

        var statusLabel = new TextBlock
        {
            FontSize = 11,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 4, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.VsfStatusText))
        };

        var grid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(110) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            RowSpacing = 4,
            ColumnSpacing = 8
        };
        grid.Add(label, 0, 0);
        grid.Add(textBox, 1, 0);
        grid.Add(buttonBrowse, 2, 0);
        grid.Add(statusLabel, 1, 1);

        return new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = grid
        };
    }

    private Border MakeCropRoiView(HardsubExtractorViewModel vm)
    {
        var header = new TextBlock
        {
            Text = "Subtitle Detection Area (Region of Interest / ROI):",
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(120) },
                new ColumnDefinition { Width = new GridLength(20) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(120) },
            },
            RowSpacing = 8,
            ColumnSpacing = 8
        };

        var lblBottom = UiUtil.MakeLabel("Bottom End (%):");
        var upDownBottom = UiUtil.MakeNumericUpDownOneDecimal(0m, 1m, 110, vm, nameof(vm.CropBottomPercent), defaultValue: 0.25m);

        var lblTop = UiUtil.MakeLabel("Top End (%):");
        var upDownTop = UiUtil.MakeNumericUpDownOneDecimal(0m, 1m, 110, vm, nameof(vm.CropTopPercent), defaultValue: 0.00m);

        var lblLeft = UiUtil.MakeLabel("Left End (%):");
        var upDownLeft = UiUtil.MakeNumericUpDownOneDecimal(0m, 1m, 110, vm, nameof(vm.CropLeftPercent), defaultValue: 0.00m);

        var lblRight = UiUtil.MakeLabel("Right End (%):");
        var upDownRight = UiUtil.MakeNumericUpDownOneDecimal(0m, 1m, 110, vm, nameof(vm.CropRightPercent), defaultValue: 0.00m);

        grid.Add(lblBottom, 0, 0);
        grid.Add(upDownBottom, 1, 0);
        grid.Add(lblTop, 3, 0);
        grid.Add(upDownTop, 4, 0);

        grid.Add(lblLeft, 0, 1);
        grid.Add(upDownLeft, 1, 1);
        grid.Add(lblRight, 3, 1);
        grid.Add(upDownRight, 4, 1);

        var hint = new TextBlock
        {
            Text = "💡 Tip: 0.25 on Bottom End means scanning the bottom 25% of the video height (where standard hardsub appears).",
            FontSize = 11,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var panel = new StackPanel
        {
            Children = { header, grid, hint }
        };

        return new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = panel
        };
    }

    private Border MakePerformanceView(HardsubExtractorViewModel vm)
    {
        var chkCuda = UiUtil.MakeCheckBox("Enable NVIDIA CUDA GPU Acceleration (-uc)", vm, nameof(vm.UseCudaGpu));
        var chkAutoOcr = UiUtil.MakeCheckBox("Automatically open OCR window after image extraction", vm, nameof(vm.OpenOcrDialogAfterExtraction));

        var gridThreads = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(100) },
                new ColumnDefinition { Width = new GridLength(20) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(100) }
            },
            ColumnSpacing = 8,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var lblThreads = UiUtil.MakeLabel("CPU Threads:");
        var upDownThreads = UiUtil.MakeNumericUpDownInt(1, 64, Environment.ProcessorCount, 90, vm, nameof(vm.NumThreads));

        var lblOcrThreads = UiUtil.MakeLabel("OCR Threads:");
        var upDownOcrThreads = UiUtil.MakeNumericUpDownInt(1, 64, 8, 90, vm, nameof(vm.NumOcrThreads));

        gridThreads.Add(lblThreads, 0, 0);
        gridThreads.Add(upDownThreads, 1, 0);
        gridThreads.Add(lblOcrThreads, 3, 0);
        gridThreads.Add(upDownOcrThreads, 4, 0);

        var panel = new StackPanel
        {
            Spacing = 6,
            Children = { chkCuda, chkAutoOcr, gridThreads }
        };

        return new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Child = panel
        };
    }

    private StackPanel MakeProgressView(HardsubExtractorViewModel vm)
    {
        var progressBar = UiUtil.MakeProgressBar(8);
        progressBar.Bind(ProgressBar.ValueProperty, new Binding(nameof(vm.ProgressValue)));

        var statusText = new TextBlock
        {
            FontWeight = FontWeight.Medium,
            Margin = new Thickness(0, 4, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressText))
        };

        return new StackPanel
        {
            Spacing = 4,
            Children = { progressBar, statusText }
        };
    }

    private Border MakeLogView(HardsubExtractorViewModel vm)
    {
        var logTextBox = new TextBox
        {
            IsReadOnly = true,
            Height = 140,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 11,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            [!TextBox.TextProperty] = new Binding(nameof(vm.LogOutput))
        };

        return new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Child = logTextBox
        };
    }
}

