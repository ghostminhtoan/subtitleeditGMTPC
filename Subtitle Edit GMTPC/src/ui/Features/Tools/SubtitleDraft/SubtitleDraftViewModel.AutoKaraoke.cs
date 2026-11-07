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
    [ObservableProperty] private string _autoKaraokeStatus = "Ready";
    [ObservableProperty] private string _txtAutoKaraokeLyricsCount = "0 lines | 0 chars";
    [ObservableProperty] private string _txtAutoKaraokeOutputCount = "0 lines";

    private CancellationTokenSource? _autoKaraokeCts;
    public string? CurrentLoadedVideoFileName { get; set; }
    public Action<string>? RequestSwitchTo1To2StyleTab { get; set; }

    partial void OnTxtAutoKaraokeLyricsInputChanged(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            TxtAutoKaraokeLyricsCount = "0 lines | 0 chars";
            return;
        }

        var lines = value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtAutoKaraokeLyricsCount = $"{lines.Length} lines | {value.Length} chars";
    }

    partial void OnTxtAutoKaraokeOutputChanged(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            TxtAutoKaraokeOutputCount = "0 lines";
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

        TxtAutoKaraokeOutputCount = diagCount > 0 ? $"{diagCount} Karaoke lines (ASS)" : $"{lines.Length} lines";
    }

    [RelayCommand]
    private async Task BrowseAutoKaraokeMediaAsync()
    {
        if (Window == null) return;

        var topLevel = TopLevel.GetTopLevel(Window);
        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Song Video or Audio File",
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
            AutoKaraokeStatus = $"Loaded: {Path.GetFileName(TxtAutoKaraokeMediaFile)}";
        }
    }

    [RelayCommand]
    private void UseCurrentVideo()
    {
        if (!string.IsNullOrWhiteSpace(CurrentLoadedVideoFileName) && File.Exists(CurrentLoadedVideoFileName))
        {
            TxtAutoKaraokeMediaFile = CurrentLoadedVideoFileName;
            ShowToast($"Current video selected: {Path.GetFileName(CurrentLoadedVideoFileName)}");
            AutoKaraokeStatus = $"Current video: {Path.GetFileName(CurrentLoadedVideoFileName)}";
        }
        else
        {
            ShowToast("No video is currently opened in Subtitle Edit!");
        }
    }

    [RelayCommand]
    private async Task StartAutoKaraokeAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile) || !File.Exists(TxtAutoKaraokeMediaFile))
        {
            ShowToast("Please select a Video or Audio file first!");
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeLyricsInput))
        {
            ShowToast("Please enter accurate song lyrics!");
            return;
        }

        IsAutoKaraokeRunning = true;
        AutoKaraokeProgress = 0;
        TxtAutoKaraokeLog = string.Empty;
        TxtAutoKaraokeOutput = string.Empty;
        AutoKaraokeStatus = "Initializing...";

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

        var langCode = SelectedAutoKaraokeLangIndex switch
        {
            1 => "en",
            2 => "vi",
            3 => "ja",
            _ => "auto"
        };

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
            var langName = langCode switch
            {
                "ja" => "Japanese (Romaji)",
                "vi" => "Vietnamese",
                "en" => "English",
                _ => "Auto Detect (Recommended)"
            };
            AppendLog($"[*] Starting Auto Karaoke Transcript pipeline (Youka-style)...");
            AppendLog($"[*] File: {TxtAutoKaraokeMediaFile}");
            AppendLog($"[*] Language: {langName}");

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
                AutoKaraokeStatus = "Completed 100%! Karaoke ASS subtitle generated.";
                ShowToast("Auto Karaoke synchronization completed!");
            });
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = "Task cancelled.";
                AppendLog("[!] Process was cancelled by user.");
                ShowToast("Auto Karaoke process was cancelled.");
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = $"Error: {ex.Message}";
                AppendLog($"[ERROR] {ex}");
                ShowToast($"Error: {ex.Message}");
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
            AutoKaraokeStatus = "Stopping process...";
        }
    }

    [RelayCommand]
    private async Task CopyAutoKaraokeAssAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("No ASS result to copy!");
            return;
        }

        await CopyToClipboard(TxtAutoKaraokeOutput);
        ShowToast("Copied all Karaoke ASS subtitles to Clipboard!");
    }

    [RelayCommand]
    private void SendAutoKaraokeToOneToTwoStyle()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("No ASS result to send to 1 to 2 Style!");
            return;
        }

        TxtOneToTwoStyleInput = TxtAutoKaraokeOutput;
        ShowToast("Transferred lyrics to '1 to 2 Style Karaoke' tab!");
        RequestSwitchTo1To2StyleTab?.Invoke("1 to 2");
    }

    [RelayCommand]
    private async Task SaveAutoKaraokeAssAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeOutput))
        {
            ShowToast("No ASS content to save!");
            return;
        }

        if (Window?.StorageProvider is not { } storage) return;

        var suggestedName = !string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile)
            ? Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile) + ".ass"
            : "karaoke.ass";

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Karaoke ASS Subtitle File",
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
            ShowToast($"Saved file: {Path.GetFileName(savePath)}");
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
            ShowToast("Pasted lyrics from Clipboard!");
        }
    }
}
