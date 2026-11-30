using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.ContinuousProse;

public partial class ContinuousProseWindow : Window
{
    private static readonly SolidColorBrush CardBackgroundBrush = new(Color.Parse("#252526"));
    private static readonly SolidColorBrush CardBorderBrush = new(Color.Parse("#333337"));
    private static readonly SolidColorBrush ParagraphHeaderBrush = new(Color.Parse("#71717A"));
    private static readonly SolidColorBrush TextNormalBrush = new(Color.Parse("#D4D4D4"));
    private static readonly SolidColorBrush WordHoverBrush = new(Color.Parse("#383838"));
    private static readonly SolidColorBrush ManualBreakBorderBrush = new(Color.Parse("#00E5FF"));
    private static readonly SolidColorBrush ManualBreakBackgroundBrush = new(Color.Parse("#1A3A4A"));

    private readonly ContinuousProseViewModel _vm;
    private readonly StackPanel _proseContainer;
    private readonly ScrollViewer _scrollViewer;
    private readonly Border _toastBorder;
    private readonly TextBlock _toastText;
    private CancellationTokenSource? _toastCts;
    private bool _isRendering;
    private MakeKaraokeSentenceWindow? _karaokeDialog;

    public ContinuousProseWindow(ContinuousProseViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        vm.Window = this;

        Title = ContinuousProseStrings.Title;
        Width = 980;
        Height = 700;
        MinWidth = 650;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CanResize = true;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse("#1E1E1E"));

        Closed += (_, _) =>
        {
            _karaokeDialog?.Close();
            vm.RequestScrollTokenIntoView = null;
            vm.Cleanup();
        };

