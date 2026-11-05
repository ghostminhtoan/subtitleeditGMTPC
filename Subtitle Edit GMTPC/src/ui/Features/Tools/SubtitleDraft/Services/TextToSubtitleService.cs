using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public class AutoSplitOptions
{
    public bool Enabled { get; set; } = false;
    public bool SplitComma { get; set; } = true;
    public bool SplitPeriod { get; set; } = true;
    public bool SplitExclamation { get; set; } = true;
    public bool SplitQuestion { get; set; } = true;
    public bool SplitColon { get; set; } = false;
    public bool SplitEllipsis { get; set; } = true;
    public bool SplitQuote { get; set; } = false;
    public bool SplitSlash { get; set; } = false;
    public bool SplitBackslash { get; set; } = false;
    public bool SplitPipe { get; set; } = false;
    public bool SplitHyphen { get; set; } = false;
    public bool SplitEnDash { get; set; } = false;
    public bool KeepOutlineNumberedTogether { get; set; } = true;
}

public class TextSubSegmentItem
{
    public string Text { get; set; } = string.Empty;
    public bool IsAutoSplitSentenceBreak { get; set; } = true;
    public string Layer { get; set; } = "0";
    public string Style { get; set; } = "Default";
    public string Actor { get; set; } = string.Empty;
    public string MarginL { get; set; } = "0";
    public string MarginR { get; set; } = "0";
    public string MarginV { get; set; } = "0";
    public string Effect { get; set; } = string.Empty;

    public TextSubSegmentItem() { }

    public TextSubSegmentItem(string text, bool isAutoSplitSentenceBreak = true)
    {
        Text = text ?? string.Empty;
        IsAutoSplitSentenceBreak = isAutoSplitSentenceBreak;
    }
}

public class ActorStyleItem
{
    public string Tag { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;
    public string StyleName { get; set; } = string.Empty;
    public string StyleDefinition { get; set; } = "UVN Van,55,&H00FFFFFF,&H0000FFFF,&H00FF3000,&H00000000,-1,0,0,0,100,100,0,0,1,1,1,2,10,10,10,1";

    public ActorStyleItem() { }

    public ActorStyleItem(string tag, string actorName, string styleName, string? styleDef = null)
    {
        Tag = tag ?? string.Empty;
        ActorName = actorName ?? string.Empty;
        StyleName = styleName ?? string.Empty;
        if (!string.IsNullOrEmpty(styleDef))
        {
            StyleDefinition = styleDef;
        }
    }
}

public static class TextToSubtitleService
{
    public static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mr", "Mrs", "Ms", "Dr", "Prof", "Sr", "Jr",
        "PhD", "MD", "BA", "MA", "BSc", "MSc", "LLB", "JD",
        "St", "Ave", "Blvd", "Rd", "Ln", "Ct", "Pl",
        "Mt", "Ft", "Pres", "Sec", "Gen", "Col", "Lt", "Maj", "Capt", "Sgt",
        "Jan", "Feb", "Mar", "Apr", "Jun", "Jul", "Aug", "Sep", "Sept", "Oct", "Nov", "Dec",
        "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat",
        "AM", "PM", "am", "pm",
        "vs", "etc", "al", "nr", "no", "vol", "ed", "pp", "p", "cf", "ca",
        "Inc", "Ltd", "Corp", "Co", "Dept", "Univ", "Assn", "Intl"
    };

    private static readonly HashSet<string> ActorBlacklist = new(StringComparer.OrdinalIgnoreCase)
    {
        "Thứ nhất", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy", "Thứ 1", "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5",
        "Lưu ý", "Ghi chú", "Ví dụ", "Nguồn", "Tra cứu", "Dịch", "Dịch nghĩa", "Link", "Website",
        "Note", "Notes", "Source", "Sources", "Ref", "Reference", "Example", "Ex", "Warning", "Update", "PS",
        "Format", "Style", "Dialogue", "Comment", "Script", "Events", "Info", "Title"
    };

    // =========================================================================
    // TOKENIZING & CORE SEGMENTATION
    // =========================================================================

