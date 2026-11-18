using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.ContinuousProse;

public class MakeKaraokeSentenceWindow : Window
{
    private readonly ContinuousProseViewModel _vm;
    private readonly ComboBox _cmbTagStyle;
    private readonly CheckBox _chkFillGaps;
    private readonly CheckBox _chkEnsureAssStyle;
    private readonly TextBlock _txtStats;
    private readonly TextBox _txtPreview;

    public MakeKaraokeSentenceWindow(ContinuousProseViewModel vm)
    {
        _vm = vm;

        Title = ContinuousProseStrings.MakeKaraokeTitle;
        Width = 840;
        Height = 560;
        MinWidth = 650;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = true;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse("#1E1E1E"));

        var rootGrid = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Header
                new RowDefinition { Height = GridLength.Auto }, // Options Card
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Preview Card
                new RowDefinition { Height = GridLength.Auto }, // Bottom Buttons
            }
        };

        // --- ROW 0: HEADER ---
        var headerPanel = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 14),
            Spacing = 4,
        };

        var titleBlock = new TextBlock
        {
            Text = ContinuousProseStrings.MakeKaraokeTitle,
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
        };
        headerPanel.Children.Add(titleBlock);

        var subtitleBlock = new TextBlock
        {
            Text = ContinuousProseStrings.MakeKaraokeSubtitle,
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            TextWrapping = TextWrapping.Wrap,
        };
        headerPanel.Children.Add(subtitleBlock);

        Grid.SetRow(headerPanel, 0);
        rootGrid.Children.Add(headerPanel);

        // --- ROW 1: OPTIONS CARD ---
        var optionsCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333337")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10),
            Margin = new Thickness(0, 0, 0, 12),
        };

        var optionsPanel = new StackPanel { Spacing = 8 };

        // Tag Style Row
        var tagStyleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var lblTag = new TextBlock
        {
            Text = ContinuousProseStrings.TagStyleLabel,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            VerticalAlignment = VerticalAlignment.Center,
            Width = 160,
        };
        tagStyleRow.Children.Add(lblTag);

        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        _cmbTagStyle = new ComboBox
        {
            Width = 440,
            ItemsSource = effects,
            SelectedIndex = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StyleWhiteComboBox(_cmbTagStyle);
        _cmbTagStyle.SelectionChanged += (_, _) => UpdatePreview();
        tagStyleRow.Children.Add(_cmbTagStyle);

        optionsPanel.Children.Add(tagStyleRow);

        // Gap Handling Option
        _chkFillGaps = new CheckBox
        {
            Content = ContinuousProseStrings.FillGapsCheck,
            IsChecked = true,
            Margin = new Thickness(0, 2, 0, 0),
        };
        _chkFillGaps.IsCheckedChanged += (_, _) => UpdatePreview();
        optionsPanel.Children.Add(_chkFillGaps);

        // Ensure ASS Style Option
        _chkEnsureAssStyle = new CheckBox
        {
            Content = ContinuousProseStrings.EnsureAssStyleCheck,
            IsChecked = false,
            Margin = new Thickness(0, 0, 0, 2),
        };
        optionsPanel.Children.Add(_chkEnsureAssStyle);

        optionsCard.Child = optionsPanel;
        Grid.SetRow(optionsCard, 1);
        rootGrid.Children.Add(optionsCard);

        // --- ROW 2: PREVIEW CARD ---
        var previewCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333337")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10),
            Margin = new Thickness(0, 0, 0, 14),
        };

        var previewPanel = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Preview Header / Stats
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Preview TextBox
            }
        };

        var previewHeader = new Grid
        {
            Margin = new Thickness(0, 0, 0, 8),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
            }
        };

        var lblPreview = new TextBlock
        {
            Text = ContinuousProseStrings.PreviewLabel,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(lblPreview, 0);
        previewHeader.Children.Add(lblPreview);

        _txtStats = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.Parse("#38BDF8")), // Cyan/Sky blue
            FontSize = 12,
            FontWeight = FontWeight.Medium,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Grid.SetColumn(_txtStats, 1);
        previewHeader.Children.Add(_txtStats);

        Grid.SetRow(previewHeader, 0);
        previewPanel.Children.Add(previewHeader);

        _txtPreview = new TextBox
        {
            IsReadOnly = true,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 12,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Background = new SolidColorBrush(Color.Parse("#1A1A1A")),
            Foreground = new SolidColorBrush(Color.Parse("#D4D4D4")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333337")),
            Padding = new Thickness(8),
        };
        Grid.SetRow(_txtPreview, 1);
        previewPanel.Children.Add(_txtPreview);

        previewCard.Child = previewPanel;
        Grid.SetRow(previewCard, 2);
        rootGrid.Children.Add(previewCard);

        // --- ROW 3: BOTTOM BUTTONS ---
        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
        };

        var btnApply = UiUtil.MakeButton(ContinuousProseStrings.ApplyToGridButton);
        btnApply.Click += (_, _) => OnApply();
        btnApply.Background = new SolidColorBrush(Color.Parse("#0E639C"));
        btnApply.Foreground = Brushes.White;
        btnApply.FontWeight = FontWeight.SemiBold;
        btnApply.Padding = new Thickness(14, 6);
        buttonPanel.Children.Add(btnApply);

        var btnUndo = UiUtil.MakeButton("↩ " + ContinuousProseStrings.UndoButton);
        btnUndo.Click += (_, _) => _vm.RequestUndo?.Invoke();
        btnUndo.Padding = new Thickness(12, 6);
        buttonPanel.Children.Add(btnUndo);

        var btnRedo = UiUtil.MakeButton("↪ " + ContinuousProseStrings.RedoButton);
        btnRedo.Click += (_, _) => _vm.RequestRedo?.Invoke();
        btnRedo.Padding = new Thickness(12, 6);
        buttonPanel.Children.Add(btnRedo);

        var btnCopy = UiUtil.MakeButton(ContinuousProseStrings.CopyKaraokeButton);
        btnCopy.Click += async (_, _) => await OnCopy();
        btnCopy.Padding = new Thickness(12, 6);
        buttonPanel.Children.Add(btnCopy);

        var btnExport = UiUtil.MakeButton(ContinuousProseStrings.ExportAssButton);
        btnExport.Click += async (_, _) => await OnExport();
        btnExport.Padding = new Thickness(12, 6);
        buttonPanel.Children.Add(btnExport);

        var btnClose = UiUtil.MakeButton(ContinuousProseStrings.CloseButton);
        btnClose.Click += (_, _) => Close();
        btnClose.Padding = new Thickness(12, 6);
        buttonPanel.Children.Add(btnClose);

        Grid.SetRow(buttonPanel, 3);
        rootGrid.Children.Add(buttonPanel);

        Content = rootGrid;

        Action onRebuildUi = () => Avalonia.Threading.Dispatcher.UIThread.Post(UpdatePreview);
        _vm.OnRequestRebuildUi += onRebuildUi;
        Closed += (_, _) => _vm.OnRequestRebuildUi -= onRebuildUi;

        UpdatePreview();
    }

    private KaraokeEffectStyle GetSelectedEffect()
    {
        if (_cmbTagStyle.SelectedItem is KaraokeEffectStyle eff)
        {
            return eff;
        }

        var list = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        int idx = _cmbTagStyle.SelectedIndex;
        if (idx >= 0 && idx < list.Count)
        {
            return list[idx];
        }

        return list[0];
    }

    private static string FormatAssTime(TimeSpan ts)
    {
        var fragment = (int)Math.Round(ts.Milliseconds / 10.0, MidpointRounding.AwayFromZero);
        if (fragment >= 100)
        {
            ts = new TimeSpan(ts.Days, ts.Hours, ts.Minutes, ts.Seconds, 0).Add(TimeSpan.FromSeconds(1));
            fragment = 0;
        }

        int totalHours = ts.Days * 24 + ts.Hours;
        return $"{totalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}.{fragment:D2}";
    }

    private void UpdatePreview()
    {
        var effect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var sentences = _vm.GenerateKaraokeSentences(effect, fillGaps);

        if (sentences.Count == 0)
        {
            _txtStats.Text = ContinuousProseStrings.NoParagraphsToConvert;
            _txtPreview.Text = string.Empty;
            return;
        }

        int totalWords = sentences.Sum(s => s.WordCount);
        TimeSpan totalDuration = sentences[^1].EndTime - sentences[0].StartTime;
        if (totalDuration < TimeSpan.Zero)
        {
            totalDuration = TimeSpan.Zero;
        }

        _txtStats.Text = ContinuousProseStrings.KaraokeStats(sentences.Count, totalWords, totalDuration);

        var sb = new StringBuilder();
        for (int i = 0; i < sentences.Count; i++)
        {
            var s = sentences[i];
            sb.Append("Dialogue: 0,")
              .Append(FormatAssTime(s.StartTime))
              .Append(',')
              .Append(FormatAssTime(s.EndTime))
              .Append(",Default,,0,0,0,,")
              .AppendLine(s.KaraokeText);
        }

        _txtPreview.Text = sb.ToString();
    }

    private void OnApply()
    {
        var effect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

        _vm.ApplyKaraokeToGrid(effect, fillGaps, ensureStyle);
        _vm.ShowToast(ContinuousProseStrings.KaraokeAppliedSuccess(_vm.Paragraphs.Count));
    }

    private async Task OnCopy()
    {
        var effect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

        await _vm.CopyKaraokeSentencesAsync(effect, fillGaps, ensureStyle, this);
    }

    private async Task OnExport()
    {
        if (StorageProvider is not { } storage)
        {
            return;
        }

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Karaoke ASS Subtitle File",
            SuggestedFileName = "karaoke_prose.ass",
            DefaultExtension = "ass",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("Advanced SubStation Alpha (*.ass)") { Patterns = new[] { "*.ass" } },
                new FilePickerFileType("All Files (*.*)") { Patterns = new[] { "*.*" } },
            },
        });

        if (file != null)
        {
            var effect = GetSelectedEffect();
            var fillGaps = _chkFillGaps.IsChecked == true;
            var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

            var content = _vm.GenerateFullAssContent(effect, fillGaps, ensureStyle);
            var savePath = file.Path.LocalPath;
            await File.WriteAllTextAsync(savePath, content, Encoding.UTF8);

            var fileName = Path.GetFileName(savePath);
            _vm.ShowToast(ContinuousProseStrings.ExportAssSuccess(fileName));
        }
    }

    private static void StyleWhiteComboBox(ComboBox cb)
    {
        try
        {
            var darkText = new SolidColorBrush(Color.Parse("#1E1E1E"));
            var whiteBg = Brushes.White;
            var pressedBg = new SolidColorBrush(Color.Parse("#EDEDED"));
            var borderBrush = new SolidColorBrush(Color.Parse("#D4D4D4"));

            cb.Background = whiteBg;
            cb.Foreground = darkText;
            cb.BorderBrush = borderBrush;

            ResourceDictionary CreateDict() => new()
            {
                ["ComboBoxBackground"] = whiteBg,
                ["ComboBoxBackgroundPointerOver"] = whiteBg,
                ["ComboBoxBackgroundPressed"] = pressedBg,
                ["ComboBoxForeground"] = darkText,
                ["ComboBoxForegroundPointerOver"] = darkText,
                ["ComboBoxForegroundPressed"] = darkText,
                ["ComboBoxBorderBrush"] = borderBrush,
                ["ComboBoxBorderBrushPointerOver"] = new SolidColorBrush(Color.Parse("#A1A1AA")),
                ["ComboBoxBorderBrushPressed"] = new SolidColorBrush(Color.Parse("#71717A")),
                ["ComboBoxDropDownGlyphForeground"] = darkText,
                ["ComboBoxDropDownGlyphForegroundPointerOver"] = darkText,
                ["ComboBoxDropDownGlyphForegroundPressed"] = darkText,
                ["ComboBoxDropDownBackground"] = whiteBg,
                ["ComboBoxItemForeground"] = darkText,
                ["ComboBoxItemForegroundPointerOver"] = darkText,
                ["ComboBoxItemForegroundSelected"] = darkText,
                ["ComboBoxItemBackgroundPointerOver"] = new SolidColorBrush(Color.Parse("#E5E5E5")),
                ["ComboBoxItemBackgroundSelected"] = new SolidColorBrush(Color.Parse("#D0E8FF")),
            };

            cb.Resources.ThemeDictionaries[ThemeVariant.Dark] = CreateDict();
            cb.Resources.ThemeDictionaries[ThemeVariant.Light] = CreateDict();

            var directDict = CreateDict();
            foreach (var (k, v) in directDict)
            {
                cb.Resources[k] = v;
            }

            cb.ItemTemplate = new FuncDataTemplate<object>((item, _) =>
            {
                var text = item is KaraokeEffectStyle eff ? eff.DisplayName : item?.ToString() ?? string.Empty;
                return new TextBlock
                {
                    Text = text,
                    Foreground = darkText,
                    VerticalAlignment = VerticalAlignment.Center,
                };
            });
        }
        catch
        {
            // Graceful fallback to prevent window initialization failure
        }
    }
}
