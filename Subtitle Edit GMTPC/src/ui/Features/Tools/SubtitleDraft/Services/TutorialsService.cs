using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

public static class TutorialsService
{
    private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

    public const string OverviewOffline = """
# Giới thiệu sơ lược Subtitle Draft - GMTPC

**Subtitle Draft GMTPC** là bộ công cụ tối ưu hóa quy trình làm việc với phụ đề chuyên nghiệp (SRT, ASS), hỗ trợ biên dịch, cân bằng thời lượng, canh lề, tạo hiệu ứng Karaoke và xuất bản video.

### Các tính năng nổi bật:
1. **Hardware info**: Kiểm tra thông số CPU, GPU, RAM, Bo mạch chủ của hệ thống.
2. **Subtitle Tools**:
   - **Dialogue**: Tách lời thoại, kết hợp dịch thủ công hoặc dịch máy.
   - **Dialogue Normalize**: Chuẩn hóa câu thoại, ngắt câu tự động theo dấu câu.
   - **Translate Sentence / One Word**: Quản lý prompt dịch Anime / Phim / Game, tích hợp chuyển nhanh sang AI (ChatGPT, Qwen).
   - **Search Fonts**: Tìm và liệt kê các font chữ còn thiếu trong file ASS để tải nhanh trên Google.
   - **ASS Font Adjust**: Tăng giảm font size hàng loạt hoặc đổi tên font cho toàn bộ Styles.
   - **Subtitle Merge**: Ghép phụ đề song ngữ Engsub & Vietsub chuẩn xác, tùy chỉnh style.
3. **Subtitle Draft**: Dịch thời gian (shift time ±200ms) và nối khoảng cách (connect gap) thông minh.
4. **Subtitle Grid Editor**: Bảng biên tập phụ đề dạng lưới, đồng bộ 2 chiều, tinh chỉnh thời gian ±100ms.
5. **Convert Text to Subtitle**: Chuyển đổi văn bản thô hoặc văn bản có tên diễn viên thành phụ đề hoàn chỉnh, Multiple Replace, ngắt từ word-by-word.
6. **Karaoke**: Đầy đủ 9 subtab tạo phụ đề Karaoke chuẩn Arirang/California, âm tiết tiếng Việt/Nhật/Anh, hiệu ứng ASS tags.
""";

    public const string WorkflowOffline = """
# Quy trình làm việc chuẩn (Workflow Profiles)

### Profile 1: Dịch phụ đề mới (New Subtitle)
1. Dùng **Speech-to-text** hoặc nạp file phụ đề gốc vào tab **Dialogue**.
2. Xuất danh sách câu thoại sang tab **Translate Sentence**.
3. Dùng AI dịch sang tiếng Việt theo đúng ngữ cảnh.
4. Đưa bản dịch vào tab **Dialogue** để ghép lại timecode gốc.

### Profile 2: Hiệu chỉnh phụ đề hiện có (Existing Subtitle)
1. Nạp phụ đề vào **Subtitle Grid Editor**.
2. Kiểm tra chỉ số CPS (Characters Per Second), sửa các câu quá dài hoặc quá ngắn.
3. Sử dụng các phím tắt tăng giảm thời gian để khớp âm thanh.

### Profile 3: Làm Karaoke chuyên nghiệp
1. Nạp phụ đề vào tab **Karaoke Vietnamese** để tự động tách âm tiết và chèn ký tự `∞` / `♫`.
2. Tạo timecode centiseconds cho từng từ với **Karaoke Merge**.
3. Chuyển đổi sang 2 dòng Arirang / California với **1 to 2 Style Karaoke**.
4. Áp dụng hiệu ứng chạy chữ với tab **Effect**.
""";

    public const string ShortcutsOffline = """
# Danh sách phím tắt hữu ích

| Phím tắt | Chức năng | Vị trí áp dụng |
|---|---|---|
| **Ctrl + Z / Ctrl + Y** | Hoàn tác / Làm lại | Toàn bộ các ô nhập liệu |
| **Ctrl + A / Ctrl + C** | Chọn tất cả / Sao chép | Mọi khung soạn thảo |
| **Ctrl + Up / Ctrl + Down** | Chuyển dòng phụ đề trước / sau | Subtitle Grid Editor |
| **F1** | Mở bảng trợ giúp | Màn hình chính |
| **Shift + Space** | Tạm dừng / Phát video | Trình phát video |
| **Ctrl + Space** | Tự động cập nhật thời lượng | Soạn thảo phụ đề |
""";

    public static async Task<string> GetTutorialMarkdownAsync(int index)
    {
        return index switch
        {
            0 => OverviewOffline,
            1 => WorkflowOffline,
            2 => ShortcutsOffline,
            _ => OverviewOffline
        };
    }
}

