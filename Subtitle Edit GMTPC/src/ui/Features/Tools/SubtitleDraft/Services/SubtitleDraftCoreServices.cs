using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public enum SubtitleDraftFormat
{
    Unknown,
    Srt,
    Ass
}

public abstract class SubtitleDraftLine
{
    public string OriginalText { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Content { get; set; } = string.Empty;

    public static long ToMilliseconds(TimeSpan ts) => (long)ts.TotalMilliseconds;

    public static TimeSpan FromMilliseconds(long ms)
    {
        if (ms < 0) ms = 0;
        return TimeSpan.FromMilliseconds(ms);
    }

    public static string FormatAssTime(TimeSpan ts)
    {
        long totalMs = (long)ts.TotalMilliseconds;
        if (totalMs < 0) totalMs = 0;
        long hours = totalMs / 3600000;
        long remaining = totalMs % 3600000;
        long minutes = remaining / 60000;
        remaining = remaining % 60000;
        long seconds = remaining / 1000;
        remaining = remaining % 1000;
        long centiseconds = remaining / 10;
        return $"{hours}:{minutes:D2}:{seconds:D2}.{centiseconds:D2}";
    }

    public static string FormatSrtTime(TimeSpan ts)
    {
        long totalMs = (long)ts.TotalMilliseconds;
        if (totalMs < 0) totalMs = 0;
        long hours = totalMs / 3600000;
        long remaining = totalMs % 3600000;
        long minutes = remaining / 60000;
        remaining = remaining % 60000;
        long seconds = remaining / 1000;
        long milliseconds = remaining % 1000;
        return $"{hours:D2}:{minutes:D2}:{seconds:D2},{milliseconds:D3}";
    }

    public static TimeSpan ParseAssTime(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return TimeSpan.Zero;
        timeStr = timeStr.Trim();
        try
        {
            var parts = timeStr.Split(':');
            if (parts.Length != 3) return TimeSpan.Zero;
            int hours = int.Parse(parts[0]);
            int minutes = int.Parse(parts[1]);
            var secParts = parts[2].Split('.');
            int seconds = int.Parse(secParts[0]);
            int centiseconds = secParts.Length > 1 ? int.Parse(secParts[1]) : 0;
            long totalMs = hours * 3600000L + minutes * 60000L + seconds * 1000L + centiseconds * 10L;
            return FromMilliseconds(totalMs);
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    public static TimeSpan ParseSrtTime(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return TimeSpan.Zero;
        timeStr = timeStr.Trim();
        try
        {
            var parts = timeStr.Split(':');
            if (parts.Length != 3) return TimeSpan.Zero;
            int hours = int.Parse(parts[0]);
            int minutes = int.Parse(parts[1]);
            var secParts = parts[2].Split(',');
            int seconds = int.Parse(secParts[0]);
            int milliseconds = secParts.Length > 1 ? int.Parse(secParts[1]) : 0;
            long totalMs = hours * 3600000L + minutes * 60000L + seconds * 1000L + milliseconds;
            return FromMilliseconds(totalMs);
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    public abstract string RebuildLine();
    public abstract SubtitleDraftLine Clone();
}

public class AssDraftLine : SubtitleDraftLine
{
    public string Layer { get; set; } = "0";
    public string Style { get; set; } = "Default";
    public string Name { get; set; } = string.Empty;
    public string MarginL { get; set; } = "0";
    public string MarginR { get; set; } = "0";
    public string MarginV { get; set; } = "0";
    public string Effect { get; set; } = string.Empty;
    public string DialogText { get; set; } = string.Empty;

    public AssDraftLine() { }

    public AssDraftLine(string rawLine)
    {
        OriginalText = rawLine;
        Content = rawLine;

        if (string.IsNullOrWhiteSpace(rawLine)) return;
        var colonIdx = rawLine.IndexOf(':');
        if (colonIdx < 0) return;

        var parts = rawLine.Substring(colonIdx + 1).Split(new[] { ',' }, 10);
        if (parts.Length >= 10)
        {
            Layer = parts[0].Trim();
            StartTime = ParseAssTime(parts[1].Trim());
            EndTime = ParseAssTime(parts[2].Trim());
            Style = parts[3].Trim();
            Name = parts[4].Trim();
            MarginL = parts[5].Trim();
            MarginR = parts[6].Trim();
            MarginV = parts[7].Trim();
            Effect = parts[8].Trim();
            DialogText = parts[9];
        }
    }

    public override string RebuildLine()
    {
        return $"Dialogue: {Layer},{FormatAssTime(StartTime)},{FormatAssTime(EndTime)},{Style},{Name},{MarginL},{MarginR},{MarginV},{Effect},{DialogText}";
    }

    public override SubtitleDraftLine Clone()
    {
        return new AssDraftLine
        {
            OriginalText = OriginalText,
            Content = Content,
            StartTime = StartTime,
            EndTime = EndTime,
            Layer = Layer,
            Style = Style,
            Name = Name,
            MarginL = MarginL,
            MarginR = MarginR,
            MarginV = MarginV,
            Effect = Effect,
            DialogText = DialogText
        };
    }
}

public class SrtDraftLine : SubtitleDraftLine
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;

    public SrtDraftLine() { }

    public override string RebuildLine()
    {
        var sb = new StringBuilder();
        if (Index > 0) sb.AppendLine(Index.ToString());
        sb.AppendLine($"{FormatSrtTime(StartTime)} --> {FormatSrtTime(EndTime)}");
        sb.Append(Text);
        return sb.ToString();
    }

    public override SubtitleDraftLine Clone()
    {
        return new SrtDraftLine
        {
            OriginalText = OriginalText,
            Content = Content,
            StartTime = StartTime,
            EndTime = EndTime,
            Index = Index,
            Text = Text
        };
    }
}

public static class SubtitleDraftParser
{
    public static string SanitizeContent(string content)
    {
        if (string.IsNullOrEmpty(content)) return string.Empty;
        var sb = new StringBuilder(content.Length);
        foreach (var ch in content)
        {
            var code = (int)ch;
            if (code == 0x9 || code == 0xA || code == 0xD)
            {
                sb.Append(ch);
            }
            else if (code >= 0x20 && code <= 0xFFFF)
            {
                if (code != 0xFEFF && code != 0x200B && code != 0x200C && code != 0x200D && code != 0x200E && code != 0x200F && code != 0xFFFC)
                {
                    sb.Append(ch);
                }
            }
            else if (code > 0xFFFF)
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static SubtitleDraftFormat DetectFormat(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return SubtitleDraftFormat.Unknown;
        var trimmed = content.Trim();
        if (trimmed.Contains("[Script Info]") || trimmed.Contains("[Events]") || trimmed.Contains("Dialogue:"))
        {
            return SubtitleDraftFormat.Ass;
        }
        if (Regex.IsMatch(trimmed, @"\d{1,2}:\d{2}:\d{2}[,.]\d{2,3}\s*-->\s*\d{1,2}:\d{2}:\d{2}[,.]\d{2,3}"))
        {
            return SubtitleDraftFormat.Srt;
        }
        return SubtitleDraftFormat.Unknown;
    }

    public static List<SubtitleDraftLine> Parse(string content)
    {
        var format = DetectFormat(content);
        return format switch
        {
            SubtitleDraftFormat.Ass => ParseAss(content),
            SubtitleDraftFormat.Srt => ParseSrt(content),
            _ => new List<SubtitleDraftLine>()
        };
    }

    public static List<SubtitleDraftLine> ParseAss(string content)
    {
        var result = new List<SubtitleDraftLine>();
        if (string.IsNullOrWhiteSpace(content)) return result;

        var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    result.Add(new AssDraftLine(line));
                }
                catch { }
            }
        }
        return result;
    }

    public static List<SubtitleDraftLine> ParseSrt(string content)
    {
        var result = new List<SubtitleDraftLine>();
        if (string.IsNullOrWhiteSpace(content)) return result;

        var normalized = content.Replace("\r\n", "\n").Replace("\r", "\n");
        var lines = normalized.Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            var line = lines[i].Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                i++;
                continue;
            }

            if (int.TryParse(line, out int index))
            {
                i++;
                if (i >= lines.Length) break;
                var timeLine = lines[i].Trim();
                var timeMatch = Regex.Match(timeLine, @"(\d{1,2}:\d{2}:\d{2}[,.]\d{2,3})\s*-->\s*(\d{1,2}:\d{2}:\d{2}[,.]\d{2,3})");
                if (timeMatch.Success)
                {
                    var start = SubtitleDraftLine.ParseSrtTime(timeMatch.Groups[1].Value);
                    var end = SubtitleDraftLine.ParseSrtTime(timeMatch.Groups[2].Value);
                    i++;
                    var textSb = new StringBuilder();
                    while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                    {
                        if (textSb.Length > 0) textSb.AppendLine();
                        textSb.Append(lines[i]);
                        i++;
                    }

                    var srt = new SrtDraftLine
                    {
                        Index = index,
                        StartTime = start,
                        EndTime = end,
                        Text = textSb.ToString()
                    };
                    srt.Content = srt.RebuildLine();
                    result.Add(srt);
                }
            }
            i++;
        }
        return result;
    }

    public static List<SubtitleDraftLine> ShiftTime(List<SubtitleDraftLine> lines, int milliseconds)
    {
        var result = new List<SubtitleDraftLine>();
        if (lines == null || lines.Count == 0) return result;

        foreach (var line in lines)
        {
            var cl = line.Clone();
            var newStart = SubtitleDraftLine.ToMilliseconds(cl.StartTime) + milliseconds;
            var newEnd = SubtitleDraftLine.ToMilliseconds(cl.EndTime) + milliseconds;
            cl.StartTime = SubtitleDraftLine.FromMilliseconds(Math.Max(0, newStart));
            cl.EndTime = SubtitleDraftLine.FromMilliseconds(Math.Max(0, newEnd));
            cl.Content = cl.RebuildLine();
            result.Add(cl);
        }
        return result;
    }

    public static List<SubtitleDraftLine> ConnectGap(List<SubtitleDraftLine> lines)
    {
        var result = new List<SubtitleDraftLine>();
        if (lines == null || lines.Count == 0) return result;

        foreach (var l in lines) result.Add(l.Clone());

        for (int i = 0; i <= result.Count - 2; i++)
        {
            var curr = result[i];
            var next = result[i + 1];
            var curEnd = SubtitleDraftLine.ToMilliseconds(curr.EndTime);
            var nextStart = SubtitleDraftLine.ToMilliseconds(next.StartTime);
            if (nextStart > curEnd)
            {
                curr.EndTime = next.StartTime;
                curr.Content = curr.RebuildLine();
            }
        }
        return result;
    }

    public static List<SubtitleDraftLine> MergeSubtitles(List<SubtitleDraftLine> engLines, List<SubtitleDraftLine> vietLines)
    {
        var result = new List<SubtitleDraftLine>();
        if (vietLines != null)
        {
            foreach (var l in vietLines) result.Add(l.Clone());
        }
        if (engLines != null)
        {
            foreach (var l in engLines) result.Add(l.Clone());
        }
        return result;
    }

    public static List<SubtitleDraftLine> MergeUnbreak(List<SubtitleDraftLine> engLines, List<SubtitleDraftLine> vietLines)
    {
        var merged = MergeSubtitles(engLines, vietLines);
        foreach (var l in merged)
        {
            if (l is AssDraftLine ass)
            {
                ass.DialogText = ass.DialogText?.Replace("\\N", " ").Replace("\n", " ") ?? string.Empty;
                ass.Content = ass.RebuildLine();
            }
            else if (l is SrtDraftLine srt)
            {
                srt.Text = srt.Text?.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ") ?? string.Empty;
                srt.Content = srt.RebuildLine();
            }
        }
        return merged;
    }
}

