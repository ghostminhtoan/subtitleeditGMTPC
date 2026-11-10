using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Features.Files.ImportImages;
using Nikse.SubtitleEdit.Features.Shared;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.Logic.Media;
using Nikse.SubtitleEdit.UiLogic.Http;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Threading;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public partial class HardsubExtractorViewModel : ObservableObject
{
    [ObservableProperty] private string _videoFileName = string.Empty;
    [ObservableProperty] private string _vsfPath = string.Empty;
    [ObservableProperty] private bool _vsfFound;
    [ObservableProperty] private string _vsfStatusMessage = string.Empty;

    // Video preview & timeline
    [ObservableProperty] private Bitmap? _previewBitmap;
    [ObservableProperty] private int _videoWidth = 1920;
    [ObservableProperty] private int _videoHeight = 1080;
    [ObservableProperty] private double _durationSeconds;
    [ObservableProperty] private double _previewPositionSeconds;
    [ObservableProperty] private string _previewPositionText = "00:00:00.000";
    [ObservableProperty] private string _totalDurationText = "00:00:00.000";

    // Playback control state
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private string _playPauseButtonText = "▶ Play";
    private DispatcherTimer? _playbackTimer;

    // Multi-Region ROI Management (1-4 regions)
    [ObservableProperty] private ObservableCollection<HardsubRegionModel> _regions = new();
    [ObservableProperty] private HardsubRegionModel _selectedRegion;
    [ObservableProperty] private Color _activeRegionColor = Color.FromRgb(0x00, 0xE5, 0xFF);
    [ObservableProperty] private string _activeRegionName = "Vùng 1: Main";

    // 4 Crop Bars for Active Region (2 Horizontal, 2 Vertical)
    [ObservableProperty] private double _topLinePercent = 0.70;
    [ObservableProperty] private double _bottomLinePercent = 0.95;
    [ObservableProperty] private double _leftLinePercent = 0.05;
    [ObservableProperty] private double _rightLinePercent = 0.95;
    [ObservableProperty] private string _scanAreaInfoText = string.Empty;

    // Time range
    [ObservableProperty] private string _beginTime = "00:00:00.000";
    [ObservableProperty] private string _endTime = "00:00:00.000";

    // Text Filtering & Binarization
    [ObservableProperty] private bool _filterBinarize = true;
    [ObservableProperty] private int _filterThreshold = 135;
    [ObservableProperty] private bool _invertBinarizeColors;

    // Smart Noise & Blank Frame Filtering
    [ObservableProperty] private bool _filterBlankFrames = true;
    [ObservableProperty] private double _minTextPixelRatio = 0.0015;
    [ObservableProperty] private bool _deduplicateFrames = true;
    [ObservableProperty] private int _colorTolerance = 55;
    [ObservableProperty] private bool _useColorFilter = false;

    // Eyedropper Color Picker
    [ObservableProperty] private bool _isEyedropperActive;
    [ObservableProperty] private HardsubRegionModel? _activeEyedropperRegion;
    private SKBitmap? _currentFrameSkBitmap;

    // Hardware & threading options
    [ObservableProperty] private bool _useCuda = true;
    [ObservableProperty] private int _numThreads = Math.Max(1, Environment.ProcessorCount);
    [ObservableProperty] private int _numOcrThreads = Math.Max(1, Environment.ProcessorCount);
    [ObservableProperty] private bool _autoOpenOcr = true;

    // Execution state
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _progressPercentText = "0%";
    [ObservableProperty] private string _progressText = "Ready";
    [ObservableProperty] private string _logText = string.Empty;

    // Extracted Images (Image Box)
    [ObservableProperty] private ObservableCollection<ExtractedImageModel> _extractedImageItems = new();
    [ObservableProperty] private ExtractedImageModel? _selectedExtractedImage;
    [ObservableProperty] private bool _hasExtractedImages;
    [ObservableProperty] private string _imageBoxStatusText = "Extracted subtitle images will appear here.";

    public List<ImportImageItem> ExtractedImages { get; } = new();
    public bool OpenOcrDialogAfterExtraction => AutoOpenOcr;
    public bool OkPressed { get; private set; }

    internal HardsubExtractorWindow? Window { get; set; }

    private readonly List<Process> _runningProcesses = new();
    private readonly object _processLock = new();
    private bool _doAbort;

    private void KillAllRunningProcesses()
    {
        lock (_processLock)
        {
            foreach (var p in _runningProcesses)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.Kill(true);
                    }
                }
                catch
                {
                    // ignore
                }
            }
            _runningProcesses.Clear();
        }
    }
    private string _currentOutputDir = string.Empty;
    private DispatcherTimer? _logWatcherTimer;
    private DispatcherTimer? _previewThrottleTimer;
    private bool _previewLoading;
    private bool _previewQueued;
    private bool _updatingFromSelection;

    public HardsubExtractorViewModel()
    {
        // Initialize 4 distinct ROI regions
        // Region 1: Bottom area (Standard subtitle position)
        var r1 = new HardsubRegionModel(1, "Vùng 1", true, "Main", 0.70, 0.95, 0.05, 0.95, Color.FromRgb(0x00, 0xE5, 0xFF));
        // Region 2: Top area (Header / Title position)
        var r2 = new HardsubRegionModel(2, "Vùng 2", false, "Title", 0.05, 0.25, 0.05, 0.95, Color.FromRgb(0xFF, 0xD6, 0x00));
        // Region 3: Left / Center area (Speaker 1 position)
        var r3 = new HardsubRegionModel(3, "Vùng 3", false, "Speaker 1", 0.35, 0.55, 0.05, 0.48, Color.FromRgb(0xFF, 0x40, 0x81));
        // Region 4: Right / Center area (Speaker 2 position)
        var r4 = new HardsubRegionModel(4, "Vùng 4", false, "Speaker 2", 0.35, 0.55, 0.52, 0.95, Color.FromRgb(0x00, 0xE6, 0x76));

        Regions.Add(r1);
        Regions.Add(r2);
        Regions.Add(r3);
        Regions.Add(r4);

        _selectedRegion = r1;
        SyncSlidersWithSelectedRegion();
        LoadPersistentSettings();

        _previewThrottleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(180),
        };
        _previewThrottleTimer.Tick += (s, e) =>
        {
            _previewThrottleTimer.Stop();
            LoadPreviewFrame();
        };

        UpdateScanAreaInfo();
    }

    public void Initialize(string? videoFileName)
    {
        VideoFileName = videoFileName ?? string.Empty;
        DetectVsfBinary();

        if (!string.IsNullOrEmpty(VideoFileName) && File.Exists(VideoFileName))
        {
            LoadVideoMetadata();
        }
    }

    partial void OnSelectedExtractedImageChanged(ExtractedImageModel? value)
    {
        if (value != null && !_isPlaying)
        {
            PreviewPositionSeconds = value.StartTime.TotalSeconds;
        }
    }

    [RelayCommand]
    public void SelectRegion(HardsubRegionModel region)
    {
        if (region == null || SelectedRegion == region) return;
        SelectedRegion = region;
    }

    partial void OnSelectedRegionChanged(HardsubRegionModel value)
    {
        SyncSlidersWithSelectedRegion();
    }

    private void SyncSlidersWithSelectedRegion()
    {
        if (SelectedRegion == null) return;

        _updatingFromSelection = true;
        TopLinePercent = SelectedRegion.TopPercent;
        BottomLinePercent = SelectedRegion.BottomPercent;
        LeftLinePercent = SelectedRegion.LeftPercent;
        RightLinePercent = SelectedRegion.RightPercent;
        ActiveRegionColor = SelectedRegion.Color;
        ActiveRegionName = $"Vùng {SelectedRegion.Id}: {(string.IsNullOrWhiteSpace(SelectedRegion.Actor) ? SelectedRegion.Name : SelectedRegion.Actor)}";
        _updatingFromSelection = false;

        UpdateScanAreaInfo();
    }

    partial void OnTopLinePercentChanged(double value)
    {
        if (!_updatingFromSelection && SelectedRegion != null)
        {
            SelectedRegion.TopPercent = value;
        }
        UpdateScanAreaInfo();
    }

    partial void OnBottomLinePercentChanged(double value)
    {
        if (!_updatingFromSelection && SelectedRegion != null)
        {
            SelectedRegion.BottomPercent = value;
        }
        UpdateScanAreaInfo();
    }

    partial void OnLeftLinePercentChanged(double value)
    {
        if (!_updatingFromSelection && SelectedRegion != null)
        {
            SelectedRegion.LeftPercent = value;
        }
        UpdateScanAreaInfo();
    }

    partial void OnRightLinePercentChanged(double value)
    {
        if (!_updatingFromSelection && SelectedRegion != null)
        {
            SelectedRegion.RightPercent = value;
        }
        UpdateScanAreaInfo();
    }

    private void UpdateScanAreaInfo()
    {
        var top = Math.Round(TopLinePercent * 100, 1);
        var bottom = Math.Round(BottomLinePercent * 100, 1);
        var left = Math.Round(LeftLinePercent * 100, 1);
        var right = Math.Round(RightLinePercent * 100, 1);
        var actorName = SelectedRegion != null && !string.IsNullOrWhiteSpace(SelectedRegion.Actor) ? SelectedRegion.Actor : "Main";
        ScanAreaInfoText = $"[Vùng {SelectedRegion?.Id ?? 1} - {actorName}] Vertical: {top}% \u2192 {bottom}% | Horizontal: {left}% \u2192 {right}%";
    }

    private void DetectVsfBinary()
    {
        var candidates = new List<string>();

        try
        {
            var appDir = AppDomain.CurrentDomain.BaseDirectory;
            var portableDir = Configuration.DataDirectory;

            // 1. High-priority: Subtitle Edit's own .portable directory (dynamic variable path)
            if (!string.IsNullOrEmpty(portableDir))
            {
                candidates.Add(Path.Combine(portableDir, "VideoSubFinder", "VideoSubFinderWXW.exe"));
                candidates.Add(Path.Combine(portableDir, "video sub finder", "VideoSubFinderWXW.exe"));
            }

            // 2. Relative to base application directory
            candidates.Add(Path.Combine(appDir, ".portable", "VideoSubFinder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "VideoSubFinder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "video sub finder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", ".portable", "VideoSubFinder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", "video sub finder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", "..", ".portable", "VideoSubFinder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", "..", "video sub finder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", "..", "..", ".portable", "VideoSubFinder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(appDir, "..", "..", "..", "video sub finder", "VideoSubFinderWXW.exe"));

            // 3. Fallbacks (Installed standard locations)
            candidates.Add(@"C:\Program Files\VideoSubFinder\VideoSubFinderWXW.exe");
            candidates.Add(@"C:\Program Files (x86)\VideoSubFinder\VideoSubFinderWXW.exe");
#if DEBUG
            candidates.Add(@"T:\HDD T\Program files\video sub finder\VideoSubFinderWXW.exe");
            candidates.Add(@"T:\[HDD T]\Program files\video sub finder\VideoSubFinderWXW.exe");
#endif
        }
        catch
        {
            // ignore
        }

        foreach (var c in candidates)
        {
            try
            {
                var full = Path.GetFullPath(c);
                if (File.Exists(full))
                {
                    VsfPath = full;
                    VsfFound = true;
                    VsfStatusMessage = $"Detected: {VsfPath}";
                    return;
                }
            }
            catch
            {
                // ignore
            }
        }

        VsfPath = string.Empty;
        VsfFound = false;
        VsfStatusMessage = "VideoSubFinderWXW.exe not found automatically. Bấm '⬇️ Tải' để tự động tải.";
    }

    public const string VsfDownloadUrl = "https://github.com/ghostminhtoan/subtitleeditGMTPC/releases/download/assets/VideoSubFinderWXW.exe";

    public static string GetPreferredVsfPath()
    {
        var portableDir = Configuration.DataDirectory ?? Path.Combine(AppContext.BaseDirectory, ".portable");
        return Path.Combine(portableDir, "VideoSubFinder", "VideoSubFinderWXW.exe");
    }

    [RelayCommand]
    public async Task DownloadVideoSubFinderAsync()
    {
        if (IsRunning) return;

        var targetFile = GetPreferredVsfPath();
        if (File.Exists(targetFile))
        {
            VsfPath = targetFile;
            VsfFound = true;
            VsfStatusMessage = $"Detected: {VsfPath}";
            return;
        }

        var targetDir = Path.GetDirectoryName(targetFile)!;
        Directory.CreateDirectory(targetDir);
        var partFile = targetFile + ".part";

        try
        {
            IsRunning = true;
            ProgressText = "Đang kết nối tới GitHub Release Assets để tải VideoSubFinder...";
            ProgressValue = 0;

            using var httpClient = HttpClientFactoryWithProxy.CreateHttpClientWithProxy();
            using var response = await httpClient.GetAsync(VsfDownloadUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? 164_461_281L;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(partFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long totalRead = 0;
            int read;
            var sw = Stopwatch.StartNew();

            while ((read = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read));
                totalRead += read;

                if (sw.ElapsedMilliseconds > 200 || totalRead == totalBytes)
                {
                    var pct = (double)totalRead / totalBytes * 100.0;
                    var curMb = totalRead / (1024.0 * 1024.0);
                    var totMb = totalBytes / (1024.0 * 1024.0);
                    ProgressValue = pct;
                    ProgressText = $"Đang tải VideoSubFinder: {curMb:0.0} / {totMb:0.0} MB ({pct:0}%)";
                    sw.Restart();
                }
            }

            fileStream.Close();
            File.Move(partFile, targetFile, true);

            VsfPath = targetFile;
            VsfFound = true;
            VsfStatusMessage = $"Detected: {VsfPath}";
            ProgressText = "Tải VideoSubFinder hoàn tất!";
            ProgressValue = 100;
        }
        catch (Exception ex)
        {
            if (File.Exists(partFile)) try { File.Delete(partFile); } catch { }
            ProgressText = $"Lỗi khi tải VideoSubFinder: {ex.Message}";
            if (Window != null)
            {
                await MessageBox.Show(Window, "Lỗi tải VideoSubFinder", ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            IsRunning = false;
        }
    }

    private void LoadVideoMetadata()
    {
        Task.Run(() =>
        {
            try
            {
                var mediaInfo = FfmpegMediaInfo2.Parse(VideoFileName);
                Dispatcher.UIThread.Post(() =>
                {
                    if (mediaInfo != null && mediaInfo.Dimension.Width > 0 && mediaInfo.Dimension.Height > 0)
                    {
                        VideoWidth = mediaInfo.Dimension.Width;
                        VideoHeight = mediaInfo.Dimension.Height;
                        if (mediaInfo.Duration != null)
                        {
                            DurationSeconds = mediaInfo.Duration.TotalSeconds;
                            TotalDurationText = FormatTime(mediaInfo.Duration.TimeSpan);
                            EndTime = TotalDurationText;
                        }
                    }

                    LoadPreviewFrame();
                });
            }
            catch (Exception ex)
            {
                Se.LogError(ex, "HardsubExtractor: could not load video metadata");
            }
        });
    }

    private static string FormatTime(TimeSpan time)
    {
        return $"{time.Hours:00}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds:000}";
    }

    partial void OnPreviewPositionSecondsChanged(double value)
    {
        PreviewPositionText = FormatTime(TimeSpan.FromSeconds(value));
        _previewThrottleTimer?.Stop();
        _previewThrottleTimer?.Start();
    }

    private void LoadPreviewFrame()
    {
        if (string.IsNullOrEmpty(VideoFileName) || !File.Exists(VideoFileName))
        {
            return;
        }

        if (_previewLoading)
        {
            _previewQueued = true;
            return;
        }

        _previewLoading = true;
        var seconds = PreviewPositionSeconds;

        Task.Run(() =>
        {
            try
            {
                var timeCode = seconds.ToString("0.###", CultureInfo.InvariantCulture);
                var framePath = FfmpegGenerator.GetScreenShot(VideoFileName, timeCode);
                if (File.Exists(framePath) && new FileInfo(framePath).Length > 0)
                {
                    var bitmap = new Bitmap(framePath);
                    var skBmp = SKBitmap.Decode(framePath);
                    Dispatcher.UIThread.Post(() =>
                    {
                        var old = PreviewBitmap;
                        PreviewBitmap = bitmap;
                        old?.Dispose();

                        _currentFrameSkBitmap?.Dispose();
                        _currentFrameSkBitmap = skBmp;

                        if (bitmap.PixelSize.Width > 0 && bitmap.PixelSize.Height > 0)
                        {
                            VideoWidth = bitmap.PixelSize.Width;
                            VideoHeight = bitmap.PixelSize.Height;
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Se.LogError(ex, "HardsubExtractor: error capturing preview frame");
            }
            finally
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _previewLoading = false;
                    if (_previewQueued)
                    {
                        _previewQueued = false;
                        LoadPreviewFrame();
                    }
                });
            }
        });
    }

    [RelayCommand]
    public void SetBeginFromVideo()
    {
        var ts = TimeSpan.FromSeconds(PreviewPositionSeconds);
        BeginTime = $"{ts.Hours:00}:{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds:000}";
    }

    [RelayCommand]
    public void SetEndFromVideo()
    {
        var ts = TimeSpan.FromSeconds(PreviewPositionSeconds);
        EndTime = $"{ts.Hours:00}:{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds:000}";
    }

    #region Video Playback Controls (Play / Pause / Stop / Step)

    [RelayCommand]
    public void TogglePlayPause()
    {
        if (IsPlaying)
        {
            PauseVideo();
        }
        else
        {
            PlayVideo();
        }
    }

    [RelayCommand]
    public void PlayVideo()
    {
        if (string.IsNullOrEmpty(VideoFileName) || !File.Exists(VideoFileName))
        {
            return;
        }

        if (DurationSeconds > 0 && PreviewPositionSeconds >= DurationSeconds - 0.2)
        {
            PreviewPositionSeconds = 0;
        }

        IsPlaying = true;
        PlayPauseButtonText = "⏸ Pause";

        _playbackTimer?.Stop();
        _playbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220),
        };
        _playbackTimer.Tick += (s, e) =>
        {
            if (!IsPlaying || PreviewPositionSeconds >= DurationSeconds)
            {
                PauseVideo();
                return;
            }

            var next = Math.Min(DurationSeconds, PreviewPositionSeconds + 0.35);
            PreviewPositionSeconds = next;
        };
        _playbackTimer.Start();
    }

    [RelayCommand]
    public void PauseVideo()
    {
        _playbackTimer?.Stop();
        _playbackTimer = null;
        IsPlaying = false;
        PlayPauseButtonText = "▶ Play";
    }

    [RelayCommand]
    public void StopVideo()
    {
        PauseVideo();
        var begin = ParseTimeCodeToSeconds(BeginTime);
        PreviewPositionSeconds = Math.Clamp(begin, 0, DurationSeconds);
        LoadPreviewFrame();
    }

    [RelayCommand]
    public void StepBack1Sec()
    {
        PauseVideo();
        PreviewPositionSeconds = Math.Max(0, PreviewPositionSeconds - 1.0);
    }

    [RelayCommand]
    public void StepForward1Sec()
    {
        PauseVideo();
        PreviewPositionSeconds = Math.Min(DurationSeconds, PreviewPositionSeconds + 1.0);
    }

    #endregion

    [RelayCommand]
    private void PresetBottomThird()
    {
        TopLinePercent = 0.70;
        BottomLinePercent = 0.95;
        LeftLinePercent = 0.05;
        RightLinePercent = 0.95;
    }

    [RelayCommand]
    private void PresetTopThird()
    {
        TopLinePercent = 0.05;
        BottomLinePercent = 0.30;
        LeftLinePercent = 0.05;
        RightLinePercent = 0.95;
    }

    [RelayCommand]
    private void PresetFullVideo()
    {
        TopLinePercent = 0.0;
        BottomLinePercent = 1.0;
        LeftLinePercent = 0.0;
        RightLinePercent = 1.0;
    }

    [RelayCommand]
    private async Task BrowseVideo()
    {
        if (Window == null) return;

        var storageProvider = Window.StorageProvider;
        var options = new FilePickerOpenOptions
        {
            Title = "Select Video File",
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("Video Files") { Patterns = new[] { "*.mp4", "*.mkv", "*.avi", "*.mov", "*.webm", "*.ts", "*.m4v" } },
                new("All Files") { Patterns = new[] { "*.*" } },
            },
        };

        var files = await storageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault()?.Path.LocalPath;
        if (!string.IsNullOrEmpty(file))
        {
            VideoFileName = file;
            LoadVideoMetadata();
        }
    }

    [RelayCommand]
    private async Task BrowseVsf()
    {
        if (Window == null) return;

        var storageProvider = Window.StorageProvider;
        var options = new FilePickerOpenOptions
        {
            Title = "Select VideoSubFinderWXW.exe",
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("VideoSubFinder Executable") { Patterns = new[] { "VideoSubFinderWXW.exe", "*.exe" } },
            },
        };

        var files = await storageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault()?.Path.LocalPath;
        if (!string.IsNullOrEmpty(file))
        {
            VsfPath = file;
            VsfFound = true;
            VsfStatusMessage = $"Selected: {VsfPath}";
        }
    }

    [RelayCommand]
    private void ClearFolders()
    {
        try
        {
            if (!string.IsNullOrEmpty(_currentOutputDir) && Directory.Exists(_currentOutputDir))
            {
                Directory.Delete(_currentOutputDir, true);
            }
        }
        catch
        {
            // ignore
        }

        foreach (var img in ExtractedImageItems)
        {
            img.Bitmap?.Dispose();
        }

        ExtractedImageItems.Clear();
        ExtractedImages.Clear();
        SelectedExtractedImage = null;
        HasExtractedImages = false;
        ImageBoxStatusText = "Folders cleared. Extracted images reset.";
        AppendLog("Cleared output folders.\n");
    }

    [RelayCommand]
    private async Task StartExtraction()
    {
        PauseVideo();

        if (IsRunning)
        {
            _doAbort = true;
            KillAllRunningProcesses();
            return;
        }

        if (string.IsNullOrEmpty(VideoFileName) || !File.Exists(VideoFileName))
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Error", "Vui lòng chọn file video hợp lệ trước.", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return;
        }

        if (string.IsNullOrEmpty(VsfPath) || !File.Exists(VsfPath))
        {
            if (Window != null)
            {
                var ask = await MessageBox.Show(
                    Window,
                    "Tự động tải VideoSubFinder?",
                    "Không tìm thấy VideoSubFinderWXW.exe trên máy.\nBạn có muốn tự động tải VideoSubFinder (khoảng 156 MB) về thư mục .portable\\VideoSubFinder không?",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (ask == MessageBoxResult.Yes)
                {
                    await DownloadVideoSubFinderAsync();
                    if (!VsfFound || !File.Exists(VsfPath))
                    {
                        return;
                    }
                }
                else
                {
                    return;
                }
            }
            else
            {
                return;
            }
        }

        var activeRegions = Regions.Where(r => r.IsEnabled).ToList();
        if (activeRegions.Count == 0)
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Warning", "Vui lòng bật ít nhất 1 vùng (bật checkbox) để thực hiện quét phụ đề.", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        IsRunning = true;
        SavePersistentSettings();
        _doAbort = false;
        ProgressValue = 0;
        ProgressPercentText = "0.0%";
        ProgressText = $"Khởi chạy quét song song {activeRegions.Count} vùng bằng VideoSubFinder...";
        LogText = string.Empty;

        _currentOutputDir = Path.Combine(Path.GetTempPath(), "SE_Hardsub_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_currentOutputDir);

        ExtractedImageItems.Clear();
        ExtractedImages.Clear();

        var beginSec = ParseTimeCodeToSeconds(BeginTime);
        var endSec = ParseTimeCodeToSeconds(EndTime);
        if (endSec <= 0 || (DurationSeconds > 0 && endSec > DurationSeconds))
        {
            endSec = DurationSeconds > 0 ? DurationSeconds : 100.0;
        }
        var scanDurationSec = Math.Max(1.0, endSec - beginSec);

        var totalRegions = activeRegions.Count;
        EnsureVsfGpuConfig(VsfPath, UseCuda);

        // Chuẩn bị context quét song song cho từng vùng
        var scanContexts = new List<RegionScanContext>();
        for (int i = 0; i < totalRegions; i++)
        {
            var region = activeRegions[i];
            var regionOutputDir = Path.Combine(_currentOutputDir, $"Region_{region.Id}");
            Directory.CreateDirectory(regionOutputDir);
            var regionActor = string.IsNullOrWhiteSpace(region.Actor) ? region.Name : region.Actor;

            scanContexts.Add(new RegionScanContext
            {
                Region = region,
                OutputDir = regionOutputDir,
                RegionActor = regionActor,
                MaxFoundSec = beginSec,
            });
        }

        // Tối ưu hóa số luồng CPU phân bổ cho mỗi vùng (trên máy đa nhân ví dụ 64 cores)
        var threadsPerRegion = Math.Max(2, Environment.ProcessorCount / totalRegions);

        AppendLog($"\n=======================================================\n");
        AppendLog($">>> BẮT ĐẦU QUÉT SONG SONG {totalRegions} VÙNG TRÊN CÙNG TIMELINE VIDEO\n");
        AppendLog($">>> Phân bổ luồng: {threadsPerRegion} CPU threads/vùng + Kích hoạt GPU CUDA & FFmpeg\n");
        AppendLog($"=======================================================\n\n");

        // Khởi động bộ theo dõi tiến độ tổng hợp song song thời gian thực
        var searchSw = Stopwatch.StartNew();
        StartMultiRegionProgressTracker(searchSw, beginSec, endSec, scanDurationSec, scanContexts);

        // KHỞI CHẠY TẤT CẢ CÁC VÙNG SONG SONG CÙNG MỘT LÚC!
        var scanTasks = scanContexts.Select(ctx => Task.Run(() =>
        {
            if (_doAbort) return;

            var region = ctx.Region;
            var te = Math.Clamp(1.0 - region.TopPercent, 0.0, 1.0);
            var be = Math.Clamp(1.0 - region.BottomPercent, 0.0, 1.0);
            var le = Math.Clamp(region.LeftPercent, 0.0, 1.0);
            var re = Math.Clamp(region.RightPercent, 0.0, 1.0);

            var args = new StringBuilder();
            args.Append("-c -r -ccti ");
            args.Append($"-i \"{VideoFileName}\" ");
            args.Append($"-o \"{ctx.OutputDir}\" ");
            args.Append("-ovffmpeg "); // Tăng tốc GPU Hardware Acceleration

            if (!string.IsNullOrWhiteSpace(BeginTime) && BeginTime != "00:00:00.000")
            {
                args.Append($"-s {FormatVsfTimeCode(BeginTime)} ");
            }

            if (!string.IsNullOrWhiteSpace(EndTime) && EndTime != "00:00:00.000")
            {
                args.Append($"-e {FormatVsfTimeCode(EndTime)} ");
            }

            if (UseCuda)
            {
                args.Append("-uc ");
            }

            args.Append($"-te {te.ToString("0.###", CultureInfo.InvariantCulture)} ");
            args.Append($"-be {be.ToString("0.###", CultureInfo.InvariantCulture)} ");
            args.Append($"-le {le.ToString("0.###", CultureInfo.InvariantCulture)} ");
            args.Append($"-re {re.ToString("0.###", CultureInfo.InvariantCulture)} ");
            args.Append($"-nthr {threadsPerRegion} ");
            args.Append($"-nocrthr {threadsPerRegion}");

            AppendLog($"[Vùng {region.Id}: {ctx.RegionActor}] Khởi chạy tiến trình VSF...\n");
            RunVsfProcess(VsfPath, args.ToString(), $"V{region.Id}");
            ctx.IsFinished = true;
            AppendLog($"[Vùng {region.Id}: {ctx.RegionActor}] Quét hoàn tất!\n");
        })).ToArray();

        await Task.WhenAll(scanTasks);
        StopProgressTracker();

        if (_doAbort)
        {
            IsRunning = false;
            ProgressText = "Thao tác đã bị huỷ bởi người dùng.";
            AppendLog("Quá trình quét đã dừng.\n");
            return;
        }

        ProgressText = "Đang xử lý và binarize ảnh phụ đề đa vùng song song...";
        ProgressValue = 90.0;
        ProgressPercentText = "90.0%";

        var allExtractedModels = new List<ExtractedImageModel>();
        var allOcrItems = new List<ImportImageItem>();

        // Thu thập và xử lý kết quả cho tất cả các vùng
        for (int rIdx = 0; rIdx < scanContexts.Count; rIdx++)
        {
            if (_doAbort) break;

            var ctx = scanContexts[rIdx];
            var region = ctx.Region;
            var regionOutputDir = ctx.OutputDir;
            var regionActor = ctx.RegionActor;

            var txtImagesDir = Path.Combine(regionOutputDir, "TXTImages");
            var rgbImagesDir = Path.Combine(regionOutputDir, "RGBImages");

            var candidateDir = Directory.Exists(rgbImagesDir) && Directory.EnumerateFiles(rgbImagesDir, "*.*").Any()
                ? rgbImagesDir
                : Directory.Exists(txtImagesDir) && Directory.EnumerateFiles(txtImagesDir, "*.*").Any()
                    ? txtImagesDir
                    : string.Empty;

            var loadDir = candidateDir;
            if (FilterBinarize && !string.IsNullOrEmpty(candidateDir) && Directory.Exists(candidateDir))
            {
                var cleanedDir = Path.Combine(regionOutputDir, "CleanedImages");
                Directory.CreateDirectory(cleanedDir);

                var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg", ".bmp" };
                var rawFiles = Directory.GetFiles(candidateDir)
                    .Where(f => allowedExtensions.Contains(Path.GetExtension(f)))
                    .ToList();

                var totalRaw = rawFiles.Count;
                var processedCount = 0;
                var skippedBlankCount = 0;
                Parallel.ForEach(rawFiles, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) }, rf =>
                {
                    if (_doAbort) return;
                    var res = CleanHardsubImage(rf, cleanedDir, FilterThreshold, InvertBinarizeColors, region.TextColor, ColorTolerance, UseColorFilter, FilterBlankFrames, MinTextPixelRatio);
                    if (!res.IsValid)
                    {
                        Interlocked.Increment(ref skippedBlankCount);
                    }
                    Interlocked.Increment(ref processedCount);
                });

                if (Directory.EnumerateFiles(cleanedDir, "*.*").Any())
                {
                    loadDir = cleanedDir;
                    AppendLog($"Vùng {region.Id} ({regionActor}): Đã lọc sạch nền ({rawFiles.Count} ảnh, Đã loại bỏ {skippedBlankCount} ảnh trống).\n");
                }
            }

            if (!string.IsNullOrEmpty(loadDir) && Directory.Exists(loadDir))
            {
                var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg", ".bmp" };
                var files = Directory.GetFiles(loadDir)
                    .Where(f => allowedExtensions.Contains(Path.GetExtension(f)))
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var file in files)
                {
                    try
                    {
                        var ocrItem = new ImportImageItem(file)
                        {
                            Actor = regionActor
                        };
                        allOcrItems.Add(ocrItem);

                        Bitmap? bmp = null;
                        try
                        {
                            bmp = new Bitmap(file);
                        }
                        catch
                        {
                            // ignore bitmap load error
                        }

                        var model = new ExtractedImageModel(
                            0, // Will be re-indexed after sorting
                            file,
                            bmp,
                            ocrItem.Start,
                            ocrItem.End,
                            regionActor,
                            region.Name,
                            region.Id,
                            region.Color,
                            region.TextColor);

                        allExtractedModels.Add(model);
                    }
                    catch (Exception ex)
                    {
                        Se.LogError(ex, "Lỗi đọc ảnh trích xuất: " + file);
                    }
                }

                AppendLog($"Vùng {region.Id} ({regionActor}): tìm thấy {files.Count} khung hình phụ đề.\n");
            }
        }

        if (DeduplicateFrames && allExtractedModels.Count > 1)
        {
            var beforeCount = allExtractedModels.Count;
            DeduplicateImages(allExtractedModels, allOcrItems);
            var mergedCount = beforeCount - allExtractedModels.Count;
            if (mergedCount > 0)
            {
                AppendLog($"Đã tự động gộp {mergedCount} khung hình trùng lặp theo thời gian (kéo dài duration câu thoại).\n");
            }
        }

        // Sắp xếp lại toàn bộ ảnh theo thứ tự thời gian xuất hiện (chronological order)
        allOcrItems.Sort((a, b) => a.Start.CompareTo(b.Start));
        var sortedList = allExtractedModels.OrderBy(m => m.StartTime).ToList();
        for (int i = 0; i < sortedList.Count; i++)
        {
            sortedList[i].Index = i + 1;
        }

        ExtractedImages.Clear();
        foreach (var item in allOcrItems)
        {
            ExtractedImages.Add(item);
        }

        ExtractedImageItems.Clear();
        foreach (var m in sortedList)
        {
            ExtractedImageItems.Add(m);
        }

        IsRunning = false;
        ProgressValue = 100.0;
        ProgressPercentText = "100%";

        if (ExtractedImageItems.Count > 0)
        {
            HasExtractedImages = true;
            SelectedExtractedImage = ExtractedImageItems.First();
            ProgressText = $"Hoàn tất! Tìm thấy tổng cộng {ExtractedImageItems.Count} khung hình qua {totalRegions} vùng (quét song song).";
            ImageBoxStatusText = $"Tổng cộng: {ExtractedImageItems.Count} ảnh phụ đề đã chụp qua {totalRegions} vùng.";
            AppendLog($"\nTHÀNH CÔNG: Đã trích xuất {ExtractedImageItems.Count} ảnh phụ đề qua {totalRegions} vùng song song.\n");

            if (AutoOpenOcr)
            {
                OkPressed = true;
                Window?.Close();
            }
        }
        else
        {
            HasExtractedImages = false;
            ProgressText = "Hoàn tất: Không phát hiện chữ phụ đề nào trong các vùng đã chọn.";
            ImageBoxStatusText = "Không tìm thấy phụ đề. Hãy điều chỉnh lại vị trí các vùng và thử lại.";
            AppendLog("\nCảnh báo: Không có ảnh nào được tạo ra. Vui lòng kiểm tra lại khung quét hoặc định dạng video.\n");
        }
    }

    private sealed class RegionScanContext
    {
        public HardsubRegionModel Region { get; init; } = null!;
        public string OutputDir { get; init; } = string.Empty;
        public string RegionActor { get; init; } = string.Empty;
        public double ProgressPercent { get; set; }
        public int FoundImagesCount { get; set; }
        public double MaxFoundSec { get; set; }
        public bool IsFinished { get; set; }
    }

    private bool RunVsfProcess(string exePath, string arguments, string regionTag)
    {
        Process? process = null;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            process = new Process { StartInfo = startInfo };
            lock (_processLock)
            {
                if (_doAbort) return false;
                _runningProcesses.Add(process);
            }

            process.OutputDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    AppendLog($"[{regionTag}] {e.Data}\n");
                }
            };
            process.ErrorDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    AppendLog($"[{regionTag} ERR] {e.Data}\n");
                }
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();

            return process.ExitCode == 0;
        }
        catch (Exception ex)
        {
            AppendLog($"[{regionTag}] Exception running VideoSubFinder: {ex.Message}\n");
            return false;
        }
        finally
        {
            if (process != null)
            {
                lock (_processLock)
                {
                    _runningProcesses.Remove(process);
                }
                process.Dispose();
            }
        }
    }

    private void StartMultiRegionProgressTracker(
        Stopwatch sw,
        double beginSec,
        double endSec,
        double scanDurationSec,
        List<RegionScanContext> contexts)
    {
        _logWatcherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400),
        };

        _logWatcherTimer.Tick += (sender, args) =>
        {
            try
            {
                var elapsed = sw.Elapsed;
                var totalPctSum = 0.0;
                var regionSummaries = new List<string>();

                foreach (var ctx in contexts)
                {
                    if (ctx.IsFinished)
                    {
                        totalPctSum += 100.0;
                        regionSummaries.Add($"V{ctx.Region.Id}: {ctx.FoundImagesCount} ảnh");
                        continue;
                    }

                    var rgbDir = Path.Combine(ctx.OutputDir, "RGBImages");
                    var foundCount = 0;
                    var maxFoundSec = ctx.MaxFoundSec;

                    if (Directory.Exists(rgbDir))
                    {
                        try
                        {
                            var files = Directory.GetFiles(rgbDir);
                            foundCount = files.Length;
                            ctx.FoundImagesCount = foundCount;

                            foreach (var f in files)
                            {
                                var name = Path.GetFileNameWithoutExtension(f);
                                var parts = name.Split("__");
                                if (parts.Length > 0)
                                {
                                    var timeTokens = parts[0].Split('_');
                                    if (timeTokens.Length >= 4 &&
                                        int.TryParse(timeTokens[0], out var h) &&
                                        int.TryParse(timeTokens[1], out var m) &&
                                        int.TryParse(timeTokens[2], out var s) &&
                                        int.TryParse(timeTokens[3], out var ms))
                                    {
                                        var tSec = h * 3600 + m * 60 + s + ms / 1000.0;
                                        if (tSec > maxFoundSec)
                                        {
                                            maxFoundSec = tSec;
                                        }
                                    }
                                }
                            }
                            ctx.MaxFoundSec = maxFoundSec;
                        }
                        catch
                        {
                            // ignore directory read error
                        }
                    }

                    double pctFromTime = 0.0;
                    if (scanDurationSec > 0 && maxFoundSec > beginSec)
                    {
                        pctFromTime = Math.Clamp((maxFoundSec - beginSec) / scanDurationSec * 100.0, 0, 99.0);
                    }

                    double estimatedSec = beginSec + elapsed.TotalSeconds * 2.5;
                    double pctEstimated = Math.Clamp((estimatedSec - beginSec) / scanDurationSec * 100.0, 0, 95.0);

                    double regionPct = Math.Max(pctFromTime, pctEstimated);
                    ctx.ProgressPercent = Math.Clamp(regionPct, 0, 99.0);
                    totalPctSum += ctx.ProgressPercent;

                    var curSec = Math.Min(endSec, Math.Max(beginSec, Math.Max(maxFoundSec, estimatedSec)));
                    var curTs = TimeSpan.FromSeconds(curSec);

                    regionSummaries.Add($"V{ctx.Region.Id}: {ctx.FoundImagesCount} ảnh ({curTs:mm\\:ss})");
                }

                double overallProgress = totalPctSum / Math.Max(1, contexts.Count);
                overallProgress = Math.Clamp(overallProgress * 0.90, 0, 90.0);

                ProgressValue = overallProgress;
                ProgressPercentText = $"{ProgressValue:0.0}%";

                var summaryText = string.Join(" | ", regionSummaries);
                ProgressText = $"[Quét song song {contexts.Count} vùng] {ProgressPercentText} | {summaryText}";
            }
            catch
            {
                // ignore
            }
        };
        _logWatcherTimer.Start();
    }

    private void StopProgressTracker()
    {
        _logWatcherTimer?.Stop();
        _logWatcherTimer = null;
    }

    private void ParseVsfProgress(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;

        if (line.Contains("%"))
        {
            var parts = line.Split('%');
            for (var i = 0; i < parts.Length - 1; i++)
            {
                var token = parts[i].Trim().Split(' ', '\t', ':').LastOrDefault();
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        var clamped = Math.Clamp(pct, 0, 99.0);
                        if (clamped > ProgressValue)
                        {
                            ProgressValue = clamped;
                            ProgressPercentText = $"{ProgressValue:0.0}%";
                        }
                    });
                    break;
                }
            }
        }
    }

    private void AppendLog(string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (LogText.Length > 20000)
            {
                LogText = LogText.Substring(LogText.Length - 10000);
            }
            LogText += text;
        });
    }

    [RelayCommand]
    private void Ok()
    {
        PauseVideo();
        OkPressed = true;
        Window?.Close();
    }

    private static double ParseTimeCodeToSeconds(string timeCode)
    {
        if (string.IsNullOrWhiteSpace(timeCode)) return 0;
        var formatted = FormatVsfTimeCode(timeCode);
        var parts = formatted.Split(':');
        if (parts.Length == 4 &&
            int.TryParse(parts[0], out var h) &&
            int.TryParse(parts[1], out var m) &&
            int.TryParse(parts[2], out var s) &&
            int.TryParse(parts[3], out var ms))
        {
            return h * 3600.0 + m * 60.0 + s + ms / 1000.0;
        }
        return 0;
    }

    public static string FormatVsfTimeCode(string timeCode)
    {
        if (string.IsNullOrWhiteSpace(timeCode))
        {
            return "00:00:00:000";
        }

        var matches = Regex.Matches(timeCode, @"\d+");
        if (matches.Count == 0)
        {
            return "00:00:00:000";
        }

        int hour = 0;
        int min = 0;
        int sec = 0;
        int ms = 0;

        // Chuẩn hóa token: xử lý khi người dùng gõ dính 4 chữ số ở phút/giây (ví dụ "00:0020.000" -> ["00", "0020", "000"])
        var tokens = new List<string>();
        foreach (Match m in matches)
        {
            var val = m.Value;
            if (val.Length == 4 && tokens.Count == 1 && int.TryParse(val, out var num) && num < 6060)
            {
                tokens.Add(val.Substring(0, 2));
                tokens.Add(val.Substring(2, 2));
            }
            else
            {
                tokens.Add(val);
            }
        }

        if (tokens.Count >= 4)
        {
            int.TryParse(tokens[0], out hour);
            int.TryParse(tokens[1], out min);
            int.TryParse(tokens[2], out sec);
            var msStr = tokens[3];
            if (msStr.Length == 1) msStr += "00";
            else if (msStr.Length == 2) msStr += "0";
            else if (msStr.Length > 3) msStr = msStr.Substring(0, 3);
            int.TryParse(msStr, out ms);
        }
        else if (tokens.Count == 3)
        {
            if (tokens[2].Length == 3)
            {
                int.TryParse(tokens[0], out min);
                int.TryParse(tokens[1], out sec);
                int.TryParse(tokens[2], out ms);
            }
            else
            {
                int.TryParse(tokens[0], out hour);
                int.TryParse(tokens[1], out min);
                int.TryParse(tokens[2], out sec);
                ms = 0;
            }
        }
        else if (tokens.Count == 2)
        {
            int.TryParse(tokens[0], out min);
            int.TryParse(tokens[1], out sec);
        }
        else if (tokens.Count == 1)
        {
            if (int.TryParse(tokens[0], out var totalSeconds))
            {
                var ts = TimeSpan.FromSeconds(totalSeconds);
                return $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}:{ts.Milliseconds:000}";
            }
        }

        // Chuẩn hóa tràn số (overflow normalization)
        if (ms >= 1000)
        {
            sec += ms / 1000;
            ms %= 1000;
        }
        if (sec >= 60)
        {
            min += sec / 60;
            sec %= 60;
        }
        if (min >= 60)
        {
            hour += min / 60;
            min %= 60;
        }

        return $"{hour:00}:{min:00}:{sec:00}:{ms:000}";
    }

    private static void EnsureVsfGpuConfig(string vsfExePath, bool useCuda)
    {
        try
        {
            if (string.IsNullOrEmpty(vsfExePath) || !File.Exists(vsfExePath))
            {
                return;
            }

            var dir = Path.GetDirectoryName(vsfExePath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return;
            }

            var cfgFiles = Directory.GetFiles(dir, "general.cfg", SearchOption.AllDirectories);
            foreach (var cfg in cfgFiles)
            {
                try
                {
                    var lines = File.ReadAllLines(cfg);
                    var modified = false;
                    for (int i = 0; i < lines.Length; i++)
                    {
                        var line = lines[i].Trim();
                        if (line.StartsWith("use_cuda_gpu", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = useCuda ? "use_cuda_gpu = 1" : "use_cuda_gpu = 0";
                            modified = true;
                        }
                        else if (line.StartsWith("use_ocl", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "use_ocl = 1";
                            modified = true;
                        }
                        else if (line.StartsWith("hw_device", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = useCuda ? "hw_device = cuda" : "hw_device = cpu";
                            modified = true;
                        }
                        else if (line.StartsWith("threads", StringComparison.OrdinalIgnoreCase) && !line.StartsWith("ocr_threads", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "threads = -1";
                            modified = true;
                        }
                        else if (line.StartsWith("ocr_threads", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "ocr_threads = -1";
                            modified = true;
                        }
                        else if (line.StartsWith("cuda_kmeans_initial_loop_iterations", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "cuda_kmeans_initial_loop_iterations = 10";
                            modified = true;
                        }
                        else if (line.StartsWith("cuda_kmeans_loop_iterations", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "cuda_kmeans_loop_iterations = 15";
                            modified = true;
                        }
                        else if (line.StartsWith("cpu_kmeans_initial_loop_iterations", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "cpu_kmeans_initial_loop_iterations = 10";
                            modified = true;
                        }
                        else if (line.StartsWith("cpu_kmeans_loop_iterations", StringComparison.OrdinalIgnoreCase))
                        {
                            lines[i] = "cpu_kmeans_loop_iterations = 15";
                            modified = true;
                        }
                    }

                    if (modified)
                    {
                        File.WriteAllLines(cfg, lines);
                    }
                }
                catch
                {
                    // ignore
                }
            }
        }
        catch
        {
            // ignore
        }
    }

    private static (bool IsValid, string SavedPath, int TextPixelCount, double Ratio) CleanHardsubImage(
        string inputPath,
        string outputDir,
        int threshold,
        bool invert,
        Color targetColor,
        int colorTolerance,
        bool useColorFilter,
        bool filterBlank,
        double minRatio)
    {
        try
        {
            using var origBmp = SKBitmap.Decode(inputPath);
            if (origBmp == null)
            {
                return (false, inputPath, 0, 0);
            }

            var w = origBmp.Width;
            var h = origBmp.Height;
            var totalPixels = w * h;
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var cleanedBmp = new SKBitmap(info);

            var srcPixels = origBmp.Pixels;
            var dstPixels = new SKColor[totalPixels];

            var textColor = invert ? new SKColor(0, 0, 0, 255) : new SKColor(255, 255, 255, 255);
            var bgColor = invert ? new SKColor(255, 255, 255, 255) : new SKColor(0, 0, 0, 255);

            var isPureWhiteTarget = targetColor.R >= 240 && targetColor.G >= 240 && targetColor.B >= 240;
            var tr = targetColor.R;
            var tg = targetColor.G;
            var tb = targetColor.B;

            var textPixelCount = 0;

            Parallel.For(0, srcPixels.Length, i =>
            {
                var c = srcPixels[i];
                bool isText;

                if (useColorFilter || !isPureWhiteTarget)
                {
                    var dr = c.Red - tr;
                    var dg = c.Green - tg;
                    var db = c.Blue - tb;
                    var dist = Math.Sqrt(dr * dr + dg * dg + db * db);
                    isText = dist <= colorTolerance;
                }
                else
                {
                    var lum = (int)(0.2126 * c.Red + 0.7152 * c.Green + 0.0722 * c.Blue);
                    var maxBright = Math.Max(c.Red, Math.Max(c.Green, c.Blue));
                    isText = lum >= threshold || maxBright >= Math.Min(255, threshold + 25);
                }

                if (isText)
                {
                    dstPixels[i] = textColor;
                    Interlocked.Increment(ref textPixelCount);
                }
                else
                {
                    dstPixels[i] = bgColor;
                }
            });

            var ratio = (double)textPixelCount / Math.Max(1, totalPixels);

            if (filterBlank)
            {
                if (textPixelCount < 20 || ratio < minRatio || ratio > 0.85)
                {
                    return (false, string.Empty, textPixelCount, ratio);
                }
            }

            cleanedBmp.Pixels = dstPixels;

            var outName = Path.GetFileNameWithoutExtension(inputPath) + ".png";
            var outPath = Path.Combine(outputDir, outName);
            using var img = SKImage.FromBitmap(cleanedBmp);
            using var data = img.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.OpenWrite(outPath);
            data.SaveTo(fs);

            return (true, outPath, textPixelCount, ratio);
        }
        catch
        {
            return (false, inputPath, 0, 0);
        }
    }

    private static void DeduplicateImages(List<ExtractedImageModel> models, List<ImportImageItem> ocrItems)
    {
        if (models.Count < 2) return;

        var regionIds = models.Select(m => m.RegionId).Distinct().ToList();
        var toRemoveModels = new HashSet<ExtractedImageModel>();
        var toRemoveOcr = new HashSet<ImportImageItem>();

        foreach (var rId in regionIds)
        {
            var regionModels = models.Where(m => m.RegionId == rId).OrderBy(m => m.StartTime).ToList();
            for (int i = 0; i < regionModels.Count - 1; i++)
            {
                var cur = regionModels[i];
                var next = regionModels[i + 1];

                if ((next.StartTime - cur.EndTime).TotalSeconds <= 1.2 || (next.StartTime - cur.StartTime).TotalSeconds <= 2.0)
                {
                    if (AreImagesSimilar(cur.FilePath, next.FilePath))
                    {
                        cur.EndTime = next.EndTime > cur.EndTime ? next.EndTime : cur.EndTime;
                        cur.TimeString = $"{cur.StartTime:hh\\:mm\\:ss\\.fff} \u2192 {cur.EndTime:hh\\:mm\\:ss\\.fff}";
                        cur.DurationString = $"{(cur.EndTime - cur.StartTime).TotalSeconds:0.00}s";

                        var curOcr = ocrItems.FirstOrDefault(o => o.FileName == cur.FilePath);
                        if (curOcr != null)
                        {
                            curOcr.End = cur.EndTime;
                            curOcr.Duration = cur.EndTime - cur.StartTime;
                        }

                        toRemoveModels.Add(next);
                        var nextOcr = ocrItems.FirstOrDefault(o => o.FileName == next.FilePath);
                        if (nextOcr != null) toRemoveOcr.Add(nextOcr);

                        i++;
                    }
                }
            }
        }

        foreach (var m in toRemoveModels) models.Remove(m);
        foreach (var o in toRemoveOcr) ocrItems.Remove(o);
    }

    private static bool AreImagesSimilar(string path1, string path2)
    {
        try
        {
            if (!File.Exists(path1) || !File.Exists(path2)) return false;
            using var bmp1 = SKBitmap.Decode(path1);
            using var bmp2 = SKBitmap.Decode(path2);
            if (bmp1 == null || bmp2 == null) return false;
            if (bmp1.Width != bmp2.Width || bmp1.Height != bmp2.Height) return false;

            var px1 = bmp1.Pixels;
            var px2 = bmp2.Pixels;
            var total = px1.Length;
            if (total == 0) return false;

            var diff = 0;
            for (int i = 0; i < total; i++)
            {
                if (px1[i] != px2[i])
                {
                    diff++;
                }
            }

            return ((double)diff / total) < 0.10;
        }
        catch
        {
            return false;
        }
    }

    [RelayCommand]
    public void StartEyedropper(HardsubRegionModel? region = null)
    {
        ActiveEyedropperRegion = region ?? SelectedRegion;
        if (ActiveEyedropperRegion != null)
        {
            IsEyedropperActive = true;
            ProgressText = $"🎯 Chế độ hút màu: Hãy nhấp chuột vào chữ trên video để lấy màu chính xác cho {ActiveEyedropperRegion.Name} ({ActiveEyedropperRegion.Actor})!";
        }
    }

    public void OnEyedropperClicked(double px, double py)
    {
        if (ActiveEyedropperRegion != null && _currentFrameSkBitmap != null)
        {
            var x = (int)Math.Clamp(Math.Floor(px * _currentFrameSkBitmap.Width), 0, _currentFrameSkBitmap.Width - 1);
            var y = (int)Math.Clamp(Math.Floor(py * _currentFrameSkBitmap.Height), 0, _currentFrameSkBitmap.Height - 1);
            var pixel = _currentFrameSkBitmap.GetPixel(x, y);
            var pickedColor = Color.FromRgb(pixel.Red, pixel.Green, pixel.Blue);
            ActiveEyedropperRegion.TextColor = pickedColor;
            ActiveEyedropperRegion.TextColorHex = $"#{pickedColor.R:X2}{pickedColor.G:X2}{pickedColor.B:X2}";
            ProgressText = $"✓ Đã hút màu #{pickedColor.R:X2}{pickedColor.G:X2}{pickedColor.B:X2} cho {ActiveEyedropperRegion.Name}!";
        }
        IsEyedropperActive = false;
        ActiveEyedropperRegion = null;
    }

    [RelayCommand]
    public void DeleteSelectedImage()
    {
        if (SelectedExtractedImage == null) return;
        var toRemove = SelectedExtractedImage;
        ExtractedImageItems.Remove(toRemove);
        var ocrItem = ExtractedImages.FirstOrDefault(i => i.FileName == toRemove.FilePath);
        if (ocrItem != null)
        {
            ExtractedImages.Remove(ocrItem);
        }

        for (int i = 0; i < ExtractedImageItems.Count; i++)
        {
            ExtractedImageItems[i].Index = i + 1;
        }

        HasExtractedImages = ExtractedImageItems.Count > 0;
        ImageBoxStatusText = HasExtractedImages
            ? $"Tổng cộng: {ExtractedImageItems.Count} ảnh phụ đề."
            : "Đã xóa hết ảnh.";
    }

    [RelayCommand]
    public void RemoveSuspectedBlankImages()
    {
        if (ExtractedImageItems.Count == 0) return;
        var toRemove = new List<ExtractedImageModel>();
        foreach (var item in ExtractedImageItems)
        {
            if (File.Exists(item.FilePath))
            {
                using var bmp = SKBitmap.Decode(item.FilePath);
                if (bmp != null)
                {
                    var total = bmp.Width * bmp.Height;
                    var textPixels = 0;
                    var px = bmp.Pixels;
                    for (int i = 0; i < px.Length; i++)
                    {
                        var c = px[i];
                        if (c.Red > 200 && c.Green > 200 && c.Blue > 200) textPixels++;
                    }
                    var ratio = (double)textPixels / Math.Max(1, total);
                    if (textPixels < 25 || ratio < 0.002 || ratio > 0.85)
                    {
                        toRemove.Add(item);
                    }
                }
            }
        }

        foreach (var item in toRemove)
        {
            ExtractedImageItems.Remove(item);
            var ocrItem = ExtractedImages.FirstOrDefault(i => i.FileName == item.FilePath);
            if (ocrItem != null) ExtractedImages.Remove(ocrItem);
        }

        for (int i = 0; i < ExtractedImageItems.Count; i++)
        {
            ExtractedImageItems[i].Index = i + 1;
        }

        HasExtractedImages = ExtractedImageItems.Count > 0;
        ProgressText = $"Đã lọc và loại bỏ {toRemove.Count} ảnh trống nghi ngờ.";
        ImageBoxStatusText = $"Còn lại: {ExtractedImageItems.Count} ảnh phụ đề.";
    }

    [RelayCommand]
    public void LoopPlaySelectedImage()
    {
        if (SelectedExtractedImage == null) return;
        PreviewPositionSeconds = Math.Max(0, SelectedExtractedImage.StartTime.TotalSeconds);
        PlayVideo();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.0) };
        timer.Tick += (s, e) =>
        {
            timer.Stop();
            PauseVideo();
        };
        timer.Start();
    }

    public void LoadPersistentSettings()
    {
        try
        {
            var s = HardsubExtractorSettings.Load();
            if (!string.IsNullOrEmpty(s.VsfPath) && File.Exists(s.VsfPath))
            {
                VsfPath = s.VsfPath;
            }
            UseCuda = s.UseCuda;
            AutoOpenOcr = s.AutoOpenOcr;
            FilterBinarize = s.FilterBinarize;
            FilterThreshold = s.FilterThreshold;
            InvertBinarizeColors = s.InvertBinarizeColors;
            FilterBlankFrames = s.FilterBlankFrames;
            MinTextPixelRatio = s.MinTextPixelRatio > 0 ? s.MinTextPixelRatio : 0.0015;
            DeduplicateFrames = s.DeduplicateFrames;
            ColorTolerance = s.ColorTolerance > 0 ? s.ColorTolerance : 55;
            UseColorFilter = s.UseColorFilter;

            if (s.Regions.Count > 0)
            {
                foreach (var rDto in s.Regions)
                {
                    var region = Regions.FirstOrDefault(r => r.Id == rDto.Id);
                    if (region != null)
                    {
                        region.IsEnabled = rDto.IsEnabled;
                        if (!string.IsNullOrWhiteSpace(rDto.Actor)) region.Actor = rDto.Actor;
                        region.TopPercent = rDto.TopPercent;
                        region.BottomPercent = rDto.BottomPercent;
                        region.LeftPercent = rDto.LeftPercent;
                        region.RightPercent = rDto.RightPercent;
                        region.SetTextColorFromHex(rDto.TextColorHex);
                    }
                }
                if (SelectedRegion != null)
                {
                    SyncSlidersWithSelectedRegion();
                }
            }
        }
        catch (Exception ex)
        {
            Se.LogError(ex, "Lỗi nạp cấu hình HardsubExtractor");
        }
    }

    public void SavePersistentSettings()
    {
        try
        {
            var s = new HardsubSettingsDto
            {
                VsfPath = VsfPath,
                UseCuda = UseCuda,
                AutoOpenOcr = AutoOpenOcr,
                FilterBinarize = FilterBinarize,
                FilterThreshold = FilterThreshold,
                InvertBinarizeColors = InvertBinarizeColors,
                FilterBlankFrames = FilterBlankFrames,
                MinTextPixelRatio = MinTextPixelRatio,
                DeduplicateFrames = DeduplicateFrames,
                ColorTolerance = ColorTolerance,
                UseColorFilter = UseColorFilter,
                Regions = Regions.Select(r => new RegionSettingsDto
                {
                    Id = r.Id,
                    Name = r.Name,
                    IsEnabled = r.IsEnabled,
                    Actor = r.Actor,
                    TopPercent = r.TopPercent,
                    BottomPercent = r.BottomPercent,
                    LeftPercent = r.LeftPercent,
                    RightPercent = r.RightPercent,
                    TextColorHex = r.TextColorHex,
                }).ToList(),
            };
            HardsubExtractorSettings.Save(s);
        }
        catch (Exception ex)
        {
            Se.LogError(ex, "Lỗi lưu cấu hình HardsubExtractor");
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        PauseVideo();
        SavePersistentSettings();
        if (IsRunning)
        {
            _doAbort = true;
            KillAllRunningProcesses();
        }
        Window?.Close();
    }
}
