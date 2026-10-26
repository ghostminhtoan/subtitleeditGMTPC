using Avalonia.Media;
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
    [ObservableProperty] private string _actor = string.Empty;
    [ObservableProperty] private string _regionName = string.Empty;
    [ObservableProperty] private int _regionId = 1;
    [ObservableProperty] private Color _regionColor = Colors.Cyan;
    [ObservableProperty] private Color _textColor = Colors.White;
    [ObservableProperty] private string _textColorHex = "#FFFFFF";

    public string ActorBadge => string.IsNullOrWhiteSpace(Actor) ? RegionName : Actor;

    public ExtractedImageModel(
        int index,
        string filePath,
        Bitmap? bitmap,
        TimeSpan start,
        TimeSpan end,
        string actor = "",
        string regionName = "",
        int regionId = 1,
        Color? regionColor = null,
        Color? textColor = null)
    {
        Index = index;
        FilePath = filePath;
        Bitmap = bitmap;
        StartTime = start;
        EndTime = end;
        TimeString = $"{start:hh\\:mm\\:ss\\.fff} \u2192 {end:hh\\:mm\\:ss\\.fff}";
        DurationString = $"{(end - start).TotalSeconds:0.00}s";
        Actor = actor;
        RegionName = regionName;
        RegionId = regionId;
        RegionColor = regionColor ?? Colors.Cyan;
        TextColor = textColor ?? Colors.White;
        TextColorHex = $"#{TextColor.R:X2}{TextColor.G:X2}{TextColor.B:X2}";
    }
}
