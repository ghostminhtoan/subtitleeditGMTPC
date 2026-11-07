using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;

/// <summary>
/// Điều phối đồng bộ hai chiều (Bi-directional Caret Selection & Auto-Jump) giữa
/// Panel 1 (Input), Panel 2 (Output) và Panel 3 (Editable) cho các tab Karaoke tiếng Việt, Anh, Nhật.
/// </summary>
public static class KaraokeSelectionSyncHelper
{
    public static void Attach(
        TextBox tbInput,
        TextBox tbOutput,
        TextBox tbEditable,
        Func<KaraokeVietnameseService.KaraokeMappingResult?> getMappingResult)
    {
        bool isSyncing = false;

        void SafeSync(Action action)
        {
            if (isSyncing) return;
            try
            {
                isSyncing = true;
                action();
            }
            catch
            {
                // Phòng vệ crash UI
            }
            finally
            {
                isSyncing = false;
            }
        }

        void OnInputChanged()
        {
            if (isSyncing) return;
            if (string.IsNullOrEmpty(tbInput.Text)) return;

            // Đồng bộ khi có focus hoặc có vùng bôi đen
            if (tbInput.IsFocused || tbInput.SelectionStart != tbInput.SelectionEnd)
            {
                SafeSync(() =>
                {
                    SyncFromInput(tbInput, tbOutput, tbEditable, getMappingResult());
                });
            }
        }

        void OnOutputChanged()
        {
            if (isSyncing) return;
            if (string.IsNullOrEmpty(tbOutput.Text)) return;

            SafeSync(() =>
            {
                SyncFromOutputOrEditable(tbOutput, tbEditable, tbInput, getMappingResult());
            });
        }

        void OnEditableChanged()
        {
            if (isSyncing) return;
            if (string.IsNullOrEmpty(tbEditable.Text)) return;

            SafeSync(() =>
            {
                SyncFromOutputOrEditable(tbEditable, tbOutput, tbInput, getMappingResult());
            });
        }

        // Bắt các sự kiện trên Panel 1 (tbInput)
        tbInput.PropertyChanged += (s, e) =>
        {
            if (e.Property == TextBox.SelectionStartProperty ||
                e.Property == TextBox.SelectionEndProperty ||
                e.Property == TextBox.CaretIndexProperty)
            {
                OnInputChanged();
            }
        };
        tbInput.AddHandler(InputElement.PointerReleasedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnInputChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbInput.AddHandler(InputElement.DoubleTappedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnInputChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbInput.AddHandler(InputElement.KeyUpEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnInputChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);

        // Bắt các sự kiện trên Panel 2 (tbOutput - ReadOnly)
        tbOutput.PropertyChanged += (s, e) =>
        {
            if (tbOutput.IsFocused &&
                (e.Property == TextBox.SelectionStartProperty ||
                 e.Property == TextBox.SelectionEndProperty ||
                 e.Property == TextBox.CaretIndexProperty))
            {
                OnOutputChanged();
            }
        };
        tbOutput.AddHandler(InputElement.PointerReleasedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnOutputChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbOutput.AddHandler(InputElement.DoubleTappedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnOutputChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbOutput.AddHandler(InputElement.KeyUpEvent, (s, e) =>
        {
            if (tbOutput.IsFocused)
            {
                Dispatcher.UIThread.Post(OnOutputChanged, DispatcherPriority.Input);
            }
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);

        // Bắt các sự kiện trên Panel 3 (tbEditable)
        tbEditable.PropertyChanged += (s, e) =>
        {
            if (tbEditable.IsFocused &&
                (e.Property == TextBox.SelectionStartProperty ||
                 e.Property == TextBox.SelectionEndProperty ||
                 e.Property == TextBox.CaretIndexProperty))
            {
                OnEditableChanged();
            }
        };
        tbEditable.AddHandler(InputElement.PointerReleasedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnEditableChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbEditable.AddHandler(InputElement.DoubleTappedEvent, (s, e) =>
        {
            Dispatcher.UIThread.Post(OnEditableChanged, DispatcherPriority.Input);
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
        tbEditable.AddHandler(InputElement.KeyUpEvent, (s, e) =>
        {
            if (tbEditable.IsFocused)
            {
                Dispatcher.UIThread.Post(OnEditableChanged, DispatcherPriority.Input);
            }
        }, RoutingStrategies.Bubble | RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static void SyncFromInput(
        TextBox tbInput,
        TextBox tbOutput,
        TextBox tbEditable,
        KaraokeVietnameseService.KaraokeMappingResult? mappingResult)
    {
        string text = tbInput.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text)) return;

        int selStart = Math.Min(tbInput.SelectionStart, tbInput.SelectionEnd);
        int selEnd = Math.Max(tbInput.SelectionStart, tbInput.SelectionEnd);
        int selLen = selEnd - selStart;

        if (mappingResult != null && mappingResult.Mappings.Count > 0)
        {
            var targetMappings = mappingResult.Mappings
                .Where(m => (selLen == 0 && selStart >= m.InputStart && selStart <= m.InputStart + m.InputLength) ||
                            (selLen > 0 && Math.Max(selStart, m.InputStart) < Math.Min(selEnd, m.InputStart + m.InputLength)))
                .ToList();

            if (targetMappings.Count == 0 && selLen == 0)
            {
                targetMappings = mappingResult.Mappings
                    .Where(m => Math.Abs(m.InputStart - selStart) <= 2 || Math.Abs(m.InputStart + m.InputLength - selStart) <= 2)
                    .Take(1)
                    .ToList();
            }

            if (targetMappings.Count > 0)
            {
                int startLine = targetMappings[0].OutputLineIndex;
                int endLine = targetMappings[targetMappings.Count - 1].OutputLineIndex;

                HighlightLineRangeAndScroll(tbOutput, startLine, endLine);
                HighlightLineRangeAndScroll(tbEditable, startLine, endLine);
                return;
            }
        }

        // Fallback ước lượng theo tỷ lệ dòng
        int lineIndex = GetLineIndexFromCaret(text, selStart);
        int totalInputLines = GetTotalLines(text);
        if (totalInputLines > 0)
        {
            int totalOutLines = GetTotalLines(tbOutput.Text ?? string.Empty);
            int estimatedOutLine = (int)(((double)lineIndex / totalInputLines) * totalOutLines);
            HighlightLineRangeAndScroll(tbOutput, estimatedOutLine, estimatedOutLine);
            HighlightLineRangeAndScroll(tbEditable, estimatedOutLine, estimatedOutLine);
        }
    }

    private static void SyncFromOutputOrEditable(
        TextBox sourceBox,
        TextBox otherOutputBox,
        TextBox tbInput,
        KaraokeVietnameseService.KaraokeMappingResult? mappingResult)
    {
        string text = sourceBox.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text)) return;

        int caretStart = Math.Min(sourceBox.SelectionStart, sourceBox.SelectionEnd);
        int caretEnd = Math.Max(sourceBox.SelectionStart, sourceBox.SelectionEnd);

        int startLine = GetLineIndexFromCaret(text, caretStart);
        int endLine = GetLineIndexFromCaret(text, caretEnd);

        if (mappingResult != null && mappingResult.Mappings.Count > 0)
        {
            if (startLine == endLine)
            {
                var (lineStart, lineLen) = GetLineBounds(text, startLine);
                string lineText = (lineStart >= 0 && lineLen > 0 && lineStart + lineLen <= text.Length)
                    ? text.Substring(lineStart, lineLen).Trim()
                    : string.Empty;
                string cleanWord = lineText.TrimStart('∞').TrimEnd('♫').Trim();

                var map = mappingResult.Mappings.FirstOrDefault(m => m.OutputLineIndex == startLine);
                if (map == null && !string.IsNullOrEmpty(cleanWord))
                {
                    map = mappingResult.Mappings.FirstOrDefault(m =>
                        m.SyllableText.Equals(cleanWord, StringComparison.OrdinalIgnoreCase) ||
                        m.InputWord.Equals(cleanWord, StringComparison.OrdinalIgnoreCase));
                }

                if (map != null)
                {
                    SelectAndScroll(tbInput, map.InputStart, map.InputLength);
                    HighlightLineRangeAndScroll(otherOutputBox, startLine, endLine);
                    return;
                }
            }
            else
            {
                var mapsInRange = mappingResult.Mappings
                    .Where(m => m.OutputLineIndex >= Math.Min(startLine, endLine) && m.OutputLineIndex <= Math.Max(startLine, endLine))
                    .ToList();

                if (mapsInRange.Count > 0)
                {
                    int minInputStart = mapsInRange.Min(m => m.InputStart);
                    int maxInputEnd = mapsInRange.Max(m => m.InputStart + m.InputLength);

                    SelectAndScroll(tbInput, minInputStart, maxInputEnd - minInputStart);
                    HighlightLineRangeAndScroll(otherOutputBox, startLine, endLine);
                    return;
                }
            }
        }

        // Fallback ước lượng theo dòng
        HighlightLineRangeAndScroll(otherOutputBox, startLine, endLine);
        int totalSource = GetTotalLines(text);
        if (totalSource > 0)
        {
            int totalInput = GetTotalLines(tbInput.Text ?? string.Empty);
            int estInputStart = (int)(((double)startLine / totalSource) * totalInput);
            int estInputEnd = (int)(((double)endLine / totalSource) * totalInput);
            var (bStart, _) = GetLineBounds(tbInput.Text ?? string.Empty, estInputStart);
            var (bEndStart, bEndLen) = GetLineBounds(tbInput.Text ?? string.Empty, estInputEnd);
            SelectAndScroll(tbInput, bStart, Math.Max(0, (bEndStart + bEndLen) - bStart));
        }
    }

    private static void HighlightLineRangeAndScroll(TextBox targetBox, int startLineIndex, int endLineIndex)
    {
        if (targetBox == null) return;
        string text = targetBox.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text) || startLineIndex < 0) return;

        int totalLines = GetTotalLines(text);
        if (totalLines <= 0) return;

        if (startLineIndex >= totalLines) startLineIndex = totalLines - 1;
        if (endLineIndex >= totalLines) endLineIndex = totalLines - 1;
        if (startLineIndex > endLineIndex) (startLineIndex, endLineIndex) = (endLineIndex, startLineIndex);

        var (charStart, _) = GetLineBounds(text, startLineIndex);
        var (endCharStart, endCharLen) = GetLineBounds(text, endLineIndex);
        int charEnd = Math.Clamp(endCharStart + endCharLen, charStart, text.Length);

        targetBox.SelectionStart = charStart;
        targetBox.SelectionEnd = charEnd;
        targetBox.SelectionStart = charStart;

        ScrollToLineInBox(targetBox, startLineIndex);
    }

    private static void SelectAndScroll(TextBox targetBox, int charStart, int charLen)
    {
        if (targetBox == null) return;
        string text = targetBox.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text)) return;

        charStart = Math.Clamp(charStart, 0, text.Length);
        int charEnd = Math.Clamp(charStart + Math.Max(0, charLen), charStart, text.Length);

        targetBox.SelectionStart = charStart;
        targetBox.SelectionEnd = charEnd;
        targetBox.SelectionStart = charStart;

        int lineIndex = GetLineIndexFromCaret(text, charStart);
        ScrollToLineInBox(targetBox, lineIndex);
    }

    private static void ScrollToLineInBox(TextBox targetBox, int lineIndex)
    {
        if (targetBox == null || lineIndex < 0) return;
        string text = targetBox.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text)) return;

        int totalLines = GetTotalLines(text);
        if (totalLines <= 0) return;

        void DoScroll()
        {
            var scrollViewer = targetBox.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (scrollViewer != null && scrollViewer.Extent.Height > 0)
            {
                double extentH = scrollViewer.Extent.Height;
                double viewportH = scrollViewer.Viewport.Height;
                double lineH = extentH / Math.Max(1, totalLines);
                double targetY = lineIndex * lineH;
                double targetOffsetY = Math.Max(0, targetY - 2 * lineH);
                targetOffsetY = Math.Clamp(targetOffsetY, 0, Math.Max(0, extentH - viewportH));
                scrollViewer.Offset = new Vector(scrollViewer.Offset.X, targetOffsetY);
            }
        }

        DoScroll();
        Dispatcher.UIThread.Post(DoScroll, DispatcherPriority.Background);
    }

    public static int GetLineIndexFromCaret(string text, int caret)
    {
        if (string.IsNullOrEmpty(text) || caret <= 0) return 0;
        int limit = Math.Min(caret, text.Length);
        int line = 0;
        for (int i = 0; i < limit; i++)
        {
            if (text[i] == '\n') line++;
        }
        return line;
    }

    public static int GetTotalLines(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        int count = 1;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') count++;
        }
        return count;
    }

    public static (int start, int length) GetLineBounds(string text, int lineIndex)
    {
        if (string.IsNullOrEmpty(text) || lineIndex < 0) return (0, 0);
        int curLine = 0;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (curLine == lineIndex)
            {
                int end = text.IndexOf('\n', start);
                if (end < 0) end = text.Length;
                int len = end - start;
                if (len > 0 && text[start + len - 1] == '\r') len--;
                return (start, Math.Max(0, len));
            }
            if (text[i] == '\n')
            {
                curLine++;
                start = i + 1;
            }
        }
        if (curLine == lineIndex)
        {
            int len = text.Length - start;
            if (len > 0 && text[start + len - 1] == '\r') len--;
            return (start, Math.Max(0, len));
        }
        return (0, 0);
    }
}