    public static List<TextSubSegmentItem> SplitTextIntoSegmentItems(
        string text,
        int maxChars,
        int maxWords,
        bool ignorePunctuation,
        bool keepContinuous,
        bool autoBreak,
        AutoSplitOptions? autoSplitOptions)
    {
        var segments = new List<TextSubSegmentItem>();
        if (string.IsNullOrWhiteSpace(text)) return segments;

        autoSplitOptions ??= new AutoSplitOptions { Enabled = autoBreak };
        autoSplitOptions.Enabled = autoBreak;

        text = Regex.Replace(text.Trim(), @"\s+", " ").Trim();
        if (text.Length == 0) return segments;

        if (maxChars <= 0 && maxWords <= 0)
        {
            maxChars = 500;
        }

        var rawTokens = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (rawTokens.Length == 0) return segments;

        var currentTokens = new List<string>();
        int currentEffectiveCharCount = 0;

        for (int i = 0; i < rawTokens.Length; i++)
        {
            string token = rawTokens[i];
            if (string.IsNullOrWhiteSpace(token)) continue;

            string cleanWord = token.Trim(',', '.', '!', '?', ';', ':', '…', '\"', '\'', '(', ')', '[', ']', '{', '}', '-', '~', '“', '”', '‘', '’');
            int tokenEffectiveLen = ignorePunctuation && cleanWord.Length > 0 ? cleanWord.Length : token.Length;

            int spaceLen = currentTokens.Count == 0 ? 0 : 1;
            int candidateCharCount = currentEffectiveCharCount + spaceLen + tokenEffectiveLen;
            int candidateWordCount = currentTokens.Count + 1;

            bool exceedChars = maxChars > 0 && currentTokens.Count > 0 && candidateCharCount > maxChars;
            bool exceedWords = maxWords > 0 && currentTokens.Count > 0 && candidateWordCount > maxWords;

            bool currentIsOnlyOutline = false;
            if (autoSplitOptions.KeepOutlineNumberedTogether && currentTokens.Count > 0)
            {
                if (currentTokens.Count == 1 && (IsOutlineItemMarker(currentTokens[0]) || IsOutlineNumberOrLetter(currentTokens[0])))
                {
                    currentIsOnlyOutline = true;
                }
                else if (currentTokens.Count == 2 && IsOutlineNumberOrLetter(currentTokens[0]) && (currentTokens[1] is "-" or "–" or "—" or ":"))
                {
                    currentIsOnlyOutline = true;
                }
            }

            if ((exceedChars || exceedWords) && !currentIsOnlyOutline)
            {
                string segText = string.Join(" ", currentTokens).Trim();
                if (!string.IsNullOrEmpty(segText))
                {
                    segments.Add(new TextSubSegmentItem(segText, isAutoSplitSentenceBreak: false));
                }
                currentTokens.Clear();
                currentEffectiveCharCount = 0;
            }

            currentTokens.Add(token);
            currentEffectiveCharCount += (currentTokens.Count == 1 ? tokenEffectiveLen : (1 + tokenEffectiveLen));

            if (autoBreak && ShouldBreakAtToken(rawTokens, i, autoSplitOptions))
            {
                string segText = string.Join(" ", currentTokens).Trim();
                if (!string.IsNullOrEmpty(segText))
                {
                    segments.Add(new TextSubSegmentItem(segText, isAutoSplitSentenceBreak: true));
                }
                currentTokens.Clear();
                currentEffectiveCharCount = 0;
            }
        }

        if (currentTokens.Count > 0)
        {
            string segText = string.Join(" ", currentTokens).Trim();
            if (!string.IsNullOrEmpty(segText))
            {
                segments.Add(new TextSubSegmentItem(segText, isAutoSplitSentenceBreak: true));
            }
        }

        if (keepContinuous && segments.Count > 1)
        {
            var mergedSegments = new List<TextSubSegmentItem>();
            string currentMerged = string.Empty;
            bool currentBreakFlag = false;

            for (int i = 0; i < segments.Count; i++)
            {
                if (string.IsNullOrEmpty(currentMerged))
                {
                    currentMerged = segments[i].Text;
                    currentBreakFlag = segments[i].IsAutoSplitSentenceBreak;
                }
                else
                {
                    int mergedWords = currentMerged.Split(' ').Length + segments[i].Text.Split(' ').Length;
                    int mergedChars = currentMerged.Length + 1 + segments[i].Text.Length;
                    bool canMergeChars = maxChars <= 0 || mergedChars <= maxChars;
                    bool canMergeWords = maxWords <= 0 || mergedWords <= maxWords;

                    if (canMergeChars && canMergeWords)
                    {
                        currentMerged += " " + segments[i].Text;
                        currentBreakFlag = segments[i].IsAutoSplitSentenceBreak;
                    }
                    else
                    {
                        mergedSegments.Add(new TextSubSegmentItem(currentMerged, currentBreakFlag));
                        currentMerged = segments[i].Text;
                        currentBreakFlag = segments[i].IsAutoSplitSentenceBreak;
                    }
                }

                bool endsWithSentencePunct = IsSentenceEndPunctuation(currentMerged, autoSplitOptions);
                if (endsWithSentencePunct || i == segments.Count - 1)
                {
                    mergedSegments.Add(new TextSubSegmentItem(currentMerged, endsWithSentencePunct || currentBreakFlag));
                    currentMerged = string.Empty;
                }
            }

            if (!string.IsNullOrEmpty(currentMerged))
            {
                mergedSegments.Add(new TextSubSegmentItem(currentMerged, currentBreakFlag));
            }

            segments = mergedSegments;
        }

        // Clean-up guard: Không để dấu câu đứng riêng một mình
        var cleanedSegments = new List<TextSubSegmentItem>();
        for (int i = 0; i < segments.Count; i++)
        {
            string seg = segments[i].Text.Trim();
            if (string.IsNullOrEmpty(seg)) continue;

            bool hasLetterOrDigit = seg.Any(char.IsLetterOrDigit);

            if (!hasLetterOrDigit && cleanedSegments.Count > 0)
            {
                var prev = cleanedSegments[^1];
                prev.Text += seg;
                if (autoBreak && IsSentenceEndPunctuation(prev.Text, autoSplitOptions))
                {
                    prev.IsAutoSplitSentenceBreak = true;
                }
                continue;
            }

            if ((seg.StartsWith(',') || seg.StartsWith('.') || seg.StartsWith('!') || seg.StartsWith('?') || seg.StartsWith(';') || seg.StartsWith(':') ||
                 seg.StartsWith('/') || seg.StartsWith('\\') || seg.StartsWith('|')) && cleanedSegments.Count > 0)
            {
                int punctEnd = 0;
                while (punctEnd < seg.Length && (seg[punctEnd] is ',' or '.' or '!' or '?' or ';' or ':' or '/' or '\\' or '|' || char.IsWhiteSpace(seg[punctEnd])))
                {
                    punctEnd++;
                }
                string leadingPunct = seg[..punctEnd].Trim();
                string restText = seg[punctEnd..].Trim();

                var prev = cleanedSegments[^1];
                prev.Text += leadingPunct;
                if (autoBreak && IsSentenceEndPunctuation(prev.Text, autoSplitOptions))
                {
                    prev.IsAutoSplitSentenceBreak = true;
                }
                if (!string.IsNullOrEmpty(restText))
                {
                    cleanedSegments.Add(new TextSubSegmentItem(restText, segments[i].IsAutoSplitSentenceBreak));
                }
                continue;
            }

            cleanedSegments.Add(new TextSubSegmentItem(seg, segments[i].IsAutoSplitSentenceBreak));
        }

        return cleanedSegments;
    }

