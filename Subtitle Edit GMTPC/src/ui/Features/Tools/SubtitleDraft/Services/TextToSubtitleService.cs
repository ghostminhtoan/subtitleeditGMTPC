using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class TextToSubtitleService
{
    private static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mr", "Mrs", "Ms", "Dr", "Prof", "Sr", "Jr", "PhD", "MD", "St", "Ave", "Rd",
        "Jan", "Feb", "Mar", "Apr", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec",
        "AM", "PM", "am", "pm", "vs", "etc", "Inc", "Ltd", "Corp", "Co"
    };

    public static List<string> SplitIntoSentences(string rawText)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(rawText)) return result;

        var lines = rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            // Tách theo dấu kết thúc câu (. ! ? : …)
            var tokens = Regex.Split(trimmed, @"(?<=[\.\!\?\:\…\。\！\？])\s+");
            foreach (var tok in tokens)
            {
                var clean = tok.Trim();
                if (!string.IsNullOrEmpty(clean))
                {
                    result.Add(clean);
                }
            }
        }
        return result;
    }

    public static string ConvertTextToSubtitle(string rawText, int durationPerCharMs = 60, int minDurationMs = 1200, int maxDurationMs = 7000, bool isAss = false)
    {
        var sentences = SplitIntoSentences(rawText);
        if (sentences.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        long currentStartMs = 0;

        for (int i = 0; i < sentences.Count; i++)
        {
            var text = sentences[i];
            long calculatedDuration = text.Length * durationPerCharMs;
            if (calculatedDuration < minDurationMs) calculatedDuration = minDurationMs;
            if (calculatedDuration > maxDurationMs) calculatedDuration = maxDurationMs;

            long endMs = currentStartMs + calculatedDuration;

            var startTime = TimeSpan.FromMilliseconds(currentStartMs);
            var endTime = TimeSpan.FromMilliseconds(endMs);

            if (isAss)
            {
                sb.AppendLine($"Dialogue: 0,{SubtitleDraftLine.FormatAssTime(startTime)},{SubtitleDraftLine.FormatAssTime(endTime)},Default,,0,0,0,,{text}");
            }
            else
            {
                sb.AppendLine((i + 1).ToString());
                sb.AppendLine($"{SubtitleDraftLine.FormatSrtTime(startTime)} --> {SubtitleDraftLine.FormatSrtTime(endTime)}");
                sb.AppendLine(text);
                sb.AppendLine();
            }

            // Khoảng nghỉ giữa các câu: 100ms
            currentStartMs = endMs + 100;
        }

        return sb.ToString().TrimEnd();
    }

    public static string ConvertTextWithActorToSubtitle(string rawText, int durationPerCharMs = 60, int minDurationMs = 1200, int maxDurationMs = 7000)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;

        var lines = rawText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        long currentStartMs = 0;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            string actor = "";
            string dialogue = trimmed;

            // Hỗ trợ [Nam]: Lời thoại hoặc Nam: Lời thoại
            var colonMatch = Regex.Match(trimmed, @"^(?:\[([^\]]+)\]|([^:]+))\s*[:：]\s*(.*)$");
            if (colonMatch.Success)
            {
                actor = !string.IsNullOrEmpty(colonMatch.Groups[1].Value)
                    ? colonMatch.Groups[1].Value.Trim()
                    : colonMatch.Groups[2].Value.Trim();
                dialogue = colonMatch.Groups[3].Value.Trim();
            }

            if (string.IsNullOrEmpty(dialogue)) continue;

            long calculatedDuration = dialogue.Length * durationPerCharMs;
            if (calculatedDuration < minDurationMs) calculatedDuration = minDurationMs;
            if (calculatedDuration > maxDurationMs) calculatedDuration = maxDurationMs;

            long endMs = currentStartMs + calculatedDuration;
            var start = TimeSpan.FromMilliseconds(currentStartMs);
            var end = TimeSpan.FromMilliseconds(endMs);

            sb.AppendLine($"Dialogue: 0,{SubtitleDraftLine.FormatAssTime(start)},{SubtitleDraftLine.FormatAssTime(end)},Default,{actor},0,0,0,,{dialogue}");
            currentStartMs = endMs + 100;
        }

        return sb.ToString().TrimEnd();
    }

    public static string ApplyMultipleReplace(string input, string rulesText)
    {
        if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(rulesText)) return input;

        var ruleLines = rulesText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var result = input;

        foreach (var r in ruleLines)
        {
            var trimmed = r.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;

            var parts = trimmed.Split(new[] { '|', '\t', '→' }, 2);
            if (parts.Length >= 2)
            {
                var find = parts[0].Trim();
                var replace = parts[1].Trim();
                if (!string.IsNullOrEmpty(find))
                {
                    result = result.Replace(find, replace);
                }
            }
        }

        return result;
    }

    public static string AdjustDuration(string subtitleContent, double targetCps = 15.0)
    {
        if (string.IsNullOrWhiteSpace(subtitleContent)) return subtitleContent;

        var lines = SubtitleDraftParser.Parse(subtitleContent);
        if (lines.Count == 0) return subtitleContent;

        foreach (var line in lines)
        {
            string text = line is AssDraftLine ass ? ass.DialogText : (line is SrtDraftLine srt ? srt.Text : "");
            var clean = Regex.Replace(text ?? "", @"{[^}]+}|<[^>]+>", "").Trim();
            if (clean.Length == 0) continue;

            long idealDurationMs = (long)Math.Round((clean.Length / Math.Max(5.0, targetCps)) * 1000.0);
            if (idealDurationMs < 800) idealDurationMs = 800;

            long startMs = SubtitleDraftLine.ToMilliseconds(line.StartTime);
            line.EndTime = SubtitleDraftLine.FromMilliseconds(startMs + idealDurationMs);
            line.Content = line.RebuildLine();
        }

        var sb = new StringBuilder();
        foreach (var l in lines)
        {
            sb.AppendLine(l.Content);
            if (l is SrtDraftLine) sb.AppendLine();
        }

        return sb.ToString().TrimEnd();
    }

    public static string ConvertSentenceToWordByWord(string subtitleContent)
    {
        if (string.IsNullOrWhiteSpace(subtitleContent)) return string.Empty;

        var lines = SubtitleDraftParser.Parse(subtitleContent);
        if (lines.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        int srtIndex = 1;

        foreach (var line in lines)
        {
            string text = line is AssDraftLine ass ? ass.DialogText : (line is SrtDraftLine srt ? srt.Text : "");
            if (string.IsNullOrWhiteSpace(text)) continue;

            var words = text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;

            long startMs = SubtitleDraftLine.ToMilliseconds(line.StartTime);
            long endMs = SubtitleDraftLine.ToMilliseconds(line.EndTime);
            long totalDuration = Math.Max(100, endMs - startMs);
            long perWordDuration = totalDuration / words.Length;

            for (int w = 0; w < words.Length; w++)
            {
                long wStart = startMs + (w * perWordDuration);
                long wEnd = (w == words.Length - 1) ? endMs : wStart + perWordDuration;

                var wStartTime = TimeSpan.FromMilliseconds(wStart);
                var wEndTime = TimeSpan.FromMilliseconds(wEnd);
                var wordText = words[w];

                if (line is AssDraftLine originalAss)
                {
                    sb.AppendLine($"Dialogue: {originalAss.Layer},{SubtitleDraftLine.FormatAssTime(wStartTime)},{SubtitleDraftLine.FormatAssTime(wEndTime)},{originalAss.Style},{originalAss.Name},{originalAss.MarginL},{originalAss.MarginR},{originalAss.MarginV},{originalAss.Effect},{wordText}");
                }
                else
                {
                    sb.AppendLine(srtIndex.ToString());
                    sb.AppendLine($"{SubtitleDraftLine.FormatSrtTime(wStartTime)} --> {SubtitleDraftLine.FormatSrtTime(wEndTime)}");
                    sb.AppendLine(wordText);
                    sb.AppendLine();
                    srtIndex++;
                }
            }
        }

        return sb.ToString().TrimEnd();
    }
}

