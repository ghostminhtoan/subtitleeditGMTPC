using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Logic.Media;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public partial class SubtitleVideoCreatorViewModel : ObservableObject
{
    public Window? Window { get; set; }

    [ObservableProperty] private Subtitle? _subtitle;
    [ObservableProperty] private ObservableCollection<SubtitleVideoCreatorSegment> _segments = [];
    [ObservableProperty] private SubtitleVideoCreatorSegment? _selectedSegment;

    [ObservableProperty] private string _audioFileName = string.Empty;
    [ObservableProperty] private bool _hasAudio;
    [ObservableProperty] private string _audioStatusText = "Chưa chọn file âm thanh (sẽ tạo âm thanh im lặng)";

    [ObservableProperty] private string _outputFileName = string.Empty;

    // Resolutions
    [ObservableProperty] private ObservableCollection<SubtitleVideoResolutionPreset> _presets = [];
    [ObservableProperty] private SubtitleVideoResolutionPreset _selectedPreset;
    [ObservableProperty] private int _customWidth = 1920;
    [ObservableProperty] private int _customHeight = 1080;
    [ObservableProperty] private bool _isCustomResolution;

    // Video encoding
    [ObservableProperty] private int _frameRate = 30;
    public List<int> AvailableFrameRates { get; } = [24, 25, 30, 60];

    [ObservableProperty] private bool _useGpuAcceleration = true;
    [ObservableProperty] private string _encoderText = "H.264 (NVIDIA NVENC / CPU libx264)";

    // Effects
    [ObservableProperty] private ObservableCollection<SubtitleVideoEffectItem> _availableEffects = [];
    [ObservableProperty] private SubtitleVideoEffectItem _selectedGlobalEffect;

    // Preview & Status
    [ObservableProperty] private Bitmap? _previewBitmap;
    [ObservableProperty] private string _previewSubtitleText = string.Empty;
    [ObservableProperty] private string _previewSegmentTime = string.Empty;

    [ObservableProperty] private TimeSpan _totalDuration = TimeSpan.Zero;
    [ObservableProperty] private int _totalSubtitleCount;

    // Progress
    [ObservableProperty] private bool _isRendering;
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private string _progressStatus = "Sẵn sàng tạo video";
    [ObservableProperty] private string _timeInfo = string.Empty;
    [ObservableProperty] private bool _renderFinished;
    [ObservableProperty] private string _finishedVideoPath = string.Empty;

    private Process? _ffmpegProcess;
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _stopwatch = new();

    public SubtitleVideoCreatorViewModel()
    {
        Presets = new ObservableCollection<SubtitleVideoResolutionPreset>(SubtitleVideoResolutionPreset.List());
        _selectedPreset = Presets[0];

        AvailableEffects = new ObservableCollection<SubtitleVideoEffectItem>(SubtitleVideoEffectItem.List());
        _selectedGlobalEffect = AvailableEffects[0];
    }

    public void Initialize(Subtitle? subtitle, List<Paragraph>? selectedParagraphs, string? videoFileName)
    {
        Subtitle = subtitle;

        // Auto detect audio from currently open video if available
        if (!string.IsNullOrEmpty(videoFileName) && File.Exists(videoFileName))
        {
            AudioFileName = videoFileName;
            HasAudio = true;
            AudioStatusText = $"Lấy âm thanh từ video hiện tại: {Path.GetFileName(videoFileName)}";
        }

        // Auto default output file name
        var initialDir = !string.IsNullOrEmpty(videoFileName) ? Path.GetDirectoryName(videoFileName) : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrEmpty(initialDir) || !Directory.Exists(initialDir))
        {
            initialDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(initialDir) || !Directory.Exists(initialDir))
            {
                initialDir = Path.GetTempPath();
            }
        }
        OutputFileName = Path.Combine(initialDir, $"Video_Sub_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");

        // Build segments
        BuildSegments(selectedParagraphs);

        // Select first segment
        if (Segments.Count > 0)
        {
            SelectedSegment = Segments[0];
        }
    }

    partial void OnSelectedPresetChanged(SubtitleVideoResolutionPreset value)
    {
        if (value != null)
        {
            IsCustomResolution = value.IsCustom;
            if (!value.IsCustom)
            {
                CustomWidth = value.Width;
                CustomHeight = value.Height;
            }
        }
    }

    partial void OnSelectedSegmentChanged(SubtitleVideoCreatorSegment? value)
    {
        UpdatePreview(value);
    }

    private void UpdatePreview(SubtitleVideoCreatorSegment? segment)
    {
        if (segment == null)
        {
            PreviewSubtitleText = string.Empty;
            PreviewSegmentTime = string.Empty;
            return;
        }

        PreviewSubtitleText = segment.SubtitleText;
        PreviewSegmentTime = $"{segment.TimeRangeText} | Hiệu ứng: {segment.Effect}";

        if (!string.IsNullOrEmpty(segment.MediaFilePath) && File.Exists(segment.MediaFilePath))
        {
            try
            {
                var old = PreviewBitmap;
                PreviewBitmap = new Bitmap(segment.MediaFilePath);
                old?.Dispose();
            }
            catch
            {
                // Ignore preview bitmap error
            }
        }
        else
        {
            var old = PreviewBitmap;
            PreviewBitmap = null;
            old?.Dispose();
        }
    }

    private void BuildSegments(List<Paragraph>? selectedParagraphs)
    {
        Segments.Clear();

        var paragraphs = (selectedParagraphs != null && selectedParagraphs.Count > 0)
            ? selectedParagraphs
            : Subtitle?.Paragraphs.ToList() ?? [];

        TotalSubtitleCount = paragraphs.Count;
        if (paragraphs.Count == 0)
        {
            TotalDuration = TimeSpan.Zero;
            return;
        }

        // Determine total duration
        var minStart = paragraphs.Min(p => p.StartTime.TotalMilliseconds);
        var maxEnd = paragraphs.Max(p => p.EndTime.TotalMilliseconds);
        TotalDuration = TimeSpan.FromMilliseconds(Math.Max(1000, maxEnd - minStart));

        // Group into segments (default: 1-3 lines per segment or each line as a segment)
        // Creating 1 segment per 1-2 lines provides a balanced starting storyboard
        int groupSize = paragraphs.Count > 30 ? 3 : (paragraphs.Count > 15 ? 2 : 1);
        int segIndex = 1;

        for (int i = 0; i < paragraphs.Count; i += groupSize)
        {
            var group = paragraphs.Skip(i).Take(groupSize).ToList();
            var startP = group.First();
            var endP = group.Last();

            var startIdx = Subtitle?.Paragraphs.IndexOf(startP) ?? i;
            var endIdx = Subtitle?.Paragraphs.IndexOf(endP) ?? (i + group.Count - 1);

            var start = TimeSpan.FromMilliseconds(startP.StartTime.TotalMilliseconds);
            var end = TimeSpan.FromMilliseconds(endP.EndTime.TotalMilliseconds);
            var duration = end - start;
            if (duration.TotalMilliseconds < 800)
            {
                duration = TimeSpan.FromMilliseconds(800);
            }

            var textBuilder = new StringBuilder();
            foreach (var p in group)
            {
                if (textBuilder.Length > 0) textBuilder.AppendLine();
                textBuilder.Append(HtmlUtil.RemoveHtmlTags(p.Text, true));
            }

            var segment = new SubtitleVideoCreatorSegment
            {
                Index = segIndex++,
                StartSubtitleIndex = startIdx + 1,
                EndSubtitleIndex = endIdx + 1,
                SubtitleRangeText = (startIdx == endIdx) ? $"#{startIdx + 1}" : $"#{startIdx + 1} -> #{endIdx + 1}",
                StartTime = start,
                EndTime = end,
                Duration = duration,
                SubtitleText = textBuilder.ToString(),
                Effect = SelectedGlobalEffect?.Type ?? SubtitleVideoEffectType.None,
            };

            Segments.Add(segment);
        }
    }

    [RelayCommand]
    private async Task BrowseAudio()
    {
        if (Window == null) return;

        var options = new FilePickerOpenOptions
        {
            Title = "Chọn file Âm thanh nền (Audio / Video)",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("Audio & Video Files") { Patterns = ["*.mp3", "*.wav", "*.m4a", "*.aac", "*.flac", "*.ogg", "*.mp4", "*.mkv"] },
                new("All Files") { Patterns = ["*.*"] },
            ],
        };

        var files = await Window.StorageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault()?.Path.LocalPath;
        if (!string.IsNullOrEmpty(file))
        {
            AudioFileName = file;
            HasAudio = true;
            AudioStatusText = $"Đã chọn âm thanh: {Path.GetFileName(file)}";
        }
    }

    [RelayCommand]
    private void ClearAudio()
    {
        AudioFileName = string.Empty;
        HasAudio = false;
        AudioStatusText = "Chưa chọn file âm thanh (sẽ tạo âm thanh im lặng)";
    }

    [RelayCommand]
    private async Task BrowseOutput()
    {
        if (Window == null) return;

        var options = new FilePickerSaveOptions
        {
            Title = "Lưu file Video đầu ra",
            DefaultExtension = "mp4",
            SuggestedFileName = Path.GetFileName(OutputFileName),
            FileTypeChoices =
            [
                new("MP4 Video (*.mp4)") { Patterns = ["*.mp4"] },
                new("MKV Video (*.mkv)") { Patterns = ["*.mkv"] },
            ],
        };

        var file = await Window.StorageProvider.SaveFilePickerAsync(options);
        var path = file?.Path.LocalPath;
        if (!string.IsNullOrEmpty(path))
        {
            OutputFileName = path;
        }
    }

    [RelayCommand]
    private async Task ChooseMediaForSelectedSegment()
    {
        if (Window == null || SelectedSegment == null) return;

        var options = new FilePickerOpenOptions
        {
            Title = $"Chọn ảnh/video cho phân đoạn {SelectedSegment.SubtitleRangeText}",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("Image & Video Files") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp", "*.mp4", "*.mov", "*.mkv"] },
                new("All Files") { Patterns = ["*.*"] },
            ],
        };

        var files = await Window.StorageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault()?.Path.LocalPath;
        if (!string.IsNullOrEmpty(file))
        {
            SelectedSegment.SetMedia(file);
            UpdatePreview(SelectedSegment);
        }
    }

    [RelayCommand]
    private async Task ApplySingleImageToAll()
    {
        if (Window == null) return;

        var options = new FilePickerOpenOptions
        {
            Title = "Chọn 1 ảnh duy nhất để áp dụng làm nền cho TOÀN BỘ phụ đề",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("Image Files") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"] },
                new("All Files") { Patterns = ["*.*"] },
            ],
        };

        var files = await Window.StorageProvider.OpenFilePickerAsync(options);
        var file = files.FirstOrDefault()?.Path.LocalPath;
        if (!string.IsNullOrEmpty(file))
        {
            foreach (var seg in Segments)
            {
                seg.SetMedia(file);
            }
            UpdatePreview(SelectedSegment);
            ProgressStatus = $"Đã áp dụng ảnh '{Path.GetFileName(file)}' cho toàn bộ {Segments.Count} phân đoạn!";
        }
    }

    [RelayCommand]
    private async Task AutoDistributeImagesFromFolder()
    {
        if (Window == null) return;

        var folders = await Window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Chọn thư mục chứa danh sách ảnh để tự động chia đều theo phụ đề",
            AllowMultiple = false,
        });

        var folder = folders.FirstOrDefault()?.Path.LocalPath;
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;

        var supportedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", "*.bmp" };
        var imageFiles = Directory.GetFiles(folder)
            .Where(f => supportedExts.Contains(Path.GetExtension(f)))
            .OrderBy(f => f)
            .ToList();

        if (imageFiles.Count == 0)
        {
            ProgressStatus = "Thư mục đã chọn không có file ảnh hợp lệ (.jpg, .png, .webp)!";
            return;
        }

        // Distribute evenly
        for (int i = 0; i < Segments.Count; i++)
        {
            int imgIdx = (int)Math.Floor((double)i / Segments.Count * imageFiles.Count);
            imgIdx = Math.Clamp(imgIdx, 0, imageFiles.Count - 1);
            Segments[i].SetMedia(imageFiles[imgIdx]);
        }

        UpdatePreview(SelectedSegment);
        ProgressStatus = $"Đã tự động phân bổ {imageFiles.Count} ảnh từ thư mục vào {Segments.Count} phân cảnh!";
    }

    [RelayCommand]
    private void ApplyGlobalEffectToAll()
    {
        if (SelectedGlobalEffect == null) return;

        foreach (var seg in Segments)
        {
            seg.Effect = SelectedGlobalEffect.Type;
        }
        UpdatePreview(SelectedSegment);
        ProgressStatus = $"Đã áp dụng hiệu ứng '{SelectedGlobalEffect.Name}' cho tất cả phân cảnh!";
    }

    [RelayCommand]
    private async Task StartRender()
    {
        if (IsRendering) return;

        var ffmpeg = FfmpegHelper.GetFfmpegLocation();
        if (string.IsNullOrEmpty(ffmpeg) || !File.Exists(ffmpeg))
        {
            ProgressStatus = "Không tìm thấy FFmpeg! Vui lòng kiểm tra lại cấu hình FFmpeg.";
            return;
        }

        if (Segments.Count == 0)
        {
            ProgressStatus = "Không có phân đoạn phụ đề nào để tạo video!";
            return;
        }

        if (string.IsNullOrEmpty(OutputFileName))
        {
            ProgressStatus = "Vui lòng chọn đường dẫn file video đầu ra!";
            return;
        }

        int targetWidth = SelectedPreset.IsCustom ? CustomWidth : SelectedPreset.Width;
        int targetHeight = SelectedPreset.IsCustom ? CustomHeight : SelectedPreset.Height;

        // Ensure even dimensions
        if (targetWidth % 2 != 0) targetWidth++;
        if (targetHeight % 2 != 0) targetHeight++;

        IsRendering = true;
        RenderFinished = false;
        ProgressPercent = 0;
        ProgressStatus = "Đang khởi tạo render pipeline...";
        _stopwatch.Restart();
        _cts = new CancellationTokenSource();

        try
        {
            await Task.Run(() => RunRenderPipeline(ffmpeg, targetWidth, targetHeight, _cts.Token), _cts.Token);
            _stopwatch.Stop();
            ProgressPercent = 100;
            ProgressStatus = $"Hoàn tất tạo video thành công trong {_stopwatch.Elapsed:mm\\:ss}!";
            FinishedVideoPath = OutputFileName;
            RenderFinished = true;
        }
        catch (OperationCanceledException)
        {
            _stopwatch.Stop();
            ProgressStatus = "Đã hủy bỏ quá trình tạo video theo yêu cầu.";
            ProgressPercent = 0;
        }
        catch (Exception ex)
        {
            _stopwatch.Stop();
            ProgressStatus = $"Lỗi khi tạo video: {ex.Message}";
        }
        finally
        {
            IsRendering = false;
            _ffmpegProcess?.Dispose();
            _ffmpegProcess = null;
        }
    }

    [RelayCommand]
    private void CancelRender()
    {
        if (!IsRendering) return;

        ProgressStatus = "Đang dừng tiến trình...";
        _cts?.Cancel();
        try
        {
            if (_ffmpegProcess != null && !_ffmpegProcess.HasExited)
            {
                _ffmpegProcess.Kill(true);
            }
        }
        catch
        {
            // Ignore kill process errors
        }
    }

    [RelayCommand]
    private void OpenOutputFolder()
    {
        if (string.IsNullOrEmpty(FinishedVideoPath) || !File.Exists(FinishedVideoPath)) return;

        try
        {
            var folder = Path.GetDirectoryName(FinishedVideoPath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = folder,
                    UseShellExecute = true,
                });
            }
        }
        catch
        {
            // Ignore
        }
    }

    [RelayCommand]
    private void PlayOutputVideo()
    {
        if (string.IsNullOrEmpty(FinishedVideoPath) || !File.Exists(FinishedVideoPath)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = FinishedVideoPath,
                UseShellExecute = true,
            });
        }
        catch
        {
            // Ignore
        }
    }

    private void RunRenderPipeline(string ffmpeg, int targetWidth, int targetHeight, CancellationToken ct)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"SE_VideoCreator_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            // 1. Generate Subtitle ASS File
            UpdateStatus("Đang xuất phụ đề chuẩn ASSA...", 5);
            var tempAssPath = Path.Combine(tempDir, "subtitles.ass");
            var assFormat = new AdvancedSubStationAlpha();
            var assContent = assFormat.ToText(Subtitle ?? new Subtitle(), string.Empty);
            File.WriteAllText(tempAssPath, assContent, Encoding.UTF8);

            // Escape path for FFmpeg filter
            var escapedAss = tempAssPath.Replace("\\", "/").Replace(":", "\\:");

            // Determine video encoder
            var vcodec = UseGpuAcceleration ? "h264_nvenc" : "libx264";

            // Check if all segments share the exact same media file and effect
            var firstMedia = Segments[0].MediaFilePath;
            bool singleImageForAll = !string.IsNullOrEmpty(firstMedia) &&
                                     File.Exists(firstMedia) &&
                                     Segments.All(s => s.MediaFilePath == firstMedia && s.Effect == Segments[0].Effect);

            var totalSecs = Math.Max(1.0, TotalDuration.TotalSeconds);

            if (singleImageForAll)
            {
                // Fast 1-Pass Render for Single Image
                UpdateStatus("Đang render video 1 ảnh nền duy nhất (tối ưu tốc độ)...", 10);

                var filter = SubtitleVideoEffectItem.BuildFfmpegFilter(Segments[0].Effect, targetWidth, targetHeight, totalSecs, FrameRate);
                var fullFilter = $"{filter},ass='{escapedAss}'";

                RunSinglePassFfmpeg(ffmpeg, firstMedia, OutputFileName, fullFilter, totalSecs, vcodec, ct);
            }
            else
            {
                // Multi-Segment Modular Render
                UpdateStatus($"Đang render {Segments.Count} phân cảnh video...", 10);

                var segmentFiles = new List<string>();
                for (int i = 0; i < Segments.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    var seg = Segments[i];
                    var segOut = Path.Combine(tempDir, $"seg_{i:D4}.mp4");
                    segmentFiles.Add(segOut);

                    var currentProgress = 10 + (double)i / Segments.Count * 70;
                    UpdateStatus($"Đang render phân đoạn {i + 1}/{Segments.Count} ({seg.DurationSeconds:F1}s)...", currentProgress);

                    // If segment has no media, create solid dark background
                    var mediaPath = seg.MediaFilePath;
                    if (string.IsNullOrEmpty(mediaPath) || !File.Exists(mediaPath))
                    {
                        mediaPath = Path.Combine(tempDir, $"solid_{i:D4}.png");
                        CreateSolidColorImage(mediaPath, targetWidth, targetHeight);
                    }

                    var segFilter = SubtitleVideoEffectItem.BuildFfmpegFilter(seg.Effect, targetWidth, targetHeight, seg.DurationSeconds, FrameRate);
                    RenderSingleSegmentFfmpeg(ffmpeg, mediaPath, segOut, segFilter, seg.DurationSeconds, vcodec, ct);
                }

                // Concat segments
                UpdateStatus("Đang nối liền các phân cảnh...", 82);
                var concatListPath = Path.Combine(tempDir, "concat.txt");
                var concatContent = new StringBuilder();
                foreach (var segFile in segmentFiles)
                {
                    concatContent.AppendLine($"file '{segFile.Replace("\\", "/")}'");
                }
                File.WriteAllText(concatListPath, concatContent.ToString(), Encoding.UTF8);

                var tempConcatPath = Path.Combine(tempDir, "concatenated.mp4");
                RunFfmpegCommand(ffmpeg, $"-y -f concat -safe 0 -i \"{concatListPath}\" -c copy \"{tempConcatPath}\"", ct);

                // Final Pass: Merge Audio & Burn Subtitles
                UpdateStatus("Đang hòa trộn âm thanh và burn-in phụ đề vào video hoàn chỉnh...", 88);

                string audioInput;
                string audioMap;
                if (HasAudio && !string.IsNullOrEmpty(AudioFileName) && File.Exists(AudioFileName))
                {
                    audioInput = $"-i \"{AudioFileName}\"";
                    audioMap = "-map 0:v -map 1:a -c:a aac -b:a 192k -shortest";
                }
                else
                {
                    audioInput = $"-f lavfi -i anullsrc=channel_layout=stereo:sample_rate=44100 -t {totalSecs.ToString(CultureInfo.InvariantCulture)}";
                    audioMap = "-map 0:v -map 1:a -c:a aac -b:a 128k -shortest";
                }

                var finalArgs = $"-y -i \"{tempConcatPath}\" {audioInput} -vf \"ass='{escapedAss}'\" {audioMap} -c:v {vcodec} -preset fast -pix_fmt yuv420p \"{OutputFileName}\"";
                RunFfmpegCommand(ffmpeg, finalArgs, ct);
            }
        }
        finally
        {
            // Clean up temp dir
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch
            {
                // Ignore temp delete errors
            }
        }
    }

    private void RunSinglePassFfmpeg(string ffmpeg, string imagePath, string outputPath, string filter, double duration, string vcodec, CancellationToken ct)
    {
        string audioInput;
        string audioMap;
        if (HasAudio && !string.IsNullOrEmpty(AudioFileName) && File.Exists(AudioFileName))
        {
            audioInput = $"-i \"{AudioFileName}\"";
            audioMap = "-map 0:v -map 1:a -c:a aac -b:a 192k -shortest";
        }
        else
        {
            audioInput = $"-f lavfi -i anullsrc=channel_layout=stereo:sample_rate=44100 -t {duration.ToString(CultureInfo.InvariantCulture)}";
            audioMap = "-map 0:v -map 1:a -c:a aac -b:a 128k -shortest";
        }

        var args = $"-y -loop 1 -t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{imagePath}\" {audioInput} -filter_complex \"[0:v]{filter}[vout]\" -map \"[vout]\" {audioMap} -c:v {vcodec} -preset fast -pix_fmt yuv420p \"{outputPath}\"";

        RunFfmpegCommand(ffmpeg, args, ct);
    }

    private void RenderSingleSegmentFfmpeg(string ffmpeg, string mediaPath, string outputPath, string filter, double duration, string vcodec, CancellationToken ct)
    {
        var ext = Path.GetExtension(mediaPath).ToLowerInvariant();
        var isVideo = ext is ".mp4" or ".mov" or ".mkv" or ".webm";

        string args;
        if (isVideo)
        {
            args = $"-y -t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{mediaPath}\" -vf \"{filter}\" -an -c:v {vcodec} -preset fast -pix_fmt yuv420p -r {FrameRate} \"{outputPath}\"";
        }
        else
        {
            args = $"-y -loop 1 -t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{mediaPath}\" -filter_complex \"[0:v]{filter}[vout]\" -map \"[vout]\" -an -c:v {vcodec} -preset fast -pix_fmt yuv420p -r {FrameRate} \"{outputPath}\"";
        }

        RunFfmpegCommand(ffmpeg, args, ct);
    }

    private void RunFfmpegCommand(string ffmpeg, string args, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var psi = new ProcessStartInfo
        {
            FileName = ffmpeg,
            Arguments = args,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };

        using var process = new Process { StartInfo = psi };
        _ffmpegProcess = process;

        process.ErrorDataReceived += (s, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                // Can parse frame rate or time for progress if needed
            }
        };

        process.Start();
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();

        while (!process.WaitForExit(200))
        {
            if (ct.IsCancellationRequested)
            {
                try
                {
                    process.Kill(true);
                }
                catch
                {
                    // Ignore
                }
                ct.ThrowIfCancellationRequested();
            }
        }

        if (process.ExitCode != 0)
        {
            // If fallback from nvenc to libx264 is needed
            if (args.Contains("h264_nvenc"))
            {
                var fallbackArgs = args.Replace("h264_nvenc", "libx264");
                RunFfmpegCommand(ffmpeg, fallbackArgs, ct);
                return;
            }

            throw new InvalidOperationException($"FFmpeg báo lỗi (Exit code {process.ExitCode}).");
        }
    }

    private static void CreateSolidColorImage(string outputPath, int width, int height)
    {
        using var bitmap = new SkiaSharp.SKBitmap(width, height, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul);
        using var canvas = new SkiaSharp.SKCanvas(bitmap);
        canvas.Clear(new SkiaSharp.SKColor(25, 25, 30));

        using var stream = File.OpenWrite(outputPath);
        bitmap.Encode(stream, SkiaSharp.SKEncodedImageFormat.Png, 90);
    }

    private void UpdateStatus(string status, double percent)
    {
        Dispatcher.UIThread.Post(() =>
        {
            ProgressStatus = status;
            ProgressPercent = percent;
            TimeInfo = $"Đã chạy: {_stopwatch.Elapsed:mm\\:ss}";
        });
    }
}