    public static bool IsOutlineItemMarker(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        string trimmed = token.Trim();
        return Regex.IsMatch(trimmed, @"^(?:\(?\d+\)?|\(?[IVXLCDMivxlcdm]+\)?|\(?[a-zA-Z]\)?)(?:\.|\:|[\-–—])$");
    }

    public static bool IsOutlineNumberOrLetter(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        string clean = token.Trim().Trim('(', ')', '[', ']');
        if (Regex.IsMatch(clean, @"^\d+$")) return true;
        if (Regex.IsMatch(clean, @"^(?i:X{0,4}(?:IX|IV|V?I{0,3})|XL|L)$") && clean.Length > 0) return true;
        if (clean.Length == 1 && char.IsLetter(clean[0])) return true;
        return false;
    }

    public static bool IsPartOfOutlineMarker(string[] tokens, int index)
    {
        if (tokens == null || index < 0 || index >= tokens.Length) return false;
        string current = tokens[index];

        if (IsOutlineItemMarker(current)) return true;

        if (index > 0 && (current is "-" or "–" or "—" or ":"))
        {
            if (IsOutlineNumberOrLetter(tokens[index - 1]))
            {
                return true;
            }
        }
        return false;
    }

    public static bool ShouldBreakAtToken(string[] tokens, int index, AutoSplitOptions options)
    {
        if (options == null || !options.Enabled) return false;
        if (tokens == null || index < 0 || index >= tokens.Length) return false;

        string token = tokens[index];
        if (string.IsNullOrWhiteSpace(token)) return false;

        if (options.KeepOutlineNumberedTogether && IsPartOfOutlineMarker(tokens, index))
        {
            return false;
        }

        string? nextToken = index + 1 < tokens.Length ? tokens[index + 1] : null;

        if (options.SplitEllipsis && (token.EndsWith("...") || token.EndsWith("…") || token.EndsWith("..")))
        {
            return true;
        }

        if (options.SplitPeriod && token.EndsWith('.') && !token.EndsWith("...") && !token.EndsWith("…"))
        {
            string cleanWord = token.TrimEnd('.');
            if (!string.IsNullOrEmpty(cleanWord) && (Abbreviations.Contains(cleanWord) || IsIndexOrOutlineMarker(cleanWord)))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(nextToken))
            {
                string nextClean = nextToken.Trim('(', '[', '\"', '\'', '“', '‘');
                if (!string.IsNullOrEmpty(nextClean) && char.IsLower(nextClean[0]))
                {
                    return false;
                }
            }
            return true;
        }

        if (options.SplitExclamation && (token.EndsWith('!') || token.EndsWith('！'))) return true;
        if (options.SplitQuestion && (token.EndsWith('?') || token.EndsWith('？'))) return true;
        if (options.SplitColon && (token.EndsWith(':') || token.EndsWith('：') || token == ":")) return true;
        if (options.SplitComma && (token.EndsWith(',') || token.EndsWith('，') || token == ",")) return true;
        if (options.SplitQuote && (token.EndsWith('\"') || token.EndsWith('”') || token.EndsWith('“') || token.EndsWith('»') || token.EndsWith('«'))) return true;

