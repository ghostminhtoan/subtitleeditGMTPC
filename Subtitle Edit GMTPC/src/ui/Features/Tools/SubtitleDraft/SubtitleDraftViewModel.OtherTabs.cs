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
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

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

    partial void OnTxtDialogueInputChanged(string value)
    {
        UpdateDialogueExtraction();
    }

    partial void OnTxtDialogueManualChanged(string value)
    {
        UpdateDialogueMergedFromManual();
    }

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

        foreach (var m in manualLines)
        {
            var parts = m.Split('\t');
            if (parts.Length >= 2 && int.TryParse(parts[0].Trim(), out int idx))
            {
                manualDict[idx] = parts.Length >= 3 ? parts[2].Trim() : parts[1].Trim();
            }
            else if (int.TryParse(m.Trim(), out int soloIdx))
            {
                // do nothing
            }
        }

        var sb = new StringBuilder();
        for (int i = 0; i < _parsedDialogueLines.Count; i++)
        {
            var original = _parsedDialogueLines[i].Clone();
            int stt = i + 1;
            string newText = manualDict.TryGetValue(stt, out var rep) ? rep : (i < manualLines.Length ? manualLines[i] : "");

            if (!string.IsNullOrEmpty(newText))
            {
                if (original is AssDraftLine ass)
                {
                    ass.DialogText = newText;
                    original.Content = ass.RebuildLine();
                }
                else if (original is SrtDraftLine srt)
                {
                    srt.Text = newText;
                    original.Content = srt.RebuildLine();
                }
            }

            sb.AppendLine(original.Content);
            if (original is SrtDraftLine) sb.AppendLine();
        }

        TxtDialogueMerged = sb.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyDialogueOutput() => await CopyToClipboard(TxtDialogueOutput);
    [RelayCommand] private async Task CopyDialogueMerged() => await CopyToClipboard(TxtDialogueMerged);

    // --- Subtab 3.2: Dialogue Normalize ---
    [ObservableProperty] private string _txtDialogueNormInput = string.Empty;
    [ObservableProperty] private string _txtDialogueNormSentence = string.Empty;
    [ObservableProperty] private string _txtDialogueNormEdited = string.Empty;
    [ObservableProperty] private string _txtDialogueNormOutput = string.Empty;
    [ObservableProperty] private string _txtDialogueNormCount = string.Empty;

    partial void OnTxtDialogueNormInputChanged(string value)
    {
        ProcessDialogueNormalizeInput();
    }

    partial void OnTxtDialogueNormEditedChanged(string value)
    {
        ProcessDialogueNormalizeEdited();
    }

    private void ProcessDialogueNormalizeInput()
    {
        if (string.IsNullOrWhiteSpace(TxtDialogueNormInput))
        {
            TxtDialogueNormSentence = string.Empty;
            TxtDialogueNormEdited = string.Empty;
            TxtDialogueNormOutput = string.Empty;
            TxtDialogueNormCount = string.Empty;
            return;
        }

        var lines = TxtDialogueNormInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        TxtDialogueNormCount = $"({lines.Length} dòng)";

        foreach (var l in lines)
        {
            var match = Regex.Match(l.Trim(), @"^(\d+)[.\s\t]+(.*)$");
            string text = match.Success ? match.Groups[2].Value.Trim() : l.Trim();
            if (string.IsNullOrEmpty(text)) continue;

            if (sb.Length == 0) sb.Append("∞");
            else
            {
                var cur = sb.ToString();
                if (cur.EndsWith(".") || cur.EndsWith("!") || cur.EndsWith("?") || cur.EndsWith("...") || cur.EndsWith("…"))
                {
                    sb.Append("\r\n∞");
                }
                else
                {
                    sb.Append("♫");
                }
            }
            sb.Append(text);
        }

        var res = sb.ToString();
        TxtDialogueNormSentence = res;
        TxtDialogueNormEdited = res;
        ProcessDialogueNormalizeEdited();
    }

    private void ProcessDialogueNormalizeEdited()
    {
        if (string.IsNullOrWhiteSpace(TxtDialogueNormEdited))
        {
            TxtDialogueNormOutput = string.Empty;
            return;
        }

        var tokens = TxtDialogueNormEdited.Split(new[] { '∞', '♫' }, StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        int stt = 1;
        foreach (var tok in tokens)
        {
            var clean = tok.Trim();
            if (!string.IsNullOrEmpty(clean))
            {
                sb.AppendLine($"{stt++}\t{clean}");
            }
        }
        TxtDialogueNormOutput = sb.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyDialogueNormSentence() => await CopyToClipboard(TxtDialogueNormSentence);
    [RelayCommand] private async Task CopyDialogueNormOutput() => await CopyToClipboard(TxtDialogueNormOutput);

    // --- Subtab 3.3 & 3.4: Translate Sentence & Translate One Word ---
    [ObservableProperty] private string _txtTransSentenceInput = string.Empty;
    [ObservableProperty] private string _txtTransSentencePrompt = "Dịch phụ đề Anime sau đây sang tiếng Việt tự nhiên, giữ nguyên cấu trúc STT và văn phong biểu cảm:";
    [ObservableProperty] private string _txtTransSentenceOutput = string.Empty;
    [ObservableProperty] private string _txtTransOneWordInput = string.Empty;
    [ObservableProperty] private string _txtTransOneWordPrompt = "Dịch từng từ/cụm từ theo format One Word sang tiếng Việt ngắn gọn, súc tích:";
    [ObservableProperty] private string _txtTransOneWordOutput = string.Empty;

    partial void OnTxtTransSentenceInputChanged(string value)
    {
        UpdateTranslateSentenceOutput();
    }

    partial void OnTxtTransSentencePromptChanged(string value)
    {
        UpdateTranslateSentenceOutput();
    }

    private void UpdateTranslateSentenceOutput()
    {
        if (string.IsNullOrWhiteSpace(TxtTransSentenceInput))
        {
            TxtTransSentenceOutput = string.Empty;
            return;
        }
        TxtTransSentenceOutput = $"{TxtTransSentencePrompt}\n\n{TxtTransSentenceInput}".Trim();
    }

    partial void OnTxtTransOneWordInputChanged(string value)
    {
        UpdateTranslateOneWordOutput();
    }

    partial void OnTxtTransOneWordPromptChanged(string value)
    {
        UpdateTranslateOneWordOutput();
    }

    private void UpdateTranslateOneWordOutput()
    {
        if (string.IsNullOrWhiteSpace(TxtTransOneWordInput))
        {
            TxtTransOneWordOutput = string.Empty;
            return;
        }
        TxtTransOneWordOutput = $"{TxtTransOneWordPrompt}\n\n{TxtTransOneWordInput}".Trim();
    }

    [RelayCommand] private async Task CopyTransSentence() => await CopyToClipboard(TxtTransSentenceOutput);
    [RelayCommand] private async Task CopyTransOneWord() => await CopyToClipboard(TxtTransOneWordOutput);

    [RelayCommand]
    private void OpenQwenAi()
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://chat.qwenlm.ai/") { UseShellExecute = true });
            ShowToast("🌐 Đã mở trình duyệt tới Qwen AI!");
        }
        catch { }
    }

    // --- Subtab 3.5: Search Fonts ---
    [ObservableProperty] private string _txtSearchFontsInput = string.Empty;
    [ObservableProperty] private string _txtFoundFonts = string.Empty;
    [ObservableProperty] private string _txtMissingFonts = string.Empty;
    [ObservableProperty] private string _txtSearchFontsStats = string.Empty;

    partial void OnTxtSearchFontsInputChanged(string value)
    {
        AnalyzeFontsInAss();
    }

    private void AnalyzeFontsInAss()
    {
        if (string.IsNullOrWhiteSpace(TxtSearchFontsInput))
        {
            TxtFoundFonts = string.Empty;
            TxtMissingFonts = string.Empty;
            TxtSearchFontsStats = string.Empty;
            return;
        }

        var lines = TxtSearchFontsInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        var fontSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var l in lines)
        {
            if (l.Trim().StartsWith("Style:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = l.Substring(l.IndexOf(':') + 1).Split(',');
                if (parts.Length >= 2)
                {
                    var fontName = parts[1].Trim();
                    if (!string.IsNullOrEmpty(fontName)) fontSet.Add(fontName);
                }
            }
        }

        var systemFonts = Avalonia.Media.FontManager.Current.SystemFonts.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var foundList = new List<string>();
        var missingList = new List<string>();

        foreach (var fn in fontSet)
        {
            if (systemFonts.Contains(fn) || fn.Equals("Arial", StringComparison.OrdinalIgnoreCase) || fn.Equals("Tahoma", StringComparison.OrdinalIgnoreCase))
            {
                foundList.Add(fn);
            }
            else
            {
                missingList.Add(fn);
            }
        }

        TxtFoundFonts = string.Join(Environment.NewLine, foundList);
        TxtMissingFonts = string.Join(Environment.NewLine, missingList);
        TxtSearchFontsStats = $"Tổng: {fontSet.Count} font | Có sẵn: {foundList.Count} | Thiếu: {missingList.Count}";
    }

    [RelayCommand]
    private void SearchMissingFontsGoogle()
    {
        var missing = TxtMissingFonts.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        if (missing.Length == 0)
        {
            ShowToast("✅ Toàn bộ font đều có sẵn trong máy!");
            return;
        }

        foreach (var f in missing.Take(3)) // mở tối đa 3 tab cùng lúc
        {
            try
            {
                var url = $"https://www.google.com/search?q={Uri.EscapeDataString(f)}+font+download";
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch { }
        }
        ShowToast($"🔍 Đang tìm kiếm {Math.Min(missing.Length, 3)} font thiếu trên Google!");
    }

    [RelayCommand] private async Task CopyMissingFonts() => await CopyToClipboard(TxtMissingFonts);

    // --- Subtab 3.6: ASS Font Adjust ---
    [ObservableProperty] private string _txtAssFontInput = string.Empty;
    [ObservableProperty] private string _txtAssFontOutput = string.Empty;
    [ObservableProperty] private string _txtAssFontCount = string.Empty;
    [ObservableProperty] private int _assFontSizeDelta;
    [ObservableProperty] private string _txtNewFontName = string.Empty;

    partial void OnTxtAssFontInputChanged(string value) => RebuildAssFontOutput();
    partial void OnAssFontSizeDeltaChanged(int value) => RebuildAssFontOutput();

    [RelayCommand]
    private void AssFontMinus() => AssFontSizeDelta--;

    [RelayCommand]
    private void AssFontPlus() => AssFontSizeDelta++;

    [RelayCommand]
    private void ApplyNewFontNameToStyles()
    {
        if (string.IsNullOrWhiteSpace(TxtNewFontName))
        {
            ShowToast("⚠️ Vui lòng nhập tên font mới!");
            return;
        }
        RebuildAssFontOutput(TxtNewFontName.Trim());
        ShowToast($"🔤 Đã áp dụng font '{TxtNewFontName}' cho toàn bộ Styles!");
    }

    private void RebuildAssFontOutput(string? overrideFontName = null)
    {
        if (string.IsNullOrWhiteSpace(TxtAssFontInput))
        {
            TxtAssFontOutput = string.Empty;
            TxtAssFontCount = string.Empty;
            return;
        }

        var lines = TxtAssFontInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();
        int count = 0;

        foreach (var l in lines)
        {
            var trimmed = l.Trim();
            if (trimmed.StartsWith("Style:", StringComparison.OrdinalIgnoreCase))
            {
                count++;
                var parts = l.Substring(l.IndexOf(':') + 1).Split(',');
                if (parts.Length >= 3)
                {
                    if (!string.IsNullOrEmpty(overrideFontName)) parts[1] = overrideFontName;
                    if (double.TryParse(parts[2].Trim(), out var size))
                    {
                        var newSize = Math.Max(5, size + AssFontSizeDelta);
                        parts[2] = newSize.ToString();
                    }
                    sb.AppendLine($"Style: {string.Join(",", parts)}");
                    continue;
                }
            }
            sb.AppendLine(l);
        }

        TxtAssFontCount = $"({count} Styles)";
        TxtAssFontOutput = sb.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyAssFontOutput() => await CopyToClipboard(TxtAssFontOutput);

    // --- Subtab 3.7: Subtitle Merge ---
    [ObservableProperty] private string _txtEngsubInput = string.Empty;
    [ObservableProperty] private string _txtVietsubInput = string.Empty;
    [ObservableProperty] private string _txtMergeOutput = string.Empty;
    [ObservableProperty] private string _txtMergeUnbreakOutput = string.Empty;
    [ObservableProperty] private string _txtEngsubCount = string.Empty;
    [ObservableProperty] private string _txtVietsubCount = string.Empty;

    partial void OnTxtEngsubInputChanged(string value) => RunBilingualMerge();
    partial void OnTxtVietsubInputChanged(string value) => RunBilingualMerge();

    private void RunBilingualMerge()
    {
        var engLines = SubtitleDraftParser.Parse(TxtEngsubInput);
        var vietLines = SubtitleDraftParser.Parse(TxtVietsubInput);

        TxtEngsubCount = $"({engLines.Count} dòng)";
        TxtVietsubCount = $"({vietLines.Count} dòng)";

        if (engLines.Count == 0 && vietLines.Count == 0)
        {
            TxtMergeOutput = string.Empty;
            TxtMergeUnbreakOutput = string.Empty;
            return;
        }

        var merged = SubtitleDraftParser.MergeSubtitles(engLines, vietLines);
        var unbreak = SubtitleDraftParser.MergeUnbreak(engLines, vietLines);

        var sbM = new StringBuilder();
        foreach (var l in merged)
        {
            sbM.AppendLine(l.Content);
            if (l is SrtDraftLine) sbM.AppendLine();
        }
        TxtMergeOutput = sbM.ToString().TrimEnd();

        var sbU = new StringBuilder();
        foreach (var l in unbreak)
        {
            sbU.AppendLine(l.Content);
            if (l is SrtDraftLine) sbU.AppendLine();
        }
        TxtMergeUnbreakOutput = sbU.ToString().TrimEnd();
    }

    [RelayCommand] private async Task CopyMergeOutput() => await CopyToClipboard(TxtMergeOutput);
    [RelayCommand] private async Task CopyMergeUnbreakOutput() => await CopyToClipboard(TxtMergeUnbreakOutput);

    // =========================================================================
    // 4. SUBTITLE DRAFT
    // =========================================================================
    [ObservableProperty] private string _txtDraftOriginal = string.Empty;
    [ObservableProperty] private string _txtDraftTimeCode = string.Empty;
    [ObservableProperty] private string _txtDraftConnectGap = string.Empty;
    [ObservableProperty] private string _txtDraftResult = string.Empty;
    [ObservableProperty] private string _txtDraftFormatBadge = string.Empty;
    [ObservableProperty] private int _draftTotalShiftMs;

    private List<SubtitleDraftLine> _draftLines = new();

    partial void OnTxtDraftOriginalChanged(string value)
    {
        _draftTotalShiftMs = 0;
        var clean = SubtitleDraftParser.SanitizeContent(value);
        if (string.IsNullOrWhiteSpace(clean))
        {
            _draftLines.Clear();
            TxtDraftTimeCode = string.Empty;
            TxtDraftConnectGap = string.Empty;
            TxtDraftResult = string.Empty;
            TxtDraftFormatBadge = string.Empty;
            return;
        }

        var format = SubtitleDraftParser.DetectFormat(clean);
        _draftLines = SubtitleDraftParser.Parse(clean);
        TxtDraftFormatBadge = $"({format} - {_draftLines.Count} dòng)";
        UpdateDraftOutputs();
    }

    private void UpdateDraftOutputs()
    {
        if (_draftLines.Count == 0) return;

        var shifted = SubtitleDraftParser.ShiftTime(_draftLines, DraftTotalShiftMs);
        var connected = SubtitleDraftParser.ConnectGap(shifted);

        var sbTime = new StringBuilder();
        foreach (var l in shifted)
        {
            sbTime.AppendLine(l.Content);
            if (l is SrtDraftLine) sbTime.AppendLine();
        }
        TxtDraftTimeCode = sbTime.ToString().TrimEnd();

        var sbGap = new StringBuilder();
        foreach (var l in connected)
        {
            sbGap.AppendLine(l.Content);
            if (l is SrtDraftLine) sbGap.AppendLine();
        }
        TxtDraftConnectGap = sbGap.ToString().TrimEnd();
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
    // 5. SUBTITLE GRID EDITOR
    // =========================================================================
    public ObservableCollection<SubtitleGridRowModel> SubtitleGridRows { get; } = new();

    [ObservableProperty] private SubtitleGridRowModel? _selectedGridRow;
    [ObservableProperty] private string _currentGridText = string.Empty;
    [ObservableProperty] private string _currentGridStartTime = "00:00:00,000";
    [ObservableProperty] private string _currentGridEndTime = "00:00:00,000";
    [ObservableProperty] private string _currentGridDuration = "0.000";
    [ObservableProperty] private string _currentGridStyle = "Default";
    [ObservableProperty] private string _currentGridActor = string.Empty;
    [ObservableProperty] private string _txtGridTotalStats = "0 dòng";

    partial void OnSelectedGridRowChanged(SubtitleGridRowModel? value)
    {
        if (value == null) return;
        CurrentGridText = value.Text;
        CurrentGridStartTime = value.StartTime;
        CurrentGridEndTime = value.EndTime;
        CurrentGridDuration = value.Duration;
        CurrentGridStyle = value.Style;
        CurrentGridActor = value.Actor;
    }

    [RelayCommand]
    public void LoadSubtitleIntoGrid(string? rawSubtitle)
    {
        rawSubtitle ??= TxtDraftResult;
        if (string.IsNullOrWhiteSpace(rawSubtitle)) rawSubtitle = TxtZeroInput;
        if (string.IsNullOrWhiteSpace(rawSubtitle)) return;

        var lines = SubtitleDraftParser.Parse(rawSubtitle);
        SubtitleGridRows.Clear();

        int num = 1;
        foreach (var l in lines)
        {
            var row = new SubtitleGridRowModel
            {
                Number = num++,
                StartTime = l is AssDraftLine ? SubtitleDraftLine.FormatAssTime(l.StartTime) : SubtitleDraftLine.FormatSrtTime(l.StartTime),
                EndTime = l is AssDraftLine ? SubtitleDraftLine.FormatAssTime(l.EndTime) : SubtitleDraftLine.FormatSrtTime(l.EndTime),
                Text = l is AssDraftLine ass ? ass.DialogText : (l is SrtDraftLine srt ? srt.Text : ""),
                Style = l is AssDraftLine a ? a.Style : "Default",
                Actor = l is AssDraftLine a2 ? a2.Name : ""
            };
            row.RecalculateDurationAndCps();
            SubtitleGridRows.Add(row);
        }

        TxtGridTotalStats = $"{SubtitleGridRows.Count} dòng";
        if (SubtitleGridRows.Count > 0) SelectedGridRow = SubtitleGridRows[0];
        ShowToast($"📊 Đã nạp {SubtitleGridRows.Count} dòng vào Subtitle Grid Editor!");
    }

    [RelayCommand]
    private void ApplyCurrentGridEdit()
    {
        if (SelectedGridRow == null) return;
        SelectedGridRow.Text = CurrentGridText;
        SelectedGridRow.StartTime = CurrentGridStartTime;
        SelectedGridRow.EndTime = CurrentGridEndTime;
        SelectedGridRow.Style = CurrentGridStyle;
        SelectedGridRow.Actor = CurrentGridActor;
        SelectedGridRow.RecalculateDurationAndCps();
        CurrentGridDuration = SelectedGridRow.Duration;
        ShowToast($"💾 Đã cập nhật dòng #{SelectedGridRow.Number}!");
    }

    [RelayCommand]
    private void ShiftSelectedGridTimePlus100()
    {
        if (SelectedGridRow == null) return;
        var s = SubtitleGridRowModel.ParseTimeFlexible(SelectedGridRow.StartTime).Add(TimeSpan.FromMilliseconds(100));
        var e = SubtitleGridRowModel.ParseTimeFlexible(SelectedGridRow.EndTime).Add(TimeSpan.FromMilliseconds(100));
        SelectedGridRow.StartTime = SubtitleDraftLine.FormatSrtTime(s);
        SelectedGridRow.EndTime = SubtitleDraftLine.FormatSrtTime(e);
        CurrentGridStartTime = SelectedGridRow.StartTime;
        CurrentGridEndTime = SelectedGridRow.EndTime;
    }

    [RelayCommand]
    private void ShiftSelectedGridTimeMinus100()
    {
        if (SelectedGridRow == null) return;
        var s = SubtitleGridRowModel.ParseTimeFlexible(SelectedGridRow.StartTime).Add(TimeSpan.FromMilliseconds(-100));
        var e = SubtitleGridRowModel.ParseTimeFlexible(SelectedGridRow.EndTime).Add(TimeSpan.FromMilliseconds(-100));
        if (s < TimeSpan.Zero) s = TimeSpan.Zero;
        if (e < TimeSpan.Zero) e = TimeSpan.Zero;
        SelectedGridRow.StartTime = SubtitleDraftLine.FormatSrtTime(s);
        SelectedGridRow.EndTime = SubtitleDraftLine.FormatSrtTime(e);
        CurrentGridStartTime = SelectedGridRow.StartTime;
        CurrentGridEndTime = SelectedGridRow.EndTime;
    }

    [RelayCommand]
    private async Task CopyGridSubtitles()
    {
        var sb = new StringBuilder();
        foreach (var r in SubtitleGridRows)
        {
            sb.AppendLine(r.Number.ToString());
            sb.AppendLine($"{r.StartTime} --> {r.EndTime}");
            sb.AppendLine(r.Text);
            sb.AppendLine();
        }
        await CopyToClipboard(sb.ToString().TrimEnd());
    }

    // =========================================================================
    // 6. CONVERT TEXT TO SUBTITLE
    // =========================================================================

    // --- Subtab 6.1: Text to Subtitle ---
    [ObservableProperty] private string _txtTextToSubInput = string.Empty;
    [ObservableProperty] private string _txtTextToSubOutput = string.Empty;
    [ObservableProperty] private int _textToSubDurPerChar = 65;

    [RelayCommand]
    private void ConvertTextToSubtitleAction()
    {
        TxtTextToSubOutput = TextToSubtitleService.ConvertTextToSubtitle(TxtTextToSubInput, TextToSubDurPerChar);
        ShowToast("⚒️ Đã tạo phụ đề từ văn bản thô!");
    }

    [RelayCommand] private async Task CopyTextToSub() => await CopyToClipboard(TxtTextToSubOutput);

    // --- Subtab 6.2: Text to Subtitle with Actor ---
    [ObservableProperty] private string _txtActorSubInput = string.Empty;
    [ObservableProperty] private string _txtActorSubOutput = string.Empty;

    [RelayCommand]
    private void ConvertActorSubAction()
    {
        TxtActorSubOutput = TextToSubtitleService.ConvertTextWithActorToSubtitle(TxtActorSubInput);
        ShowToast("🎭 Đã chuyển đổi văn bản có Actor sang phụ đề ASS!");
    }

    [RelayCommand] private async Task CopyActorSub() => await CopyToClipboard(TxtActorSubOutput);

    // --- Subtab 6.3: Multiple Replace ---
    [ObservableProperty] private string _txtMultiReplaceInput = string.Empty;
    [ObservableProperty] private string _txtMultiReplaceRules = "# Định dạng: TìmKiếm|ThayThế (Mỗi dòng 1 rule)\nxin chào|chào bạn\nbye|tạm biệt";
    [ObservableProperty] private string _txtMultiReplaceOutput = string.Empty;

    [RelayCommand]
    private void RunMultipleReplaceAction()
    {
        TxtMultiReplaceOutput = TextToSubtitleService.ApplyMultipleReplace(TxtMultiReplaceInput, TxtMultiReplaceRules);
        ShowToast("🔄 Đã thay thế hàng loạt theo rule!");
    }

    [RelayCommand] private async Task CopyMultiReplace() => await CopyToClipboard(TxtMultiReplaceOutput);

    // --- Subtab 6.4: Adjust Duration ---
    [ObservableProperty] private string _txtAdjustDurInput = string.Empty;
    [ObservableProperty] private string _txtAdjustDurOutput = string.Empty;
    [ObservableProperty] private double _adjustTargetCps = 15.0;

    [RelayCommand]
    private void RunAdjustDurationAction()
    {
        TxtAdjustDurOutput = TextToSubtitleService.AdjustDuration(TxtAdjustDurInput, AdjustTargetCps);
        ShowToast($"⏱️ Đã cân chỉnh thời lượng theo {AdjustTargetCps} CPS!");
    }

    [RelayCommand] private async Task CopyAdjustDur() => await CopyToClipboard(TxtAdjustDurOutput);

    // --- Subtab 6.5: Sentence to Word by Word ---
    [ObservableProperty] private string _txtSentenceToWordInput = string.Empty;
    [ObservableProperty] private string _txtSentenceToWordOutput = string.Empty;

    [RelayCommand]
    private void RunSentenceToWordAction()
    {
        TxtSentenceToWordOutput = TextToSubtitleService.ConvertSentenceToWordByWord(TxtSentenceToWordInput);
        ShowToast("🔤 Đã tách câu thành từng từ Word by Word!");
    }

    [RelayCommand] private async Task CopySentenceToWord() => await CopyToClipboard(TxtSentenceToWordOutput);
}

