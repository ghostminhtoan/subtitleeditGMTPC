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
}