        if (options.SplitSlash && (token.EndsWith('/') || token == "/"))
        {
            if (!token.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !token.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (options.SplitBackslash && (token.EndsWith('\\') || token == "\\")) return true;
        if (options.SplitPipe && (token.EndsWith('|') || token == "|")) return true;
        if (options.SplitHyphen && (token.EndsWith('-') || token == "-")) return true;
        if (options.SplitEnDash && (token.EndsWith('–') || token.EndsWith('—') || token is "–" or "—")) return true;

        string trimmedPunct = token.TrimEnd('\"', '\'', '”', '’', ')', ']', '}', '»');
        if (trimmedPunct.Length > 0 && trimmedPunct.Length < token.Length)
        {
            if (options.SplitEllipsis && (trimmedPunct.EndsWith("...") || trimmedPunct.EndsWith("…"))) return true;
            if (options.SplitExclamation && (trimmedPunct.EndsWith('!') || trimmedPunct.EndsWith('！'))) return true;
            if (options.SplitQuestion && (trimmedPunct.EndsWith('?') || trimmedPunct.EndsWith('？'))) return true;
            if (options.SplitColon && (trimmedPunct.EndsWith(':') || trimmedPunct.EndsWith('：'))) return true;
            if (options.SplitComma && (trimmedPunct.EndsWith(',') || trimmedPunct.EndsWith('，'))) return true;
            if (options.SplitPeriod && trimmedPunct.EndsWith('.') && !trimmedPunct.EndsWith("...") && !trimmedPunct.EndsWith("…"))
            {
                string clean = trimmedPunct.TrimEnd('.');
                if (string.IsNullOrEmpty(clean) || (!Abbreviations.Contains(clean) && !IsIndexOrOutlineMarker(clean)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsSentenceEndPunctuation(string str, AutoSplitOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(str)) return false;
        string trimmed = str.TrimEnd();
        if (trimmed.Length == 0) return false;

        if (options != null && options.Enabled)
        {
            var tokens = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0)
            {
                return ShouldBreakAtToken(tokens, tokens.Length - 1, options);
            }
        }

        char last = trimmed[^1];
        if (last is '!' or '?' or ':' or '。' || trimmed.EndsWith('…') || trimmed.EndsWith("..."))
        {
            return true;
        }
        if (last == '.')
        {
            string wordBefore = ExtractWordBefore(trimmed, trimmed.Length - 1);
            if (!string.IsNullOrEmpty(wordBefore))
            {
                if (Abbreviations.Contains(wordBefore) || IsIndexOrOutlineMarker(wordBefore))
                {
                    return false;
                }
            }
            return true;
        }
        return false;
    }

    public static string ExtractWordBefore(string text, int pos)
    {
        if (string.IsNullOrEmpty(text) || pos <= 0 || pos > text.Length) return string.Empty;
        int start = pos - 1;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1]) && text[start - 1] is not ('.' or ':' or '?' or '!' or ';'))
        {
            start--;
        }
        if (start >= pos) return string.Empty;
        return text[start..pos].Trim();
    }

    public static bool IsIndexOrOutlineMarker(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        string clean = token.Trim().TrimStart('(', '[', '{', '§', '#', '-', '*').TrimEnd(')', ']', '}');
        if (string.IsNullOrEmpty(clean)) return false;

        if (Regex.IsMatch(clean, @"^\d+(\.\d+)*$")) return true;
        if (Regex.IsMatch(clean, @"^(?i:X{0,4}(?:IX|IV|V?I{0,3})|XL|L)$") && clean.Length > 0) return true;
        if (clean.Length == 1 && char.IsLetter(clean[0])) return true;
        if (Regex.IsMatch(clean, @"^[a-zA-Z]{1,3}\d{1,4}$")) return true;
        if (Regex.IsMatch(clean, @"^\d{1,4}[a-zA-Z]{1,3}$")) return true;
        if (Regex.IsMatch(clean, @"^[a-zA-Z0-9]+(\.[a-zA-Z0-9]+)+$")) return true;

        return false;
    }

    public static int CountCharacters(string text, bool ignorePunctuation)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        if (ignorePunctuation)
        {
            int count = 0;
            foreach (char c in text)
            {
                if (!IsPunctuation(c) && !char.IsWhiteSpace(c))
                {
                    count++;
                }
            }
            return count;
        }
        return text.Length;
    }

    public static bool IsPunctuation(char c)
    {
        return "()-[]:;,.!?'\u201C\u201D\u2018\u2019\u2026\u2014\u2013\"".IndexOf(c) >= 0;
    }

    // =========================================================================
    // BUILD OUTPUT & STATS
    // =========================================================================

