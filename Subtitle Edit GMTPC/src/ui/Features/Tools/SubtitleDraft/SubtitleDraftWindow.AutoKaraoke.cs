using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftWindow
{
    private Control MakeSubTabAutoKaraoke(SubtitleDraftViewModel vm)
    {
        var mainGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Header Configuration Toolbar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } // Body (Input & Output)
            },
            Margin = new Thickness(4)
        };

        // =========================================================
        // 1. HEADER TOOLBAR: Media File, Language, Progress & Actions
        // =========================================================
        var headerBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 6),
            Margin = new Thickness(0, 0, 0, 6)
        };

        var headerGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        // Row 0: Select Media File (Grid column: 0=Label, 1=TextBox, 2=Current Video, 3=Other Video)
        var fileRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            Margin = new Thickness(0, 0, 0, 6)
        };

        var lblMedia = new TextBlock
        {
            Text = "🎵 Media File (Video / Audio):",
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E0E0E0")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };

        var txtMedia = new TextBox
        {
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            CaretBrush = Brushes.White,
            PlaceholderText = "Select song video or audio file (MP4, MKV, MP3, WAV, FLAC...)...",
            VerticalContentAlignment = VerticalAlignment.Center,
            [!TextBox.TextProperty] = new Binding(nameof(vm.TxtAutoKaraokeMediaFile)) { Mode = BindingMode.TwoWay }
        };

        var btnCurrent = UiUtil.MakeButton("🎬 Current Video", vm.UseCurrentVideoCommand);
        btnCurrent.FontSize = 11;
        btnCurrent.Padding = new Thickness(10, 3);
        btnCurrent.Height = 28;
        btnCurrent.Margin = new Thickness(6, 0, 0, 0);
        btnCurrent.Background = new SolidColorBrush(Color.Parse("#252526"));
        btnCurrent.Foreground = Brushes.White;
        btnCurrent.BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42"));
        btnCurrent.BorderThickness = new Thickness(1);

        var btnOther = UiUtil.MakeButton("📁 Other Video...", vm.BrowseAutoKaraokeMediaCommand);
        btnOther.FontSize = 11;
        btnOther.Padding = new Thickness(10, 3);
        btnOther.Height = 28;
        btnOther.Margin = new Thickness(6, 0, 0, 0);
        btnOther.Background = new SolidColorBrush(Color.Parse("#252526"));
        btnOther.Foreground = Brushes.White;
        btnOther.BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42"));
        btnOther.BorderThickness = new Thickness(1);

        // Grid.Add signature: Add(control, row, column)
        fileRow.Add(lblMedia, 0, 0);
        fileRow.Add(txtMedia, 0, 1);
        fileRow.Add(btnCurrent, 0, 2);
        fileRow.Add(btnOther, 0, 3);
        headerGrid.Add(fileRow, 0, 0);

        // Row 1: Language ComboBox, Start Button, Stop Button, ProgressBar, Status Text
        var actionPanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        var lblLang = new TextBlock
        {
            Text = "🌐 Song Language:",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };

        var cboLang = new ComboBox
        {
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            ItemsSource = new[]
            {
                "🤖 Auto Detect (Recommended)",
                "🇨🇳 Chinese Pinyin",
                "🇨🇳 Chinese Simplified (Giản thể - Trung Quốc)",
                "🇹🇼 Chinese Traditional (Phồn thể - Đài Loan)",
                "🇻🇳 Vietnamese",
                "🇯🇵 Japanese Romaji",
                "🇬🇧 English"
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ComboBox.SelectedIndexProperty] = new Binding(nameof(vm.SelectedAutoKaraokeLangIndex)) { Mode = BindingMode.TwoWay }
        };

        var lblModel = new TextBlock
        {
            Text = "🧠 AI Engine:",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };

        var cboModel = new ComboBox
        {
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            ItemsSource = new[]
            {
                "🤖 Auto (Wav2Vec2 + Pitch Onset)",
                "⚡ Wav2Vec2 (Lightweight)",
                "🧠 Meta MMS 1B (SOTA Multilingual)"
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ComboBox.SelectedIndexProperty] = new Binding(nameof(vm.SelectedAutoKaraokeModelIndex)) { Mode = BindingMode.TwoWay }
        };

        var lblSeparator = new TextBlock
        {
            Text = "🎛️ Separator:",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };

        var cboSeparator = new ComboBox
        {
            Height = 28,
            FontSize = 11,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            ItemsSource = new[]
            {
                "✨ Mel-Band RoFormer (Kim Vocals SOTA)",
                "⚡ Demucs AI (HTDemucs)"
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ComboBox.SelectedIndexProperty] = new Binding(nameof(vm.SelectedAutoKaraokeSeparatorIndex)) { Mode = BindingMode.TwoWay }
        };

        void StyleDarkComboBox(ComboBox cb)
        {
            cb.Styles.Add(new Style(x => x.OfType<ComboBox>())
            {
                Setters =
                {
                    new Setter(ComboBox.BackgroundProperty, new SolidColorBrush(Color.Parse("#1E1E1E"))),
                    new Setter(ComboBox.ForegroundProperty, Brushes.White),
                    new Setter(ComboBox.BorderBrushProperty, new SolidColorBrush(Color.Parse("#3E3E42"))),
                }
            });
            cb.Styles.Add(new Style(x => x.OfType<ComboBox>().Class(":pointerover"))
            {
                Setters =
                {
                    new Setter(ComboBox.BackgroundProperty, new SolidColorBrush(Color.Parse("#2D2D30"))),
                    new Setter(ComboBox.ForegroundProperty, Brushes.White),
                    new Setter(ComboBox.BorderBrushProperty, new SolidColorBrush(Color.Parse("#0078D4"))),
                }
            });
            cb.Styles.Add(new Style(x => x.OfType<ComboBoxItem>())
            {
                Setters =
                {
                    new Setter(ComboBoxItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#1E1E1E"))),
                    new Setter(ComboBoxItem.ForegroundProperty, Brushes.White),
                }
            });
            cb.Styles.Add(new Style(x => x.OfType<ComboBoxItem>().Class(":pointerover"))
            {
                Setters =
                {
                    new Setter(ComboBoxItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#0078D4"))),
                    new Setter(ComboBoxItem.ForegroundProperty, Brushes.White),
                }
            });
            cb.Styles.Add(new Style(x => x.OfType<ComboBoxItem>().Class(":selected"))
            {
                Setters =
                {
                    new Setter(ComboBoxItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#005A9E"))),
                    new Setter(ComboBoxItem.ForegroundProperty, Brushes.White),
                }
            });
        }

        StyleDarkComboBox(cboLang);
        StyleDarkComboBox(cboModel);
        StyleDarkComboBox(cboSeparator);

        var btnStart = UiUtil.MakeButton("⚡ Start Auto Karaoke (Youka)", vm.StartAutoKaraokeCommand);
        btnStart.FontSize = 11.5;
        btnStart.FontWeight = FontWeight.Bold;
        btnStart.Padding = new Thickness(14, 4);
        btnStart.Height = 28;
        btnStart.Background = new SolidColorBrush(Color.Parse("#107C41"));
        btnStart.Foreground = Brushes.White;
        btnStart.Margin = new Thickness(0, 0, 6, 0);

        var btnCancel = UiUtil.MakeButton("🛑 Stop", vm.CancelAutoKaraokeCommand);
        btnCancel.FontSize = 11;
        btnCancel.Padding = new Thickness(10, 4);
        btnCancel.Height = 28;
        btnCancel.Background = new SolidColorBrush(Color.Parse("#8B0000"));
        btnCancel.Foreground = Brushes.White;
        btnCancel.Margin = new Thickness(0, 0, 6, 0);

        var btnDownload = UiUtil.MakeButton("⬇️ Tải AI", vm.DownloadAutoKaraokeCommand);
        btnDownload.FontSize = 11;
        btnDownload.Padding = new Thickness(8, 4);
        btnDownload.Height = 28;
        btnDownload.Background = new SolidColorBrush(Color.Parse("#005A9E"));
        btnDownload.Foreground = Brushes.White;
        btnDownload.Margin = new Thickness(0, 0, 12, 0);
        ToolTip.SetTip(btnDownload, "Tự động tải gói AutoKaraoke AI & Mel-Band RoFormer từ GitHub Release Assets với 16 kết nối siêu tốc IDM");

        var progressBar = new ProgressBar
        {
            Height = 16,
            Minimum = 0,
            Maximum = 100,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ProgressBar.ValueProperty] = new Binding(nameof(vm.AutoKaraokeProgress))
        };

        var txtStatus = new TextBlock
        {
            FontSize = 11,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.AutoKaraokeStatus))
        };

        actionPanel.Children.Add(lblLang);
        actionPanel.Children.Add(cboLang);
        actionPanel.Children.Add(lblModel);
        actionPanel.Children.Add(cboModel);
        actionPanel.Children.Add(lblSeparator);
        actionPanel.Children.Add(cboSeparator);
        actionPanel.Children.Add(btnStart);
        actionPanel.Children.Add(btnCancel);
        actionPanel.Children.Add(btnDownload);
        actionPanel.Children.Add(progressBar);
        actionPanel.Children.Add(txtStatus);

        headerGrid.Add(actionPanel, 1, 0);

        // Row 2: Stems Export Toolbar & Multi-Track Remux
        var exportPanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var lblStems = new TextBlock
        {
            Text = "🎧 Stems:",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E0E0E0")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };

        var chkVocal = new CheckBox
        {
            Content = "🎙️ Vocal",
            FontSize = 11,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkExportVocal)) { Mode = BindingMode.TwoWay }
        };

        var chkBackground = new CheckBox
        {
            Content = "🎹 Beat",
            FontSize = 11,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkExportBackground)) { Mode = BindingMode.TwoWay }
        };

        var btnStemsOnly = UiUtil.MakeButton("⚡ Separate Stems", vm.ExportStemsOnlyCommand);
        btnStemsOnly.FontSize = 10.5;
        btnStemsOnly.FontWeight = FontWeight.SemiBold;
        btnStemsOnly.Padding = new Thickness(8, 2);
        btnStemsOnly.Height = 26;
        btnStemsOnly.Background = new SolidColorBrush(Color.Parse("#005A9E"));
        btnStemsOnly.Foreground = Brushes.White;
        btnStemsOnly.Margin = new Thickness(0, 0, 8, 0);

        // --- CỤM MULTI-TRACK REMUX (BỐ CỤC CHUẨN THEO THIẾT KẾ ẢNH MẪU) ---
        var sepTracks = new Border
        {
            Width = 1,
            Height = 22,
            Background = new SolidColorBrush(Color.Parse("#3A3F4B")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 8, 0)
        };

        var tracksBox = new StackPanel
        {
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };

        var lblTracksHeader = new TextBlock
        {
            Text = "Tracks",
            FontSize = 11.5,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.Parse("#00D2FF")),
            Margin = new Thickness(2, 0, 0, 2)
        };

        var tracksPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 4
        };

        // Checkbox 1: Background + Vocal (Màu cam vàng #FF9E3B)
        var chkTrack1 = new CheckBox
        {
            Content = new TextBlock
            {
                Text = "1",
                FontWeight = FontWeight.Bold,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#FF9E3B"))
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkRemuxTrack1)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkTrack1, "Track 1: Full (Background + Vocal)");

        // Checkbox 2: Vocal Only (Màu xanh cyan/sky #00BFFF)
        var chkTrack2 = new CheckBox
        {
            Content = new TextBlock
            {
                Text = "2",
                FontWeight = FontWeight.Bold,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#00BFFF"))
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 2, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkRemuxTrack2)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkTrack2, "Track 2: Vocal Only");

        // Checkbox 3: Background Only (Màu xám sáng #E0E0E0)
        var chkTrack3 = new CheckBox
        {
            Content = new TextBlock
            {
                Text = "3",
                FontWeight = FontWeight.Bold,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#E0E0E0"))
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkRemuxTrack3)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkTrack3, "Track 3: Background (Instrumental / Beat)");

        tracksPanel.Children.Add(chkTrack1);
        tracksPanel.Children.Add(chkTrack2);
        tracksPanel.Children.Add(chkTrack3);

        tracksBox.Children.Add(lblTracksHeader);
        tracksBox.Children.Add(tracksPanel);

        var btnRemuxVideo = UiUtil.MakeButton("🎬 Remux Video", vm.RemuxVideoOnlyCommand);
        btnRemuxVideo.FontSize = 10.5;
        btnRemuxVideo.FontWeight = FontWeight.SemiBold;
        btnRemuxVideo.Padding = new Thickness(10, 2);
        btnRemuxVideo.Height = 26;
        btnRemuxVideo.Background = new SolidColorBrush(Color.Parse("#6E40C9"));
        btnRemuxVideo.Foreground = Brushes.White;
        btnRemuxVideo.Margin = new Thickness(0, 0, 8, 0);
        ToolTip.SetTip(btnRemuxVideo, "Remux video with selected audio tracks (Track 1: Full, Track 2: Vocal, Track 3: Background)");

        var chkAutoRemuxSync = new CheckBox
        {
            Content = "Remux on Sync",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkEnableRemux)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkAutoRemuxSync, "Automatically remux video with selected audio tracks when running Auto Karaoke Sync");

        var sepFolder = new Border
        {
            Width = 1,
            Height = 22,
            Background = new SolidColorBrush(Color.Parse("#3A3F4B")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 8, 0)
        };

        var btnExportFolder = UiUtil.MakeButton("📁 Folder...", vm.BrowseExportFolderCommand);
        btnExportFolder.FontSize = 10.5;
        btnExportFolder.Padding = new Thickness(8, 2);
        btnExportFolder.Height = 26;
        btnExportFolder.Margin = new Thickness(0, 0, 4, 0);

        var btnOpenFolder = UiUtil.MakeButton("📂 Open", vm.OpenExportFolderCommand);
        btnOpenFolder.FontSize = 10.5;
        btnOpenFolder.Padding = new Thickness(8, 2);
        btnOpenFolder.Height = 26;
        btnOpenFolder.Margin = new Thickness(0, 0, 8, 0);

        var txtFolderHint = new TextBlock
        {
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 260,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.DisplayExportFolder))
        };

        exportPanel.Children.Add(lblStems);
        exportPanel.Children.Add(chkVocal);
        exportPanel.Children.Add(chkBackground);
        exportPanel.Children.Add(btnStemsOnly);

        exportPanel.Children.Add(sepTracks);
        exportPanel.Children.Add(tracksBox);
        exportPanel.Children.Add(btnRemuxVideo);
        exportPanel.Children.Add(chkAutoRemuxSync);

        exportPanel.Children.Add(sepFolder);
        exportPanel.Children.Add(btnExportFolder);
        exportPanel.Children.Add(btnOpenFolder);
        exportPanel.Children.Add(txtFolderHint);

        headerGrid.Add(exportPanel, 2, 0);
        headerBorder.Child = headerGrid;
        mainGrid.Add(headerBorder, 0, 0);

        // =========================================================
        // 2. BODY: 3 PANELS SONG SONG (INPUT LYRICS, KARAOKE ASS & AI CONSOLE LOG)
        // =========================================================
        var bodyGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 220 },     // 0: Accurate Lyrics
                new ColumnDefinition { Width = GridLength.Auto },                                           // 1: Splitter 1
                new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star), MinWidth = 260 },  // 2: Karaoke ASS Subtitle
                new ColumnDefinition { Width = GridLength.Auto },                                           // 3: Splitter 2
                new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star), MinWidth = 260 }   // 4: AI Console Log
            }
        };

        var splitter1 = new GridSplitter
        {
            Width = 4,
            Background = new SolidColorBrush(Color.Parse("#2D2D30")),
            ResizeDirection = GridResizeDirection.Columns
        };

        var splitter2 = new GridSplitter
        {
            Width = 4,
            Background = new SolidColorBrush(Color.Parse("#2D2D30")),
            ResizeDirection = GridResizeDirection.Columns
        };

        // --- LEFT COLUMN: ACCURATE SONG LYRICS INPUT ---
        var lyricsHeaderPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        var lyricsCountText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtAutoKaraokeLyricsCount))
        };

        var btnPasteLyrics = UiUtil.MakeButton("📋 Paste", vm.PasteAutoKaraokeLyricsCommand);
        btnPasteLyrics.FontSize = 10.5;
        btnPasteLyrics.Padding = new Thickness(6, 2);
        btnPasteLyrics.Margin = new Thickness(0, 0, 4, 0);

        var btnClearLyrics = UiUtil.MakeButton("🗑️ Clear", vm.ClearAutoKaraokeLyricsCommand);
        btnClearLyrics.FontSize = 10.5;
        btnClearLyrics.Padding = new Thickness(6, 2);

        lyricsHeaderPanel.Children.Add(lyricsCountText);
        lyricsHeaderPanel.Children.Add(btnPasteLyrics);
        lyricsHeaderPanel.Children.Add(btnClearLyrics);

        var tbLyrics = CreateEditorTextBox(nameof(vm.TxtAutoKaraokeLyricsInput), isReadOnly: false, isConsolas: true);
        tbLyrics.PlaceholderText = "Paste accurate song lyrics here (one sentence per line)...\n\nSupported Languages & Examples:\n- Chinese (Giản thể): 我们都一样, 有一双翅膀\n- Chinese (Phồn thể): 我們都一樣, 有一雙翅膀\n- Chinese (Pinyin): wo men dou yi yang, you yi shuang chi bang\n- Vietnamese: Em oi dung khoc bong toi se qua di\n- Japanese Romaji: Machigaeta, yume wo miteta dake\n  (Support custom mora split: sai/gou or sa/i/go/u)\n- English: Fireflies, a million little pieces\n\n(Backing vocals / harmonies in parentheses are supported: (Oh, yeah))";

        var lyricsHint = new TextBlock
        {
            Text = "💡 Each line is one sung line. Harmonies in parentheses like (Oh, yeah) are supported. For Chinese (Simplified/Traditional/Pinyin) & Japanese/Vietnamese/English, syllables are aligned automatically, or customizable using '/' (e.g. wo/men or sai/gou).",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#7F7F7F")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 4, 2, 0)
        };

        var leftPanel = WrapPanelBorder("📝 Accurate Song Lyrics", tbLyrics, lyricsHeaderPanel, lyricsHint);
        leftPanel.Margin = new Thickness(0, 0, 2, 0);

        // --- CENTER COLUMN: KARAOKE ASS SUBTITLE OUTPUT ---
        var tbAssOutput = CreateEditorTextBox(nameof(vm.TxtAutoKaraokeOutput), isReadOnly: true, isConsolas: true);

        var assHeaderRight = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#00BCF9")),
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtAutoKaraokeOutputCount))
        };

        var assActionBar = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var btnCopyAss = UiUtil.MakeButton("📋 Copy ASS", vm.CopyAutoKaraokeAssCommand);
        btnCopyAss.FontSize = 11;
        btnCopyAss.FontWeight = FontWeight.SemiBold;
        btnCopyAss.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopyAss.Foreground = Brushes.White;
        btnCopyAss.Padding = new Thickness(10, 4);
        btnCopyAss.Margin = new Thickness(0, 0, 6, 0);

        var btnSendTo1To2 = UiUtil.MakeButton("➡️ Send to 1 to 2 Style", vm.SendAutoKaraokeToOneToTwoStyleCommand);
        btnSendTo1To2.FontSize = 11;
        btnSendTo1To2.FontWeight = FontWeight.SemiBold;
        btnSendTo1To2.Background = new SolidColorBrush(Color.Parse("#6B29A6"));
        btnSendTo1To2.Foreground = Brushes.White;
        btnSendTo1To2.Padding = new Thickness(10, 4);
        btnSendTo1To2.Margin = new Thickness(0, 0, 6, 0);

        var btnSaveAss = UiUtil.MakeButton("💾 Save .ASS File...", vm.SaveAutoKaraokeAssCommand);
        btnSaveAss.FontSize = 11;
        btnSaveAss.Padding = new Thickness(10, 4);

        assActionBar.Children.Add(btnCopyAss);
        assActionBar.Children.Add(btnSendTo1To2);
        assActionBar.Children.Add(btnSaveAss);

        var assPanel = WrapPanelBorder("🎤 Karaoke ASS Subtitle (Youka-style)", tbAssOutput, assHeaderRight, assActionBar);
        assPanel.Margin = new Thickness(2, 0, 2, 0);

        // --- RIGHT COLUMN: AI CONSOLE LOG (VỚI AUTO SCROLL CHECKBOX & TIMER 1 GIÂY) ---
        var tbLogOutput = CreateEditorTextBox(nameof(vm.TxtAutoKaraokeLog), isReadOnly: true, isConsolas: true);
        tbLogOutput.Background = new SolidColorBrush(Color.Parse("#121212"));
        tbLogOutput.Foreground = new SolidColorBrush(Color.Parse("#4EC9B0"));

        var logHeaderRight = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 6
        };

        var chkAutoScroll = new CheckBox
        {
            Content = "Auto Scroll",
            IsChecked = true,
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#00D2FF")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        };
        ToolTip.SetTip(chkAutoScroll, "Tự động cuộn xuống cuối mỗi giây (1s) khi có log mới");

        var btnCopyLog = UiUtil.MakeButton("📋 Copy Log", vm.CopyAutoKaraokeLogCommand);
        btnCopyLog.FontSize = 10;
        btnCopyLog.Padding = new Thickness(6, 2);

        var btnClearLog = UiUtil.MakeButton("🗑️ Clear", vm.ClearAutoKaraokeLogCommand);
        btnClearLog.FontSize = 10;
        btnClearLog.Padding = new Thickness(6, 2);

        logHeaderRight.Children.Add(chkAutoScroll);
        logHeaderRight.Children.Add(btnCopyLog);
        logHeaderRight.Children.Add(btnClearLog);

        var logHint = new TextBlock
        {
            Text = "💡 AI Pipeline: Demucs separation -> CTC Forced Alignment -> Syllable segmentation.",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var logPanel = WrapPanelBorder("📜 AI Console Log", tbLogOutput, logHeaderRight, logHint);
        logPanel.Margin = new Thickness(2, 0, 0, 0);

        // Timer tự động scroll xuống đáy mỗi 1 giây khi checkbox Auto Scroll đang bật
        var logScrollTimer = new Avalonia.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        logScrollTimer.Tick += (s, e) =>
        {
            if (chkAutoScroll.IsChecked == true && !string.IsNullOrEmpty(tbLogOutput.Text))
            {
                tbLogOutput.CaretIndex = tbLogOutput.Text.Length;
            }
        };
        logScrollTimer.Start();

        Closed += (s, e) => logScrollTimer.Stop();

        // Thêm 3 panels và 2 splitters vào bodyGrid
        bodyGrid.Add(leftPanel, 0, 0);   // row 0, col 0 (Trái: Accurate Lyrics Input)
        bodyGrid.Add(splitter1, 0, 1);   // row 0, col 1 (Splitter 1)
        bodyGrid.Add(assPanel, 0, 2);    // row 0, col 2 (Giữa / Trái của output: Karaoke ASS Subtitle)
        bodyGrid.Add(splitter2, 0, 3);   // row 0, col 3 (Splitter 2)
        bodyGrid.Add(logPanel, 0, 4);    // row 0, col 4 (Phải: AI Console Log)
        mainGrid.Add(bodyGrid, 1, 0);

        return mainGrid;
    }
}
