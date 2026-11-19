#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services
{
    /// <summary>
    /// Service xử lý text karaoke tiếng Việt
    /// Quy tắc:
    /// 1. Đầu câu: chèn ∞ (dính liền với chữ)
    /// 2. Giữa các từ: chèn ♫
    /// 3. Cuối câu: không có ký tự đặc biệt
    /// 4. Tiếng Việt: full word
    /// 5. Tiếng Anh: chia theo âm tiết (không có ∞/♫ giữa các âm tiết)
    /// 6. Hỗ trợ quy tắc tách từ tùy chỉnh (vd: how/ling → how, ling)
    /// </summary>
    public class KaraokeVietnameseService
    {
        /// <summary>
        /// Xử lý toàn bộ lời bài hát thành format karaoke
        /// </summary>
        public static string ProcessLyrics(string lyrics)
        {
            return ProcessLyricsWithSplitRules(lyrics, null);
        }

        /// <summary>
        /// Xử lý toàn bộ lời bài hát với quy tắc tách từ tùy chỉnh
        /// </summary>
        /// <param name="lyrics">Lời bài hát</param>
        /// <param name="splitRules">Quy tắc tách từ mặc định/full</param>
        public static string ProcessLyricsWithSplitRules(string lyrics, string splitRules)
        {
            return ProcessLyricsWithSplitRules(lyrics, splitRules, null);
        }

        /// <summary>
        /// Xử lý toàn bộ lời bài hát với quy tắc tách từ full list kết hợp custom song list (ghi đè)
        /// </summary>
        /// <param name="lyrics">Lời bài hát</param>
        /// <param name="splitRules">Quy tắc tách từ mặc định/full (Word List)</param>
        /// <param name="customSplitRules">Quy tắc tách từ Custom Song List (sẽ ghi đè các từ tương ứng trong splitRules)</param>
        public static string ProcessLyricsWithSplitRules(string lyrics, string splitRules, string customSplitRules)
        {
            var mappingResult = ProcessLyricsWithMapping(lyrics, splitRules, customSplitRules);
            return mappingResult.FormattedOutput;
        }

        public class KaraokeWordMapping
        {
            public int InputStart { get; set; }
            public int InputLength { get; set; }
            public string InputWord { get; set; }
            public int OutputLineIndex { get; set; }
            public int OutputLineStart { get; set; }
            public int OutputLineLength { get; set; }
            public string SyllableText { get; set; }
            public int SyllableIndex { get; set; }
            public int TotalSyllablesInWord { get; set; }
        }

        public class KaraokeMappingResult
        {
            public string FormattedOutput { get; set; } = string.Empty;
            public List<KaraokeWordMapping> Mappings { get; set; } = new List<KaraokeWordMapping>();
        }

        /// <summary>
        /// Xử lý lời bài hát và xây dựng bản đồ ánh xạ 1-1 chính xác tuyệt đối giữa Panel 1 và Panel 2/3
        /// </summary>
        public static KaraokeMappingResult ProcessLyricsWithMapping(string lyrics, string splitRules, string customSplitRules, bool isJapaneseRomajiMode = false, bool isChinesePinyinMode = false)
        {
            var result = new KaraokeMappingResult();
            if (string.IsNullOrWhiteSpace(lyrics)) return result;

            var customSyllableMap = ParseSplitRules(splitRules);
            if (!string.IsNullOrWhiteSpace(customSplitRules))
            {
                var customOverrides = ParseSplitRules(customSplitRules);
                foreach (var kvp in customOverrides)
                {
                    customSyllableMap[kvp.Key] = kvp.Value;
                }
            }

            var sb = new StringBuilder();
            int curOutputCharIndex = 0;
            int curOutputLineIndex = 0;

            // Dùng Regex để duyệt từng dòng mà giữ nguyên đúng vị trí Index trong lyrics gốc
            var lineMatches = Regex.Matches(lyrics, @"[^\r\n]+");

            foreach (Match lineMatch in lineMatches)
            {
                var rawLine = lineMatch.Value;
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                int rawLineStart = lineMatch.Index;

                // Tách các từ trong dòng bằng Regex \S+
                var wordMatches = Regex.Matches(rawLine, @"\S+");
                if (wordMatches.Count == 0)
                    continue;

                // Gộp các token chỉ gồm dấu câu vào từ đứng ngay trước nó để tránh bị xuống hàng riêng lẻ
                var combinedWords = new List<(string Word, int InputStart, int InputLength)>();
                foreach (Match wm in wordMatches)
                {
                    bool isPunctOnly = IsPunctuationOnly(wm.Value);
                    if (isPunctOnly && combinedWords.Count > 0)
                    {
                        var prev = combinedWords[^1];
                        combinedWords[^1] = (prev.Word + wm.Value, prev.InputStart, (wm.Index + wm.Length) - (prev.InputStart - rawLineStart));
                    }
                    else
                    {
                        combinedWords.Add((wm.Value, rawLineStart + wm.Index, wm.Length));
                    }
                }

                for (int w = 0; w < combinedWords.Count; w++)
                {
                    var cw = combinedWords[w];
                    var word = cw.Word;
                    var wordInputStart = cw.InputStart;
                    var wordInputLen = cw.InputLength;

                    var isVietnamese = !isJapaneseRomajiMode && !isChinesePinyinMode && IsVietnameseWord(word);
                    var isFirstWordInLine = (w == 0);
                    var isLastWordInLine = (w == combinedWords.Count - 1);

                    if (isVietnamese)
                    {
                        var lineBuilder = new StringBuilder();
                        if (isFirstWordInLine) lineBuilder.Append($"∞{word}");
                        else lineBuilder.Append(word);

                        if (!isLastWordInLine) lineBuilder.Append("♫");

                        string outLineStr = lineBuilder.ToString();
                        sb.AppendLine(outLineStr);

                        result.Mappings.Add(new KaraokeWordMapping
                        {
                            InputStart = wordInputStart,
                            InputLength = wordInputLen,
                            InputWord = word,
                            OutputLineIndex = curOutputLineIndex,
                            OutputLineStart = curOutputCharIndex,
                            OutputLineLength = outLineStr.Length,
                            SyllableText = word,
                            SyllableIndex = 0,
                            TotalSyllablesInWord = 1
                        });

                        curOutputCharIndex += outLineStr.Length + Environment.NewLine.Length;
                        curOutputLineIndex++;
                    }
                    else
                    {
                        string[] syllables;
                        var wordLower = word.ToLowerInvariant();

                        // Bóc tách leading & trailing punctuation để tra custom rules chính xác ngay cả khi từ có kèm dấu câu
                        string leadingPunct = "";
                        string trailingPunct = "";
                        string coreWord = word;
                        int startIdx = 0;
                        while (startIdx < word.Length && !char.IsLetterOrDigit(word[startIdx]))
                        {
                            startIdx++;
                        }
                        int endIdx = word.Length - 1;
                        while (endIdx >= startIdx && !char.IsLetterOrDigit(word[endIdx]))
                        {
                            endIdx--;
                        }
                        if (startIdx > 0) leadingPunct = word.Substring(0, startIdx);
                        if (endIdx < word.Length - 1) trailingPunct = word.Substring(endIdx + 1);
                        if (startIdx <= endIdx) coreWord = word.Substring(startIdx, endIdx - startIdx + 1);
                        var coreWordLower = coreWord.ToLowerInvariant();

                        if (ContainsApostrophe(word))
                        {
                            syllables = new[] { word };
                        }
                        else if (customSyllableMap != null && (customSyllableMap.TryGetValue(wordLower, out var customSyllables) || (!string.IsNullOrEmpty(coreWord) && customSyllableMap.TryGetValue(coreWordLower, out customSyllables))))
                        {
                            bool matchedCore = !customSyllableMap.ContainsKey(wordLower) && customSyllableMap.ContainsKey(coreWordLower);
                            var targetWordForCase = matchedCore ? coreWord : word;
                            var adjusted = AdjustSyllableCase(customSyllables, targetWordForCase);

                            if (matchedCore && (!string.IsNullOrEmpty(leadingPunct) || !string.IsNullOrEmpty(trailingPunct)))
                            {
                                var list = new List<string>(adjusted);
                                if (list.Count > 0)
                                {
                                    list[0] = leadingPunct + list[0];
                                    list[list.Count - 1] = list[list.Count - 1] + trailingPunct;
                                }
                                syllables = list.ToArray();
                            }
                            else
                            {
                                syllables = adjusted;
                            }
                        }
                        else if (isJapaneseRomajiMode)
                        {
                            syllables = SplitJapaneseRomajiSyllables(word);
                        }
                        else if (isChinesePinyinMode)
                        {
                            syllables = SplitChinesePinyinSyllables(word);
                        }
                        else
                        {
                            syllables = SplitEnglishSyllables(word);
                        }

                        for (int s = 0; s < syllables.Length; s++)
                        {
                            var lineBuilder = new StringBuilder();
                            if (s == 0 && isFirstWordInLine) lineBuilder.Append($"∞{syllables[s]}");
                            else lineBuilder.Append(syllables[s]);

                            bool isLastSyllable = (s == syllables.Length - 1);
                            if (isLastSyllable && !isLastWordInLine) lineBuilder.Append("♫");

                            string outLineStr = lineBuilder.ToString();
                            sb.AppendLine(outLineStr);

                            result.Mappings.Add(new KaraokeWordMapping
                            {
                                InputStart = wordInputStart,
                                InputLength = wordInputLen,
                                InputWord = word,
                                OutputLineIndex = curOutputLineIndex,
                                OutputLineStart = curOutputCharIndex,
                                OutputLineLength = outLineStr.Length,
                                SyllableText = syllables[s],
                                SyllableIndex = s,
                                TotalSyllablesInWord = syllables.Length
                            });

                            curOutputCharIndex += outLineStr.Length + Environment.NewLine.Length;
                            curOutputLineIndex++;
                        }
                    }
                }
            }

            result.FormattedOutput = sb.ToString().TrimEnd();
            return result;
        }

        /// <summary>
        /// Parse quy tắc tách từ từ input string
        /// Format mới: (word:part1/part2), (word2:part1/part2) - 50 rules/dòng
        /// Format cũ vẫn hỗ trợ: word:part1/part2 (1 rule/dòng)
        /// Bỏ qua comment // và #, hỗ trợ inline comments
        /// </summary>
        private static Dictionary<string, string[]> ParseSplitRules(string splitRules)
        {
            var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(splitRules)) return result;

            var lines = splitRules.Split(new[] { Environment.NewLine, "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed)) continue;

                // Bỏ qua dòng comment
                if (trimmed.StartsWith("//") || trimmed.StartsWith("#")) continue;

                // Cắt bỏ inline comment nếu có
                var commentIdx = trimmed.IndexOf("//");
                if (commentIdx >= 0)
                {
                    trimmed = trimmed.Substring(0, commentIdx).Trim();
                    if (string.IsNullOrWhiteSpace(trimmed)) continue;
                }
                var hashCommentIdx = trimmed.IndexOf('#');
                if (hashCommentIdx >= 0)
                {
                    trimmed = trimmed.Substring(0, hashCommentIdx).Trim();
                    if (string.IsNullOrWhiteSpace(trimmed)) continue;
                }

                // Tìm tất cả rules trong format: (word:part1/part2), (word2:part1/part2)
                var matches = System.Text.RegularExpressions.Regex.Matches(trimmed, @"\(([^)]+)\)");
                
                if (matches.Count > 0)
                {
                    // Format mới: có ngoặc
                    foreach (System.Text.RegularExpressions.Match match in matches)
                    {
                        var rule = match.Groups[1].Value; // "aback:a/back"
                        ParseSingleRule(rule, result);
                    }
                }
                else
                {
                    // Format cũ: không có ngoặc, 1 rule/dòng
                    ParseSingleRule(trimmed, result);
                }
            }

            return result;
        }

        /// <summary>
        /// Parse một rule đơn: "word:part1/part2"
        /// </summary>
        private static void ParseSingleRule(string rule, Dictionary<string, string[]> result)
        {
            var colonIndex = rule.IndexOf(':');
            if (colonIndex < 1) return;

            var originalWord = rule.Substring(0, colonIndex).Trim();
            var splitPart = rule.Substring(colonIndex + 1).Trim();

            if (string.IsNullOrEmpty(originalWord) || string.IsNullOrEmpty(splitPart)) return;

            var syllables = splitPart.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                                     .Select(s => s.Trim())
                                     .Where(s => !string.IsNullOrEmpty(s))
                                     .ToArray();
            if (syllables.Length < 1) return;

            result[originalWord.ToLowerInvariant()] = syllables;
        }

        /// <summary>
        /// Điều chỉnh case của syllables theo case của input word
        /// VD: input="HOWLING", rule="how/ling" → output="HOW/LING"
        /// VD: input="Howling", rule="how/ling" → output="How/ling"
        /// VD: input="howling", rule="HOW/LING" → output="how/ling"
        /// </summary>
        private static string[] AdjustSyllableCase(string[] syllables, string inputWord)
        {
            if (syllables == null || syllables.Length == 0) return syllables;

            var result = new string[syllables.Length];

            // Kiểm tra xem input word có phải ALL CAPS không
            bool isAllUpper = inputWord.All(char.IsUpper) && inputWord.Any(char.IsLetter);
            bool isAllLower = inputWord.All(char.IsLower) && inputWord.Any(char.IsLetter);
            bool isTitleCase = char.IsUpper(inputWord[0]) && inputWord.Substring(1).All(c => !char.IsLetter(c) || char.IsLower(c));

            for (int i = 0; i < syllables.Length; i++)
            {
                var syl = syllables[i];

                if (isAllUpper)
                {
                    // Input ALL CAPS → syllables cũng ALL CAPS
                    result[i] = syl.ToUpperInvariant();
                }
                else if (isAllLower)
                {
                    // Input lowercase → syllables cũng lowercase
                    result[i] = syl.ToLowerInvariant();
                }
                else if (isTitleCase && i == 0)
                {
                    // Title Case → syllable đầu viết hoa
                    if (syl.Length > 0)
                    {
                        result[i] = char.ToUpper(syl[0]) + syl.Substring(1).ToLowerInvariant();
                    }
                    else
                    {
                        result[i] = syl;
                    }
                }
                else
                {
                    // Mixed case hoặc syllable không phải đầu → giữ nguyên từ rule
                    result[i] = syl;
                }
            }

            return result;
        }

        /// <summary>
        /// Xử lý một dòng lời bài hát
        /// Mỗi từ/âm tiết xuống dòng riêng biệt
        /// Đầu mỗi dòng luôn có ∞
        /// </summary>
        private static string ProcessSingleLine(string line, Dictionary<string, string[]> customSyllableMap)
        {
            var sb = new StringBuilder();

            // Tách dòng thành các từ
            var words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            for (int w = 0; w < words.Length; w++)
            {
                var word = words[w];
                var isVietnamese = IsVietnameseWord(word);
                var isFirstWordInLine = (w == 0);

                if (isVietnamese)
                {
                    // Tiếng Việt: full word
                    if (isFirstWordInLine)
                    {
                        // Đầu câu: chèn ∞
                        sb.Append($"∞{word}");
                    }
                    else
                    {
                        sb.Append(word);
                    }

                    // Nếu không phải từ cuối → thêm ♫
                    if (w < words.Length - 1)
                    {
                        sb.Append("♫");
                    }
                    // Xuống dòng
                    sb.AppendLine();
                }
                else
                {
                    // Tiếng Anh: kiểm tra quy tắc tùy chỉnh trước
                    string[] syllables;
                    var wordLower = word.ToLowerInvariant();

                    // QUY TẮC ĐẶC BIỆT: Từ có dấu nháy đơn (') - giữ nguyên, không tách
                    // Ví dụ: One's, I've, You're, Don't, Can't...
                    if (ContainsApostrophe(word))
                    {
                        syllables = new[] { word };
                    }
                    else if (customSyllableMap != null && customSyllableMap.TryGetValue(wordLower, out var customSyllables))
                    {
                        // Dùng quy tắc tùy chỉnh - ADJUST CASE theo input word
                        syllables = AdjustSyllableCase(customSyllables, word);
                    }
                    else
                    {
                        // Tách theo âm tiết tự động
                        syllables = SplitEnglishSyllables(word);
                    }

                    for (int s = 0; s < syllables.Length; s++)
                    {
                        if (s == 0 && isFirstWordInLine)
                        {
                            // Đầu câu tiếng Anh: ∞ dính với âm tiết đầu
                            sb.Append($"∞{syllables[s]}");
                        }
                        else
                        {
                            sb.Append(syllables[s]);
                        }

                        // Giữa các âm tiết trong cùng từ: không thêm gì
                        // Nhưng nếu là âm tiết cuối và không phải từ cuối → thêm ♫
                        var isLastSyllable = (s == syllables.Length - 1);
                        var isLastWord = (w == words.Length - 1);

                        if (isLastSyllable && !isLastWord)
                        {
                            sb.Append("♫");
                        }
                        // Xuống dòng
                        sb.AppendLine();
                    }
                }
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Kiểm tra từ có phải tiếng Việt không
        /// Dựa vào: có dấu thanh, hoặc chứa ký tự tiếng Việt đặc trưng
        /// </summary>
        private static bool IsVietnameseWord(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;

            // Kiểm tra ký tự tiếng Việt có dấu
            var vietnameseChars = "áàảãạăắằẳẵặâấầẩẫậéèẻẽẹêếềểễệíìỉĩịóòỏõọôốồổỗộơớờởỡợúùủũụưứừửữựýỳỷỹỵđÁÀẢÃẠĂẮẰẲẴẶÂẤẦẨẪẬÉÈẺẼẸÊẾỀỂỄỆÍÌỈĨỊÓÒỎÕỌÔỐỒỔỖỘƠỚỜỞỠỢÚÙỦŨỤƯỨỪỬỮỰÝỲỶỸỴĐ";

            foreach (var ch in word)
            {
                if (vietnameseChars.IndexOf(ch) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Kiểm tra từ có chứa dấu nháy đơn (') - từ viết tắt/sở hữu
        /// Các từ này không nên tách, giữ nguyên làm 1 phần
        /// Ví dụ: One's, I've, You're, Don't, Can't...
        /// </summary>
        private static bool ContainsApostrophe(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            return word.Contains("'");
        }

        private static bool IsPunctuationOnly(string str)
        {
            if (string.IsNullOrEmpty(str)) return false;
            for (int i = 0; i < str.Length; i++)
            {
                if (char.IsLetterOrDigit(str[i])) return false;
            }
            return true;
        }

        /// <summary>
        /// Tách từ tiếng Anh thành các âm tiết
        /// Phương pháp: đếm vowel groups (nhóm nguyên âm liên tiếp)
        /// Mỗi vowel group = 1 âm tiết. Nếu ≤ 1 → không tách.
        /// </summary>
        private static string[] SplitEnglishSyllables(string word)
        {
            if (string.IsNullOrEmpty(word)) return new[] { word };

            int startIdx = 0;
            while (startIdx < word.Length && !char.IsLetterOrDigit(word[startIdx])) startIdx++;
            int endIdx = word.Length - 1;
            while (endIdx >= startIdx && !char.IsLetterOrDigit(word[endIdx])) endIdx--;

            if (startIdx > endIdx) return new[] { word };

            string leading = startIdx > 0 ? word.Substring(0, startIdx) : "";
            string trailing = endIdx < word.Length - 1 ? word.Substring(endIdx + 1) : "";
            string core = word.Substring(startIdx, endIdx - startIdx + 1);

            if (core.Length <= 2) return new[] { leading + core + trailing };

            var lowerWord = core.ToLower();
            var vowels = "aeiou";
            var result = new List<string>();

            // Đếm số vowel groups
            var vowelGroups = CountVowelGroups(lowerWord);
            if (vowelGroups <= 1)
            {
                // Chỉ có 1 âm tiết → không tách
                return new[] { leading + core + trailing };
            }

            // Tách tại boundary giữa các vowel groups
            result = SplitByVowelGroups(core, lowerWord, vowels);

            if (result.Count <= 1)
            {
                return new[] { leading + core + trailing };
            }

            result[0] = leading + result[0];
            result[^1] = result[^1] + trailing;
            return result.ToArray();
        }

        /// <summary>
        /// Đếm số nhóm nguyên âm liên tiếp
        /// </summary>
        private static int CountVowelGroups(string lowerWord)
        {
            var vowels = "aeiou";
            var count = 0;
            var inVowelGroup = false;

            for (int i = 0; i < lowerWord.Length; i++)
            {
                var ch = lowerWord[i];
                var isVowel = (vowels.IndexOf(ch) >= 0);

                // Xử lý 'y' như nguyên âm nếu không phải ký tự đầu
                if (ch == 'y' && i > 0 && !inVowelGroup)
                {
                    isVowel = true;
                }

                if (isVowel && !inVowelGroup)
                {
                    count++;
                    inVowelGroup = true;
                }
                else if (!isVowel)
                {
                    inVowelGroup = false;
                }
            }

            return count;
        }

        /// <summary>
        /// Tách từ theo vowel group boundaries
        /// Mỗi syllable = (phụ âm trước) + vowel group
        /// Ví dụ: "baby" → "ba" + "by"
        /// every → "e" + "ve" + "ry"
        /// </summary>
        private static List<string> SplitByVowelGroups(string word, string lowerWord, string vowels)
        {
            var result = new List<string>();

            // Tìm tất cả vowel group: (start, end) positions
            var vowelGroups = new List<Tuple<int, int>>();
            var inVowelGroup = false;
            var vgStart = 0;

            for (int i = 0; i < lowerWord.Length; i++)
            {
                var ch = lowerWord[i];
                var isVowel = (vowels.IndexOf(ch) >= 0);

                if (ch == 'y' && i > 0 && !inVowelGroup)
                {
                    isVowel = true;
                }

                if (isVowel && !inVowelGroup)
                {
                    vgStart = i;
                    inVowelGroup = true;
                }
                else if (!isVowel && inVowelGroup)
                {
                    vowelGroups.Add(Tuple.Create(vgStart, i - 1));
                    inVowelGroup = false;
                }
            }
            if (inVowelGroup)
            {
                vowelGroups.Add(Tuple.Create(vgStart, lowerWord.Length - 1));
            }

            if (vowelGroups.Count <= 1)
            {
                result.Add(word);
                return result;
            }

            // Tách: mỗi syllable = phụ âm trước (nếu có) + vowel group
            var sylStart = 0;
            for (int i = 0; i < vowelGroups.Count; i++)
            {
                var vg = vowelGroups[i];
                var vgEnd = vg.Item2;
                // Syllable kết thúc tại cuối vowel group
                var sylEnd = vgEnd + 1;
                result.Add(word.Substring(sylStart, sylEnd - sylStart));
                // Syllable tiếp theo bắt đầu sau vowel group này
                sylStart = sylEnd;
            }

            // Nếu còn ký tự thừa → gộp vào syllable cuối
            if (sylStart < word.Length)
            {
                var lastIdx = result.Count - 1;
                result[lastIdx] = result[lastIdx] + word.Substring(sylStart);
            }

            return result;
        }

        /// <summary>
        /// Tách từ tiếng Nhật Romaji thành các âm tiết (Moras / Syllables)
        /// Phân tích tự động các dạng:
        /// - Âm ghép 3 ký tự (Yōon): kya, kyu, kyo, sha, shu, sho, cha, chu, cho, nya, hya, mya, rya, gya, ja, bya, pya...
        /// - Âm phụ âm đôi/ngắt (Sokuon): kk, tt, pp, ss, tch, cch...
        /// - Âm thường 2 ký tự (CV): ka, ki, ku, ke, ko, sa, shi, su, se, so, ta, chi, tsu, te, to...
        /// - Âm đơn 1 ký tự: a, i, u, e, o, n
        /// </summary>
        public static string[] SplitJapaneseRomajiSyllables(string word)
        {
            if (string.IsNullOrEmpty(word)) return new[] { word };

            int startIdx = 0;
            while (startIdx < word.Length && !char.IsLetterOrDigit(word[startIdx])) startIdx++;
            int endIdx = word.Length - 1;
            while (endIdx >= startIdx && !char.IsLetterOrDigit(word[endIdx])) endIdx--;

            if (startIdx > endIdx) return new[] { word };

            string leading = startIdx > 0 ? word.Substring(0, startIdx) : "";
            string trailing = endIdx < word.Length - 1 ? word.Substring(endIdx + 1) : "";
            string core = word.Substring(startIdx, endIdx - startIdx + 1);

            if (core.Length <= 1) return new[] { leading + core + trailing };

            var result = new List<string>();
            var lowerWord = core.ToLowerInvariant();
            int i = 0;
            int n = lowerWord.Length;

            // Pattern Regex khớp 1 âm tiết Romaji tiếng Nhật chuẩn xác từ dài đến ngắn:
            // 1. Phụ âm ghép (Yoon/Digraphs) + nguyên âm đôi/trường âm/nguyên âm đơn:
            //    (sh|ch|ts|dz|dj|th|wh|ky|ny|hy|my|ry|gy|by|py|jy|dy|ty|sy|cy|zy|kw|gw)(?:ou|ei|ai|oi|ui|[aeiouāīūēō])
            // 2. Toàn bộ phụ âm đơn [b-df-hj-np-tv-z] (bao gồm h, f, m, n, r, w, y...) + nguyên âm đôi
            // 3. Toàn bộ phụ âm đơn [b-df-hj-np-tv-z] + nguyên âm đơn / macron (ha, hi, fu, he, ho, ka, sa, ta...)
            // 4. Nguyên âm đôi / trường âm đứng đầu: ou|ei|ai|oi|ui
            // 5. Âm mũi n cuối từ hoặc trước phụ âm: n(?=[^aeiouyāīūēō']|$)
            // 6. Nguyên âm đơn / macron đứng đầu: [aeiouāīūēō]
            // 7. Ký tự fallback: [a-z]
            var romajiPattern = new Regex(
                @"^(?:" +
                @"(?:sh|ch|ts|dz|dj|th|wh|ky|ny|hy|my|ry|gy|by|py|jy|dy|ty|sy|cy|zy|kw|gw)(?:ou|ei|ai|oi|ui|[aeiouāīūēō])|" +
                @"[b-df-hj-np-tv-z](?:ou|ei|ai|oi|ui)|" +
                @"[b-df-hj-np-tv-z][aeiouāīūēō]|" +
                @"(?:ou|ei|ai|oi|ui)|" +
                @"n(?=[^aeiouyāīūēō']|$)|" +
                @"[aeiouāīūēō]|" +
                @"[a-z])",
                RegexOptions.IgnoreCase);

            while (i < n)
            {
                // Xử lý sokuon tch (ví dụ: matcha, natchatta -> mat/cha, nat/chat/ta)
                if (i + 2 < n && lowerWord[i] == 't' && lowerWord.Substring(i + 1, 2) == "ch")
                {
                    if (result.Count > 0)
                    {
                        result[result.Count - 1] += word.Substring(i, 1);
                    }
                    else
                    {
                        result.Add(word.Substring(i, 1));
                    }
                    i += 1;
                    continue;
                }

                // Xử lý sokuon phụ âm kép thông thường (ví dụ: tt, kk, pp, ss... trong nemutte -> ne/mut/te)
                if (i + 1 < n && lowerWord[i] == lowerWord[i + 1] && !"aeiouāīūēō".Contains(lowerWord[i].ToString()))
                {
                    if (result.Count > 0)
                    {
                        result[result.Count - 1] += word.Substring(i, 1);
                    }
                    else
                    {
                        result.Add(word.Substring(i, 1));
                    }
                    i += 1;
                    continue;
                }

                var remaining = lowerWord.Substring(i);
                var match = romajiPattern.Match(remaining);

                if (match.Success && match.Length > 0)
                {
                    int matchLen = match.Length;
                    result.Add(word.Substring(i, matchLen));
                    i += matchLen;
                }
                else
                {
                    // Fallback ký tự đơn
                    result.Add(word.Substring(i, 1));
                    i += 1;
                }
            }

            if (result.Count == 0)
                return new[] { leading + core + trailing };

            result[0] = leading + result[0];
            result[^1] = result[^1] + trailing;
            return result.ToArray();
        }

        #region Chinese Pinyin Syllable Splitter

        private static readonly HashSet<string> PinyinSyllablesBase = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a", "ai", "an", "ang", "ao", "ba", "bai", "ban", "bang", "bao", "bei", "ben", "beng", "bi", "bian", "biao", "bie", "bin", "bing", "bo", "bu",
            "ca", "cai", "can", "cang", "cao", "ce", "cen", "ceng", "cha", "chai", "chan", "chang", "chao", "che", "chen", "cheng", "chi", "chong", "chou", "chu", "chua", "chuai", "chuan", "chuang", "chui", "chun", "chuo", "ci", "cong", "cou", "cu", "cuan", "cui", "cun", "cuo",
            "da", "dai", "dan", "dang", "dao", "de", "dei", "den", "deng", "di", "dia", "dian", "diao", "die", "ding", "diu", "dong", "dou", "du", "duan", "dui", "dun", "duo",
            "e", "ei", "en", "eng", "er",
            "fa", "fan", "fang", "fei", "fen", "feng", "fo", "fou", "fu",
            "ga", "gai", "gan", "gang", "gao", "ge", "gei", "gen", "geng", "gong", "gou", "gu", "gua", "guai", "guan", "guang", "gui", "gun", "guo",
            "ha", "hai", "han", "hang", "hao", "he", "hei", "hen", "heng", "hong", "hou", "hu", "hua", "huai", "huan", "huang", "hui", "hun", "huo",
            "ji", "jia", "jian", "jiang", "jiao", "jie", "jin", "jing", "jiong", "jiu", "ju", "juan", "jue", "jun",
            "ka", "kai", "kan", "kang", "kao", "ke", "kei", "ken", "keng", "kong", "kou", "ku", "kua", "kuai", "kuan", "kuang", "kui", "kun", "kuo",
            "la", "lai", "lan", "lang", "lao", "le", "lei", "leng", "li", "lia", "lian", "liang", "liao", "lie", "lin", "ling", "liu", "lo", "long", "lou", "lu", "luan", "lun", "luo", "lv", "lve",
            "ma", "mai", "man", "mang", "mao", "me", "mei", "men", "meng", "mi", "mian", "miao", "mie", "min", "ming", "miu", "mo", "mou", "mu",
            "na", "nai", "nan", "nang", "nao", "ne", "nei", "nen", "neng", "ni", "nian", "niang", "niao", "nie", "nin", "ning", "niu", "nong", "nou", "nu", "nuan", "nun", "nuo", "nv", "nve",
            "o", "ou",
            "pa", "pai", "pan", "pang", "pao", "pei", "pen", "peng", "pi", "pian", "piao", "pie", "pin", "ping", "po", "pou", "pu",
            "qi", "qia", "qian", "qiang", "qiao", "qie", "qin", "qing", "qiong", "qiu", "qu", "quan", "que", "qun",
            "ran", "rang", "rao", "re", "ren", "reng", "ri", "rong", "rou", "ru", "ruan", "rui", "run", "ruo",
            "sa", "sai", "san", "sang", "sao", "se", "sen", "seng", "sha", "shai", "shan", "shang", "shao", "she", "shei", "shen", "sheng", "shi", "shou", "shu", "shua", "shuai", "shuan", "shuang", "shui", "shun", "shuo", "si", "song", "sou", "su", "suan", "sui", "sun", "suo",
            "ta", "tai", "tan", "tang", "tao", "te", "tei", "teng", "ti", "tian", "tiao", "tie", "ting", "tong", "tou", "tu", "tuan", "tui", "tun", "tuo",
            "wa", "wai", "wan", "wang", "wei", "wen", "weng", "wo", "wu",
            "xi", "xia", "xian", "xiang", "xiao", "xie", "xin", "xing", "xiong", "xiu", "xu", "xuan", "xue", "xun",
            "ya", "yan", "yang", "yao", "ye", "yi", "yin", "ying", "yo", "yong", "you", "yu", "yuan", "yue", "yun",
            "za", "zai", "zan", "zang", "zao", "ze", "zei", "zen", "zeng", "zha", "zhai", "zhan", "zhang", "zhao", "zhe", "zhei", "zhen", "zheng", "zhi", "zhong", "zhou", "zhu", "zhua", "zhuai", "zhuan", "zhuang", "zhui", "zhun", "zhuo", "zi", "zong", "zou", "zu", "zuan", "zui", "zun", "zuo"
        };

        private static string NormalizePinyin(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case 'ā': case 'á': case 'ǎ': case 'à': sb.Append('a'); break;
                    case 'ē': case 'é': case 'ě': case 'è': sb.Append('e'); break;
                    case 'ī': case 'í': case 'ǐ': case 'ì': sb.Append('i'); break;
                    case 'ō': case 'ó': case 'ǒ': case 'ò': sb.Append('o'); break;
                    case 'ū': case 'ú': case 'ǔ': case 'ù': sb.Append('u'); break;
                    case 'ǖ': case 'ǘ': case 'ǚ': case 'ǜ': case 'ü': sb.Append('v'); break;
                    default: sb.Append(char.ToLowerInvariant(c)); break;
                }
            }
            return sb.ToString();
        }

        public static string[] SplitChinesePinyinSyllables(string word)
        {
            if (string.IsNullOrEmpty(word)) return new[] { word };

            int startIdx = 0;
            while (startIdx < word.Length && !char.IsLetterOrDigit(word[startIdx])) startIdx++;
            int endIdx = word.Length - 1;
            while (endIdx >= startIdx && !char.IsLetterOrDigit(word[endIdx])) endIdx--;

            if (startIdx > endIdx) return new[] { word };

            string leading = startIdx > 0 ? word.Substring(0, startIdx) : "";
            string trailing = endIdx < word.Length - 1 ? word.Substring(endIdx + 1) : "";
            string core = word.Substring(startIdx, endIdx - startIdx + 1);

            // Nếu chứa chữ Hán: mỗi chữ Hán là 1 âm tiết độc lập
            bool hasHanzi = false;
            foreach (char c in core)
            {
                if (c >= 0x4e00 && c <= 0x9fff) { hasHanzi = true; break; }
            }
            if (hasHanzi)
            {
                var list = new List<string>();
                for (int i = 0; i < core.Length; i++)
                {
                    string s = core[i].ToString();
                    if (i == 0) s = leading + s;
                    if (i == core.Length - 1) s = s + trailing;
                    list.Add(s);
                }
                return list.ToArray();
            }

            string norm = NormalizePinyin(core);
            int n = norm.Length;

            var memo = new Dictionary<int, List<List<int>>>();
            List<List<int>> Solve(int i)
            {
                if (i == n) return new List<List<int>> { new List<int>() };
                if (memo.TryGetValue(i, out var cached)) return cached;

                var paths = new List<List<int>>();
                int maxLen = Math.Min(6, n - i);
                for (int len = maxLen; len >= 1; len--)
                {
                    string sub = norm.Substring(i, len);
                    if (PinyinSyllablesBase.Contains(sub))
                    {
                        var nextPaths = Solve(i + len);
                        foreach (var p in nextPaths)
                        {
                            var np = new List<int> { i + len };
                            np.AddRange(p);
                            paths.Add(np);
                        }
                    }
                }
                memo[i] = paths;
                return paths;
            }

            var allPaths = Solve(0);
            if (allPaths.Count == 0) return new[] { word };

            var bestPath = allPaths[0];
            var cuts = new List<int> { 0 };
            cuts.AddRange(bestPath);

            var result = new List<string>();
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                string syl = core.Substring(cuts[k], cuts[k + 1] - cuts[k]);
                if (k == 0) syl = leading + syl;
                if (k == cuts.Count - 2) syl = syl + trailing;
                result.Add(syl);
            }

            return result.ToArray();
        }

        #endregion

        #region Split Rule Generator from Karaoke Text

        /// <summary>
        /// Chuyển đổi các dòng âm tiết karaoke đã bôi đen/chọn thành quy tắc tách từ (word:part1/part2)
        /// Tự động làm sạch các ký hiệu karaoke ♫, ∞ và dấu câu ngoại lai
        /// </summary>
        public static string BuildSplitRuleFromKaraokeText(string text, bool withParentheses = false)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;

            var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var rules = new List<string>();
            var currentSyllables = new List<string>();

            foreach (var rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                {
                    if (currentSyllables.Count > 0)
                    {
                        AddSingleSplitRule(rules, currentSyllables, withParentheses);
                        currentSyllables.Clear();
                    }
                    continue;
                }

                bool isWordEnd = line.Contains("♫") || line.Contains("∞");

                // Loại bỏ ký hiệu karaoke ♫, ∞ và khoảng trắng thừa
                string clean = line.Replace("♫", "").Replace("∞", "").Trim();
                // Loại bỏ các dấu câu bao quanh âm tiết
                clean = clean.Trim(',', '.', '!', '?', ';', ':', '~', '"', '\'', '`', '、', '。', '！', '？', '…', '・');

                if (!string.IsNullOrEmpty(clean))
                {
                    var tokens = clean.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var token in tokens)
                    {
                        var cleanToken = token.Trim(',', '.', '!', '?', ';', ':', '~', '"', '\'', '`', '、', '。', '！', '？', '…', '・');
                        if (!string.IsNullOrEmpty(cleanToken))
                        {
                            currentSyllables.Add(cleanToken.ToLowerInvariant());
                        }
                    }
                }

                if (isWordEnd && currentSyllables.Count > 0)
                {
                    AddSingleSplitRule(rules, currentSyllables, withParentheses);
                    currentSyllables.Clear();
                }
            }

            if (currentSyllables.Count > 0)
            {
                AddSingleSplitRule(rules, currentSyllables, withParentheses);
                currentSyllables.Clear();
            }

            return string.Join(Environment.NewLine, rules);
        }

        private static void AddSingleSplitRule(List<string> rules, List<string> syllables, bool withParentheses)
        {
            if (syllables == null || syllables.Count == 0) return;
            string word = string.Concat(syllables);
            string parts = string.Join("/", syllables);
            string rule = $"{word}:{parts}";
            if (withParentheses)
            {
                rule = $"({rule})";
            }
            rules.Add(rule);
        }

        /// <summary>
        /// Trích xuất toàn bộ khối âm tiết của từ tại vị trí con trỏ (CaretIndex) khi người dùng không bôi đen
        /// </summary>
        public static string ExtractWordBlockAtCaret(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (caret < 0 || caret > text.Length) caret = 0;

            try
            {
                var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                if (lines.Length == 0) return string.Empty;

                int charCount = 0;
                int lineIndex = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    charCount += lines[i].Length + 1;
                    if (charCount >= caret)
                    {
                        lineIndex = i;
                        break;
                    }
                }

                int startLine = lineIndex;
                while (startLine > 0)
                {
                    string prevLine = lines[startLine - 1].Trim();
                    if (string.IsNullOrEmpty(prevLine) || prevLine.Contains("♫") || prevLine.Contains("∞"))
                    {
                        break;
                    }
                    startLine--;
                }

                int endLine = lineIndex;
                while (endLine < lines.Length - 1)
                {
                    string curLine = lines[endLine].Trim();
                    if (curLine.Contains("♫") || curLine.Contains("∞"))
                    {
                        break;
                    }
                    string nextLine = lines[endLine + 1].Trim();
                    if (string.IsNullOrEmpty(nextLine))
                    {
                        break;
                    }
                    endLine++;
                }

                var sb = new StringBuilder();
                for (int l = startLine; l <= endLine; l++)
                {
                    sb.AppendLine(lines[l]);
                }

                return sb.ToString().TrimEnd();
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string ExtractWordBlockAtCaret(Avalonia.Controls.TextBox textBox)
        {
            if (textBox == null || string.IsNullOrEmpty(textBox.Text)) return string.Empty;
            return ExtractWordBlockAtCaret(textBox.Text, textBox.CaretIndex);
        }

        #endregion
    }
}