    public static string BuildAssOutput(
        List<TextSubSegmentItem> segments,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs,
        TimeSpan? initialStart = null)
    {
        if (segments == null || segments.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        TimeSpan currentTime = initialStart ?? TimeSpan.Zero;

        for (int i = 0; i < segments.Count; i++)
        {
            var item = segments[i];
            int charCount = CountCharacters(item.Text, ignorePunctuation);
            double durationSeconds = charCount / maxCps;
            if (durationSeconds < 0.2) durationSeconds = 0.2;
            var duration = TimeSpan.FromSeconds(durationSeconds);

            TimeSpan startTime = currentTime;
            TimeSpan endTime = startTime + duration;

            string startStr = SubtitleDraftLine.FormatAssTime(startTime);
            string endStr = SubtitleDraftLine.FormatAssTime(endTime);

            string layer = !string.IsNullOrWhiteSpace(item.Layer) ? item.Layer : "0";
            string style = !string.IsNullOrWhiteSpace(item.Style) ? item.Style : "Default";
            string actor = item.Actor ?? string.Empty;
            string ml = !string.IsNullOrWhiteSpace(item.MarginL) ? item.MarginL : "0";
            string mr = !string.IsNullOrWhiteSpace(item.MarginR) ? item.MarginR : "0";
            string mv = !string.IsNullOrWhiteSpace(item.MarginV) ? item.MarginV : "0";
            string eff = item.Effect ?? string.Empty;

            sb.AppendLine($"Dialogue: {layer},{startStr},{endStr},{style},{actor},{ml},{mr},{mv},{eff},{item.Text}");

            if (i < segments.Count - 1)
            {
                int nextGap = item.IsAutoSplitSentenceBreak ? sentenceGapMs : wordGapMs;
                currentTime = endTime + TimeSpan.FromMilliseconds(nextGap);
            }
        }

        return sb.ToString().TrimEnd();
    }

    public static string BuildSrtOutput(
        List<TextSubSegmentItem> segments,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs,
        TimeSpan? initialStart = null)
    {
        if (segments == null || segments.Count == 0) return string.Empty;

        var sb = new StringBuilder();
        TimeSpan currentTime = initialStart ?? TimeSpan.Zero;

        for (int i = 0; i < segments.Count; i++)
        {
            var item = segments[i];
            int charCount = CountCharacters(item.Text, ignorePunctuation);
            double durationSeconds = charCount / maxCps;
            if (durationSeconds < 0.2) durationSeconds = 0.2;
            var duration = TimeSpan.FromSeconds(durationSeconds);

            TimeSpan startTime = currentTime;
            TimeSpan endTime = startTime + duration;

            sb.AppendLine((i + 1).ToString());
            sb.AppendLine($"{SubtitleDraftLine.FormatSrtTime(startTime)} --> {SubtitleDraftLine.FormatSrtTime(endTime)}");
            sb.AppendLine(item.Text);
            sb.AppendLine();

            if (i < segments.Count - 1)
            {
                int nextGap = item.IsAutoSplitSentenceBreak ? sentenceGapMs : wordGapMs;
                currentTime = endTime + TimeSpan.FromMilliseconds(nextGap);
            }
        }

        return sb.ToString().TrimEnd();
    }

    public static string CalculateStats(
        List<TextSubSegmentItem> segments,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs)
    {
        if (segments == null || segments.Count == 0) return string.Empty;

        int totalChars = 0;
        int maxSegmentChars = 0;
        double avgCps = 0;

        foreach (var seg in segments)
        {
            int count = CountCharacters(seg.Text, ignorePunctuation);
            totalChars += count;
            if (count > maxSegmentChars) maxSegmentChars = count;
        }

        double totalDurationSec = totalChars / maxCps;
        double totalGapSec = 0;
        for (int i = 0; i < segments.Count - 1; i++)
        {
            int g = segments[i].IsAutoSplitSentenceBreak ? sentenceGapMs : wordGapMs;
            totalGapSec += g / 1000.0;
        }
        double totalTimeSec = totalDurationSec + totalGapSec;

        if (totalTimeSec > 0)
        {
            avgCps = totalChars / totalTimeSec;
        }

        var totalTime = TimeSpan.FromSeconds(totalTimeSec);

        return $"📊 {segments.Count} segments | Max: {maxSegmentChars} chars/segment | Tổng: {totalChars} chars | CPS trung bình: {avgCps:F1} | Tổng thời lượng: {SubtitleDraftLine.FormatAssTime(totalTime)}";
    }

    // =========================================================================
    // SUBTAB 1: TEXT TO SUBTITLE WRAPPER
    // =========================================================================

    public static (string output, string stats, List<TextSubSegmentItem> segments) ConvertTextToSubtitleFull(
        string inputText,
        int maxChars,
        int maxWords,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs,
        bool keepContinuous,
        bool autoBreak,
        bool eachLine,
        AutoSplitOptions? options)
    {
        if (string.IsNullOrWhiteSpace(inputText))
        {
            return (string.Empty, string.Empty, new List<TextSubSegmentItem>());
        }

        if (maxChars < 0) maxChars = 0;
        if (maxWords < 0) maxWords = 0;
        if (maxChars == 0 && maxWords == 0) maxChars = 500;
        if (maxCps < 1.0) maxCps = 17.0;
        if (wordGapMs < 0) wordGapMs = 0;
        if (sentenceGapMs < 0) sentenceGapMs = 0;

        options ??= new AutoSplitOptions { Enabled = autoBreak };

        List<TextSubSegmentItem> segments;

        if (eachLine)
        {
            var rawLines = inputText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var list = new List<string>();
            foreach (var rLine in rawLines)
            {
                var trimmed = rLine.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                {
                    list.Add(trimmed);
                }
            }

            if (options.KeepOutlineNumberedTogether && list.Count > 1)
            {
                var mergedList = new List<string>();
                for (int i = 0; i < list.Count; i++)
                {
                    string cur = list[i];
                    if (i + 1 < list.Count && (IsOutlineItemMarker(cur) || Regex.IsMatch(cur, @"^(?:\(?\d+\)?|\(?[IVXLCDMivxlcdm]+\)?|\(?[a-zA-Z]\)?)\s*[\-–—:]$")))
                    {
                        mergedList.Add(cur + " " + list[i + 1]);
                        i++;
                    }
                    else
                    {
                        mergedList.Add(cur);
                    }
                }
                list = mergedList;
            }

            segments = list.Select(s => new TextSubSegmentItem(s, isAutoSplitSentenceBreak: true)).ToList();
        }
        else
        {
            segments = SplitTextIntoSegmentItems(inputText, maxChars, maxWords, ignorePunctuation, keepContinuous, autoBreak, options);
        }

        string assOutput = BuildAssOutput(segments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs);
        string stats = CalculateStats(segments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs);

        return (assOutput, stats, segments);
    }

    // =========================================================================
    // SUBTAB 2: TEXT TO SUBTITLE WITH ACTOR
    // =========================================================================

    public static List<ActorStyleItem> ScanActorsFromText(string text, string stylePrefix = "Style ", string actorPrefix = "Actor ")
    {
        var result = new List<ActorStyleItem>();
        if (string.IsNullOrWhiteSpace(text)) return result;

        var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var seenTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int index = 1;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            var match = Regex.Match(trimmed, @"^(?:\[([^\]]+)\]|([^:：]+))\s*[:：]");
            if (!match.Success) continue;

            string tag = (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value).Trim();
            if (string.IsNullOrEmpty(tag) || tag.Length > 40) continue;
            if (ActorBlacklist.Contains(tag)) continue;
            if (seenTags.Contains(tag)) continue;

            seenTags.Add(tag);
            result.Add(new ActorStyleItem(
                tag: tag,
                actorName: $"{actorPrefix}{tag}",
                styleName: $"{stylePrefix}{index++}"
            ));
        }

        return result;
    }

