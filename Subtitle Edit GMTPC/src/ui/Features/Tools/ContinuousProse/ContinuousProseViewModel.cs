using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Core.SubtitleFormats;
using Nikse.SubtitleEdit.Features.Main;
using Nikse.SubtitleEdit.Logic;
using SkiaSharp;

namespace Nikse.SubtitleEdit.Features.Tools.ContinuousProse;

public class ProseWordToken
{
    public SubtitleLineViewModel Line { get; }
    public int LineIndex { get; }
    public string Word { get; set; }
    public string CleanWord { get; set; }
    public TimeSpan OriginalStartTime { get; }
    public TimeSpan OriginalEndTime { get; }
    public bool EndsWithPunctuationBreak { get; set; }
    public bool IsManualBreak { get; set; }
    public string DisplayText => Word.Replace("{**}", string.Empty).Trim();
    public Border? ViewControl { get; set; }
    public TextBlock? TextBlockControl { get; set; }
    public ProseParagraph? Paragraph { get; set; }

    public ProseWordToken(SubtitleLineViewModel line, int lineIndex, string word, string cleanWord)
    {
        Line = line;
        LineIndex = lineIndex;
        Word = word;
        CleanWord = cleanWord;
        OriginalStartTime = line.StartTime;
        OriginalEndTime = line.EndTime;
    }
}

public class ProseParagraph
{
    public int ParagraphIndex { get; set; }
    public List<ProseWordToken> Tokens { get; } = new();
    public TimeSpan StartTime => Tokens.Count > 0 ? Tokens[0].OriginalStartTime : TimeSpan.Zero;
    public TimeSpan EndTime => Tokens.Count > 0 ? Tokens[^1].OriginalEndTime : TimeSpan.Zero;
    public string FormattedText => string.Join(" ", Tokens.Select(t => t.Word));
    public Border? CardControl { get; set; }
}

public class KaraokeSentenceResult
{
    public int Index { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string KaraokeText { get; set; } = string.Empty;
    public string PlainText { get; set; } = string.Empty;
    public int WordCount { get; set; }
    public SubtitleLineViewModel? SourceLine { get; set; }
}

public enum KaraokeAnimationType
{
    None = 0,
    WavePop = 1,            // Lượn sóng phóng to chữ (125%)
    WaveJump = 2,           // Nhảy chữ \k lượn sóng
    HeartbeatPulse = 3,     // Gợi ý #3: Nhịp tim đập đúp (115% -> 100% -> 120% -> 100%)
    MechanicalPress = 4,    // Gợi ý #4: Ấn phím cơ nén chìm (\fsc92 -> \fsc100)
    FlipUp3D = 5,           // Gợi ý #5: Lật lọng 3D trục X (\frx-60 -> \frx0)
    ColumnSpin3D = 6,       // Gợi ý #6: Xoay trụ 3D trục Y (\fry75 -> \fry0)
    PendulumSwing = 7,      // Gợi ý #7: Đu đưa con lắc (\frz-6 -> \frz6 -> \frz0)
    WindShear = 8,          // Gợi ý #8: Gió lướt xiên chéo (\fax-0.35 -> \fax0)
    KerningBreathe = 9,     // Gợi ý #9: Giãn khoảng cách ký tự (\fsp6 -> \fsp0)
    ItalicSurge = 10,       // Gợi ý #11: Lướt nghiêng nhấn nhá (\i1 khi đọc, \i0 khi xong)
    DropShadow3D = 11,      // Gợi ý #12: Bóng đổ 3D nhấc bổng (\xshad5\yshad5 -> \xshad1\yshad1)
    BorderShockwave = 12,   // Gợi ý #13: Xung lực viền chữ (\bord5 -> \bord1.5)
    SoftGlowBloom = 13,     // Gợi ý #14: Tỏa sáng sương mờ dịu mắt (\blur6 -> \blur0)
    GhostingReveal = 14,    // Gợi ý #15: Mờ ảo trước khi đọc (\alpha&H70& -> \alpha&H00&)
    BoomDropSettle = 15,    // Gợi ý #16: Bùng nổ kích thước rồi định vị (\fsc150 -> \fsc100)
    GlitchJitter = 16,      // Gợi ý #17: Rung giật nhiễu số (\frz6 -> \frz-5 -> \frz0)
    RippleWave = 17,        // Gợi ý #18: Sóng lan tỏa liên hoàn (\fsc130 -> \fsc100)
    VerticalElevator = 18,  // Gợi ý #19: Thang máy nhún bổng trục Y (\fscy145 -> \fscy100)
    CinemaSlowRise = 19,    // Gợi ý #20: Nâng lướt điện ảnh chậm rãi (\blur2\fscx108 -> \blur0\fscx100)
}

public class KaraokeSentenceItem : ObservableObject
{
    public int Index { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string PlainText { get; set; } = string.Empty;
    public int WordCount { get; set; }
    public List<ProseWordToken> Tokens { get; set; } = new();

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    private KaraokeEffectStyle? _customEffect;
    public KaraokeEffectStyle? CustomEffect
    {
        get => _customEffect;
        set => SetProperty(ref _customEffect, value);
    }
}

public class KaraokeEffectStyle
{
    public int Index { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string TagPrefix { get; set; } = @"\kf";
    public string LinePrefixTags { get; set; } = string.Empty;
    public KaraokeAnimationType Animation { get; set; } = KaraokeAnimationType.None;

    public override string ToString() => DisplayName;
}

public class ProseSubtitleSnapshot : ObservableObject
{
    private string _displayName = string.Empty;
    public string DisplayName
    {
        get => _displayName;
        set => SetProperty(ref _displayName, value);
    }

    public DateTime CreatedTime { get; set; }
    public List<SubtitleLineViewModel> Lines { get; set; } = new();
    public string? Header { get; set; }
    public SubtitleFormat? Format { get; set; }

    public static string FormatSnapshotName(int index, DateTime time)
    {
        return $"{index}. {time.ToString("yyyy-MM-dd hh.mm.ss tt dddd", CultureInfo.InvariantCulture)}";
    }

    public override string ToString() => DisplayName;
}

public partial class ContinuousProseViewModel : ObservableObject
{
    private static readonly SolidColorBrush TextNormalBrush = new(Color.Parse("#D4D4D4"));
    private static readonly SolidColorBrush TextWhiteBrush = new(Colors.White);
    private static readonly SolidColorBrush SelectedBackgroundBrush = new(Color.Parse("#0E639C"));
    private static readonly SolidColorBrush SelectedBorderBrush = new(Color.Parse("#60A5FA"));

    public Window? Window { get; set; }
    public ObservableCollection<SubtitleLineViewModel>? SubtitlesSource { get; private set; }
    public Action<SubtitleLineViewModel, bool>? RequestJumpToLine { get; set; }
    public Action<Subtitle, bool>? RequestApplySubtitleToMainGrid { get; set; }
    public Action<KaraokeSentenceItem, string, bool>? RequestPreviewOnVideoPlayer { get; set; }
    public Action? RequestRefreshVideoPreview { get; set; }
    public Action? RequestUndo { get; set; }
    public Action? RequestRedo { get; set; }
    public Action<ProseWordToken, bool>? RequestScrollTokenIntoView { get; set; }
    public Func<bool>? IsAssFormat { get; set; }
    public Func<string?>? GetCurrentSubtitleHeader { get; set; }
    public Func<SubtitleFormat?>? GetCurrentSubtitleFormat { get; set; }
    public bool IsSuspendedForPreview { get; set; }

    private readonly List<SubtitleLineViewModel> _sourceLines = new();
    private bool _hasAppliedMergedToGrid;
    private bool _isApplyingMergedToGrid;

    public void LoadSourceLinesFromSubtitles(IEnumerable<SubtitleLineViewModel>? subtitles)
    {
        _sourceLines.Clear();
        if (subtitles == null) return;
        foreach (var line in subtitles)
        {
            var vmLine = new SubtitleLineViewModel(line, false);
            _sourceLines.Add(vmLine);
        }
    }

