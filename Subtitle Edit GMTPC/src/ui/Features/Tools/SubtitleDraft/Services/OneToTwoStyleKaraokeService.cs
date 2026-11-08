using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class OneToTwoStyleKaraokeService
{
    public enum OneToTwoLayoutMode
    {
        TopBottom = 0,
        Top1Top2 = 1,
        Bottom1Bottom2 = 2
    }

    public class OneToTwoResult
    {
        public string Output { get; set; } = string.Empty;
        public string VerseStats { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public int TotalDialogues { get; set; }
    }

    private class ParsedDialogue
    {
        public string Raw { get; set; } = string.Empty;
        public string Layer { get; set; } = "0";
        public long StartMs { get; set; }
        public long EndMs { get; set; }
        public string Style { get; set; } = "Default";
        public string Name { get; set; } = string.Empty;
        public string MarginL { get; set; } = "0000";
        public string MarginR { get; set; } = "0000";
        public string MarginV { get; set; } = "0000";
        public string Effect { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    private class DialogueCalc
    {
        public ParsedDialogue Original { get; set; } = new();
        public int VerseIndex { get; set; }
        public int LineIndexInVerse { get; set; }
        public bool IsTop { get; set; }
        public string AssignedStyle { get; set; } = string.Empty;
        public int AssignedMarginV { get; set; }
        public long NewStartMs { get; set; }
        public long NewEndMs { get; set; }
        public long LeadTimeMs { get; set; }
    }

    public static OneToTwoResult Process(
        string rawInput,
        int vertical1,
        int vertical2,
        int overlapMs,
        string styleName1,
        string styleName2,
        bool compensateK,
        OneToTwoLayoutMode layoutMode = OneToTwoLayoutMode.TopBottom)
    {
        var result = new OneToTwoResult();
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return result;
        }

        if (vertical1 <= 0)
        {
            vertical1 = layoutMode switch
            {
                OneToTwoLayoutMode.Top1Top2 => 35,
                OneToTwoLayoutMode.Bottom1Bottom2 => 65,
                _ => 70
            };
        }
        if (vertical2 <= 0)
        {
            vertical2 = layoutMode switch
            {
                OneToTwoLayoutMode.Top1Top2 => 75,
                OneToTwoLayoutMode.Bottom1Bottom2 => 25,
                _ => 25
            };
        }
        if (overlapMs < 0) overlapMs = 1200;
        if (string.IsNullOrWhiteSpace(styleName1))
        {
            styleName1 = layoutMode switch
            {
                OneToTwoLayoutMode.Top1Top2 => "Karaoke_Top1",
                OneToTwoLayoutMode.Bottom1Bottom2 => "Karaoke_Bottom1",
                _ => "Karaoke_Top"
            };
        }
        if (string.IsNullOrWhiteSpace(styleName2))
        {
            styleName2 = layoutMode switch
            {
                OneToTwoLayoutMode.Top1Top2 => "Karaoke_Top2",
                OneToTwoLayoutMode.Bottom1Bottom2 => "Karaoke_Bottom2",
                _ => "Karaoke_Bottom"
            };
        }

        var lines = rawInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var headerLines = new List<string>();
        var tokens = new List<(bool isVerse, bool isDiag, string raw, ParsedDialogue? diag)>();
        bool hasDialogueStarted = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (!hasDialogueStarted)
            {
                if (IsVerseMarker(trimmed) || IsDialogue(trimmed))
                {
                    hasDialogueStarted = true;
                }
                else
                {
                    headerLines.Add(line);
                    continue;
                }
            }

            if (IsVerseMarker(trimmed))
            {
                tokens.Add((true, false, line, null));
            }
            else if (IsDialogue(trimmed))
            {
                var diag = ParseDialogue(trimmed);
                if (diag != null)
                {
                    tokens.Add((false, true, line, diag));
                }
                else
                {
                    tokens.Add((false, false, line, null));
                }
            }
            else
            {
                tokens.Add((false, false, line, null));
            }
        }

        var dialogues = new List<DialogueCalc>();
        int currentVerse = 1;
        int lineInVerse = 0;

        foreach (var t in tokens)
        {
            if (t.isVerse)
            {
                currentVerse++;
                lineInVerse = 0;
                continue;
            }

            if (t.isDiag && t.diag != null)
            {
                bool isTop = (lineInVerse % 2 == 0);
                dialogues.Add(new DialogueCalc
                {
                    Original = t.diag,
                    VerseIndex = currentVerse,
                    LineIndexInVerse = lineInVerse,
                    IsTop = isTop,
                    AssignedStyle = isTop ? styleName1 : styleName2,
                    AssignedMarginV = isTop ? vertical1 : vertical2,
                    NewStartMs = t.diag.StartMs,
                    NewEndMs = t.diag.EndMs
                });
                lineInVerse++;
            }
        }

        result.TotalDialogues = dialogues.Count;
        if (dialogues.Count == 0)
        {
            result.Output = rawInput;
            return result;
        }

        // Calculate overlap
        for (int i = 0; i < dialogues.Count; i++)
        {
            var cur = dialogues[i];
            long origStart = cur.Original.StartMs;
            long origEnd = cur.Original.EndMs;

            long safeMinStartMs = 0;
            for (int j = i - 1; j >= 0; j--)
            {
                if (dialogues[j].IsTop == cur.IsTop)
                {
                    safeMinStartMs = dialogues[j].NewEndMs;
                    break;
                }
            }

            long targetStartMs;
            if (i == 0)
            {
                targetStartMs = Math.Max(0, origStart - overlapMs);
            }
            else
            {
                var prev = dialogues[i - 1];
                if (cur.VerseIndex > prev.VerseIndex && (origStart - prev.Original.EndMs >= 2500))
                {
                    targetStartMs = Math.Max(prev.Original.EndMs, origStart - overlapMs);
                }
                else
                {
                    targetStartMs = origStart - overlapMs;
                }
            }

            long resolvedStartMs = Math.Max(safeMinStartMs, targetStartMs);
            resolvedStartMs = Math.Max(0, resolvedStartMs);
            if (resolvedStartMs > origStart)
            {
                resolvedStartMs = origStart;
            }

            cur.NewStartMs = resolvedStartMs;
            cur.NewEndMs = origEnd;
            cur.LeadTimeMs = Math.Max(0, origStart - resolvedStartMs);
        }

        int topCount = 0;
        int bottomCount = 0;
        var formattedLines = new Dictionary<ParsedDialogue, string>();

        foreach (var d in dialogues)
        {
            if (d.IsTop) topCount++; else bottomCount++;

            string startStr = KaraokeSyncService.MsToAssTime(d.NewStartMs);
            string endStr = KaraokeSyncService.MsToAssTime(d.NewEndMs);

            string text = d.Original.Text;
            if (compensateK && d.LeadTimeMs > 0 && ContainsKaraokeTag(text))
            {
                int leadCs = (int)Math.Round(d.LeadTimeMs / 10.0);
                if (leadCs > 0)
                {
                    text = $"{{\\k{leadCs}}}{text}";
                }
            }

            formattedLines[d.Original] = $"Dialogue: {d.Original.Layer},{startStr},{endStr},{d.AssignedStyle},{d.Original.Name},{d.Original.MarginL},{d.Original.MarginR},{d.AssignedMarginV},{d.Original.Effect},{text}";
        }

        var sb = new StringBuilder();
        sb.AppendLine(EnsureAssHeaderAndStyles(headerLines, styleName1, vertical1, styleName2, vertical2, layoutMode));

        foreach (var t in tokens)
        {
            if (t.isVerse)
            {
                sb.AppendLine($"; {t.raw}");
            }
            else if (t.isDiag && t.diag != null && formattedLines.TryGetValue(t.diag, out var fl))
            {
                sb.AppendLine(fl);
            }
            else
            {
                sb.AppendLine(t.raw);
            }
        }

        string modeLabel1 = layoutMode switch
        {
            OneToTwoLayoutMode.Top1Top2 => "Top 1",
            OneToTwoLayoutMode.Bottom1Bottom2 => "Bottom 1",
            _ => "Top"
        };
        string modeLabel2 = layoutMode switch
        {
            OneToTwoLayoutMode.Top1Top2 => "Top 2",
            OneToTwoLayoutMode.Bottom1Bottom2 => "Bottom 2",
            _ => "Bottom"
        };

        result.Output = sb.ToString().TrimEnd();
        result.VerseStats = $"📊 Verse: {currentVerse} | Dòng: {dialogues.Count} ({modeLabel1}: {topCount}, {modeLabel2}: {bottomCount})";
        result.Summary = $"✅ Hoàn thành 2-Style Karaoke: {currentVerse} Verse, {dialogues.Count} câu ({topCount} {modeLabel1} V:{vertical1}, {bottomCount} {modeLabel2} V:{vertical2}), Overlap: {overlapMs}ms{(compensateK ? ", Bù thẻ {\\k} chờ: BẬT" : "")}";
        return result;
    }

    public static string AutoDetectVerses(string raw, long autoGapThresholdMs = 3500)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;

        var lines = raw.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var newLines = new List<string>();
        ParsedDialogue? prev = null;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (IsVerseMarker(trimmed))
            {
                newLines.Add(line);
                prev = null;
                continue;
            }

            if (IsDialogue(trimmed))
            {
                var cur = ParseDialogue(trimmed);
                if (cur != null)
                {
                    if (prev != null)
                    {
                        long gapMs = cur.StartMs - prev.EndMs;
                        if (gapMs >= autoGapThresholdMs)
                        {
                            newLines.Add($"+ Verse (Dạo {gapMs / 1000.0:0.#}s)");
                        }
                    }
                    prev = cur;
                }
            }

            newLines.Add(line);
        }

        return string.Join("\r\n", newLines);
    }

    private static bool IsVerseMarker(string t) =>
        t.StartsWith("+") || t.StartsWith("[Verse", StringComparison.OrdinalIgnoreCase) ||
        t.StartsWith("---") || t.StartsWith("===") || t.StartsWith("## Verse", StringComparison.OrdinalIgnoreCase);

    private static bool IsDialogue(string t)
    {
        if (t.StartsWith("+")) t = t.Substring(1).TrimStart();
        return t.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase) ||
               t.StartsWith("Dialogue :", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsKaraokeTag(string text) =>
        text.IndexOf("{\\k", StringComparison.OrdinalIgnoreCase) >= 0 ||
        text.IndexOf("{\\kf", StringComparison.OrdinalIgnoreCase) >= 0 ||
        text.IndexOf("{\\ko", StringComparison.OrdinalIgnoreCase) >= 0 ||
        text.IndexOf("{\\K", StringComparison.Ordinal) >= 0;

    private static ParsedDialogue? ParseDialogue(string line)
    {
        try
        {
            int colonIdx = line.IndexOf("Dialogue:", StringComparison.OrdinalIgnoreCase);
            if (colonIdx < 0) return null;

            string rest = line.Substring(colonIdx + 9).TrimStart();
            var parts = new List<string>();
            var cur = new StringBuilder();
            int commaCount = 0;

            for (int i = 0; i < rest.Length; i++)
            {
                char c = rest[i];
                if (c == ',' && commaCount < 9)
                {
                    parts.Add(cur.ToString());
                    cur.Clear();
                    commaCount++;
                }
                else
                {
                    cur.Append(c);
                }
            }
            parts.Add(cur.ToString());
            if (parts.Count < 10) return null;

            return new ParsedDialogue
            {
                Raw = line,
                Layer = parts[0].Trim(),
                StartMs = KaraokeSyncService.ParseTimeToMs(parts[1].Trim()),
                EndMs = KaraokeSyncService.ParseTimeToMs(parts[2].Trim()),
                Style = parts[3].Trim(),
                Name = parts[4].Trim(),
                MarginL = parts[5].Trim(),
                MarginR = parts[6].Trim(),
                MarginV = parts[7].Trim(),
                Effect = parts[8].Trim(),
                Text = parts[9]
            };
        }
        catch
        {
            return null;
        }
    }

    private static string EnsureAssHeaderAndStyles(List<string> headers, string s1, int v1, string s2, int v2, OneToTwoLayoutMode layoutMode = OneToTwoLayoutMode.TopBottom)
    {
        if (headers.Count > 0 && headers.Any(h => h.Contains("[V4+ Styles]", StringComparison.OrdinalIgnoreCase)))
        {
            return string.Join("\r\n", headers);
        }

        int align1 = (layoutMode == OneToTwoLayoutMode.Bottom1Bottom2) ? 2 : 8;
        int align2 = (layoutMode == OneToTwoLayoutMode.Top1Top2) ? 8 : 2;

        var sb = new StringBuilder();
        sb.AppendLine("[Script Info]");
        sb.AppendLine("; Script generated by Subtitle Draft GMTPC");
        sb.AppendLine("ScriptType: v4.00+");
        sb.AppendLine("PlayResX: 1920");
        sb.AppendLine("PlayResY: 1080");
        sb.AppendLine("ScaledBorderAndShadow: yes");
        sb.AppendLine();
        sb.AppendLine("[V4+ Styles]");
        sb.AppendLine("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
        sb.AppendLine($"Style: {s1},Arial,54,&H00FFFFFF,&H000000FF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,3,2,{align1},30,30,{v1},1");
        sb.AppendLine($"Style: {s2},Arial,54,&H00FFFFFF,&H000000FF,&H00000000,&H80000000,-1,0,0,0,100,100,0,0,1,3,2,{align2},30,30,{v2},1");
        sb.AppendLine();
        sb.AppendLine("[Events]");
        sb.AppendLine("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
        return sb.ToString().TrimEnd();
    }
}