    public static (string output, string stats, List<TextSubSegmentItem> segments) ConvertTextWithActors(
        string inputText,
        IEnumerable<ActorStyleItem> actors,
        int maxChars,
        int maxWords,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs,
        bool keepContinuous,
        bool autoBreak,
        bool eachLine,
        AutoSplitOptions? options)
    {
        if (string.IsNullOrWhiteSpace(inputText))
        {
            return (string.Empty, string.Empty, new List<TextSubSegmentItem>());
        }

        var actorMap = actors?.ToDictionary(a => a.Tag, a => a, StringComparer.OrdinalIgnoreCase)
                       ?? new Dictionary<string, ActorStyleItem>(StringComparer.OrdinalIgnoreCase);

        var lines = inputText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var allSegments = new List<TextSubSegmentItem>();

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            string tag = string.Empty;
            string dialogue = trimmed;

            var match = Regex.Match(trimmed, @"^(?:\[([^\]]+)\]|([^:：]+))\s*[:：]\s*(.*)$");
            if (match.Success)
            {
                tag = (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value).Trim();
                dialogue = match.Groups[3].Value.Trim();
            }

            actorMap.TryGetValue(tag, out var actorInfo);
            string styleName = actorInfo?.StyleName ?? "Default";
            string actorName = actorInfo?.ActorName ?? tag;

            var (_, _, lineSegs) = ConvertTextToSubtitleFull(
                dialogue,
                maxChars,
                maxWords,
                maxCps,
                ignorePunctuation,
                wordGapMs,
                sentenceGapMs,
                keepContinuous,
                autoBreak,
                eachLine,
                options);

            foreach (var s in lineSegs)
            {
                s.Style = styleName;
                s.Actor = actorName;
                allSegments.Add(s);
            }
        }

        string output = BuildAssOutput(allSegments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs);
        string stats = CalculateStats(allSegments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs);

