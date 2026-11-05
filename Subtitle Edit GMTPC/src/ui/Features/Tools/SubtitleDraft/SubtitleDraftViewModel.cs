using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftViewModel : ObservableObject
{
    public Window? Window { get; set; }

    [ObservableProperty] private bool _isWordWrap = true;
    [ObservableProperty] private string _toastMessage = string.Empty;
    [ObservableProperty] private bool _isToastVisible;
    [ObservableProperty] private string _activeTabFooter = "Tác giả: Ma Minh Toàn 1993 | Zero Time GMTPC | Đặt toàn bộ time code về 00:00:00,000";

    private CancellationTokenSource? _toastCts;

    // --- ZERO TIME ---
    [ObservableProperty] private string _txtZeroInput = string.Empty;
    [ObservableProperty] private string _txtZeroOutput = string.Empty;
    [ObservableProperty] private string _txtZeroFormat = string.Empty;

    // --- KARAOKE VIETNAMESE ---
    [ObservableProperty] private string _txtKaraokeVietInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietEditable = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietCount = string.Empty;

    // --- KARAOKE ENGLISH ---
    [ObservableProperty] private string _txtKaraokeEngInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeEngOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeEngEditable = string.Empty;
    [ObservableProperty] private string _txtKaraokeEngCount = string.Empty;
    private string _currentEngRules = WordListRules.DefaultRules;
    private string _customEngRules = string.Empty;

    // --- KARAOKE JAPANESE ---
    [ObservableProperty] private string _txtKaraokeJapInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeJapOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeJapEditable = string.Empty;
    [ObservableProperty] private string _txtKaraokeJapCount = string.Empty;
    private string _currentJapRules = JapaneseWordListRules.DefaultRules;
    private string _customJapRules = string.Empty;

    // --- JAPANESE TO ROMAJI ---
    [ObservableProperty] private string _txtJapToRomajiInput = string.Empty;
    [ObservableProperty] private string _txtJapToRomajiOutput = string.Empty;
    [ObservableProperty] private string _txtJapToRomajiInputCount = "0 dòng | 0 ký tự";
    [ObservableProperty] private string _txtJapToRomajiOutputCount = "0 dòng | 0 ký tự";
    [ObservableProperty] private bool _autoConvertJapToRomaji = true;
    [ObservableProperty] private int _selectedMacronIndex;
    [ObservableProperty] private int _selectedCasingIndex;

    // --- KARAOKE MERGE ---
    [ObservableProperty] private string _txtKaraokeMergeInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeMergeOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeMergeCount = string.Empty;
    [ObservableProperty] private bool _chkKaraokeMergeIncludeK = true;

    // --- 1 TO 2 STYLE KARAOKE ---
    [ObservableProperty] private string _txtOneToTwoStyleVertical1 = "70";
    [ObservableProperty] private string _txtOneToTwoStyleVertical2 = "25";
    [ObservableProperty] private string _txtOneToTwoStyleOverlapMs = "1200";
    [ObservableProperty] private string _txtOneToTwoStyleName1 = "Karaoke_Top";
    [ObservableProperty] private string _txtOneToTwoStyleName2 = "Karaoke_Bottom";
    [ObservableProperty] private bool _chkOneToTwoStyleCompensateK = true;
    [ObservableProperty] private string _txtOneToTwoStyleInput = string.Empty;
    [ObservableProperty] private string _txtOneToTwoStyleOutput = string.Empty;
    [ObservableProperty] private string _txtOneToTwoStyleInputCount = string.Empty;
    [ObservableProperty] private string _txtOneToTwoStyleOutputCount = string.Empty;
    [ObservableProperty] private string _txtOneToTwoStyleVerseStats = string.Empty;
    [ObservableProperty] private string _txtOneToTwoStyleSummary = string.Empty;

    // --- KARAOKE SYNC ---
    [ObservableProperty] private string _txtSyncTimeInput = "00:00:00.000";
    [ObservableProperty] private string _txtSyncInput = string.Empty;
    [ObservableProperty] private string _txtSyncOutput = string.Empty;
    [ObservableProperty] private string _txtSyncInputCount = string.Empty;
    [ObservableProperty] private string _txtSyncOutputCount = string.Empty;

    // --- EFFECT ---
    [ObservableProperty] private string _txtEffectInput = string.Empty;
    [ObservableProperty] private string _txtEffectOutput = string.Empty;
    [ObservableProperty] private string _txtEffectLineCount = string.Empty;
    [ObservableProperty] private bool _isEffectConfigVisible;
    [ObservableProperty] private string _effectConfigTitle = "Configure Effect";
    [ObservableProperty] private string _effectParam1Label = "Value:";
    [ObservableProperty] private string _effectParam1Value = string.Empty;
    [ObservableProperty] private bool _isEffectParam2Visible;
    [ObservableProperty] private string _effectParam2Label = "Value 2:";
    [ObservableProperty] private string _effectParam2Value = string.Empty;
    private AssTagType _currentEffectType = AssTagType.Unknown;

    public SubtitleDraftViewModel()
    {
    }

    private Func<(Subtitle? Subtitle, SubtitleFormat? Format)>? _getMainWindowSubtitleProvider;
    private Subtitle? _lastLoadedSubtitle;

    public void Initialize(Subtitle? subtitle, Func<(Subtitle? Subtitle, SubtitleFormat? Format)>? mainWindowSubtitleProvider = null)
    {
        _lastLoadedSubtitle = subtitle;
        _getMainWindowSubtitleProvider = mainWindowSubtitleProvider;
        if (subtitle != null && subtitle.Paragraphs.Count > 0)
        {
            var sb = new StringBuilder();
            foreach (var p in subtitle.Paragraphs)
            {
                string text = p.Text.Replace(Environment.NewLine, "\\N");
                sb.AppendLine($"Dialogue: 0,{p.StartTime.ToShortString()},{p.EndTime.ToShortString()},Default,,0000,0000,0000,,{text}");
            }
            string dialogueText = sb.ToString().TrimEnd();
            TxtZeroInput = dialogueText;
            TxtOneToTwoStyleInput = dialogueText;
            TxtEffectInput = dialogueText;
            TxtSyncInput = dialogueText;
        }
    }

    public string? GetMainWindowSubtitleText(out int lineCount)
    {
        lineCount = 0;
        var info = _getMainWindowSubtitleProvider?.Invoke();
        var sub = info?.Subtitle ?? _lastLoadedSubtitle;
        if (sub == null || sub.Paragraphs.Count == 0)
        {
            return null;
        }

        lineCount = sub.Paragraphs.Count;
        var fmt = info?.Format ?? new SubRip();
        string text = string.Empty;
        try
        {
            text = sub.ToText(fmt);
        }
        catch
        {
            // Ignore format export error, fallback below
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            text = new SubRip().ToText(sub, string.Empty);
        }

        return StripNonDialogueHeaders(text);
    }

    private static string StripNonDialogueHeaders(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var rawLines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        int firstDialogue = -1;
        for (int i = 0; i < rawLines.Length; i++)
        {
            if (rawLines[i].TrimStart().StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                firstDialogue = i;
                break;
            }
        }

        if (firstDialogue >= 0)
        {
            return string.Join(Environment.NewLine, rawLines.Skip(firstDialogue));
        }

        return text;
    }

    public void ShowToast(string message)
    {
        _toastCts?.Cancel();
        _toastCts = new CancellationTokenSource();
        var token = _toastCts.Token;

        ToastMessage = message;
        IsToastVisible = true;

        Task.Delay(2200, token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                IsToastVisible = false;
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    [RelayCommand]
    private void ToggleWordWrap()
    {
        IsWordWrap = !IsWordWrap;
        ShowToast($"Word Wrap: {(IsWordWrap ? "BẬT (ON)" : "TẮT (OFF)")}");
    }

    [RelayCommand]
    private async Task CopyToClipboard(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || Window == null) return;
        await ClipboardHelper.SetTextAsync(Window, text);
        ShowToast("📋 Đã sao chép vào Clipboard!");
    }

    // ==========================================
    // ZERO TIME LOGIC
    // ==========================================
    partial void OnTxtZeroInputChanged(string value)
    {
        var (output, info) = ZeroTimeService.ProcessZeroTime(value);
        TxtZeroOutput = output;
        TxtZeroFormat = info;
    }

    [RelayCommand]
    private async Task CopyZero() => await CopyToClipboard(TxtZeroOutput);

    // ==========================================
    // KARAOKE VIETNAMESE LOGIC
    // ==========================================
    partial void OnTxtKaraokeVietInputChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            TxtKaraokeVietCount = string.Empty;
            TxtKaraokeVietOutput = string.Empty;
            TxtKaraokeVietEditable = string.Empty;
            return;
        }

        var lines = value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeVietCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(value, string.Empty, string.Empty);
        TxtKaraokeVietOutput = res.FormattedOutput;
        TxtKaraokeVietEditable = res.FormattedOutput;
    }

    [RelayCommand]
    private async Task CopyKaraokeViet()
    {
        string text = !string.IsNullOrWhiteSpace(TxtKaraokeVietEditable) ? TxtKaraokeVietEditable : TxtKaraokeVietOutput;
        await CopyToClipboard(text);
    }

    // ==========================================
    // KARAOKE ENGLISH LOGIC
    // ==========================================
    partial void OnTxtKaraokeEngInputChanged(string value)
    {
        ProcessKaraokeEng();
    }

    private void ProcessKaraokeEng()
    {
        if (string.IsNullOrWhiteSpace(TxtKaraokeEngInput))
        {
            TxtKaraokeEngCount = string.Empty;
            TxtKaraokeEngOutput = string.Empty;
            TxtKaraokeEngEditable = string.Empty;
            return;
        }

        var lines = TxtKaraokeEngInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeEngCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeEngInput, _currentEngRules, _customEngRules);
        TxtKaraokeEngOutput = res.FormattedOutput;
        TxtKaraokeEngEditable = res.FormattedOutput;
    }

    [RelayCommand]
    private async Task CopyKaraokeEng()
    {
        string text = !string.IsNullOrWhiteSpace(TxtKaraokeEngEditable) ? TxtKaraokeEngEditable : TxtKaraokeEngOutput;
        await CopyToClipboard(text);
    }

    [RelayCommand]
    private void LoadDefaultWordList()
    {
        _currentEngRules = WordListRules.DefaultRules;
        _customEngRules = string.Empty;
        ProcessKaraokeEng();
        ShowToast("🔄 Đã khôi phục Word List mặc định (50,144 rules)!");
    }

    [RelayCommand]
    private void EditWordList()
    {
        ShowToast("✏️ Bạn có thể chỉnh sửa trực tiếp trên ô Editable hoặc Custom Song List");
    }

    [RelayCommand]
    private void CustomSongList()
    {
        ShowToast("🎵 Đang áp dụng Custom Song Rules");
    }

    [RelayCommand]
    private void AddToWordList(string? rule)
    {
        if (!string.IsNullOrWhiteSpace(rule))
        {
            _customEngRules += Environment.NewLine + rule.Trim();
            ProcessKaraokeEng();
            ShowToast($"➕ Đã thêm rule: {rule}");
        }
        else
        {
            ShowToast("Vui lòng chọn từ cần thêm rule");
        }
    }

    // ==========================================
    // KARAOKE JAPANESE LOGIC
    // ==========================================
    partial void OnTxtKaraokeJapInputChanged(string value)
    {
        ProcessKaraokeJap();
    }

    private void ProcessKaraokeJap()
    {
        if (string.IsNullOrWhiteSpace(TxtKaraokeJapInput))
        {
            TxtKaraokeJapCount = string.Empty;
            TxtKaraokeJapOutput = string.Empty;
            TxtKaraokeJapEditable = string.Empty;
            return;
        }

        var lines = TxtKaraokeJapInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeJapCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeJapInput, _currentJapRules, _customJapRules, true);
        TxtKaraokeJapOutput = res.FormattedOutput;
        TxtKaraokeJapEditable = res.FormattedOutput;
    }

    [RelayCommand]
    private async Task CopyKaraokeJap()
    {
        string text = !string.IsNullOrWhiteSpace(TxtKaraokeJapEditable) ? TxtKaraokeJapEditable : TxtKaraokeJapOutput;
        await CopyToClipboard(text);
    }

    [RelayCommand]
    private void LoadDefaultWordListJap()
    {
        _currentJapRules = JapaneseWordListRules.DefaultRules;
        _customJapRules = string.Empty;
        ProcessKaraokeJap();
        ShowToast("🔄 Đã khôi phục Japanese Word List mặc định!");
    }

    // ==========================================
    // JAPANESE TO ROMAJI LOGIC
    // ==========================================
    partial void OnTxtJapToRomajiInputChanged(string value)
    {
        int lines = string.IsNullOrEmpty(value) ? 0 : value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).Length;
        int chars = string.IsNullOrEmpty(value) ? 0 : value.Length;
        TxtJapToRomajiInputCount = $"{lines} dòng | {chars} ký tự";

        if (AutoConvertJapToRomaji && !string.IsNullOrWhiteSpace(value))
        {
            _ = ConvertJapToRomajiAsync();
        }
    }

    partial void OnSelectedMacronIndexChanged(int value)
    {
        if (AutoConvertJapToRomaji && !string.IsNullOrWhiteSpace(TxtJapToRomajiInput))
        {
            _ = ConvertJapToRomajiAsync();
        }
    }

    partial void OnSelectedCasingIndexChanged(int value)
    {
        if (AutoConvertJapToRomaji && !string.IsNullOrWhiteSpace(TxtJapToRomajiInput))
        {
            _ = ConvertJapToRomajiAsync();
        }
    }

    [RelayCommand]
    private async Task ConvertJapToRomajiAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtJapToRomajiInput))
        {
            TxtJapToRomajiOutput = string.Empty;
            TxtJapToRomajiOutputCount = "0 dòng | 0 ký tự";
            return;
        }

        var opt = new RomajiConversionOptions
        {
            MacronStyle = (RomajiMacronStyle)SelectedMacronIndex,
            CasingStyle = (RomajiCasingStyle)SelectedCasingIndex
        };

        var romaji = await JapaneseToRomajiService.ConvertAsync(TxtJapToRomajiInput, opt);
        TxtJapToRomajiOutput = romaji;
        int lines = string.IsNullOrEmpty(romaji) ? 0 : romaji.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).Length;
        int chars = string.IsNullOrEmpty(romaji) ? 0 : romaji.Length;
        TxtJapToRomajiOutputCount = $"{lines} dòng | {chars} ký tự";
    }

    [RelayCommand]
    private void SendToKaraokeJapanese()
    {
        if (!string.IsNullOrWhiteSpace(TxtJapToRomajiOutput))
        {
            TxtKaraokeJapInput = TxtJapToRomajiOutput;
            ShowToast("🎤 Đã chuyển kết quả Romaji sang tab Karaoke Japanese!");
        }
    }

    [RelayCommand]
    private async Task CopyRomaji() => await CopyToClipboard(TxtJapToRomajiOutput);

    [RelayCommand]
    private void PasteSampleJap()
    {
        TxtJapToRomajiInput = "残酷な天使のテーゼ\n窓辺からやがて飛び立つ\n熱いパトスで思い出を裏切るなら\n遥か宇宙を目指して";
        ShowToast("📋 Đã dán mẫu thử tiếng Nhật!");
    }

    [RelayCommand]
    private void ClearJapToRomajiInput()
    {
        TxtJapToRomajiInput = string.Empty;
        TxtJapToRomajiOutput = string.Empty;
        ShowToast("🧹 Đã xóa nội dung!");
    }

    // ==========================================
    // KARAOKE MERGE LOGIC
    // ==========================================
    partial void OnTxtKaraokeMergeInputChanged(string value)
    {
        ProcessKaraokeMerge();
    }

    partial void OnChkKaraokeMergeIncludeKChanged(bool value)
    {
        ProcessKaraokeMerge();
    }

    private void ProcessKaraokeMerge()
    {
        if (string.IsNullOrWhiteSpace(TxtKaraokeMergeInput))
        {
            TxtKaraokeMergeCount = string.Empty;
            TxtKaraokeMergeOutput = string.Empty;
            return;
        }

        var lines = TxtKaraokeMergeInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        int diagCount = lines.Count(l => l.Trim().StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase));
        TxtKaraokeMergeCount = $"({diagCount} dialogue lines)";

        TxtKaraokeMergeOutput = KaraokeMergeService.ProcessKaraokeMerge(TxtKaraokeMergeInput, ChkKaraokeMergeIncludeK);
    }

    [RelayCommand]
    private async Task CopyKaraokeMerge() => await CopyToClipboard(TxtKaraokeMergeOutput);

    // ==========================================
    // 1 TO 2 STYLE KARAOKE LOGIC
    // ==========================================
    partial void OnTxtOneToTwoStyleInputChanged(string value) => RunOneToTwo();
    partial void OnTxtOneToTwoStyleVertical1Changed(string value) => RunOneToTwo();
    partial void OnTxtOneToTwoStyleVertical2Changed(string value) => RunOneToTwo();
    partial void OnTxtOneToTwoStyleOverlapMsChanged(string value) => RunOneToTwo();
    partial void OnTxtOneToTwoStyleName1Changed(string value) => RunOneToTwo();
    partial void OnTxtOneToTwoStyleName2Changed(string value) => RunOneToTwo();
    partial void OnChkOneToTwoStyleCompensateKChanged(bool value) => RunOneToTwo();

    private void RunOneToTwo()
    {
        int.TryParse(TxtOneToTwoStyleVertical1, out int v1);
        int.TryParse(TxtOneToTwoStyleVertical2, out int v2);
        int.TryParse(TxtOneToTwoStyleOverlapMs, out int overlap);

        var res = OneToTwoStyleKaraokeService.Process(
            TxtOneToTwoStyleInput,
            v1, v2, overlap,
            TxtOneToTwoStyleName1,
            TxtOneToTwoStyleName2,
            ChkOneToTwoStyleCompensateK);

        TxtOneToTwoStyleOutput = res.Output;
        TxtOneToTwoStyleInputCount = $"({res.TotalDialogues} câu)";
        TxtOneToTwoStyleOutputCount = $"({res.TotalDialogues} câu)";
        TxtOneToTwoStyleVerseStats = res.VerseStats;
        TxtOneToTwoStyleSummary = res.Summary;
    }

    [RelayCommand]
    private async Task PasteInputOneToTwo()
    {
        if (Window == null) return;
        var text = await ClipboardHelper.GetTextAsync(Window);
        if (!string.IsNullOrWhiteSpace(text))
        {
            TxtOneToTwoStyleInput = text;
            ShowToast("📋 Đã dán nội dung từ Clipboard!");
        }
    }

    [RelayCommand]
    private void ClearOneToTwo()
    {
        TxtOneToTwoStyleInput = string.Empty;
        TxtOneToTwoStyleOutput = string.Empty;
        TxtOneToTwoStyleInputCount = string.Empty;
        TxtOneToTwoStyleOutputCount = string.Empty;
        TxtOneToTwoStyleVerseStats = string.Empty;
        TxtOneToTwoStyleSummary = string.Empty;
        ShowToast("🧹 Đã xóa nội dung!");
    }

    [RelayCommand]
    private async Task CopyOneToTwo() => await CopyToClipboard(TxtOneToTwoStyleOutput);

    [RelayCommand]
    private void AddVerseOneToTwo()
    {
        TxtOneToTwoStyleInput = "+ Verse\r\n" + TxtOneToTwoStyleInput;
        ShowToast("➕ Đã thêm điểm ngắt Verse (+)");
    }

    [RelayCommand]
    private void RemoveVerseOneToTwo()
    {
        var lines = TxtOneToTwoStyleInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None).ToList();
        int idx = lines.FindIndex(l => l.Trim().StartsWith("+") || l.Trim().StartsWith("[Verse"));
        if (idx >= 0)
        {
            lines.RemoveAt(idx);
            TxtOneToTwoStyleInput = string.Join("\r\n", lines);
            ShowToast("➖ Đã bớt điểm ngắt Verse gần nhất!");
        }
        else
        {
            ShowToast("ℹ️ Không tìm thấy điểm ngắt Verse nào.");
        }
    }

    [RelayCommand]
    private void AutoDetectVerseOneToTwo()
    {
        TxtOneToTwoStyleInput = OneToTwoStyleKaraokeService.AutoDetectVerses(TxtOneToTwoStyleInput);
        ShowToast("⚡ Đã tự động dò và chèn Verse theo khoảng nghỉ!");
    }

    // ==========================================
    // KARAOKE SYNC LOGIC
    // ==========================================
    partial void OnTxtSyncInputChanged(string value) => RunSync();
    partial void OnTxtSyncTimeInputChanged(string value) => RunSync();

    [RelayCommand]
    private void SyncTime() => RunSync();

    private void RunSync()
    {
        var (output, info) = KaraokeSyncService.SyncTime(TxtSyncInput, TxtSyncTimeInput);
        TxtSyncOutput = output;
        TxtSyncOutputCount = info;
        if (!string.IsNullOrWhiteSpace(TxtSyncInput))
        {
            int lines = TxtSyncInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries).Length;
            TxtSyncInputCount = $"({lines} dòng)";
        }
    }

    [RelayCommand]
    private async Task CopySync() => await CopyToClipboard(TxtSyncOutput);

    // ==========================================
    // EFFECT LOGIC
    // ==========================================
    partial void OnTxtEffectInputChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            TxtEffectLineCount = string.Empty;
            TxtEffectOutput = string.Empty;
            return;
        }

        int lines = value.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries).Length;
        TxtEffectLineCount = $"({lines} dòng)";
        TxtEffectOutput = value;
    }

    public void SelectEffect(AssTagType tagType, string name, string label1, string def1, bool hasParam2 = false, string label2 = "", string def2 = "")
    {
        _currentEffectType = tagType;
        EffectConfigTitle = $"Cấu hình {name}";
        EffectParam1Label = label1;
        EffectParam1Value = def1;
        IsEffectParam2Visible = hasParam2;
        EffectParam2Label = label2;
        EffectParam2Value = def2;
        IsEffectConfigVisible = true;
    }

    [RelayCommand]
    private void ApplyEffect()
    {
        ApplyEffectInternal(false);
    }

    [RelayCommand]
    private void ApplyAllEffect()
    {
        ApplyEffectInternal(true);
    }

    private void ApplyEffectInternal(bool applyAll)
    {
        if (string.IsNullOrWhiteSpace(TxtEffectInput)) return;

        string tag = BuildCurrentTag();
        if (string.IsNullOrEmpty(tag)) return;

        var lines = TxtEffectInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var sb = new StringBuilder();

        foreach (var line in lines)
        {
            if (line.Trim().StartsWith("Dialogue:", StringComparison.OrdinalIgnoreCase))
            {
                // Inject tag into text field (after 9th comma)
                int commaCount = 0;
                int textIdx = -1;
                for (int i = 0; i < line.Length; i++)
                {
                    if (line[i] == ',' && ++commaCount == 9)
                    {
                        textIdx = i + 1;
                        break;
                    }
                }

                if (textIdx >= 0)
                {
                    string pre = line.Substring(0, textIdx);
                    string post = line.Substring(textIdx);
                    if (post.StartsWith("{"))
                    {
                        // Insert tag into existing block
                        int closeBrace = post.IndexOf('}');
                        if (closeBrace >= 0)
                        {
                            sb.AppendLine(pre + "{" + tag + post.Substring(1));
                        }
                        else
                        {
                            sb.AppendLine($"{pre}{{{tag}}}{post}");
                        }
                    }
                    else
                    {
                        sb.AppendLine($"{pre}{{{tag}}}{post}");
                    }
                }
                else
                {
                    sb.AppendLine(line);
                }
            }
            else
            {
                sb.AppendLine(line);
            }
        }

        TxtEffectOutput = sb.ToString().TrimEnd();
        ShowToast($"✨ Đã áp dụng hiệu ứng {tag}!");
        IsEffectConfigVisible = false;
    }

    private string BuildCurrentTag()
    {
        return _currentEffectType switch
        {
            AssTagType.Position => double.TryParse(EffectParam1Value, out var x) && double.TryParse(EffectParam2Value, out var y) ? AssEffectBuilder.BuildPosition(x, y) : $"\\pos({EffectParam1Value},{EffectParam2Value})",
            AssTagType.Move => $"\\move({EffectParam1Value},{EffectParam2Value})",
            AssTagType.Alignment => int.TryParse(EffectParam1Value, out var an) ? AssEffectBuilder.BuildAlignment(an) : $"\\an{EffectParam1Value}",
            AssTagType.Origin => $"\\org({EffectParam1Value},{EffectParam2Value})",
            AssTagType.RotateZ => $"\\frz{EffectParam1Value}",
            AssTagType.RotateX => $"\\frx{EffectParam1Value}",
            AssTagType.RotateY => $"\\fry{EffectParam1Value}",
            AssTagType.ScaleX => $"\\fscx{EffectParam1Value}",
            AssTagType.ScaleY => $"\\fscy{EffectParam1Value}",
            AssTagType.ShearX => $"\\fax{EffectParam1Value}",
            AssTagType.ShearY => $"\\fay{EffectParam1Value}",
            AssTagType.FontName => AssEffectBuilder.BuildFontName(EffectParam1Value),
            AssTagType.FontSize => int.TryParse(EffectParam1Value, out var fs) ? AssEffectBuilder.BuildFontSize(fs) : $"\\fs{EffectParam1Value}",
            AssTagType.Bold => "\\b1",
            AssTagType.Italic => "\\i1",
            AssTagType.Underline => "\\u1",
            AssTagType.Strikeout => "\\s1",
            AssTagType.Border => double.TryParse(EffectParam1Value, out var b) ? AssEffectBuilder.BuildBorder(b) : $"\\bord{EffectParam1Value}",
            AssTagType.Shadow => double.TryParse(EffectParam1Value, out var s) ? AssEffectBuilder.BuildShadow(s) : $"\\shad{EffectParam1Value}",
            AssTagType.Blur => double.TryParse(EffectParam1Value, out var bl) ? AssEffectBuilder.BuildBlur(bl) : $"\\blur{EffectParam1Value}",
            AssTagType.EdgeBlur => int.TryParse(EffectParam1Value, out var eb) ? AssEffectBuilder.BuildEdgeBlur(eb) : $"\\be{EffectParam1Value}",
            AssTagType.Fade => $"\\fad({EffectParam1Value},{EffectParam2Value})",
            AssTagType.KaraokeK => $"\\k{EffectParam1Value}",
            AssTagType.KaraokeKF => $"\\kf{EffectParam1Value}",
            AssTagType.KaraokeKO => $"\\ko{EffectParam1Value}",
            _ => EffectParam1Value
        };
    }

    [RelayCommand]
    private void CancelEffect()
    {
        IsEffectConfigVisible = false;
    }

    [RelayCommand]
    private async Task CopyEffect() => await CopyToClipboard(TxtEffectOutput);

    [RelayCommand]
    private void ClearEffect()
    {
        if (string.IsNullOrWhiteSpace(TxtEffectOutput)) return;
        var clean = System.Text.RegularExpressions.Regex.Replace(TxtEffectOutput, @"\{[^\}]*\}", "");
        TxtEffectOutput = clean;
        ShowToast("🗑️ Đã xóa toàn bộ tag hiệu ứng {}!");
    }

    [RelayCommand]
    private void ResetEffect()
    {
        TxtEffectOutput = TxtEffectInput;
        ShowToast("🔄 Đã khôi phục output về ban đầu!");
    }

    public void ApplyPreset(string presetName)
    {
        string tag = presetName switch
        {
            "Fade In" => "\\fad(300,0)",
            "Fade Out" => "\\fad(0,300)",
            "Glow" => "\\bord3\\blur4\\3c&H00FFFF&",
            "Big Text" => "\\fs65\\b1",
            "Center Top" => "\\an8",
            "Center Screen" => "\\an5",
            _ => ""
        };

        if (string.IsNullOrEmpty(tag)) return;
        EffectParam1Value = tag;
        _currentEffectType = AssTagType.Unknown;
        ApplyEffectInternal(true);
    }
}