        var rootGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Header Toolbar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Body Content
                new RowDefinition { Height = GridLength.Auto }, // Status Footer
            }
        };

        // --- ROW 0: TOOLBAR ---
        var toolbarPanel = new StackPanel
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            Margin = new Thickness(0, 0, 0, 2),
        };

        // Sub-row 1: Punctuation Break Options
        var punctGrid = new WrapPanel
        {
            Margin = new Thickness(12, 10, 12, 6),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var lblPunct = new TextBlock
        {
            Text = ContinuousProseStrings.LineBreakOn,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 14, 0),
        };
        punctGrid.Children.Add(lblPunct);

        var chkDot = new CheckBox
        {
            Content = ContinuousProseStrings.Period,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkDot[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnDot)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkDot);

        var chkQuestion = new CheckBox
        {
            Content = ContinuousProseStrings.QuestionMark,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkQuestion[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnQuestion)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkQuestion);

        var chkExcl = new CheckBox
        {
            Content = ContinuousProseStrings.ExclamationMark,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkExcl[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnExclamation)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkExcl);

        var chkEllipsis = new CheckBox
        {
            Content = ContinuousProseStrings.Ellipsis,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkEllipsis[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnEllipsis)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkEllipsis);

        var chkComma = new CheckBox
        {
            Content = ContinuousProseStrings.Comma,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkComma[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnComma)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkComma);

        var chkNewLine = new CheckBox
        {
            Content = ContinuousProseStrings.OriginalNewLine,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkNewLine[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.BreakOnOriginalNewLine)) { Mode = BindingMode.TwoWay };
        punctGrid.Children.Add(chkNewLine);

        toolbarPanel.Children.Add(punctGrid);

        // Sub-row 2: Merge & Split Sentence Rules (like Text to Subtitle)
        var mergeSplitGrid = new WrapPanel
        {
            Margin = new Thickness(12, 0, 12, 6),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var lblMergeSplit = new TextBlock
        {
            Text = ContinuousProseStrings.MergeSplitTitle,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#38BDF8")), // Cyan/Sky blue
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        };
        mergeSplitGrid.Children.Add(lblMergeSplit);

        // Punctuation Mode ComboBox
        var lblPunctMode = new TextBlock
        {
            Text = ContinuousProseStrings.PunctuationLabel,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            Margin = new Thickness(0, 0, 4, 0),
        };
        mergeSplitGrid.Children.Add(lblPunctMode);

        var cmbPunctMode = new ComboBox
        {
            Width = 145,
            ItemsSource = new[]
            {
                ContinuousProseStrings.CountAllChars,
                ContinuousProseStrings.IgnorePunctuation,
            },
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        };
        StyleWhiteComboBox(cmbPunctMode);
        cmbPunctMode[!ComboBox.SelectedIndexProperty] = new Binding(nameof(vm.PunctuationModeIndex)) { Mode = BindingMode.TwoWay };
        mergeSplitGrid.Children.Add(cmbPunctMode);

        // Helper to add label + small textbox
        void AddNumericOption(string labelText, string bindingProperty, double width)
        {
            var lbl = new TextBlock
            {
                Text = labelText,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
                Margin = new Thickness(0, 0, 4, 0),
            };
            mergeSplitGrid.Children.Add(lbl);

            var tb = new TextBox
            {
                Width = width,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            StyleWhiteTextBox(tb);
            tb[!TextBox.TextProperty] = new Binding(bindingProperty) { Mode = BindingMode.TwoWay };
            mergeSplitGrid.Children.Add(tb);
        }

        AddNumericOption(ContinuousProseStrings.CplLabel, nameof(vm.MaxChars), 46);
        AddNumericOption(ContinuousProseStrings.WordsLabel, nameof(vm.MaxWords), 44);
        AddNumericOption(ContinuousProseStrings.CpsLabel, nameof(vm.Cps), 44);
        AddNumericOption(ContinuousProseStrings.WordGapLabel, nameof(vm.WordGapMs), 52);
        AddNumericOption(ContinuousProseStrings.AutoSplitGapLabel, nameof(vm.AutoSplitGapMs), 52);

        // Keep continuous sentence CheckBox
        var chkContinuous = new CheckBox
        {
            Content = ContinuousProseStrings.KeepContinuousCheck,
            Foreground = new SolidColorBrush(Color.Parse("#00E5FF")), // Cyan
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkContinuous[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.KeepContinuous)) { Mode = BindingMode.TwoWay };
        mergeSplitGrid.Children.Add(chkContinuous);

        // Auto split sentence CheckBox
        var chkAutoBreak = new CheckBox
        {
            Content = ContinuousProseStrings.AutoSplitSentenceCheck,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkAutoBreak[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.AutoSplitSentence)) { Mode = BindingMode.TwoWay };
        mergeSplitGrid.Children.Add(chkAutoBreak);

        toolbarPanel.Children.Add(mergeSplitGrid);

        // Sub-row 3: Actions, Search, Zoom, Topmost
        var actionPanel = new WrapPanel
        {
            Margin = new Thickness(12, 4, 12, 10),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var btnRefresh = UiUtil.MakeButton(ContinuousProseStrings.Refresh, vm.RebuildParagraphsCommand);
        btnRefresh.Margin = new Thickness(0, 0, 8, 0);
        actionPanel.Children.Add(btnRefresh);

        var btnCopy = UiUtil.MakeButton(ContinuousProseStrings.CopyProse, vm.CopyAllProseTextCommand);
        btnCopy.Margin = new Thickness(0, 0, 10, 0);
        actionPanel.Children.Add(btnCopy);

        var btnKaraoke = UiUtil.MakeButton(ContinuousProseStrings.MakeKaraokeButton);
        btnKaraoke.Click += (_, _) => ShowMakeKaraokeDialog();
        btnKaraoke.Margin = new Thickness(0, 0, 10, 0);
        btnKaraoke.Background = new SolidColorBrush(Color.Parse("#1A4870"));
        btnKaraoke.Foreground = Brushes.White;
        actionPanel.Children.Add(btnKaraoke);

        var btnApplyMerged = UiUtil.MakeButton(ContinuousProseStrings.ApplyMergedToGrid);
        btnApplyMerged.Click += (_, _) => vm.ApplyMergedSentencesToGrid();
        btnApplyMerged.Margin = new Thickness(0, 0, 10, 0);
        btnApplyMerged.Background = new SolidColorBrush(Color.Parse("#2D5A27"));
        btnApplyMerged.Foreground = Brushes.White;
        actionPanel.Children.Add(btnApplyMerged);

        var btnRestoreBreaks = UiUtil.MakeButton(ContinuousProseStrings.RestoreBreaks, vm.RestoreManualLineBreaksCommand);
        btnRestoreBreaks.Margin = new Thickness(0, 0, 10, 0);
        btnRestoreBreaks.Background = new SolidColorBrush(Color.Parse("#4A235A"));
        btnRestoreBreaks.Foreground = Brushes.White;
        actionPanel.Children.Add(btnRestoreBreaks);

        var btnRestoreOriginalGrid = UiUtil.MakeButton(ContinuousProseStrings.RestoreOriginalGrid, vm.RestoreOriginalGridCommand);
        btnRestoreOriginalGrid.Margin = new Thickness(0, 0, 16, 0);
        btnRestoreOriginalGrid.Background = new SolidColorBrush(Color.Parse("#5B2C6F"));
        btnRestoreOriginalGrid.Foreground = Brushes.White;
        actionPanel.Children.Add(btnRestoreOriginalGrid);

        // Zoom font buttons
        var lblFont = new TextBlock
        {
            Text = ContinuousProseStrings.FontSize,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            Margin = new Thickness(0, 0, 6, 0),
        };
        actionPanel.Children.Add(lblFont);

        var btnFontMinus = UiUtil.MakeButton("A-", vm.DecreaseFontSizeCommand);
        btnFontMinus.Width = 34;
        btnFontMinus.Margin = new Thickness(0, 0, 4, 0);
        actionPanel.Children.Add(btnFontMinus);

        var txtFontSize = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 6, 0),
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            FontWeight = FontWeight.SemiBold,
        };
        txtFontSize[!TextBlock.TextProperty] = new Binding(nameof(vm.FontSize)) { StringFormat = "{0:0}px" };
        actionPanel.Children.Add(txtFontSize);

        var btnFontPlus = UiUtil.MakeButton("A+", vm.IncreaseFontSizeCommand);
        btnFontPlus.Width = 34;
        btnFontPlus.Margin = new Thickness(0, 0, 16, 0);
        actionPanel.Children.Add(btnFontPlus);

        // Search box
        var txtSearch = new TextBox
        {
            Width = 160,
            PlaceholderText = ContinuousProseStrings.SearchWatermark,
            Margin = new Thickness(0, 0, 4, 0),
        };
        StyleWhiteTextBox(txtSearch);
        txtSearch[!TextBox.TextProperty] = new Binding(nameof(vm.SearchText)) { Mode = BindingMode.TwoWay };
        txtSearch.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
            {
                vm.SearchNext();
            }
        };
        actionPanel.Children.Add(txtSearch);

        var btnSearch = UiUtil.MakeButton(ContinuousProseStrings.FindNext, vm.SearchNextCommand);
        btnSearch.Margin = new Thickness(0, 0, 16, 0);
        actionPanel.Children.Add(btnSearch);

        // AutoScroll & Topmost
        var chkAutoScroll = new CheckBox
        {
            Content = ContinuousProseStrings.AutoScrollWithDataGrid,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkAutoScroll[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.AutoScrollFollow)) { Mode = BindingMode.TwoWay };
        actionPanel.Children.Add(chkAutoScroll);

        var chkTopmost = new CheckBox
        {
            Content = ContinuousProseStrings.AlwaysOnTop,
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chkTopmost[!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.IsTopmost)) { Mode = BindingMode.TwoWay };
        actionPanel.Children.Add(chkTopmost);

        toolbarPanel.Children.Add(actionPanel);

        // Sub-row 4: Snapshot Manager Bar
        var snapshotPanel = new WrapPanel
        {
            Margin = new Thickness(12, 0, 12, 10),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var lblSnapshot = new TextBlock
        {
            Text = ContinuousProseStrings.SnapshotLabel,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 8, 0),
        };
        snapshotPanel.Children.Add(lblSnapshot);

        var cboSnapshots = new ComboBox
        {
            Width = 330,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        cboSnapshots[!ItemsControl.ItemsSourceProperty] = new Binding(nameof(vm.Snapshots));
        cboSnapshots[!ComboBox.SelectedItemProperty] = new Binding(nameof(vm.SelectedSnapshot)) { Mode = BindingMode.TwoWay };
        snapshotPanel.Children.Add(cboSnapshots);

        var btnSaveSnapshot = UiUtil.MakeButton(ContinuousProseStrings.SaveSnapshot, vm.SaveSnapshotCommand);
        btnSaveSnapshot.Margin = new Thickness(0, 0, 6, 0);
        btnSaveSnapshot.Background = new SolidColorBrush(Color.Parse("#1E8449"));
        btnSaveSnapshot.Foreground = Brushes.White;
        snapshotPanel.Children.Add(btnSaveSnapshot);

        var btnLoadSnapshot = UiUtil.MakeButton(ContinuousProseStrings.LoadSnapshot, vm.LoadSnapshotCommand);
        btnLoadSnapshot.Margin = new Thickness(0, 0, 6, 0);
        btnLoadSnapshot.Background = new SolidColorBrush(Color.Parse("#2874A6"));
        btnLoadSnapshot.Foreground = Brushes.White;
        snapshotPanel.Children.Add(btnLoadSnapshot);

        var btnDeleteSnapshot = UiUtil.MakeButton(ContinuousProseStrings.DeleteSnapshot, vm.DeleteSnapshotCommand);
        btnDeleteSnapshot.Margin = new Thickness(0, 0, 16, 0);
        btnDeleteSnapshot.Background = new SolidColorBrush(Color.Parse("#922B21"));
        btnDeleteSnapshot.Foreground = Brushes.White;
        snapshotPanel.Children.Add(btnDeleteSnapshot);

        toolbarPanel.Children.Add(snapshotPanel);

        // Divider
        var borderBottom = new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.Parse("#333337")),
        };
        toolbarPanel.Children.Add(borderBottom);

        Grid.SetRow(toolbarPanel, 0);
        rootGrid.Children.Add(toolbarPanel);

        // --- ROW 1: BODY CONTENT ---
        _proseContainer = new StackPanel
        {
            Margin = new Thickness(14, 12, 14, 12),
            Spacing = 6,
        };

        _scrollViewer = new ScrollViewer
        {
            Content = _proseContainer,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        var bodyGrid = new Grid();
        bodyGrid.Children.Add(_scrollViewer);

        // Toast overlay
        _toastText = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _toastBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#CC000000")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3B82F6")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 24),
            IsVisible = false,
            Child = _toastText,
        };
        bodyGrid.Children.Add(_toastBorder);

        Grid.SetRow(bodyGrid, 1);
        rootGrid.Children.Add(bodyGrid);

        // --- ROW 2: STATUS BAR ---
        var statusBar = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#18181B")),
            BorderBrush = new SolidColorBrush(Color.Parse("#27272A")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 6),
        };

        var statusGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var txtStatus = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
            FontSize = 12,
        };
        txtStatus[!TextBlock.TextProperty] = new Binding(nameof(vm.StatusText));
        Grid.SetColumn(txtStatus, 0);
        statusGrid.Children.Add(txtStatus);

        var txtSelectedInfo = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Foreground = new SolidColorBrush(Color.Parse("#38BDF8")), // Light Blue
            FontSize = 12,
            FontWeight = FontWeight.Medium,
        };
        txtSelectedInfo[!TextBlock.TextProperty] = new Binding(nameof(vm.SelectedInfoText));
        Grid.SetColumn(txtSelectedInfo, 1);
        statusGrid.Children.Add(txtSelectedInfo);

        statusBar.Child = statusGrid;
        Grid.SetRow(statusBar, 2);
        rootGrid.Children.Add(statusBar);

        Content = rootGrid;

        vm.OnRequestRebuildUi += ScheduleRenderParagraphs;
        vm.OnToastMessage += ShowToast;
        vm.RequestScrollTokenIntoView = ScrollTokenIntoView;

        ScheduleRenderParagraphs();
    }

    private void ScheduleRenderParagraphs()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_isRendering)
            {
                return;
            }

            _isRendering = true;
            try
            {
                RenderParagraphs();
            }
            finally
            {
                _isRendering = false;
            }
        }, DispatcherPriority.Normal);
    }

    private void RenderParagraphs()
    {
        _proseContainer.Children.Clear();

        if (_vm.Paragraphs.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = ContinuousProseStrings.EmptySubtitles,
                Foreground = ParagraphHeaderBrush,
                FontSize = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 40, 0, 0),
            };
            _proseContainer.Children.Add(emptyText);
            return;
        }

        foreach (var paragraph in _vm.Paragraphs)
        {
            var pCard = new Border
            {
                Background = CardBackgroundBrush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(10, 8),
            };
            paragraph.CardControl = pCard;

            var pStack = new StackPanel { Spacing = 6 };

            // Paragraph header
            var pHeader = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Auto },
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
                },
                Margin = new Thickness(0, 0, 0, 2)
            };

            var pHeaderLabel = new TextBlock
            {
                Text = ContinuousProseStrings.ParagraphHeader(paragraph.ParagraphIndex, paragraph.StartTime, paragraph.EndTime),
                FontSize = 11,
                Foreground = ParagraphHeaderBrush,
                Cursor = new Cursor(StandardCursorType.Hand),
            };

            pHeaderLabel.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(pHeaderLabel).Properties.IsLeftButtonPressed && paragraph.Tokens.Count > 0)
                {
                    bool isDoubleClick = e.ClickCount >= 2;
                    _vm.SelectToken(paragraph.Tokens[0], isFromMainWindow: false, isDoubleClick: isDoubleClick);
                }
            };

            Grid.SetColumn(pHeaderLabel, 0);
            pHeader.Children.Add(pHeaderLabel);
            pStack.Children.Add(pHeader);

            // WrapPanel containing clickable word tokens
            var wrap = new WrapPanel();
            foreach (var token in paragraph.Tokens)
            {
                var tb = new TextBlock
                {
                    Text = token.DisplayText,
                    FontSize = _vm.FontSize,
                    Foreground = TextNormalBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                };

                var border = new Border
                {
                    Background = token.IsManualBreak ? ManualBreakBackgroundBrush : Brushes.Transparent,
                    BorderBrush = token.IsManualBreak ? ManualBreakBorderBrush : Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(3, 2),
                    Margin = new Thickness(2, 2),
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Child = tb,
                };

                if (token.IsManualBreak)
                {
                    ToolTip.SetTip(border, ContinuousProseStrings.ManualBreakTooltip);
                }

                token.ViewControl = border;
                token.TextBlockControl = tb;

                border.PointerEntered += (s, e) =>
                {
                    if (_vm.SelectedToken != token)
                    {
                        border.Background = WordHoverBrush;
                    }
                };

                border.PointerExited += (s, e) =>
                {
                    if (_vm.SelectedToken != token)
                    {
                        border.Background = token.IsManualBreak ? ManualBreakBackgroundBrush : Brushes.Transparent;
                    }
                };

                border.PointerPressed += (s, e) =>
                {
                    var pt = e.GetCurrentPoint(border);
                    if (pt.Properties.IsLeftButtonPressed)
                    {
                        bool isDoubleClick = e.ClickCount >= 2;
                        _vm.SelectToken(token, isFromMainWindow: false, isDoubleClick: isDoubleClick);
                    }
                    else if (pt.Properties.IsMiddleButtonPressed)
                    {
                        _vm.ToggleManualLineBreak(token);
                    }
                };

                wrap.Children.Add(border);
            }

            pStack.Children.Add(wrap);

            pCard.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(pCard).Properties.IsLeftButtonPressed && paragraph.Tokens.Count > 0)
                {
                    if (e.Source == pCard || e.Source == pStack || e.Source == wrap)
                    {
                        bool isDoubleClick = e.ClickCount >= 2;
                        _vm.SelectToken(paragraph.Tokens[0], isFromMainWindow: false, isDoubleClick: isDoubleClick);
                    }
                }
            };

            pCard.Child = pStack;
            _proseContainer.Children.Add(pCard);
        }
    }

    public void ScrollTokenIntoView(ProseWordToken token, bool isFromMainWindow)
    {
        if (!_vm.AutoScrollFollow && !isFromMainWindow)
        {
            return;
        }

        if (_scrollViewer == null || _proseContainer == null || token == null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            ScrollTokenIntoViewInternal(token);
        }, DispatcherPriority.Normal);
    }

    private void ScrollTokenIntoViewInternal(ProseWordToken token)
    {
        if (_scrollViewer == null || _proseContainer == null || token == null)
        {
            return;
        }

        double viewportHeight = _scrollViewer.Viewport.Height;
        if (viewportHeight <= 0)
        {
            token.Paragraph?.CardControl?.BringIntoView();
            token.ViewControl?.BringIntoView();
            return;
        }

        var currentParagraph = token.Paragraph;
        if (currentParagraph == null)
        {
            token.ViewControl?.BringIntoView();
            return;
        }

        Point? tokenPt = token.ViewControl?.TranslatePoint(new Point(0, 0), _scrollViewer);
        Point? cardPt = currentParagraph.CardControl?.TranslatePoint(new Point(0, 0), _scrollViewer);

        if (!tokenPt.HasValue && !cardPt.HasValue)
        {
            token.Paragraph?.CardControl?.BringIntoView();
            token.ViewControl?.BringIntoView();
            return;
        }

        double tokenTop = tokenPt?.Y ?? (cardPt?.Y ?? 0);
        double tokenHeight = token.ViewControl?.Bounds.Height > 0
            ? token.ViewControl.Bounds.Height
            : (_vm.FontSize * 1.5);
        double tokenBottom = tokenTop + tokenHeight;

        // Xác định mục tiêu bên dưới (đảm bảo luôn nhìn thấy được ít nhất 2 dòng/đoạn bên dưới)
        int pIndex = _vm.Paragraphs.IndexOf(currentParagraph);
        Control? targetControl = null;

        if (pIndex >= 0)
        {
            if (pIndex + 2 < _vm.Paragraphs.Count && _vm.Paragraphs[pIndex + 2].CardControl != null)
            {
                targetControl = _vm.Paragraphs[pIndex + 2].CardControl;
            }
            else if (pIndex + 1 < _vm.Paragraphs.Count && _vm.Paragraphs[pIndex + 1].CardControl != null)
            {
                targetControl = _vm.Paragraphs[pIndex + 1].CardControl;
            }
        }

        double targetBottom;
        if (targetControl != null)
        {
            var targetPt = targetControl.TranslatePoint(new Point(0, 0), _scrollViewer);
            if (targetPt.HasValue && targetControl.Bounds.Height > 0)
            {
                targetBottom = targetPt.Value.Y + targetControl.Bounds.Height;
            }
            else
            {
                int distance = (pIndex >= 0 && targetControl == _vm.Paragraphs[Math.Min(pIndex + 2, _vm.Paragraphs.Count - 1)].CardControl) ? 2 : 1;
                targetBottom = tokenBottom + (distance * 70.0);
            }
        }
        else
        {
            // Đoạn cuối cùng: đảm bảo khoảng đệm ít nhất 2 dòng chữ bên dưới
            double lineBuffer = Math.Max(50.0, _vm.FontSize * 3.0);
            targetBottom = tokenBottom + lineBuffer;
        }

        // Đảm bảo khoảng đệm tối thiểu 2 dòng chữ bên dưới vị trí token hiện tại
        double minBuffer = Math.Max(50.0, _vm.FontSize * 3.0);
        if (targetBottom < tokenBottom + minBuffer)
        {
            targetBottom = tokenBottom + minBuffer;
        }

        double bottomMargin = 12.0;
        double topMargin = 16.0;

        // Nếu targetBottom tràn qua đáy viewport, cuộn xuống để hiển thị
        double overflowBottom = targetBottom - (viewportHeight - bottomMargin);

        if (overflowBottom > 0.5)
        {
            double delta = overflowBottom;

            // Phòng vệ: Không bao giờ cuộn đẩy vị trí tokenTop vượt quá mép trên (topMargin)
            if (tokenTop - delta < topMargin)
            {
                delta = tokenTop - topMargin;
            }

            if (delta > 0.5)
            {
                double maxOffsetY = Math.Max(0, _scrollViewer.Extent.Height - viewportHeight);
                double newOffsetY = Math.Min(maxOffsetY, Math.Max(0, _scrollViewer.Offset.Y + delta));
                if (Math.Abs(newOffsetY - _scrollViewer.Offset.Y) > 0.5)
                {
                    _scrollViewer.Offset = new Vector(_scrollViewer.Offset.X, newOffsetY);
                }
            }
        }
        else if (tokenTop < topMargin)
        {
            // Token bị khuất ở phía trên (ví dụ khi tua ngược video hoặc click chọn ngược)
            double delta = tokenTop - topMargin;
            double newOffsetY = Math.Max(0, _scrollViewer.Offset.Y + delta);
            if (Math.Abs(newOffsetY - _scrollViewer.Offset.Y) > 0.5)
            {
                _scrollViewer.Offset = new Vector(_scrollViewer.Offset.X, newOffsetY);
            }
        }
    }

    private void ShowToast(string message)
    {
        _toastCts?.Cancel();
        _toastCts = new CancellationTokenSource();
        var token = _toastCts.Token;

        _toastText.Text = message;
        _toastBorder.IsVisible = true;

        Task.Delay(2500, token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                Dispatcher.UIThread.Post(() => _toastBorder.IsVisible = false);
            }
        }, TaskScheduler.Default);
    }

    private void ShowMakeKaraokeDialog()
    {
        if (_vm.Paragraphs.Count == 0)
        {
            _vm.ShowToast(ContinuousProseStrings.NoParagraphsToConvert);
            return;
        }

        if (_karaokeDialog != null)
        {
            _karaokeDialog.Activate();
            return;
        }

        _karaokeDialog = new MakeKaraokeSentenceWindow(_vm);
        _karaokeDialog.Closed += (_, _) => _karaokeDialog = null;
        _karaokeDialog.Show(this);
    }

    private static void StyleWhiteComboBox(ComboBox cb)
    {
        try
        {
            var darkText = new SolidColorBrush(Color.Parse("#1E1E1E"));
            var whiteBg = Brushes.White;
            var hoverBg = new SolidColorBrush(Color.Parse("#F8F9FA"));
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

            cb.ItemTemplate = new FuncDataTemplate<string>((item, _) => new TextBlock
            {
                Text = item,
                Foreground = darkText,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }
        catch
        {
            // Graceful fallback to prevent window initialization failure
        }
    }

    private static void StyleWhiteTextBox(TextBox tb)
    {
        try
        {
            var darkText = new SolidColorBrush(Color.Parse("#1E1E1E"));
            var whiteBg = Brushes.White;
            var hoverBg = new SolidColorBrush(Color.Parse("#FDFDFD"));
            var focusBg = Brushes.White;
            var placeholderBrush = new SolidColorBrush(Color.Parse("#71717A"));
            var borderBrush = new SolidColorBrush(Color.Parse("#D4D4D4"));
            var borderHoverBrush = new SolidColorBrush(Color.Parse("#A1A1AA"));
            var borderFocusBrush = new SolidColorBrush(Color.Parse("#0078D4"));

            tb.Background = whiteBg;
            tb.Foreground = darkText;
            tb.CaretBrush = darkText;
            tb.BorderBrush = borderBrush;

            ResourceDictionary CreateDict() => new()
            {
                ["TextControlBackground"] = whiteBg,
                ["TextControlBackgroundPointerOver"] = hoverBg,
                ["TextControlBackgroundFocused"] = focusBg,
                ["TextControlForeground"] = darkText,
                ["TextControlForegroundPointerOver"] = darkText,
                ["TextControlForegroundFocused"] = darkText,
                ["TextControlPlaceholderForeground"] = placeholderBrush,
                ["TextControlPlaceholderForegroundPointerOver"] = placeholderBrush,
                ["TextControlPlaceholderForegroundFocused"] = placeholderBrush,
                ["TextControlBorderBrush"] = borderBrush,
                ["TextControlBorderBrushPointerOver"] = borderHoverBrush,
                ["TextControlBorderBrushFocused"] = borderFocusBrush,
            };

            tb.Resources.ThemeDictionaries[ThemeVariant.Dark] = CreateDict();
            tb.Resources.ThemeDictionaries[ThemeVariant.Light] = CreateDict();

            var directDict = CreateDict();
            foreach (var (k, v) in directDict)
            {
                tb.Resources[k] = v;
            }
        }
        catch
        {
            // Graceful fallback to prevent window initialization failure
        }
    }
}
