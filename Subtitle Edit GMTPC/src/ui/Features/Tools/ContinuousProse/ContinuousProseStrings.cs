using System;
using Nikse.SubtitleEdit.Logic;
using Nikse.SubtitleEdit.Logic.Config;

namespace Nikse.SubtitleEdit.Features.Tools.ContinuousProse;

public static class ContinuousProseStrings
{
    public static bool IsVietnamese =>
        Se.Settings.General.Language?.IndexOf("vietnam", StringComparison.OrdinalIgnoreCase) >= 0;

    public static string Title => IsVietnamese ? "Theo dõi văn xuôi" : "Continuous Prose Monitor";
    public static string MenuTitle => IsVietnamese ? "Theo dõi văn xuôi..." : "Continuous Prose Monitor...";

    public static string LineBreakOn => IsVietnamese ? "Xuống hàng khi gặp:" : "Line break on:";
    public static string Period => IsVietnamese ? "Dấu chấm ( . )" : "Period ( . )";
    public static string QuestionMark => IsVietnamese ? "Dấu hỏi ( ? )" : "Question mark ( ? )";
    public static string ExclamationMark => IsVietnamese ? "Dấu than ( ! )" : "Exclamation mark ( ! )";
    public static string Ellipsis => IsVietnamese ? "Ba chấm ( ... )" : "Ellipsis ( ... )";
    public static string Comma => IsVietnamese ? "Dấu phẩy ( , )" : "Comma ( , )";
    public static string OriginalNewLine => IsVietnamese ? "Dòng gốc ( \\n )" : "Original line break ( \\n )";

    public static string Refresh => IsVietnamese ? "Làm mới" : "Refresh";
    public static string CopyProse => IsVietnamese ? "Sao chép văn xuôi" : "Copy prose";
    public static string FontSize => IsVietnamese ? "Cỡ chữ:" : "Font size:";
    public static string SearchWatermark => IsVietnamese ? "Tìm từ trong văn xuôi..." : "Search word...";
    public static string FindNext => IsVietnamese ? "Tìm tiếp" : "Find next";
    public static string AutoScrollWithDataGrid => IsVietnamese ? "Tự cuộn theo DataGrid" : "Auto scroll with DataGrid";
    public static string AlwaysOnTop => IsVietnamese ? "Ghim cửa sổ" : "Always on top";

    public static string ParagraphHeader(int index, TimeSpan start, TimeSpan end) =>
        IsVietnamese
            ? $"¶ Đoạn {index}  [{start:hh\\:mm\\:ss\\.fff} ➔ {end:hh\\:mm\\:ss\\.fff}]"
            : $"¶ Paragraph {index}  [{start:hh\\:mm\\:ss\\.fff} ➔ {end:hh\\:mm\\:ss\\.fff}]";

    public static string TotalStats(int words, int lines, int paragraphs) =>
        IsVietnamese
            ? $"Tổng cộng: {words:N0} từ | {lines:N0} dòng phụ đề | {paragraphs:N0} đoạn văn"
            : $"Total: {words:N0} words | {lines:N0} subtitles | {paragraphs:N0} paragraphs";

    public static string SelectedInfo(int lineNumber, TimeSpan start, TimeSpan end, string word) =>
        IsVietnamese
            ? $"Đang chọn: Dòng #{lineNumber} [{start:hh\\:mm\\:ss\\.fff} ➔ {end:hh\\:mm\\:ss\\.fff}] - \"{word}\""
            : $"Selected: Line #{lineNumber} [{start:hh\\:mm\\:ss\\.fff} ➔ {end:hh\\:mm\\:ss\\.fff}] - \"{word}\"";

