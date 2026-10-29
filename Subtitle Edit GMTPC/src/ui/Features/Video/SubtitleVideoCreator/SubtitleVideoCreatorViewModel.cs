using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Features.Video.BurnIn;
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

    // Audio Source
    [ObservableProperty] private string _audioFileName = string.Empty;
    [ObservableProperty] private bool _hasAudio;
    [ObservableProperty] private string _audioStatusText = "Chưa chọn file âm thanh (sẽ tạo âm thanh im lặng)";

    [ObservableProperty] private string _outputFileName = string.Empty;

    // Resolution Presets
    [ObservableProperty] private ObservableCollection<SubtitleVideoResolutionPreset> _presets = [];
    [ObservableProperty] private SubtitleVideoResolutionPreset _selectedPreset;
    [ObservableProperty] private int _customWidth = 1920;
    [ObservableProperty] private int _customHeight = 1080;
    [ObservableProperty] private bool _isCustomResolution;

    // Video Output Options (Ảnh 2)
    [ObservableProperty] private ObservableCollection<VideoEncodingItem> _videoEncodings = [];
    [ObservableProperty] private VideoEncodingItem _selectedVideoEncoding;

    [ObservableProperty] private ObservableCollection<string> _videoPresets = [];
    [ObservableProperty] private string _selectedVideoPreset = string.Empty;

    [ObservableProperty] private ObservableCollection<string> _videoCrfs = [];
    [ObservableProperty] private string _selectedVideoCrf;

    [ObservableProperty] private ObservableCollection<PixelFormatItem> _videoPixelFormats = [];
    [ObservableProperty] private PixelFormatItem? _selectedVideoPixelFormat;

    [ObservableProperty] private ObservableCollection<string> _videoExtensions = [];
    [ObservableProperty] private string _selectedVideoExtension;

    [ObservableProperty] private int _frameRate = 30;
    public List<int> AvailableFrameRates { get; } = [24, 25, 30, 60];

    // Audio Output Options (Ảnh 2)
    [ObservableProperty] private ObservableCollection<string> _audioEncodings = [];
    [ObservableProperty] private string _selectedAudioEncoding;

    [ObservableProperty] private ObservableCollection<string> _audioSampleRates = [];
    [ObservableProperty] private string _selectedAudioSampleRate;

    [ObservableProperty] private ObservableCollection<string> _audioBitRates = [];
    [ObservableProperty] private string _selectedAudioBitRate;

    [ObservableProperty] private bool _audioIsStereo = true;

    // Target Size Options (Ảnh 2)
    [ObservableProperty] private bool _useTargetFileSize;
    [ObservableProperty] private int _targetFileSizeMb = 100;
    [ObservableProperty] private bool _matchSourceVideoSize;

    // Global Effect
    [ObservableProperty] private ObservableCollection<SubtitleVideoEffectItem> _availableEffects = [];
    [ObservableProperty] private SubtitleVideoEffectItem _selectedGlobalEffect;

    // Preview
    [ObservableProperty] private Bitmap? _previewBitmap;
    [ObservableProperty] private bool _hasNoPreviewBitmap = true;
    [ObservableProperty] private string _previewSubtitleText = string.Empty;
    [ObservableProperty] private string _previewSegmentTime = string.Empty;

    [ObservableProperty] private TimeSpan _totalDuration = TimeSpan.Zero;
    [ObservableProperty] private int _totalSubtitleCount;

    // Progress & Status
    [ObservableProperty] private bool _isRendering;
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private string _progressStatus = "Sẵn sàng tạo video";
    [ObservableProperty] private string _timeInfo = string.Empty;
    [ObservableProperty] private bool _renderFinished;
    [ObservableProperty] private string _finishedVideoPath = string.Empty;

    // Quick Summary for Tab 1
    public string VideoConfigSummaryText =>
        $"{SelectedPreset?.AspectRatio ?? "16:9"} ({TargetWidth}x{TargetHeight}) | {SelectedVideoEncoding?.Name ?? "H.264"} | {FrameRate} FPS | Preset: {SelectedVideoPreset}";

    public int TargetWidth => SelectedPreset?.IsCustom == true ? CustomWidth : (SelectedPreset?.Width ?? 1920);
    public int TargetHeight => SelectedPreset?.IsCustom == true ? CustomHeight : (SelectedPreset?.Height ?? 1080);

    private readonly object _processLock = new();
    private readonly List<Process> _activeProcesses = new();
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _stopwatch = new();

    public SubtitleVideoCreatorViewModel()
    {
        // 1. Resolution Presets
        Presets = new ObservableCollection<SubtitleVideoResolutionPreset>(SubtitleVideoResolutionPreset.List());
        _selectedPreset = Presets[0];

        // 2. Video Output Options (Ảnh 2)
        VideoEncodings = new ObservableCollection<VideoEncodingItem>(VideoEncodingItem.VideoEncodings);
        _selectedVideoEncoding = VideoEncodings.FirstOrDefault(x => x.Codec == "h264_nvenc") ?? VideoEncodings[0];

        RefreshVideoPresets(_selectedVideoEncoding.Codec);

        VideoCrfs = ["14 (Chất lượng rất cao)", "18 (Chất lượng cao)", "23 (Mặc định - Chuẩn)", "28 (Nén nhẹ)"];
        _selectedVideoCrf = VideoCrfs[2];

        VideoPixelFormats = new ObservableCollection<PixelFormatItem>(PixelFormatItem.GetPixelFormats(null));
        _selectedVideoPixelFormat = VideoPixelFormats.FirstOrDefault(x => x.Codec == "yuv420p") ?? (VideoPixelFormats.Count > 0 ? VideoPixelFormats[0] : null);

        VideoExtensions = [".mp4", ".mkv"];
        _selectedVideoExtension = VideoExtensions[0];

        // 3. Audio Output Options (Ảnh 2)
        AudioEncodings = ["aac (Chuẩn MP4/Web)", "copy (Giữ nguyên)", "mp3", "pcm_s16le (WAV)", "none (Tắt âm)"];
        _selectedAudioEncoding = AudioEncodings[0];

        AudioSampleRates = ["44100 Hz", "48000 Hz (Chuẩn Video/TV)", "96000 Hz"];
        _selectedAudioSampleRate = AudioSampleRates[1];

        AudioBitRates = ["64k", "96k", "128k (Tiêu chuẩn)", "192k (Chất lượng cao)", "256k", "320k (Cực cao)"];
        _selectedAudioBitRate = AudioBitRates[3];

        // 4. Effects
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
        OutputFileName = Path.Combine(initialDir, $"Video_Sub_{DateTime.Now:yyyyMMdd_HHmmss}{SelectedVideoExtension}");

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
            OnPropertyChanged(nameof(VideoConfigSummaryText));
        }
    }

    partial void OnCustomWidthChanged(int value) => OnPropertyChanged(nameof(VideoConfigSummaryText));
    partial void OnCustomHeightChanged(int value) => OnPropertyChanged(nameof(VideoConfigSummaryText));
    partial void OnFrameRateChanged(int value) => OnPropertyChanged(nameof(VideoConfigSummaryText));

    partial void OnSelectedVideoEncodingChanged(VideoEncodingItem value)
    {
        if (value != null)
        {
            // Auto refresh pixel formats
            var items = PixelFormatItem.GetPixelFormats(value.Codec);
            VideoPixelFormats.Clear();
            foreach (var item in items)
            {
                VideoPixelFormats.Add(item);
            }
            SelectedVideoPixelFormat = VideoPixelFormats.FirstOrDefault(x => x.Codec == "yuv420p" || x.Codec == "nv12") ?? (VideoPixelFormats.Count > 0 ? VideoPixelFormats[0] : null);

            // Auto refresh presets for NVENC vs CPU x264
            RefreshVideoPresets(value.Codec);

            OnPropertyChanged(nameof(VideoConfigSummaryText));
        }
    }

    partial void OnSelectedVideoPresetChanged(string value) => OnPropertyChanged(nameof(VideoConfigSummaryText));

    partial void OnSelectedVideoExtensionChanged(string value)
    {
        if (!string.IsNullOrEmpty(OutputFileName) && !string.IsNullOrEmpty(value))
        {
            OutputFileName = Path.ChangeExtension(OutputFileName, value);
        }
    }

    partial void OnSelectedSegmentChanged(SubtitleVideoCreatorSegment? value)
    {
        UpdatePreview(value);
    }

    private void RefreshVideoPresets(string codec)
    {
        VideoPresets.Clear();
        if (VideoPresetOptions.IsNvenc(codec))
        {
            // Preset chuẩn FFmpeg 7/8/9 cho NVENC
            VideoPresets.Add("p1 (Nhanh nhất - Tối ưu GPU)");
            VideoPresets.Add("p2 (Rất nhanh)");
            VideoPresets.Add("p3 (Nhanh)");
            VideoPresets.Add("p4 (Mặc định - Cân bằng)");
            VideoPresets.Add("p5 (Chất lượng tốt)");
            VideoPresets.Add("p6 (Rất tốt)");
            VideoPresets.Add("p7 (Chất lượng cao nhất)");
            VideoPresets.Add("fast");
            VideoPresets.Add("medium");
            VideoPresets.Add("slow");
            SelectedVideoPreset = VideoPresets[3]; // p4
        }
        else
        {
            // CPU x264/x265
            VideoPresets.Add("ultrafast");
            VideoPresets.Add("superfast");
            VideoPresets.Add("veryfast");
            VideoPresets.Add("faster");
            VideoPresets.Add("fast");
            VideoPresets.Add("medium");
            VideoPresets.Add("slow");
            VideoPresets.Add("slower");
            VideoPresets.Add("veryslow");
            SelectedVideoPreset = "medium";
        }
    }

    private static string NormalizePreset(string? rawPreset, string codec)
    {
        if (string.IsNullOrWhiteSpace(rawPreset))
        {
            return VideoPresetOptions.IsNvenc(codec) ? "p4" : "medium";
        }

        var p = rawPreset.Split(' ')[0].Trim().ToLowerInvariant();

        if (VideoPresetOptions.IsNvenc(codec))
        {
            // Map x264 names to NVENC names so FFmpeg 9.0 never rejects the preset
            return p switch
            {
                "ultrafast" or "superfast" or "veryfast" or "p1" => "p1",
                "faster" or "p2" => "p2",
                "p3" => "p3",
                "fast" => "fast",
                "medium" or "p4" => "p4",
                "slow" or "p5" => "p5",
                "slower" or "p6" => "p6",
                "veryslow" or "p7" => "p7",
                _ => "p4",
            };
        }
        else
        {
            // Map NVENC names back to x264 names
            return p switch
            {
                "p1" => "ultrafast",
                "p2" => "superfast",
                "p3" => "faster",
                "p4" => "medium",
                "p5" => "slow",
                "p6" => "slower",
                "p7" => "veryslow",
                _ => p,
            };
        }
    }

    private void UpdatePreview(SubtitleVideoCreatorSegment? segment)
    {
        if (segment == null)
        {
            PreviewSubtitleText = string.Empty;
            PreviewSegmentTime = string.Empty;
            HasNoPreviewBitmap = true;
            return;
        }

        PreviewSubtitleText = segment.SubtitleText;
        PreviewSegmentTime = $"{segment.TimeRangeText}  |  Hiệu ứng: {segment.Effect}";

        if (!string.IsNullOrEmpty(segment.MediaFilePath) && File.Exists(segment.MediaFilePath))
        {
            try
            {
                var old = PreviewBitmap;
                PreviewBitmap = new Bitmap(segment.MediaFilePath);
                old?.Dispose();
                HasNoPreviewBitmap = false;
            }
            catch
            {
                HasNoPreviewBitmap = true;
            }
        }
        else
        {
            var old = PreviewBitmap;
            PreviewBitmap = null;
            old?.Dispose();
            HasNoPreviewBitmap = true;
        }
    }

    private void BuildSegments(List<Paragraph>? selectedParagraphs)
    {
        Segments.Clear();

        var paragraphs = (selectedParagraphs != null && selectedParagraphs.Count > 1)
            ? selectedParagraphs
            : Subtitle?.Paragraphs.ToList() ?? [];

        TotalSubtitleCount = paragraphs.Count;
        if (paragraphs.Count == 0)
        {
            TotalDuration = TimeSpan.Zero;
            return;
        }

        var minStart = paragraphs.Min(p => p.StartTime.TotalMilliseconds);
        var maxEnd = paragraphs.Max(p => p.EndTime.TotalMilliseconds);
        TotalDuration = TimeSpan.FromMilliseconds(Math.Max(1000, maxEnd - minStart));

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
            Title = "Chọn file âm thanh nguồn (Audio / Video)",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("Tệp Âm thanh & Video") { Patterns = ["*.mp3", "*.wav", "*.m4a", "*.aac", "*.flac", "*.ogg", "*.mp4", "*.mkv"] },
                new("Tất cả tệp") { Patterns = ["*.*"] },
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
            Title = "Lưu file Video kết quả",
            DefaultExtension = SelectedVideoExtension?.TrimStart('.') ?? "mp4",
            SuggestedFileName = Path.GetFileName(OutputFileName),
            FileTypeChoices =
            [
                new("Tệp Video MP4 (*.mp4)") { Patterns = ["*.mp4"] },
                new("Tệp Video MKV (*.mkv)") { Patterns = ["*.mkv"] },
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
                new("Tệp Ảnh & Video") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp", "*.mp4", "*.mov", "*.mkv"] },
                new("Tất cả tệp") { Patterns = ["*.*"] },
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
            Title = "Chọn 1 ảnh duy nhất để làm nền cho toàn bộ phụ đề",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new("Tệp Hình ảnh") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"] },
                new("Tất cả tệp") { Patterns = ["*.*"] },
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

        var supportedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };
        var imageFiles = Directory.GetFiles(folder)
            .Where(f => supportedExts.Contains(Path.GetExtension(f)))
            .OrderBy(f => f)
            .ToList();

        if (imageFiles.Count == 0)
        {
            ProgressStatus = "Thư mục đã chọn không có file ảnh hợp lệ (.jpg, .png, .webp)!";
            return;
        }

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

        int targetWidth = TargetWidth;
        int targetHeight = TargetHeight;

        // Ensure even dimensions
        if (targetWidth % 2 != 0) targetWidth++;
        if (targetHeight % 2 != 0) targetHeight++;

        IsRendering = true;
        RenderFinished = false;
        ProgressPercent = 0;
        ProgressStatus = "Đang khởi tạo render pipeline GPU...";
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
            lock (_processLock)
            {
                _activeProcesses.Clear();
            }
        }
    }

    [RelayCommand]
    private void CancelRender()
    {
        if (!IsRendering) return;

        ProgressStatus = "Đang dừng tiến trình...";
        _cts?.Cancel();
        lock (_processLock)
        {
            foreach (var process in _activeProcesses.ToList())
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(true);
                    }
                }
                catch
                {
                    // Ignore
                }
            }
            _activeProcesses.Clear();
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

            var escapedAss = tempAssPath.Replace("\\", "/").Replace(":", "\\:");

            // Video codec & options from Image 2
            var vcodec = SelectedVideoEncoding?.Codec ?? "libx264";
            var preset = NormalizePreset(SelectedVideoPreset, vcodec);
            var pixFmt = SelectedVideoPixelFormat?.Codec?.Trim();
            if (string.IsNullOrWhiteSpace(pixFmt) || pixFmt == PixelFormatItem.Blank)
            {
                pixFmt = "yuv420p";
            }

            var isNvenc = VideoPresetOptions.IsNvenc(vcodec);
            var crfNumber = ExtractCrf(SelectedVideoCrf);

            // Rate control: NVENC uses -rc:v vbr -cq:v {cq} -b:v 0 for maximum quality & GPU utilization
            var crfParam = isNvenc ? $"-rc:v vbr -cq:v {crfNumber} -b:v 0" : $"-crf {crfNumber}";

            // Target size calculation (if enabled)
            string targetSizeParams = string.Empty;
            if (UseTargetFileSize && TargetFileSizeMb > 0 && TotalDuration.TotalSeconds > 0)
            {
                long totalBits = (long)TargetFileSizeMb * 8 * 1024 * 1024;
                long audioBitrateKbps = ExtractAudioBitrate(SelectedAudioBitRate);
                long audioBits = audioBitrateKbps * 1024 * (long)TotalDuration.TotalSeconds;
                long videoBits = Math.Max(100 * 1024, totalBits - audioBits);
                long videoBitrateKbps = videoBits / (long)TotalDuration.TotalSeconds / 1024;
                targetSizeParams = $"-b:v {videoBitrateKbps}k -maxrate {videoBitrateKbps * 1.5:F0}k -bufsize {videoBitrateKbps * 2:F0}k";
                crfParam = targetSizeParams;
            }

            var videoTagParam = (vcodec == "libx265" || vcodec.StartsWith("hevc_", StringComparison.Ordinal)) ? " -tag:v hvc1" : string.Empty;

            var firstMedia = Segments[0].MediaFilePath;
            bool singleImageForAll = !string.IsNullOrEmpty(firstMedia) &&
                                     File.Exists(firstMedia) &&
                                     Segments.All(s => s.MediaFilePath == firstMedia && s.Effect == Segments[0].Effect);

            var totalSecs = Math.Max(1.0, TotalDuration.TotalSeconds);

            if (singleImageForAll)
            {
                UpdateStatus($"Đang render video 1 ảnh nền duy nhất bằng {(isNvenc ? "GPU NVIDIA NVENC" : "CPU")}...", 10);

                var filter = SubtitleVideoEffectItem.BuildFfmpegFilter(Segments[0].Effect, targetWidth, targetHeight, totalSecs, FrameRate);
                var fullFilter = $"{filter},ass='{escapedAss}'";

                RunSinglePassFfmpeg(ffmpeg, firstMedia, OutputFileName, fullFilter, totalSecs, vcodec, preset, crfParam, pixFmt, videoTagParam, ct);
            }
            else
            {
                UpdateStatus($"Bắt đầu render song song {Segments.Count} phân cảnh bằng {(isNvenc ? "GPU NVIDIA NVENC" : "CPU")}...", 10);

                var segmentFiles = new string[Segments.Count];
                for (int i = 0; i < Segments.Count; i++)
                {
                    segmentFiles[i] = Path.Combine(tempDir, $"seg_{i:D4}.mp4");
                }

                // Parallel rendering across multiple segments to max out GPU NVENC hardware pipeline
                var parallelOptions = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 2, 4),
                    CancellationToken = ct,
                };

                int completedCount = 0;
                Parallel.For(0, Segments.Count, parallelOptions, i =>
                {
                    ct.ThrowIfCancellationRequested();

                    var seg = Segments[i];
                    var segOut = segmentFiles[i];

                    var mediaPath = seg.MediaFilePath;
                    if (string.IsNullOrEmpty(mediaPath) || !File.Exists(mediaPath))
                    {
                        mediaPath = Path.Combine(tempDir, $"solid_{i:D4}.png");
                        CreateSolidColorImage(mediaPath, targetWidth, targetHeight);
                    }

                    var segFilter = SubtitleVideoEffectItem.BuildFfmpegFilter(seg.Effect, targetWidth, targetHeight, seg.DurationSeconds, FrameRate);
                    RenderSingleSegmentFfmpeg(ffmpeg, mediaPath, segOut, segFilter, seg.DurationSeconds, vcodec, preset, crfParam, pixFmt, videoTagParam, ct);

                    var done = Interlocked.Increment(ref completedCount);
                    var currentProgress = 10 + (double)done / Segments.Count * 70;
                    UpdateStatus($"Đang render song song {(isNvenc ? "GPU" : "CPU")} phân đoạn {done}/{Segments.Count}...", currentProgress);
                });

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
                UpdateStatus($"Đang hòa trộn âm thanh và burn-in phụ đề bằng {(isNvenc ? "GPU NVIDIA" : "CPU")}...", 88);

                var audioConfig = BuildAudioArguments(totalSecs);
                var finalArgs = $"-y -i \"{tempConcatPath}\" {audioConfig.Inputs} -vf \"ass='{escapedAss}'\" {audioConfig.MapsAndEncoders} -c:v {vcodec} -preset {preset} {crfParam} -pix_fmt {pixFmt}{videoTagParam} \"{OutputFileName}\"";

                RunFfmpegCommand(ffmpeg, finalArgs, ct);
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch
            {
                // Ignore
            }
        }
    }

    private void RunSinglePassFfmpeg(string ffmpeg, string imagePath, string outputPath, string filter, double duration, string vcodec, string preset, string crfParam, string pixFmt, string videoTagParam, CancellationToken ct)
    {
        var audioConfig = BuildAudioArguments(duration);
        var args = $"-y -loop 1 -t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{imagePath}\" {audioConfig.Inputs} -filter_complex \"[0:v]{filter}[vout]\" -map \"[vout]\" {audioConfig.MapsAndEncoders} -c:v {vcodec} -preset {preset} {crfParam} -pix_fmt {pixFmt}{videoTagParam} \"{outputPath}\"";

        RunFfmpegCommand(ffmpeg, args, ct);
    }

    private void RenderSingleSegmentFfmpeg(string ffmpeg, string mediaPath, string outputPath, string filter, double duration, string vcodec, string preset, string crfParam, string pixFmt, string videoTagParam, CancellationToken ct)
    {
        var ext = Path.GetExtension(mediaPath).ToLowerInvariant();
        var isVideo = ext is ".mp4" or ".mov" or ".mkv" or ".webm";
        var hwaccelParam = (isVideo && VideoPresetOptions.IsNvenc(vcodec)) ? "-hwaccel cuda " : string.Empty;

        string args;
        if (isVideo)
        {
            args = $"-y {hwaccelParam}-t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{mediaPath}\" -vf \"{filter}\" -an -c:v {vcodec} -preset {preset} {crfParam} -pix_fmt {pixFmt}{videoTagParam} -r {FrameRate} \"{outputPath}\"";
        }
        else
        {
            args = $"-y -loop 1 -t {duration.ToString(CultureInfo.InvariantCulture)} -i \"{mediaPath}\" -filter_complex \"[0:v]{filter}[vout]\" -map \"[vout]\" -an -c:v {vcodec} -preset {preset} {crfParam} -pix_fmt {pixFmt}{videoTagParam} -r {FrameRate} \"{outputPath}\"";
        }

        RunFfmpegCommand(ffmpeg, args, ct);
    }

    private (string Inputs, string MapsAndEncoders) BuildAudioArguments(double duration)
    {
        var enc = SelectedAudioEncoding ?? "aac";
        if (enc.StartsWith("none", StringComparison.OrdinalIgnoreCase))
        {
            return (string.Empty, "-an");
        }

        var sampleRate = SelectedAudioSampleRate?.Replace("Hz", string.Empty).Trim().Split(' ')[0] ?? "48000";
        var bitRate = SelectedAudioBitRate?.Split(' ')[0] ?? "192k";
        var stereo = AudioIsStereo ? " -ac 2" : string.Empty;

        if (HasAudio && !string.IsNullOrEmpty(AudioFileName) && File.Exists(AudioFileName))
        {
            var audioInput = $"-i \"{AudioFileName}\"";
            if (enc.StartsWith("copy", StringComparison.OrdinalIgnoreCase))
            {
                return (audioInput, "-map 0:v -map 1:a -c:a copy -shortest");
            }
            var acodec = enc.StartsWith("mp3", StringComparison.OrdinalIgnoreCase) ? "libmp3lame" : (enc.StartsWith("pcm", StringComparison.OrdinalIgnoreCase) ? "pcm_s16le" : "aac");
            return (audioInput, $"-map 0:v -map 1:a -c:a {acodec} -ar {sampleRate} -b:a {bitRate}{stereo} -shortest");
        }
        else
        {
            // Silent audio
            var audioInput = $"-f lavfi -i anullsrc=channel_layout=stereo:sample_rate={sampleRate} -t {duration.ToString(CultureInfo.InvariantCulture)}";
            return (audioInput, $"-map 0:v -map 1:a -c:a aac -b:a {bitRate}{stereo} -shortest");
        }
    }

    private static int ExtractCrf(string? crfText)
    {
        if (string.IsNullOrEmpty(crfText)) return 23;
        var parts = crfText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return int.TryParse(parts[0], out var val) ? val : 23;
    }

    private static long ExtractAudioBitrate(string? bitRateText)
    {
        if (string.IsNullOrEmpty(bitRateText)) return 192;
        var digits = new string(bitRateText.TakeWhile(char.IsDigit).ToArray());
        return long.TryParse(digits, out var val) ? val : 192;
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
        lock (_processLock)
        {
            _activeProcesses.Add(process);
        }

        var stderr = new StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                stderr.AppendLine(e.Data);
            }
        };

        try
        {
            process.Start();
            process.BeginErrorReadLine();

            while (!process.WaitForExit(100))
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
                var errSnippet = stderr.ToString();
                if (errSnippet.Length > 400)
                {
                    errSnippet = errSnippet.Substring(errSnippet.Length - 400);
                }
                throw new InvalidOperationException($"FFmpeg báo lỗi (Exit code {process.ExitCode}):\n{errSnippet.Trim()}");
            }
        }
        finally
        {
            lock (_processLock)
            {
                _activeProcesses.Remove(process);
            }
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
