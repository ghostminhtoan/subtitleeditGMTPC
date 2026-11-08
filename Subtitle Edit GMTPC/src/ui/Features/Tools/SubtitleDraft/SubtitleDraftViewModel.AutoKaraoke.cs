using System;
using System.Diagnostics;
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
    [ObservableProperty] private int _selectedAutoKaraokeLangIndex; // 0: Auto, 1: English, 2: Vietnamese, 3: Japanese
    [ObservableProperty] private string _autoKaraokeStatus = "Ready";
    [ObservableProperty] private string _txtAutoKaraokeLyricsCount = "0 lines | 0 chars";
    [ObservableProperty] private string _txtAutoKaraokeOutputCount = "0 lines";

    // --- EXPORT STEMS (VOCAL & BACKGROUND) ---
    [ObservableProperty] private bool _chkExportVocal;
    [ObservableProperty] private bool _chkExportBackground;
    [ObservableProperty] private string _txtExportFolder = string.Empty;

    // --- MULTI-TRACK REMUX ---
    [ObservableProperty] private bool _chkRemuxTrack1 = true; // Track 1: Full (Background + Vocal)
    [ObservableProperty] private bool _chkRemuxTrack2 = true; // Track 2: Vocal
    [ObservableProperty] private bool _chkRemuxTrack3;        // Track 3: Background (Instrumental)
    [ObservableProperty] private bool _chkEnableRemux;

    public string GetSelectedRemuxTracksString()
    {
        var list = new System.Collections.Generic.List<string>();
        if (ChkRemuxTrack1) list.Add("1");
        if (ChkRemuxTrack2) list.Add("2");
        if (ChkRemuxTrack3) list.Add("3");
        return string.Join(",", list);
    }

    public string DisplayExportFolder => string.IsNullOrWhiteSpace(TxtExportFolder)
        ? "(Default: Same folder as Media file)"
        : TxtExportFolder;

    partial void OnTxtExportFolderChanged(string value)
    {
        OnPropertyChanged(nameof(DisplayExportFolder));
    }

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
    private async Task BrowseExportFolderAsync()
    {
        if (Window?.StorageProvider is not { } storage) return;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Export Folder for Vocal & Background Tracks"
        });

        if (folders.Count > 0)
        {
            TxtExportFolder = folders[0].Path.LocalPath;
            ShowToast($"Export folder: {Path.GetFileName(TxtExportFolder)}");
        }
    }

    [RelayCommand]
    private void OpenExportFolder()
    {
        var folder = !string.IsNullOrWhiteSpace(TxtExportFolder) && Directory.Exists(TxtExportFolder)
            ? TxtExportFolder
            : (!string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile) ? Path.GetDirectoryName(TxtAutoKaraokeMediaFile) : null);

        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = folder,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                ShowToast($"Cannot open folder: {ex.Message}");
            }
        }
        else
        {
            ShowToast("Target folder does not exist yet!");
        }
    }

    [RelayCommand]
    private async Task ExportStemsOnlyAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile) || !File.Exists(TxtAutoKaraokeMediaFile))
        {
            ShowToast("Please select a Video or Audio file first!");
            return;
        }

        var targetFolder = !string.IsNullOrWhiteSpace(TxtExportFolder)
            ? TxtExportFolder
            : Path.GetDirectoryName(TxtAutoKaraokeMediaFile) ?? Path.GetTempPath();

        Directory.CreateDirectory(targetFolder);
        var baseName = Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile);
        var vocalPath = Path.Combine(targetFolder, $"{baseName}_vocal.wav");
        var bgPath = Path.Combine(targetFolder, $"{baseName}_background.wav");

        IsAutoKaraokeRunning = true;
        AutoKaraokeProgress = 0;
        TxtAutoKaraokeLog = string.Empty;
        AutoKaraokeStatus = "Separating Vocal & Background...";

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
            AppendLog($"[*] Starting Vocal & Background separation (Demucs AI)...");
            AppendLog($"[*] Media: {TxtAutoKaraokeMediaFile}");
            AppendLog($"[*] Target Vocal: {vocalPath}");
            AppendLog($"[*] Target Background: {bgPath}");

            await AutoKaraokeTranscriptService.RunExportStemsOnlyAsync(
                TxtAutoKaraokeMediaFile,
                vocalPath,
                bgPath,
                progress,
                AppendLog,
                token).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeProgress = 100;
                AutoKaraokeStatus = "Separation completed! Vocal & Background exported.";
                AppendLog($"[✓] Saved Vocal to: {vocalPath}");
                AppendLog($"[✓] Saved Background to: {bgPath}");
                ShowToast("Exported Vocal & Background successfully!");
            });
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = "Separation cancelled.";
                AppendLog("[!] Process was cancelled by user.");
                ShowToast("Separation was cancelled.");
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
    private async Task RemuxVideoOnlyAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile) || !File.Exists(TxtAutoKaraokeMediaFile))
        {
            ShowToast("Please select a Video or Audio file first!");
            return;
        }

        var tracks = GetSelectedRemuxTracksString();
        if (string.IsNullOrEmpty(tracks))
        {
            ShowToast("Please select at least one Audio Track (1, 2, or 3)!");
            return;
        }

        var targetFolder = !string.IsNullOrWhiteSpace(TxtExportFolder)
            ? TxtExportFolder
            : Path.GetDirectoryName(TxtAutoKaraokeMediaFile) ?? Path.GetTempPath();

        Directory.CreateDirectory(targetFolder);
        var baseName = Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile);
        var ext = Path.GetExtension(TxtAutoKaraokeMediaFile);
        if (string.IsNullOrEmpty(ext)) ext = ".mp4";
        var remuxPath = Path.Combine(targetFolder, $"{baseName}_remux{ext}");

        string? vocalPath = ChkExportVocal ? Path.Combine(targetFolder, $"{baseName}_vocal.wav") : null;
        string? bgPath = ChkExportBackground ? Path.Combine(targetFolder, $"{baseName}_background.wav") : null;

        IsAutoKaraokeRunning = true;
        AutoKaraokeProgress = 0;
        TxtAutoKaraokeLog = string.Empty;
        AutoKaraokeStatus = $"Remuxing Video with Tracks [{tracks}]...";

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
            AppendLog($"[*] Starting Multi-Track Video Remux...");
            AppendLog($"[*] Media: {TxtAutoKaraokeMediaFile}");
            AppendLog($"[*] Selected Audio Tracks: {tracks}");
            AppendLog($"[*] Target Remux File: {remuxPath}");
            if (vocalPath != null) AppendLog($"[*] Target Vocal Stem: {vocalPath}");
            if (bgPath != null) AppendLog($"[*] Target Background Stem: {bgPath}");

            await AutoKaraokeTranscriptService.RunRemuxOnlyAsync(
                TxtAutoKaraokeMediaFile,
                remuxPath,
                tracks,
                vocalPath,
                bgPath,
                progress,
                AppendLog,
                token).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeProgress = 100;
                AutoKaraokeStatus = "Multi-Track Video remux completed successfully!";
                AppendLog($"[✓] Saved Remuxed Video: {remuxPath}");
                ShowToast("Remuxed Multi-Track Video successfully!");
            });
        }
        catch (OperationCanceledException)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = "Remux cancelled.";
                AppendLog("[!] Process was cancelled by user.");
                ShowToast("Remux process was cancelled.");
            });
        }
        catch (Exception ex)
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                AutoKaraokeStatus = $"Remux failed: {ex.Message}";
                AppendLog($"[ERROR] {ex}");
                ShowToast($"Remux failed: {ex.Message}");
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

        // Determine stem export paths if user checked the boxes
        string? exportVocalPath = null;
        string? exportBackgroundPath = null;
        string? remuxOutputPath = null;
        string? remuxTracks = null;

        var targetFolder = !string.IsNullOrWhiteSpace(TxtExportFolder)
            ? TxtExportFolder
            : Path.GetDirectoryName(TxtAutoKaraokeMediaFile) ?? Path.GetTempPath();

        Directory.CreateDirectory(targetFolder);
        var baseName = Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile);

        if (ChkExportVocal)
        {
            exportVocalPath = Path.Combine(targetFolder, $"{baseName}_vocal.wav");
        }
        if (ChkExportBackground)
        {
            exportBackgroundPath = Path.Combine(targetFolder, $"{baseName}_background.wav");
        }
        if (ChkEnableRemux)
        {
            var tracks = GetSelectedRemuxTracksString();
            if (!string.IsNullOrEmpty(tracks))
            {
                var ext = Path.GetExtension(TxtAutoKaraokeMediaFile);
                if (string.IsNullOrEmpty(ext)) ext = ".mp4";
                remuxOutputPath = Path.Combine(targetFolder, $"{baseName}_remux{ext}");
                remuxTracks = tracks;
            }
        }

        try
        {
            var langName = langCode switch
            {
                "ja" => "Japanese (Romaji)",
                "vi" => "Vietnamese",
                "en" => "English",
                _ => "Auto Detect (Recommended)"
            };
            AppendLog($"[*] Starting Auto Karaoke Transcript pipeline (3-Tier Hierarchical)...");
            AppendLog($"[*] File: {TxtAutoKaraokeMediaFile}");
            AppendLog($"[*] Language: {langName}");
            if (exportVocalPath != null) AppendLog($"[*] Export Vocal: {exportVocalPath}");
            if (exportBackgroundPath != null) AppendLog($"[*] Export Background: {exportBackgroundPath}");
            if (remuxOutputPath != null) AppendLog($"[*] Remux Multi-Track Video: {remuxOutputPath} (Tracks: {remuxTracks})");

            var assResult = await AutoKaraokeTranscriptService.RunAutoKaraokeAsync(
                TxtAutoKaraokeMediaFile,
                TxtAutoKaraokeLyricsInput,
                langCode,
                exportVocalPath,
                exportBackgroundPath,
                remuxOutputPath,
                remuxTracks,
                progress,
                AppendLog,
                token).ConfigureAwait(false);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                TxtAutoKaraokeOutput = assResult;
                AutoKaraokeProgress = 100;
                AutoKaraokeStatus = "Completed 100%! Karaoke ASS subtitle generated.";
                if (remuxOutputPath != null)
                {
                    ShowToast("Karaoke sync & Multi-track video remux completed!");
                }
                else if (exportVocalPath != null || exportBackgroundPath != null)
                {
                    ShowToast("Auto Karaoke synchronization & Stems export completed!");
                }
                else
                {
                    ShowToast("Auto Karaoke synchronization completed!");
                }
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