    public static string NoSelection => IsVietnamese ? "Chưa chọn từ nào" : "No word selected";
    public static string EmptySubtitles => IsVietnamese ? "Không có phụ đề nào để hiển thị." : "No subtitles to display.";
    public static string Ready => IsVietnamese ? "Sẵn sàng" : "Ready";
    public static string WordFound(string query, int lineNumber) =>
        IsVietnamese ? $"Tìm thấy từ '{query}' tại dòng #{lineNumber}" : $"Found '{query}' at line #{lineNumber}";
    public static string WordNotFound(string query) =>
        IsVietnamese ? $"Không tìm thấy từ: {query}" : $"Word not found: {query}";
    public static string CopiedToClipboard =>
        IsVietnamese ? "Đã sao chép toàn bộ văn xuôi vào Clipboard!" : "Prose text copied to clipboard!";

    // Karaoke feature strings
    public static string MakeKaraokeButton => IsVietnamese ? "🎤 Tạo câu Karaoke..." : "🎤 Make Karaoke Sentence...";
    public static string MakeKaraokeTitle => IsVietnamese ? "Tạo câu Karaoke từ văn xuôi" : "Make Karaoke Sentences from Prose";
    public static string MakeKaraokeSubtitle => IsVietnamese
        ? "Chuyển các đoạn văn xuôi (từ STT 1-từ) thành phụ đề câu Karaoke ASS có hiệu ứng quét màu"
        : "Convert continuous prose paragraphs into timed ASS karaoke sentences with color-wipe effects";
    public static string TagStyleLabel => IsVietnamese ? "Kiểu hiệu ứng Karaoke:" : "Karaoke effect style:";
    public static string Tag0_KfGold => IsVietnamese
        ? "{\\kf} Quét màu mượt - Vàng ánh kim (Classic Gold)"
        : "{\\kf} Smooth Color Sweep (Classic Gold)";
    public static string Tag1_KClassic => IsVietnamese
        ? "{\\k} Nhảy màu từng từ (Classic Step Jump)"
        : "{\\k} Step-by-Step Jump (Classic Jump)";
    public static string Tag2_KfCyanGlow => IsVietnamese
        ? "{\\kf} Xanh Neon phát sáng (Cyberpunk Cyan Glow)"
        : "{\\kf} Neon Cyan Glow (Cyberpunk)";
    public static string Tag3_KfHotPink => IsVietnamese
        ? "{\\kf} Hồng rực rỡ (K-Pop Hot Pink)"
        : "{\\kf} Hot Pink Pop (K-Pop Style)";
    public static string Tag4_KfElectricLime => IsVietnamese
        ? "{\\kf} Xanh lá dạ quang (Electric Lime Green)"
        : "{\\kf} Electric Lime Green (Ultra Vibrant)";
    public static string Tag5_KfSunsetOrange => IsVietnamese
        ? "{\\kf} Cam hoàng hôn (Sunset Flame Orange)"
        : "{\\kf} Sunset Flame Orange (Warm Energy)";
    public static string Tag6_KfPurpleViolet => IsVietnamese
        ? "{\\kf} Tím mộng mơ huyền ảo (Purple Violet Dream)"
        : "{\\kf} Purple Violet Dream (Aesthetic)";
    public static string Tag7_KModernCyan => IsVietnamese
        ? "{\\k} Nhảy màu từng từ - Xanh Cyan (Modern Cyan Jump)"
        : "{\\k} Modern Cyan Jump (Modern Punch)";
    public static string Tag8_KfRubyContrast => IsVietnamese
        ? "{\\kf} Chữ trắng viền Đỏ Ruby (Ruby Red Contrast)"
        : "{\\kf} Pure White on Ruby Red (High Contrast)";
    public static string Tag9_KfUnderline => IsVietnamese
        ? "{\\kf} Quét màu gạch chân (Underline Accent)"
        : "{\\kf} Underline Karaoke Accent (Lyricist)";
    public static string GapHandlingLabel => IsVietnamese ? "Xử lý khoảng cách giữa các từ:" : "Word transition & gap handling:";
    public static string FillGapsCheck => IsVietnamese
        ? "Kéo dài thời lượng từ trước đến đầu từ sau (quét mượt liên tục, không ngắt quãng)"
        : "Smooth transition (extend duration to next word's start time)";
    public static string EnsureAssStyleCheck => IsVietnamese
        ? "Tự động thiết lập màu sắc Karaoke tương phản trong ASS Style (Secondary -> Primary)"
        : "Set contrasting Karaoke colors in ASS Style (Secondary -> Primary)";
    public static string PreviewLabel => IsVietnamese ? "Xem trước các câu Karaoke mẫu:" : "Preview generated sentences:";
    public static string ApplyToGridButton => IsVietnamese ? "Áp dụng vào Subtitle Grid" : "Apply to Subtitle Grid";
    public static string CopyKaraokeButton => IsVietnamese ? "Sao chép mã Karaoke" : "Copy ASS Text";
    public static string ExportAssButton => IsVietnamese ? "Xuất file .ass..." : "Export .ass File...";
    public static string CloseButton => IsVietnamese ? "Đóng" : "Close";
    public static string KaraokeAppliedSuccess(int count) => IsVietnamese
        ? $"Đã tạo thành công {count} câu Karaoke ASS vào Subtitle Grid!"
        : $"Successfully created {count} Karaoke ASS sentences in Subtitle Grid!";
    public static string KaraokeStats(int sentences, int words, TimeSpan totalDuration) => IsVietnamese
        ? $"Tổng cộng: {sentences} câu | {words} từ | Thời lượng: {totalDuration:hh\\:mm\\:ss}"
        : $"Total: {sentences} sentences | {words} words | Duration: {totalDuration:hh\\:mm\\:ss}";
    public static string ExportAssSuccess(string fileName) => IsVietnamese
        ? $"Đã xuất file ASS thành công: {fileName}"
        : $"Successfully exported ASS file: {fileName}";
    public static string NoParagraphsToConvert => IsVietnamese
        ? "Không có đoạn văn nào để tạo câu Karaoke."
        : "No prose paragraphs available to generate karaoke sentences.";

