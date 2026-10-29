using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Nikse.SubtitleEdit.Logic;
using System;
using System.IO;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public class SubtitleVideoCreatorWindow : Window
{
    public SubtitleVideoCreatorWindow(SubtitleVideoCreatorViewModel vm)
    {
        Title = "Subtitle to Video Creator (Tạo video từ phụ đề, ảnh/video & hiệu ứng)";
        Width = 1260;
        Height = 880;
        MinWidth = 1050;
        MinHeight = 700;
        CanResize = true;
        DataContext = vm;
        vm.Window = this;
        EditorChrome.ApplyWindow(this, EditorWindowStyles.VideoTool);

        var topBar = MakeTopBar(vm);
        var centerGrid = MakeCenterGrid(vm);
        var bottomBar = MakeBottomBar(vm);

        var mainLayout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },           // Top settings & media tools
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Center (Preview + Storyboard)
                new RowDefinition { Height = GridLength.Auto },           // Bottom progress & render actions
            },
            Margin = new Thickness(12, 10, 12, 10),
        };

        mainLayout.Add(topBar, 0, 0);
        mainLayout.Add(centerGrid, 1, 0);
        mainLayout.Add(bottomBar, 2, 0);

        Content = mainLayout;
    }

    private static Control MakeTopBar(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Audio selection row
        var audioLabel = UiUtil.MakeLabel("🎵 Âm thanh nền (Audio source):");
        audioLabel.FontWeight = FontWeight.SemiBold;
        audioLabel.VerticalAlignment = VerticalAlignment.Center;

        var audioTextBox = UiUtil.MakeTextBox(420, vm, nameof(vm.AudioFileName));
        audioTextBox.IsReadOnly = true;
        audioTextBox.PlaceholderText = "Chọn file nhạc .mp3, .wav, .m4a hoặc video để lấy tiếng...";

        var audioBrowseBtn = UiUtil.MakeButton("Chọn audio...", vm.BrowseAudioCommand);
        audioBrowseBtn.Padding = new Thickness(8, 4);

        var audioClearBtn = UiUtil.MakeButton("✕ Xóa", vm.ClearAudioCommand);
        audioClearBtn.Padding = new Thickness(6, 4);

        var audioStatusText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.Gray,
            FontSize = 11,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.AudioStatusText)),
        };

        var audioRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { audioLabel, audioTextBox, audioBrowseBtn, audioClearBtn, audioStatusText },
        };

        // 2. Batch Media & Global Effect Tools
        var batchLabel = UiUtil.MakeLabel("⚡ Thao tác nhanh cho tất cả cảnh:");
        batchLabel.FontWeight = FontWeight.SemiBold;
        batchLabel.VerticalAlignment = VerticalAlignment.Center;

        var applySingleImageBtn = UiUtil.MakeButton("🖼 Gán 1 ảnh cho toàn bộ phụ đề", vm.ApplySingleImageToAllCommand);
        applySingleImageBtn.Padding = new Thickness(10, 4);
        ToolTip.SetTip(applySingleImageBtn, "Chọn 1 ảnh nền duy nhất để làm nền video cho tất cả các câu phụ đề (dạng lyric / podcast)");

        var autoDistributeBtn = UiUtil.MakeButton("📁 Tự động chia đều thư mục ảnh", vm.AutoDistributeImagesFromFolderCommand);
        autoDistributeBtn.Padding = new Thickness(10, 4);
        ToolTip.SetTip(autoDistributeBtn, "Chọn 1 thư mục chứa nhiều ảnh, app sẽ tự động phân bổ đều các ảnh vào các phân cảnh phụ đề");

        var effectLabel = UiUtil.MakeLabel("Hiệu ứng chung:");
        effectLabel.VerticalAlignment = VerticalAlignment.Center;
        effectLabel.Margin = new Thickness(10, 0, 0, 0);

        var effectCombo = new ComboBox
        {
            Width = 240,
            ItemsSource = vm.AvailableEffects,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedGlobalEffect)) { Mode = BindingMode.TwoWay },
        };

        var applyEffectBtn = UiUtil.MakeButton("✨ Áp dụng hiệu ứng này", vm.ApplyGlobalEffectToAllCommand);
        applyEffectBtn.Padding = new Thickness(8, 4);

        var batchRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
            Children = { batchLabel, applySingleImageBtn, autoDistributeBtn, effectLabel, effectCombo, applyEffectBtn },
        };

        return new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = Brushes.DimGray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(0, 0, 0, 8),
            Child = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Children = { audioRow, batchRow },
            },
        };
    }

    private static Control MakeCenterGrid(SubtitleVideoCreatorViewModel vm)
    {
        var grid = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(480) },                 // Left: Preview & Resolution settings
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Right: Storyboard segments list
            },
        };

        grid.Add(MakePreviewAndSettingsPanel(vm), 0, 0);
        grid.Add(MakeStoryboardPanel(vm), 0, 1);

        return grid;
    }

    private static Control MakePreviewAndSettingsPanel(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Preview Container
        var previewImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            [!Image.SourceProperty] = new Binding(nameof(vm.PreviewBitmap)),
        };

        var previewSubtitleText = new TextBlock
        {
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
            Padding = new Thickness(8, 4),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeight.SemiBold,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewSubtitleText)),
        };

        var previewContainer = new Grid
        {
            Children = { previewImage, previewSubtitleText },
        };

        var previewBorder = new Border
        {
            Height = 290,
            Background = new SolidColorBrush(Color.FromRgb(18, 18, 22)),
            BorderBrush = Brushes.DarkGray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = previewContainer,
        };

        var previewInfoText = new TextBlock
        {
            Foreground = Brushes.Gray,
            FontSize = 11,
            Margin = new Thickness(0, 4, 0, 8),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewSegmentTime)),
        };

        // 2. Video Settings
        var settingsHeader = UiUtil.MakeLabel("⚙ Cấu hình Video & Độ phân giải:");
        settingsHeader.FontWeight = FontWeight.SemiBold;
        settingsHeader.Margin = new Thickness(0, 4, 0, 4);

        var presetLabel = UiUtil.MakeLabel("Tỷ lệ khung hình / Resolution:");
        var presetCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.Presets,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedPreset)) { Mode = BindingMode.TwoWay },
        };

        // Custom Width & Height Row
        var customWLabel = UiUtil.MakeLabel("Width:");
        var customWBox = new NumericUpDown
        {
            Width = 90,
            Minimum = 320,
            Maximum = 7680,
            Increment = 2,
            [!NumericUpDown.ValueProperty] = new Binding(nameof(vm.CustomWidth)) { Mode = BindingMode.TwoWay },
        };

        var customHLabel = UiUtil.MakeLabel("Height:");
        var customHBox = new NumericUpDown
        {
            Width = 90,
            Minimum = 240,
            Maximum = 4320,
            Increment = 2,
            [!NumericUpDown.ValueProperty] = new Binding(nameof(vm.CustomHeight)) { Mode = BindingMode.TwoWay },
        };

        var customRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 4, 0, 4),
            [!Visual.IsVisibleProperty] = new Binding(nameof(vm.IsCustomResolution)),
            Children = { customWLabel, customWBox, customHLabel, customHBox },
        };

        // FPS & GPU NVENC row
        var fpsLabel = UiUtil.MakeLabel("FPS:");
        fpsLabel.VerticalAlignment = VerticalAlignment.Center;

        var fpsCombo = new ComboBox
        {
            Width = 70,
            ItemsSource = vm.AvailableFrameRates,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.FrameRate)) { Mode = BindingMode.TwoWay },
        };

        var gpuCheck = UiUtil.MakeCheckBox("Bật GPU NVIDIA NVENC", vm, nameof(vm.UseGpuAcceleration));
        gpuCheck.VerticalAlignment = VerticalAlignment.Center;
        ToolTip.SetTip(gpuCheck, "Sử dụng card màn hình NVIDIA (h264_nvenc) để tăng tốc độ render video lên gấp nhiều lần");

        var encodingRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 6, 0, 0),
            Children = { fpsLabel, fpsCombo, gpuCheck },
        };

        var settingsBox = new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = Brushes.DimGray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10),
            Child = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Children = { settingsHeader, presetLabel, presetCombo, customRow, encodingRow },
            },
        };

        return new StackPanel
        {
            Orientation = Orientation.Vertical,
            Children = { previewBorder, previewInfoText, settingsBox },
        };
    }

    private static Control MakeStoryboardPanel(SubtitleVideoCreatorViewModel vm)
    {
        var headerText = UiUtil.MakeLabel("🎬 Danh sách phân cảnh (Storyboard Subtitle Segments):");
        headerText.FontWeight = FontWeight.SemiBold;
        headerText.Margin = new Thickness(0, 0, 0, 6);

        var listBox = new ListBox
        {
            Background = Brushes.Transparent,
            [!ItemsControl.ItemsSourceProperty] = new Binding(nameof(vm.Segments)),
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedSegment)) { Mode = BindingMode.TwoWay },
            ItemTemplate = new FuncDataTemplate<SubtitleVideoCreatorSegment>((seg, _) =>
            {
                if (seg == null) return new Panel();

                // 1. Thumbnail Image or Placeholder
                var thumbImage = new Image
                {
                    Width = 84,
                    Height = 60,
                    Stretch = Stretch.UniformToFill,
                    [!Image.SourceProperty] = new Binding(nameof(seg.Thumbnail)),
                };

                var thumbBorder = new Border
                {
                    Width = 84,
                    Height = 60,
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 35)),
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    Child = thumbImage,
                };

                // 2. Middle Text (Range, Subtitle text, Media name)
                var rangeBadge = new TextBlock
                {
                    Text = $"{seg.SubtitleRangeText} | {seg.TimeRangeText}",
                    FontWeight = FontWeight.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(70, 180, 255)),
                    FontSize = 12,
                };

                var subText = new TextBlock
                {
                    Text = seg.SubtitleText,
                    Foreground = Brushes.WhiteSmoke,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 2,
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 2),
                };

                var mediaNameText = new TextBlock
                {
                    Text = $"Nền: {seg.MediaFileName}",
                    Foreground = Brushes.LightGray,
                    FontSize = 10,
                };

                var middlePanel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { rangeBadge, subText, mediaNameText },
                };

                // 3. Right Action Buttons
                var chooseMediaBtn = UiUtil.MakeButton("📁 Chọn ảnh...", vm.ChooseMediaForSelectedSegmentCommand);
                chooseMediaBtn.Padding = new Thickness(6, 2);
                chooseMediaBtn.FontSize = 10;

                var effectCombo = new ComboBox
                {
                    Width = 170,
                    FontSize = 10,
                    ItemsSource = SubtitleVideoEffectItem.List(),
                    SelectedValueBinding = new Binding(nameof(SubtitleVideoEffectItem.Type)),
                    [!SelectingItemsControl.SelectedValueProperty] = new Binding(nameof(seg.Effect)) { Mode = BindingMode.TwoWay },
                };

                var rightPanel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    Spacing = 4,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { chooseMediaBtn, effectCombo },
                };

                var cardGrid = new Grid
                {
                    ColumnSpacing = 10,
                    ColumnDefinitions =
                    {
                        new ColumnDefinition { Width = GridLength.Auto },
                        new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                        new ColumnDefinition { Width = GridLength.Auto },
                    },
                    Margin = new Thickness(4, 3, 4, 3),
                };

                cardGrid.Add(thumbBorder, 0, 0);
                cardGrid.Add(middlePanel, 0, 1);
                cardGrid.Add(rightPanel, 0, 2);

                return new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                    BorderBrush = Brushes.DimGray,
                    BorderThickness = new Thickness(0.5),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6),
                    Child = cardGrid,
                };
            }),
        };

        var scrollBorder = new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = Brushes.DimGray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4),
            Child = listBox,
        };

        return new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
            },
            Children =
            {
                headerText,
                scrollBorder,
            },
        };
    }

    private static Control MakeBottomBar(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Output file selection row
        var outLabel = UiUtil.MakeLabel("📁 File Video đầu ra (.mp4):");
        outLabel.FontWeight = FontWeight.SemiBold;
        outLabel.VerticalAlignment = VerticalAlignment.Center;

        var outTextBox = UiUtil.MakeTextBox(560, vm, nameof(vm.OutputFileName));
        outTextBox.IsReadOnly = true;

        var outBrowseBtn = UiUtil.MakeButton("Đổi đường dẫn...", vm.BrowseOutputCommand);
        outBrowseBtn.Padding = new Thickness(8, 4);

        var outputRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 6),
            Children = { outLabel, outTextBox, outBrowseBtn },
        };

        // 2. Progress row
        var progressBar = new ProgressBar
        {
            Height = 14,
            Minimum = 0,
            Maximum = 100,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            [!ProgressBar.ValueProperty] = new Binding(nameof(vm.ProgressPercent)),
        };

        var statusText = new TextBlock
        {
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(80, 210, 255)),
            FontSize = 12,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressStatus)),
        };

        var timeText = new TextBlock
        {
            Foreground = Brushes.Gray,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TimeInfo)),
        };

        var statusRow = new Grid
        {
            Children = { statusText, timeText },
            Margin = new Thickness(0, 3, 0, 6),
        };

        // 3. Action Buttons
        var startRenderBtn = UiUtil.MakeButton("🚀 Bắt đầu tạo Video", vm.StartRenderCommand);
        startRenderBtn.FontWeight = FontWeight.Bold;
        startRenderBtn.Padding = new Thickness(16, 6);
        startRenderBtn.Background = new SolidColorBrush(Color.FromRgb(30, 140, 70));
        startRenderBtn.Foreground = Brushes.White;
        startRenderBtn.Bind(Control.IsEnabledProperty, new Binding(nameof(vm.IsRendering)) { Converter = new InvertBoolConverter() });

        var cancelBtn = UiUtil.MakeButton("⏹ Hủy bỏ", vm.CancelRenderCommand);
        cancelBtn.Padding = new Thickness(12, 6);
        cancelBtn.Bind(Control.IsEnabledProperty, new Binding(nameof(vm.IsRendering)));

        var openFolderBtn = UiUtil.MakeButton("📂 Mở thư mục chứa file", vm.OpenOutputFolderCommand);
        openFolderBtn.Padding = new Thickness(10, 6);
        openFolderBtn.Bind(Visual.IsVisibleProperty, new Binding(nameof(vm.RenderFinished)));

        var playVideoBtn = UiUtil.MakeButton("▶ Phát video ngay", vm.PlayOutputVideoCommand);
        playVideoBtn.Padding = new Thickness(10, 6);
        playVideoBtn.Bind(Visual.IsVisibleProperty, new Binding(nameof(vm.RenderFinished)));

        var closeBtn = UiUtil.MakeButtonDone(null);
        closeBtn.Click += (s, e) => (TopLevel.GetTopLevel(s as Control) as Window)?.Close();
        closeBtn.Padding = new Thickness(14, 6);

        var actionsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { openFolderBtn, playVideoBtn, startRenderBtn, cancelBtn, closeBtn },
        };

        return new StackPanel
        {
            Orientation = Orientation.Vertical,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { outputRow, progressBar, statusRow, actionsRow },
        };
    }

    private class InvertBoolConverter : Avalonia.Data.Converters.IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            if (value is bool b) return !b;
            return true;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        {
            if (value is bool b) return !b;
            return false;
        }
    }
}

