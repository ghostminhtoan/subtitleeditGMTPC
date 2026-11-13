using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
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

    // --- MAPPINGS FOR CARET SELECTION & AUTO-JUMP ---
    public KaraokeVietnameseService.KaraokeMappingResult? CurrentVietMappingResult { get; private set; }
    public KaraokeVietnameseService.KaraokeMappingResult? CurrentEngMappingResult { get; private set; }
    public KaraokeVietnameseService.KaraokeMappingResult? CurrentJapMappingResult { get; private set; }

    // --- ZERO TIME ---
    [ObservableProperty] private string _txtZeroInput = string.Empty;
    [ObservableProperty] private string _txtZeroOutput = string.Empty;
    [ObservableProperty] private string _txtZeroFormat = string.Empty;

    // --- KARAOKE VIETNAMESE ---
    [ObservableProperty] private string _txtKaraokeVietInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietEditable = string.Empty;
    [ObservableProperty] private string _txtKaraokeVietCount = string.Empty;
    private string _currentVietRules = string.Empty;
    private string _customVietRules = string.Empty;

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

    // --- KARAOKE CHINESE PINYIN ---
    public KaraokeVietnameseService.KaraokeMappingResult? CurrentChinesePinyinMappingResult { get; private set; }
    [ObservableProperty] private string _txtKaraokeChinesePinyinInput = string.Empty;
    [ObservableProperty] private string _txtKaraokeChinesePinyinOutput = string.Empty;
    [ObservableProperty] private string _txtKaraokeChinesePinyinEditable = string.Empty;
    [ObservableProperty] private string _txtKaraokeChinesePinyinCount = string.Empty;
    private string _currentChinesePinyinRules = ChinesePinyinWordListRules.DefaultRules;
    private string _customChinesePinyinRules = string.Empty;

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
    [ObservableProperty] private int _selectedKaraokeMergeModeIndex; // 0: Gộp (Merge), 1: Tách (Split)
    [ObservableProperty] private bool _chkKaraokeSplitIncludeSymbols = true; // Thêm ∞ ở đầu câu và ♫ ở cuối từ

    // --- 1 TO 2 STYLE KARAOKE ---
    [ObservableProperty] private int _selectedOneToTwoLayoutModeIndex; // 0: Top - Bottom, 1: Top 1 - Top 2, 2: Bottom 1 - Bottom 2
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
        InitializeRulesAndWatchers();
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
    // HELPER METHODS FOR RULES & FILE WATCHERS
    // ==========================================
    private readonly List<FileSystemWatcher> _rulesWatchers = new();
    private System.Threading.Timer? _rulesDebounceTimer;

    private DateTime _lastJapWordListModifiedUtc = DateTime.MinValue;
    private DateTime _lastJapCustomSongModifiedUtc = DateTime.MinValue;
    private DateTime _lastChinesePinyinWordListModifiedUtc = DateTime.MinValue;
    private DateTime _lastChinesePinyinCustomSongModifiedUtc = DateTime.MinValue;
    private DateTime _lastEngWordListModifiedUtc = DateTime.MinValue;
    private DateTime _lastEngCustomSongModifiedUtc = DateTime.MinValue;
    private DateTime _lastVietWordListModifiedUtc = DateTime.MinValue;
    private DateTime _lastVietCustomSongModifiedUtc = DateTime.MinValue;

    public void InitializeRulesAndWatchers()
    {
        EnsureDefaultCustomSongFiles();
        CheckAndReloadKaraokeJapRules(force: true, showToast: false);
        CheckAndReloadKaraokeChinesePinyinRules(force: true, showToast: false);
        CheckAndReloadKaraokeEngRules(force: true, showToast: false);
        CheckAndReloadKaraokeVietRules(force: true, showToast: false);
        SetupWatchers();
    }

    private void EnsureDefaultCustomSongFiles()
    {
        try
        {
            // Japanese: nanairo:na/na/i/ro không có dấu #
            var japCustomPath = GetJapCustomSongPath();
            var japDir = Path.GetDirectoryName(japCustomPath);
            if (!string.IsNullOrEmpty(japDir) && !Directory.Exists(japDir)) Directory.CreateDirectory(japDir);

            if (!File.Exists(japCustomPath))
            {
                File.WriteAllText(japCustomPath, "# Japanese Custom Song Split Rules (Format: word:part1/part2)\r\nnanairo:na/na/i/ro\r\n");
            }
            else
            {
                var text = SafeReadAllTextWithRetry(japCustomPath);
                if (text != null && (text.Contains("# nanairo:na/na/i/ro") || text.Contains("#nanairo:na/na/i/ro")))
                {
                    text = text.Replace("# nanairo:na/na/i/ro", "nanairo:na/na/i/ro")
                               .Replace("#nanairo:na/na/i/ro", "nanairo:na/na/i/ro");
                    File.WriteAllText(japCustomPath, text);
                }
            }

            // English: howling:how/ling không có dấu #
            var engCustomPath = GetEngCustomSongPath();
            if (!File.Exists(engCustomPath))
            {
                File.WriteAllText(engCustomPath, "# Custom Song Split Rules (Format: word:part1/part2)\r\nhowling:how/ling\r\n");
            }
            else
            {
                var text = SafeReadAllTextWithRetry(engCustomPath);
                if (text != null && (text.Contains("# howling:how/ling") || text.Contains("#howling:how/ling")))
                {
                    text = text.Replace("# howling:how/ling", "howling:how/ling")
                               .Replace("#howling:how/ling", "howling:how/ling");
                    File.WriteAllText(engCustomPath, text);
                }
            }

            // Vietnamese
            var vietCustomPath = GetVietCustomSongPath();
            if (!File.Exists(vietCustomPath))
            {
                File.WriteAllText(vietCustomPath, "# Vietnamese Custom Song Split Rules (Format: word:part1/part2)\r\n");
            }

            // Chinese Pinyin
            var pinyinCustomPath = GetChinesePinyinCustomSongPath();
            var pinyinDir = Path.GetDirectoryName(pinyinCustomPath);
            if (!string.IsNullOrEmpty(pinyinDir) && !Directory.Exists(pinyinDir)) Directory.CreateDirectory(pinyinDir);
            if (!File.Exists(pinyinCustomPath))
            {
                File.WriteAllText(pinyinCustomPath, "# Chinese Pinyin Custom Song Split Rules (Format: word:part1/part2)\r\nzuoshou:zuo/shou\r\n");
            }
        }
        catch (Exception ex)
        {
            SeLogger.Error(ex, "Lỗi EnsureDefaultCustomSongFiles");
        }
    }

    private void SetupWatchers()
    {
        try
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (Directory.Exists(baseDir))
            {
                var wBase = new FileSystemWatcher(baseDir, "*.txt")
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
                    EnableRaisingEvents = true
                };
                wBase.Changed += (_, _) => TriggerRulesDebouncedReload();
                wBase.Created += (_, _) => TriggerRulesDebouncedReload();
                wBase.Renamed += (_, _) => TriggerRulesDebouncedReload();
                _rulesWatchers.Add(wBase);
            }

            var japDir = Path.Combine(baseDir, "japanese word rules karaoke");
            if (!Directory.Exists(japDir)) Directory.CreateDirectory(japDir);
            var wJap = new FileSystemWatcher(japDir, "*.txt")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            wJap.Changed += (_, _) => TriggerRulesDebouncedReload();
            wJap.Created += (_, _) => TriggerRulesDebouncedReload();
            wJap.Renamed += (_, _) => TriggerRulesDebouncedReload();
            _rulesWatchers.Add(wJap);

            var pinyinDir = Path.Combine(baseDir, "chinese pinyin word rules karaoke");
            if (!Directory.Exists(pinyinDir)) Directory.CreateDirectory(pinyinDir);
            var wPinyin = new FileSystemWatcher(pinyinDir, "*.txt")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            wPinyin.Changed += (_, _) => TriggerRulesDebouncedReload();
            wPinyin.Created += (_, _) => TriggerRulesDebouncedReload();
            wPinyin.Renamed += (_, _) => TriggerRulesDebouncedReload();
            _rulesWatchers.Add(wPinyin);
        }
        catch (Exception ex)
        {
            SeLogger.Error(ex, "Lỗi setup FileSystemWatcher cho Karaoke rules");
        }
    }

    private void TriggerRulesDebouncedReload()
    {
        _rulesDebounceTimer?.Dispose();
        _rulesDebounceTimer = new System.Threading.Timer(_ =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                CheckAndReloadKaraokeJapRules(force: false, showToast: true);
                CheckAndReloadKaraokeChinesePinyinRules(force: false, showToast: true);
                CheckAndReloadKaraokeEngRules(force: false, showToast: true);
                CheckAndReloadKaraokeVietRules(force: false, showToast: true);
            });
        }, null, 250, Timeout.Infinite);
    }

    public void OnWindowActivated()
    {
        CheckAndReloadKaraokeJapRules(force: false, showToast: false);
        CheckAndReloadKaraokeChinesePinyinRules(force: false, showToast: false);
        CheckAndReloadKaraokeEngRules(force: false, showToast: false);
        CheckAndReloadKaraokeVietRules(force: false, showToast: false);
    }

    public void DisposeRulesWatchers()
    {
        try
        {
            _rulesDebounceTimer?.Dispose();
            foreach (var w in _rulesWatchers)
            {
                try { w.Dispose(); } catch { }
            }
            _rulesWatchers.Clear();
        }
        catch { }
    }

    private static string? SafeReadAllTextWithRetry(string filePath, int maxRetries = 6, int delayMs = 150)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                if (!File.Exists(filePath)) return null;
                using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8, true);
                return reader.ReadToEnd();
            }
            catch (IOException)
            {
                Thread.Sleep(delayMs);
            }
            catch
            {
                return null;
            }
        }
        return null;
    }

    private static void OpenInNotepad(string filePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            if (!File.Exists(filePath))
            {
                File.WriteAllText(filePath, string.Empty);
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = "notepad.exe",
                Arguments = $"\"{filePath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            SeLogger.Error(ex, "OpenInNotepad error");
        }
    }

    private async Task<string?> PickSaveFileAsync(string title, string suggestedFileName)
    {
        if (Window?.StorageProvider is { } storage)
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                DefaultExtension = "txt",
                SuggestedFileName = suggestedFileName,
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("Text Files (*.txt)")
                    {
                        Patterns = new[] { "*.txt" }
                    }
                }
            });
            return file?.Path.LocalPath;
        }
        return null;
    }

    private async Task<string?> PickOpenFileAsync(string title)
    {
        if (Window?.StorageProvider is { } storage)
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Text Files (*.txt)")
                    {
                        Patterns = new[] { "*.txt" }
                    }
                }
            });
            if (files.Count > 0)
            {
                return files[0].Path.LocalPath;
            }
        }
        return null;
    }

    // ==========================================
    // KARAOKE VIETNAMESE LOGIC
    // ==========================================
    private string GetVietWordListPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vietnamese word list rules.txt");
    private string GetVietCustomSongPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vietnamese custom song list rules.txt");

    public bool CheckAndReloadKaraokeVietRules(bool force = false, bool showToast = false)
    {
        bool changed = false;
        string changedName = "";

        var wordPath = GetVietWordListPath();
        if (File.Exists(wordPath))
        {
            var wt = File.GetLastWriteTimeUtc(wordPath);
            if (force || wt != _lastVietWordListModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(wordPath);
                if (content != null && (force || content != _currentVietRules))
                {
                    _currentVietRules = content;
                    _lastVietWordListModifiedUtc = wt;
                    changed = true;
                    changedName = "Vietnamese Word List";
                }
            }
        }

        var customPath = GetVietCustomSongPath();
        if (File.Exists(customPath))
        {
            var wt = File.GetLastWriteTimeUtc(customPath);
            if (force || wt != _lastVietCustomSongModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(customPath);
                if (content != null && (force || content != _customVietRules))
                {
                    _customVietRules = content;
                    _lastVietCustomSongModifiedUtc = wt;
                    changed = true;
                    changedName = "Vietnamese Custom Song Rules";
                }
            }
        }

        if (changed)
        {
            ProcessKaraokeViet();
            if (showToast && !string.IsNullOrEmpty(changedName))
            {
                ShowToast($"🔄 Đã tự động cập nhật {changedName}!");
            }
        }
        return changed;
    }

    partial void OnTxtKaraokeVietInputChanged(string value)
    {
        ProcessKaraokeViet();
    }

    private void ProcessKaraokeViet()
    {
        if (string.IsNullOrWhiteSpace(TxtKaraokeVietInput))
        {
            TxtKaraokeVietCount = string.Empty;
            TxtKaraokeVietOutput = string.Empty;
            TxtKaraokeVietEditable = string.Empty;
            CurrentVietMappingResult = null;
            return;
        }

        var lines = TxtKaraokeVietInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeVietCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeVietInput, _currentVietRules, _customVietRules);
        CurrentVietMappingResult = res;
        TxtKaraokeVietOutput = res.FormattedOutput;
        TxtKaraokeVietEditable = res.FormattedOutput;
    }

    [RelayCommand]
    private async Task CopyKaraokeViet()
    {
        string text = !string.IsNullOrWhiteSpace(TxtKaraokeVietEditable) ? TxtKaraokeVietEditable : TxtKaraokeVietOutput;
        await CopyToClipboard(text);
    }

    [RelayCommand]
    private void LoadDefaultWordListViet()
    {
        _currentVietRules = string.Empty;
        _customVietRules = string.Empty;
        try
        {
            var path = GetVietWordListPath();
            if (File.Exists(path)) File.WriteAllText(path, string.Empty);
        }
        catch { }
        ProcessKaraokeViet();
        ShowToast("🔄 Đã reset về rules mặc định!");
    }

    [RelayCommand]
    private void EditWordListViet()
    {
        var path = GetVietWordListPath();
        CheckAndReloadKaraokeVietRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("✏️ Đang mở Vietnamese Word List để chỉnh sửa!");
    }

    [RelayCommand]
    private void CustomSongListViet()
    {
        var path = GetVietCustomSongPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, "# Vietnamese Custom Song Split Rules (Format: word:part1/part2)\n"); } catch { }
        }
        CheckAndReloadKaraokeVietRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("🎵 Đang mở Vietnamese Custom Song List!");
    }

    [RelayCommand]
    private async Task AddToWordListVietAsync()
    {
        if (Window == null) return;
        var dialog = new AddWordListRulesWindow(
            "➕ Thêm / Cập Nhật Vietnamese Word List Rules",
            GetVietWordListPath(),
            string.Empty,
            updatedRules =>
            {
                _currentVietRules = updatedRules;
                ProcessKaraokeViet();
                ShowToast("✨ Đã cập nhật Vietnamese Word List!");
            });
        await dialog.ShowDialog(Window);
    }

    [RelayCommand]
    private async Task SaveWordListVietAsync()
    {
        var path = await PickSaveFileAsync("Lưu Vietnamese Word List Rules", "vietnamese word list rules.txt");
        if (!string.IsNullOrEmpty(path))
        {
            await File.WriteAllTextAsync(path, _currentVietRules ?? string.Empty);
            ShowToast("💾 Đã lưu Vietnamese rules!");
        }
    }

    [RelayCommand]
    private async Task LoadWordListVietAsync()
    {
        var path = await PickOpenFileAsync("Chọn file Vietnamese Word List Rules");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            var content = await File.ReadAllTextAsync(path);
            _currentVietRules = content;
            try { File.WriteAllText(GetVietWordListPath(), content); } catch { }
            ProcessKaraokeViet();
            ShowToast("📂 Đã load Vietnamese rules từ file!");
        }
    }

    // ==========================================
    // KARAOKE ENGLISH LOGIC
    // ==========================================
    private string GetEngWordListPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "word list rules.txt");
    private string GetEngCustomSongPath() => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "custom song list rules.txt");

    public bool CheckAndReloadKaraokeEngRules(bool force = false, bool showToast = false)
    {
        bool changed = false;
        string changedName = "";

        var wordPath = GetEngWordListPath();
        if (File.Exists(wordPath))
        {
            var wt = File.GetLastWriteTimeUtc(wordPath);
            if (force || wt != _lastEngWordListModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(wordPath);
                if (content != null && (force || content != _currentEngRules))
                {
                    _currentEngRules = content;
                    _lastEngWordListModifiedUtc = wt;
                    changed = true;
                    changedName = "English Word List";
                }
            }
        }
        else if (string.IsNullOrEmpty(_currentEngRules))
        {
            _currentEngRules = WordListRules.DefaultRules;
        }

        var customPath = GetEngCustomSongPath();
        if (File.Exists(customPath))
        {
            var wt = File.GetLastWriteTimeUtc(customPath);
            if (force || wt != _lastEngCustomSongModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(customPath);
                if (content != null && (force || content != _customEngRules))
                {
                    _customEngRules = content;
                    _lastEngCustomSongModifiedUtc = wt;
                    changed = true;
                    changedName = "English Custom Song Rules";
                }
            }
        }

        if (changed)
        {
            ProcessKaraokeEng();
            if (showToast && !string.IsNullOrEmpty(changedName))
            {
                ShowToast($"🔄 Đã tự động cập nhật {changedName}!");
            }
        }
        return changed;
    }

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
            CurrentEngMappingResult = null;
            return;
        }

        var lines = TxtKaraokeEngInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeEngCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeEngInput, _currentEngRules, _customEngRules);
        CurrentEngMappingResult = res;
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
        try { File.WriteAllText(GetEngWordListPath(), WordListRules.DefaultRules); } catch { }
        ProcessKaraokeEng();
        ShowToast("🔄 Đã reset về rules mặc định (50,144 rules)!");
    }

    [RelayCommand]
    private void EditWordList()
    {
        var path = GetEngWordListPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, WordListRules.DefaultRules); } catch { }
        }
        CheckAndReloadKaraokeEngRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("✏️ Đang mở Word List để chỉnh sửa!");
    }

    [RelayCommand]
    private void CustomSongList()
    {
        var path = GetEngCustomSongPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, "# Custom Song Split Rules (Format: word:part1/part2)\r\nhowling:how/ling\r\n"); } catch { }
        }
        CheckAndReloadKaraokeEngRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("🎵 Đang mở Custom Song List!");
    }

    [RelayCommand]
    private async Task AddToWordListAsync()
    {
        if (Window == null) return;
        var dialog = new AddWordListRulesWindow(
            "➕ Thêm / Cập Nhật English Word List Rules",
            GetEngWordListPath(),
            WordListRules.DefaultRules,
            updatedRules =>
            {
                _currentEngRules = updatedRules;
                ProcessKaraokeEng();
                ShowToast("✨ Đã cập nhật Word List!");
            });
        await dialog.ShowDialog(Window);
    }

    [RelayCommand]
    private async Task SaveWordListAsync()
    {
        var path = await PickSaveFileAsync("Lưu English Word List Rules", "word list rules.txt");
        if (!string.IsNullOrEmpty(path))
        {
            await File.WriteAllTextAsync(path, _currentEngRules ?? WordListRules.DefaultRules);
            ShowToast("💾 Đã lưu rules!");
        }
    }

    [RelayCommand]
    private async Task LoadWordListAsync()
    {
        var path = await PickOpenFileAsync("Chọn file English Word List Rules");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            var content = await File.ReadAllTextAsync(path);
            _currentEngRules = content;
            try { File.WriteAllText(GetEngWordListPath(), content); } catch { }
            ProcessKaraokeEng();
            ShowToast("📂 Đã load rules từ file!");
        }
    }

    // ==========================================
    // KARAOKE JAPANESE LOGIC
    // ==========================================
    private string GetJapWordListPath()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "japanese word rules karaoke");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return Path.Combine(dir, "japanese word list rules.txt");
    }

    private string GetJapCustomSongPath()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "japanese word rules karaoke");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return Path.Combine(dir, "japanese custom song list rules.txt");
    }

    public bool CheckAndReloadKaraokeJapRules(bool force = false, bool showToast = false)
    {
        bool changed = false;
        string changedName = "";

        var wordPath = GetJapWordListPath();
        if (File.Exists(wordPath))
        {
            var wt = File.GetLastWriteTimeUtc(wordPath);
            if (force || wt != _lastJapWordListModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(wordPath);
                if (content != null && (force || content != _currentJapRules))
                {
                    _currentJapRules = content;
                    _lastJapWordListModifiedUtc = wt;
                    changed = true;
                    changedName = "Japanese Word List";
                }
            }
        }
        else if (string.IsNullOrEmpty(_currentJapRules))
        {
            _currentJapRules = JapaneseWordListRules.DefaultRules;
        }

        var customPath = GetJapCustomSongPath();
        if (File.Exists(customPath))
        {
            var wt = File.GetLastWriteTimeUtc(customPath);
            if (force || wt != _lastJapCustomSongModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(customPath);
                if (content != null && (force || content != _customJapRules))
                {
                    _customJapRules = content;
                    _lastJapCustomSongModifiedUtc = wt;
                    changed = true;
                    changedName = "Japanese Custom Song Rules";
                }
            }
        }

        if (changed)
        {
            ProcessKaraokeJap();
            if (showToast && !string.IsNullOrEmpty(changedName))
            {
                ShowToast($"🔄 Đã tự động cập nhật {changedName}!");
            }
        }
        return changed;
    }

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
            CurrentJapMappingResult = null;
            return;
        }

        var lines = TxtKaraokeJapInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeJapCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeJapInput, _currentJapRules, _customJapRules, true);
        CurrentJapMappingResult = res;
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
        try { File.WriteAllText(GetJapWordListPath(), JapaneseWordListRules.DefaultRules); } catch { }
        ProcessKaraokeJap();
        ShowToast("🔄 Đã reset Japanese Word List về mặc định!");
    }

    [RelayCommand]
    private void EditWordListJap()
    {
        var path = GetJapWordListPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, JapaneseWordListRules.DefaultRules); } catch { }
        }
        CheckAndReloadKaraokeJapRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("✏️ Đang mở Japanese Word List để chỉnh sửa!");
    }

    [RelayCommand]
    private void CustomSongListJap()
    {
        var path = GetJapCustomSongPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, "# Japanese Custom Song Split Rules (Format: word:part1/part2)\r\nnanairo:na/na/i/ro\r\n"); } catch { }
        }
        CheckAndReloadKaraokeJapRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("🎵 Đang mở Japanese Custom Song List!");
    }

    [RelayCommand]
    private async Task AddToWordListJapAsync()
    {
        if (Window == null) return;
        var dialog = new AddWordListRulesWindow(
            "➕ Thêm / Cập Nhật Japanese Word List Rules",
            GetJapWordListPath(),
            JapaneseWordListRules.DefaultRules,
            updatedRules =>
            {
                _currentJapRules = updatedRules;
                ProcessKaraokeJap();
                ShowToast("✨ Đã cập nhật Japanese Word List!");
            });
        await dialog.ShowDialog(Window);
    }

    [RelayCommand]
    private async Task SaveWordListJapAsync()
    {
        var path = await PickSaveFileAsync("Lưu Japanese Word List Rules", "japanese word list rules.txt");
        if (!string.IsNullOrEmpty(path))
        {
            await File.WriteAllTextAsync(path, _currentJapRules ?? JapaneseWordListRules.DefaultRules);
            ShowToast("💾 Đã lưu Japanese rules!");
        }
    }

    [RelayCommand]
    private async Task LoadWordListJapAsync()
    {
        var path = await PickOpenFileAsync("Chọn file Japanese Word List Rules");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            var content = await File.ReadAllTextAsync(path);
            _currentJapRules = content;
            try { File.WriteAllText(GetJapWordListPath(), content); } catch { }
            ProcessKaraokeJap();
            ShowToast("📂 Đã load Japanese rules từ file!");
        }
    }

    // ==========================================
    // KARAOKE CHINESE PINYIN LOGIC
    // ==========================================
    private string GetChinesePinyinWordListPath()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chinese pinyin word rules karaoke");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return Path.Combine(dir, "chinese pinyin word list rules.txt");
    }

    private string GetChinesePinyinCustomSongPath()
    {
        var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chinese pinyin word rules karaoke");
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        return Path.Combine(dir, "chinese pinyin custom song list rules.txt");
    }

    public bool CheckAndReloadKaraokeChinesePinyinRules(bool force = false, bool showToast = false)
    {
        bool changed = false;
        string changedName = "";

        var wordPath = GetChinesePinyinWordListPath();
        if (File.Exists(wordPath))
        {
            var wt = File.GetLastWriteTimeUtc(wordPath);
            if (force || wt != _lastChinesePinyinWordListModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(wordPath);
                if (content != null && (force || content != _currentChinesePinyinRules))
                {
                    _currentChinesePinyinRules = content;
                    _lastChinesePinyinWordListModifiedUtc = wt;
                    changed = true;
                    changedName = "Chinese Pinyin Word List";
                }
            }
        }
        else if (string.IsNullOrEmpty(_currentChinesePinyinRules))
        {
            _currentChinesePinyinRules = ChinesePinyinWordListRules.DefaultRules;
        }

        var customPath = GetChinesePinyinCustomSongPath();
        if (File.Exists(customPath))
        {
            var wt = File.GetLastWriteTimeUtc(customPath);
            if (force || wt != _lastChinesePinyinCustomSongModifiedUtc)
            {
                var content = SafeReadAllTextWithRetry(customPath);
                if (content != null && (force || content != _customChinesePinyinRules))
                {
                    _customChinesePinyinRules = content;
                    _lastChinesePinyinCustomSongModifiedUtc = wt;
                    changed = true;
                    changedName = "Chinese Pinyin Custom Song Rules";
                }
            }
        }

        if (changed)
        {
            ProcessKaraokeChinesePinyin();
            if (showToast && !string.IsNullOrEmpty(changedName))
            {
                ShowToast($"🔄 Đã tự động cập nhật {changedName}!");
            }
        }
        return changed;
    }

    partial void OnTxtKaraokeChinesePinyinInputChanged(string value)
    {
        ProcessKaraokeChinesePinyin();
    }

    private void ProcessKaraokeChinesePinyin()
    {
        if (string.IsNullOrWhiteSpace(TxtKaraokeChinesePinyinInput))
        {
            TxtKaraokeChinesePinyinCount = string.Empty;
            TxtKaraokeChinesePinyinOutput = string.Empty;
            TxtKaraokeChinesePinyinEditable = string.Empty;
            CurrentChinesePinyinMappingResult = null;
            return;
        }

        var lines = TxtKaraokeChinesePinyinInput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        TxtKaraokeChinesePinyinCount = $"({lines.Length} dòng)";

        var res = KaraokeVietnameseService.ProcessLyricsWithMapping(TxtKaraokeChinesePinyinInput, _currentChinesePinyinRules, _customChinesePinyinRules, isJapaneseRomajiMode: false, isChinesePinyinMode: true);
        CurrentChinesePinyinMappingResult = res;
        TxtKaraokeChinesePinyinOutput = res.FormattedOutput;
        TxtKaraokeChinesePinyinEditable = res.FormattedOutput;
    }

    [RelayCommand]
    private async Task CopyKaraokeChinesePinyin()
    {
        string text = !string.IsNullOrWhiteSpace(TxtKaraokeChinesePinyinEditable) ? TxtKaraokeChinesePinyinEditable : TxtKaraokeChinesePinyinOutput;
        await CopyToClipboard(text);
    }

    [RelayCommand]
    private void LoadDefaultWordListChinesePinyin()
    {
        _currentChinesePinyinRules = ChinesePinyinWordListRules.DefaultRules;
        _customChinesePinyinRules = string.Empty;
        try { File.WriteAllText(GetChinesePinyinWordListPath(), ChinesePinyinWordListRules.DefaultRules); } catch { }
        ProcessKaraokeChinesePinyin();
        ShowToast("🔄 Đã reset Chinese Pinyin Word List về mặc định!");
    }

    [RelayCommand]
    private void EditWordListChinesePinyin()
    {
        var path = GetChinesePinyinWordListPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, ChinesePinyinWordListRules.DefaultRules); } catch { }
        }
        CheckAndReloadKaraokeChinesePinyinRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("✏️ Đang mở Chinese Pinyin Word List để chỉnh sửa!");
    }

    [RelayCommand]
    private void CustomSongListChinesePinyin()
    {
        var path = GetChinesePinyinCustomSongPath();
        if (!File.Exists(path))
        {
            try { File.WriteAllText(path, "# Chinese Pinyin Custom Song Split Rules (Format: word:part1/part2)\r\nzuoshou:zuo/shou\r\n"); } catch { }
        }
        CheckAndReloadKaraokeChinesePinyinRules(force: false, showToast: false);
        OpenInNotepad(path);
        ShowToast("🎵 Đang mở Chinese Pinyin Custom Song List!");
    }

    [RelayCommand]
    private async Task AddToWordListChinesePinyinAsync()
    {
        if (Window == null) return;
        var dialog = new AddWordListRulesWindow(
            "➕ Thêm / Cập Nhật Chinese Pinyin Word List Rules",
            GetChinesePinyinWordListPath(),
            ChinesePinyinWordListRules.DefaultRules,
            updatedRules =>
            {
                _currentChinesePinyinRules = updatedRules;
                ProcessKaraokeChinesePinyin();
                ShowToast("✨ Đã cập nhật Chinese Pinyin Word List!");
            });
        await dialog.ShowDialog(Window);
    }

    [RelayCommand]
    private async Task SaveWordListChinesePinyinAsync()
    {
        var path = await PickSaveFileAsync("Lưu Chinese Pinyin Word List Rules", "chinese pinyin word list rules.txt");
        if (!string.IsNullOrEmpty(path))
        {
            await File.WriteAllTextAsync(path, _currentChinesePinyinRules ?? ChinesePinyinWordListRules.DefaultRules);
            ShowToast("💾 Đã lưu Chinese Pinyin rules!");
        }
    }

    [RelayCommand]
    private async Task LoadWordListChinesePinyinAsync()
    {
        var path = await PickOpenFileAsync("Chọn file Chinese Pinyin Word List Rules");
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            var content = await File.ReadAllTextAsync(path);
            _currentChinesePinyinRules = content;
            try { File.WriteAllText(GetChinesePinyinWordListPath(), content); } catch { }
            ProcessKaraokeChinesePinyin();
            ShowToast("📂 Đã load Chinese Pinyin rules từ file!");
        }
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

    partial void OnSelectedKaraokeMergeModeIndexChanged(int value)
    {
        ProcessKaraokeMerge();
    }

    partial void OnChkKaraokeSplitIncludeSymbolsChanged(bool value)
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

        if (SelectedKaraokeMergeModeIndex == 1)
        {
            TxtKaraokeMergeOutput = KaraokeMergeService.ProcessKaraokeSplit(TxtKaraokeMergeInput, ChkKaraokeSplitIncludeSymbols);
        }
        else
        {
            TxtKaraokeMergeOutput = KaraokeMergeService.ProcessKaraokeMerge(TxtKaraokeMergeInput, ChkKaraokeMergeIncludeK);
        }
    }

    [RelayCommand]
    private void MergeKaraoke()
    {
        SelectedKaraokeMergeModeIndex = 0;
        ProcessKaraokeMerge();
        ShowToast("🔀 Đã gộp các dòng karaoke thành câu hoàn chỉnh!");
    }

    [RelayCommand]
    private void SplitKaraoke()
    {
        SelectedKaraokeMergeModeIndex = 1;
        ProcessKaraokeMerge();
        ShowToast("✂️ Đã tách câu karaoke thành từng dòng âm tiết!");
    }

    [RelayCommand]
    private async Task PasteInputKaraokeMerge()
    {
        if (Window == null) return;
        var text = await ClipboardHelper.GetTextAsync(Window);
        if (!string.IsNullOrWhiteSpace(text))
        {
            TxtKaraokeMergeInput = text;
            ShowToast("📋 Đã dán nội dung từ Clipboard!");
        }
    }

    [RelayCommand]
    private void ClearKaraokeMerge()
    {
        TxtKaraokeMergeInput = string.Empty;
        TxtKaraokeMergeOutput = string.Empty;
        TxtKaraokeMergeCount = string.Empty;
        ShowToast("🧹 Đã xóa nội dung!");
    }

    [RelayCommand]
    private async Task CopyKaraokeMerge() => await CopyToClipboard(TxtKaraokeMergeOutput);

    // ==========================================
    // 1 TO 2 STYLE KARAOKE LOGIC
    // ==========================================
    partial void OnSelectedOneToTwoLayoutModeIndexChanged(int value)
    {
        switch (value)
        {
            case 1: // Top 1 - Top 2
                TxtOneToTwoStyleName1 = "Karaoke_Top1";
                TxtOneToTwoStyleName2 = "Karaoke_Top2";
                TxtOneToTwoStyleVertical1 = "35";
                TxtOneToTwoStyleVertical2 = "75";
                break;
            case 2: // Bottom 1 - Bottom 2
                TxtOneToTwoStyleName1 = "Karaoke_Bottom1";
                TxtOneToTwoStyleName2 = "Karaoke_Bottom2";
                TxtOneToTwoStyleVertical1 = "65";
                TxtOneToTwoStyleVertical2 = "25";
                break;
            default: // Top - Bottom
                TxtOneToTwoStyleName1 = "Karaoke_Top";
                TxtOneToTwoStyleName2 = "Karaoke_Bottom";
                TxtOneToTwoStyleVertical1 = "70";
                TxtOneToTwoStyleVertical2 = "25";
                break;
        }
        RunOneToTwo();
    }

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
            ChkOneToTwoStyleCompensateK,
            (OneToTwoStyleKaraokeService.OneToTwoLayoutMode)SelectedOneToTwoLayoutModeIndex);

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
    private async Task SaveOneToTwoAssAsync()
    {
        if (string.IsNullOrWhiteSpace(TxtOneToTwoStyleOutput))
        {
            ShowToast("⚠️ Không có nội dung ASS để lưu!");
            return;
        }

        if (Window?.StorageProvider is not { } storage) return;

        var suggestedName = !string.IsNullOrWhiteSpace(TxtAutoKaraokeMediaFile)
            ? Path.GetFileNameWithoutExtension(TxtAutoKaraokeMediaFile) + "_2style.ass"
            : "karaoke_2style.ass";

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu file 2-Style Karaoke ASS",
            SuggestedFileName = suggestedName,
            DefaultExtension = "ass",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Advanced SubStation Alpha (*.ass)") { Patterns = new[] { "*.ass" } },
                new FilePickerFileType("All Files (*.*)") { Patterns = new[] { "*.*" } }
            }
        });

        if (file != null)
        {
            var savePath = file.Path.LocalPath;
            await File.WriteAllTextAsync(savePath, TxtOneToTwoStyleOutput, Encoding.UTF8);
            ShowToast($"💾 Đã lưu file: {Path.GetFileName(savePath)}");
        }
    }

    [RelayCommand]
    private void LoadFromMainWindowToOneToTwo()
    {
        var info = _getMainWindowSubtitleProvider?.Invoke();
        var sub = info?.Subtitle ?? _lastLoadedSubtitle;
        if (sub == null || sub.Paragraphs.Count == 0)
        {
            ShowToast("⚠️ Không có dòng phụ đề nào trong MainWindow để nạp!");
            return;
        }

        string content = string.Empty;
        try
        {
            content = sub.ToText(new AdvancedSubStationAlpha());
        }
        catch
        {
            // fallback
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            var sb = new StringBuilder();
            foreach (var p in sub.Paragraphs)
            {
                string text = p.Text.Replace(Environment.NewLine, "\\N");
                sb.AppendLine($"Dialogue: 0,{p.StartTime.ToShortString()},{p.EndTime.ToShortString()},Default,,0000,0000,0000,,{text}");
            }
            content = sb.ToString().TrimEnd();
        }

        TxtOneToTwoStyleInput = content;
        ShowToast($"📥 Đã nạp {sub.Paragraphs.Count} dòng phụ đề từ MainWindow!");
    }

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