        return (output, stats, allSegments);
    }

    // =========================================================================
    // SUBTAB 3: MULTIPLE REPLACE
    // =========================================================================

    public class ReplaceRule
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public Regex? Pattern { get; set; }
    }

    public static List<ReplaceRule> ParseReplaceRules(string rulesText, bool matchCase, bool wholeWord)
    {
        var list = new List<ReplaceRule>();
        if (string.IsNullOrWhiteSpace(rulesText)) return list;

        var lines = rulesText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var l in lines)
        {
            var line = l.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;

            string from;
            string to;

            int idxDoublePipe = line.IndexOf("||", StringComparison.Ordinal);
            if (idxDoublePipe >= 0)
            {
                from = line[..idxDoublePipe].Trim();
                to = line[(idxDoublePipe + 2)..].Trim();
            }
            else
            {
                var parts = line.Split(new[] { '|', '\t' }, 2);
                if (parts.Length < 2) continue;
                from = parts[0].Trim();
                to = parts[1].Trim();
            }

            if (string.IsNullOrEmpty(from)) continue;

            var options = RegexOptions.CultureInvariant;
            if (!matchCase) options |= RegexOptions.IgnoreCase;

            string escaped = Regex.Escape(from);
            string regexString = wholeWord ? $@"\b{escaped}\b" : escaped;

            try
            {
                list.Add(new ReplaceRule
                {
                    From = from,
                    To = to,
                    Pattern = new Regex(regexString, options)
                });
            }
            catch
            {
                // Ignore invalid regex
            }
        }

        return list;
    }

    public static string ToggleReplaceDirection(string rulesText)
    {
        if (string.IsNullOrWhiteSpace(rulesText)) return string.Empty;

        var lines = rulesText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                sb.AppendLine(line);
                continue;
            }

            int idxDoublePipe = line.IndexOf("||", StringComparison.Ordinal);
            if (idxDoublePipe >= 0)
            {
                string f = line[..idxDoublePipe].Trim();
                string t = line[(idxDoublePipe + 2)..].Trim();
                sb.AppendLine($"{t}||{f}");
                continue;
            }

            var parts = line.Split(new[] { '|' }, 2);
            if (parts.Length == 2)
            {
                sb.AppendLine($"{parts[1].Trim()}||{parts[0].Trim()}");
            }
            else
            {
                sb.AppendLine(line);
            }
        }

        return sb.ToString().TrimEnd();
    }

    public static string ApplyMultipleReplace(
        string inputText,
        string rulesText,
        bool matchCase,
        bool wholeWord,
        bool onlyDialogue,
        bool wrapAround,
        out int totalReplacements,
        out int ruleCount)
    {
        totalReplacements = 0;
        ruleCount = 0;
        if (string.IsNullOrEmpty(inputText)) return string.Empty;

        var rules = ParseReplaceRules(rulesText, matchCase, wholeWord);
        ruleCount = rules.Count;
        if (rules.Count == 0) return inputText;

        int count = 0;

        string ReplaceInText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string current = text;
            foreach (var rule in rules)
            {
                if (rule.Pattern == null) continue;
                int matches = rule.Pattern.Matches(current).Count;
                if (matches > 0)
                {
                    count += matches;
                    current = rule.Pattern.Replace(current, rule.To);
                }
            }
            return current;
        }

        var lines = inputText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (!onlyDialogue)
            {
                sb.AppendLine(ReplaceInText(line));
                continue;
            }

            // Only Dialogue: Kiểm tra dòng ASS Dialogue
            if (line.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                // ASS Dialogue format: Dialogue: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
                var commaParts = line.Split(new[] { ',' }, 10);
                if (commaParts.Length >= 10)
                {
                    string header = string.Join(",", commaParts.Take(9));
                    string textPart = commaParts[9];

                    // Bảo vệ thẻ ASS {...}
                    string replacedText = Regex.Replace(textPart, @"(\{[^}]*\})|([^{]+)", m =>
                    {
                        if (m.Groups[1].Success) return m.Groups[1].Value; // Thẻ giữ nguyên
                        return ReplaceInText(m.Groups[2].Value);
                    });

                    sb.AppendLine($"{header},{replacedText}");
                    continue;
                }
            }

            // Kiểm tra dòng SRT (bỏ qua dòng STT và dòng timecode -->)
            if (Regex.IsMatch(line.Trim(), @"^\d+$") || line.Contains("-->"))
            {
                sb.AppendLine(line);
                continue;
            }

            sb.AppendLine(ReplaceInText(line));
        }

        totalReplacements = count;
        return sb.ToString().TrimEnd();
    }

    // =========================================================================
    // SUBTAB 4: ADJUST DURATION
    // =========================================================================

    public static (string output, string stats) ConvertAdjustDuration(
        string inputSubtitle,
        int maxChars,
        int maxWords,
        double maxCps,
        bool ignorePunctuation,
        int wordGapMs,
        int sentenceGapMs,
        bool keepContinuous,
        bool autoBreak,
        bool eachLine,
        bool keepContent,
        AutoSplitOptions? options)
    {
        if (string.IsNullOrWhiteSpace(inputSubtitle)) return (string.Empty, string.Empty);

        var parsedLines = SubtitleDraftParser.Parse(inputSubtitle);
        if (parsedLines.Count == 0) return (string.Empty, string.Empty);

        TimeSpan initialStart = parsedLines[0].StartTime;
        var segments = new List<TextSubSegmentItem>();

        if (keepContent)
        {
            foreach (var l in parsedLines)
            {
                string txt = l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : l.OriginalText);
                if (string.IsNullOrWhiteSpace(txt)) continue;

                segments.Add(new TextSubSegmentItem(txt.Trim(), isAutoSplitSentenceBreak: true)
                {
                    Style = l is AssDraftLine a ? a.Style : "Default",
                    Actor = l is AssDraftLine a2 ? a2.Name : string.Empty
                });
            }
        }
        else
        {
            var sbText = new StringBuilder();
            foreach (var l in parsedLines)
            {
                string txt = l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : l.OriginalText);
                if (!string.IsNullOrWhiteSpace(txt))
                {
                    sbText.AppendLine(txt.Trim());
                }
            }

            var (_, _, splitSegs) = ConvertTextToSubtitleFull(
                sbText.ToString(),
                maxChars,
                maxWords,
                maxCps,
                ignorePunctuation,
                wordGapMs,
                sentenceGapMs,
                keepContinuous,
                autoBreak,
                eachLine,
                options);

            segments = splitSegs;
        }

        string output = BuildAssOutput(segments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs, initialStart);
        string stats = CalculateStats(segments, maxCps, ignorePunctuation, wordGapMs, sentenceGapMs);

        return (output, stats);
    }

    // =========================================================================
    // SUBTAB 5: SENTENCE TO WORD BY WORD
    // =========================================================================

    public static (string output, string stats) ConvertSentenceToWord(
        string inputSubtitle,
        int wordsPerSub,
        int wordGapMs,
        bool keepPunctuation,
        bool preserveSentenceGaps)
    {
        if (string.IsNullOrWhiteSpace(inputSubtitle)) return (string.Empty, string.Empty);
        if (wordsPerSub <= 0) wordsPerSub = 1;
        if (wordGapMs < 0) wordGapMs = 0;

        var parsedLines = SubtitleDraftParser.Parse(inputSubtitle);
        if (parsedLines.Count == 0) return (string.Empty, string.Empty);

        var resultItems = new List<TextSubSegmentItem>();
        var sb = new StringBuilder();
        int totalWordsCount = 0;

        TimeSpan currentBaseTime = parsedLines[0].StartTime;

        for (int lineIdx = 0; lineIdx < parsedLines.Count; lineIdx++)
        {
            var line = parsedLines[lineIdx];
            string fullSentence = line is AssDraftLine ass ? ass.DialogText : (line is SrtDraftLine srt ? srt.Text : line.OriginalText);
            if (string.IsNullOrWhiteSpace(fullSentence)) continue;

            TimeSpan sentenceDuration = line.EndTime - line.StartTime;
            if (sentenceDuration <= TimeSpan.Zero) sentenceDuration = TimeSpan.FromSeconds(2.0);

            var rawTokens = fullSentence.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (rawTokens.Length == 0) continue;

            // Nhóm tokens theo wordsPerSub
            var groups = new List<string>();
            for (int i = 0; i < rawTokens.Length; i += wordsPerSub)
            {
                var subWords = rawTokens.Skip(i).Take(wordsPerSub);
                string chunk = string.Join(" ", subWords);
                if (!keepPunctuation)
                {
                    chunk = chunk.Trim(',', '.', '!', '?', ';', ':', '…', '\"', '\'');
                }
                if (!string.IsNullOrWhiteSpace(chunk))
                {
                    groups.Add(chunk);
                }
            }

            if (groups.Count == 0) continue;

            // Tính tổng ký tự để chia thời lượng tỷ lệ
            int totalCharsInSentence = groups.Sum(g => Math.Max(g.Length, 1));
            double totalSentenceMs = sentenceDuration.TotalMilliseconds;

            // Phân bổ thời gian
            TimeSpan sentenceStart = preserveSentenceGaps ? line.StartTime : currentBaseTime;
            double currentOffsetMs = 0;

            for (int gIdx = 0; gIdx < groups.Count; gIdx++)
            {
                string groupText = groups[gIdx];
                int charLen = Math.Max(groupText.Length, 1);

                double durationFraction = (double)charLen / totalCharsInSentence;
                double chunkDurationMs = totalSentenceMs * durationFraction;
                if (chunkDurationMs < 100) chunkDurationMs = 100;

                var wStart = sentenceStart + TimeSpan.FromMilliseconds(currentOffsetMs);
                var wEnd = wStart + TimeSpan.FromMilliseconds(chunkDurationMs);

                string startStr = SubtitleDraftLine.FormatAssTime(wStart);
                string endStr = SubtitleDraftLine.FormatAssTime(wEnd);
                string style = line is AssDraftLine a ? a.Style : "Default";
                string actor = line is AssDraftLine a2 ? a2.Name : string.Empty;

                sb.AppendLine($"Dialogue: 0,{startStr},{endStr},{style},{actor},0,0,0,,{groupText}");
                totalWordsCount++;

                currentOffsetMs += chunkDurationMs + wordGapMs;
            }

            if (lineIdx < parsedLines.Count - 1)
            {
                if (preserveSentenceGaps)
                {
                    currentBaseTime = parsedLines[lineIdx + 1].StartTime;
                }
                else
                {
                    currentBaseTime = sentenceStart + TimeSpan.FromMilliseconds(currentOffsetMs);
                }
            }
        }

        string stats = $"🔤 {totalWordsCount} phân đoạn từ | {parsedLines.Count} câu gốc | Words/Sub: {wordsPerSub} | Gap: {wordGapMs}ms";
        return (sb.ToString().TrimEnd(), stats);
    }
}
