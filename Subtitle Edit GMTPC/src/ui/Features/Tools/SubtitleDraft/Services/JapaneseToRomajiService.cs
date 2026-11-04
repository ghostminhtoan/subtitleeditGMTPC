#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services
{
    public enum RomajiMacronStyle
    {
        Wapuro,        // ō -> ou, ū -> uu, ā -> aa, ē -> ei, ī -> ii (Phổ biến nhất cho Karaoke Anime)
        HepburnMacron, // Giữ nguyên ký tự có dấu gạch ngang (ō, ū, ā, ē, ī)
        HepburnSimple  // Bỏ dấu thanh thành chữ thường (o, u, a, e, i)
    }

    public enum RomajiCasingStyle
    {
        Default,       // Giữ nguyên casing mặc định từ engine
        LowerCase,     // Toàn bộ chữ thường
        SentenceCase,  // Viết hoa chữ cái đầu mỗi dòng
        TitleCase      // Viết hoa chữ cái đầu mỗi từ
    }

    public class RomajiConversionOptions
    {
        public RomajiMacronStyle MacronStyle { get; set; } = RomajiMacronStyle.Wapuro;
        public RomajiCasingStyle CasingStyle { get; set; } = RomajiCasingStyle.Default;
        public bool TrimLines { get; set; } = true;
    }

    /// <summary>
    /// Service chuyển đổi tiếng Nhật (Kanji / Hiragana / Katakana) sang Romaji
    /// Hỗ trợ bảo toàn đúng từng dòng và dòng trống của văn bản gốc.
    /// </summary>
    public static class JapaneseToRomajiService
    {
        private const string DelimiterMarker = "\n__BR__\n";
        private static readonly Regex DelimiterRegex = new Regex(@"\s*_\s*_\s*BR\s*_\s*_\s*|\s*__BR__\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Chuyển đổi văn bản tiếng Nhật sang Romaji bất đồng bộ
        /// </summary>
        public static async Task<string> ConvertAsync(string japaneseText, RomajiConversionOptions options = null)
        {
            if (string.IsNullOrWhiteSpace(japaneseText))
            {
                return string.Empty;
            }

            options = options ?? new RomajiConversionOptions();

            return await Task.Run(() =>
            {
                try
                {
                    string[] originalLines = japaneseText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                    if (originalLines.Length == 0) return string.Empty;

                    // Thử chuyển đổi qua Online Engine (Google Transliteration via curl)
                    string onlineResult = ConvertViaGoogleEngine(originalLines);
                    if (!string.IsNullOrEmpty(onlineResult))
                    {
                        return FormatRomajiResult(onlineResult, originalLines, options);
                    }

                    // Fallback sang Offline Kana Converter nếu không thể kết nối
                    return ConvertViaOfflineFallback(originalLines, options);
                }
                catch
                {
                    // Fallback an toàn khi có ngoại lệ
                    string[] originalLines = japaneseText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                    return ConvertViaOfflineFallback(originalLines, options);
                }
            });
        }

        /// <summary>
        /// Gọi Google Transliteration engine qua curl.exe với delimiter bảo toàn từng dòng
        /// </summary>
        private static string ConvertViaGoogleEngine(string[] originalLines)
        {
            string tempInput = Path.Combine(Path.GetTempPath(), $"gmtpc_jp_in_{Guid.NewGuid():N}.txt");
            string tempOutput = Path.Combine(Path.GetTempPath(), $"gmtpc_jp_out_{Guid.NewGuid():N}.json");

            try
            {
                var sb = new StringBuilder();
                for (int i = 0; i < originalLines.Length; i++)
                {
                    if (i > 0) sb.Append(DelimiterMarker);
                    string line = originalLines[i];
                    sb.Append(string.IsNullOrWhiteSpace(line) ? " " : line);
                }

                File.WriteAllText(tempInput, sb.ToString(), Encoding.UTF8);

                var psi = new ProcessStartInfo
                {
                    FileName = "curl.exe",
                    Arguments = $"-s -X POST \"https://translate.googleapis.com/translate_a/single?client=gtx&sl=ja&tl=en&dt=t&dt=rm\" --data-urlencode \"q@{tempInput}\" -o \"{tempOutput}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                using (var p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        bool finished = p.WaitForExit(15000);
                        if (!finished)
                        {
                            try { p.Kill(); } catch { }
                            return null;
                        }
                    }
                }

                if (!File.Exists(tempOutput)) return null;

                string json = File.ReadAllText(tempOutput, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return null;

                // Extract Romaji: phần tử có dạng [null,null,null,"Romaji transliteration..."]
                var match = Regex.Match(json, @"\[\s*null\s*,\s*null\s*,\s*null\s*,\s*""((?:[^""\\]|\\.)*)""");
                if (match.Success)
                {
                    return Regex.Unescape(match.Groups[1].Value);
                }

                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                try { if (File.Exists(tempInput)) File.Delete(tempInput); } catch { }
                try { if (File.Exists(tempOutput)) File.Delete(tempOutput); } catch { }
            }
        }

        /// <summary>
        /// Ghép nối kết quả Romaji khớp đúng số dòng của bản gốc và áp dụng options
        /// </summary>
        private static string FormatRomajiResult(string fullRomaji, string[] originalLines, RomajiConversionOptions options)
        {
            string[] romajiParts = DelimiterRegex.Split(fullRomaji);
            var sb = new StringBuilder();

            int partIdx = 0;
            for (int i = 0; i < originalLines.Length; i++)
            {
                if (i > 0) sb.AppendLine();

                string orig = originalLines[i];
                if (string.IsNullOrWhiteSpace(orig))
                {
                    if (partIdx < romajiParts.Length) partIdx++;
                    continue;
                }

                string lineRomaji = (partIdx < romajiParts.Length) ? romajiParts[partIdx].Trim() : "";
                partIdx++;

                // Áp dụng định dạng Macron
                lineRomaji = ApplyMacronStyle(lineRomaji, options.MacronStyle);

                // Áp dụng định dạng Casing
                lineRomaji = ApplyCasingStyle(lineRomaji, options.CasingStyle);

                sb.Append(lineRomaji);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Áp dụng kiểu trường âm Macron
        /// </summary>
        public static string ApplyMacronStyle(string text, RomajiMacronStyle style)
        {
            if (string.IsNullOrEmpty(text)) return text;

            switch (style)
            {
                case RomajiMacronStyle.Wapuro:
                    return text
                        .Replace("ō", "ou").Replace("Ō", "Ou")
                        .Replace("ū", "uu").Replace("Ū", "Uu")
                        .Replace("ā", "aa").Replace("Ā", "Aa")
                        .Replace("ē", "ei").Replace("Ē", "Ei")
                        .Replace("ī", "ii").Replace("Ī", "Ii")
                        .Replace("ô", "ou").Replace("Ô", "Ou")
                        .Replace("û", "uu").Replace("Û", "Uu")
                        .Replace("â", "aa").Replace("Â", "Aa")
                        .Replace("ê", "ei").Replace("Ê", "Ei")
                        .Replace("î", "ii").Replace("Î", "Ii");

                case RomajiMacronStyle.HepburnSimple:
                    return text
                        .Replace("ō", "o").Replace("Ō", "O")
                        .Replace("ū", "u").Replace("Ū", "U")
                        .Replace("ā", "a").Replace("Ā", "A")
                        .Replace("ē", "e").Replace("Ē", "E")
                        .Replace("ī", "i").Replace("Ī", "I")
                        .Replace("ô", "o").Replace("Ô", "O")
                        .Replace("û", "u").Replace("Û", "U")
                        .Replace("â", "a").Replace("Â", "A")
                        .Replace("ê", "e").Replace("Ê", "E")
                        .Replace("î", "i").Replace("Î", "I");

                case RomajiMacronStyle.HepburnMacron:
                default:
                    return text;
            }
        }

        /// <summary>
        /// Áp dụng kiểu chữ viết hoa/thường
        /// </summary>
        public static string ApplyCasingStyle(string text, RomajiCasingStyle style)
        {
            if (string.IsNullOrEmpty(text)) return text;

            switch (style)
            {
                case RomajiCasingStyle.LowerCase:
                    return text.ToLowerInvariant();

                case RomajiCasingStyle.SentenceCase:
                    if (text.Length <= 1) return text.ToUpperInvariant();
                    return char.ToUpperInvariant(text[0]) + text.Substring(1);

                case RomajiCasingStyle.TitleCase:
                    var ti = CultureInfo.InvariantCulture.TextInfo;
                    return ti.ToTitleCase(text.ToLowerInvariant());

                case RomajiCasingStyle.Default:
                default:
                    return text;
            }
        }

        #region Offline Kana Fallback Converter

        /// <summary>
        /// Bộ chuyển đổi Kana (Hiragana & Katakana) sang Romaji thuần C# khi không có mạng
        /// </summary>
        private static string ConvertViaOfflineFallback(string[] lines, RomajiConversionOptions options)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) sb.AppendLine();
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                string converted = ConvertKanaLineToRomaji(line);
                converted = ApplyMacronStyle(converted, options.MacronStyle);
                converted = ApplyCasingStyle(converted, options.CasingStyle);
                sb.Append(converted);
            }
            return sb.ToString();
        }

        private static string ConvertKanaLineToRomaji(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            var sb = new StringBuilder();
            int len = input.Length;
            int i = 0;

            while (i < len)
            {
                char c = input[i];

                // Kiểm tra âm ngắt Sokuon (っ hoặc ッ)
                if ((c == 'っ' || c == 'ッ') && i + 1 < len)
                {
                    string nextRomaji = PeekNextRomaji(input, i + 1);
                    if (!string.IsNullOrEmpty(nextRomaji))
                    {
                        char firstConsonant = nextRomaji[0];
                        if (nextRomaji.StartsWith("ch", StringComparison.OrdinalIgnoreCase))
                        {
                            sb.Append('t');
                        }
                        else if (char.IsLetter(firstConsonant))
                        {
                            sb.Append(firstConsonant);
                        }
                        i++;
                        continue;
                    }
                }

                // Kiểm tra Chōonpu (ー)
                if (c == 'ー')
                {
                    char lastChar = sb.Length > 0 ? sb[sb.Length - 1] : ' ';
                    if ("aeiou".IndexOf(char.ToLowerInvariant(lastChar)) >= 0)
                    {
                        sb.Append(lastChar);
                    }
                    else
                    {
                        sb.Append('-');
                    }
                    i++;
                    continue;
                }

                // Kiểm tra âm ghép 2 ký tự (Yoon: きゃ, しゅ, ちょ, キャ...)
                if (i + 1 < len)
                {
                    string pair = input.Substring(i, 2);
                    if (_kanaTable.TryGetValue(pair, out string romajiPair))
                    {
                        if (sb.Length > 0 && char.IsLetterOrDigit(sb[sb.Length - 1]) && char.IsLetterOrDigit(romajiPair[0]))
                        {
                            // Nếu cần cách từ
                        }
                        sb.Append(romajiPair);
                        i += 2;
                        continue;
                    }
                }

                // Kiểm tra ký tự đơn 1 ký tự
                string single = input.Substring(i, 1);
                if (_kanaTable.TryGetValue(single, out string romajiSingle))
                {
                    sb.Append(romajiSingle);
                    i++;
                    continue;
                }

                // Giữ nguyên ký tự không phải Kana (Latin, số, ký hiệu, Kanji chưa parse)
                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string PeekNextRomaji(string input, int startIndex)
        {
            if (startIndex + 1 < input.Length)
            {
                string pair = input.Substring(startIndex, 2);
                if (_kanaTable.TryGetValue(pair, out string romajiPair)) return romajiPair;
            }
            if (startIndex < input.Length)
            {
                string single = input.Substring(startIndex, 1);
                if (_kanaTable.TryGetValue(single, out string romajiSingle)) return romajiSingle;
            }
            return string.Empty;
        }

        private static readonly Dictionary<string, string> _kanaTable = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Hiragana Seion
            {"あ", "a"}, {"い", "i"}, {"う", "u"}, {"え", "e"}, {"お", "o"},
            {"か", "ka"}, {"き", "ki"}, {"く", "ku"}, {"け", "ke"}, {"こ", "ko"},
            {"さ", "sa"}, {"し", "shi"}, {"す", "su"}, {"せ", "se"}, {"そ", "so"},
            {"た", "ta"}, {"ち", "chi"}, {"つ", "tsu"}, {"て", "te"}, {"と", "to"},
            {"な", "na"}, {"に", "ni"}, {"ぬ", "nu"}, {"ね", "ne"}, {"の", "no"},
            {"は", "ha"}, {"ひ", "hi"}, {"ふ", "fu"}, {"へ", "he"}, {"ほ", "ho"},
            {"ま", "ma"}, {"み", "mi"}, {"む", "mu"}, {"め", "me"}, {"も", "mo"},
            {"や", "ya"}, {"ゆ", "yu"}, {"よ", "yo"},
            {"ら", "ra"}, {"り", "ri"}, {"る", "ru"}, {"れ", "re"}, {"ろ", "ro"},
            {"わ", "wa"}, {"ゐ", "wi"}, {"ゑ", "we"}, {"を", "o"}, {"ん", "n"},

            // Hiragana Dakuon / Handakuon
            {"が", "ga"}, {"ぎ", "gi"}, {"ぐ", "gu"}, {"げ", "ge"}, {"ご", "go"},
            {"ざ", "za"}, {"じ", "ji"}, {"ず", "zu"}, {"ぜ", "ze"}, {"ぞ", "zo"},
            {"だ", "da"}, {"ぢ", "ji"}, {"づ", "zu"}, {"で", "de"}, {"ど", "do"},
            {"ば", "ba"}, {"び", "bi"}, {"ぶ", "bu"}, {"べ", "be"}, {"ぼ", "bo"},
            {"ぱ", "pa"}, {"ぴ", "pi"}, {"ぷ", "pu"}, {"ぺ", "pe"}, {"ぽ", "po"},

            // Hiragana Yoon
            {"きゃ", "kya"}, {"きゅ", "kyu"}, {"きょ", "kyo"},
            {"しゃ", "sha"}, {"しゅ", "shu"}, {"しょ", "sho"},
            {"ちゃ", "cha"}, {"ちゅ", "chu"}, {"ちょ", "cho"},
            {"にゃ", "nya"}, {"にゅ", "nyu"}, {"にょ", "nyo"},
            {"ひゃ", "hya"}, {"ひゅ", "hyu"}, {"ひょ", "hyo"},
            {"みゃ", "mya"}, {"みゅ", "myu"}, {"みょ", "myo"},
            {"りゃ", "rya"}, {"りゅ", "ryu"}, {"りょ", "ryo"},
            {"ぎゃ", "gya"}, {"ぎゅ", "gyu"}, {"ぎょ", "gyo"},
            {"じゃ", "ja"}, {"じゅ", "ju"}, {"じょ", "jo"},
            {"びゃ", "bya"}, {"びゅ", "byu"}, {"びょ", "byo"},
            {"ぴゃ", "pya"}, {"ぴゅ", "pyu"}, {"ぴょ", "pyo"},

            // Katakana Seion
            {"ア", "a"}, {"イ", "i"}, {"ウ", "u"}, {"エ", "e"}, {"オ", "o"},
            {"カ", "ka"}, {"キ", "ki"}, {"ク", "ku"}, {"ケ", "ke"}, {"コ", "ko"},
            {"サ", "sa"}, {"シ", "shi"}, {"ス", "su"}, {"セ", "se"}, {"ソ", "so"},
            {"タ", "ta"}, {"チ", "chi"}, {"ツ", "tsu"}, {"テ", "te"}, {"ト", "to"},
            {"ナ", "na"}, {"ニ", "ni"}, {"ヌ", "nu"}, {"ネ", "ne"}, {"ノ", "no"},
            {"ハ", "ha"}, {"ヒ", "hi"}, {"フ", "fu"}, {"ヘ", "he"}, {"ホ", "ho"},
            {"マ", "ma"}, {"ミ", "mi"}, {"ム", "mu"}, {"メ", "me"}, {"モ", "mo"},
            {"ヤ", "ya"}, {"ユ", "yu"}, {"ヨ", "yo"},
            {"ラ", "ra"}, {"リ", "ri"}, {"ル", "ru"}, {"レ", "re"}, {"ロ", "ro"},
            {"ワ", "wa"}, {"ヰ", "wi"}, {"ヱ", "we"}, {"ヲ", "o"}, {"ン", "n"},

            // Katakana Dakuon / Handakuon
            {"ガ", "ga"}, {"ギ", "gi"}, {"グ", "gu"}, {"ゲ", "ge"}, {"ゴ", "go"},
            {"ザ", "za"}, {"ジ", "ji"}, {"ズ", "zu"}, {"ゼ", "ze"}, {"ゾ", "zo"},
            {"ダ", "da"}, {"ヂ", "ji"}, {"ヅ", "zu"}, {"デ", "de"}, {"ド", "do"},
            {"バ", "ba"}, {"ビ", "bi"}, {"ブ", "bu"}, {"ベ", "be"}, {"ボ", "bo"},
            {"パ", "pa"}, {"ピ", "pi"}, {"プ", "pu"}, {"ペ", "pe"}, {"ポ", "po"},

            // Katakana Yoon
            {"キャ", "kya"}, {"キュ", "kyu"}, {"キョ", "kyo"},
            {"シャ", "sha"}, {"シュ", "shu"}, {"ショ", "sho"},
            {"チャ", "cha"}, {"チュ", "chu"}, {"チョ", "cho"},
            {"ニャ", "nya"}, {"ニュ", "nyu"}, {"ニョ", "nyo"},
            {"ヒャ", "hya"}, {"ヒュ", "hyu"}, {"ヒョ", "hyo"},
            {"ミャ", "mya"}, {"ミュ", "myu"}, {"ミョ", "myo"},
            {"リャ", "rya"}, {"リュ", "ryu"}, {"リョ", "ryo"},
            {"ギャ", "gya"}, {"ギュ", "gyu"}, {"ギョ", "gyo"},
            {"ジャ", "ja"}, {"ジュ", "ju"}, {"ジョ", "jo"},
            {"ビャ", "bya"}, {"ビュ", "byu"}, {"ビョ", "byo"},
            {"ピャ", "pya"}, {"ピュ", "pyu"}, {"ピョ", "pyo"},
            {"ファ", "fa"}, {"フィ", "fi"}, {"フェ", "fe"}, {"フォ", "fo"},
            {"ティ", "ti"}, {"ディ", "di"}, {"トゥ", "tu"}, {"ドゥ", "du"},
            {"チェ", "che"}, {"シェ", "she"}, {"ジェ", "je"}
        };

        #endregion
    }
}
