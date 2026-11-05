using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public class AddWordListRulesWindow : Window
{
    private readonly string _wordListFilePath;
    private readonly string _defaultRules;
    private readonly Action<string> _onRulesUpdated;

    private readonly TextBox _txtRulesInput;
    private readonly TextBlock _txtStatus;

    public AddWordListRulesWindow(string title, string wordListFilePath, string defaultRules, Action<string> onRulesUpdated)
    {
        _wordListFilePath = wordListFilePath;
        _defaultRules = defaultRules;
        _onRulesUpdated = onRulesUpdated;

        Title = title;
        Width = 680;
        Height = 520;
        MinWidth = 500;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse("#1E1E1E"));

        var rootGrid = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Header
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // TextBox
                new RowDefinition { Height = GridLength.Auto }, // Status
                new RowDefinition { Height = GridLength.Auto }, // Buttons
            }
        };

        // Header Panel
        var headerBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock
                    {
                        Text = "➕ Thêm / Cập Nhật Quy Tắc Vào Word List",
                        Foreground = Brushes.White,
                        FontSize = 15,
                        FontWeight = FontWeight.SemiBold
                    },
                    new TextBlock
                    {
                        Text = "Nhập các quy tắc tách từ (Mỗi dòng 1 rule hoặc cách nhau bởi dấu phẩy, format: word:part1/part2)",
                        Foreground = new SolidColorBrush(Color.Parse("#A0A0A0")),
                        FontSize = 12
                    },
                    new TextBlock
                    {
                        Text = "Ví dụ: nanairo:na/na/i/ro  hoặc  (howling:how/ling), (forever:for/ev/er)",
                        Foreground = new SolidColorBrush(Color.Parse("#4EC9B0")),
                        FontSize = 12,
                        FontFamily = new FontFamily("Consolas, Courier New")
                    }
                }
            }
        };
        rootGrid.Add(headerBorder, 0, 0);

        // Input TextBox
        _txtRulesInput = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            Background = new SolidColorBrush(Color.Parse("#252526")),
            Foreground = new SolidColorBrush(Color.Parse("#E0E0E0")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            FontSize = 14,
            FontFamily = new FontFamily("Consolas, Courier New")
        };
        rootGrid.Add(_txtRulesInput, 1, 0);

        // Status Text
        _txtStatus = new TextBlock
        {
            Text = "",
            Foreground = new SolidColorBrush(Color.Parse("#4EC9B0")),
            FontSize = 12,
            Margin = new Thickness(0, 8, 0, 8)
        };
        rootGrid.Add(_txtStatus, 2, 0);

        // Action Buttons
        var btnSave = UiUtil.MakeButton("💾 Lưu Vào Word List", null);
        btnSave.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnSave.Foreground = Brushes.White;
        btnSave.FontWeight = FontWeight.SemiBold;
        btnSave.Padding = new Thickness(14, 7);
        btnSave.Click += OnSaveClick;

        var btnClose = UiUtil.MakeButton("Đóng", null);
        btnClose.Background = new SolidColorBrush(Color.Parse("#333333"));
        btnClose.Foreground = new SolidColorBrush(Color.Parse("#E0E0E0"));
        btnClose.Padding = new Thickness(14, 7);
        btnClose.Margin = new Thickness(8, 0, 0, 0);
        btnClose.Click += (_, _) => Close();

        var buttonBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { btnSave, btnClose }
        };
        rootGrid.Add(buttonBar, 3, 0);

        Content = rootGrid;
    }

    private void OnSaveClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var input = _txtRulesInput.Text;
        if (string.IsNullOrWhiteSpace(input))
        {
            _txtStatus.Text = "⚠️ Vui lòng nhập ít nhất một quy tắc.";
            _txtStatus.Foreground = Brushes.Orange;
            return;
        }

        try
        {
            var newRules = ParseInputRules(input);
            if (newRules.Count == 0)
            {
                _txtStatus.Text = "⚠️ Không tìm thấy quy tắc hợp lệ (đúng format word:part1/part2).";
                _txtStatus.Foreground = Brushes.Orange;
                return;
            }

            string currentContent = "";
            if (File.Exists(_wordListFilePath))
            {
                currentContent = File.ReadAllText(_wordListFilePath);
            }
            else
            {
                currentContent = _defaultRules ?? string.Empty;
            }

            var allRules = ParseFullWordList(currentContent);
            int addedCount = 0;
            int updatedCount = 0;

            foreach (var kvp in newRules)
            {
                if (allRules.ContainsKey(kvp.Key))
                {
                    allRules[kvp.Key] = kvp.Value;
                    updatedCount++;
                }
                else
                {
                    allRules[kvp.Key] = kvp.Value;
                    addedCount++;
                }
            }

            var sb = new StringBuilder();
            foreach (var kvp in allRules.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"{kvp.Key}:{kvp.Value}");
            }

            var updatedText = sb.ToString();

            var dir = Path.GetDirectoryName(_wordListFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(_wordListFilePath, updatedText);

            _onRulesUpdated?.Invoke(updatedText);

            _txtStatus.Text = $"✅ Đã cập nhật thành công! (Thêm mới: {addedCount}, Cập nhật: {updatedCount})";
            _txtStatus.Foreground = Brushes.LightGreen;
            _txtRulesInput.Text = "";
        }
        catch (Exception ex)
        {
            _txtStatus.Text = $"❌ Lỗi: {ex.Message}";
            _txtStatus.Foreground = Brushes.Red;
        }
    }

    public static Dictionary<string, string> ParseInputRules(string text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return result;

        var lines = text.Split(new[] { "\r\n", "\r", "\n", ",", ";" }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var rawItem in lines)
        {
            var trimmed = rawItem.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#')) continue;

            var matches = Regex.Matches(trimmed, @"\(([^)]+)\)");
            if (matches.Count > 0)
            {
                foreach (Match m in matches)
                {
                    AddSingleRule(m.Groups[1].Value, result);
                }
            }
            else
            {
                AddSingleRule(trimmed, result);
            }
        }

        return result;
    }

    private static void AddSingleRule(string item, Dictionary<string, string> dict)
    {
        var colonIndex = item.IndexOf(':');
        if (colonIndex <= 0) return;

        var word = item.Substring(0, colonIndex).Trim().ToLowerInvariant();
        var split = item.Substring(colonIndex + 1).Trim();

        if (!string.IsNullOrEmpty(word) && !string.IsNullOrEmpty(split))
        {
            dict[word] = split;
        }
    }

    public static Dictionary<string, string> ParseFullWordList(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(content)) return result;

        var lines = content.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#')) continue;

            var colonIndex = trimmed.IndexOf(':');
            if (colonIndex > 0)
            {
                var word = trimmed.Substring(0, colonIndex).Trim().ToLowerInvariant();
                var split = trimmed.Substring(colonIndex + 1).Trim();
                if (!string.IsNullOrEmpty(word) && !string.IsNullOrEmpty(split))
                {
                    result[word] = split;
                }
            }
        }

        return result;
    }
}

