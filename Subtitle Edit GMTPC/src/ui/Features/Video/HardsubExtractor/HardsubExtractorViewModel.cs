using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Features.Files.ImportImages;
using Nikse.SubtitleEdit.Features.Shared;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;
using Nikse.SubtitleEdit.Logic.Media;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public partial class HardsubExtractorViewModel : ObservableObject
{
    [ObservableProperty] private string _videoFileName = string.Empty;
    [ObservableProperty] private string _vsfPath = string.Empty;
    [ObservableProperty] private bool _isVsfFound;
    [ObservableProperty] private string _vsfStatusText = string.Empty;

    // Crop (ROI) in percent [0.0 .. 1.0]
    [ObservableProperty] private decimal _cropBottomPercent = 0.25m;
    [ObservableProperty] private decimal _cropTopPercent = 0.00m;
    [ObservableProperty] private decimal _cropLeftPercent = 0.00m;
    [ObservableProperty] private decimal _cropRightPercent = 0.00m;

    // Acceleration & Performance
    [ObservableProperty] private bool _useCudaGpu = true;
    [ObservableProperty] private int _numThreads = Math.Max(1, Environment.ProcessorCount);
    [ObservableProperty] private int _numOcrThreads = 8;

    // Workflow
    [ObservableProperty] private bool _openOcrDialogAfterExtraction = true;
    [ObservableProperty] private bool _clearPreviousDirs = true;

    // Runtime state
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _progressText = "Ready";
    [ObservableProperty] private string _logOutput = string.Empty;

    public Window? Window { get; set; }
    public bool OkPressed { get; private set; }
    public List<ImportImageItem> ExtractedImages { get; } = new();

    private readonly IFileHelper _fileHelper;
    private Process? _vsfProcess;
    private bool _doAbort;
    private DispatcherTimer? _logWatcherTimer;
    private string _currentOutputDir = string.Empty;
    private readonly StringBuilder _logBuffer = new();
    private static readonly Regex ProgressPercentRegex = new(@"(\d{1,3}(?:\.\d+)?)\s*%", RegexOptions.Compiled);

    public HardsubExtractorViewModel(IFileHelper fileHelper)
    {
        _fileHelper = fileHelper;
    }

    public void Initialize(string videoFileName)
    {
        VideoFileName = videoFileName;
        DetectVsfPath();
    }

    public void DetectVsfPath()
    {
        var candidates = new List<string>
        {
            Path.Combine(Se.DataFolder, "VideoSubFinder", "VideoSubFinderWXW.exe"),
            Path.Combine(Se.DataFolder, "video sub finder", "VideoSubFinderWXW.exe"),
            Path.Combine(AppContext.BaseDirectory, "VideoSubFinder", "VideoSubFinderWXW.exe"),
            Path.Combine(AppContext.BaseDirectory, "video sub finder", "VideoSubFinderWXW.exe"),
            Path.Combine(AppContext.BaseDirectory, "VideoSubFinderWXW.exe")
        };

        var currentDir = Directory.GetCurrentDirectory();
        candidates.Add(Path.Combine(currentDir, "video sub finder", "VideoSubFinderWXW.exe"));
        candidates.Add(Path.Combine(currentDir, "video sub finder", "build", "Release", "VideoSubFinderWXW.exe"));
        candidates.Add(Path.Combine(currentDir, "video sub finder", "build", "VideoSubFinderWXW.exe"));
        candidates.Add(Path.Combine(currentDir, "VideoSubFinder", "VideoSubFinderWXW.exe"));

        var parentDir = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName;
        if (!string.IsNullOrEmpty(parentDir))
        {
            candidates.Add(Path.Combine(parentDir, "video sub finder", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(parentDir, "video sub finder", "build", "Release", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(parentDir, "video sub finder", "build", "VideoSubFinderWXW.exe"));
            candidates.Add(Path.Combine(parentDir, "VideoSubFinder", "VideoSubFinderWXW.exe"));

            var grandParentDir = Directory.GetParent(parentDir)?.FullName;
            if (!string.IsNullOrEmpty(grandParentDir))
            {
                candidates.Add(Path.Combine(grandParentDir, "video sub finder", "VideoSubFinderWXW.exe"));
                candidates.Add(Path.Combine(grandParentDir, "video sub finder", "build", "Release", "VideoSubFinderWXW.exe"));
                candidates.Add(Path.Combine(grandParentDir, "video sub finder", "build", "VideoSubFinderWXW.exe"));
                candidates.Add(Path.Combine(grandParentDir, "VideoSubFinder", "VideoSubFinderWXW.exe"));
            }
        }

        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                VsfPath = Path.GetFullPath(path);
                IsVsfFound = true;
                VsfStatusText = "Detected: " + VsfPath;
                return;
            }
        }

        IsVsfFound = false;
        VsfStatusText = "VideoSubFinderWXW.exe not found. Please browse to its location.";
    }

    [RelayCommand]
    private async Task BrowseVideo()
    {
        if (Window == null) return;
        var picked = await _fileHelper.PickOpenVideoFile(Window, Se.Language.General.OpenVideoFile, VideoFileName);
        if (!string.IsNullOrEmpty(picked))
        {
            VideoFileName = picked;
        }
    }

    [RelayCommand]
    private async Task BrowseVsf()
    {
        if (Window == null) return;
        var picked = await _fileHelper.PickOpenFile(Window, "Select VideoSubFinderWXW.exe", "Executable", "*.exe", "All files", "*.*");
        if (!string.IsNullOrEmpty(picked) && File.Exists(picked))
        {
            VsfPath = Path.GetFullPath(picked);
            IsVsfFound = true;
            VsfStatusText = "Selected: " + VsfPath;
        }
    }

    [RelayCommand]
    private async Task StartExtraction()
    {
        if (string.IsNullOrWhiteSpace(VideoFileName) || !File.Exists(VideoFileName))
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Error", "Please select a valid input video file.", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        if (string.IsNullOrWhiteSpace(VsfPath) || !File.Exists(VsfPath))
        {
            if (Window != null)
            {
                await MessageBox.Show(Window, "Error", "VideoSubFinderWXW.exe was not found. Please browse to VideoSubFinder executable first.", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        IsRunning = true;
        _doAbort = false;
        ProgressValue = 0;
        ProgressText = "Preparing extraction directory...";
        _logBuffer.Clear();
        LogOutput = string.Empty;
        ExtractedImages.Clear();

        _currentOutputDir = Path.Combine(Path.GetTempPath(), "SE_VSF_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        try
        {
            Directory.CreateDirectory(_currentOutputDir);
        }
        catch (Exception ex)
        {
            IsRunning = false;
            ProgressText = "Failed to create output directory: " + ex.Message;
            return;
        }

        // Build command line arguments for VideoSubFinder
        var args = new StringBuilder();
        if (ClearPreviousDirs)
        {
            args.Append("-c ");
        }
        args.Append("-r -ccti ");
        args.Append($"-i \"{VideoFileName}\" ");
        args.Append($"-o \"{_currentOutputDir}\" ");
        args.Append("-ovffmpeg ");

        if (UseCudaGpu)
        {
            args.Append("-uc ");
        }

        if (CropBottomPercent > 0)
        {
            args.Append($"-be {CropBottomPercent.ToString(CultureInfo.InvariantCulture)} ");
        }
        if (CropTopPercent > 0)
        {
            args.Append($"-te {CropTopPercent.ToString(CultureInfo.InvariantCulture)} ");
        }
        if (CropLeftPercent > 0)
        {
            args.Append($"-le {CropLeftPercent.ToString(CultureInfo.InvariantCulture)} ");
        }
        if (CropRightPercent > 0)
        {
            args.Append($"-re {CropRightPercent.ToString(CultureInfo.InvariantCulture)} ");
        }

        args.Append($"-nthr {NumThreads} ");
        args.Append($"-nocrthr {NumOcrThreads}");

        AppendLog($"Starting VideoSubFinder:\n{VsfPath} {args}\n");
        ProgressText = "Running VideoSubFinder text detection & binarization...";

        StartLogWatcherTimer();

        var success = await Task.Run(() => RunVsfProcess(VsfPath, args.ToString()));
        StopLogWatcherTimer();

        if (_doAbort)
        {
            IsRunning = false;
            ProgressText = "Operation cancelled by user.";
            AppendLog("Process was aborted.\n");
            return;
        }

        ProgressText = "Scanning extracted images...";
        AppendLog("\nScanning output folders for generated images...\n");

        var txtImagesDir = Path.Combine(_currentOutputDir, "TXTImages");
        var rgbImagesDir = Path.Combine(_currentOutputDir, "RGBImages");

        var candidateDir = Directory.Exists(txtImagesDir) && Directory.EnumerateFiles(txtImagesDir, "*.*").Any()
            ? txtImagesDir
            : Directory.Exists(rgbImagesDir) ? rgbImagesDir : string.Empty;

        if (!string.IsNullOrEmpty(candidateDir) && Directory.Exists(candidateDir))
        {
            var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpeg", ".jpg", ".bmp" };
            var files = Directory.GetFiles(candidateDir)
                .Where(f => allowedExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var file in files)
            {
                try
                {
                    var item = new ImportImageItem(file);
                    ExtractedImages.Add(item);
                }
                catch
                {
                    // Ignore unreadable images
                }
            }
        }

        IsRunning = false;

        if (ExtractedImages.Count > 0)
        {
            ProgressValue = 100;
            ProgressText = $"Success! Extracted {ExtractedImages.Count} subtitle frame(s).";
            AppendLog($"\nSuccessfully loaded {ExtractedImages.Count} images. Ready for OCR!\n");

            OkPressed = true;
            Window?.Close();
        }
        else
        {
            ProgressText = "Finished, but no subtitle frames were detected in video.";
            AppendLog("\nNo subtitle frames found in output folder.\n");
            if (Window != null)
            {
                await MessageBox.Show(Window, "Information", "No hardcoded subtitle frames were found in the specified video region.", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    private bool RunVsfProcess(string vsfExe, string arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = vsfExe,
                Arguments = arguments,
                WorkingDirectory = Path.GetDirectoryName(vsfExe) ?? string.Empty,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = startInfo };
            _vsfProcess = process;

            process.OutputDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    HandleProcessOutput(e.Data);
                }
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    HandleProcessOutput(e.Data);
                }
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();

            var exitCode = process.ExitCode;
            _vsfProcess = null;
            return exitCode == 0;
        }
        catch (Exception ex)
        {
            AppendLog($"Error running VideoSubFinder: {ex.Message}\n");
            _vsfProcess = null;
            return false;
        }
    }

    private void HandleProcessOutput(string line)
    {
        AppendLog(line + "\n");

        var match = ProgressPercentRegex.Match(line);
        if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
        {
            Dispatcher.UIThread.Post(() =>
            {
                ProgressValue = Math.Min(100, Math.Max(0, percent));
                ProgressText = $"Processing: {percent:F1}%";
            });
        }
    }

    private void StartLogWatcherTimer()
    {
        _logWatcherTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _logWatcherTimer.Tick += (_, _) => CheckReportLogFile();
        _logWatcherTimer.Start();
    }

    private void StopLogWatcherTimer()
    {
        if (_logWatcherTimer != null)
        {
            _logWatcherTimer.Stop();
            _logWatcherTimer = null;
        }
    }

    private void CheckReportLogFile()
    {
        if (string.IsNullOrEmpty(_currentOutputDir)) return;

        var logPath = Path.Combine(_currentOutputDir, "report_log.txt");
        if (File.Exists(logPath))
        {
            try
            {
                using var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(fs, Encoding.UTF8);
                var text = reader.ReadToEnd();
                var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = Math.Max(0, lines.Length - 5); i < lines.Length; i++)
                {
                    var match = ProgressPercentRegex.Match(lines[i]);
                    if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
                    {
                        ProgressValue = Math.Min(100, Math.Max(0, percent));
                        ProgressText = $"Searching / Clearing: {percent:F1}%";
                        break;
                    }
                }
            }
            catch
            {
                // File locked by VSF writing
            }
        }
    }

    private void AppendLog(string text)
    {
        _logBuffer.Append(text);
        if (_logBuffer.Length > 20000)
        {
            _logBuffer.Remove(0, 5000);
        }
        Dispatcher.UIThread.Post(() =>
        {
            LogOutput = _logBuffer.ToString();
        });
    }

    [RelayCommand]
    private void Cancel()
    {
        _doAbort = true;
        StopLogWatcherTimer();

        if (_vsfProcess != null && !_vsfProcess.HasExited)
        {
            try
            {
                _vsfProcess.Kill(entireProcessTree: true);
            }
            catch
            {
                // Ignore kill errors
            }
            _vsfProcess = null;
        }

        IsRunning = false;
        Window?.Close();
    }

    [RelayCommand]
    private void Ok()
    {
        if (ExtractedImages.Count > 0)
        {
            OkPressed = true;
        }
        Window?.Close();
    }
}

