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

    public bool ShouldBreakAfter(string text)
    {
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

            var currentParagraph = new ProseParagraph { ParagraphIndex = 1 };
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
                    var token = new ProseWordToken(line, i, word, cleanWord)
                    {
                        Paragraph = currentParagraph
                    };
                    wordCount++;
                    AllTokens.Add(token);
                    currentParagraph.Tokens.Add(token);

                    bool shouldBreak = ShouldBreakAfter(word);
                    if (shouldBreak)
                    {
                        token.EndsWithPunctuationBreak = true;
                        Paragraphs.Add(currentParagraph);
                        currentParagraph = new ProseParagraph { ParagraphIndex = Paragraphs.Count + 1 };
                    }
                }
            }

            if (currentParagraph.Tokens.Count > 0)
            {
                Paragraphs.Add(currentParagraph);
            }

            TotalWordsCount = wordCount;
            TotalLinesCount = lineCount;
            TotalParagraphsCount = Paragraphs.Count;
            StatusText = ContinuousProseStrings.TotalStats(wordCount, lineCount, Paragraphs.Count);

            OnRequestRebuildUi?.Invoke();
        }
        finally
        {
            _isRebuilding = false;
        }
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

    public List<KaraokeSentenceResult> GenerateKaraokeSentences(string tag = @"\kf", bool fillGaps = true)
    {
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

                sb.Append('{').Append(tag).Append(centiseconds).Append('}').Append(word);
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

    public void ApplyKaraokeToGrid(string tag = @"\kf", bool fillGaps = true, bool ensureStyle = true)
    {
        var sentences = GenerateKaraokeSentences(tag, fillGaps);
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
                // In ASS: SecondaryColour is displayed before syllable highlight, PrimaryColour is active highlight
                defStyle.Primary = SKColors.Yellow;
                defStyle.Secondary = new SKColor(170, 170, 170); // Light gray before singing/spoken
                defStyle.Outline = SKColors.Black;
                defStyle.OutlineWidth = 2m;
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

    public string GenerateFullAssContent(string tag = @"\kf", bool fillGaps = true, bool ensureStyle = true)
    {
        var sentences = GenerateKaraokeSentences(tag, fillGaps);
        var sub = new Subtitle();
        string header = AdvancedSubStationAlpha.DefaultHeader;

        if (ensureStyle)
        {
            var styles = AdvancedSubStationAlpha.GetSsaStylesFromHeader(header);
            var defStyle = styles.FirstOrDefault(s => s.Name.Equals("Default", StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
            if (defStyle != null)
            {
                defStyle.Primary = SKColors.Yellow;
                defStyle.Secondary = new SKColor(170, 170, 170);
                defStyle.Outline = SKColors.Black;
                defStyle.OutlineWidth = 2m;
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

    public async Task CopyKaraokeSentencesAsync(string tag = @"\kf", bool fillGaps = true, bool ensureStyle = true, Window? parentWindow = null)
    {
        var targetWindow = parentWindow ?? Window;
        if (targetWindow == null)
        {
            return;
        }

        var assContent = GenerateFullAssContent(tag, fillGaps, ensureStyle);
        await ClipboardHelper.SetTextAsync(targetWindow, assContent);
        ShowToast(ContinuousProseStrings.CopiedToClipboard);
    }
}
