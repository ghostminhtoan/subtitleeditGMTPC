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
using Avalonia.Threading;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.ContinuousProse;

public class MakeKaraokeSentenceWindow : Window
{
    private readonly ContinuousProseViewModel _vm;
    private readonly List<KaraokeSentenceItem> _items;
    private readonly List<ComboBox> _itemComboBoxes = new();
    private readonly List<CheckBox> _itemCheckBoxes = new();

    private readonly ComboBox _cmbTagStyle;
    private readonly ComboBox _cmbPreviewLine;
    private readonly CheckBox _chkPreviewEffect;
    private readonly CheckBox _chkLoopPreview;
    private readonly TextBox _txtLineRange;
    private readonly CheckBox _chkFillGaps;
    private readonly CheckBox _chkEnsureAssStyle;
    private readonly TextBlock _txtStats;
    private readonly TextBox _txtPreview;
    private readonly TabControl _tabControl;

    // Hover Preview UI controls
    private readonly Border _previewEffectCard;
    private readonly TextBlock _txtHoverTitle;
    private readonly TextBox _txtHoverDialogue;
    private readonly DispatcherTimer _hoverTimer;
    private bool _isHoveringOnCombo;
    private bool _hasApplied;

    public MakeKaraokeSentenceWindow(ContinuousProseViewModel vm)
    {
        _vm = vm;
        _vm.IsSuspendedForPreview = true;
        _items = _vm.GetKaraokeSentenceItems();
        _vm.BackupOriginalSubtitleLines();

        Title = ContinuousProseStrings.MakeKaraokeTitle;
        Width = 940;
        Height = 670;
        MinWidth = 740;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = true;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse("#1E1E1E"));

