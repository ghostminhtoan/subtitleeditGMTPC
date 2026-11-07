using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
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
        // 1. HEADER TOOLBAR: File media, Ngôn ngữ, Tiến trình & Nút bấm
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
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        // Row 0: Chọn file Media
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
            Text = "🎵 File Video / Audio:",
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
            PlaceholderText = "Chọn đường dẫn file video hoặc audio bài hát (MP4, MKV, MP3, WAV, FLAC...)",
            VerticalContentAlignment = VerticalAlignment.Center,
            [!TextBox.TextProperty] = new Binding(nameof(vm.TxtAutoKaraokeMediaFile)) { Mode = BindingMode.TwoWay }
        };

        var btnBrowse = UiUtil.MakeButton("📁 Chọn File...", vm.BrowseAutoKaraokeMediaCommand);
        btnBrowse.FontSize = 11;
        btnBrowse.Padding = new Thickness(8, 4);
        btnBrowse.Margin = new Thickness(6, 0, 0, 0);

        var btnUseCurrent = UiUtil.MakeButton("🎬 Dùng video hiện tại", vm.UseCurrentVideoCommand);
        btnUseCurrent.FontSize = 11;
        btnUseCurrent.Padding = new Thickness(8, 4);
        btnUseCurrent.Margin = new Thickness(6, 0, 0, 0);
        btnUseCurrent.Foreground = new SolidColorBrush(Color.Parse("#00BCF9"));

        fileRow.Add(lblMedia, 0, 0);
        fileRow.Add(txtMedia, 1, 0);
        fileRow.Add(btnBrowse, 2, 0);
        fileRow.Add(btnUseCurrent, 3, 0);
        headerGrid.Add(fileRow, 0, 0);

        // Row 1: Ngôn ngữ, Bắt đầu, Dừng, ProgressBar, Status
        var actionPanel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        var lblLang = new TextBlock
        {
            Text = "🌐 Ngôn ngữ bài hát:",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };

        var cboLang = new ComboBox
        {
            Height = 28,
            FontSize = 11,
            ItemsSource = new[]
            {
                "🇬🇧 Tiếng Anh (English - wav2vec2)",
                "🇻🇳 Tiếng Việt (Vietnamese - wav2vec2)"
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ComboBox.SelectedIndexProperty] = new Binding(nameof(vm.SelectedAutoKaraokeLangIndex)) { Mode = BindingMode.TwoWay }
        };

        var btnStart = UiUtil.MakeButton("⚡ Bắt đầu Auto Karaoke (Youka)", vm.StartAutoKaraokeCommand);
        btnStart.FontSize = 11.5;
        btnStart.FontWeight = FontWeight.Bold;
        btnStart.Padding = new Thickness(14, 5);
        btnStart.Background = new SolidColorBrush(Color.Parse("#107C41"));
        btnStart.Foreground = Brushes.White;
        btnStart.Margin = new Thickness(0, 0, 6, 0);

        var btnCancel = UiUtil.MakeButton("🛑 Dừng", vm.CancelAutoKaraokeCommand);
        btnCancel.FontSize = 11;
        btnCancel.Padding = new Thickness(10, 5);
        btnCancel.Background = new SolidColorBrush(Color.Parse("#8B0000"));
        btnCancel.Foreground = Brushes.White;
        btnCancel.Margin = new Thickness(0, 0, 12, 0);

        var progressBar = new ProgressBar
        {
            Height = 16,
            Width = 140,
            Minimum = 0,
            Maximum = 100,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            [!ProgressBar.ValueProperty] = new Binding(nameof(vm.AutoKaraokeProgress))
        };

        var txtStatus = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#00BCF9")),
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.AutoKaraokeStatus))
        };

        actionPanel.Children.Add(lblLang);
        actionPanel.Children.Add(cboLang);
        actionPanel.Children.Add(btnStart);
        actionPanel.Children.Add(btnCancel);
        actionPanel.Children.Add(progressBar);
        actionPanel.Children.Add(txtStatus);

        headerGrid.Add(actionPanel, 1, 0);
        headerBorder.Child = headerGrid;
        mainGrid.Add(headerBorder, 0, 0);

        // =========================================================
        // 2. BODY: 2 CỘT (INPUT LYRICS & OUTPUT/LOG)
        // =========================================================
        var bodyGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };

        // --- CỘT TRÁI: LỜI BÀI HÁT CHUẨN ---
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

        var btnPasteLyrics = UiUtil.MakeButton("📋 Dán", vm.PasteAutoKaraokeLyricsCommand);
        btnPasteLyrics.FontSize = 10.5;
        btnPasteLyrics.Padding = new Thickness(6, 2);
        btnPasteLyrics.Margin = new Thickness(0, 0, 4, 0);

        var btnClearLyrics = UiUtil.MakeButton("🗑️ Xóa", vm.ClearAutoKaraokeLyricsCommand);
        btnClearLyrics.FontSize = 10.5;
        btnClearLyrics.Padding = new Thickness(6, 2);

        lyricsHeaderPanel.Children.Add(lyricsCountText);
        lyricsHeaderPanel.Children.Add(btnPasteLyrics);
        lyricsHeaderPanel.Children.Add(btnClearLyrics);

        var tbLyrics = CreateEditorTextBox(nameof(vm.TxtAutoKaraokeLyricsInput), isReadOnly: false, isConsolas: true);
        tbLyrics.PlaceholderText = "Dán lời bài hát chuẩn (đã chỉnh sửa chính xác) vào đây...\n\nVí dụ:\nFireflies, a million little pieces\nFeeds the dying light, and brings me back to life\nIn your eyes, I see something to believe in\n\n(Hỗ trợ câu bè trong ngoặc: There's no one like you (no one like you))";

        var lyricsHint = new TextBlock
        {
            Text = "💡 Mỗi dòng là 1 câu hát. Có thể bao gồm lời bè trong ngoặc đơn (...). AI sẽ tự động tách vocal sạch và timing từng vần chuẩn Youka.",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#7F7F7F")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 4, 2, 0)
        };

        var leftPanel = WrapPanelBorder("📝 Lời bài hát chuẩn (Lyrics)", tbLyrics, lyricsHeaderPanel, lyricsHint);
        leftPanel.Margin = new Thickness(0, 0, 4, 0);
        bodyGrid.Add(leftPanel, 0, 0);

        // --- CỘT PHẢI: OUTPUT ASS & CONSOLE LOG (TABCONTROL) ---
        var outputTabControl = new TabControl
        {
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(4, 0, 0, 0)
        };

        // Tab Con 1: Phụ đề Karaoke ASS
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

        var btnCopyAss = UiUtil.MakeButton("📋 Sao chép ASS", vm.CopyAutoKaraokeAssCommand);
        btnCopyAss.FontSize = 11;
        btnCopyAss.FontWeight = FontWeight.SemiBold;
        btnCopyAss.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopyAss.Foreground = Brushes.White;
        btnCopyAss.Padding = new Thickness(10, 4);
        btnCopyAss.Margin = new Thickness(0, 0, 6, 0);

        var btnSendTo1To2 = UiUtil.MakeButton("➡️ Chuyển sang 1 to 2 Style", vm.SendAutoKaraokeToOneToTwoStyleCommand);
        btnSendTo1To2.FontSize = 11;
        btnSendTo1To2.FontWeight = FontWeight.SemiBold;
        btnSendTo1To2.Background = new SolidColorBrush(Color.Parse("#6B29A6"));
        btnSendTo1To2.Foreground = Brushes.White;
        btnSendTo1To2.Padding = new Thickness(10, 4);
        btnSendTo1To2.Margin = new Thickness(0, 0, 6, 0);

        var btnSaveAss = UiUtil.MakeButton("💾 Lưu file .ASS...", vm.SaveAutoKaraokeAssCommand);
        btnSaveAss.FontSize = 11;
        btnSaveAss.Padding = new Thickness(10, 4);

        assActionBar.Children.Add(btnCopyAss);
        assActionBar.Children.Add(btnSendTo1To2);
        assActionBar.Children.Add(btnSaveAss);

        var assPanel = WrapPanelBorder("🎤 Phụ đề Karaoke ASS (Youka-style)", tbAssOutput, assHeaderRight, assActionBar);

        var tabItemAss = new TabItem
        {
            Header = "🎤 Phụ đề Karaoke ASS",
            FontSize = 11.5,
            Content = assPanel
        };

        // Tab Con 2: Console Log
        var tbLogOutput = CreateEditorTextBox(nameof(vm.TxtAutoKaraokeLog), isReadOnly: true, isConsolas: true);
        tbLogOutput.Background = new SolidColorBrush(Color.Parse("#121212"));
        tbLogOutput.Foreground = new SolidColorBrush(Color.Parse("#4EC9B0"));

        var logHint = new TextBlock
        {
            Text = "Nhật ký AI: Demucs vocal separation -> CTC Forced Alignment -> Syllable segmentation.",
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center
        };

        var logPanel = WrapPanelBorder("📜 Nhật ký Console AI", tbLogOutput, logHint);

        var tabItemLog = new TabItem
        {
            Header = "📜 Nhật ký Console AI",
            FontSize = 11.5,
            Content = logPanel
        };

        outputTabControl.Items.Add(tabItemAss);
        outputTabControl.Items.Add(tabItemLog);
        outputTabControl.SelectedItem = tabItemAss;

        bodyGrid.Add(outputTabControl, 1, 0);
        mainGrid.Add(bodyGrid, 1, 0);

        return mainGrid;
    }
}
