using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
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
    public bool EndsWithPunctuationBreak { get; set; }
    public Border? ViewControl { get; set; }
    public TextBlock? TextBlockControl { get; set; }
    public ProseParagraph? Paragraph { get; set; }

    public ProseWordToken(SubtitleLineViewModel line, int lineIndex, string word, string cleanWord)
    {
        Line = line;
        LineIndex = lineIndex;
        Word = word;
        CleanWord = cleanWord;
    }
}

public class ProseParagraph
{
    public int ParagraphIndex { get; set; }
    public List<ProseWordToken> Tokens { get; } = new();
    public TimeSpan StartTime => Tokens.Count > 0 ? Tokens[0].Line.StartTime : TimeSpan.Zero;
    public TimeSpan EndTime => Tokens.Count > 0 ? Tokens[^1].Line.EndTime : TimeSpan.Zero;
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
}

public class KaraokeEffectStyle
{
    public int Index { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string TagPrefix { get; set; } = @"\kf";
    public string LinePrefixTags { get; set; } = string.Empty;
    public SKColor PrimaryColor { get; set; } = SKColors.Yellow;
    public SKColor SecondaryColor { get; set; } = new SKColor(160, 160, 160);
    public SKColor OutlineColor { get; set; } = SKColors.Black;
    public decimal OutlineWidth { get; set; } = 2m;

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
    public Action<SubtitleLineViewModel>? RequestJumpToLine { get; set; }
    public Action<Subtitle>? RequestApplySubtitleToMainGrid { get; set; }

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

    public void Initialize(ObservableCollection<SubtitleLineViewModel> subtitles, Action<SubtitleLineViewModel> requestJumpToLine)
    {
        if (SubtitlesSource != null)
        {
            SubtitlesSource.CollectionChanged -= OnSubtitlesCollectionChanged;
            UnsubscribeAllLines();
        }

        SubtitlesSource = subtitles;
        RequestJumpToLine = requestJumpToLine;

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

        DebounceRebuild(150);
    }

    private void OnLinePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SubtitleLineViewModel.Text))
        {
            if (sender is SubtitleLineViewModel line)
            {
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
            bool breakChanged = false;
            for (int i = 0; i < words.Length; i++)
            {
                var token = tokensOfLine[i];
                var word = words[i];
                token.Word = word;
                token.CleanWord = word.Trim();

                if (token.TextBlockControl != null)
                {
                    token.TextBlockControl.Text = word;
                }

                bool shouldBreak = ShouldBreakAfter(word);
                if (token.EndsWithPunctuationBreak != shouldBreak)
                {
                    breakChanged = true;
                }
            }

            if (SelectedToken != null && ReferenceEquals(SelectedToken.Line, line))
            {
                SelectedInfoText = ContinuousProseStrings.SelectedInfo(line.Number, line.StartTime, line.EndTime, SelectedToken.CleanWord);
            }

            if (breakChanged)
            {
                DebounceRebuild(250);
            }
        }
        else
        {
            // Word count changed: rebuild paragraphs
            DebounceRebuild(250);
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

            if (SubtitlesSource == null || SubtitlesSource.Count == 0)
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

            for (int i = 0; i < SubtitlesSource.Count; i++)
            {
                var line = SubtitlesSource[i];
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

                    // Effective character count
                    string cleanNoPunct = cleanWord.Trim(',', '.', '!', '?', ';', ':', '…', '\"', '\'', '(', ')', '[', ']', '{', '}', '-', '~', '“', '”', '‘', '’');
                    int tokenEffectiveLen = ignorePunct && cleanNoPunct.Length > 0 ? cleanNoPunct.Length : word.Length;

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

                    // 3. Auto split sentence on punctuation
                    bool punctBreak = ShouldBreakAfter(word);
                    if (punctBreak)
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
                    bool hasHardPunct = IsSentenceEndPunctuation(lastToken.Word);
                    double pauseMs = (next.Tokens[0].Line.StartTime - lastToken.Line.EndTime).TotalMilliseconds;
                    bool exceedGap = autoSplitGap > 0 && pauseMs >= autoSplitGap;

                    int mergedWords = cur.Tokens.Count + next.Tokens.Count;
                    int mergedChars = cur.FormattedText.Length + 1 + next.FormattedText.Length;
                    bool canMergeChars = maxChars <= 0 || mergedChars <= maxChars;
                    bool canMergeWords = maxWords <= 0 || mergedWords <= maxWords;

                    if (!hasHardPunct && !exceedGap && canMergeChars && canMergeWords)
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
        sub.Header = AdvancedSubStationAlpha.DefaultHeader;

        foreach (var p in Paragraphs)
        {
            if (p.Tokens.Count == 0) continue;
            var text = p.FormattedText;
            var pItem = new Paragraph(text, p.StartTime.TotalMilliseconds, p.EndTime.TotalMilliseconds);
            sub.Paragraphs.Add(pItem);
        }

        RequestApplySubtitleToMainGrid?.Invoke(sub);
        ShowToast(ContinuousProseStrings.AppliedMergedSuccess(sub.Paragraphs.Count));
    }

    public void SelectToken(ProseWordToken token, bool isFromMainWindow)
    {
        if (token == null)
        {
            return;
        }

        // Reset previous token style
        if (SelectedToken != null && SelectedToken.ViewControl != null && SelectedToken.TextBlockControl != null)
        {
            SelectedToken.ViewControl.Background = Brushes.Transparent;
            SelectedToken.ViewControl.BorderBrush = Brushes.Transparent;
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
                // Ensure paragraph card and word control are scrolled into view
                token.Paragraph?.CardControl?.BringIntoView();
                token.ViewControl?.BringIntoView();
            }
        }
        else if (token.Paragraph?.CardControl != null && (AutoScrollFollow || isFromMainWindow))
        {
            token.Paragraph.CardControl.BringIntoView();
        }

        SelectedInfoText = ContinuousProseStrings.SelectedInfo(token.Line.Number, token.Line.StartTime, token.Line.EndTime, token.CleanWord);

        if (!isFromMainWindow)
        {
            RequestJumpToLine?.Invoke(token.Line);
        }
    }

    public void HighlightAndScrollToLine(SubtitleLineViewModel line)
    {
        if (line == null || AllTokens.Count == 0)
        {
            return;
        }

        if (SelectedToken != null && ReferenceEquals(SelectedToken.Line, line))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            var token = AllTokens.FirstOrDefault(t => ReferenceEquals(t.Line, line) || t.Line.Number == line.Number || (SubtitlesSource != null && t.LineIndex == SubtitlesSource.IndexOf(line)));
            if (token != null)
            {
                SelectToken(token, isFromMainWindow: true);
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
            match.Paragraph?.CardControl?.BringIntoView();
            match.ViewControl?.BringIntoView();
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

    public static List<KaraokeEffectStyle> GetAvailableKaraokeEffects()
    {
        return new List<KaraokeEffectStyle>
        {
            new()
            {
                Index = 0,
                DisplayName = ContinuousProseStrings.Tag0_KfGold,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&H00D7FF&\2c&HA0A0A0&\3c&H000000&\bord2}",
                PrimaryColor = new SKColor(255, 215, 0),
                SecondaryColor = new SKColor(160, 160, 160),
                OutlineColor = SKColors.Black,
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 1,
                DisplayName = ContinuousProseStrings.Tag1_KClassic,
                TagPrefix = @"\k",
                LinePrefixTags = @"{\1c&H00D7FF&\2c&HA0A0A0&\3c&H000000&\bord2}",
                PrimaryColor = new SKColor(255, 215, 0),
                SecondaryColor = new SKColor(160, 160, 160),
                OutlineColor = SKColors.Black,
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 2,
                DisplayName = ContinuousProseStrings.Tag2_KfCyanGlow,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&HFFFF00&\2c&H666666&\3c&HFFCC00&\blur3\bord2}",
                PrimaryColor = new SKColor(0, 255, 255),
                SecondaryColor = new SKColor(102, 102, 102),
                OutlineColor = new SKColor(0, 204, 255),
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 3,
                DisplayName = ContinuousProseStrings.Tag3_KfHotPink,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&H852AFF&\2c&H777777&\3c&H220022&\bord2}",
                PrimaryColor = new SKColor(255, 42, 133),
                SecondaryColor = new SKColor(119, 119, 119),
                OutlineColor = new SKColor(34, 0, 34),
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 4,
                DisplayName = ContinuousProseStrings.Tag4_KfElectricLime,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&H14FF39&\2c&H555555&\3c&H003300&\blur1\bord2}",
                PrimaryColor = new SKColor(57, 255, 20),
                SecondaryColor = new SKColor(85, 85, 85),
                OutlineColor = new SKColor(0, 51, 0),
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 5,
                DisplayName = ContinuousProseStrings.Tag5_KfSunsetOrange,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&H0080FF&\2c&H666666&\3c&H001A33&\bord2}",
                PrimaryColor = new SKColor(255, 128, 0),
                SecondaryColor = new SKColor(102, 102, 102),
                OutlineColor = new SKColor(51, 26, 0),
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 6,
                DisplayName = ContinuousProseStrings.Tag6_KfPurpleViolet,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&HF755A8&\2c&H666666&\3c&H300050&\blur2\bord2}",
                PrimaryColor = new SKColor(168, 85, 247),
                SecondaryColor = new SKColor(102, 102, 102),
                OutlineColor = new SKColor(80, 0, 48),
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 7,
                DisplayName = ContinuousProseStrings.Tag7_KModernCyan,
                TagPrefix = @"\k",
                LinePrefixTags = @"{\1c&HFFFF00&\2c&H707070&\3c&H000000&\bord2}",
                PrimaryColor = new SKColor(0, 255, 255),
                SecondaryColor = new SKColor(112, 112, 112),
                OutlineColor = SKColors.Black,
                OutlineWidth = 2m,
            },
            new()
            {
                Index = 8,
                DisplayName = ContinuousProseStrings.Tag8_KfRubyContrast,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&HFFFFFF&\2c&H888888&\3c&H0000CC&\bord3}",
                PrimaryColor = SKColors.White,
                SecondaryColor = new SKColor(136, 136, 136),
                OutlineColor = new SKColor(204, 0, 0),
                OutlineWidth = 3m,
            },
            new()
            {
                Index = 9,
                DisplayName = ContinuousProseStrings.Tag9_KfUnderline,
                TagPrefix = @"\kf",
                LinePrefixTags = @"{\1c&H00E5FF&\2c&H888888&\u1\3c&H000000&\bord2}",
                PrimaryColor = new SKColor(255, 229, 0),
                SecondaryColor = new SKColor(136, 136, 136),
                OutlineColor = SKColors.Black,
                OutlineWidth = 2m,
            },
        };
    }

    public List<KaraokeSentenceResult> GenerateKaraokeSentences(KaraokeEffectStyle? effect = null, bool fillGaps = true)
    {
        effect ??= GetAvailableKaraokeEffects()[0];
        var results = new List<KaraokeSentenceResult>();
        if (Paragraphs.Count == 0)
        {
            return results;
        }

        int idx = 1;
        foreach (var paragraph in Paragraphs)
        {
            var tokens = paragraph.Tokens;
            if (tokens.Count == 0)
            {
                continue;
            }

            var sb = new StringBuilder();
            var plainSb = new StringBuilder();
            var startTime = paragraph.StartTime;
            var endTime = paragraph.EndTime;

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

                var wordStart = cur.Line.StartTime;
                var wordEnd = cur.Line.EndTime;

                double naturalMs = (wordEnd - wordStart).TotalMilliseconds;
                if (naturalMs <= 0)
                {
                    naturalMs = 100;
                }

                double durationMs;
                if (fillGaps && i < tokens.Count - 1)
                {
                    var nextStart = tokens[i + 1].Line.StartTime;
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

                sb.Append('{').Append(effect.TagPrefix).Append(centiseconds).Append('}').Append(word);
                plainSb.Append(word);

                if (i < tokens.Count - 1)
                {
                    sb.Append(' ');
                    plainSb.Append(' ');
                }
            }

            results.Add(new KaraokeSentenceResult
            {
                Index = idx++,
                StartTime = startTime,
                EndTime = endTime,
                KaraokeText = sb.ToString(),
                PlainText = plainSb.ToString(),
                WordCount = tokens.Count,
            });
        }

        return results;
    }

    public void ApplyKaraokeToGrid(KaraokeEffectStyle? effect = null, bool fillGaps = true, bool ensureStyle = true)
    {
        effect ??= GetAvailableKaraokeEffects()[0];
        var sentences = GenerateKaraokeSentences(effect, fillGaps);
        if (sentences.Count == 0)
        {
            ShowToast(ContinuousProseStrings.NoParagraphsToConvert);
            return;
        }

        var sub = new Subtitle();
        string header = AdvancedSubStationAlpha.DefaultHeader;

        if (ensureStyle)
        {
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
            var defStyle = styles.FirstOrDefault(s => s.Name.Equals("Default", StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
            if (defStyle != null)
            {
                defStyle.Primary = effect.PrimaryColor;
                defStyle.Secondary = effect.SecondaryColor;
                defStyle.Outline = effect.OutlineColor;
                defStyle.OutlineWidth = effect.OutlineWidth;
                defStyle.ShadowWidth = 1m;
            }
            header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(header, styles);
        }
        sub.Header = header;

        foreach (var s in sentences)
        {
            var p = new Paragraph(s.KaraokeText, s.StartTime.TotalMilliseconds, s.EndTime.TotalMilliseconds);
            sub.Paragraphs.Add(p);
        }

        RequestApplySubtitleToMainGrid?.Invoke(sub);
    }

    public string GenerateFullAssContent(KaraokeEffectStyle? effect = null, bool fillGaps = true, bool ensureStyle = true)
    {
        effect ??= GetAvailableKaraokeEffects()[0];
        var sentences = GenerateKaraokeSentences(effect, fillGaps);
        var sub = new Subtitle();
        string header = AdvancedSubStationAlpha.DefaultHeader;

        if (ensureStyle)
        {
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
            var defStyle = styles.FirstOrDefault(s => s.Name.Equals("Default", StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
            if (defStyle != null)
            {
                defStyle.Primary = effect.PrimaryColor;
                defStyle.Secondary = effect.SecondaryColor;
                defStyle.Outline = effect.OutlineColor;
                defStyle.OutlineWidth = effect.OutlineWidth;
                defStyle.ShadowWidth = 1m;
            }
            header = AdvancedSubStationAlpha.GetHeaderAndStylesFromAdvancedSubStationAlpha(header, styles);
        }
        sub.Header = header;

        foreach (var s in sentences)
        {
            sub.Paragraphs.Add(new Paragraph(s.KaraokeText, s.StartTime.TotalMilliseconds, s.EndTime.TotalMilliseconds));
        }

        var assFormat = new AdvancedSubStationAlpha();
        return assFormat.ToText(sub, "Continuous Prose Karaoke");
    }

    public async Task CopyKaraokeSentencesAsync(KaraokeEffectStyle? effect = null, bool fillGaps = true, bool ensureStyle = true, Window? parentWindow = null)
    {
        var targetWindow = parentWindow ?? Window;
        if (targetWindow == null)
        {
            return;
        }

        var assContent = GenerateFullAssContent(effect, fillGaps, ensureStyle);
        await ClipboardHelper.SetTextAsync(targetWindow, assContent);
        ShowToast(ContinuousProseStrings.CopiedToClipboard);
    }
}
