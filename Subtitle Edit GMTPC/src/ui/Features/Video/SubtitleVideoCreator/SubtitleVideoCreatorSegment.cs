using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Nikse.SubtitleEdit.Logic.Config;
using System;
using System.IO;

namespace Nikse.SubtitleEdit.Features.Video.SubtitleVideoCreator;

public partial class SubtitleVideoCreatorSegment : ObservableObject
{
    [ObservableProperty] private int _index;
    [ObservableProperty] private int _startSubtitleIndex;
    [ObservableProperty] private int _endSubtitleIndex;
    [ObservableProperty] private string _subtitleRangeText = string.Empty;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private TimeSpan _endTime;
    [ObservableProperty] private TimeSpan _duration;
    [ObservableProperty] private string _mediaFilePath = string.Empty;
    [ObservableProperty] private string _mediaFileName = Se.Language.Video.SubtitleVideoCreator.NoMediaSelected;
    [ObservableProperty] private SubtitleVideoEffectType _effect = SubtitleVideoEffectType.None;
    [ObservableProperty] private string _subtitleText = string.Empty;
    [ObservableProperty] private Bitmap? _thumbnail;
    [ObservableProperty] private bool _hasMedia;
    [ObservableProperty] private string _mediaName = string.Empty;
    [ObservableProperty] private bool _isSelected;

    public bool HasMediaName => !string.IsNullOrWhiteSpace(MediaName);

    public double DurationSeconds => Math.Max(0.1, Duration.TotalSeconds);

    public string TimeRangeText => $"{StartTime:hh\\:mm\\:ss\\.fff} -> {EndTime:hh\\:mm\\:ss\\.fff} ({Duration:mm\\:ss\\.fff})";

    public void SetMedia(string filePath)
    {
        MediaFilePath = filePath;
        MediaFileName = string.IsNullOrEmpty(filePath) ? Se.Language.Video.SubtitleVideoCreator.NoMediaSelected : Path.GetFileName(filePath);
        HasMedia = !string.IsNullOrEmpty(filePath) && File.Exists(filePath);

        LoadThumbnail();
    }

    public void LoadThumbnail()
    {
        if (string.IsNullOrEmpty(MediaFilePath) || !File.Exists(MediaFilePath))
        {
            Thumbnail?.Dispose();
            Thumbnail = null;
            return;
        }

        try
        {
            var ext = Path.GetExtension(MediaFilePath).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp" or ".gif")
            {
                Thumbnail?.Dispose();
                Thumbnail = new Bitmap(MediaFilePath);
            }
        }
        catch
        {
            // Ignore corrupted thumbnail
        }
    }
}
