using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftViewModel
{
    // --- AUTO KARAOKE TRANSCRIPT (YOUKA-STYLE) ---
    [ObservableProperty] private string _txtAutoKaraokeMediaFile = string.Empty;
    [ObservableProperty] private string _txtAutoKaraokeLyricsInput = string.Empty;
    [ObservableProperty] private string _txtAutoKaraokeOutput = string.Empty;
    [ObservableProperty] private string _txtAutoKaraokeLog = string.Empty;
    [ObservableProperty] private double _autoKaraokeProgress;
    [ObservableProperty] private bool _isAutoKaraokeRunning;
    [ObservableProperty] private int _selectedAutoKaraokeLangIndex; // 0: English, 1: Vietnamese
    [ObservableProperty] private string _autoKaraokeStatus = "Sẵn sàng (Ready)";
    [ObservableProperty] private string _txtAutoKaraokeLyricsCount = "0 dòng | 0 ký tự";
    [ObservableProperty] private string _txtAutoKaraokeOutputCount = "0 dòng";

    private CancellationTokenSource? _autoKaraokeCts;
    public string? CurrentLoadedVideoFileName { get; set; }
    public Action<string>? RequestSwitchTo1To2StyleTab { get; set; }

    partial void OnTxtAutoKaraokeLyricsInputChanged(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            TxtAutoKaraokeLyricsCount = "0 dòng | 0 ký tự";
            return;
        }

        var lines = value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtAutoKaraokeLyricsCount = $"{lines.Length} dòng | {value.Length} ký tự";
    }

    partial void OnTxtAutoKaraokeOutputChanged(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            TxtAutoKaraokeOutputCount = "0 dòng";
            return;
        }

        var lines = value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        int diagCount = 0;
        foreach (var l in lines)
        {
            if (l.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                diagCount++;
            }
        }

        TxtAutoKaraokeOutputCount = diagCount > 0 ? $"{diagCount} câu hát Karaoke (ASS)" : $"{lines.Length} dòng";
    }

    [RelayCommand]
    private async Task BrowseAutoKaraokeMediaAsync()
    {
        if (Window == null) return;

        var topLevel = TopLevel.GetTopLevel(Window);
        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Chọn file Video hoặc Audio bài hát",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Media Files")
                {
                    Patterns = new[] { "*.mp4", "*.mkv", "*.avi", "*.mp3", "*.wav", "*.flac", "*.m4a", "*.aac", "*.ogg", "*.webm" }
                },
                new FilePickerFileType("All Files") { Patterns = new[] { "*.*" } }
            }
        });

        if (files.Count > 0)
        {
            TxtAutoKaraokeMediaFile = files[0].Path.LocalPath;
            AutoKaraokeStatus = $"Đã nạp file: {Path.GetFileName(TxtAutoKaraokeMediaFile)}";
        }
    }

    [RelayCommand]
    private void UseCurrentVideo()
    {
        if (!string.IsNullOrWhiteSpace(CurrentLoadedVideoFileName) && File.Exists(CurrentLoadedVideoFileName))
        {
            TxtAutoKaraokeMediaFile = CurrentLoadedVideoFileName;
            ShowToast($"Đã lấy video hiện tại: {Path.GetFileName(CurrentLoadedVideoFileName)}");
            AutoKaraokeStatus = $"Đang chọn video: {Path.GetFileName(CurrentLoadedVideoFileName)}";
        }
        else
        {
            ShowToast("Chưa có video nào đang mở trong Subtitle Edit!");
        }
    }

    [RelayCommand]
    private async Task StartAutoKaraokeAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile) || !File.Exists(TxtAutoKaraokeMediaFile))
        {
            ShowToast("Vui lòng chọn file Video hoặc Audio trước!");
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeLyricsInput))
        {
            ShowToast("Vui lòng nhập lời bài hát chuẩn (Lyrics)!");
            return;
        }

        IsAutoKaraokeRunning = true;
        AutoKaraokeProgress = 0;
        TxtAutoKaraokeLog = string.Empty;
        TxtAutoKaraokeOutput = string.Empty;
        AutoKaraokeStatus = "Đang khởi tạo...";

        _autoKaraokeCts = new CancellationTokenSource();
        var token = _autoKaraokeCts.Token;

        var sbLog = new StringBuilder();
        void AppendLog(string msg)
        {
            Dispatcher.UIThread.Post(() =>
            {
                sbLog.AppendLine(msg);
                TxtAutoKaraokeLog = sbLog.ToString();
            });
        }

        var langCode = SelectedAutoKaraokeLangIndex == 1 ? "vi" : "en";

        var progress = new Progress<(double Percent, string Message)>(p =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                AutoKaraokeProgress = p.Percent;
                AutoKaraokeStatus = p.Message;
            });
        });

        try
        {
            AppendLog($"[*] Bắt đầu quy trình Auto Karaoke Transcript (Youka-style)...");
            AppendLog($"[*] File: {TxtAutoKaraokeMediaFile}");
            AppendLog($"[*] Ngôn ngữ: {(langCode == "vi" ? "Tiếng Việt" : "Tiếng Anh")}");

            var assResult = await AutoKaraokeTranscriptService.RunAutoKaraokeAsync(
                TxtAutoKaraokeMediaFile,
                TxtAutoKaraokeLyricsInput,
                langCode,
                progress,
                AppendLog,
                token).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                TxtAutoKaraokeOutput = assResult;
                AutoKaraokeProgress = 100;
                AutoKaraokeStatus = "Hoàn tất 100%! Đã sinh phụ đề Karaoke ASS.";
                ShowToast("Tự động đồng bộ Karaoke thành công!");
            });
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = "Đã hủy tác vụ.";
                AppendLog("[!] Người dùng đã hủy tiến trình.");
                ShowToast("Đã hủy quá trình Auto Karaoke.");
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = $"Lỗi: {ex.Message}";
                AppendLog($"[LỖI] {ex}");
                ShowToast($"Lỗi: {ex.Message}");
            });
        }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                IsAutoKaraokeRunning = false;
            });
            _autoKaraokeCts?.Dispose();
            _autoKaraokeCts = null;
        }
    }

    [RelayCommand]
    private void CancelAutoKaraoke()
    {
        if (_autoKaraokeCts != null && !_autoKaraokeCts.IsCancellationRequested)
        {
            _autoKaraokeCts.Cancel();
            AutoKaraokeStatus = "Đang dừng tiến trình...";
        }
    }

    [RelayCommand]
    private async Task CopyAutoKaraokeAssAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("Chưa có kết quả ASS để sao chép!");
            return;
        }

        await CopyToClipboard(TxtAutoKaraokeOutput);
    }

    [RelayCommand]
    private void SendAutoKaraokeToOneToTwoStyle()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("Chưa có kết quả để chuyển sang 1 to 2 Style!");
            return;
        }

        TxtOneToTwoStyleInput = TxtAutoKaraokeOutput;
        ShowToast("Đã chuyển nội dung sang tab '1 to 2 Style Karaoke'!");
        RequestSwitchTo1To2StyleTab?.Invoke("1 to 2");
    }

    [RelayCommand]
    private async Task SaveAutoKaraokeAssAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("Chưa có nội dung ASS để lưu!");
            return;
        }

        if (Window?.StorageProvider is not { } storage) return;

        var suggestedName = !string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile)
            ? Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile) + ".ass"
            : "karaoke.ass";

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu file phụ đề Karaoke ASS",
            SuggestedFileName = suggestedName,
            DefaultExtension = "ass",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Advanced SubStation Alpha (*.ass)") { Patterns = new[] { "*.ass" } },
                new FilePickerFileType("All Files (*.*)") { Patterns = new[] { "*.*" } }
            }
        });

        if (file != null)
        {
            var savePath = file.Path.LocalPath;
            await File.WriteAllTextAsync(savePath, TxtAutoKaraokeOutput, Encoding.UTF8);
            ShowToast($"Đã lưu file: {Path.GetFileName(savePath)}");
        }
    }

    [RelayCommand]
    private void ClearAutoKaraokeLyrics()
    {
        TxtAutoKaraokeLyricsInput = string.Empty;
    }

    [RelayCommand]
    private async Task PasteAutoKaraokeLyricsAsync()
    {
        if (Window == null) return;
        var clip = await ClipboardHelper.GetTextAsync(Window);
        if (!string.IsNullOrEmpty(clip))
        {
            TxtAutoKaraokeLyricsInput = clip;
            ShowToast("Đã dán lời bài hát từ Clipboard!");
        }
    }
}
