using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Nikse.SubtitleEdit.Features.Video.BurnIn;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.ValueConverters;
using System;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public class SubtitleVideoCreatorWindow : Window
{
    public SubtitleVideoCreatorWindow(SubtitleVideoCreatorViewModel vm)
    {
        Title = "Tạo video từ phụ đề & ảnh/video (Subtitle to Video Creator Studio)";
        Width = 980;
        Height = 600;
        MinWidth = 800;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CanResize = true;
        DataContext = vm;
        vm.Window = this;
        EditorChrome.ApplyWindow(this, EditorWindowStyles.VideoTool);

        var tabControl = new TabControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Padding = new Thickness(0, 4, 0, 0),
        };

        var tabStoryboard = new TabItem
        {
            Header = "🎬 Phân cảnh & Biên tập (Storyboard)",
            Content = MakeStoryboardTab(vm, tabControl),
        };

        var tabOptions = new TabItem
        {
            Header = "⚙ Tùy chọn Xuất Video & Âm thanh (Video & Audio Options)",
            Content = MakeOptionsTab(vm),
        };

        tabControl.Items.Add(tabStoryboard);
        tabControl.Items.Add(tabOptions);

        var bottomBar = MakeBottomBar(vm);

        var mainLayout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Center TabControl
                new RowDefinition { Height = GridLength.Auto },                       // Bottom Bar
            },
            Margin = new Thickness(10, 8, 10, 8),
        };

        mainLayout.Add(tabControl, 0, 0);
        mainLayout.Add(bottomBar, 1, 0);

        Content = mainLayout;
    }

    private static Control MakeStoryboardTab(SubtitleVideoCreatorViewModel vm, TabControl tabControl)
    {
        var topBar = MakeTopBar(vm);
        var centerGrid = MakeCenterGrid(vm, tabControl);

        var layout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },                       // Top tools
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Center preview & storyboard
            },
            Margin = new Thickness(0, 4, 0, 0),
        };

        layout.Add(topBar, 0, 0);
        layout.Add(centerGrid, 1, 0);
        return layout;
    }

    private static Control MakeTopBar(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Audio selection row
        var audioLabel = UiUtil.MakeLabel("🎵 Âm thanh:");
        audioLabel.FontWeight = FontWeight.SemiBold;
        audioLabel.VerticalAlignment = VerticalAlignment.Center;

        var audioTextBox = UiUtil.MakeTextBox(double.NaN, vm, nameof(vm.AudioFileName));
        audioTextBox.IsReadOnly = true;
        audioTextBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        audioTextBox.PlaceholderText = "Chọn file nhạc .mp3, .wav, .m4a hoặc video để lấy tiếng...";

        var audioBrowseBtn = UiUtil.MakeButton("Chọn audio...", vm.BrowseAudioCommand);
        audioBrowseBtn.Padding = new Thickness(8, 3);
        audioBrowseBtn.FontSize = 11.5;

        var audioClearBtn = UiUtil.MakeButton("✕ Xóa", vm.ClearAudioCommand);
        audioClearBtn.Padding = new Thickness(6, 3);
        audioClearBtn.FontSize = 11.5;

        var audioStatusText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 11,
            Margin = new Thickness(6, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.AudioStatusText)),
        };

        var audioRow = new Grid
        {
            ColumnSpacing = 6,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto },
            },
        };
        audioRow.Add(audioLabel, 0, 0);
        audioRow.Add(audioTextBox, 0, 1);
        audioRow.Add(audioBrowseBtn, 0, 2);
        audioRow.Add(audioClearBtn, 0, 3);
        audioRow.Add(audioStatusText, 0, 4);

        // 2. Batch Media & Global Effect Tools
        var batchLabel = UiUtil.MakeLabel("⚡ Thao tác nhanh:");
        batchLabel.FontWeight = FontWeight.SemiBold;
        batchLabel.VerticalAlignment = VerticalAlignment.Center;

        var applySingleImageBtn = UiUtil.MakeButton("🖼 Gán 1 ảnh cho toàn bộ", vm.ApplySingleImageToAllCommand);
        applySingleImageBtn.Padding = new Thickness(8, 3);
        applySingleImageBtn.FontSize = 11.5;
        ToolTip.SetTip(applySingleImageBtn, "Chọn 1 ảnh nền duy nhất để làm nền video cho tất cả các câu phụ đề (dạng lyric / podcast)");

        var autoDistributeBtn = UiUtil.MakeButton("📁 Tự động chia đều thư mục ảnh", vm.AutoDistributeImagesFromFolderCommand);
        autoDistributeBtn.Padding = new Thickness(8, 3);
        autoDistributeBtn.FontSize = 11.5;
        ToolTip.SetTip(autoDistributeBtn, "Chọn 1 thư mục chứa nhiều ảnh, app sẽ tự động phân bổ đều các ảnh vào các phân cảnh phụ đề");

        var effectLabel = UiUtil.MakeLabel("Hiệu ứng chung:");
        effectLabel.VerticalAlignment = VerticalAlignment.Center;
        effectLabel.Margin = new Thickness(6, 0, 0, 0);

        var effectCombo = new ComboBox
        {
            Width = 190,
            FontSize = 11.5,
            ItemsSource = vm.AvailableEffects,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedGlobalEffect)) { Mode = BindingMode.TwoWay },
        };

        var applyEffectBtn = UiUtil.MakeButton("✨ Áp dụng", vm.ApplyGlobalEffectToAllCommand);
        applyEffectBtn.Padding = new Thickness(8, 3);
        applyEffectBtn.FontSize = 11.5;

        var batchRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { batchLabel, applySingleImageBtn, autoDistributeBtn, effectLabel, effectCombo, applyEffectBtn },
        };

        return new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Child = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Spacing = 4,
                Children = { audioRow, batchRow },
            },
        };
    }

    private static Control MakeCenterGrid(SubtitleVideoCreatorViewModel vm, TabControl tabControl)
    {
        var grid = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(340) },                 // Left: Preview & Quick Summary
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // Right: Storyboard segments list
            },
        };

        grid.Add(MakePreviewAndSummaryPanel(vm, tabControl), 0, 0);
        grid.Add(MakeStoryboardPanel(vm), 0, 1);

        return grid;
    }

    private static Control MakePreviewAndSummaryPanel(SubtitleVideoCreatorViewModel vm, TabControl tabControl)
    {
        // 1. Preview Container
        var previewImage = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            [!Image.SourceProperty] = new Binding(nameof(vm.PreviewBitmap)),
        };

        var placeholderText = new TextBlock
        {
            Text = "📷 Chưa gán ảnh nền",
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.IsVisibleProperty] = new Binding(nameof(vm.HasNoPreviewBitmap)),
        };

        var previewSubtitleText = new TextBlock
        {
            Foreground = Brushes.White,
            Padding = new Thickness(8, 4),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeight.SemiBold,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewSubtitleText)),
        };

        var subtitleBanner = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(190, 0, 0, 0)),
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(8),
            Child = previewSubtitleText,
        };

        var previewContainer = new Grid
        {
            Children = { previewImage, placeholderText, subtitleBanner },
        };

        var previewBorder = new Border
        {
            Height = 175,
            Background = new SolidColorBrush(Color.FromRgb(18, 18, 22)),
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = previewContainer,
        };

        var previewInfoText = new TextBlock
        {
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 10.5,
            Margin = new Thickness(0, 3, 0, 6),
            TextTrimming = TextTrimming.CharacterEllipsis,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.PreviewSegmentTime)),
        };

        // 2. Video Quick Summary & Jump to Tab 2
        var summaryHeader = UiUtil.MakeLabel("⚙ Cấu hình Video đang chọn:");
        summaryHeader.FontWeight = FontWeight.SemiBold;
        summaryHeader.FontSize = 11.5;

        var summaryText = new TextBlock
        {
            Foreground = EditorChrome.StrongTextBrush,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.VideoConfigSummaryText)),
        };

        var openSettingsBtn = UiUtil.MakeButton("⚙ Tùy chọn Xuất Video & Âm thanh chi tiết >>", null);
        openSettingsBtn.Padding = new Thickness(8, 4);
        openSettingsBtn.FontSize = 11;
        openSettingsBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
        openSettingsBtn.Click += (_, _) => tabControl.SelectedIndex = 1;

        var summaryBox = new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Child = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Spacing = 5,
                Children = { summaryHeader, summaryText, openSettingsBtn },
            },
        };

        return new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 4,
            Children = { previewBorder, previewInfoText, summaryBox },
        };
    }

    private static Control MakeStoryboardPanel(SubtitleVideoCreatorViewModel vm)
    {
        var headerText = UiUtil.MakeLabel("🎬 Danh sách phân cảnh (Storyboard Subtitle Segments):");
        headerText.FontWeight = FontWeight.SemiBold;
        headerText.FontSize = 11.5;
        headerText.Margin = new Thickness(0, 0, 0, 4);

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
                    Width = 74,
                    Height = 50,
                    Stretch = Stretch.UniformToFill,
                    [!Image.SourceProperty] = new Binding(nameof(seg.Thumbnail)),
                };

                var thumbBorder = new Border
                {
                    Width = 74,
                    Height = 50,
                    Background = new SolidColorBrush(Color.FromRgb(25, 25, 30)),
                    CornerRadius = new CornerRadius(4),
                    ClipToBounds = true,
                    Child = thumbImage,
                };

                // 2. Middle Text (Range, Subtitle text, Media name)
                var rangeBadge = new TextBlock
                {
                    Text = $"{seg.SubtitleRangeText} | {seg.TimeRangeText}",
                    FontWeight = FontWeight.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0, 122, 237)), // Đậm nét trên cả Light và Dark Theme
                    FontSize = 11.5,
                };

                var subText = new TextBlock
                {
                    Text = seg.SubtitleText,
                    Foreground = EditorChrome.StrongTextBrush, // FIX TRIỆT ĐỂ LỖI TRÙNG MÀU NỀN TRÊN LIGHT THEME!
                    FontWeight = FontWeight.Medium,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 2,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 12,
                    Margin = new Thickness(0, 2, 0, 2),
                };

                var mediaNameText = new TextBlock
                {
                    Text = $"Nền: {seg.MediaFileName}",
                    Foreground = EditorChrome.DimTextBrush,
                    FontSize = 10.5,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };

                var middlePanel = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0),
                    Children = { rangeBadge, subText, mediaNameText },
                };

                // 3. Right Action Buttons
                var chooseMediaBtn = UiUtil.MakeButton("📁 Chọn ảnh...", vm.ChooseMediaForSelectedSegmentCommand);
                chooseMediaBtn.Padding = new Thickness(6, 2);
                chooseMediaBtn.FontSize = 10.5;

                var effectCombo = new ComboBox
                {
                    Width = 150,
                    FontSize = 10.5,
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
                    ColumnSpacing = 6,
                    ColumnDefinitions =
                    {
                        new ColumnDefinition { Width = GridLength.Auto },
                        new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                        new ColumnDefinition { Width = GridLength.Auto },
                    },
                };

                cardGrid.Add(thumbBorder, 0, 0);
                cardGrid.Add(middlePanel, 0, 1);
                cardGrid.Add(rightPanel, 0, 2);

                return new Border
                {
                    Background = EditorChrome.PanelBrush,
                    BorderBrush = EditorChrome.LineBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6),
                    Margin = new Thickness(1, 2),
                    Child = cardGrid,
                };
            }),
        };

        var scrollBorder = new Border
        {
            Background = EditorChrome.PanelBrush,
            BorderBrush = EditorChrome.LineBrush,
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

    private static Control MakeOptionsTab(SubtitleVideoCreatorViewModel vm)
    {
        var columns = new Grid
        {
            ColumnSpacing = 12,
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(1.25, GridUnitType.Star)), // Video Output
                new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),  // Audio
                new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)),  // Target Size
            },
            Margin = new Thickness(10, 8),
        };

        columns.Add(MakeVideoSection(vm), 0, 0);
        columns.Add(new Border
        {
            Child = MakeAudioSection(vm),
            BorderBrush = EditorChrome.LineBrush,
            BorderThickness = new Thickness(1, 0),
        }, 0, 1);
        columns.Add(MakeTargetSizeSection(vm), 0, 2);

        return new ScrollViewer
        {
            Content = columns,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
    }

    private static Border MakeVideoSection(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Resolution
        var presetCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.Presets,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedPreset)) { Mode = BindingMode.TwoWay },
        };

        var customWBox = EditorChrome.MakeField(nameof(vm.CustomWidth), 320, 7680, 76, "W");
        var customHBox = EditorChrome.MakeField(nameof(vm.CustomHeight), 240, 4320, 76, "H");
        var customRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            [!Visual.IsVisibleProperty] = new Binding(nameof(vm.IsCustomResolution)),
            Children =
            {
                customWBox,
                new TextBlock { Text = "×", Foreground = EditorChrome.DimTextBrush, VerticalAlignment = VerticalAlignment.Center },
                customHBox
            },
        };

        var resolutionPanel = new StackPanel { Spacing = 4, Children = { presetCombo, customRow } };

        // 2. 3D Row (ảnh 2)
        var mode3D = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "None" },
            SelectedIndex = 0,
            IsEnabled = false,
        };

        // 3. Video Encoding
        var encoderCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.VideoEncodings,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedVideoEncoding)) { Mode = BindingMode.TwoWay },
        };

        // 4. Video Preset
        var presetSubCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.VideoPresets,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedVideoPreset)) { Mode = BindingMode.TwoWay },
        };

        // 5. CRF
        var crfCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.VideoCrfs,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedVideoCrf)) { Mode = BindingMode.TwoWay },
        };

        // 6. Pixel Format & Extension (ảnh 2)
        var pixelFormatCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.VideoPixelFormats,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedVideoPixelFormat)) { Mode = BindingMode.TwoWay },
        };

        var extensionCombo = new ComboBox
        {
            Width = 85,
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemsSource = vm.VideoExtensions,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedVideoExtension)) { Mode = BindingMode.TwoWay },
        };

        var formatRow = new Grid
        {
            ColumnSpacing = 4,
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
                new ColumnDefinition(GridLength.Auto)
            },
            Children = { pixelFormatCombo }
        };
        Grid.SetColumn(extensionCombo, 1);
        formatRow.Children.Add(extensionCombo);

        // 7. Frame rate (FPS)
        var fpsCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.AvailableFrameRates,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.FrameRate)) { Mode = BindingMode.TwoWay },
        };

        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(MakePropertyRow("Resolution", resolutionPanel));
        rows.Children.Add(MakePropertyRow("3D", mode3D));
        rows.Children.Add(MakePropertyRow("Encoding", encoderCombo));
        rows.Children.Add(MakePropertyRow("Preset", presetSubCombo));
        rows.Children.Add(MakePropertyRow("CRF", crfCombo));
        rows.Children.Add(MakePropertyRow("Pixel format", formatRow));
        rows.Children.Add(MakePropertyRow("FPS", fpsCombo));

        return EditorChrome.MakeEditorSection("VIDEO OUTPUT", rows, first: true);
    }

    private static Border MakeAudioSection(SubtitleVideoCreatorViewModel vm)
    {
        var encoderCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.AudioEncodings,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedAudioEncoding)) { Mode = BindingMode.TwoWay },
        };

        var sampleRateCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.AudioSampleRates,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedAudioSampleRate)) { Mode = BindingMode.TwoWay },
        };

        var bitRateCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = vm.AudioBitRates,
            [!SelectingItemsControl.SelectedItemProperty] = new Binding(nameof(vm.SelectedAudioBitRate)) { Mode = BindingMode.TwoWay },
        };

        var stereoRow = EditorChrome.MakeToggleRow(nameof(vm.AudioIsStereo), "Stereo");

        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(MakePropertyRow("Encoding", encoderCombo));
        rows.Children.Add(MakePropertyRow("Sample rate", sampleRateCombo));
        rows.Children.Add(MakePropertyRow("Bit rate", bitRateCombo));
        rows.Children.Add(stereoRow);

        return EditorChrome.MakeEditorSection("AUDIO", rows, first: true);
    }

    private static Border MakeTargetSizeSection(SubtitleVideoCreatorViewModel vm)
    {
        var useToggle = EditorChrome.MakeToggleRow(nameof(vm.UseTargetFileSize), "Target file size (requires 2 pass encoding)");
        var matchSourceToggle = EditorChrome.MakeToggleRow(nameof(vm.MatchSourceVideoSize), "Match source video size");

        var megabytes = EditorChrome.MakeField(nameof(vm.TargetFileSizeMb), 1, 100_000, 110, "MB");
        megabytes.HorizontalAlignment = HorizontalAlignment.Left;
        megabytes.Bind(Control.IsEnabledProperty, new Binding(nameof(vm.MatchSourceVideoSize)) { Converter = InverseBooleanConverter.Instance });

        var hintText = new TextBlock
        {
            Text = "Khi bật dung lượng mục tiêu, bitrate video sẽ tự động tính toán chính xác để vừa vặn dung lượng yêu cầu.",
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(useToggle);
        rows.Children.Add(matchSourceToggle);
        rows.Children.Add(megabytes);
        rows.Children.Add(hintText);

        return EditorChrome.MakeEditorSection("TARGET SIZE", rows, first: true);
    }

    private static Grid MakePropertyRow(string label, Control content)
    {
        var text = EditorChrome.MakeDimLabel(label, new Thickness(0));
        text.TextTrimming = TextTrimming.CharacterEllipsis;

        var grid = new Grid
        {
            ColumnSpacing = 6,
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(85)),
                new ColumnDefinition(new GridLength(1, GridUnitType.Star))
            },
        };
        grid.Add(text, 0, 0);
        grid.Add(content, 0, 1);
        return grid;
    }

    private static Control MakeBottomBar(SubtitleVideoCreatorViewModel vm)
    {
        // 1. Output file selection row
        var outLabel = UiUtil.MakeLabel("📁 File đầu ra:");
        outLabel.FontWeight = FontWeight.SemiBold;
        outLabel.VerticalAlignment = VerticalAlignment.Center;

        var outTextBox = UiUtil.MakeTextBox(double.NaN, vm, nameof(vm.OutputFileName));
        outTextBox.IsReadOnly = true;
        outTextBox.HorizontalAlignment = HorizontalAlignment.Stretch;

        var outBrowseBtn = UiUtil.MakeButton("Đổi đường dẫn...", vm.BrowseOutputCommand);
        outBrowseBtn.Padding = new Thickness(8, 4);
        outBrowseBtn.FontSize = 11.5;

        var outputRow = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
            },
            Margin = new Thickness(0, 6, 0, 4),
        };
        outputRow.Add(outLabel, 0, 0);
        outputRow.Add(outTextBox, 0, 1);
        outputRow.Add(outBrowseBtn, 0, 2);

        // 2. Progress row
        var progressBar = new ProgressBar
        {
            Height = 12,
            Minimum = 0,
            Maximum = 100,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            [!ProgressBar.ValueProperty] = new Binding(nameof(vm.ProgressPercent)),
        };

        var statusText = new TextBlock
        {
            FontWeight = FontWeight.SemiBold,
            Foreground = EditorChrome.AccentBrush,
            FontSize = 11.5,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.ProgressStatus)),
        };

        var timeText = new TextBlock
        {
            Foreground = EditorChrome.DimTextBrush,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TimeInfo)),
        };

        var statusRow = new Grid
        {
            Children = { statusText, timeText },
            Margin = new Thickness(0, 2, 0, 6),
        };

        // 3. Action Buttons
        var startRenderBtn = UiUtil.MakeButton("🚀 Bắt đầu tạo Video", vm.StartRenderCommand);
        startRenderBtn.FontWeight = FontWeight.Bold;
        startRenderBtn.Padding = new Thickness(14, 5);
        startRenderBtn.Background = new SolidColorBrush(Color.FromRgb(30, 140, 70));
        startRenderBtn.Foreground = Brushes.White;
        startRenderBtn.Bind(Control.IsEnabledProperty, new Binding(nameof(vm.IsRendering)) { Converter = InverseBooleanConverter.Instance });

        var cancelBtn = UiUtil.MakeButton("⏹ Hủy bỏ", vm.CancelRenderCommand);
        cancelBtn.Padding = new Thickness(12, 5);
        cancelBtn.Bind(Control.IsEnabledProperty, new Binding(nameof(vm.IsRendering)));

        var openFolderBtn = UiUtil.MakeButton("📂 Mở thư mục", vm.OpenOutputFolderCommand);
        openFolderBtn.Padding = new Thickness(10, 5);
        openFolderBtn.Bind(Visual.IsVisibleProperty, new Binding(nameof(vm.RenderFinished)));

        var playVideoBtn = UiUtil.MakeButton("▶ Phát video", vm.PlayOutputVideoCommand);
        playVideoBtn.Padding = new Thickness(10, 5);
        playVideoBtn.Bind(Visual.IsVisibleProperty, new Binding(nameof(vm.RenderFinished)));

        var closeBtn = UiUtil.MakeButtonDone(null);
        closeBtn.Click += (s, e) => (TopLevel.GetTopLevel(s as Control) as Window)?.Close();
        closeBtn.Padding = new Thickness(12, 5);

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
}