    private readonly Dictionary<int, (string Text, TimeSpan StartTime, TimeSpan EndTime)> _backupLines = new();

    public void BackupOriginalSubtitleLines()
    {
        _backupLines.Clear();
        if (SubtitlesSource == null) return;
        for (int i = 0; i < SubtitlesSource.Count; i++)
        {
            var l = SubtitlesSource[i];
            _backupLines[i] = (l.Text, l.StartTime, l.EndTime);
        }
    }

    public void RestoreOriginalSubtitleLines()
    {
        if (SubtitlesSource == null || _backupLines.Count == 0) return;
        bool changed = false;
        for (int i = 0; i < SubtitlesSource.Count; i++)
        {
            if (_backupLines.TryGetValue(i, out var b))
            {
                var l = SubtitlesSource[i];
                if (l.Text != b.Text || l.StartTime != b.StartTime || l.EndTime != b.EndTime)
                {
                    l.Text = b.Text;
                    l.StartTime = b.StartTime;
                    l.EndTime = b.EndTime;
                    changed = true;
                }
            }
        }
        if (changed)
        {
            RequestRefreshVideoPreview?.Invoke();
        }
    }

    public KaraokeSentenceResult GenerateKaraokeSentenceForItem(KaraokeSentenceItem item, KaraokeEffectStyle effect, bool fillGaps)
    {
        var singleList = new List<KaraokeSentenceItem> { item };
        var oldEff = item.CustomEffect;
        item.CustomEffect = effect;
        try
        {
            var list = GenerateKaraokeSentences(effect, fillGaps, singleList);
            return list.Count > 0 ? list[0] : new KaraokeSentenceResult();
        }
        finally
        {
            item.CustomEffect = oldEff;
        }
    }

    // Punctuation break options
    [ObservableProperty] private bool _breakOnDot = true;
    [ObservableProperty] private bool _breakOnQuestion = true;
    [ObservableProperty] private bool _breakOnExclamation = true;
    [ObservableProperty] private bool _breakOnEllipsis = true;
    [ObservableProperty] private bool _breakOnComma = false;
    [ObservableProperty] private bool _breakOnOriginalNewLine = true;

    // Merge / Split options (like Text to Subtitle)
    [ObservableProperty] private int _punctuationModeIndex = 1; // 0: Count all, 1: Ignore punct
    [ObservableProperty] private string _maxChars = "0"; // CPL (0 = unconstrained)
    [ObservableProperty] private string _maxWords = "0"; // Max words (0 = unconstrained)
    [ObservableProperty] private string _cps = "17.0";
    [ObservableProperty] private string _wordGapMs = "100";
    [ObservableProperty] private string _autoSplitGapMs = "500";
    [ObservableProperty] private bool _keepContinuous = true;
    [ObservableProperty] private bool _autoSplitSentence = true;

    // View options
    [ObservableProperty] private bool _autoScrollFollow = true;
    [ObservableProperty] private bool _isTopmost = false;
    [ObservableProperty] private double _fontSize = 15;
    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _selectedInfoText = string.Empty;
    [ObservableProperty] private int _totalWordsCount = 0;
    [ObservableProperty] private int _totalLinesCount = 0;
    [ObservableProperty] private int _totalParagraphsCount = 0;

    [ObservableProperty] private ObservableCollection<ProseSubtitleSnapshot> _snapshots = new();
    [ObservableProperty] private ProseSubtitleSnapshot? _selectedSnapshot;

    public List<ProseParagraph> Paragraphs { get; } = new();
    public List<ProseWordToken> AllTokens { get; } = new();
    public ProseWordToken? SelectedToken { get; private set; }

    public event Action? OnRequestRebuildUi;
    public event Action<string>? OnToastMessage;

    private readonly HashSet<SubtitleLineViewModel> _subscribedLines = new();
    private CancellationTokenSource? _rebuildCts;
    private bool _isRebuilding;

    public ContinuousProseViewModel()
    {
        StatusText = ContinuousProseStrings.Ready;
        SelectedInfoText = ContinuousProseStrings.NoSelection;
    }

    public void Initialize(ObservableCollection<SubtitleLineViewModel> subtitles, Action<SubtitleLineViewModel, bool> requestJumpToLine, ObservableCollection<ProseSubtitleSnapshot>? sharedSnapshots = null)
    {
        if (SubtitlesSource != null)
        {
            SubtitlesSource.CollectionChanged -= OnSubtitlesCollectionChanged;
            UnsubscribeAllLines();
        }

        SubtitlesSource = subtitles;
        RequestJumpToLine = requestJumpToLine;
        _hasAppliedMergedToGrid = false;
        _isApplyingMergedToGrid = false;
        LoadSourceLinesFromSubtitles(subtitles);

        if (sharedSnapshots != null)
        {
            Snapshots = sharedSnapshots;
        }

        // Tự động lưu snapshot đầu tiên nếu danh sách snapshot đang trống
        if (Snapshots.Count == 0 && _sourceLines.Count > 0)
        {
            var now = DateTime.Now;
            var initialSnap = new ProseSubtitleSnapshot
            {
                CreatedTime = now,
                DisplayName = ProseSubtitleSnapshot.FormatSnapshotName(1, now),
                Lines = _sourceLines.Select(l => new SubtitleLineViewModel(l, false)).ToList(),
                Header = GetCurrentSubtitleHeader?.Invoke(),
                Format = GetCurrentSubtitleFormat?.Invoke(),
            };
            Snapshots.Add(initialSnap);
            SelectedSnapshot = initialSnap;
        }
        else if (Snapshots.Count > 0 && SelectedSnapshot == null)
        {
            SelectedSnapshot = Snapshots[0];
        }

        if (SubtitlesSource != null)
        {
            SubtitlesSource.CollectionChanged += OnSubtitlesCollectionChanged;
            SubscribeAllLines();
        }

        RebuildParagraphs();
    }

    public void Cleanup()
    {
        if (SubtitlesSource != null)
        {
            SubtitlesSource.CollectionChanged -= OnSubtitlesCollectionChanged;
        }
        UnsubscribeAllLines();
        SubtitlesSource = null;
        RequestJumpToLine = null;
        RequestScrollTokenIntoView = null;
        _sourceLines.Clear();
        _hasAppliedMergedToGrid = false;
        _isApplyingMergedToGrid = false;
        AllTokens.Clear();
        Paragraphs.Clear();
        SelectedToken = null;
    }

    private void SubscribeAllLines()
    {
        UnsubscribeAllLines();

        if (SubtitlesSource == null)
        {
            return;
        }

        foreach (var line in SubtitlesSource)
        {
            if (_subscribedLines.Add(line))
            {
                line.PropertyChanged += OnLinePropertyChanged;
            }
        }
    }

    private void UnsubscribeAllLines()
    {
        foreach (var line in _subscribedLines)
        {
            line.PropertyChanged -= OnLinePropertyChanged;
        }
        _subscribedLines.Clear();
    }

    private void OnSubtitlesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (IsSuspendedForPreview || _isApplyingMergedToGrid || _hasAppliedMergedToGrid)
        {
            return;
        }

        if (e.OldItems != null)
        {
            foreach (SubtitleLineViewModel line in e.OldItems)
            {
                if (_subscribedLines.Remove(line))
                {
                    line.PropertyChanged -= OnLinePropertyChanged;
                }
            }
        }

        if (e.NewItems != null)
        {
            foreach (SubtitleLineViewModel line in e.NewItems)
            {
                if (_subscribedLines.Add(line))
                {
                    line.PropertyChanged += OnLinePropertyChanged;
                }
            }
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            SubscribeAllLines();
        }

        if (SubtitlesSource != null && !_hasAppliedMergedToGrid)
        {
            LoadSourceLinesFromSubtitles(SubtitlesSource);
        }

        DebounceRebuild(150);
    }

    private void OnLinePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (IsSuspendedForPreview || _isApplyingMergedToGrid || _hasAppliedMergedToGrid)
        {
            return;
        }

