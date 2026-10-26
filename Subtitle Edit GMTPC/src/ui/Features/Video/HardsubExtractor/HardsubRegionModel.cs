using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using System;

namespace Nikse.SubtitleEdit.Features.Video.HardsubExtractor;

public partial class HardsubRegionModel : ObservableObject
{
    [ObservableProperty] private int _id;
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private string _actor = string.Empty;
    [ObservableProperty] private double _topPercent;
    [ObservableProperty] private double _bottomPercent;
    [ObservableProperty] private double _leftPercent;
    [ObservableProperty] private double _rightPercent;
    [ObservableProperty] private Color _color;
    [ObservableProperty] private Color _textColor = Colors.White;
    [ObservableProperty] private string _textColorHex = "#FFFFFF";

    partial void OnTextColorChanged(Color value)
    {
        TextColorHex = $"#{value.R:X2}{value.G:X2}{value.B:X2}";
    }

    public string ColorHex => $"#{Color.R:X2}{Color.G:X2}{Color.B:X2}";

    public void SetTextColorFromHex(string hex)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                TextColor = Color.Parse(hex.Trim());
            }
        }
        catch
        {
            // ignore invalid hex
        }
    }

    public HardsubRegionModel(
        int id,
        string name,
        bool isEnabled,
        string actor,
        double top,
        double bottom,
        double left,
        double right,
        Color color)
    {
        Id = id;
        Name = name;
        IsEnabled = isEnabled;
        Actor = actor;
        TopPercent = Math.Clamp(top, 0.0, 1.0);
        BottomPercent = Math.Clamp(bottom, 0.0, 1.0);
        LeftPercent = Math.Clamp(left, 0.0, 1.0);
        RightPercent = Math.Clamp(right, 0.0, 1.0);
        Color = color;
    }

    public string GetAreaInfo()
    {
        var top = Math.Round(TopPercent * 100, 1);
        var bottom = Math.Round(BottomPercent * 100, 1);
        var left = Math.Round(LeftPercent * 100, 1);
        var right = Math.Round(RightPercent * 100, 1);
        return $"V: {top}%-{bottom}% | H: {left}%-{right}%";
    }
}

