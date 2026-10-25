using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public partial class ExtractedImageModel : ObservableObject
{
    [ObservableProperty] private int _index;
    [ObservableProperty] private string _filePath = string.Empty;
    [ObservableProperty] private Bitmap? _bitmap;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private TimeSpan _endTime;
    [ObservableProperty] private string _timeString = string.Empty;
    [ObservableProperty] private string _durationString = string.Empty;

    public ExtractedImageModel(int index, string filePath, Bitmap? bitmap, TimeSpan start, TimeSpan end)
    {
        Index = index;
        FilePath = filePath;
        Bitmap = bitmap;
        StartTime = start;
        EndTime = end;
        TimeString = $"{start:hh\\:mm\\:ss\\.fff} \u2192 {end:hh\\:mm\\:ss\\.fff}";
        DurationString = $"{(end - start).TotalSeconds:0.00}s";
    }
}

