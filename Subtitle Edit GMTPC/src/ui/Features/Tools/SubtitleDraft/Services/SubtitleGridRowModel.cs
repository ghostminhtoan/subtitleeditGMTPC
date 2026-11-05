using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public class SubtitleGridRowModel : INotifyPropertyChanged
{
    private int _number;
    private string _startTime = "00:00:00,000";
    private string _endTime = "00:00:00,000";
    private string _duration = "0.000";
    private string _text = string.Empty;
    private string _style = "Default";
    private string _actor = string.Empty;
    private double _cps = 0;

    public int Number
    {
        get => _number;
        set => SetField(ref _number, value);
    }

    public string StartTime
    {
        get => _startTime;
        set { if (SetField(ref _startTime, value)) RecalculateDurationAndCps(); }
    }

    public string EndTime
    {
        get => _endTime;
        set { if (SetField(ref _endTime, value)) RecalculateDurationAndCps(); }
    }

    public string Duration
    {
        get => _duration;
        set => SetField(ref _duration, value);
    }

    public string Text
    {
        get => _text;
        set { if (SetField(ref _text, value)) RecalculateDurationAndCps(); }
    }

    public string Style
    {
        get => _style;
        set => SetField(ref _style, value);
    }

    public string Actor
    {
        get => _actor;
        set => SetField(ref _actor, value);
    }

    public double Cps
    {
        get => _cps;
        set => SetField(ref _cps, value);
    }

    public void RecalculateDurationAndCps()
    {
        try
        {
            var startTs = ParseTimeFlexible(_startTime);
            var endTs = ParseTimeFlexible(_endTime);
            var durMs = Math.Max(0, (endTs - startTs).TotalMilliseconds);
            Duration = (durMs / 1000.0).ToString("0.000");

            var clean = Text?.Trim() ?? string.Empty;
            if (durMs > 0 && clean.Length > 0)
            {
                Cps = Math.Round(clean.Length / (durMs / 1000.0), 1);
            }
            else
            {
                Cps = 0;
            }
        }
        catch
        {
            Duration = "0.000";
            Cps = 0;
        }
    }

    public static TimeSpan ParseTimeFlexible(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return TimeSpan.Zero;
        if (timeStr.Contains(',')) return SubtitleDraftLine.ParseSrtTime(timeStr);
        if (timeStr.Contains('.')) return SubtitleDraftLine.ParseAssTime(timeStr);
        return TimeSpan.Zero;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

