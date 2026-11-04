#nullable disable
using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class KaraokeSyncService
{
    private static readonly Regex SrtRegex = new(
        @"(\d{1,2}:\d{2}:\d{2}[,\.]\d{2,3})\s*-->\s*(\d{1,2}:\d{2}:\d{2}[,\.]\d{2,3})",
        RegexOptions.Compiled);

    private static readonly Regex AssRegex = new(
        @"^(?:Dialogue|Comment):\s*([^,]*),(\d+:\d{2}:\d{2}\.\d{2}),(\d+:\d{2}:\d{2}\.\d{2})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static (string output, string info) SyncTime(string content, string desiredStartTimeStr)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return (string.Empty, string.Empty);
        }

        long desiredStartMs = ParseTimeToMs(desiredStartTimeStr);
        if (desiredStartMs < 0)
        {
            return (content, "(Lỗi: Định dạng thời gian không hợp lệ)");
        }

        var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        long? firstLineStartMs = null;

        // Find the first line with time code
        foreach (var line in lines)
        {
            var srtMatch = SrtRegex.Match(line);
            if (srtMatch.Success)
            {
                firstLineStartMs = ParseTimeToMs(srtMatch.Groups[1].Value);
                break;
            }

            var assMatch = AssRegex.Match(line);
            if (assMatch.Success)
            {
                firstLineStartMs = ParseTimeToMs(assMatch.Groups[2].Value);
                break;
            }
        }

        if (firstLineStartMs == null)
        {
            return (content, "(0 dòng đã sync)");
        }

        long offsetMs = desiredStartMs - firstLineStartMs.Value;
        var sb = new StringBuilder();
        int processedCount = 0;

        foreach (var line in lines)
        {
            var processedLine = line;

            var srtMatch = SrtRegex.Match(line);
            if (srtMatch.Success)
            {
                string startStr = srtMatch.Groups[1].Value;
                string endStr = srtMatch.Groups[2].Value;
                long startMs = ParseTimeToMs(startStr);
                long endMs = ParseTimeToMs(endStr);
                long duration = Math.Max(0, endMs - startMs);

                long newStartMs = Math.Max(0, startMs + offsetMs);
                long newEndMs = newStartMs + duration;

                string newStartStr = MsToSrtTime(newStartMs);
                string newEndStr = MsToSrtTime(newEndMs);

                processedLine = line.Replace(startStr, newStartStr).Replace(endStr, newEndStr);
                processedCount++;
                sb.AppendLine(processedLine);
                continue;
            }

            var assMatch = AssRegex.Match(line);
            if (assMatch.Success)
            {
                string startStr = assMatch.Groups[2].Value;
                string endStr = assMatch.Groups[3].Value;
                long startMs = ParseTimeToMs(startStr);
                long endMs = ParseTimeToMs(endStr);
                long duration = Math.Max(0, endMs - startMs);

                long newStartMs = Math.Max(0, startMs + offsetMs);
                long newEndMs = newStartMs + duration;

                string newStartStr = MsToAssTime(newStartMs);
                string newEndStr = MsToAssTime(newEndMs);

                processedLine = line.Replace(startStr, newStartStr).Replace(endStr, newEndStr);
                processedCount++;
                sb.AppendLine(processedLine);
                continue;
            }

            sb.AppendLine(processedLine);
        }

        return (sb.ToString().TrimEnd(), $"({processedCount} dòng đã sync, offset: {offsetMs:+0;-0;0}ms)");
    }

    public static long ParseTimeToMs(string timeStr)
    {
        if (string.IsNullOrWhiteSpace(timeStr)) return -1;
        timeStr = timeStr.Trim().Replace(',', '.');

        try
        {
            var parts = timeStr.Split(':');
            if (parts.Length == 3)
            {
                int h = int.Parse(parts[0]);
                int m = int.Parse(parts[1]);
                double s = double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
                return (long)((h * 3600 + m * 60 + s) * 1000);
            }
            if (parts.Length == 2)
            {
                int m = int.Parse(parts[0]);
                double s = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                return (long)((m * 60 + s) * 1000);
            }
            if (double.TryParse(timeStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double sec))
            {
                return (long)(sec * 1000);
            }
        }
        catch
        {
        }
        return -1;
    }

    public static string MsToSrtTime(long ms)
    {
        if (ms < 0) ms = 0;
        long h = ms / 3600000;
        long m = (ms % 3600000) / 60000;
        long s = (ms % 60000) / 1000;
        long rem = ms % 1000;
        return $"{h:D2}:{m:D2}:{s:D2},{rem:D3}";
    }

    public static string MsToAssTime(long ms)
    {
        if (ms < 0) ms = 0;
        long h = ms / 3600000;
        long m = (ms % 3600000) / 60000;
        long s = (ms % 60000) / 1000;
        long cs = (ms % 1000) / 10;
        return $"{h}:{m:D2}:{s:D2}.{cs:D2}";
    }
}