        if (e.PropertyName == nameof(SubtitleLineViewModel.Text))
        {
            if (sender is SubtitleLineViewModel line)
            {
                var src = _sourceLines.FirstOrDefault(s => s.Number == line.Number);
                if (src != null)
                {
                    src.Text = line.Text;
                }
                Dispatcher.UIThread.Post(() => HandleLineTextChanged(line), DispatcherPriority.Normal);
            }
        }
    }

    private void HandleLineTextChanged(SubtitleLineViewModel line)
    {
        var tokensOfLine = AllTokens.Where(t => ReferenceEquals(t.Line, line)).ToList();
        var cleanLineText = HtmlUtil.RemoveHtmlTags(line.Text ?? string.Empty, true).Trim();
        var words = cleanLineText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

        // If word count is unchanged and tokens exist, update text instantly in realtime (0ms)!
        if (tokensOfLine.Count == words.Length && words.Length > 0)
        {
            for (int i = 0; i < words.Length; i++)
            {
                var token = tokensOfLine[i];
                var word = words[i];
                token.Word = word;
                token.CleanWord = word.Trim();
                token.IsManualBreak = word.Contains("{**}");

                if (token.TextBlockControl != null)
                {
                    token.TextBlockControl.Text = token.DisplayText;
                }
            }

            if (SelectedToken != null && ReferenceEquals(SelectedToken.Line, line))
            {
                SelectedInfoText = ContinuousProseStrings.SelectedInfo(line.Number, line.StartTime, line.EndTime, SelectedToken.CleanWord.Replace("{**}", string.Empty).Trim());
            }

            // Always debounce rebuild on text change to trace punctuation line breaks in real-time
            DebounceRebuild(150);
        }
        else
        {
            // Word count changed: rebuild paragraphs
            DebounceRebuild(150);
        }
    }

    partial void OnBreakOnDotChanged(bool value) => DebounceRebuild(50);
    partial void OnBreakOnQuestionChanged(bool value) => DebounceRebuild(50);
    partial void OnBreakOnExclamationChanged(bool value) => DebounceRebuild(50);
    partial void OnBreakOnEllipsisChanged(bool value) => DebounceRebuild(50);
    partial void OnBreakOnCommaChanged(bool value) => DebounceRebuild(50);
    partial void OnBreakOnOriginalNewLineChanged(bool value) => DebounceRebuild(50);

    partial void OnPunctuationModeIndexChanged(int value) => DebounceRebuild(80);
    partial void OnMaxCharsChanged(string value) => DebounceRebuild(120);
    partial void OnMaxWordsChanged(string value) => DebounceRebuild(120);
    partial void OnCpsChanged(string value) => DebounceRebuild(120);
    partial void OnWordGapMsChanged(string value) => DebounceRebuild(120);
    partial void OnAutoSplitGapMsChanged(string value) => DebounceRebuild(120);
    partial void OnKeepContinuousChanged(bool value) => DebounceRebuild(80);
    partial void OnAutoSplitSentenceChanged(bool value) => DebounceRebuild(80);