        _hoverTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2),
        };
        _hoverTimer.Tick += OnHoverTimerTick;

        var rootGrid = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Header
                new RowDefinition { Height = GridLength.Auto }, // Options Card
                new RowDefinition { Height = GridLength.Auto }, // Live Hover Preview Card
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Main Tabs (Lines vs Preview)
                new RowDefinition { Height = GridLength.Auto }, // Bottom Buttons
            }
        };

        // --- ROW 0: HEADER ---
        var headerPanel = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 10),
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

        // --- ROW 1: OPTIONS & SCOPE CARD ---
        var optionsCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#333337")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(14, 10),
            Margin = new Thickness(0, 0, 0, 10),
        };

        var optionsPanel = new StackPanel { Spacing = 8 };

        // Row 1A: Default Karaoke Effect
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
            Width = 190,
        };
        tagStyleRow.Children.Add(lblTag);

        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        _cmbTagStyle = new ComboBox
        {
            Width = 460,
            ItemsSource = effects,
            SelectedIndex = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StyleWhiteComboBox(_cmbTagStyle);

        _cmbTagStyle.PointerEntered += (_, _) => OnComboBoxPointerEntered();
        _cmbTagStyle.PointerExited += (_, _) => OnComboBoxPointerExited();
        _cmbTagStyle.DropDownOpened += (_, _) => OnComboBoxDropDownOpened();
        _cmbTagStyle.DropDownClosed += (_, _) => OnComboBoxDropDownClosed();
        _cmbTagStyle.SelectionChanged += (_, _) => OnComboBoxSelectionChanged();
        tagStyleRow.Children.Add(_cmbTagStyle);

        optionsPanel.Children.Add(tagStyleRow);

        // Row 1B: Preview Checkbox & Target Preview Line Selector
        var previewControlRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _chkPreviewEffect = new CheckBox
        {
            Content = ContinuousProseStrings.PreviewEffectCheck,
            IsChecked = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _chkPreviewEffect.IsCheckedChanged += (_, _) =>
        {
            if (_chkPreviewEffect.IsChecked != true)
            {
                _hoverTimer.Stop();
                if (_previewEffectCard != null)
                {
                    _previewEffectCard.IsVisible = false;
                }
                _vm.RestoreOriginalSubtitleLines();
            }
        };
        previewControlRow.Children.Add(_chkPreviewEffect);

        var lblPreviewLine = new TextBlock
        {
            Text = ContinuousProseStrings.PreviewLineLabel,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        previewControlRow.Children.Add(lblPreviewLine);

        var previewLineOptions = _items.Select(it =>
        {
            var text = it.PlainText.Length > 26 ? it.PlainText[..26] + "..." : it.PlainText;
            return $"#{it.Index} [{FormatAssTime(it.StartTime)}]: {text}";
        }).ToList();

        _cmbPreviewLine = new ComboBox
        {
            Width = 260,
            ItemsSource = previewLineOptions,
            SelectedIndex = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StyleWhiteComboBox(_cmbPreviewLine);
        _cmbPreviewLine.SelectionChanged += (_, _) =>
        {
            _vm.RestoreOriginalSubtitleLines();
            if (_chkPreviewEffect.IsChecked == true && _previewEffectCard != null && _previewEffectCard.IsVisible)
            {
                TriggerHoverEffectPreview();
            }
        };
        previewControlRow.Children.Add(_cmbPreviewLine);

        _chkLoopPreview = new CheckBox
        {
            Content = "🔁 Loop preview",
            IsChecked = false,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
        };
        _chkLoopPreview.IsCheckedChanged += (_, _) =>
        {
            if (_previewEffectCard != null && _previewEffectCard.IsVisible)
            {
                ReplayPreviewOnVideo();
            }
        };
        previewControlRow.Children.Add(_chkLoopPreview);

        optionsPanel.Children.Add(previewControlRow);

        // Row 1C: Target Lines & Assign Tools
        var assignRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var lblRange = new TextBlock
        {
            Text = ContinuousProseStrings.TargetLinesLabel,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
            VerticalAlignment = VerticalAlignment.Center,
            Width = 190,
        };
        assignRow.Children.Add(lblRange);

        _txtLineRange = new TextBox
        {
            Width = 160,
            PlaceholderText = ContinuousProseStrings.RangePlaceholder,
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.Parse("#1A1A1A")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#333337")),
            Padding = new Thickness(6, 4),
        };
        assignRow.Children.Add(_txtLineRange);

        var btnAssign = UiUtil.MakeButton(ContinuousProseStrings.AssignToLinesButton);
        btnAssign.Background = new SolidColorBrush(Color.Parse("#0E639C"));
        btnAssign.Foreground = Brushes.White;
        btnAssign.Padding = new Thickness(10, 4);
        btnAssign.Click += (_, _) => OnAssignEffectToLines();
        assignRow.Children.Add(btnAssign);

        var btnReset = UiUtil.MakeButton(ContinuousProseStrings.ResetLineEffectsButton);
        btnReset.Padding = new Thickness(10, 4);
        btnReset.Click += (_, _) => OnResetLineEffects();
        assignRow.Children.Add(btnReset);

        var btnSelectAll = UiUtil.MakeButton(ContinuousProseStrings.SelectAllLinesButton);
        btnSelectAll.Padding = new Thickness(8, 4);
        btnSelectAll.Click += (_, _) => SetAllLinesSelected(true);
        assignRow.Children.Add(btnSelectAll);

        var btnDeselectAll = UiUtil.MakeButton(ContinuousProseStrings.DeselectAllLinesButton);
        btnDeselectAll.Padding = new Thickness(8, 4);
        btnDeselectAll.Click += (_, _) => SetAllLinesSelected(false);
        assignRow.Children.Add(btnDeselectAll);

        var btnAlternate = UiUtil.MakeButton("⚡ Xen kẽ");
        btnAlternate.Padding = new Thickness(8, 4);
        btnAlternate.Click += (_, _) => OnAlternateEffects();
        assignRow.Children.Add(btnAlternate);

        var btnShuffle = UiUtil.MakeButton("🎲 Ngẫu nhiên");
        btnShuffle.Padding = new Thickness(8, 4);
        btnShuffle.Click += (_, _) => OnShuffleEffects();
        assignRow.Children.Add(btnShuffle);

        var presetOptions = new List<string>
        {
            "Presets ▾",
            "1. 🌊 Dynamic Wave (Wave Pop & Step Jump)",
            "2. ⚡ Cyberpunk (Neon Flash & Glitch Shake)",
            "3. 🎬 Gentle Cinema (Cinema Rise & Soft Glow)",
            "4. 🗣 Expressive Dialogue (Italic & Kerning)",
            "5. 💥 Punchy Impact (Shockwave & Mech Press)"
        };
        var cmbPresets = new ComboBox
        {
            Width = 195,
            ItemsSource = presetOptions,
            SelectedIndex = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StyleWhiteComboBox(cmbPresets);
        cmbPresets.SelectionChanged += (_, _) =>
        {
            if (cmbPresets.SelectedIndex > 0)
            {
                OnApplyPreset(cmbPresets.SelectedIndex);
                cmbPresets.SelectedIndex = 0;
            }
        };
        assignRow.Children.Add(cmbPresets);

        optionsPanel.Children.Add(assignRow);

        // Row 1D: Gap Handling & Style Checkboxes
        var checkBoxesRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 20,
            Margin = new Thickness(0, 2, 0, 0),
        };

        _chkFillGaps = new CheckBox
        {
            Content = ContinuousProseStrings.FillGapsCheck,
            IsChecked = true,
        };
        _chkFillGaps.IsCheckedChanged += (_, _) => UpdatePreview();
        checkBoxesRow.Children.Add(_chkFillGaps);

        _chkEnsureAssStyle = new CheckBox
        {
            Content = ContinuousProseStrings.EnsureAssStyleCheck,
            IsChecked = false,
        };
        checkBoxesRow.Children.Add(_chkEnsureAssStyle);

        optionsPanel.Children.Add(checkBoxesRow);

        optionsCard.Child = optionsPanel;
        Grid.SetRow(optionsCard, 1);
        rootGrid.Children.Add(optionsCard);

        // --- ROW 2: LIVE HOVER PREVIEW CARD (SHOWS RENDERED KARAOKE EFFECT) ---
        _previewEffectCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#161B22")),
            BorderBrush = new SolidColorBrush(Color.Parse("#0E639C")),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 8),
            Margin = new Thickness(0, 0, 0, 10),
            IsVisible = false,
        };

        var previewCardLayout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Title + Buttons
                new RowDefinition { Height = GridLength.Auto }, // ASS Dialogue TextBox
            }
        };

        var previewCardHeader = new Grid
        {
            Margin = new Thickness(0, 0, 0, 6),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto },
            }
        };

        _txtHoverTitle = new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.Parse("#38BDF8")),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_txtHoverTitle, 0);
        previewCardHeader.Children.Add(_txtHoverTitle);

        var previewActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
        };

        var btnReplayVideo = UiUtil.MakeButton(ContinuousProseStrings.PlayOnVideoButton);
        btnReplayVideo.Background = new SolidColorBrush(Color.Parse("#238636"));
        btnReplayVideo.Foreground = Brushes.White;
        btnReplayVideo.Padding = new Thickness(8, 3);
        btnReplayVideo.Click += (_, _) => ReplayPreviewOnVideo();
        previewActions.Children.Add(btnReplayVideo);

        var btnClosePreview = UiUtil.MakeButton(ContinuousProseStrings.ClosePreviewButton);
        btnClosePreview.Padding = new Thickness(8, 3);
        btnClosePreview.Click += (_, _) => _previewEffectCard.IsVisible = false;
        previewActions.Children.Add(btnClosePreview);

        Grid.SetColumn(previewActions, 1);
        previewCardHeader.Children.Add(previewActions);

        Grid.SetRow(previewCardHeader, 0);
        previewCardLayout.Children.Add(previewCardHeader);

        _txtHoverDialogue = new TextBox
        {
            IsReadOnly = true,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            FontSize = 12,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.Wrap,
            Background = new SolidColorBrush(Color.Parse("#0D1117")),
            Foreground = new SolidColorBrush(Color.Parse("#7EE787")), // Terminal Green
            BorderBrush = new SolidColorBrush(Color.Parse("#30363D")),
            Padding = new Thickness(6, 4),
            MaxHeight = 70,
        };
        Grid.SetRow(_txtHoverDialogue, 1);
        previewCardLayout.Children.Add(_txtHoverDialogue);

        _previewEffectCard.Child = previewCardLayout;
        Grid.SetRow(_previewEffectCard, 2);
        rootGrid.Children.Add(_previewEffectCard);

        // --- ROW 3: TABS (LINES LIST VS ASS PREVIEW) ---
        _tabControl = new TabControl
        {
            Margin = new Thickness(0, 0, 0, 10),
        };

        // TAB 1: LINES LIST
        var linesTabItem = new TabItem
        {
            Header = ContinuousProseStrings.SelectLinesTab,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
        };

        var linesScroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };

        var linesContainer = new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(0, 6, 8, 6),
        };

        PopulateLinesList(linesContainer);
        linesScroll.Content = linesContainer;
        linesTabItem.Content = linesScroll;
        _tabControl.Items.Add(linesTabItem);

        // TAB 2: ASS PREVIEW
        var previewTabItem = new TabItem
        {
            Header = ContinuousProseStrings.PreviewTab,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
        };

        var previewPanel = new Grid
        {
            Margin = new Thickness(0, 6, 0, 0),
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
            Foreground = new SolidColorBrush(Color.Parse("#38BDF8")), // Sky blue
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

        previewTabItem.Content = previewPanel;
        _tabControl.Items.Add(previewTabItem);

        Grid.SetRow(_tabControl, 3);
        rootGrid.Children.Add(_tabControl);

        // --- ROW 4: BOTTOM BUTTONS ---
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

        Grid.SetRow(buttonPanel, 4);
        rootGrid.Children.Add(buttonPanel);

        Content = rootGrid;

        Action onRebuildUi = () => Avalonia.Threading.Dispatcher.UIThread.Post(UpdatePreview);
        _vm.OnRequestRebuildUi += onRebuildUi;
        Closed += (_, _) =>
        {
            _hoverTimer.Stop();
            _vm.OnRequestRebuildUi -= onRebuildUi;
            _vm.IsSuspendedForPreview = false;
            if (!_hasApplied)
            {
                _vm.RestoreOriginalSubtitleLines();
            }
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Space)
            {
                var focused = FocusManager?.GetFocusedElement();
                if (focused is not TextBox)
                {
                    ReplayPreviewOnVideo();
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Up)
            {
                var focused = FocusManager?.GetFocusedElement();
                if (focused is not TextBox && _items.Count > 0)
                {
                    int prevIdx = Math.Max(0, _cmbPreviewLine.SelectedIndex - 1);
                    if (prevIdx != _cmbPreviewLine.SelectedIndex)
                    {
                        _cmbPreviewLine.SelectedIndex = prevIdx;
                    }
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Down)
            {
                var focused = FocusManager?.GetFocusedElement();
                if (focused is not TextBox && _items.Count > 0)
                {
                    int nextIdx = Math.Min(_items.Count - 1, _cmbPreviewLine.SelectedIndex + 1);
                    if (nextIdx != _cmbPreviewLine.SelectedIndex)
                    {
                        _cmbPreviewLine.SelectedIndex = nextIdx;
                    }
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Z && e.KeyModifiers == KeyModifiers.Control)
            {
                _vm.RequestUndo?.Invoke();
                e.Handled = true;
                return;
            }

            if ((e.Key == Key.Y && e.KeyModifiers == KeyModifiers.Control) ||
                (e.Key == Key.Z && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)))
            {
                _vm.RequestRedo?.Invoke();
                e.Handled = true;
                return;
            }
        };

        UpdatePreview();
    }

    private void OnComboBoxPointerEntered()
    {
        _isHoveringOnCombo = true;
        StartHoverTimer();
    }

    private void OnComboBoxPointerExited()
    {
        _isHoveringOnCombo = false;
        if (!_cmbTagStyle.IsDropDownOpen)
        {
            _hoverTimer.Stop();
        }
    }

    private void OnComboBoxDropDownOpened()
    {
        _hoverTimer.Stop();
    }

    private void OnComboBoxDropDownClosed()
    {
        if (_chkPreviewEffect.IsChecked == true)
        {
            StartHoverTimer();
        }
    }

    private void OnComboBoxSelectionChanged()
    {
        _vm.RestoreOriginalSubtitleLines();
        UpdatePreview();
        if (_chkPreviewEffect.IsChecked == true && _isHoveringOnCombo)
        {
            StartHoverTimer();
        }
    }

    private void StartHoverTimer()
    {
        if (_chkPreviewEffect.IsChecked != true)
        {
            return;
        }

        _hoverTimer.Stop();
        _hoverTimer.Start();
    }

    private void OnHoverTimerTick(object? sender, EventArgs e)
    {
        _hoverTimer.Stop();
        TriggerHoverEffectPreview();
    }

    private void TriggerHoverEffectPreview()
    {
        if (_chkPreviewEffect.IsChecked != true || _items.Count == 0)
        {
            return;
        }

        // Hoàn tác các dòng phụ đề trước đó về nguyên bản trước khi tạo preview mới
        _vm.RestoreOriginalSubtitleLines();

        var effect = GetSelectedEffect();
        int targetIdx = _cmbPreviewLine.SelectedIndex;
        if (targetIdx < 0 || targetIdx >= _items.Count)
        {
            targetIdx = 0;
        }

        var targetItem = _items[targetIdx];
        var sentence = _vm.GenerateKaraokeSentenceForItem(targetItem, effect, _chkFillGaps.IsChecked == true);

        // Update in-window hover preview box
        _txtHoverTitle.Text = ContinuousProseStrings.HoverPreviewTitle(targetItem.Index, effect.DisplayName);
        _txtHoverDialogue.Text = $"Dialogue: 0,{FormatAssTime(sentence.StartTime)},{FormatAssTime(sentence.EndTime)},Default,,0,0,0,,{sentence.KaraokeText}";
        _previewEffectCard.IsVisible = true;

        // Play/preview on video player if available
        _vm.RequestPreviewOnVideoPlayer?.Invoke(targetItem, sentence.KaraokeText, _chkLoopPreview.IsChecked == true);

        _vm.ShowToast($"Preview #{targetItem.Index}: {effect.DisplayName}");
    }

    private void ReplayPreviewOnVideo()
    {
        if (_items.Count == 0)
        {
            return;
        }

        // Hoàn tác các dòng phụ đề trước đó về nguyên bản trước khi phát lại
        _vm.RestoreOriginalSubtitleLines();

        var effect = GetSelectedEffect();
        int targetIdx = _cmbPreviewLine.SelectedIndex;
        if (targetIdx < 0 || targetIdx >= _items.Count)
        {
            targetIdx = 0;
        }

        var targetItem = _items[targetIdx];
        var sentence = _vm.GenerateKaraokeSentenceForItem(targetItem, effect, _chkFillGaps.IsChecked == true);

        _txtHoverDialogue.Text = $"Dialogue: 0,{FormatAssTime(sentence.StartTime)},{FormatAssTime(sentence.EndTime)},Default,,0,0,0,,{sentence.KaraokeText}";
        _vm.RequestPreviewOnVideoPlayer?.Invoke(targetItem, sentence.KaraokeText, _chkLoopPreview.IsChecked == true);
        _vm.ShowToast($"Preview #{targetItem.Index}: {effect.DisplayName}");
    }

    private void PopulateLinesList(StackPanel container)
    {
        container.Children.Clear();
        _itemComboBoxes.Clear();
        _itemCheckBoxes.Clear();

        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();

        var lineEffectOptions = new List<object> { ContinuousProseStrings.DefaultEffectOption };
        lineEffectOptions.AddRange(effects);

        for (int i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            int capturedIndex = i;

            var rowBorder = new Border
            {
                Background = new SolidColorBrush(Color.Parse(i % 2 == 0 ? "#252526" : "#202022")),
                BorderBrush = new SolidColorBrush(Color.Parse("#2D2D30")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4),
            };

            var rowGrid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = GridLength.Auto }, // CheckBox
                    new ColumnDefinition { Width = new GridLength(45) }, // #Index
                    new ColumnDefinition { Width = new GridLength(170) }, // Time
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, // PlainText
                    new ColumnDefinition { Width = new GridLength(300) }, // ComboBox
                }
            };

            var chk = new CheckBox
            {
                IsChecked = item.IsSelected,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            };
            chk.IsCheckedChanged += (_, _) => item.IsSelected = chk.IsChecked == true;
            _itemCheckBoxes.Add(chk);
            Grid.SetColumn(chk, 0);
            rowGrid.Children.Add(chk);

            var txtIndex = new TextBlock
            {
                Text = $"#{item.Index}",
                Foreground = new SolidColorBrush(Color.Parse("#38BDF8")),
                FontWeight = FontWeight.Bold,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(txtIndex, 1);
            rowGrid.Children.Add(txtIndex);

            var txtTime = new TextBlock
            {
                Text = $"{FormatAssTime(item.StartTime)} ➔ {FormatAssTime(item.EndTime)}",
                Foreground = new SolidColorBrush(Color.Parse("#A1A1AA")),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            Grid.SetColumn(txtTime, 2);
            rowGrid.Children.Add(txtTime);

            var txtContent = new TextBlock
            {
                Text = item.PlainText,
                Foreground = new SolidColorBrush(Color.Parse("#E4E4E7")),
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            Grid.SetColumn(txtContent, 3);
            rowGrid.Children.Add(txtContent);

            var cmb = new ComboBox
            {
                ItemsSource = lineEffectOptions,
                SelectedIndex = item.CustomEffect == null ? 0 : effects.FindIndex(e => e.Index == item.CustomEffect.Index) + 1,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            StyleWhiteComboBox(cmb);

            cmb.SelectionChanged += (_, _) =>
            {
                if (cmb.SelectedIndex <= 0)
                {
                    _items[capturedIndex].CustomEffect = null;
                }
                else if (cmb.SelectedIndex - 1 < effects.Count)
                {
                    _items[capturedIndex].CustomEffect = effects[cmb.SelectedIndex - 1];
                }
                UpdatePreview();
            };

            _itemComboBoxes.Add(cmb);
            Grid.SetColumn(cmb, 4);
            rowGrid.Children.Add(cmb);

            // Clicking any row syncs the Preview Line Selector
            rowBorder.PointerPressed += (_, _) =>
            {
                if (capturedIndex >= 0 && capturedIndex < _items.Count)
                {
                    _vm.RestoreOriginalSubtitleLines();
                    _cmbPreviewLine.SelectedIndex = capturedIndex;
                    if (_chkPreviewEffect.IsChecked == true && _previewEffectCard.IsVisible)
                    {
                        TriggerHoverEffectPreview();
                    }
                }
            };

            rowBorder.Child = rowGrid;
            container.Children.Add(rowBorder);
        }
    }

    private void SetAllLinesSelected(bool isSelected)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            _items[i].IsSelected = isSelected;
            if (i < _itemCheckBoxes.Count)
            {
                _itemCheckBoxes[i].IsChecked = isSelected;
            }
        }
    }

    private static HashSet<int> ParseLineRange(string? input, int maxLines)
    {
        var result = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(input))
        {
            return result;
        }

        var parts = input.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (trimmed.Contains('-'))
            {
                var rangeParts = trimmed.Split('-');
                if (rangeParts.Length == 2 &&
                    int.TryParse(rangeParts[0], out int start) &&
                    int.TryParse(rangeParts[1], out int end))
                {
                    int min = Math.Max(1, Math.Min(start, end));
                    int max = Math.Min(maxLines, Math.Max(start, end));
                    for (int i = min; i <= max; i++)
                    {
                        result.Add(i);
                    }
                }
            }
            else if (int.TryParse(trimmed, out int num))
            {
                if (num >= 1 && num <= maxLines)
                {
                    result.Add(num);
                }
            }
        }
        return result;
    }

    private void OnAssignEffectToLines()
    {
        var targetIndices = ParseLineRange(_txtLineRange.Text, _items.Count);
        if (targetIndices.Count == 0)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSelected)
                {
                    targetIndices.Add(_items[i].Index);
                }
            }
        }

        if (targetIndices.Count == 0)
        {
            _vm.ShowToast("Vui lòng nhập khoảng dòng (VD: 1-5, 8) hoặc tích chọn các câu trong danh sách!");
            return;
        }

        var selectedEffect = GetSelectedEffect();
        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        int effectOptionIndex = effects.FindIndex(e => e.Index == selectedEffect.Index) + 1;

        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (targetIndices.Contains(_items[i].Index))
            {
                _items[i].CustomEffect = selectedEffect;
                if (i < _itemComboBoxes.Count && effectOptionIndex > 0)
                {
                    _itemComboBoxes[i].SelectedIndex = effectOptionIndex;
                }
                count++;
            }
        }

        UpdatePreview();
        _vm.ShowToast(ContinuousProseStrings.LineAssignedToast(count));
    }

    private void OnResetLineEffects()
    {
        var targetIndices = ParseLineRange(_txtLineRange.Text, _items.Count);
        if (targetIndices.Count == 0)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSelected)
                {
                    targetIndices.Add(_items[i].Index);
                }
            }
        }

        bool resetAll = targetIndices.Count == 0;
        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (resetAll || targetIndices.Contains(_items[i].Index))
            {
                _items[i].CustomEffect = null;
                if (i < _itemComboBoxes.Count)
                {
                    _itemComboBoxes[i].SelectedIndex = 0;
                }
                count++;
            }
        }

        UpdatePreview();
        _vm.ShowToast(ContinuousProseStrings.LineResetToast(count));
    }

    private void OnAlternateEffects()
    {
        var targetIndices = ParseLineRange(_txtLineRange.Text, _items.Count);
        if (targetIndices.Count == 0)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSelected)
                {
                    targetIndices.Add(_items[i].Index);
                }
            }
        }

        bool applyAll = targetIndices.Count == 0;
        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        if (effects.Count == 0) return;

        var effectA = GetSelectedEffect();
        var effectB = effects.FirstOrDefault(e => e.Index != effectA.Index) ?? effectA;

        int optIdxA = effects.FindIndex(e => e.Index == effectA.Index) + 1;
        int optIdxB = effects.FindIndex(e => e.Index == effectB.Index) + 1;

        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (applyAll || targetIndices.Contains(_items[i].Index))
            {
                var chosenEffect = (count % 2 == 0) ? effectA : effectB;
                var chosenOptIdx = (count % 2 == 0) ? optIdxA : optIdxB;

                _items[i].CustomEffect = chosenEffect;
                if (i < _itemComboBoxes.Count && chosenOptIdx > 0)
                {
                    _itemComboBoxes[i].SelectedIndex = chosenOptIdx;
                }
                count++;
            }
        }

        UpdatePreview();
        _vm.ShowToast($"Đã áp dụng xen kẽ hiệu ứng cho {count} câu!");
    }

    private void OnShuffleEffects()
    {
        var targetIndices = ParseLineRange(_txtLineRange.Text, _items.Count);
        if (targetIndices.Count == 0)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSelected)
                {
                    targetIndices.Add(_items[i].Index);
                }
            }
        }

        bool applyAll = targetIndices.Count == 0;
        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        if (effects.Count == 0) return;

        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (applyAll || targetIndices.Contains(_items[i].Index))
            {
                int rIdx = Random.Shared.Next(effects.Count);
                var eff = effects[rIdx];
                _items[i].CustomEffect = eff;
                if (i < _itemComboBoxes.Count)
                {
                    _itemComboBoxes[i].SelectedIndex = rIdx + 1;
                }
                count++;
            }
        }

        UpdatePreview();
        _vm.ShowToast($"Đã phân bổ ngẫu nhiên hiệu ứng cho {count} câu!");
    }

    private void OnApplyPreset(int presetIndex)
    {
        var targetIndices = ParseLineRange(_txtLineRange.Text, _items.Count);
        if (targetIndices.Count == 0)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].IsSelected)
                {
                    targetIndices.Add(_items[i].Index);
                }
            }
        }

        bool applyAll = targetIndices.Count == 0;
        var effects = ContinuousProseViewModel.GetAvailableKaraokeEffects();
        if (effects.Count == 0) return;

        // Cặp hiệu ứng (IndexA, IndexB) theo presetIndex (1..5)
        (int idxA, int idxB) = presetIndex switch
        {
            1 => (0, 1),   // 🌊 Dynamic Wave: Wave Pop & Wave Jump
            2 => (15, 13), // ⚡ Cyberpunk: Glitch Jitter & Ghosting Reveal
            3 => (18, 12), // 🎬 Gentle Cinema: Cinema Slow Rise & Soft Glow Bloom
            4 => (9, 8),   // 🗣 Expressive Dialogue: Italic Surge & Kerning Breathe
            5 => (11, 3),  // 💥 Punchy Impact: Border Shockwave & Mechanical Press
            _ => (0, 1)
        };

        var effectA = effects.FirstOrDefault(e => e.Index == idxA) ?? effects[0];
        var effectB = effects.FirstOrDefault(e => e.Index == idxB) ?? effects[Math.Min(1, effects.Count - 1)];

        int optIdxA = effects.FindIndex(e => e.Index == effectA.Index) + 1;
        int optIdxB = effects.FindIndex(e => e.Index == effectB.Index) + 1;

        int count = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (applyAll || targetIndices.Contains(_items[i].Index))
            {
                var chosenEffect = (count % 2 == 0) ? effectA : effectB;
                var chosenOptIdx = (count % 2 == 0) ? optIdxA : optIdxB;

                _items[i].CustomEffect = chosenEffect;
                if (i < _itemComboBoxes.Count && chosenOptIdx > 0)
                {
                    _itemComboBoxes[i].SelectedIndex = chosenOptIdx;
                }
                count++;
            }
        }

        UpdatePreview();
        _vm.ShowToast($"Đã áp dụng preset cho {count} câu!");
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
        var defaultEffect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var sentences = _vm.GenerateKaraokeSentences(defaultEffect, fillGaps, _items);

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
        _hasApplied = true;
        _vm.IsSuspendedForPreview = false;
        _vm.RestoreOriginalSubtitleLines();
        var defaultEffect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

        _vm.ApplyKaraokeToGrid(defaultEffect, fillGaps, ensureStyle, _items);
        _vm.ShowToast(ContinuousProseStrings.KaraokeAppliedSuccess(_items.Count));
    }

    private async Task OnCopy()
    {
        var defaultEffect = GetSelectedEffect();
        var fillGaps = _chkFillGaps.IsChecked == true;
        var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

        await _vm.CopyKaraokeSentencesAsync(defaultEffect, fillGaps, ensureStyle, this, _items);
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
            var defaultEffect = GetSelectedEffect();
            var fillGaps = _chkFillGaps.IsChecked == true;
            var ensureStyle = _chkEnsureAssStyle.IsChecked == true;

            var content = _vm.GenerateFullAssContent(defaultEffect, fillGaps, ensureStyle, _items);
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
