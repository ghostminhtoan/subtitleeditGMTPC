using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.Logic.Config.Language.Main;
using Nikse.SubtitleEdit.Logic.ValueConverters;
using Nikse.SubtitleEdit.Features.Shared.ColorPicker;
using Nikse.SubtitleEdit.Features.Assa.AssaImageColorPicker;
using System.IO;
using System;
using System.Globalization;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public class HardsubExtractorWindow : Window
{
    public HardsubExtractorWindow(HardsubExtractorViewModel vm)
    {
        Title = "Hardcode Subtitle Video to Subtitle (VideoSubFinder Multi-Region ASS)";
        Width = 1240;
        Height = 890;
        MinWidth = 1000;
        MinHeight = 720;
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
            Margin = new Thickness(10, 8, 10, 4),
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
        Closing += delegate
        {
            vm.PauseVideo();
            vm.SavePersistentSettings();
            UiUtil.SaveWindowPosition(this);
        };

        KeyDown += (s, e) =>
        {
            if (e.Key == Key.Space && !(e.Source is TextBox))
            {
                e.Handled = true;
                vm.TogglePlayPause();
            }
        };
    }

    private static Border MakeVideoBoxView(HardsubExtractorViewModel vm)
    {
        var header = new TextBlock
        {
            Text = "\u25B6 Video Box (Crop Subtitle Area - Multi-Region ROI & Player)",
            FontWeight = FontWeight.Bold,
            FontSize = EditorChrome.ScaledFont(13.5),
            Margin = new Thickness(0, 0, 0, 4),
            Foreground = EditorChrome.AccentBrush,
        };

        // Video preview frame + 4-bar ROI overlay supporting up to 4 regions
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
            [!VsfCropOverlayControl.RegionsProperty] = new Binding(nameof(vm.Regions)),
            [!VsfCropOverlayControl.ActiveRegionColorProperty] = new Binding(nameof(vm.ActiveRegionColor)),
            [!VsfCropOverlayControl.ActiveRegionNameProperty] = new Binding(nameof(vm.ActiveRegionName)),
            [!VsfCropOverlayControl.ActiveRegionIdProperty] = new Binding($"{nameof(vm.SelectedRegion)}.{nameof(HardsubRegionModel.Id)}"),
            [!VsfCropOverlayControl.IsEyedropperActiveProperty] = new Binding(nameof(vm.IsEyedropperActive)),
        };

        // Clicking on any other enabled region box directly on the video canvas selects that region
        cropOverlay.RegionSelected += r => vm.SelectRegion(r);
        cropOverlay.EyedropperClicked += (px, py) => vm.OnEyedropperClicked(px, py);

        var videoFramePanel = new Panel
        {
            Background = Brushes.Black,
            Children = { previewImage, cropOverlay },
            Height = 250,
        };

        var videoFrameBorder = new Border
        {
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            ClipToBounds = true,
            Child = videoFramePanel,
        };

        // Video playback controls + timeline seek slider
        var timeControlsRow = MakePlaybackControlsRow(vm);

        // Multi-Region Selector Bar (4 distinct horizontal cards with row: 0, column: i)
        var regionSelectorBar = MakeRegionSelectorBar(vm);

        // 4 Guide Lines Controls for active region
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

        var topSlider = MakePercentSlider(vm, nameof(vm.TopLinePercent), "Top bar (Thanh ngang trên)");
        var bottomSlider = MakePercentSlider(vm, nameof(vm.BottomLinePercent), "Bottom bar (Thanh ngang dưới)");
        var leftSlider = MakePercentSlider(vm, nameof(vm.LeftLinePercent), "Left bar (Thanh dọc trái)");
        var rightSlider = MakePercentSlider(vm, nameof(vm.RightLinePercent), "Right bar (Thanh dọc phải)");

        slidersGrid.Add(topSlider, 0, 0);
        slidersGrid.Add(bottomSlider, 1, 0);
        slidersGrid.Add(leftSlider, 0, 1);
        slidersGrid.Add(rightSlider, 1, 1);

        // Presets & info
        var presetBottomBtn = UiUtil.MakeButton("Bottom Third (70%-95%)", vm.PresetBottomThirdCommand);
        var presetTopBtn = UiUtil.MakeButton("Top Third (5%-30%)", vm.PresetTopThirdCommand);
        var presetFullBtn = UiUtil.MakeButton("Full Frame", vm.PresetFullVideoCommand);

        var presetsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 2, 0, 2),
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
            Spacing = 3,
            Children =
            {
                header,
                videoFrameBorder,
                timeControlsRow,
                regionSelectorBar,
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
            Padding = new Thickness(8),
            Child = contentStack,
        };
    }

    private static Grid MakePlaybackControlsRow(HardsubExtractorViewModel vm)
    {
        // Play / Pause / Stop buttons
        var btnStepBack = UiUtil.MakeButton("⏪ -1s", vm.StepBack1SecCommand);
        btnStepBack.FontSize = 10.5;
        btnStepBack.Padding = new Thickness(6, 2);

        var btnPlayPause = UiUtil.MakeButton("▶ Play", vm.TogglePlayPauseCommand);
        btnPlayPause.FontSize = 10.5;
        btnPlayPause.Padding = new Thickness(8, 2);
        btnPlayPause[!Button.ContentProperty] = new Binding(nameof(vm.PlayPauseButtonText));

        var btnStop = UiUtil.MakeButton("⏹ Stop", vm.StopVideoCommand);
        btnStop.FontSize = 10.5;
        btnStop.Padding = new Thickness(6, 2);

        var btnStepForward = UiUtil.MakeButton("⏩ +1s", vm.StepForward1SecCommand);
        btnStepForward.FontSize = 10.5;
        btnStepForward.Padding = new Thickness(6, 2);

        var playbackButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { btnStepBack, btnPlayPause, btnStop, btnStepForward },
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
            MinWidth = 120,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewPositionText)),
        };

        var row = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Playback buttons
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Slider
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Time text
            },
            Margin = new Thickness(0, 3, 0, 3),
        };

        row.Add(playbackButtons, 0, 0);
        row.Add(timeSlider, 0, 1);
        row.Add(timeText, 0, 2);

        return row;
    }

    private static Control MakeRegionSelectorBar(HardsubExtractorViewModel vm)
    {
        var grid = new Grid
        {
            ColumnSpacing = 6,
            Margin = new Thickness(0, 3, 0, 3),
        };

        for (int i = 0; i < 4; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        // Add 4 distinct region cards in row: 0, column: i
        for (int i = 0; i < vm.Regions.Count && i < 4; i++)
        {
            var region = vm.Regions[i];
            var card = MakeRegionCard(vm, region);
            grid.Add(card, 0, i); // ROW: 0, COLUMN: i
        }

        return grid;
    }

    private static Border MakeRegionCard(HardsubExtractorViewModel vm, HardsubRegionModel region)
    {
        var brush = new ImmutableSolidColorBrush(region.Color);

        var colorDot = new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = brush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };

        var check = new CheckBox
        {
            Padding = new Thickness(2, 0, 0, 0),
            Margin = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(region.IsEnabled)) { Source = region, Mode = BindingMode.TwoWay },
        };

        var titleBlock = new TextBlock
        {
            Text = $"V{region.Id}",
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 4, 0),
        };

        var selectBtn = new Button
        {
            Content = "Chọn",
            FontSize = 10,
            Padding = new Thickness(6, 1),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        selectBtn.Click += (s, e) => vm.SelectRegion(region);

        var topRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Check
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Dot
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Title
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Spacer
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }, // Select button
            },
        };
        topRow.Add(check, 0, 0);
        topRow.Add(colorDot, 0, 1);
        topRow.Add(titleBlock, 0, 2);
        topRow.Add(selectBtn, 0, 4);

        var actorLabel = new TextBlock
        {
            Text = "Actor:",
            FontSize = 10,
            Foreground = EditorChrome.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0),
        };

        var actorBox = new TextBox
        {
            FontSize = 10.5,
            Height = 24,
            Padding = new Thickness(4, 1),
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBox.TextProperty] = new Binding(nameof(region.Actor)) { Source = region, Mode = BindingMode.TwoWay },
        };

        var bottomRow = new Grid
        {
            Margin = new Thickness(0, 3, 0, 0),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
        };
        bottomRow.Add(actorLabel, 0, 0);
        bottomRow.Add(actorBox, 0, 1);

        var colorLabel = new TextBlock
        {
            Text = "Màu chữ:",
            FontSize = 9.5,
            Foreground = EditorChrome.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0),
        };

        var colorSwatch = new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(1),
            BorderBrush = EditorChrome.LineBrush,
            Background = new ImmutableSolidColorBrush(region.TextColor),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
        };

        var hexText = new TextBlock
        {
            FontSize = 9.5,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(region.TextColorHex)) { Source = region },
        };

        region.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(region.TextColor))
            {
                colorSwatch.Background = new ImmutableSolidColorBrush(region.TextColor);
            }
        };

        var colorBtn = UiUtil.MakeButton("🎨 Bảng màu");
        colorBtn.Click += (s, e) => OpenColorPickerDialog(s as Control, vm, region);
        colorBtn.FontSize = 9;
        colorBtn.Padding = new Thickness(4, 1);
        ToolTip.SetTip(colorBtn, "Mở bảng chọn màu (có bánh xe màu, RGB, Hex và nút lấy màu từ video)");

        colorSwatch.PointerPressed += (s, e) => OpenColorPickerDialog(s as Control, vm, region);
        ToolTip.SetTip(colorSwatch, "Bấm để mở bảng chọn màu và ống hút màu");

        hexText.PointerPressed += (s, e) => OpenColorPickerDialog(s as Control, vm, region);
        ToolTip.SetTip(hexText, "Bấm để mở bảng chọn màu và ống hút màu");

        var pickBtn = UiUtil.MakeButton("🎯 Hút nhanh");
        pickBtn.Click += (s, e) => vm.StartEyedropper(region);
        pickBtn.FontSize = 9;
        pickBtn.Padding = new Thickness(4, 1);
        ToolTip.SetTip(pickBtn, "Bật ống hút màu trực tiếp trên video");

        var colorRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 3, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { colorLabel, colorSwatch, hexText, colorBtn, pickBtn },
        };

        var cardContent = new StackPanel
        {
            Children = { topRow, bottomRow, colorRow },
        };

        var cardBorder = new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderThickness = new Thickness(1.8),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 4),
            Child = cardContent,
        };

        // Click anywhere on the card to select this region
        cardBorder.PointerPressed += (s, e) =>
        {
            if (!(e.Source is TextBox) && !(e.Source is CheckBox))
            {
                vm.SelectRegion(region);
            }
        };

        void UpdateBorderHighlight()
        {
            cardBorder.BorderBrush = vm.SelectedRegion == region ? brush : EditorChrome.LineBrush;
        }

        UpdateBorderHighlight();
        vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(vm.SelectedRegion))
            {
                UpdateBorderHighlight();
            }
        };

        return cardBorder;
    }

    private static async void OpenColorPickerDialog(Control? sourceControl, HardsubExtractorViewModel vm, HardsubRegionModel region)
    {
        var owner = vm.Window ?? (sourceControl != null ? TopLevel.GetTopLevel(sourceControl) as Window : null);
        var pickerVm = new ColorPickerViewModel();
        pickerVm.Initialize(region.TextColor);
        pickerVm.ShowAlpha = false;

        if (!string.IsNullOrEmpty(vm.VideoFileName) && File.Exists(vm.VideoFileName))
        {
            pickerVm.CanSelectFromImage = true;
            pickerVm.PickFromImageAsync = async (dialogOwner) =>
            {
                var imagePickerVm = new AssaImageColorPickerViewModel();
                imagePickerVm.InitializeForColorSelection(
                    vm.VideoFileName,
                    vm.VideoWidth,
                    vm.VideoHeight,
                    vm.PreviewPositionSeconds);

                var imagePickerWin = new AssaImageColorPickerWindow(imagePickerVm);
                await WindowService.ShowModalAsync(dialogOwner, imagePickerWin);

                if (imagePickerVm.OkPressed && imagePickerVm.SelectedColor is { } picked)
                {
                    return picked;
                }
                return null;
            };
        }

        var pickerWin = new ColorPickerWindow(pickerVm);
        if (owner != null)
        {
            await WindowService.ShowModalAsync(owner, pickerWin);
        }
        else
        {
            pickerWin.Show();
        }

        if (pickerVm.OkPressed)
        {
            region.TextColor = pickerVm.SelectedColor;
            region.TextColorHex = $"#{pickerVm.SelectedColor.R:X2}{pickerVm.SelectedColor.G:X2}{pickerVm.SelectedColor.B:X2}";
        }
    }

    private static void ShowColorPresetMenu(Control target, HardsubRegionModel region)
    {
        var menu = new ContextMenu();

        void AddItem(string name, Color c)
        {
            var item = new MenuItem
            {
                Header = name,
                Icon = new Border
                {
                    Width = 14,
                    Height = 14,
                    CornerRadius = new CornerRadius(2),
                    Background = new ImmutableSolidColorBrush(c),
                    BorderBrush = Brushes.Gray,
                    BorderThickness = new Thickness(1),
                },
            };
            item.Click += (s, e) => region.TextColor = c;
            menu.Items.Add(item);
        }

        AddItem("⚪ Trắng (#FFFFFF - Mặc định)", Colors.White);
        AddItem("🟡 Vàng tươi (#FFFF00)", Color.FromRgb(0xFF, 0xFF, 0x00));
        AddItem("🟡 Vàng nghệ (#FFD700)", Color.FromRgb(0xFF, 0xD7, 0x00));
        AddItem("🔵 Xanh lơ (#00E5FF)", Color.FromRgb(0x00, 0xE5, 0xFF));
        AddItem("🟢 Xanh lá (#00E676)", Color.FromRgb(0x00, 0xE6, 0x76));
        AddItem("🔴 Đỏ cam (#FF3B30)", Color.FromRgb(0xFF, 0x3B, 0x30));

        menu.Open(target);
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
            Text = "\u25A3 Image Box (Captured Subtitle Frames & ASS Actors)",
            FontWeight = FontWeight.Bold,
            FontSize = EditorChrome.ScaledFont(13.5),
            Margin = new Thickness(0, 0, 0, 4),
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

        // List of extracted subtitle images with Actor Badge
        var listBox = new ListBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Height = 220,
            [!ListBox.ItemsSourceProperty] = new Binding(nameof(vm.ExtractedImageItems)),
            [!ListBox.SelectedItemProperty] = new Binding(nameof(vm.SelectedExtractedImage)) { Mode = BindingMode.TwoWay },
            ItemTemplate = new FuncDataTemplate<ExtractedImageModel>((item, namescope) =>
            {
                var grid = new Grid
                {
                    ColumnSpacing = 6,
                    ColumnDefinitions =
                    {
                        new ColumnDefinition { Width = new GridLength(85, GridUnitType.Pixel) }, // Thumbnail
                        new ColumnDefinition { Width = new GridLength(35, GridUnitType.Pixel) }, // #
                        new ColumnDefinition { Width = new GridLength(80, GridUnitType.Pixel) }, // Actor Badge
                        new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },  // Time
                        new ColumnDefinition { Width = new GridLength(50, GridUnitType.Pixel) }, // Duration
                    },
                    Margin = new Thickness(2, 1),
                    Height = 36,
                };

                var thumb = new Image
                {
                    Stretch = Stretch.Uniform,
                    MaxHeight = 34,
                    MaxWidth = 80,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    [!Image.SourceProperty] = new Binding(nameof(ExtractedImageModel.Bitmap)),
                };

                var indexBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    FontWeight = FontWeight.Bold,
                    FontSize = 11,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.Index)) { StringFormat = "#{0}" },
                };

                // Actor badge with region-specific color accent
                var actorText = new TextBlock
                {
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.ActorBadge)),
                };

                var actorBadge = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(4, 2),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new ImmutableSolidColorBrush(item?.RegionColor ?? Colors.Cyan),
                    Background = new ImmutableSolidColorBrush(item?.RegionColor ?? Colors.Cyan, 0.20),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = actorText,
                };

                var timeBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                    FontSize = 10.5,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.TimeString)),
                };

                var durBlock = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Foreground = EditorChrome.DimTextBrush,
                    FontSize = 10.5,
                    [!TextBlock.TextProperty] = new Binding(nameof(ExtractedImageModel.DurationString)),
                };

                grid.Add(thumb, 0, 0);
                grid.Add(indexBlock, 0, 1);
                grid.Add(actorBadge, 0, 2);
                grid.Add(timeBlock, 0, 3);
                grid.Add(durBlock, 0, 4);

                return grid;
            }),
        };

        var btnDelete = UiUtil.MakeButton("🗑 Xóa ảnh (Del)", vm.DeleteSelectedImageCommand)
            .WithBindEnabled(nameof(vm.HasExtractedImages));
        btnDelete.FontSize = 10;
        btnDelete.Padding = new Thickness(6, 2);
        ToolTip.SetTip(btnDelete, "Xóa khung hình đang chọn khỏi danh sách OCR (Phím tắt: Delete / Backspace)");

        var btnRemoveBlank = UiUtil.MakeButton("🧹 Lọc rác", vm.RemoveSuspectedBlankImagesCommand)
            .WithBindEnabled(nameof(vm.HasExtractedImages));
        btnRemoveBlank.FontSize = 10;
        btnRemoveBlank.Padding = new Thickness(6, 2);
        ToolTip.SetTip(btnRemoveBlank, "Quét và loại bỏ tất cả ảnh trống không có chữ");

        var btnLoop = UiUtil.MakeButton("▶ Lặp 2s", vm.LoopPlaySelectedImageCommand)
            .WithBindEnabled(nameof(vm.HasExtractedImages));
        btnLoop.FontSize = 10;
        btnLoop.Padding = new Thickness(6, 2);
        ToolTip.SetTip(btnLoop, "Phát 2 giây video tại khung hình này");

        var imageActionsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 3, 0, 0),
            Children = { btnDelete, btnRemoveBlank, btnLoop },
        };

        listBox.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Delete || e.Key == Key.Back)
            {
                e.Handled = true;
                vm.DeleteSelectedImage();
            }
        };

        listBox.DoubleTapped += (s, e) =>
        {
            vm.LoopPlaySelectedImage();
        };

        var contentStack = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                header,
                previewBorder,
                listBox,
                imageActionsRow,
            },
        };

        return new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Child = contentStack,
        };
    }

    private static Border MakeBottomSettingsView(HardsubExtractorViewModel vm)
    {
        // Video file picker row
        var videoBox = UiUtil.MakeTextBox(340, vm, nameof(vm.VideoFileName));
        var videoBrowseBtn = UiUtil.MakeButtonBrowse(vm.BrowseVideoCommand);
        var videoRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { videoBox, videoBrowseBtn },
        };

        // VSF binary picker row
        var vsfBox = UiUtil.MakeTextBox(300, vm, nameof(vm.VsfPath));
        var vsfBrowseBtn = UiUtil.MakeButtonBrowse(vm.BrowseVsfCommand);
        var vsfDownloadBtn = UiUtil.MakeButton("⬇️ Tải", vm.DownloadVideoSubFinderCommand);
        ToolTip.SetTip(vsfDownloadBtn, "Tự động tải VideoSubFinderWXW.exe từ GitHub Release Assets về .portable\\VideoSubFinder");
        vsfDownloadBtn.Padding = new Thickness(6, 2);
        var vsfRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { vsfBox, vsfBrowseBtn, vsfDownloadBtn },
        };

        // Time range row with quick 'Set from video position' buttons
        var beginBox = UiUtil.MakeTextBox(85, vm, nameof(vm.BeginTime));
        var setBeginBtn = UiUtil.MakeButton("⏱", vm.SetBeginFromVideoCommand);
        ToolTip.SetTip(setBeginBtn, "Lấy thời gian hiện tại từ Video");
        setBeginBtn.FontSize = 11;
        setBeginBtn.Padding = new Thickness(5, 2);

        var endBox = UiUtil.MakeTextBox(85, vm, nameof(vm.EndTime));
        var setEndBtn = UiUtil.MakeButton("⏱", vm.SetEndFromVideoCommand);
        ToolTip.SetTip(setEndBtn, "Lấy thời gian hiện tại từ Video");
        setEndBtn.FontSize = 11;
        setEndBtn.Padding = new Thickness(5, 2);

        var timeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                UiUtil.MakeLabel("Begin:"),
                beginBox,
                setBeginBtn,
                UiUtil.MakeLabel("End:"),
                endBox,
                setEndBtn,
            },
        };

        // Switches
        var checkCuda = UiUtil.MakeCheckBox("Enable NVIDIA CUDA GPU Acceleration (-uc)", vm, nameof(vm.UseCuda));
        var checkAutoOcr = UiUtil.MakeCheckBox("Automatically open OCR window after image extraction", vm, nameof(vm.AutoOpenOcr));

        // Text filtering & binarization controls
        var checkBinarize = UiUtil.MakeCheckBox("Lọc sạch nền chữ (Binarize Clean Background)", vm, nameof(vm.FilterBinarize));
        var thresholdLabel = UiUtil.MakeLabel("Ngưỡng:");
        var thresholdBox = UiUtil.MakeTextBox(45, vm, nameof(vm.FilterThreshold));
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
            RowSpacing = 4,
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
            Spacing = 3,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { UiUtil.MakeLabel("Video file:").WithWidth(95), videoRow } },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { UiUtil.MakeLabel("VideoSubFinder:").WithWidth(95), vsfRow } },
            },
        };

        var checkFilterBlank = UiUtil.MakeCheckBox("Tự động bỏ ảnh trống (< 0.15% chữ)", vm, nameof(vm.FilterBlankFrames));
        var checkDeduplicate = UiUtil.MakeCheckBox("Khử ảnh trùng (< 1.2s)", vm, nameof(vm.DeduplicateFrames));
        var checkColorFilter = UiUtil.MakeCheckBox("Lọc theo màu chữ", vm, nameof(vm.UseColorFilter));

        var smartFilterRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                checkFilterBlank,
                checkDeduplicate,
                checkColorFilter,
            },
        };

        var rightStack = new StackPanel
        {
            Spacing = 3,
            Children =
            {
                timeRow,
                filterRow,
                smartFilterRow,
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
            Margin = new Thickness(10, 2, 10, 4),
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
