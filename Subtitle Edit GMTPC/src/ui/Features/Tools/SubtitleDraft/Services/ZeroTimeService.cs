#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class ZeroTimeService
{
    private static readonly Regex SrtTimeRegex = new(
        @"(\d{1,2}:\d{2}:\d{2}[,\.]\d{2,3})\s*-->\s*(\d{1,2}:\d{2}:\d{2}[,\.]\d{2,3})",
        RegexOptions.Compiled);

    private static readonly Regex AssDialogueRegex = new(
        @"^(Dialogue|Comment)\s*:\s*([^,]*),([^,]*),([^,]*),(.*)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static (string output, string info) ProcessZeroTime(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return (string.Empty, string.Empty);
        }

        var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();
        const string zeroTimeAss = "0:00:00.00";
        int count = 0;
        bool isAssOrSrt = false;

        // Detect if content has ASS or SRT cues
        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("Comment:", StringComparison.OrdinalIgnoreCase) ||
                SrtTimeRegex.IsMatch(trimmed))
            {
                isAssOrSrt = true;
                break;
            }
        }

        if (!isAssOrSrt)
        {
            // Treat as plain text - convert each non-empty line to ASS Dialogue at 00:00:00.00
            var plainLines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            foreach (var line in plainLines)
            {
                var text = line.Replace("\\N", "\\\\N").Replace("\n", "\\N");
                sb.AppendLine($"Dialogue: 0,{zeroTimeAss},{zeroTimeAss},Default,,0000,0000,0000,,{text}");
                count++;
            }
            return (sb.ToString().TrimEnd(), $"(Text - {count} dòng)");
        }

        // Process line by line
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.Trim();

            // Check ASS Dialogue/Comment
            var assMatch = AssDialogueRegex.Match(trimmed);
            if (assMatch.Success)
            {
                var prefix = assMatch.Groups[1].Value;
                var layer = assMatch.Groups[2].Value;
                var rest = assMatch.Groups[5].Value; // Style,Name,MarginL,MarginR,MarginV,Effect,Text
                sb.AppendLine($"{prefix}: {layer},{zeroTimeAss},{zeroTimeAss},{rest}");
                count++;
                continue;
            }

            // Check SRT timestamp line
            var srtMatch = SrtTimeRegex.Match(trimmed);
            if (srtMatch.Success)
            {
                // In SRT, replace with 00:00:00,000 --> 00:00:00,000
                var zeroSrt = "00:00:00,000 --> 00:00:00,000";
                sb.AppendLine(SrtTimeRegex.Replace(trimmed, zeroSrt));
                count++;
                continue;
            }

            // Preserve header / text lines
            sb.AppendLine(line);
        }

        return (sb.ToString().TrimEnd(), $"(ASS/SRT - {count} dòng)");
    }
}

