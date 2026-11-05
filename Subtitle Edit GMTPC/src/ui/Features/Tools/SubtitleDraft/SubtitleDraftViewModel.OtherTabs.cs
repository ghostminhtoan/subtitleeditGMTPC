using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftViewModel
{
    // =========================================================================
    // 1. HARDWARE INFO
    // =========================================================================
    [ObservableProperty] private string _txtHwGpu = "Nhấn 'Tải thông tin phần cứng' để kiểm tra...";
    [ObservableProperty] private string _txtHwCpu = "Nhấn 'Tải thông tin phần cứng' để kiểm tra...";
    [ObservableProperty] private string _txtHwRam = "Nhấn 'Tải thông tin phần cứng' để kiểm tra...";
    [ObservableProperty] private string _txtHwMainboard = "Nhấn 'Tải thông tin phần cứng' để kiểm tra...";
    [ObservableProperty] private bool _isHwLoading;

    [RelayCommand]
    public async Task RefreshHardwareInfoAsync()
    {
        if (IsHwLoading) return;
        IsHwLoading = true;
        TxtHwGpu = "Đang kiểm tra GPU...";
        TxtHwCpu = "Đang kiểm tra CPU...";
        TxtHwRam = "Đang kiểm tra RAM...";
        TxtHwMainboard = "Đang kiểm tra Bo mạch chủ...";

        try
        {
            var (gpu, cpu, ram, mb) = await HardwareInfoService.GetAllHardwareInfoAsync();
            TxtHwGpu = gpu;
            TxtHwCpu = cpu;
            TxtHwRam = ram;
            TxtHwMainboard = mb;
            ShowToast("💻 Đã cập nhật thông tin phần cứng!");
        }
        catch (Exception ex)
        {
            TxtHwGpu = $"Lỗi: {ex.Message}";
        }
        finally
        {
            IsHwLoading = false;
        }
    }

    [RelayCommand] private async Task CopyHwGpu() => await CopyToClipboard(TxtHwGpu);
    [RelayCommand] private async Task CopyHwCpu() => await CopyToClipboard(TxtHwCpu);
    [RelayCommand] private async Task CopyHwRam() => await CopyToClipboard(TxtHwRam);
    [RelayCommand] private async Task CopyHwMainboard() => await CopyToClipboard(TxtHwMainboard);

    // =========================================================================
    // 2. TUTORIALS
    // =========================================================================
    [ObservableProperty] private int _selectedTutorialCategoryIndex;
    [ObservableProperty] private string _txtTutorialMarkdown = TutorialsService.OverviewOffline;
    [ObservableProperty] private string _txtTutorialStatus = "Sẵn sàng (Tài liệu offline)";

    partial void OnSelectedTutorialCategoryIndexChanged(int value)
    {
        _ = LoadTutorialContentAsync(value);
    }

    public async Task LoadTutorialContentAsync(int index)
    {
        TxtTutorialMarkdown = await TutorialsService.GetTutorialMarkdownAsync(index);
        TxtTutorialStatus = $"Đã tải tài liệu ({DateTime.Now:HH:mm:ss})";
    }

    [RelayCommand]
    private async Task RefreshTutorials()
    {
        await LoadTutorialContentAsync(SelectedTutorialCategoryIndex);
        ShowToast("📖 Đã làm mới tài liệu hướng dẫn!");
    }

    [RelayCommand]
    private async Task CopyTutorial() => await CopyToClipboard(TxtTutorialMarkdown);

    // =========================================================================
    // 3. SUBTITLE TOOLS
    // =========================================================================

    // --- Subtab 3.1: Dialogue Only ---
    [ObservableProperty] private string _txtDialogueInput = string.Empty;
    [ObservableProperty] private string _txtDialogueOutput = string.Empty;
    [ObservableProperty] private string _txtDialogueManual = string.Empty;
    [ObservableProperty] private string _txtDialogueMerged = string.Empty;
    [ObservableProperty] private string _txtDialogueFormat = string.Empty;

    private List<SubtitleDraftLine> _parsedDialogueLines = new();

    partial void OnTxtDialogueInputChanged(string value) => UpdateDialogueExtraction();
    partial void OnTxtDialogueManualChanged(string value) => UpdateDialogueMergedFromManual();

    private void UpdateDialogueExtraction()
    {
        var clean = SubtitleDraftParser.SanitizeContent(TxtDialogueInput);
        if (string.IsNullOrWhiteSpace(clean))
        {
            _parsedDialogueLines.Clear();
            TxtDialogueOutput = string.Empty;
            TxtDialogueMerged = string.Empty;
            TxtDialogueFormat = string.Empty;
            return;
        }

        var format = SubtitleDraftParser.DetectFormat(clean);
        _parsedDialogueLines = SubtitleDraftParser.Parse(clean);
        TxtDialogueFormat = $"({format} - {_parsedDialogueLines.Count} dòng)";

        var sb = new StringBuilder();
        int stt = 1;
        foreach (var l in _parsedDialogueLines)
        {
            string t = l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : l.OriginalText);
            t = t?.Replace("\r\n", " ").Replace("\n", " ") ?? string.Empty;
            sb.AppendLine($"{stt++}\t{t}");
        }
        TxtDialogueOutput = sb.ToString().TrimEnd();
        UpdateDialogueMergedFromManual();
    }

    private void UpdateDialogueMergedFromManual()
    {
        if (_parsedDialogueLines.Count == 0)
        {
            TxtDialogueMerged = string.Empty;
            return;
        }

        var manualLines = (TxtDialogueManual ?? string.Empty).Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var manualDict = new Dictionary<int, string>();
        for (int i = 0; i < manualLines.Length; i++)
        {
            var line = manualLines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            var tabParts = line.Split('\t');
            if (tabParts.Length >= 2 && int.TryParse(tabParts[0].Trim(), out int lineNum))
            {
                manualDict[lineNum] = tabParts[^1].Trim();
            }
            else
            {
                manualDict[i + 1] = line;
            }
        }

        var sbMerged = new StringBuilder();
        int currentNum = 1;
        foreach (var l in _parsedDialogueLines)
        {
            string replacedText = manualDict.TryGetValue(currentNum, out var textVal) ? textVal : (l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : l.OriginalText));
            currentNum++;

            if (l is AssDraftLine assLine)
            {
                sbMerged.AppendLine($"Dialogue: {assLine.Layer},{SubtitleDraftLine.FormatAssTime(assLine.StartTime)},{SubtitleDraftLine.FormatAssTime(assLine.EndTime)},{assLine.Style},{assLine.Name},{assLine.MarginL},{assLine.MarginR},{assLine.MarginV},{assLine.Effect},{replacedText}");
            }
            else
            {
                sbMerged.AppendLine((currentNum - 1).ToString());
                sbMerged.AppendLine($"{SubtitleDraftLine.FormatSrtTime(l.StartTime)} --> {SubtitleDraftLine.FormatSrtTime(l.EndTime)}");
                sbMerged.AppendLine(replacedText);
                sbMerged.AppendLine();
            }
        }

        TxtDialogueMerged = sbMerged.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyDialogueOutput() => await CopyToClipboard(TxtDialogueOutput);
    [RelayCommand] private async Task CopyDialogueMerged() => await CopyToClipboard(TxtDialogueMerged);

    // --- Subtab 3.2: Dialogue Normalize ---
    [ObservableProperty] private string _txtDialogueNormInput = string.Empty;
    [ObservableProperty] private string _txtDialogueNormSentence = string.Empty;
    [ObservableProperty] private string _txtDialogueNormEdited = string.Empty;
    [ObservableProperty] private string _txtDialogueNormOutput = string.Empty;
    [ObservableProperty] private string _txtDialogueNormCount = string.Empty;

    partial void OnTxtDialogueNormInputChanged(string value) => RunDialogueNormalizeSentence();
    partial void OnTxtDialogueNormEditedChanged(string value) => RunDialogueNormalizeRecombine();

    private void RunDialogueNormalizeSentence()
    {
        if (string.IsNullOrWhiteSpace(TxtDialogueNormInput))
        {
            TxtDialogueNormSentence = string.Empty;
            TxtDialogueNormCount = string.Empty;
            return;
        }

        var lines = TxtDialogueNormInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            var parts = trimmed.Split('\t');
            string content = parts.Length > 1 ? parts[^1] : trimmed;
            sb.Append(content).Append(" ");
        }

        var fullText = sb.ToString().Trim();
        var normalized = Regex.Replace(fullText, @"(?<=[\.\!\?\:\…])\s+", " § ");
        TxtDialogueNormSentence = normalized;
        TxtDialogueNormEdited = normalized;
        TxtDialogueNormCount = $"({lines.Length} dòng)";
    }

    private void RunDialogueNormalizeRecombine()
    {
        if (string.IsNullOrWhiteSpace(TxtDialogueNormEdited))
        {
            TxtDialogueNormOutput = string.Empty;
            return;
        }

        var sentences = TxtDialogueNormEdited.Split(new[] { "§" }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        int stt = 1;
        foreach (var s in sentences)
        {
            var trimmed = s.Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                sb.AppendLine($"{stt++}\t{trimmed}");
            }
        }
        TxtDialogueNormOutput = sb.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyDialogueNormSentence() => await CopyToClipboard(TxtDialogueNormSentence);
    [RelayCommand] private async Task CopyDialogueNormOutput() => await CopyToClipboard(TxtDialogueNormOutput);

    // --- Subtab 3.3: Translate ---
    [ObservableProperty] private string _txtTransSubInput = string.Empty;
    [ObservableProperty] private string _txtTransSentence = string.Empty;
    [ObservableProperty] private string _txtTransPrompt = string.Empty;
    [ObservableProperty] private string _txtTransResult = string.Empty;
    [ObservableProperty] private string _txtTransMerged = string.Empty;

    partial void OnTxtTransSubInputChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            TxtTransSentence = string.Empty;
            TxtTransPrompt = string.Empty;
            return;
        }

        var parsed = SubtitleDraftParser.Parse(value);
        var sb = new StringBuilder();
        int num = 1;
        foreach (var l in parsed)
        {
            string t = l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : l.OriginalText);
            sb.AppendLine($"{num++}. {t}");
        }

        TxtTransSentence = sb.ToString().TrimEnd();
        TxtTransPrompt = $"Dịch các câu thoại sau sang tiếng Việt chuẩn, giữ nguyên số thứ tự 1., 2.:\n\n{TxtTransSentence}";
    }

    [RelayCommand] private async Task CopyTransPrompt() => await CopyToClipboard(TxtTransPrompt);
    [RelayCommand] private async Task CopyTransMerged() => await CopyToClipboard(TxtTransMerged);

    // --- Subtab 3.4: Subtitle Merge ---
    [ObservableProperty] private string _txtMergeSubA = string.Empty;
    [ObservableProperty] private string _txtMergeSubB = string.Empty;
    [ObservableProperty] private string _txtMergeResult = string.Empty;
    [ObservableProperty] private int _mergeModeIndex; // 0: Xen kẽ (A1 B1 A2 B2), 1: Theo nhóm (A1 A2 ... B1 B2)

    [RelayCommand]
    private void RunSubtitleMergeAction()
    {
        var linesA = SubtitleDraftParser.Parse(TxtMergeSubA);
        var linesB = SubtitleDraftParser.Parse(TxtMergeSubB);

        if (linesA.Count == 0 && linesB.Count == 0)
        {
            TxtMergeResult = string.Empty;
            return;
        }

        var orderedLines = new List<SubtitleDraftLine>();

        if (MergeModeIndex == 0)
        {
            // Xen kẽ: A1, B1, A2, B2...
            int maxCount = Math.Max(linesA.Count, linesB.Count);
            for (int i = 0; i < maxCount; i++)
            {
                if (i < linesA.Count) orderedLines.Add(linesA[i]);
                if (i < linesB.Count) orderedLines.Add(linesB[i]);
            }
        }
        else
        {
            // Theo nhóm: A1, A2... B1, B2...
            orderedLines.AddRange(linesA);
            orderedLines.AddRange(linesB);
        }

        bool hasAss = orderedLines.Any(l => l is AssDraftLine);
        bool hasSrt = orderedLines.Any(l => l is SrtDraftLine);

        if (hasAss)
        {
            TxtMergeResult = string.Join(Environment.NewLine, orderedLines.Select(l => l.Content));
        }
        else if (hasSrt)
        {
            var sb = new StringBuilder();
            int stt = 1;
            foreach (var l in orderedLines)
            {
                if (l is SrtDraftLine srt)
                {
                    sb.AppendLine((stt++).ToString());
                    sb.AppendLine($"{SubtitleDraftLine.FormatSrtTime(srt.StartTime)} --> {SubtitleDraftLine.FormatSrtTime(srt.EndTime)}");
                    sb.AppendLine(srt.Text);
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine(l.Content);
                }
            }
            TxtMergeResult = sb.ToString().TrimEnd();
        }
        else
        {
            // Text thô thuần túy
            TxtMergeResult = string.Join(Environment.NewLine, orderedLines.Select(l => l.Content));
        }

        string modeName = MergeModeIndex == 0 ? "Xen kẽ (A1 B1 A2 B2)" : "Theo nhóm (A1 A2... B1 B2)";
        ShowToast($"🔗 Đã ghép song ngữ ({modeName}) thành công!");
    }

    [RelayCommand] private async Task CopyMergeResult() => await CopyToClipboard(TxtMergeResult);

    // --- Subtab 3.5: Search Fonts ---
    [ObservableProperty] private string _txtSearchFontsInput = string.Empty;
    [ObservableProperty] private string _txtSearchFontsStats = string.Empty;
    [ObservableProperty] private string? _selectedMissingFont;
    [ObservableProperty] private string? _selectedInstalledFont;

    public ObservableCollection<string> MissingFontsList { get; } = new();
    public ObservableCollection<string> InstalledFontsList { get; } = new();

    private static HashSet<string>? _systemFontsCache;

    public static HashSet<string> GetSystemFonts()
    {
        if (_systemFontsCache != null && _systemFontsCache.Count > 0)
        {
            return _systemFontsCache;
        }

        var fonts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var f in FontHelper.GetSystemFonts())
            {
                if (!string.IsNullOrWhiteSpace(f)) fonts.Add(f.Trim());
            }
        }
        catch { }

        try
        {
            foreach (var f in FontHelper.GetLibAssaFonts())
            {
                if (!string.IsNullOrWhiteSpace(f)) fonts.Add(f.Trim());
            }
        }
        catch { }

        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts");
                if (key != null)
                {
                    foreach (var val in key.GetValueNames())
                    {
                        string cleaned = val.Replace("(TrueType)", "").Replace("(OpenType)", "").Replace("(All types)", "").Trim();
                        if (!string.IsNullOrWhiteSpace(cleaned)) fonts.Add(cleaned);
                    }
                }
            }
            catch { }

            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts");
                if (key != null)
                {
                    foreach (var val in key.GetValueNames())
                    {
                        string cleaned = val.Replace("(TrueType)", "").Replace("(OpenType)", "").Replace("(All types)", "").Trim();
                        if (!string.IsNullOrWhiteSpace(cleaned)) fonts.Add(cleaned);
                    }
                }
            }
            catch { }
        }

        _systemFontsCache = fonts;
        return fonts;
    }

    partial void OnTxtSearchFontsInputChanged(string value)
    {
        ParseSearchFontsStyles(value);
    }

    private void ParseSearchFontsStyles(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            MissingFontsList.Clear();
            InstalledFontsList.Clear();
            TxtSearchFontsStats = string.Empty;
            return;
        }

        var stylesOnly = ExtractSearchFontsStylesOnlyInput(rawInput);
        var lines = stylesOnly.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var fontNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int styleCount = 0;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("Style:", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("Style :", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            styleCount++;
            var parts = trimmed.Split(',');
            if (parts.Length < 3) continue;

            var fontName = parts[1].Trim();
            if (!string.IsNullOrWhiteSpace(fontName))
            {
                fontNames.Add(fontName);
            }
        }

        var sysFonts = GetSystemFonts();
        MissingFontsList.Clear();
        InstalledFontsList.Clear();

        foreach (var font in fontNames.OrderBy(f => f))
        {
            if (sysFonts.Contains(font))
            {
                InstalledFontsList.Add(font);
            }
            else
            {
                MissingFontsList.Add(font);
            }
        }

        TxtSearchFontsStats = $"({styleCount} styles - {MissingFontsList.Count} font thiếu | {InstalledFontsList.Count} font đã có)";

        if (MissingFontsList.Count > 0)
        {
            ShowToast($"⚠️ Phát hiện {MissingFontsList.Count} font chưa có trên Windows!");
        }
    }

    private static string ExtractSearchFontsStylesOnlyInput(string inputText)
    {
        if (string.IsNullOrWhiteSpace(inputText)) return string.Empty;

        var lines = inputText.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
        var outputLines = new List<string>();
        bool foundStylesSection = false;
        bool inStylesSection = false;
        bool hasStyleLines = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();

            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                if (line.Equals("[V4+ Styles]", StringComparison.OrdinalIgnoreCase) ||
                    line.Equals("[V4 Styles]", StringComparison.OrdinalIgnoreCase))
                {
                    foundStylesSection = true;
                    inStylesSection = true;
                    outputLines.Add(line);
                    continue;
                }

                if (inStylesSection)
                {
                    break;
                }
            }

            if (inStylesSection)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.StartsWith("Format:", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Style:", StringComparison.OrdinalIgnoreCase) ||
                    line.StartsWith("Style :", StringComparison.OrdinalIgnoreCase))
                {
                    outputLines.Add(line);
                    if (line.StartsWith("Style", StringComparison.OrdinalIgnoreCase))
                    {
                        hasStyleLines = true;
                    }
                }
                continue;
            }

            if (!foundStylesSection &&
                (line.StartsWith("Format:", StringComparison.OrdinalIgnoreCase) ||
                 line.StartsWith("Style:", StringComparison.OrdinalIgnoreCase) ||
                 line.StartsWith("Style :", StringComparison.OrdinalIgnoreCase)))
            {
                outputLines.Add(line);
                if (line.StartsWith("Style", StringComparison.OrdinalIgnoreCase))
                {
                    hasStyleLines = true;
                }
            }
        }

        return hasStyleLines ? string.Join(Environment.NewLine, outputLines).TrimEnd() : inputText;
    }

    [RelayCommand]
    private void LoadFromMainWindowToSearchFonts()
    {
        var info = _getMainWindowSubtitleProvider?.Invoke();
        var sub = info?.Subtitle ?? _lastLoadedSubtitle;
        if (sub == null)
        {
            ShowToast("⚠️ Không có phụ đề nào trong MainWindow!");
            return;
        }

        string content = string.Empty;
        if (!string.IsNullOrWhiteSpace(sub.Header) && sub.Header.Contains("Style", StringComparison.OrdinalIgnoreCase))
        {
            content = sub.Header;
        }
        else
        {
            try
            {
                content = sub.ToText(new AdvancedSubStationAlpha());
            }
            catch
            {
                content = sub.Header ?? string.Empty;
            }
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            ShowToast("⚠️ Phụ đề hiện tại không có Styles nào!");
            return;
        }

        var stylesOnly = ExtractSearchFontsStylesOnlyInput(content);
        TxtSearchFontsInput = !string.IsNullOrWhiteSpace(stylesOnly) ? stylesOnly : content;
        ShowToast($"📥 Đã nạp styles từ MainWindow vào Search Fonts!");
    }

    [RelayCommand]
    private async Task SearchMissingFontsOnGoogle()
    {
        if (MissingFontsList.Count == 0)
        {
            ShowToast("ℹ️ Không có font nào bị thiếu!");
            return;
        }

        var fontsToSearch = new List<string>();
        if (!string.IsNullOrWhiteSpace(SelectedMissingFont) && MissingFontsList.Contains(SelectedMissingFont))
        {
            fontsToSearch.Add(SelectedMissingFont);
        }
        else
        {
            fontsToSearch.AddRange(MissingFontsList);
        }

        foreach (var font in fontsToSearch)
        {
            try
            {
                var query = Uri.EscapeDataString($"{font} font download");
                var url = $"https://www.google.com/search?q={query}";
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
                await Task.Delay(500);
            }
            catch (Exception ex)
            {
                SeLogger.Error(ex, $"Lỗi mở Google tìm kiếm font: {font}");
            }
        }

        ShowToast($"🔍 Đã mở Google tìm kiếm cho {fontsToSearch.Count} font!");
    }

    // --- Subtab 3.6: ASS Font Adjust ---
    [ObservableProperty] private string _txtAssFontInput = string.Empty;
    [ObservableProperty] private string _txtAssFontTarget = "Arial";
    [ObservableProperty] private string _txtAssFontSize = "48";
    [ObservableProperty] private string _txtAssFontOutput = string.Empty;

    [RelayCommand]
    private void ApplyAssFontAdjust()
    {
        if (string.IsNullOrWhiteSpace(TxtAssFontInput)) return;

        var lines = TxtAssFontInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();

        foreach (var line in lines)
        {
            if (line.StartsWith("Style:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(',');
                if (parts.Length >= 3)
                {
                    parts[1] = TxtAssFontTarget.Trim();
                    parts[2] = TxtAssFontSize.Trim();
                    sb.AppendLine(string.Join(",", parts));
                    continue;
                }
            }
            sb.AppendLine(line);
        }

        TxtAssFontOutput = sb.ToString().TrimEnd();
        ShowToast("🔤 Đã cập nhật Font và Size cho Style ASS!");
    }

    [RelayCommand] private async Task CopyAssFontOutput() => await CopyToClipboard(TxtAssFontOutput);

    // =========================================================================
    // 4. SUBTITLE DRAFT MASTER
    // =========================================================================
    [ObservableProperty] private string _txtDraftOriginal = string.Empty;
    [ObservableProperty] private string _txtDraftTimeCode = string.Empty;
    [ObservableProperty] private string _txtDraftConnectGap = string.Empty;
    [ObservableProperty] private string _txtDraftResult = string.Empty;
    [ObservableProperty] private string _txtDraftFormatBadge = string.Empty;
    [ObservableProperty] private int _draftTotalShiftMs;

    partial void OnTxtDraftOriginalChanged(string value)
    {
        DraftTotalShiftMs = 0;
        UpdateDraftOutputs();
    }

    private void UpdateDraftOutputs()
    {
        var clean = SubtitleDraftParser.SanitizeContent(TxtDraftOriginal);
        if (string.IsNullOrWhiteSpace(clean))
        {
            TxtDraftTimeCode = string.Empty;
            TxtDraftConnectGap = string.Empty;
            TxtDraftResult = string.Empty;
            TxtDraftFormatBadge = string.Empty;
            return;
        }

        var format = SubtitleDraftParser.DetectFormat(clean);
        var lines = SubtitleDraftParser.Parse(clean);
        TxtDraftFormatBadge = $"({format} - {lines.Count} dòng)";

        var shifted = SubtitleDraftParser.ShiftTime(lines, DraftTotalShiftMs);
        TxtDraftTimeCode = string.Join(Environment.NewLine, shifted.Select(l => l.Content));

        var connected = SubtitleDraftParser.ConnectGap(shifted);
        TxtDraftConnectGap = string.Join(Environment.NewLine, connected.Select(l => l.Content));

        TxtDraftResult = TxtDraftConnectGap;
    }

    [RelayCommand]
    private void DraftShiftTimePlus200()
    {
        DraftTotalShiftMs += 200;
        UpdateDraftOutputs();
        ShowToast($"⏱️ Đã shift +200ms (Tổng: {DraftTotalShiftMs}ms)!");
    }

    [RelayCommand]
    private void DraftShiftTimeMinus200()
    {
        DraftTotalShiftMs -= 200;
        UpdateDraftOutputs();
        ShowToast($"⏱️ Đã shift -200ms (Tổng: {DraftTotalShiftMs}ms)!");
    }

    [RelayCommand]
    private void DraftConnectGap()
    {
        UpdateDraftOutputs();
        ShowToast("🔗 Đã kết nối khoảng cách (Connect Gap)!");
    }

    [RelayCommand] private async Task CopyDraftResult() => await CopyToClipboard(TxtDraftResult);

    // =========================================================================
    // 5. LOAD FROM MAINWINDOW COMMANDS (SUBTITLE TOOLS & SUBTITLE DRAFT)
    // =========================================================================
    [RelayCommand]
    private void LoadFromMainWindowToTools()
    {
        string? text = GetMainWindowSubtitleText(out int count);
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowToast("⚠️ Không có dòng phụ đề nào trong MainWindow để nạp!");
            return;
        }

        TxtDialogueInput = text;
        ShowToast($"📥 Đã nạp {count} dòng phụ đề từ MainWindow vào Subtitle Tools!");
    }

    [RelayCommand]
    private void LoadFromMainWindowToDraft()
    {
        string? text = GetMainWindowSubtitleText(out int count);
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowToast("⚠️ Không có dòng phụ đề nào trong MainWindow để nạp!");
            return;
        }

        TxtDraftOriginal = text;
        ShowToast($"📥 Đã nạp {count} dòng phụ đề từ MainWindow vào Subtitle Draft!");
    }

    // =========================================================================
    // 6. CONVERT TEXT TO SUBTITLE (FULL 100% .NET 4.8 CLONE)
    // =========================================================================

    // --- Subtab 6.1: Text to Subtitle ---
    [ObservableProperty] private string _txtTextToSubInput = string.Empty;
    [ObservableProperty] private string _txtTextToSubOutput = string.Empty;
    [ObservableProperty] private string _txtTextToSubStats = string.Empty;

    [ObservableProperty] private int _textToSubPunctuationIndex = 1; // 0: Count all, 1: Ignore punct
    [ObservableProperty] private string _textToSubMaxChars = "500";
    [ObservableProperty] private string _textToSubMaxWords = "0";
    [ObservableProperty] private string _textToSubCps = "17.0";
    [ObservableProperty] private string _textToSubWordGap = "100";
    [ObservableProperty] private string _textToSubSentenceGap = "200";

    [ObservableProperty] private bool _textToSubKeepContinuous;
    [ObservableProperty] private bool _textToSubAutoBreak;
    [ObservableProperty] private bool _textToSubEachLine;

    // 12 CheckBox dấu ngắt
    [ObservableProperty] private bool _textToSubSplitComma = true;
    [ObservableProperty] private bool _textToSubSplitPeriod = true;
    [ObservableProperty] private bool _textToSubSplitExclamation = true;
    [ObservableProperty] private bool _textToSubSplitQuestion = true;
    [ObservableProperty] private bool _textToSubSplitColon;
    [ObservableProperty] private bool _textToSubSplitEllipsis = true;
    [ObservableProperty] private bool _textToSubSplitQuote;
    [ObservableProperty] private bool _textToSubSplitSlash;
    [ObservableProperty] private bool _textToSubSplitBackslash;
    [ObservableProperty] private bool _textToSubSplitPipe;
    [ObservableProperty] private bool _textToSubSplitHyphen;
    [ObservableProperty] private bool _textToSubSplitEnDash;
    [ObservableProperty] private bool _textToSubKeepOutline = true;

    private List<TextSubSegmentItem> _currentTextToSubSegments = new();

    public AutoSplitOptions GetCurrentAutoSplitOptions()
    {
        return new AutoSplitOptions
        {
            Enabled = TextToSubAutoBreak,
            SplitComma = TextToSubSplitComma,
            SplitPeriod = TextToSubSplitPeriod,
            SplitExclamation = TextToSubSplitExclamation,
            SplitQuestion = TextToSubSplitQuestion,
            SplitColon = TextToSubSplitColon,
            SplitEllipsis = TextToSubSplitEllipsis,
            SplitQuote = TextToSubSplitQuote,
            SplitSlash = TextToSubSplitSlash,
            SplitBackslash = TextToSubSplitBackslash,
            SplitPipe = TextToSubSplitPipe,
            SplitHyphen = TextToSubSplitHyphen,
            SplitEnDash = TextToSubSplitEnDash,
            KeepOutlineNumberedTogether = TextToSubKeepOutline
        };
    }

    [RelayCommand]
    public void ConvertTextToSubtitleAction()
    {
        int.TryParse(TextToSubMaxChars, out int maxChars);
        int.TryParse(TextToSubMaxWords, out int maxWords);
        double.TryParse(TextToSubCps, out double cps);
        int.TryParse(TextToSubWordGap, out int wordGap);
        int.TryParse(TextToSubSentenceGap, out int sentGap);
        bool ignorePunct = TextToSubPunctuationIndex == 1;

        var (output, stats, segs) = TextToSubtitleService.ConvertTextToSubtitleFull(
            TxtTextToSubInput,
            maxChars,
            maxWords,
            cps,
            ignorePunct,
            wordGap,
            sentGap,
            TextToSubKeepContinuous,
            TextToSubAutoBreak,
            TextToSubEachLine,
            GetCurrentAutoSplitOptions()
        );

        TxtTextToSubOutput = output;
        TxtTextToSubStats = stats;
        _currentTextToSubSegments = segs;
        ShowToast("✂️ Đã chuyển đổi văn bản sang phụ đề ASS!");
    }

    [RelayCommand] private async Task CopyTextToSubFull() => await CopyToClipboard(TxtTextToSubOutput);

    [RelayCommand]
    private async Task CopyTextToSubSentence()
    {
        if (_currentTextToSubSegments.Count == 0) return;
        var textOnly = string.Join(Environment.NewLine, _currentTextToSubSegments.Select(s => s.Text));
        await CopyToClipboard(textOnly);
    }

    [RelayCommand]
    private async Task ExportTextToSubAss()
    {
        if (string.IsNullOrWhiteSpace(TxtTextToSubOutput)) return;
        var fullAss = new StringBuilder();
        fullAss.AppendLine("[Script Info]");
        fullAss.AppendLine("Title: Text to Subtitle GMTPC");
        fullAss.AppendLine("ScriptType: v4.00+");
        fullAss.AppendLine("Collisions: Normal");
        fullAss.AppendLine("PlayDepth: 0");
        fullAss.AppendLine();
        fullAss.AppendLine("[V4+ Styles]");
        fullAss.AppendLine("Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding");
        fullAss.AppendLine("Style: Default,Arial,20,&H00FFFFFF,&H000000FF,&H00000000,&H00000000,0,0,0,0,100,100,0,0,1,2,2,2,10,10,10,1");
        fullAss.AppendLine();
        fullAss.AppendLine("[Events]");
        fullAss.AppendLine("Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text");
        fullAss.AppendLine(TxtTextToSubOutput);
        await CopyToClipboard(fullAss.ToString());
        ShowToast("💾 Đã copy toàn bộ nội dung ASS đầy đủ Header ra Clipboard!");
    }

    [RelayCommand]
    private async Task ExportTextToSubSrt()
    {
        if (_currentTextToSubSegments.Count == 0) return;
        double.TryParse(TextToSubCps, out double cps);
        int.TryParse(TextToSubWordGap, out int wordGap);
        int.TryParse(TextToSubSentenceGap, out int sentGap);
        bool ignorePunct = TextToSubPunctuationIndex == 1;

        var srt = TextToSubtitleService.BuildSrtOutput(_currentTextToSubSegments, cps, ignorePunct, wordGap, sentGap);
        await CopyToClipboard(srt);
        ShowToast("💾 Đã copy phụ đề SRT ra Clipboard!");
    }

    // --- Subtab 6.2: Text to Subtitle with Actor ---
    [ObservableProperty] private string _txtActorSubInput = string.Empty;
    [ObservableProperty] private string _txtActorSubOutput = string.Empty;
    [ObservableProperty] private string _txtActorSubStats = string.Empty;
    [ObservableProperty] private string _txtActorPrefixStyle = "Style ";
    [ObservableProperty] private string _txtActorPrefixActor = "Actor ";

    public ObservableCollection<ActorStyleItem> ActorsList { get; } = new();
    [ObservableProperty] private ActorStyleItem? _selectedActor;

    [ObservableProperty] private string _txtActorEditTag = string.Empty;
    [ObservableProperty] private string _txtActorEditActorName = string.Empty;
    [ObservableProperty] private string _txtActorEditStyleName = string.Empty;
    [ObservableProperty] private string _txtActorEditStyleDef = "UVN Van,55,&H00FFFFFF,&H0000FFFF,&H00FF3000,&H00000000,-1,0,0,0,100,100,0,0,1,1,1,2,10,10,10,1";

    partial void OnSelectedActorChanged(ActorStyleItem? value)
    {
        if (value == null) return;
        TxtActorEditTag = value.Tag;
        TxtActorEditActorName = value.ActorName;
        TxtActorEditStyleName = value.StyleName;
        TxtActorEditStyleDef = value.StyleDefinition;
    }

    [RelayCommand]
    private void ActorScan()
    {
        var scanned = TextToSubtitleService.ScanActorsFromText(TxtActorSubInput, TxtActorPrefixStyle, TxtActorPrefixActor);
        ActorsList.Clear();
        foreach (var a in scanned) ActorsList.Add(a);
        if (ActorsList.Count > 0) SelectedActor = ActorsList[0];
        ShowToast($"🔍 Đã quét được {ActorsList.Count} nhân vật từ kịch bản!");
    }

    [RelayCommand]
    private void ActorAdd()
    {
        int nextId = ActorsList.Count + 1;
        var item = new ActorStyleItem($"Tag{nextId}", $"{TxtActorPrefixActor}{nextId}", $"{TxtActorPrefixStyle}{nextId}");
        ActorsList.Add(item);
        SelectedActor = item;
    }

    [RelayCommand]
    private void ActorDelete()
    {
        if (SelectedActor != null)
        {
            ActorsList.Remove(SelectedActor);
            SelectedActor = ActorsList.FirstOrDefault();
        }
    }

    [RelayCommand]
    private void ActorClearAll()
    {
        ActorsList.Clear();
        SelectedActor = null;
    }

    [RelayCommand]
    private void ActorSaveEdit()
    {
        if (SelectedActor == null) return;
        SelectedActor.Tag = TxtActorEditTag;
        SelectedActor.ActorName = TxtActorEditActorName;
        SelectedActor.StyleName = TxtActorEditStyleName;
        SelectedActor.StyleDefinition = TxtActorEditStyleDef;
        ShowToast("💾 Đã cập nhật thông tin Diễn viên & Style!");
    }

    [RelayCommand]
    private void ActorSample()
    {
        TxtActorSubInput = "[Nam]: Xin chào mọi người, hôm nay thời tiết thật đẹp!\n[Lan]: Chào anh Nam, chúng ta cùng đi dạo nhé.\n[Nam]: Ý kiến tuyệt vời, chúng ta ghé quán cà phê bên kia đường luôn.";
    }

    [RelayCommand]
    private void ConvertActorSubAction()
    {
        int.TryParse(TextToSubMaxChars, out int maxChars);
        int.TryParse(TextToSubMaxWords, out int maxWords);
        double.TryParse(TextToSubCps, out double cps);
        int.TryParse(TextToSubWordGap, out int wordGap);
        int.TryParse(TextToSubSentenceGap, out int sentGap);
        bool ignorePunct = TextToSubPunctuationIndex == 1;

        var (output, stats, _) = TextToSubtitleService.ConvertTextWithActors(
            TxtActorSubInput,
            ActorsList,
            maxChars,
            maxWords,
            cps,
            ignorePunct,
            wordGap,
            sentGap,
            TextToSubKeepContinuous,
            TextToSubAutoBreak,
            TextToSubEachLine,
            GetCurrentAutoSplitOptions()
        );

        TxtActorSubOutput = output;
        TxtActorSubStats = stats;
        ShowToast("🎭 Đã chuyển đổi kịch bản có Actor sang phụ đề ASS!");
    }

    [RelayCommand] private async Task CopyActorSub() => await CopyToClipboard(TxtActorSubOutput);

    // --- Subtab 6.3: Multiple Replace ---
    [ObservableProperty] private string _txtMultiReplaceInput = string.Empty;
    [ObservableProperty] private string _txtMultiReplaceRules = "Canada||Ca na đa\nUSA||Nước Mỹ\nTokyo||Tô ki ô";
    [ObservableProperty] private string _txtMultiReplaceOutput = string.Empty;
    [ObservableProperty] private string _txtMultiReplaceStats = string.Empty;

    [ObservableProperty] private bool _multiReplaceMatchCase;
    [ObservableProperty] private bool _multiReplaceWholeWord;
    [ObservableProperty] private bool _multiReplaceWrapAround;
    [ObservableProperty] private bool _multiReplaceOnlyDialogue = true;

    [RelayCommand]
    private void MultiReplaceToggleDirection()
    {
        TxtMultiReplaceRules = TextToSubtitleService.ToggleReplaceDirection(TxtMultiReplaceRules);
        ShowToast("⇄ Đã đảo chiều danh sách từ thay thế (Thuận ⇄ Nghịch)!");
    }

    [RelayCommand]
    private void MultiReplaceClearRules()
    {
        TxtMultiReplaceRules = string.Empty;
    }

    [RelayCommand]
    private void RunMultipleReplaceAction()
    {
        TxtMultiReplaceOutput = TextToSubtitleService.ApplyMultipleReplace(
            TxtMultiReplaceInput,
            TxtMultiReplaceRules,
            MultiReplaceMatchCase,
            MultiReplaceWholeWord,
            MultiReplaceOnlyDialogue,
            MultiReplaceWrapAround,
            out int totalReplacements,
            out int ruleCount
        );

        int lineCount = TxtMultiReplaceOutput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).Length;
        TxtMultiReplaceStats = $"🔁 Đã thay thế {totalReplacements} vị trí | {ruleCount} quy tắc | {lineCount} dòng";
        ShowToast($"🔄 Đã thay thế thành công {totalReplacements} từ!");
    }

    [RelayCommand] private async Task CopyMultiReplace() => await CopyToClipboard(TxtMultiReplaceOutput);

    // --- Subtab 6.4: Adjust Duration ---
    [ObservableProperty] private string _txtAdjustDurInput = string.Empty;
    [ObservableProperty] private string _txtAdjustDurOutput = string.Empty;
    [ObservableProperty] private string _txtAdjustDurStats = string.Empty;
    [ObservableProperty] private bool _adjustDurKeepContent = true;

    [RelayCommand]
    private void RunAdjustDurationAction()
    {
        int.TryParse(TextToSubMaxChars, out int maxChars);
        int.TryParse(TextToSubMaxWords, out int maxWords);
        double.TryParse(TextToSubCps, out double cps);
        int.TryParse(TextToSubWordGap, out int wordGap);
        int.TryParse(TextToSubSentenceGap, out int sentGap);
        bool ignorePunct = TextToSubPunctuationIndex == 1;

        var (output, stats) = TextToSubtitleService.ConvertAdjustDuration(
            TxtAdjustDurInput,
            maxChars,
            maxWords,
            cps,
            ignorePunct,
            wordGap,
            sentGap,
            TextToSubKeepContinuous,
            TextToSubAutoBreak,
            TextToSubEachLine,
            AdjustDurKeepContent,
            GetCurrentAutoSplitOptions()
        );

        TxtAdjustDurOutput = output;
        TxtAdjustDurStats = stats;
        ShowToast("⏱️ Đã chuẩn hóa và điều chỉnh Duration thành công!");
    }

    [RelayCommand] private async Task CopyAdjustDur() => await CopyToClipboard(TxtAdjustDurOutput);

    // --- Subtab 6.5: Sentence to Word by Word ---
    [ObservableProperty] private string _txtSentenceToWordInput = string.Empty;
    [ObservableProperty] private string _txtSentenceToWordOutput = string.Empty;
    [ObservableProperty] private string _txtSentenceToWordStats = string.Empty;
    [ObservableProperty] private string _sentenceToWordWordsPerSub = "1";
    [ObservableProperty] private string _sentenceToWordGap = "0";
    [ObservableProperty] private bool _sentenceToWordKeepPunct = true;
    [ObservableProperty] private bool _sentenceToWordPreserveGaps = true;

    [RelayCommand]
    private void RunSentenceToWordAction()
    {
        int.TryParse(SentenceToWordWordsPerSub, out int wordsPerSub);
        int.TryParse(SentenceToWordGap, out int gapMs);

        var (output, stats) = TextToSubtitleService.ConvertSentenceToWord(
            TxtSentenceToWordInput,
            wordsPerSub,
            gapMs,
            SentenceToWordKeepPunct,
            SentenceToWordPreserveGaps
        );

        TxtSentenceToWordOutput = output;
        TxtSentenceToWordStats = stats;
        ShowToast("🔤 Đã chia phụ đề câu thành từng từ Word by Word!");
    }

    [RelayCommand] private async Task CopySentenceToWord() => await CopyToClipboard(TxtSentenceToWordOutput);
}