    // Merge / Split sentence strings (Text to Subtitle style)
    public static string MergeSplitTitle => IsVietnamese ? "Gộp / tách câu:" : "Merge / Split rules:";
    public static string PunctuationLabel => IsVietnamese ? "Dấu câu:" : "Punctuation:";
    public static string CountAllChars => IsVietnamese ? "Đếm tất cả ký tự" : "Count all characters";
    public static string IgnorePunctuation => IsVietnamese ? "Bỏ qua dấu câu" : "Ignore punctuation";
    public static string CplLabel => IsVietnamese ? "CPL (Ký tự):" : "CPL (Chars):";
    public static string WordsLabel => IsVietnamese ? "Số từ:" : "Words:";
    public static string CpsLabel => IsVietnamese ? "CPS:" : "CPS:";
    public static string WordGapLabel => IsVietnamese ? "Word Gap (ms):" : "Word Gap (ms):";
    public static string AutoSplitGapLabel => IsVietnamese ? "Auto Split Gap (ms):" : "Auto Split Gap (ms):";
    public static string KeepContinuousCheck => IsVietnamese
        ? "Giữ câu liên tục (Keep continuous sentence)"
        : "Keep continuous sentence";
    public static string AutoSplitSentenceCheck => IsVietnamese
        ? "Tự ngắt theo dấu câu (Auto split sentence)"
        : "Auto split sentence";
    public static string ApplyMergedToGrid => IsVietnamese
        ? "🔀 Gộp câu vào DataGrid"
        : "🔀 Apply Merged to Grid";
    public static string AppliedMergedSuccess(int count) => IsVietnamese
        ? $"Đã gộp thành công {count} câu phụ đề vào DataGrid!"
        : $"Successfully applied {count} merged subtitle sentences to DataGrid!";
}
