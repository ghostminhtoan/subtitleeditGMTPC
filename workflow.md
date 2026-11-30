# Workflow Chuẩn - Subtitle Edit GMTPC (Avalonia C#)

Tài liệu quy tắc và luồng xử lý bắt buộc cho dự án Subtitle Edit GMTPC.

## 1. Quy tắc cốt lõi
- Luôn trả lời bằng tiếng Việt.
- Luôn sử dụng skill `teamwork-preview-protocol` và `prompt-optimizer` cho mọi tác vụ code.
- YAGNI & KISS: Sửa tối thiểu, đúng trọng tâm, tận dụng tối đa API/Helper có sẵn của Subtitle Edit (`UiUtil`, `FfmpegGenerator`, `MessageBox`, `IFileHelper`, `IWindowService`...).
- Tuân thủ MVVM (CommunityToolkit.Mvvm) và pattern UI code của Subtitle Edit Avalonia.
- Build dứt điểm đạt `0 error, 0 warning`.
- Luôn build/publish file exe standalone vào folder `Subtitle Edit GMTPC\publish\`.
- **BẢO TỒN DỮ LIỆU .PORTABLE**: TUYỆT ĐỐI CẤM xóa thư mục `.portable` trong `Subtitle Edit GMTPC\publish\` hoặc root. KHÔNG chạy lệnh xóa `publish/*`. Thư mục `.portable` chứa toàn bộ Settings.json (cấu hình cá nhân), Dictionaries, ffmpeg, OCR, models... Nếu cần dọn dẹp trước khi publish, CHỈ xóa riêng file `SubtitleEdit.exe`, tuyệt đối không đụng đến `.portable`.
- **BẮT BUỘC UPLOAD BETA**: Sau khi build/publish thành công, BẮT BUỘC LUÔN LUÔN TỰ ĐỘNG UPLOAD BETA LÊN GITHUB RELEASE (TAG BETA) bằng script `python "upload_beta_browser.py" --no-pause` hoặc `cmd /c "upload beta.cmd" --no-pause` (TUYỆT ĐỐI KHÔNG ĐƯỢC QUÊN HOẶC CHỜ NGƯỜI DÙNG NHẮC).
  - Phương thức: Microsoft Edge Direct-to-S3 tốc độ cao (không dùng GitHub API để stream upload file nặng).
  - Giám sát tốc độ: Trace tốc độ real-time từng giây; nếu trong 7 giây tốc độ upload < 10 Mbps thì tự động hủy và retry vô tận đến khi hoàn tất.
  - Cơ chế backup: Tự động đổi tên file cũ thành `zbackup.SubtitleEdit.exe` trước khi upload file mới.
- Sau khi code và upload xong: tự động commit local và cung cấp mã hash commit cho người dùng.
- TUYỆT ĐỐI CHỈ COMMIT LOCAL, KHÔNG ĐƯỢC PUSH GITHUB trừ khi người dùng yêu cầu rõ ràng.
- Luôn luôn trả về trạng thái chuẩn cuối mỗi phản hồi:
  - commit local: *<mã hash>*
  - commit github: "không"
  - path exe: *<đường dẫn file exe sau build>*

## 2. Kiến trúc dự án
- Nền tảng: Avalonia UI, .NET 10.0 (`net10.0`).
- Solution: `SubtitleEdit.sln`.
- Các project chính:
  - `src/libse/LibSE.csproj`: Thư viện lõi xử lý định dạng phụ đề, codec, stream.
  - `src/libuilogic/LibUiLogic.csproj`: Logic dùng chung cho UI.
  - `src/ui/UI.csproj`: Giao diện người dùng Avalonia chính (`SubtitleEdit.exe`).
- Build & Publish command:
  `dotnet publish "Subtitle Edit GMTPC/src/ui/UI.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugSymbols=false -p:DebugType=none -o "./Subtitle Edit GMTPC/publish/"`

## 3. Tiêu chuẩn giao diện & Menu
- Xây dựng UI bằng C# code thông qua helper `UiUtil` (theo đúng chuẩn hiện có của Subtitle Edit: `UiUtil.MakeLabel`, `UiUtil.MakeTextBox`, `UiUtil.MakeButtonBrowse`, `UiUtil.MakeButtonBar`, `Grid`, `StackPanel`...).
- Menu Video:
  - Menu chính tại `src/ui/Features/Main/Layout/InitMenu.cs`.
  - Native Mac menu tại `src/ui/Features/Main/Layout/InitNativeMacMenu.cs`.
- Hỗ trợ đa ngôn ngữ thông qua `Se.Language.Video` và các file `src/ui/Assets/Languages/*.json`.
