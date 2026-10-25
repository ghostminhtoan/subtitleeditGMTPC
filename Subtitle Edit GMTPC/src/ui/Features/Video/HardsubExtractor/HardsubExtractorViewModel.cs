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
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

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

    // 4 Crop Bars (2 Horizontal, 2 Vertical)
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

    // Hardware & threading options
    [ObservableProperty] private bool _useCuda = true;
    [ObservableProperty] private int _numThreads = 4;
    [ObservableProperty] private int _numOcrThreads = 4;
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

    private Process? _vsfProcess;
    private bool _doAbort;
    private string _currentOutputDir = string.Empty;
    private DispatcherTimer? _logWatcherTimer;
    private DispatcherTimer? _previewThrottleTimer;
    private bool _previewLoading;
    private bool _previewQueued;

    public HardsubExtractorViewModel()
    {
        _previewThrottleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200),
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

            // 3. Fallbacks
            candidates.Add(@"C:\Program Files\VideoSubFinder\VideoSubFinderWXW.exe");
            candidates.Add(@"C:\Program Files (x86)\VideoSubFinder\VideoSubFinderWXW.exe");
            candidates.Add(@"T:\HDD T\Program files\video sub finder\VideoSubFinderWXW.exe");
            candidates.Add(@"T:\[HDD T]\Program files\video sub finder\VideoSubFinderWXW.exe");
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
        VsfStatusMessage = "VideoSubFinderWXW.exe not found automatically. Please browse.";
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

    partial void OnTopLinePercentChanged(double value) => UpdateScanAreaInfo();
    partial void OnBottomLinePercentChanged(double value) => UpdateScanAreaInfo();
    partial void OnLeftLinePercentChanged(double value) => UpdateScanAreaInfo();
    partial void OnRightLinePercentChanged(double value) => UpdateScanAreaInfo();

    private void UpdateScanAreaInfo()
    {
        var top = Math.Round(TopLinePercent * 100, 1);
        var bottom = Math.Round(BottomLinePercent * 100, 1);
        var left = Math.Round(LeftLinePercent * 100, 1);
        var right = Math.Round(RightLinePercent * 100, 1);
        ScanAreaInfoText = $"Vertical: {top}% \u2192 {bottom}% | Horizontal: {left}% \u2192 {right}%";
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
                    Dispatcher.UIThread.Post(() =>
                    {
                        var old = PreviewBitmap;
                        PreviewBitmap = bitmap;
                        old?.Dispose();
                    });

                    try
                    {
                        File.Delete(framePath);
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }
            catch (Exception ex)
            {
                Se.LogError(ex, "HardsubExtractor: failed to grab screenshot frame");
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
        TopLinePercent = 0.00;
        BottomLinePercent = 1.00;
        LeftLinePercent = 0.00;
        RightLinePercent = 1.00;
    }

    [RelayCommand]
    private async Task BrowseVideo()
    {
        if (Window == null) return;
        var files = await NativePickers.OpenFilePickerAsync(Window, new FilePickerOpenOptions
        {
            Title = "Select Video File",
            AllowMultiple = false,
        });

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
        var files = await NativePickers.OpenFilePickerAsync(Window, new FilePickerOpenOptions
        {
            Title = "Select VideoSubFinderWXW.exe",
            AllowMultiple = false,
        });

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
        if (IsRunning)
        {
            _doAbort = true;
            try { _vsfProcess?.Kill(true); } catch { /* ignore */ }
            return;
        }

        if (string.IsNullOrEmpty(VideoFileName) || !File.Exists(VideoFileName))
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Error", "Please select a valid video file first.", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return;
        }

        if (string.IsNullOrEmpty(VsfPath) || !File.Exists(VsfPath))
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Error", "VideoSubFinderWXW.exe was not found. Please browse to its path.", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return;
        }

        IsRunning = true;
        _doAbort = false;
        ProgressValue = 0;
        ProgressText = "Preparing VideoSubFinder extraction...";
        LogText = string.Empty;

        _currentOutputDir = Path.Combine(Path.GetTempPath(), "SE_Hardsub_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_currentOutputDir);

        var args = new StringBuilder();
        args.Append("-c -r -ccti ");
        args.Append($"-i \"{VideoFileName}\" ");
        args.Append($"-o \"{_currentOutputDir}\" ");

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

        // Convert the 4 bars to VideoSubFinder CLI parameters
        // te = 1 - TopLinePercent
        // be = 1 - BottomLinePercent
        // le = LeftLinePercent
        // re = RightLinePercent
        var te = Math.Clamp(1.0 - TopLinePercent, 0.0, 1.0);
        var be = Math.Clamp(1.0 - BottomLinePercent, 0.0, 1.0);
        var le = Math.Clamp(LeftLinePercent, 0.0, 1.0);
        var re = Math.Clamp(RightLinePercent, 0.0, 1.0);

        args.Append($"-te {te.ToString("0.###", CultureInfo.InvariantCulture)} ");
        args.Append($"-be {be.ToString("0.###", CultureInfo.InvariantCulture)} ");
        args.Append($"-le {le.ToString("0.###", CultureInfo.InvariantCulture)} ");
        args.Append($"-re {re.ToString("0.###", CultureInfo.InvariantCulture)} ");

        args.Append($"-nthr {NumThreads} ");
        args.Append($"-nocrthr {NumOcrThreads}");

        AppendLog($"Executing VideoSubFinder:\n{VsfPath} {args}\n\n");
        ProgressText = "Detecting hardsub frames...";
        ProgressValue = 0;
        ProgressPercentText = "0.0%";

        var beginSec = ParseTimeCodeToSeconds(BeginTime);
        var endSec = ParseTimeCodeToSeconds(EndTime);
        if (endSec <= 0 || (DurationSeconds > 0 && endSec > DurationSeconds))
        {
            endSec = DurationSeconds > 0 ? DurationSeconds : 100.0;
        }
        var scanDurationSec = Math.Max(1.0, endSec - beginSec);

        var searchSw = Stopwatch.StartNew();
        StartProgressTracker(searchSw, beginSec, endSec, scanDurationSec);
        var success = await Task.Run(() => RunVsfProcess(VsfPath, args.ToString()));
        StopProgressTracker();

        if (_doAbort)
        {
            IsRunning = false;
            ProgressText = "Operation cancelled by user.";
            AppendLog("Process was aborted.\n");
            return;
        }

        ProgressText = "Loading extracted subtitle images into Image Box...";
        AppendLog("\nScanning output folders for generated images...\n");

        var txtImagesDir = Path.Combine(_currentOutputDir, "TXTImages");
        var rgbImagesDir = Path.Combine(_currentOutputDir, "RGBImages");

        // Prefer RGBImages as base source for binarization, otherwise fallback to TXTImages
        var candidateDir = Directory.Exists(rgbImagesDir) && Directory.EnumerateFiles(rgbImagesDir, "*.*").Any()
            ? rgbImagesDir
            : Directory.Exists(txtImagesDir) && Directory.EnumerateFiles(txtImagesDir, "*.*").Any()
                ? txtImagesDir
                : string.Empty;

        ExtractedImageItems.Clear();
        ExtractedImages.Clear();

        var loadDir = candidateDir;
        if (FilterBinarize && !string.IsNullOrEmpty(candidateDir) && Directory.Exists(candidateDir))
        {
            ProgressText = "Cleaning & binarizing subtitle images...";
            var cleanedDir = Path.Combine(_currentOutputDir, "CleanedImages");
            Directory.CreateDirectory(cleanedDir);

            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg", ".bmp" };
            var rawFiles = Directory.GetFiles(candidateDir)
                .Where(f => allowedExtensions.Contains(Path.GetExtension(f)))
                .ToList();

            var totalRaw = rawFiles.Count;
            for (int i = 0; i < totalRaw; i++)
            {
                var rf = rawFiles[i];
                CleanHardsubImage(rf, cleanedDir, FilterThreshold, InvertBinarizeColors);

                var binarizePct = 95.0 + ((i + 1.0) / Math.Max(1, totalRaw)) * 4.9;
                ProgressValue = Math.Clamp(binarizePct, 0, 99.9);
                ProgressPercentText = $"{ProgressValue:0.0}%";
                ProgressText = $"Cleaning & binarizing frame {i + 1}/{totalRaw} ({ProgressPercentText})...";
            }

            if (Directory.EnumerateFiles(cleanedDir, "*.*").Any())
            {
                loadDir = cleanedDir;
                AppendLog($"Applied binarization & background cleaning filter on {rawFiles.Count} frames (Threshold: {FilterThreshold}).\n");
            }
        }

        if (!string.IsNullOrEmpty(loadDir) && Directory.Exists(loadDir))
        {
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg", ".bmp" };
            var files = Directory.GetFiles(loadDir)
                .Where(f => allowedExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();

            var count = 0;
            foreach (var file in files)
            {
                try
                {
                    count++;
                    var ocrItem = new ImportImageItem(file);
                    ExtractedImages.Add(ocrItem);

                    Bitmap? bmp = null;
                    try
                    {
                        bmp = new Bitmap(file);
                    }
                    catch
                    {
                        // ignore bitmap load error
                    }

                    var model = new ExtractedImageModel(count, file, bmp, ocrItem.Start, ocrItem.End);
                    ExtractedImageItems.Add(model);
                }
                catch (Exception ex)
                {
                    Se.LogError(ex, "Error loading extracted image: " + file);
                }
            }
        }

        IsRunning = false;
        ProgressValue = 100;

        if (ExtractedImageItems.Count > 0)
        {
            HasExtractedImages = true;
            SelectedExtractedImage = ExtractedImageItems.First();
            ProgressValue = 100.0;
            ProgressPercentText = "100%";
            ProgressText = $"Finished! Found {ExtractedImageItems.Count} subtitle frames.";
            ImageBoxStatusText = $"Total: {ExtractedImageItems.Count} subtitle images captured.";
            AppendLog($"\nSUCCESS: Found and loaded {ExtractedImageItems.Count} subtitle images.\n");

            if (AutoOpenOcr)
            {
                OkPressed = true;
                Window?.Close();
            }
        }
        else
        {
            HasExtractedImages = false;
            ProgressText = "Finished: No subtitle text detected in the selected area.";
            ImageBoxStatusText = "No subtitle text detected. Adjust the 4 guide lines and try again.";
            AppendLog("\nWarning: No images were generated. Check the crop boundaries or video format.\n");
        }
    }

    private bool RunVsfProcess(string exePath, string arguments)
    {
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

            _vsfProcess = new Process { StartInfo = startInfo };
            _vsfProcess.OutputDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    AppendLog(e.Data + "\n");
                    ParseVsfProgress(e.Data);
                }
            };
            _vsfProcess.ErrorDataReceived += (s, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    AppendLog("[ERR] " + e.Data + "\n");
                }
            };

            _vsfProcess.Start();
            _vsfProcess.BeginOutputReadLine();
            _vsfProcess.BeginErrorReadLine();
            _vsfProcess.WaitForExit();

            return _vsfProcess.ExitCode == 0;
        }
        catch (Exception ex)
        {
            AppendLog("Exception running VideoSubFinder: " + ex.Message + "\n");
            return false;
        }
        finally
        {
            _vsfProcess = null;
        }
    }

    private static double ParseTimeCodeToSeconds(string timeCode)
    {
        if (string.IsNullOrWhiteSpace(timeCode)) return 0;
        var parts = timeCode.Trim().Split(new[] { ':', '.', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var h) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var m) &&
            double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) &&
            double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
        {
            return h * 3600 + m * 60 + s + ms / 1000.0;
        }
        if (parts.Length == 3 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var h2) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var m2) &&
            double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var s2))
        {
            return h2 * 3600 + m2 * 60 + s2;
        }
        return 0;
    }

    private void StartProgressTracker(Stopwatch sw, double beginSec, double endSec, double scanDurationSec)
    {
        _logWatcherTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _logWatcherTimer.Tick += (sender, args) =>
        {
            try
            {
                var elapsed = sw.Elapsed;
                var rgbDir = Path.Combine(_currentOutputDir, "RGBImages");
                var foundCount = 0;
                var maxFoundSec = beginSec;

                if (Directory.Exists(rgbDir))
                {
                    try
                    {
                        var files = Directory.GetFiles(rgbDir);
                        foundCount = files.Length;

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
                    }
                    catch
                    {
                        // ignore directory read error
                    }
                }

                // Progress calculated from actual detected subtitle timecode
                double pctFromTime = 0.0;
                if (scanDurationSec > 0 && maxFoundSec > beginSec)
                {
                    pctFromTime = Math.Clamp((maxFoundSec - beginSec) / scanDurationSec * 100.0, 0, 99.0);
                }

                // Smooth interpolation based on scanning speed (~2.5x real-time)
                double estimatedSec = beginSec + elapsed.TotalSeconds * 2.5;
                double pctEstimated = Math.Clamp((estimatedSec - beginSec) / scanDurationSec * 100.0, 0, 95.0);

                double currentPct = Math.Max(pctFromTime, Math.Max(ProgressValue, pctEstimated));
                currentPct = Math.Clamp(currentPct, 0, 99.0);

                ProgressValue = currentPct;
                ProgressPercentText = $"{ProgressValue:0.0}%";

                var curSec = Math.Min(endSec, Math.Max(beginSec, Math.Max(maxFoundSec, estimatedSec)));
                var curTs = TimeSpan.FromSeconds(curSec);
                var endTs = TimeSpan.FromSeconds(endSec);

                ProgressText = $"Detecting hardsub... {currentPct:0.0}% ({curTs:mm\\:ss} / {endTs:mm\\:ss}) | Found {foundCount} frames | Elapsed: {elapsed:mm\\:ss}";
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
        OkPressed = true;
        Window?.Close();
    }

    private static string FormatVsfTimeCode(string timeCode)
    {
        if (string.IsNullOrWhiteSpace(timeCode))
        {
            return string.Empty;
        }

        var parts = timeCode.Trim().Split(new[] { ':', '.', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 4 &&
            int.TryParse(parts[0], out var h) &&
            int.TryParse(parts[1], out var m) &&
            int.TryParse(parts[2], out var s) &&
            int.TryParse(parts[3], out var ms))
        {
            return $"{h:00}:{m:00}:{s:00}:{ms:000}";
        }

        return timeCode.Trim().Replace('.', ':').Replace(',', ':');
    }

    private static string CleanHardsubImage(string inputPath, string outputDir, int threshold, bool invert)
    {
        try
        {
            using var origBmp = SKBitmap.Decode(inputPath);
            if (origBmp == null)
            {
                return inputPath;
            }

            var w = origBmp.Width;
            var h = origBmp.Height;
            var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using var cleanedBmp = new SKBitmap(info);

            var srcPixels = origBmp.Pixels;
            var dstPixels = new SKColor[w * h];

            var textColor = invert ? new SKColor(0, 0, 0, 255) : new SKColor(255, 255, 255, 255);
            var bgColor = invert ? new SKColor(255, 255, 255, 255) : new SKColor(0, 0, 0, 255);

            for (int i = 0; i < srcPixels.Length; i++)
            {
                var c = srcPixels[i];
                var lum = (int)(0.2126 * c.Red + 0.7152 * c.Green + 0.0722 * c.Blue);
                var maxBright = Math.Max(c.Red, Math.Max(c.Green, c.Blue));

                var isText = lum >= threshold || maxBright >= Math.Min(255, threshold + 25);
                dstPixels[i] = isText ? textColor : bgColor;
            }

            cleanedBmp.Pixels = dstPixels;

            var outName = Path.GetFileNameWithoutExtension(inputPath) + ".png";
            var outPath = Path.Combine(outputDir, outName);
            using var img = SKImage.FromBitmap(cleanedBmp);
            using var data = img.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.OpenWrite(outPath);
            data.SaveTo(fs);

            return outPath;
        }
        catch
        {
            return inputPath;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (IsRunning)
        {
            _doAbort = true;
            try { _vsfProcess?.Kill(true); } catch { /* ignore */ }
        }
        Window?.Close();
    }
}
