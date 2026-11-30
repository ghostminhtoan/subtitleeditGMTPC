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
    public static string TagStyleLabel => IsVietnamese ? "Kiểu hiệu ứng Karaoke chung:" : "Default karaoke effect style:";
    public static string Tag0_WavePop => IsVietnamese
        ? "{\\kf} Lượn sóng phóng to chữ (Wave Pop Highlight)"
        : "{\\kf} Wave Pop Highlight (Dynamic)";
    public static string Tag1_WaveJump => IsVietnamese
        ? "{\\k} Lượn sóng nhảy chữ (Wave Step Jump)"
        : "{\\k} Wave Step Jump (Dynamic)";
    public static string Tag2_HeartbeatPulse => IsVietnamese
        ? "{\\kf} Nhịp tim đập đúp (Heartbeat Double Pulse)"
        : "{\\kf} Heartbeat Double Pulse";
    public static string Tag3_MechanicalPress => IsVietnamese
        ? "{\\kf} Ấn phím cơ nén chìm (Mechanical Press Click)"
        : "{\\kf} Mechanical Press Click";
    public static string Tag4_FlipUp3D => IsVietnamese
        ? "{\\frx} Lật lọng 3D trục X (3D Flip Up Roll)"
        : "{\\frx} 3D Flip Up Roll";
    public static string Tag5_ColumnSpin3D => IsVietnamese
        ? "{\\fry} Xoay trụ 3D trục Y (3D Column Spin)"
        : "{\\fry} 3D Column Spin";
    public static string Tag6_PendulumSwing => IsVietnamese
        ? "{\\frz} Đu đưa con lắc (Pendulum Rocking Swing)"
        : "{\\frz} Pendulum Rocking Swing";
    public static string Tag7_WindShear => IsVietnamese
        ? "{\\fax} Gió lướt xiên chéo (Kinetic Wind Shear)"
        : "{\\fax} Kinetic Wind Shear";
    public static string Tag8_KerningBreathe => IsVietnamese
        ? "{\\fsp} Giãn nở khoảng cách ký tự (Kerning Breathe)"
        : "{\\fsp} Kerning Breathe Expand";
    public static string Tag9_ItalicSurge => IsVietnamese
        ? "{\\i1} Lướt nghiêng nhấn nhá (Italic Emphasis Surge)"
        : "{\\i1} Italic Emphasis Surge";
    public static string Tag10_DropShadow3D => IsVietnamese
        ? "{\\shad} Bóng đổ 3D nhấc bổng (Floating 3D Shadow)"
        : "{\\shad} Floating 3D Drop Shadow";
    public static string Tag11_BorderShockwave => IsVietnamese
        ? "{\\bord} Xung lực viền chữ (Border Shockwave Punch)"
        : "{\\bord} Border Shockwave Punch";
    public static string Tag12_SoftGlowBloom => IsVietnamese
        ? "{\\blur} Tỏa sáng sương mờ (Soft Glow Bloom)"
        : "{\\blur} Soft Glow Bloom";
    public static string Tag13_GhostingReveal => IsVietnamese
        ? "{\\alpha} Mờ ảo hiện rõ dần (Ghosting Spotlight Reveal)"
        : "{\\alpha} Ghosting Spotlight Reveal";
    public static string Tag14_BoomDropSettle => IsVietnamese
        ? "{\\fsc} Bùng nổ kích thước định vị (Boom Drop & Settle)"
        : "{\\fsc} Boom Drop & Settle";
    public static string Tag15_GlitchJitter => IsVietnamese
        ? "{\\frz} Rung giật nhiễu số (Glitch Jitter Shake)"
        : "{\\frz} Glitch Jitter Shake";
    public static string Tag16_RippleWave => IsVietnamese
        ? "{\\fsc} Sóng lan tỏa liên hoàn (Neighbor Ripple Wave)"
        : "{\\fsc} Neighbor Ripple Wave";
    public static string Tag17_VerticalElevator => IsVietnamese
        ? "{\\fscy} Thang máy nhún bổng trục Y (Vertical Elevator Pop)"
        : "{\\fscy} Vertical Elevator Pop";
    public static string Tag18_CinemaSlowRise => IsVietnamese
        ? "{\\blur} Nâng lướt điện ảnh chậm rãi (Cinema Slow-Rise)"
        : "{\\blur} Cinema Slow-Rise & Glide";
    public static string Tag19_KfSmooth => IsVietnamese
        ? "{\\kf} Quét màu mượt chuẩn (Smooth Color Sweep)"
        : "{\\kf} Smooth Color Sweep (Classic)";
    public static string Tag20_KJump => IsVietnamese
        ? "{\\k} Nhảy màu từng từ chuẩn (Step-by-Step Jump)"
        : "{\\k} Step-by-Step Jump (Classic)";
    public static string Tag21_KProg => IsVietnamese
        ? "{\\K} Quét tiến trình (Progressive Fill)"
        : "{\\K} Progressive Fill";
    public static string DefaultEffectOption => IsVietnamese
        ? "-- [Theo hiệu ứng chung] --"
        : "-- [Use Default Effect] --";
    public static string TargetLinesLabel => IsVietnamese ? "Dòng chỉ định:" : "Target lines:";
    public static string AssignToLinesButton => IsVietnamese ? "🎯 Gán hiệu ứng" : "🎯 Assign Effect";
    public static string ResetLineEffectsButton => IsVietnamese ? "🔄 Đặt lại mặc định" : "🔄 Reset to Default";
    public static string SelectAllLinesButton => IsVietnamese ? "Chọn tất cả" : "Select All";
    public static string DeselectAllLinesButton => IsVietnamese ? "Bỏ chọn" : "Deselect All";
    public static string RangePlaceholder => IsVietnamese ? "VD: 1-3, 5, 8-10..." : "e.g. 1-3, 5, 8-10...";
    public static string SelectLinesTab => IsVietnamese ? "📋 Danh sách câu & Gán hiệu ứng" : "📋 Sentences & Effects";
    public static string PreviewTab => IsVietnamese ? "👁 Xem trước mã ASS" : "👁 ASS Dialogue Preview";
    public static string LineAssignedToast(int count) => IsVietnamese
        ? $"Đã gán hiệu ứng cho {count} câu chỉ định!"
        : $"Assigned effect to {count} specified sentences!";
    public static string LineResetToast(int count) => IsVietnamese
        ? $"Đã đặt lại {count} câu về hiệu ứng mặc định!"
        : $"Reset {count} sentences to default effect!";
    public static string PreviewEffectCheck => IsVietnamese
        ? "Xem trước hiệu ứng Karaoke (khi rê chuột vào ComboBox 2s)"
        : "Preview karaoke effect style (hover 2s on ComboBox)";
    public static string PreviewLineLabel => IsVietnamese ? "Dòng xem trước:" : "Preview line:";
    public static string HoverPreviewTitle(int lineIndex, string effectName) => IsVietnamese
        ? $"✨ Xem trước dòng #{lineIndex} - {effectName}:"
        : $"✨ Preview Line #{lineIndex} - {effectName}:";
    public static string PlayOnVideoButton => IsVietnamese ? "▶ Phát lại trên Video" : "▶ Replay on Video";
    public static string ClosePreviewButton => IsVietnamese ? "✖ Đóng" : "✖ Close";
    public static string GapHandlingLabel => IsVietnamese ? "Xử lý khoảng cách giữa các từ:" : "Word transition & gap handling:";
    public static string FillGapsCheck => IsVietnamese
        ? "Kéo dài thời lượng từ trước đến đầu từ sau (quét mượt liên tục, không ngắt quãng)"
        : "Smooth transition (extend duration to next word's start time)";
    public static string EnsureAssStyleCheck => IsVietnamese
        ? "Tự động thiết lập màu sắc Karaoke tương phản trong ASS Style (Secondary -> Primary)"
        : "Set contrasting Karaoke colors in ASS Style (Secondary -> Primary)";
    public static string PreviewLabel => IsVietnamese ? "Xem trước các câu Karaoke mẫu:" : "Preview generated sentences:";
    public static string ApplyToGridButton => IsVietnamese ? "Áp dụng vào Subtitle Grid" : "Apply to Subtitle Grid";
    public static string UndoButton => IsVietnamese ? "Hoàn tác" : "Undo";
    public static string RedoButton => IsVietnamese ? "Làm lại" : "Redo";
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

    // Manual break and restore strings
    public static string RestoreBreaks => IsVietnamese ? "↩ Khôi phục ngắt {**}" : "↩ Restore {**} breaks";
    public static string RestoredBreaksSuccess(int count) => IsVietnamese
        ? $"Đã khôi phục thành công {count} dòng có dấu ngắt {{**}}!"
        : $"Successfully restored {count} lines with {{**}} breaks!";
    public static string NoBreaksToRestore => IsVietnamese
        ? "Không tìm thấy dấu ngắt {**} nào để khôi phục."
        : "No {**} break markers found to restore.";
    public static string AddedManualBreak(int lineNumber) => IsVietnamese
        ? $"Đã thêm ngắt dòng {{**}} tại dòng #{lineNumber}"
        : $"Added {{**}} line break at line #{lineNumber}";
    public static string RemovedManualBreak(int lineNumber) => IsVietnamese
        ? $"Đã gỡ ngắt dòng {{**}} tại dòng #{lineNumber}"
        : $"Removed {{**}} line break at line #{lineNumber}";
    public static string ManualBreakTooltip => IsVietnamese
        ? "Đã ngắt dòng thủ công {**}. Nhấp chuột giữa để gỡ bỏ ngắt dòng này."
        : "Manual line break {**}. Middle-click to remove this break.";

    public static string RestoreOriginalGrid => IsVietnamese ? "↩ Hoàn tác về phụ đề gốc" : "↩ Restore Original Subtitles";
    public static string RestoredOriginalGridSuccess(int count) => IsVietnamese
        ? $"Đã hoàn tác thành công {count} dòng phụ đề gốc ban đầu vào DataGrid!"
        : $"Successfully restored {count} original subtitles to DataGrid!";
    public static string NoOriginalGridToRestore => IsVietnamese
        ? "Không có phụ đề gốc ban đầu nào để hoàn tác."
        : "No original subtitles found to restore.";

    public static string SnapshotLabel => IsVietnamese ? "📸 Snapshots:" : "📸 Snapshots:";
    public static string SaveSnapshot => IsVietnamese ? "💾 Lưu Snapshot" : "💾 Save Snapshot";
    public static string LoadSnapshot => IsVietnamese ? "📂 Tải Snapshot" : "📂 Load Snapshot";
    public static string DeleteSnapshot => IsVietnamese ? "🗑️ Xóa Snapshot" : "🗑️ Delete Snapshot";
    public static string SnapshotSaved(string name) => IsVietnamese
        ? $"Đã lưu snapshot '{name}' thành công!"
        : $"Successfully saved snapshot '{name}'!";
    public static string SnapshotLoaded(string name) => IsVietnamese
        ? $"Đã nạp snapshot '{name}' thành công vào Grid và Prose!"
        : $"Successfully loaded snapshot '{name}' to Grid and Prose!";
    public static string SnapshotDeleted => IsVietnamese
        ? "Đã xóa snapshot và cập nhật lại số thứ tự."
        : "Deleted snapshot and updated numbering.";
    public static string NoSnapshotSelected => IsVietnamese
        ? "Vui lòng chọn một snapshot để thao tác."
        : "Please select a snapshot first.";
    public static string SnapshotEmpty => IsVietnamese
        ? "Snapshot được chọn không có dữ liệu dòng phụ đề nào."
        : "The selected snapshot contains no subtitles.";
}
