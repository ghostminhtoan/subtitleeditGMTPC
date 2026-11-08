#nullable disable
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services
{
    /// <summary>
    /// Service merge karaoke ASS: gop cac dong karaoke rieng le thanh cau hoan chinh voi {\k...} tags
    /// Quy tac:
    /// - Dau cau co ∞, cuoi cau khong co ∞ va ♫
    /// - Xoa dau ∞, xoa khoang cach, thay ♫ bang khoang cach
    /// - Them {\k...} voi thoi gian tinh bang centiseconds
    /// </summary>
    public class KaraokeMergeService
    {
        public static string ProcessKaraokeMerge(string input, bool includeKTags = true)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            var sb = new StringBuilder();
            var lines = input.Split(new[] { Environment.NewLine, "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            // Parse tat ca cac dong Dialogue
            var parsedLines = new List<ParsedDialogueLine>();
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("Dialogue :", StringComparison.OrdinalIgnoreCase))
                {
                    var parsed = ParseDialogueLine(trimmed);
                    if (parsed != null)
                    {
                        parsedLines.Add(parsed);
                    }
                }
            }

            if (parsedLines.Count == 0) return string.Empty;

            // Gom nhom thanh cac cau hoan chinh
            var sentences = GroupIntoSentences(parsedLines);

            // Xuat ra ket qua
            foreach (var sentence in sentences)
            {
                sb.AppendLine(BuildMergedLine(sentence, includeKTags));
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Service split karaoke ASS: tach mot dong karaoke chua cac the {\k...} thanh tung dong am tiet rieng le
        /// Quy tac:
        /// - Dau cau co am tiet chua ∞ o dau
        /// - Cac am tiet tiep theo ket thuc bang ♫ neu co khoang trang phia sau (cuoi tu)
        /// - Am tiet cuoi cau khong co ♫
        /// - Thoi gian moi am tiet duoc tinh tu start time cong don voi thoi luong {\k...}
        /// </summary>
        public static string ProcessKaraokeSplit(string input, bool includeSymbols = true)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            var sb = new StringBuilder();
            var lines = input.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var kRegex = new Regex(@"\{(?:\\[kK][of]?(\d+))\}([^{]*)", RegexOptions.Compiled);

            foreach (var rawLine in lines)
            {
                var trimmed = rawLine.Trim();
                if (!trimmed.StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase) &&
                    !trimmed.StartsWith("Dialogue :", StringComparison.OrdinalIgnoreCase))
                {
                    // Giữ nguyên các dòng ASS header, style, comment, khoảng trắng...
                    sb.AppendLine(rawLine);
                    continue;
                }

                var parsed = ParseDialogueLine(trimmed);
                if (parsed == null)
                {
                    sb.AppendLine(rawLine);
                    continue;
                }

                var matches = kRegex.Matches(parsed.RawText);
                if (matches.Count == 0)
                {
                    // Dòng Dialogue thông thường không chứa {\k...}
                    sb.AppendLine(rawLine);
                    continue;
                }

                int currentCs = ParseAssTimeToCs(parsed.StartTime);
                int count = matches.Count;

                for (int i = 0; i < count; i++)
                {
                    var match = matches[i];
                    int durCs = 0;
                    if (int.TryParse(match.Groups[1].Value, out int parsedCs))
                    {
                        durCs = parsedCs;
                    }
                    if (durCs <= 0) durCs = 1;

                    int startCs = currentCs;
                    int endCs = startCs + durCs;
                    currentCs = endCs;

                    string textChunk = match.Groups[2].Value;
                    bool hasSpace = textChunk.EndsWith(" ") || textChunk.EndsWith("\t");
                    string cleanText = textChunk.Trim();

                    if (includeSymbols)
                    {
                        if (i == 0)
                        {
                            cleanText = "∞" + cleanText;
                        }
                        if (hasSpace && i < count - 1)
                        {
                            cleanText = cleanText + "♫";
                        }
                    }

                    string startTimeStr = CsToAssTime(startCs);
                    string endTimeStr = CsToAssTime(endCs);

                    sb.AppendLine($"Dialogue: {parsed.Layer},{startTimeStr},{endTimeStr},{parsed.Style},{parsed.Name},{parsed.MarginL},{parsed.MarginR},{parsed.MarginV},{parsed.Effect},{cleanText}");
                }
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Format thoi gian ASS tu centiseconds (H:MM:SS.cc)
        /// </summary>
        public static string CsToAssTime(int totalCs)
        {
            if (totalCs < 0) totalCs = 0;
            int h = totalCs / 360000;
            int rem = totalCs % 360000;
            int m = rem / 6000;
            rem %= 6000;
            int s = rem / 100;
            int cs = rem % 100;
            return $"{h}:{m:D2}:{s:D2}.{cs:D2}";
        }

        /// <summary>
        /// Parse mot dong Dialogue ASS
        /// Format: Dialogue: Layer,Start,End,Style,Name,MarginL,MarginR,MarginV,Effect,Text
        /// </summary>
        private static ParsedDialogueLine ParseDialogueLine(string line)
        {
            try
            {
                var dialogueIdx = line.IndexOf("Dialogue:", StringComparison.OrdinalIgnoreCase);
                if (dialogueIdx < 0) return null;

                var rest = line.Substring(dialogueIdx + 9).TrimStart();

                // Tach 9 fields dau, field thu 10 la text (co the chua ",")
                var parts = new List<string>();
                var current = new StringBuilder();
                var commaCount = 0;

                for (int i = 0; i < rest.Length; i++)
                {
                    var ch = rest[i];
                    if (ch == ',' && commaCount < 9)
                    {
                        parts.Add(current.ToString());
                        current.Clear();
                        commaCount++;
                    }
                    else
                    {
                        current.Append(ch);
                    }
                }
                parts.Add(current.ToString());

                if (parts.Count < 10) return null;

                var result = new ParsedDialogueLine();
                result.Layer = parts[0].Trim();
                result.StartTime = parts[1].Trim();
                result.EndTime = parts[2].Trim();
                result.Style = parts[3].Trim();
                result.Name = parts[4].Trim();
                result.MarginL = parts[5].Trim();
                result.MarginR = parts[6].Trim();
                result.MarginV = parts[7].Trim();
                result.Effect = parts[8].Trim();
                result.RawText = parts[9];

                result.HasInfinity = result.RawText.Contains("∞");
                result.HasMusicNote = result.RawText.Contains("♫");
                result.CleanText = result.RawText.Replace("∞", "").Replace("♫", "").Trim();
                result.DurationCs = CalculateDurationCs(result.StartTime, result.EndTime);

                return result;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Tinh thoi gian duration bang centiseconds (1cs = 10ms)
        /// Format ASS: H:MM:SS.cc
        /// </summary>
        private static int CalculateDurationCs(string startTime, string endTime)
        {
            var startCs = ParseAssTimeToCs(startTime);
            var endCs = ParseAssTimeToCs(endTime);
            return Math.Max(0, endCs - startCs);
        }

        /// <summary>
        /// Parse thoi gian ASS thanh centiseconds
        /// </summary>
        private static int ParseAssTimeToCs(string timeStr)
        {
            if (string.IsNullOrWhiteSpace(timeStr)) return 0;

            timeStr = timeStr.Trim();
            var parts = timeStr.Split(':');
            if (parts.Length != 3) return 0;

            var hours = int.Parse(parts[0]);
            var minutes = int.Parse(parts[1]);

            var secParts = parts[2].Split('.');
            var seconds = int.Parse(secParts[0]);
            var centiseconds = 0;
            if (secParts.Length > 1)
            {
                var csStr = secParts[1].PadRight(2, '0').Substring(0, 2);
                centiseconds = int.Parse(csStr);
            }

            return hours * 360000 + minutes * 6000 + seconds * 100 + centiseconds;
        }

        /// <summary>
        /// Gom nhom cac dong am tiet thanh cau hoan chinh
        /// Quy tac:
        /// - Moi cau bat dau khi dong co ky hieu ∞ (hoac dong dau tien)
        /// - Tat ca cac am tiet tiep theo thuoc ve cau do cho den khi gap dong co ∞ tiep theo
        /// - Neu toan bo file khong co ∞, tach theo khoang lang gap >= 1.5s
        /// </summary>
        private static List<List<ParsedDialogueLine>> GroupIntoSentences(List<ParsedDialogueLine> lines)
        {
            var sentences = new List<List<ParsedDialogueLine>>();
            if (lines == null || lines.Count == 0) return sentences;

            bool hasAnyInfinity = false;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].HasInfinity)
                {
                    hasAnyInfinity = true;
                    break;
                }
            }

            List<ParsedDialogueLine> current = null;

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];

                bool isNewSentence;
                if (i == 0)
                {
                    isNewSentence = true;
                }
                else if (hasAnyInfinity)
                {
                    isNewSentence = line.HasInfinity;
                }
                else
                {
                    var prev = lines[i - 1];
                    int gapCs = CalculateDurationCs(prev.EndTime, line.StartTime);
                    isNewSentence = (gapCs >= 150);
                }

                if (isNewSentence)
                {
                    if (current != null && current.Count > 0)
                    {
                        sentences.Add(current);
                    }
                    current = new List<ParsedDialogueLine>();
                }

                current.Add(line);
            }

            if (current != null && current.Count > 0)
            {
                sentences.Add(current);
            }

            return sentences;
        }

        /// <summary>
        /// Xay dung dong Dialogue da merge voi cac the {\k...}
        /// Format: Dialogue: Layer,Start,End,Style,Name,MarginL,MarginR,MarginV,Effect,{\k...}...
        /// </summary>
        private static string BuildMergedLine(List<ParsedDialogueLine> sentenceLines, bool includeKTags = true)
        {
            if (sentenceLines == null || sentenceLines.Count == 0) return string.Empty;

            var first = sentenceLines[0];
            var last = sentenceLines[sentenceLines.Count - 1];

            var sbText = new StringBuilder();

            for (int i = 0; i < sentenceLines.Count; i++)
            {
                var cur = sentenceLines[i];
                int durationCs;

                if (i < sentenceLines.Count - 1)
                {
                    var next = sentenceLines[i + 1];
                    durationCs = CalculateDurationCs(cur.StartTime, next.StartTime);
                }
                else
                {
                    durationCs = CalculateDurationCs(cur.StartTime, cur.EndTime);
                }

                if (durationCs <= 0)
                {
                    durationCs = cur.DurationCs > 0 ? cur.DurationCs : 1;
                }

                // Khoang cach sau tu: neu dong co ♫ va chua phai cuoi cau thi them " "
                string spacing = (cur.HasMusicNote && i < sentenceLines.Count - 1) ? " " : "";

                if (includeKTags)
                {
                    sbText.Append(string.Format("{{\\k{0}}}{1}{2}", durationCs, cur.CleanText, spacing));
                }
                else
                {
                    sbText.Append(string.Format("{0}{1}", cur.CleanText, spacing));
                }
            }

            string layer = string.IsNullOrEmpty(first.Layer) ? "0" : first.Layer;
            string startTime = first.StartTime;
            string endTime = last.EndTime;
            string style = string.IsNullOrEmpty(first.Style) ? "Default" : first.Style;
            string name = first.Name ?? "";
            string marginL = NormalizeMargin(first.MarginL);
            string marginR = NormalizeMargin(first.MarginR);
            string marginV = NormalizeMargin(first.MarginV);
            string effect = first.Effect ?? "";

            return string.Format("Dialogue: {0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",
                layer, startTime, endTime, style, name, marginL, marginR, marginV, effect, sbText.ToString());
        }

        private static string NormalizeMargin(string margin)
        {
            if (string.IsNullOrWhiteSpace(margin)) return "0";
            int val;
            if (int.TryParse(margin.Trim(), out val)) return val.ToString();
            return margin.Trim();
        }

        #region Models

        private class ParsedDialogueLine
        {
            public string Layer { get; set; }
            public string StartTime { get; set; }
            public string EndTime { get; set; }
            public string Style { get; set; }
            public string Name { get; set; }
            public string MarginL { get; set; }
            public string MarginR { get; set; }
            public string MarginV { get; set; }
            public string Effect { get; set; }
            public string RawText { get; set; }
            public string CleanText { get; set; }
            public bool HasInfinity { get; set; }
            public bool HasMusicNote { get; set; }
            public int DurationCs { get; set; }
        }

        #endregion
    }
}