    private void DebounceRebuild(int delayMs = 100)
    {
        _rebuildCts?.Cancel();
        _rebuildCts = new CancellationTokenSource();
        var ct = _rebuildCts.Token;

        Task.Delay(delayMs, ct).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                Dispatcher.UIThread.Post(RebuildParagraphs, DispatcherPriority.Normal);
            }
        }, TaskScheduler.Default);
    }

    partial void OnIsTopmostChanged(bool value)
    {
        if (Window != null)
        {
            Window.Topmost = value;
        }
    }

    [RelayCommand]
    public void IncreaseFontSize()
    {
        if (FontSize < 32)
        {
            FontSize += 1;
            UpdateFontSize();
        }
    }

    [RelayCommand]
    public void DecreaseFontSize()
    {
        if (FontSize > 11)
        {
            FontSize -= 1;
            UpdateFontSize();
        }
    }

    private void UpdateFontSize()
    {
        foreach (var token in AllTokens)
        {
            if (token.TextBlockControl != null)
            {
                token.TextBlockControl.FontSize = FontSize;
            }
        }
    }

    public static bool IsSentenceEndPunctuation(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim().TrimEnd('"', '\'', ')', ']', '}', '”', '’', '»', '”', '›', '」', '』', '）');
        return trimmed.EndsWith('.') || trimmed.EndsWith('!') || trimmed.EndsWith('?') ||
               trimmed.EndsWith("...") || trimmed.EndsWith("…") ||
               trimmed.EndsWith('。') || trimmed.EndsWith('！') || trimmed.EndsWith('？');
    }

    public bool ShouldBreakAfter(string text)
    {
        if (!AutoSplitSentence)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (BreakOnOriginalNewLine && (text.Contains('\n') || text.Contains('\r')))
        {
            return true;
        }

        var trimmed = text.Trim().TrimEnd('"', '\'', ')', ']', '}', '”', '’', '»', '”', '›', '」', '』', '）');

        if (BreakOnEllipsis && (trimmed.EndsWith("...") || trimmed.EndsWith("…") || trimmed.EndsWith("....")))
        {
            return true;
        }

        if (BreakOnQuestion && (trimmed.EndsWith("?") || trimmed.EndsWith("？")))
        {
            return true;
        }

        if (BreakOnExclamation && (trimmed.EndsWith("!") || trimmed.EndsWith("！")))
        {
            return true;
        }

        if (BreakOnDot && (trimmed.EndsWith(".") || trimmed.EndsWith("。")))
        {
            return true;
        }

        if (BreakOnComma && (trimmed.EndsWith(",") || trimmed.EndsWith("，")))
        {
            return true;
        }

        return false;
    }

    [RelayCommand]
    public void RebuildParagraphs()
    {
        if (_isRebuilding)
        {
            return;
        }

        _isRebuilding = true;
        try
        {
            AllTokens.Clear();
            Paragraphs.Clear();
            SelectedToken = null;

            if (_sourceLines.Count == 0 && SubtitlesSource != null && SubtitlesSource.Count > 0 && !_hasAppliedMergedToGrid)
            {
                LoadSourceLinesFromSubtitles(SubtitlesSource);
            }

            var workingLines = _sourceLines.Count > 0 ? _sourceLines : (SubtitlesSource != null ? SubtitlesSource.ToList() : new List<SubtitleLineViewModel>());

            if (workingLines.Count == 0)
            {
                StatusText = ContinuousProseStrings.EmptySubtitles;
                TotalWordsCount = 0;
                TotalLinesCount = 0;
                TotalParagraphsCount = 0;
                SelectedInfoText = ContinuousProseStrings.NoSelection;
                OnRequestRebuildUi?.Invoke();
                return;
            }

            int.TryParse(MaxChars, out int maxChars);
            int.TryParse(MaxWords, out int maxWords);
            double.TryParse(Cps, out double cps);
            int.TryParse(WordGapMs, out int wordGap);
            int.TryParse(AutoSplitGapMs, out int autoSplitGap);
            bool ignorePunct = PunctuationModeIndex == 1;

            var currentParagraph = new ProseParagraph { ParagraphIndex = 1 };
            int currentEffectiveCharCount = 0;
            int wordCount = 0;
            int lineCount = 0;

            for (int i = 0; i < workingLines.Count; i++)
            {
                var line = workingLines[i];
                if (line.IsReferenceOnly)
                {
                    continue;
                }

                var cleanLineText = HtmlUtil.RemoveHtmlTags(line.Text ?? string.Empty, true).Trim();
                if (string.IsNullOrEmpty(cleanLineText))
                {
                    continue;
                }

                lineCount++;

                var words = cleanLineText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0)
                {
                    continue;
                }

                for (int w = 0; w < words.Length; w++)
                {
                    var word = words[w];
                    var cleanWord = word.Trim();
                    var token = new ProseWordToken(line, i, word, cleanWord);
                    wordCount++;

                    bool manualBreak = word.Contains("{**}");
                    token.IsManualBreak = manualBreak;

                    // Effective character count
                    string cleanNoPunct = cleanWord.Replace("{**}", string.Empty).Trim(',', '.', '!', '?', ';', ':', '…', '\"', '\'', '(', ')', '[', ']', '{', '}', '-', '~', '“', '”', '‘', '’');
                    int tokenEffectiveLen = ignorePunct && cleanNoPunct.Length > 0 ? cleanNoPunct.Length : word.Replace("{**}", string.Empty).Length;

                    // 1. Auto Split Gap: pause between words
                    bool gapBreak = false;
                    if (autoSplitGap > 0 && currentParagraph.Tokens.Count > 0)
                    {
                        var prevToken = currentParagraph.Tokens[^1];
                        double pauseMs = (token.Line.StartTime - prevToken.Line.EndTime).TotalMilliseconds;
                        if (pauseMs >= autoSplitGap)
                        {
                            gapBreak = true;
                        }
                    }

                    // 2. CPL (MaxChars) and MaxWords
                    int spaceLen = currentParagraph.Tokens.Count == 0 ? 0 : 1;
                    int candidateCharCount = currentEffectiveCharCount + spaceLen + tokenEffectiveLen;
                    int candidateWordCount = currentParagraph.Tokens.Count + 1;

                    bool exceedChars = maxChars > 0 && currentParagraph.Tokens.Count > 0 && candidateCharCount > maxChars;
                    bool exceedWords = maxWords > 0 && currentParagraph.Tokens.Count > 0 && candidateWordCount > maxWords;

                    if (gapBreak || exceedChars || exceedWords)
                    {
                        if (currentParagraph.Tokens.Count > 0)
                        {
                            Paragraphs.Add(currentParagraph);
                            currentParagraph = new ProseParagraph { ParagraphIndex = Paragraphs.Count + 1 };
                            currentEffectiveCharCount = 0;
                        }
                    }

                    token.Paragraph = currentParagraph;
                    AllTokens.Add(token);
                    currentParagraph.Tokens.Add(token);
                    currentEffectiveCharCount += (currentParagraph.Tokens.Count == 1 ? tokenEffectiveLen : (1 + tokenEffectiveLen));

                    // 3. Auto split sentence on punctuation or manual break
                    bool punctBreak = ShouldBreakAfter(word);
                    if (punctBreak || manualBreak)
                    {
                        token.EndsWithPunctuationBreak = true;
                        Paragraphs.Add(currentParagraph);
                        currentParagraph = new ProseParagraph { ParagraphIndex = Paragraphs.Count + 1 };
                        currentEffectiveCharCount = 0;
                    }
                }
            }

            if (currentParagraph.Tokens.Count > 0)
            {
                Paragraphs.Add(currentParagraph);
            }

            // 4. Keep continuous sentence: merge small non-terminal segments
            if (KeepContinuous && Paragraphs.Count > 1)
            {
                var merged = new List<ProseParagraph>();
                ProseParagraph? cur = null;

                for (int p = 0; p < Paragraphs.Count; p++)
                {
                    var next = Paragraphs[p];
                    if (cur == null)
                    {
                        cur = next;
                        continue;
                    }

                    var lastToken = cur.Tokens[^1];
                    bool hasManualBreak = lastToken.IsManualBreak;
                    bool hasHardPunct = (AutoSplitSentence && (lastToken.EndsWithPunctuationBreak || ShouldBreakAfter(lastToken.Word))) || IsSentenceEndPunctuation(lastToken.Word);
                    double pauseMs = (next.Tokens[0].Line.StartTime - lastToken.Line.EndTime).TotalMilliseconds;
                    bool exceedGap = autoSplitGap > 0 && pauseMs >= autoSplitGap;

                    int mergedWords = cur.Tokens.Count + next.Tokens.Count;
                    int mergedChars = cur.FormattedText.Length + 1 + next.FormattedText.Length;
                    bool canMergeChars = maxChars <= 0 || mergedChars <= maxChars;
                    bool canMergeWords = maxWords <= 0 || mergedWords <= maxWords;

                    if (!hasManualBreak && !hasHardPunct && !exceedGap && canMergeChars && canMergeWords)
                    {
                        foreach (var t in next.Tokens)
                        {
                            t.Paragraph = cur;
                            cur.Tokens.Add(t);
                        }
                    }
                    else
                    {
                        merged.Add(cur);
                        cur = next;
                    }
                }

                if (cur != null)
                {
                    merged.Add(cur);
                }

                for (int i = 0; i < merged.Count; i++)
                {
                    merged[i].ParagraphIndex = i + 1;
                }

                Paragraphs.Clear();
                Paragraphs.AddRange(merged);
            }

            TotalWordsCount = AllTokens.Count;
            TotalLinesCount = lineCount;
            TotalParagraphsCount = Paragraphs.Count;
            StatusText = ContinuousProseStrings.TotalStats(AllTokens.Count, lineCount, Paragraphs.Count);

            OnRequestRebuildUi?.Invoke();
        }
        finally
        {
            _isRebuilding = false;
        }
    }

    [RelayCommand]
    public void ApplyMergedSentencesToGrid()
    {
        if (Paragraphs.Count == 0)
        {
            ShowToast(ContinuousProseStrings.NoParagraphsToConvert);
            return;
        }

        var sub = new Subtitle();
        var header = GetCurrentSubtitleHeader?.Invoke();
        if (!string.IsNullOrWhiteSpace(header))
        {
            sub.Header = header;
        }
        else if (IsAssFormat?.Invoke() == true)
        {
            sub.Header = AdvancedSubStationAlpha.DefaultHeader;
        }

        foreach (var p in Paragraphs)
        {
            if (p.Tokens.Count == 0) continue;
            var text = p.FormattedText;
            var firstLine = p.Tokens[0].Line;
            var styleName = !string.IsNullOrWhiteSpace(firstLine.Extra) ? firstLine.Extra : firstLine.Style;
            var pItem = new Paragraph(text, p.StartTime.TotalMilliseconds, p.EndTime.TotalMilliseconds)
            {
                Extra = styleName,
                Style = styleName,
                Actor = firstLine.Actor,
                Layer = firstLine.Layer,
                MarginL = firstLine.MarginL,
                MarginR = firstLine.MarginR,
                MarginV = firstLine.MarginV,
                Effect = firstLine.Effect,
                Language = firstLine.Language,
                Region = firstLine.Region,
                Media = firstLine.Media,
                Forced = firstLine.Forced,
                Bookmark = firstLine.Bookmark,
            };
            sub.Paragraphs.Add(pItem);
        }

        _isApplyingMergedToGrid = true;
        _hasAppliedMergedToGrid = true;
        try
        {
            RequestApplySubtitleToMainGrid?.Invoke(sub, false);
            ShowToast(ContinuousProseStrings.AppliedMergedSuccess(sub.Paragraphs.Count));
        }
        finally
        {
            _isApplyingMergedToGrid = false;
        }
    }

    [RelayCommand]
    public void RestoreOriginalGrid()
    {
        if (_sourceLines.Count == 0 && Snapshots.Count > 0)
        {
            _sourceLines.Clear();
            foreach (var l in Snapshots[0].Lines)
            {
                _sourceLines.Add(new SubtitleLineViewModel(l, false));
            }
        }

        if (_sourceLines.Count == 0)
        {
            ShowToast(ContinuousProseStrings.NoOriginalGridToRestore);
            return;
        }

        var sub = new Subtitle();
        var header = GetCurrentSubtitleHeader?.Invoke();
        if (!string.IsNullOrWhiteSpace(header))
        {
            sub.Header = header;
        }
        else if (IsAssFormat?.Invoke() == true)
        {
            sub.Header = AdvancedSubStationAlpha.DefaultHeader;
        }

        var currentFormat = GetCurrentSubtitleFormat?.Invoke();
        foreach (var l in _sourceLines)
        {
            var p = l.ToParagraph(currentFormat);
            if (string.IsNullOrEmpty(p.Extra))
            {
                p.Extra = !string.IsNullOrEmpty(l.Extra) ? l.Extra : l.Style;
            }
            if (string.IsNullOrEmpty(p.Style))
            {
                p.Style = !string.IsNullOrEmpty(l.Style) ? l.Style : l.Extra;
            }
            sub.Paragraphs.Add(p);
        }

        _isApplyingMergedToGrid = true;
        _hasAppliedMergedToGrid = false;
        try
        {
            RequestApplySubtitleToMainGrid?.Invoke(sub, false);
            ShowToast(ContinuousProseStrings.RestoredOriginalGridSuccess(_sourceLines.Count));
            DebounceRebuild(50);
        }
        finally
        {
            _isApplyingMergedToGrid = false;
        }
    }

    [RelayCommand]
    public void SaveSnapshot()
    {
        var source = (SubtitlesSource != null && SubtitlesSource.Count > 0)
            ? SubtitlesSource
            : (IEnumerable<SubtitleLineViewModel>)_sourceLines;

        if (!source.Any())
        {
            ShowToast(ContinuousProseStrings.SnapshotEmpty);
            return;
        }

        var linesToSave = new List<SubtitleLineViewModel>();
        foreach (var l in source)
        {
            linesToSave.Add(new SubtitleLineViewModel(l, false));
        }

        var now = DateTime.Now;
        var snap = new ProseSubtitleSnapshot
        {
            CreatedTime = now,
            DisplayName = ProseSubtitleSnapshot.FormatSnapshotName(Snapshots.Count + 1, now),
            Lines = linesToSave,
            Header = GetCurrentSubtitleHeader?.Invoke(),
            Format = GetCurrentSubtitleFormat?.Invoke(),
        };

        Snapshots.Add(snap);
        SelectedSnapshot = snap;
        ShowToast(ContinuousProseStrings.SnapshotSaved(snap.DisplayName));
    }

    [RelayCommand]
    public void LoadSnapshot()
    {
        if (SelectedSnapshot == null)
        {
            ShowToast(ContinuousProseStrings.NoSnapshotSelected);
            return;
        }

        if (SelectedSnapshot.Lines.Count == 0)
        {
            ShowToast(ContinuousProseStrings.SnapshotEmpty);
            return;
        }

        _sourceLines.Clear();
        foreach (var l in SelectedSnapshot.Lines)
        {
            _sourceLines.Add(new SubtitleLineViewModel(l, false));
        }

        var sub = new Subtitle();
        var header = !string.IsNullOrWhiteSpace(SelectedSnapshot.Header)
            ? SelectedSnapshot.Header
            : GetCurrentSubtitleHeader?.Invoke();

        if (!string.IsNullOrWhiteSpace(header))
        {
            sub.Header = header;
        }
        else if (IsAssFormat?.Invoke() == true)
        {
            sub.Header = AdvancedSubStationAlpha.DefaultHeader;
        }

        var format = SelectedSnapshot.Format ?? GetCurrentSubtitleFormat?.Invoke();
        foreach (var l in _sourceLines)
        {
            var p = l.ToParagraph(format);
            if (string.IsNullOrEmpty(p.Extra))
            {
                p.Extra = !string.IsNullOrEmpty(l.Extra) ? l.Extra : l.Style;
            }
            if (string.IsNullOrEmpty(p.Style))
            {
                p.Style = !string.IsNullOrEmpty(l.Style) ? l.Style : l.Extra;
            }
            sub.Paragraphs.Add(p);
        }

        _isApplyingMergedToGrid = true;
        _hasAppliedMergedToGrid = false;
        try
        {
            RequestApplySubtitleToMainGrid?.Invoke(sub, false);
            ShowToast(ContinuousProseStrings.SnapshotLoaded(SelectedSnapshot.DisplayName));
            DebounceRebuild(50);
        }
        finally
        {
            _isApplyingMergedToGrid = false;
        }
    }

    [RelayCommand]
    public void DeleteSnapshot()
    {
        if (SelectedSnapshot == null)
        {
            ShowToast(ContinuousProseStrings.NoSnapshotSelected);
            return;
        }

        int oldIndex = Snapshots.IndexOf(SelectedSnapshot);
        Snapshots.Remove(SelectedSnapshot);

        for (int i = 0; i < Snapshots.Count; i++)
        {
            Snapshots[i].DisplayName = ProseSubtitleSnapshot.FormatSnapshotName(i + 1, Snapshots[i].CreatedTime);
        }

        if (Snapshots.Count > 0)
        {
            int newIndex = Math.Clamp(oldIndex, 0, Snapshots.Count - 1);
            SelectedSnapshot = Snapshots[newIndex];
        }
        else
        {
            SelectedSnapshot = null;
        }

        ShowToast(ContinuousProseStrings.SnapshotDeleted);
    }

    public void ToggleManualLineBreak(ProseWordToken? token)
    {
        if (token == null || token.Line == null)
        {
            return;
        }

        var line = token.Line;
        var text = line.Text ?? string.Empty;
        bool isAss = (IsAssFormat?.Invoke() ?? false) || text.Contains("{\\") || text.Contains(@"\N");

        if (token.IsManualBreak || text.Contains("{**}"))
        {
            // Gỡ ngắt dòng và comment {**}
            text = text.Replace(@"\N{**}", string.Empty)
                       .Replace(@"\n{**}", string.Empty)
                       .Replace("\r\n{**}", string.Empty)
                       .Replace("\n{**}", string.Empty)
                       .Replace("{**}", string.Empty);
            line.Text = text;
            token.IsManualBreak = false;
            ShowToast(ContinuousProseStrings.RemovedManualBreak(line.Number));
        }
        else
        {
            // Thêm ngắt dòng với marker {**}
            string breakTag = isAss ? @"\N{**}" : Environment.NewLine + "{**}";

            int idx = text.IndexOf(token.CleanWord, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int insertPos = idx + token.CleanWord.Length;
                text = text.Insert(insertPos, breakTag);
            }
            else
            {
                text += breakTag;
            }

            line.Text = text;
            token.IsManualBreak = true;
            ShowToast(ContinuousProseStrings.AddedManualBreak(line.Number));
        }

        DebounceRebuild(50);
    }

    [RelayCommand]
    public void RestoreManualLineBreaks()
    {
        var targetList = _sourceLines.Count > 0 ? _sourceLines : (SubtitlesSource != null ? SubtitlesSource.ToList() : new List<SubtitleLineViewModel>());
        if (targetList.Count == 0)
        {
            ShowToast(ContinuousProseStrings.NoBreaksToRestore);
            return;
        }

        int count = 0;
        foreach (var line in targetList)
        {
            if (string.IsNullOrEmpty(line.Text)) continue;
            if (line.Text.Contains("{**}"))
            {
                count++;
                var text = line.Text;
                text = text.Replace(@"\N{**}", " ")
                           .Replace(@"\n{**}", " ")
                           .Replace("\r\n{**}", " ")
                           .Replace("\n{**}", " ")
                           .Replace("{**}", string.Empty);
                while (text.Contains("  "))
                {
                    text = text.Replace("  ", " ");
                }
                line.Text = text.Trim();
            }
        }

        if (count > 0)
        {
            ShowToast(ContinuousProseStrings.RestoredBreaksSuccess(count));
            DebounceRebuild(50);
        }
        else
        {
            ShowToast(ContinuousProseStrings.NoBreaksToRestore);
        }
    }

    public void SelectToken(ProseWordToken token, bool isFromMainWindow, bool isDoubleClick = false)
    {
        if (token == null)
        {
            return;
        }

        // Reset previous token style
        if (SelectedToken != null && SelectedToken.ViewControl != null && SelectedToken.TextBlockControl != null)
        {
            SelectedToken.ViewControl.Background = SelectedToken.IsManualBreak ? new SolidColorBrush(Color.Parse("#1A3A4A")) : Brushes.Transparent;
            SelectedToken.ViewControl.BorderBrush = SelectedToken.IsManualBreak ? new SolidColorBrush(Color.Parse("#00E5FF")) : Brushes.Transparent;
            SelectedToken.TextBlockControl.Foreground = TextNormalBrush;
            SelectedToken.TextBlockControl.FontWeight = FontWeight.Normal;
        }

        SelectedToken = token;

        // Apply new token highlight
        if (token.ViewControl != null && token.TextBlockControl != null)
        {
            token.ViewControl.Background = SelectedBackgroundBrush;
            token.ViewControl.BorderBrush = SelectedBorderBrush;
            token.TextBlockControl.Foreground = TextWhiteBrush;
            token.TextBlockControl.FontWeight = FontWeight.Bold;

            if (AutoScrollFollow || isFromMainWindow)
            {
                // Ensure paragraph card and word control are scrolled into view with 2 lines lookahead
                if (RequestScrollTokenIntoView != null)
                {
                    RequestScrollTokenIntoView(token, isFromMainWindow);
                }
                else
                {
                    token.Paragraph?.CardControl?.BringIntoView();
                    token.ViewControl?.BringIntoView();
                }
            }
        }
        else if (token.Paragraph?.CardControl != null && (AutoScrollFollow || isFromMainWindow))
        {
            if (RequestScrollTokenIntoView != null)
            {
                RequestScrollTokenIntoView(token, isFromMainWindow);
            }
            else
            {
                token.Paragraph.CardControl.BringIntoView();
            }
        }

        SelectedInfoText = ContinuousProseStrings.SelectedInfo(token.Line.Number, token.OriginalStartTime, token.OriginalEndTime, token.CleanWord);

        if (!isFromMainWindow)
        {
            RequestJumpToLine?.Invoke(token.Line, isDoubleClick);
        }
    }

    public void HighlightAndScrollToLine(SubtitleLineViewModel line)
    {
        if (line == null || AllTokens.Count == 0)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            // 1. Kiểm tra nếu SelectedToken đang trỏ tới dòng hoặc thời gian trùng khớp
            if (SelectedToken != null)
            {
                if (ReferenceEquals(SelectedToken.Line, line))
                {
                    return;
                }

                // Nếu token đang chọn đã nằm trong khoảng thời gian của line thì không cần nhảy lại
                if (SelectedToken.OriginalStartTime >= line.StartTime && SelectedToken.OriginalStartTime < line.EndTime)
                {
                    return;
                }
            }

            // 2. Tìm token khớp tham chiếu đối tượng (trước khi merge)
            var token = AllTokens.FirstOrDefault(t => ReferenceEquals(t.Line, line));

            // 3. Nếu không cùng tham chiếu (ví dụ sau khi apply merge to grid):
            // Bắt buộc tìm theo THỜI GIAN (StartTime / EndTime) của line
            if (token == null)
            {
                // Ưu tiên 3a: Tìm token đầu tiên nằm trong khoảng thời gian của line [line.StartTime, line.EndTime] (cho phép dung sai 30ms)
                token = AllTokens.FirstOrDefault(t => 
                    (t.OriginalStartTime >= line.StartTime - TimeSpan.FromMilliseconds(30) && t.OriginalStartTime < line.EndTime)
                    || (t.OriginalStartTime <= line.StartTime && t.OriginalEndTime > line.StartTime));

                // Ưu tiên 3b: Tìm token có thời gian bắt đầu gần nhất với line.StartTime
                token ??= AllTokens.MinBy(t => Math.Abs((t.OriginalStartTime - line.StartTime).TotalMilliseconds));
            }

            if (token != null)
            {
                SelectToken(token, isFromMainWindow: true);
                SelectedInfoText = ContinuousProseStrings.SelectedInfo(line.Number, token.OriginalStartTime, token.OriginalEndTime, token.CleanWord);
            }
        }, DispatcherPriority.Normal);
    }

    [RelayCommand]
    public void SearchNext()
    {
        if (string.IsNullOrWhiteSpace(SearchText) || AllTokens.Count == 0)
        {
            return;
        }

        int startIndex = SelectedToken != null ? AllTokens.IndexOf(SelectedToken) + 1 : 0;
        if (startIndex >= AllTokens.Count)
        {
            startIndex = 0;
        }

        var query = SearchText.Trim();
        var match = AllTokens.Skip(startIndex).FirstOrDefault(t => t.CleanWord.Contains(query, StringComparison.OrdinalIgnoreCase))
                    ?? AllTokens.Take(startIndex).FirstOrDefault(t => t.CleanWord.Contains(query, StringComparison.OrdinalIgnoreCase));

        if (match != null)
        {
            SelectToken(match, isFromMainWindow: false);
            if (RequestScrollTokenIntoView != null)
            {
                RequestScrollTokenIntoView(match, true);
            }
            else
            {
                match.Paragraph?.CardControl?.BringIntoView();
                match.ViewControl?.BringIntoView();
            }
            StatusText = ContinuousProseStrings.WordFound(query, match.Line.Number);
        }
        else
        {
            StatusText = ContinuousProseStrings.WordNotFound(query);
            OnToastMessage?.Invoke(ContinuousProseStrings.WordNotFound(query));
        }
    }

    [RelayCommand]
    public async Task CopyAllProseText()
    {
        if (Paragraphs.Count == 0)
        {
            return;
        }

        var sb = new StringBuilder();
        foreach (var p in Paragraphs)
        {
            sb.AppendLine(p.FormattedText);
        }

        var text = sb.ToString();
        if (Window != null)
        {
            await ClipboardHelper.SetTextAsync(Window, text);
            OnToastMessage?.Invoke(ContinuousProseStrings.CopiedToClipboard);
            StatusText = ContinuousProseStrings.CopiedToClipboard;
        }
    }

    public void ShowToast(string message)
    {
        OnToastMessage?.Invoke(message);
        StatusText = message;
    }

    public List<KaraokeSentenceItem> GetKaraokeSentenceItems()
    {
        var items = new List<KaraokeSentenceItem>();
        int idx = 1;
        foreach (var p in Paragraphs)
        {
            if (p.Tokens.Count == 0)
            {
                continue;
            }

            var text = string.Join(" ", p.Tokens.Select(t => t.CleanWord));
            TimeSpan start = p.StartTime;
            TimeSpan end = p.EndTime;

            foreach (var t in p.Tokens)
            {
                if (t.OriginalEndTime > end)
                {
                    end = t.OriginalEndTime;
                }
            }

            if (end <= start)
            {
                end = start.Add(TimeSpan.FromSeconds(Math.Max(1.0, p.Tokens.Count * 0.4)));
            }

            items.Add(new KaraokeSentenceItem
            {
                Index = idx++,
                StartTime = start,
                EndTime = end,
                PlainText = text,
                WordCount = p.Tokens.Count,
                Tokens = new List<ProseWordToken>(p.Tokens),
            });
        }
        return items;
    }

    public static List<KaraokeEffectStyle> GetAvailableKaraokeEffects()
    {
        return new List<KaraokeEffectStyle>
        {
            new()
            {
                Index = 0,
                DisplayName = ContinuousProseStrings.Tag0_WavePop,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.WavePop,
            },
            new()
            {
                Index = 1,
                DisplayName = ContinuousProseStrings.Tag1_WaveJump,
                TagPrefix = @"\k",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.WaveJump,
            },
            new()
            {
                Index = 2,
                DisplayName = ContinuousProseStrings.Tag2_HeartbeatPulse,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.HeartbeatPulse,
            },
            new()
            {
                Index = 3,
                DisplayName = ContinuousProseStrings.Tag3_MechanicalPress,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.MechanicalPress,
            },
            new()
            {
                Index = 4,
                DisplayName = ContinuousProseStrings.Tag4_FlipUp3D,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.FlipUp3D,
            },
            new()
            {
                Index = 5,
                DisplayName = ContinuousProseStrings.Tag5_ColumnSpin3D,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.ColumnSpin3D,
            },
            new()
            {
                Index = 6,
                DisplayName = ContinuousProseStrings.Tag6_PendulumSwing,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.PendulumSwing,
            },
            new()
            {
                Index = 7,
                DisplayName = ContinuousProseStrings.Tag7_WindShear,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.WindShear,
            },
            new()
            {
                Index = 8,
                DisplayName = ContinuousProseStrings.Tag8_KerningBreathe,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.KerningBreathe,
            },
            new()
            {
                Index = 9,
                DisplayName = ContinuousProseStrings.Tag9_ItalicSurge,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.ItalicSurge,
            },
            new()
            {
                Index = 10,
                DisplayName = ContinuousProseStrings.Tag10_DropShadow3D,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.DropShadow3D,
            },
            new()
            {
                Index = 11,
                DisplayName = ContinuousProseStrings.Tag11_BorderShockwave,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.BorderShockwave,
            },
            new()
            {
                Index = 12,
                DisplayName = ContinuousProseStrings.Tag12_SoftGlowBloom,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.SoftGlowBloom,
            },
            new()
            {
                Index = 13,
                DisplayName = ContinuousProseStrings.Tag13_GhostingReveal,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.GhostingReveal,
            },
            new()
            {
                Index = 14,
                DisplayName = ContinuousProseStrings.Tag14_BoomDropSettle,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.BoomDropSettle,
            },
            new()
            {
                Index = 15,
                DisplayName = ContinuousProseStrings.Tag15_GlitchJitter,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.GlitchJitter,
            },
            new()
            {
                Index = 16,
                DisplayName = ContinuousProseStrings.Tag16_RippleWave,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.RippleWave,
            },
            new()
            {
                Index = 17,
                DisplayName = ContinuousProseStrings.Tag17_VerticalElevator,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.VerticalElevator,
            },
            new()
            {
                Index = 18,
                DisplayName = ContinuousProseStrings.Tag18_CinemaSlowRise,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.CinemaSlowRise,
            },
            new()
            {
                Index = 19,
                DisplayName = ContinuousProseStrings.Tag19_KfSmooth,
                TagPrefix = @"\kf",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.None,
            },
            new()
            {
                Index = 20,
                DisplayName = ContinuousProseStrings.Tag20_KJump,
                TagPrefix = @"\k",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.None,
            },
            new()
            {
                Index = 21,
                DisplayName = ContinuousProseStrings.Tag21_KProg,
                TagPrefix = @"\K",
                LinePrefixTags = string.Empty,
                Animation = KaraokeAnimationType.None,
            },
        };
    }

    public List<KaraokeSentenceResult> GenerateKaraokeSentences(
        KaraokeEffectStyle? defaultEffect = null, 
        bool fillGaps = true, 
        IReadOnlyList<KaraokeSentenceItem>? customItems = null)
    {
        defaultEffect ??= GetAvailableKaraokeEffects()[0];
        var results = new List<KaraokeSentenceResult>();

        var items = customItems ?? (IReadOnlyList<KaraokeSentenceItem>)GetKaraokeSentenceItems();
        if (items.Count == 0)
        {
            return results;
        }

        foreach (var item in items)
        {
            var tokens = item.Tokens;
            if (tokens.Count == 0)
            {
                continue;
            }

            var effect = item.CustomEffect ?? defaultEffect;

            var sb = new StringBuilder();
            var plainSb = new StringBuilder();
            var startTime = item.StartTime;
            var endTime = item.EndTime;

            foreach (var t in tokens)
            {
                if (t.OriginalEndTime > endTime)
                {
                    endTime = t.OriginalEndTime;
                }
            }

            if (endTime <= startTime)
            {
                endTime = startTime.Add(TimeSpan.FromSeconds(Math.Max(1.0, tokens.Count * 0.4)));
            }

            if (!string.IsNullOrEmpty(effect.LinePrefixTags))
            {
                sb.Append(effect.LinePrefixTags);
            }

            for (int i = 0; i < tokens.Count; i++)
            {
                var cur = tokens[i];
                var word = cur.CleanWord;
                // Escape curly braces so ASS override tags don't break
                word = word.Replace("{", "(").Replace("}", ")");

                var wordStart = cur.OriginalStartTime;
                var wordEnd = cur.OriginalEndTime;

                double naturalMs = (wordEnd - wordStart).TotalMilliseconds;
                if (naturalMs <= 0)
                {
                    naturalMs = 100;
                }

                double durationMs;
                if (fillGaps && i < tokens.Count - 1)
                {
                    var nextStart = tokens[i + 1].OriginalStartTime;
                    double msToNext = (nextStart - wordStart).TotalMilliseconds;
                    if (msToNext > 0 && msToNext <= 3000)
                    {
                        durationMs = msToNext;
                    }
                    else
                    {
                        durationMs = naturalMs;
                    }
                }
                else
                {
                    durationMs = naturalMs;
                }

                int centiseconds = (int)Math.Round(durationMs / 10.0);
                if (centiseconds < 1)
                {
                    centiseconds = 1;
                }

                int wordStartMs = (int)Math.Max(0, Math.Round((wordStart - startTime).TotalMilliseconds));
                int wordDurMs = (int)Math.Round(durationMs);
                int wordEndMs = wordStartMs + wordDurMs;
                int midMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.45));

                string wordTag;
                switch (effect.Animation)
                {
                    case KaraokeAnimationType.WavePop:
                        wordTag = $"{{\\fscx100\\fscy100\\t({wordStartMs},{midMs},\\fscx125\\fscy125)\\t({midMs},{wordEndMs},\\fscx100\\fscy100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.WaveJump:
                        wordTag = $"{{\\fscx100\\fscy100\\t({wordStartMs},{midMs},\\fscx125\\fscy125)\\t({midMs},{wordEndMs},\\fscx100\\fscy100)\\k{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.HeartbeatPulse:
                        int p1 = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.25));
                        int p2 = wordStartMs + Math.Max(2, (int)(wordDurMs * 0.50));
                        int p3 = wordStartMs + Math.Max(3, (int)(wordDurMs * 0.75));
                        wordTag = $"{{\\fsc100\\t({wordStartMs},{p1},\\fsc115)\\t({p1},{p2},\\fsc100)\\t({p2},{p3},\\fsc120)\\t({p3},{wordEndMs},\\fsc100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.MechanicalPress:
                        int pressMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.35));
                        wordTag = $"{{\\fsc100\\t({wordStartMs},{pressMs},\\fsc92)\\t({pressMs},{wordEndMs},\\fsc100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.FlipUp3D:
                        int flipMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.6));
                        wordTag = $"{{\\frx-60\\t({wordStartMs},{flipMs},\\frx0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.ColumnSpin3D:
                        int spinMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.55));
                        wordTag = $"{{\\fry75\\t({wordStartMs},{spinMs},\\fry0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.PendulumSwing:
                        int sw1 = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.45));
                        wordTag = $"{{\\frz0\\t({wordStartMs},{sw1},\\frz-6)\\t({sw1},{wordEndMs},\\frz0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.WindShear:
                        int shearMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.45));
                        wordTag = $"{{\\fax0\\t({wordStartMs},{shearMs},\\fax-0.35)\\t({shearMs},{wordEndMs},\\fax0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.KerningBreathe:
                        int brMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.5));
                        wordTag = $"{{\\fsp0\\t({wordStartMs},{brMs},\\fsp6)\\t({brMs},{wordEndMs},\\fsp0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.ItalicSurge:
                        wordTag = $"{{\\t({wordStartMs},{wordStartMs + 10},\\i1)\\t({wordEndMs},{wordEndMs + 10},\\i0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.DropShadow3D:
                        int shMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.5));
                        wordTag = $"{{\\xshad1\\yshad1\\t({wordStartMs},{shMs},\\xshad5\\yshad5)\\t({shMs},{wordEndMs},\\xshad1\\yshad1){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.BorderShockwave:
                        int shockMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.3));
                        wordTag = $"{{\\bord1.5\\t({wordStartMs},{shockMs},\\bord5)\\t({shockMs},{wordEndMs},\\bord1.5){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.SoftGlowBloom:
                        int glowMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.5));
                        wordTag = $"{{\\blur0\\t({wordStartMs},{glowMs},\\blur6)\\t({glowMs},{wordEndMs},\\blur0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.GhostingReveal:
                        int revMs = wordStartMs + Math.Min(60, Math.Max(1, (int)(wordDurMs * 0.2)));
                        wordTag = $"{{\\alpha&H70&\\t({wordStartMs},{revMs},\\alpha&H00&){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.BoomDropSettle:
                        int boomMs = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.4));
                        wordTag = $"{{\\fsc150\\t({wordStartMs},{boomMs},\\fsc100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.GlitchJitter:
                        int g1 = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.15));
                        int g2 = wordStartMs + Math.Max(2, (int)(wordDurMs * 0.35));
                        int g3 = wordStartMs + Math.Max(3, (int)(wordDurMs * 0.55));
                        wordTag = $"{{\\t({wordStartMs},{g1},\\frz6)\\t({g1},{g2},\\frz-5)\\t({g2},{g3},\\frz0){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.RippleWave:
                        int ripMid = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.5));
                        wordTag = $"{{\\fsc100\\t({wordStartMs},{ripMid},\\fsc130)\\t({ripMid},{wordEndMs},\\fsc100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.VerticalElevator:
                        int eleMid = wordStartMs + Math.Max(1, (int)(wordDurMs * 0.5));
                        wordTag = $"{{\\fscy100\\t({wordStartMs},{eleMid},\\fscy145)\\t({eleMid},{wordEndMs},\\fscy100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    case KaraokeAnimationType.CinemaSlowRise:
                        wordTag = $"{{\\blur2\\fscx108\\t({wordStartMs},{wordEndMs},\\blur0\\fscx100){effect.TagPrefix}{centiseconds}}}";
                        break;
                    default:
                        wordTag = $"{{{effect.TagPrefix}{centiseconds}}}";
                        break;
                }

                sb.Append(wordTag).Append(word);
                plainSb.Append(word);

                if (i < tokens.Count - 1)
                {
                    sb.Append(' ');
                    plainSb.Append(' ');
                }
            }

            if (tokens.Count > 0)
            {
                var lastToken = tokens[^1];
                double lastDurMs = (lastToken.OriginalEndTime - lastToken.OriginalStartTime).TotalMilliseconds;
                if (lastDurMs <= 0) lastDurMs = 100;
                var lastEnd = lastToken.OriginalStartTime.Add(TimeSpan.FromMilliseconds(lastDurMs));
                if (lastEnd > endTime)
                {
                    endTime = lastEnd;
                }
            }

            item.StartTime = startTime;
            item.EndTime = endTime;

            results.Add(new KaraokeSentenceResult
            {
                Index = item.Index,
                StartTime = startTime,
                EndTime = endTime,
                KaraokeText = sb.ToString(),
                PlainText = plainSb.ToString(),
                WordCount = tokens.Count,
                SourceLine = tokens.Count > 0 ? tokens[0].Line : null,
            });
        }

        return results;
    }

    public void ApplyKaraokeToGrid(
        KaraokeEffectStyle? defaultEffect = null, 
        bool fillGaps = true, 
        bool ensureStyle = true,
        IReadOnlyList<KaraokeSentenceItem>? customItems = null)
    {
        defaultEffect ??= GetAvailableKaraokeEffects()[0];
        var sentences = GenerateKaraokeSentences(defaultEffect, fillGaps, customItems);
        if (sentences.Count == 0)
        {
            ShowToast(ContinuousProseStrings.NoParagraphsToConvert);
            return;
        }

        var sub = new Subtitle();
        string header = GetCurrentSubtitleHeader?.Invoke() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(header))
        {
            header = AdvancedSubStationAlpha.DefaultHeader;
        }

        if (ensureStyle)
        {
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
            var defStyle = styles.FirstOrDefault(s => s.Name.Equals("Default", StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
            if (defStyle != null)
            {
                // In ASS: If Secondary matches Primary, wipe is invisible. Ensure contrasting Secondary if needed.
                if (defStyle.Secondary == defStyle.Primary || defStyle.Secondary == SKColors.Empty)
                {
                    defStyle.Secondary = new SKColor(170, 170, 170); // Light gray before singing
                }
            }
            header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(header, styles);
        }
        sub.Header = header;

        foreach (var s in sentences)
        {
            var p = new Paragraph(s.KaraokeText, s.StartTime.TotalMilliseconds, s.EndTime.TotalMilliseconds);
            if (s.SourceLine != null)
            {
                var styleName = !string.IsNullOrWhiteSpace(s.SourceLine.Extra) ? s.SourceLine.Extra : s.SourceLine.Style;
                p.Extra = styleName;
                p.Style = styleName;
                p.Actor = s.SourceLine.Actor;
                p.Layer = s.SourceLine.Layer;
                p.MarginL = s.SourceLine.MarginL;
                p.MarginR = s.SourceLine.MarginR;
                p.MarginV = s.SourceLine.MarginV;
                p.Effect = s.SourceLine.Effect;
            }
            sub.Paragraphs.Add(p);
        }

        _isApplyingMergedToGrid = true;
        _hasAppliedMergedToGrid = true;
        try
        {
            RequestApplySubtitleToMainGrid?.Invoke(sub, true);
        }
        finally
        {
            _isApplyingMergedToGrid = false;
        }
    }

    public string GenerateFullAssContent(
        KaraokeEffectStyle? defaultEffect = null, 
        bool fillGaps = true, 
        bool ensureStyle = true,
        IReadOnlyList<KaraokeSentenceItem>? customItems = null)
    {
        defaultEffect ??= GetAvailableKaraokeEffects()[0];
        var sentences = GenerateKaraokeSentences(defaultEffect, fillGaps, customItems);
        var sub = new Subtitle();
        string header = GetCurrentSubtitleHeader?.Invoke() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(header))
        {
            header = AdvancedSubStationAlpha.DefaultHeader;
        }

        if (ensureStyle)
        {
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
            var defStyle = styles.FirstOrDefault(s => s.Name.Equals("Default", StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
            if (defStyle != null)
            {
                if (defStyle.Secondary == defStyle.Primary || defStyle.Secondary == SKColors.Empty)
                {
                    defStyle.Secondary = new SKColor(170, 170, 170);
                }
            }
            header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(header, styles);
        }
        sub.Header = header;

        foreach (var s in sentences)
        {
            var p = new Paragraph(s.KaraokeText, s.StartTime.TotalMilliseconds, s.EndTime.TotalMilliseconds);
            if (s.SourceLine != null)
            {
                var styleName = !string.IsNullOrWhiteSpace(s.SourceLine.Extra) ? s.SourceLine.Extra : s.SourceLine.Style;
                p.Extra = styleName;
                p.Style = styleName;
                p.Actor = s.SourceLine.Actor;
                p.Layer = s.SourceLine.Layer;
                p.MarginL = s.SourceLine.MarginL;
                p.MarginR = s.SourceLine.MarginR;
                p.MarginV = s.SourceLine.MarginV;
                p.Effect = s.SourceLine.Effect;
            }
            sub.Paragraphs.Add(p);
        }

        var assFormat = new AdvancedSubStationAlpha();
        return assFormat.ToText(sub, "Continuous Prose Karaoke");
    }

    public async Task CopyKaraokeSentencesAsync(
        KaraokeEffectStyle? defaultEffect = null, 
        bool fillGaps = true, 
        bool ensureStyle = true, 
        Window? parentWindow = null,
        IReadOnlyList<KaraokeSentenceItem>? customItems = null)
    {
        var targetWindow = parentWindow ?? Window;
        if (targetWindow == null)
        {
            return;
        }

        var assContent = GenerateFullAssContent(defaultEffect, fillGaps, ensureStyle, customItems);
        await ClipboardHelper.SetTextAsync(targetWindow, assContent);
        ShowToast(ContinuousProseStrings.CopiedToClipboard);
    }
}
