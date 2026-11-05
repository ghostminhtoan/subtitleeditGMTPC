using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftWindow
{
    private static TextBox MakeSimpleTextBox(double width, string bindingProp)
    {
        var tb = new TextBox
        {
            Width = width,
            Height = 28,
            Background = new SolidColorBrush(Color.Parse("#2D2D2D")),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#404040")),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4, 2),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        tb.Bind(TextBox.TextProperty, new Binding(bindingProp) { Mode = BindingMode.TwoWay });
        return tb;
    }

    private TabItem CreateSubTab(TabControl parentTabControl, string title, Control content)
    {
        var headerBlock = new TextBlock
        {
            Text = title,
            FontSize = 12.0,
            Foreground = new SolidColorBrush(Color.Parse("#D4D4D4")),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var tabItem = new TabItem
        {
            Header = headerBlock,
            Tag = title,
            Content = content,
            Padding = new Thickness(10, 6),
        };

        tabItem.PointerEntered += (_, _) =>
        {
            if (parentTabControl.SelectedItem != tabItem)
            {
                headerBlock.Foreground = Brushes.White;
            }
        };

        tabItem.PointerExited += (_, _) =>
        {
            if (parentTabControl.SelectedItem != tabItem)
            {
                headerBlock.Foreground = new SolidColorBrush(Color.Parse("#D4D4D4"));
            }
        };

        return tabItem;
    }

    private void ApplyDarkSubTabControlStyles(TabControl tc)
    {
        tc.Background = new SolidColorBrush(Color.Parse("#1E1E1E"));
        tc.BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42"));
        tc.BorderThickness = new Thickness(1);
        tc.HorizontalAlignment = HorizontalAlignment.Stretch;
        tc.VerticalAlignment = VerticalAlignment.Stretch;

        tc.Styles.Add(new Style(x => x.OfType<TabItem>())
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, new SolidColorBrush(Color.Parse("#D4D4D4"))),
                new Setter(TabItem.FontSizeProperty, 12.0),
            }
        });
        tc.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":selected"))
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, new SolidColorBrush(Color.Parse("#38B6FF"))),
                new Setter(TabItem.FontWeightProperty, FontWeight.Bold),
            }
        });
        tc.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, Brushes.White),
            }
        });

        tc.SelectionChanged += (_, _) =>
        {
            foreach (var item in tc.Items)
            {
                if (item is TabItem ti && ti.Header is TextBlock tb)
                {
                    if (ti == tc.SelectedItem)
                    {
                        tb.Foreground = new SolidColorBrush(Color.Parse("#38B6FF"));
                        tb.FontWeight = FontWeight.Bold;
                    }
                    else
                    {
                        tb.Foreground = new SolidColorBrush(Color.Parse("#D4D4D4"));
                        tb.FontWeight = FontWeight.Normal;
                    }
                }
            }
        };
    }

    // =========================================================================
    // 1. TAB: HARDWARE INFO
    // =========================================================================
    private Control MakeHardwareInfoTab(SubtitleDraftViewModel vm)
    {
        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(8)
        };

        var topBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var btnRefresh = UiUtil.MakeButton("🔄 Tải / Cập nhật thông tin phần cứng", vm.RefreshHardwareInfoCommand);
        btnRefresh.Padding = new Thickness(12, 6);
        btnRefresh.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRefresh.Foreground = Brushes.White;

        topBar.Children.Add(btnRefresh);
        root.Add(topBar, 0, 0);

        var gridCards = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };

        Control MakeHwCard(string title, string bindingProp, IRelayCommand? copyCmd)
        {
            var pnl = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#252526")),
                BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10),
                Margin = new Thickness(4)
            };

            var g = new Grid
            {
                RowDefinitions =
                {
                    new RowDefinition { Height = GridLength.Auto },
                    new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
                }
            };

            var header = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                    new ColumnDefinition { Width = GridLength.Auto }
                },
                Margin = new Thickness(0, 0, 0, 6)
            };

            var lbl = new TextBlock
            {
                Text = title,
                FontWeight = FontWeight.Bold,
                Foreground = new SolidColorBrush(Color.Parse("#38B6FF")),
                FontSize = 13
            };
            header.Add(lbl, 0, 0);

            var btnCopy = UiUtil.MakeButton("📋 Copy", copyCmd);
            btnCopy.Padding = new Thickness(8, 2);
            btnCopy.FontSize = 11;
            btnCopy.Background = new SolidColorBrush(Color.Parse("#3E3E42"));
            btnCopy.Foreground = Brushes.White;
            header.Add(btnCopy, 0, 1);

            g.Add(header, 0, 0);

            var tb = CreateEditorTextBox(bindingProp, isReadOnly: true);
            g.Add(tb, 1, 0);

            pnl.Child = g;
            return pnl;
        }

        var cardGpu = MakeHwCard("🎮 Card đồ họa (GPU)", nameof(vm.TxtHwGpu), vm.CopyHwGpuCommand);
        var cardCpu = MakeHwCard("⚡ Bộ xử lý (CPU)", nameof(vm.TxtHwCpu), vm.CopyHwCpuCommand);
        var cardRam = MakeHwCard("💾 Bộ nhớ trong (RAM)", nameof(vm.TxtHwRam), vm.CopyHwRamCommand);
        var cardMb = MakeHwCard("🎛️ Bo mạch chủ (Mainboard)", nameof(vm.TxtHwMainboard), vm.CopyHwMainboardCommand);

        gridCards.Add(cardGpu, 0, 0);
        gridCards.Add(cardCpu, 0, 1);
        gridCards.Add(cardRam, 1, 0);
        gridCards.Add(cardMb, 1, 1);

        root.Add(gridCards, 1, 0);
        return root;
    }

    // =========================================================================
    // 2. TAB: TUTORIALS
    // =========================================================================
    private Control MakeTutorialsTab(SubtitleDraftViewModel vm)
    {
        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(8)
        };

        var topBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8)
        };

        var btnOverview = UiUtil.MakeButton("📖 Giới thiệu", null);
        var btnWorkflow = UiUtil.MakeButton("🔄 Quy trình", null);
        var btnShortcuts = UiUtil.MakeButton("⌨️ Phím tắt", null);

        void HighlightTutorialButton(int idx)
        {
            btnOverview.Background = idx == 0 ? new SolidColorBrush(Color.Parse("#0078D4")) : new SolidColorBrush(Color.Parse("#3E3E42"));
            btnWorkflow.Background = idx == 1 ? new SolidColorBrush(Color.Parse("#0078D4")) : new SolidColorBrush(Color.Parse("#3E3E42"));
            btnShortcuts.Background = idx == 2 ? new SolidColorBrush(Color.Parse("#0078D4")) : new SolidColorBrush(Color.Parse("#3E3E42"));
            btnOverview.Foreground = Brushes.White;
            btnWorkflow.Foreground = Brushes.White;
            btnShortcuts.Foreground = Brushes.White;
        }

        btnOverview.Click += (_, _) =>
        {
            vm.SelectedTutorialCategoryIndex = 0;
            HighlightTutorialButton(0);
        };
        btnWorkflow.Click += (_, _) =>
        {
            vm.SelectedTutorialCategoryIndex = 1;
            HighlightTutorialButton(1);
        };
        btnShortcuts.Click += (_, _) =>
        {
            vm.SelectedTutorialCategoryIndex = 2;
            HighlightTutorialButton(2);
        };

        HighlightTutorialButton(0);

        var btnCopy = UiUtil.MakeButton("📋 Copy tài liệu", vm.CopyTutorialCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#3E3E42"));
        btnCopy.Foreground = Brushes.White;

        topBar.Children.Add(btnOverview);
        topBar.Children.Add(btnWorkflow);
        topBar.Children.Add(btnShortcuts);
        topBar.Children.Add(btnCopy);

        root.Add(topBar, 0, 0);

        var tbViewer = CreateEditorTextBox(nameof(vm.TxtTutorialMarkdown), isReadOnly: true);
        tbViewer.FontFamily = new FontFamily("Consolas, Courier New, monospace");
        root.Add(tbViewer, 1, 0);

        return root;
    }

    // =========================================================================
    // 3. TAB: SUBTITLE TOOLS
    // =========================================================================
    private Control MakeSubtitleToolsMasterTab(SubtitleDraftViewModel vm)
    {
        var tc = new TabControl();
        ApplyDarkSubTabControlStyles(tc);

        // Subtab 1: Dialogue Only
        var pnlDialogue = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        pnlDialogue.Add(MakeEditorPanel("📥 1. Phụ đề gốc (SRT / ASS):", nameof(vm.TxtDialogueInput), badgeBindingProp: nameof(vm.TxtDialogueFormat), actionCmd: vm.LoadFromMainWindowToToolsCommand, actionText: "📥 Nạp từ MainWindow"), 0, 0);
        pnlDialogue.Add(MakeEditorPanel("📤 2. Lời thoại Dialogue (STT & Text):", nameof(vm.TxtDialogueOutput), vm.CopyDialogueOutputCommand, isReadOnly: true), 0, 1);
        pnlDialogue.Add(MakeEditorPanel("✏️ 3. Nhập bản dịch (Tab hoặc theo dòng):", nameof(vm.TxtDialogueManual)), 1, 0);
        pnlDialogue.Add(MakeEditorPanel("📦 4. Phụ đề hoàn chỉnh đã ghép (Merged):", nameof(vm.TxtDialogueMerged), vm.CopyDialogueMergedCommand, isReadOnly: true), 1, 1);

        // Subtab 2: Dialogue Normalize
        var pnlNorm = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        pnlNorm.Add(MakeEditorPanel("📥 1. Input Dialogue:", nameof(vm.TxtDialogueNormInput), null, nameof(vm.TxtDialogueNormCount)), 0, 0);
        pnlNorm.Add(MakeEditorPanel("🔄 2. Ghép câu tự động (§):", nameof(vm.TxtDialogueNormSentence), vm.CopyDialogueNormSentenceCommand, isReadOnly: true), 0, 1);
        pnlNorm.Add(MakeEditorPanel("✏️ 3. Soạn thảo câu (Chỉnh sửa dấu §):", nameof(vm.TxtDialogueNormEdited)), 1, 0);
        pnlNorm.Add(MakeEditorPanel("📤 4. Output Dialogue chuẩn hóa:", nameof(vm.TxtDialogueNormOutput), vm.CopyDialogueNormOutputCommand, isReadOnly: true), 1, 1);

        // Subtab 3: Translate
        var pnlTrans = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        pnlTrans.Add(MakeEditorPanel("📥 1. Phụ đề gốc:", nameof(vm.TxtTransSubInput)), 0, 0);
        pnlTrans.Add(MakeEditorPanel("🤖 2. Prompt gửi AI Dịch:", nameof(vm.TxtTransPrompt), vm.CopyTransPromptCommand, isReadOnly: true), 0, 1);
        pnlTrans.Add(MakeEditorPanel("📥 3. Kết quả AI trả về:", nameof(vm.TxtTransResult)), 1, 0);
        pnlTrans.Add(MakeEditorPanel("📤 4. Phụ đề dịch hoàn chỉnh:", nameof(vm.TxtTransMerged), vm.CopyTransMergedCommand, isReadOnly: true), 1, 1);

        // Subtab 4: Subtitle Merge
        var pnlMerge = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        var topMerge = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        var btnRunMerge = UiUtil.MakeButton("🔗 Ghép 2 phụ đề A & B (Song ngữ)", vm.RunSubtitleMergeActionCommand);
        btnRunMerge.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRunMerge.Foreground = Brushes.White;

        var lblMode = new TextBlock
        {
            Text = "Kiểu ghép:",
            Foreground = new SolidColorBrush(Color.Parse("#D4D4D4")),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12
        };
        var cmbMergeMode = new ComboBox
        {
            Background = new SolidColorBrush(Color.Parse("#2D2D2D")),
            Foreground = Brushes.White,
            FontSize = 12,
            Height = 28
        };
        cmbMergeMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "🔀 Xen kẽ (A1, B1, A2, B2...)", Foreground = Brushes.White } });
        cmbMergeMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "📑 Theo nhóm (A1, A2... B1, B2...)", Foreground = Brushes.White } });
        cmbMergeMode.Bind(SelectingItemsControl.SelectedIndexProperty, new Binding(nameof(vm.MergeModeIndex)) { Mode = BindingMode.TwoWay });

        topMerge.Children.Add(btnRunMerge);
        topMerge.Children.Add(lblMode);
        topMerge.Children.Add(cmbMergeMode);
        pnlMerge.Add(topMerge, 0, 0);

        var gridMergeCols = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };
        gridMergeCols.Add(MakeEditorPanel("📥 Phụ đề A (Chính):", nameof(vm.TxtMergeSubA)), 0, 0);
        gridMergeCols.Add(MakeEditorPanel("📥 Phụ đề B (Phụ):", nameof(vm.TxtMergeSubB)), 0, 1);
        gridMergeCols.Add(MakeEditorPanel("📤 Kết quả Ghép Song Ngữ:", nameof(vm.TxtMergeResult), vm.CopyMergeResultCommand, isReadOnly: true), 0, 2);
        pnlMerge.Add(gridMergeCols, 1, 0);

        // Subtab 5: Search Fonts
        var pnlFonts = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        // Cột 0: Input Styles Panel
        var pnlInput = MakeEditorPanel(
            "📄 1. Input Styles (.ASS / Block styles):", 
            nameof(vm.TxtSearchFontsInput), 
            badgeBindingProp: nameof(vm.TxtSearchFontsStats), 
            actionCmd: vm.LoadFromMainWindowToSearchFontsCommand, 
            actionText: "📥 Nạp từ MainWindow"
        );
        pnlFonts.Add(pnlInput, 0, 0);

        // Cột 1: Output Results (Chia 2 hàng: Font Chưa có & Font Đã có)
        var pnlResults = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(4)
        };

        // Hàng 0: ❌ Font CHƯA CÓ trên Windows
        var pnlMissing = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(0, 0, 0, 4)
        };
        var headerMissing = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            Margin = new Thickness(0, 0, 0, 4)
        };
        var lblMissing = new TextBlock
        {
            Text = "❌ Font CHƯA CÓ trên máy (Click để search):",
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#FF7B72")),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        var btnSearchGoogle = UiUtil.MakeButton("🔍 Tìm trên Google", vm.SearchMissingFontsOnGoogleCommand);
        btnSearchGoogle.Padding = new Thickness(8, 2);
        btnSearchGoogle.FontSize = 11;
        btnSearchGoogle.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnSearchGoogle.Foreground = Brushes.White;

        headerMissing.Add(lblMissing, 0, 0);
        headerMissing.Add(btnSearchGoogle, 0, 1);
        pnlMissing.Add(headerMissing, 0, 0);

        var lstMissing = new ListBox
        {
            ItemsSource = vm.MissingFontsList,
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(Color.Parse("#FF9E98")),
            FontSize = 13
        };
        lstMissing.Bind(SelectingItemsControl.SelectedItemProperty, new Binding(nameof(vm.SelectedMissingFont)) { Mode = BindingMode.TwoWay });
        pnlMissing.Add(lstMissing, 1, 0);
        pnlResults.Add(pnlMissing, 0, 0);

        // Hàng 1: ✅ Font ĐÃ CÓ trên Windows
        var pnlInstalled = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(0, 4, 0, 0)
        };
        var lblInstalled = new TextBlock
        {
            Text = "✅ Font ĐÃ CÓ trên máy (Đã sẵn sàng):",
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(Color.Parse("#4EC9B0")),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 4)
        };
        pnlInstalled.Add(lblInstalled, 0, 0);

        var lstInstalled = new ListBox
        {
            ItemsSource = vm.InstalledFontsList,
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(Color.Parse("#B5CEA8")),
            FontSize = 13
        };
        lstInstalled.Bind(SelectingItemsControl.SelectedItemProperty, new Binding(nameof(vm.SelectedInstalledFont)) { Mode = BindingMode.TwoWay });
        pnlInstalled.Add(lstInstalled, 1, 0);
        pnlResults.Add(pnlInstalled, 1, 0);

        pnlFonts.Add(pnlResults, 0, 1);

        // Subtab 6: ASS Font Adjust
        var pnlAssFont = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        var topAssFont = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        var tbFontName = MakeSimpleTextBox(140, nameof(vm.TxtAssFontTarget));
        var tbFontSize = MakeSimpleTextBox(60, nameof(vm.TxtAssFontSize));
        var btnApplyFont = UiUtil.MakeButton("⚙️ Áp dụng cho Styles ASS", vm.ApplyAssFontAdjustCommand);
        btnApplyFont.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnApplyFont.Foreground = Brushes.White;
        topAssFont.Children.Add(new TextBlock { Text = "Font mới:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        topAssFont.Children.Add(tbFontName);
        topAssFont.Children.Add(new TextBlock { Text = "Size:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        topAssFont.Children.Add(tbFontSize);
        topAssFont.Children.Add(btnApplyFont);
        pnlAssFont.Add(topAssFont, 0, 0);

        var gridAssFontCols = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            }
        };
        gridAssFontCols.Add(MakeEditorPanel("📥 Phụ đề ASS gốc:", nameof(vm.TxtAssFontInput)), 0, 0);
        gridAssFontCols.Add(MakeEditorPanel("📤 Phụ đề ASS sau khi chỉnh Font/Size:", nameof(vm.TxtAssFontOutput), vm.CopyAssFontOutputCommand, isReadOnly: true), 0, 1);
        pnlAssFont.Add(gridAssFontCols, 1, 0);

        tc.Items.Add(CreateSubTab(tc, "📝 Dialogue Only", pnlDialogue));
        tc.Items.Add(CreateSubTab(tc, "✂️ Dialogue Normalize", pnlNorm));
        tc.Items.Add(CreateSubTab(tc, "🌐 Translate", pnlTrans));
        tc.Items.Add(CreateSubTab(tc, "🔗 Subtitle Merge", pnlMerge));
        tc.Items.Add(CreateSubTab(tc, "🔍 Search Fonts", pnlFonts));
        tc.Items.Add(CreateSubTab(tc, "🔤 ASS Font Adjust", pnlAssFont));

        tc.SelectedIndex = 0;
        return tc;
    }

    // =========================================================================
    // 4. TAB: SUBTITLE DRAFT MASTER
    // =========================================================================
    private Control MakeSubtitleDraftMasterTab(SubtitleDraftViewModel vm)
    {
        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        var btnLoadFromMain = UiUtil.MakeButton("📥 Nạp từ MainWindow", vm.LoadFromMainWindowToDraftCommand);
        btnLoadFromMain.Background = new SolidColorBrush(Color.Parse("#107C41"));
        btnLoadFromMain.Foreground = Brushes.White;

        var btnPlus200 = UiUtil.MakeButton("⏱️ +200ms", vm.DraftShiftTimePlus200Command);
        var btnMinus200 = UiUtil.MakeButton("⏱️ -200ms", vm.DraftShiftTimeMinus200Command);
        var btnConnectGap = UiUtil.MakeButton("🔗 Connect Gap", vm.DraftConnectGapCommand);
        btnConnectGap.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConnectGap.Foreground = Brushes.White;

        topBar.Children.Add(btnLoadFromMain);
        topBar.Children.Add(btnPlus200);
        topBar.Children.Add(btnMinus200);
        topBar.Children.Add(btnConnectGap);
        root.Add(topBar, 0, 0);

        var pnlPanels = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };

        pnlPanels.Add(MakeEditorPanel("📥 1. Phụ đề gốc (Paste vào đây):", nameof(vm.TxtDraftOriginal), badgeBindingProp: nameof(vm.TxtDraftFormatBadge), actionCmd: vm.LoadFromMainWindowToDraftCommand, actionText: "📥 Nạp từ MainWindow"), 0, 0);
        pnlPanels.Add(MakeEditorPanel("⏱️ 2. TimeCode (Sau khi dịch thời gian):", nameof(vm.TxtDraftTimeCode), isReadOnly: true), 0, 1);
        pnlPanels.Add(MakeEditorPanel("🔗 3. Connect Gap (Đã nối khoảng cách):", nameof(vm.TxtDraftConnectGap), isReadOnly: true), 1, 0);
        pnlPanels.Add(MakeEditorPanel("📦 4. Kết quả Result (Hoàn tất):", nameof(vm.TxtDraftResult), vm.CopyDraftResultCommand, isReadOnly: true), 1, 1);

        root.Add(pnlPanels, 1, 0);
        return root;
    }



    // =========================================================================
    // 6. TAB: CONVERT TEXT TO SUBTITLE (100% COMPLETE CLONE OF .NET 4.8)
    // =========================================================================
    private Control MakeConvertTextToSubMasterTab(SubtitleDraftViewModel vm)
    {
        var tc = new TabControl();
        ApplyDarkSubTabControlStyles(tc);

        // Helper: Build Shared Settings Panel (Used in Subtab 1, 2, 4)
        Border BuildSettingsPanel(bool includeKeepContent = false)
        {
            var pnl = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#252526")),
                BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 8),
                Margin = new Thickness(4)
            };

            var stack = new StackPanel { Spacing = 6 };

            var lblTitle = new TextBlock
            {
                Text = "⚙️ Settings",
                FontWeight = FontWeight.Bold,
                Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")),
                FontSize = 13
            };
            stack.Children.Add(lblTitle);

            // Row 0: Punctuation
            var rowPunct = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            rowPunct.Children.Add(new TextBlock { Text = "🔤 Punctuation:", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var cmbPunct = new ComboBox
            {
                Background = new SolidColorBrush(Color.Parse("#2D2D2D")),
                Foreground = Brushes.White,
                FontSize = 12,
                Height = 28
            };
            cmbPunct.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "Count all characters", Foreground = new SolidColorBrush(Color.Parse("#FF5252")) } });
            cmbPunct.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "Ignore punctuation", Foreground = new SolidColorBrush(Color.Parse("#38B6FF")) } });
            cmbPunct.Bind(SelectingItemsControl.SelectedIndexProperty, new Binding(nameof(vm.TextToSubPunctuationIndex)) { Mode = BindingMode.TwoWay });
            rowPunct.Children.Add(cmbPunct);
            stack.Children.Add(rowPunct);

            // Row 1: Chars, Words, CPS
            var row1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row1.Children.Add(new TextBlock { Text = "📏 Chars:", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var tbChars = MakeSimpleTextBox(55, nameof(vm.TextToSubMaxChars));
            row1.Children.Add(tbChars);

            row1.Children.Add(new TextBlock { Text = "🔤 Words:", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var tbWords = MakeSimpleTextBox(55, nameof(vm.TextToSubMaxWords));
            row1.Children.Add(tbWords);

            row1.Children.Add(new TextBlock { Text = "⏱️ CPS:", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var tbCps = MakeSimpleTextBox(55, nameof(vm.TextToSubCps));
            row1.Children.Add(tbCps);
            stack.Children.Add(row1);

            // Row 2: Word Gap & Auto Split Gap
            var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            row2.Children.Add(new TextBlock { Text = "🔤 Word Gap (ms):", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var tbWordGap = MakeSimpleTextBox(65, nameof(vm.TextToSubWordGap));
            row2.Children.Add(tbWordGap);

            row2.Children.Add(new TextBlock { Text = "✂️ Auto Split Gap (ms):", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var tbSentGap = MakeSimpleTextBox(65, nameof(vm.TextToSubSentenceGap));
            row2.Children.Add(tbSentGap);
            stack.Children.Add(row2);

            // Row 3: Keep continuous sentence
            var chkContinuous = new CheckBox
            {
                Content = "Keep continuous sentence (Không ngắt câu giữa chừng - Chữ màu cyan)",
                Foreground = new SolidColorBrush(Color.Parse("#00E5FF")),
                FontSize = 12
            };
            chkContinuous.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.TextToSubKeepContinuous)) { Mode = BindingMode.TwoWay });
            stack.Children.Add(chkContinuous);

            // Row 4: Auto split sentence & Dấu ngắt chi tiết
            var chkAutoBreak = new CheckBox
            {
                Content = "Auto split sentence (Tự ngắt câu theo dấu đã chọn)",
                Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")),
                FontSize = 12
            };
            chkAutoBreak.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.TextToSubAutoBreak)) { Mode = BindingMode.TwoWay });
            stack.Children.Add(chkAutoBreak);

            // 12 CheckBox dấu câu Panel
            var pnlDauCau = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
                BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 4),
                Margin = new Thickness(14, 0, 0, 0)
            };
            pnlDauCau.Bind(Visual.IsVisibleProperty, new Binding(nameof(vm.TextToSubAutoBreak)));

            var stackDauCau = new StackPanel { Spacing = 4 };
            var wrapDau = new WrapPanel { Orientation = Orientation.Horizontal };

            void AddPunctCheck(string text, string prop)
            {
                var cb = new CheckBox
                {
                    Content = text,
                    Foreground = new SolidColorBrush(Color.Parse("#DCDCDC")),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 8, 2)
                };
                cb.Bind(ToggleButton.IsCheckedProperty, new Binding(prop) { Mode = BindingMode.TwoWay });
                wrapDau.Children.Add(cb);
            }

            AddPunctCheck("Dấu phẩy ,", nameof(vm.TextToSubSplitComma));
            AddPunctCheck("Dấu chấm .", nameof(vm.TextToSubSplitPeriod));
            AddPunctCheck("Dấu chấm than !", nameof(vm.TextToSubSplitExclamation));
            AddPunctCheck("Dấu chấm hỏi ?", nameof(vm.TextToSubSplitQuestion));
            AddPunctCheck("Dấu hai chấm :", nameof(vm.TextToSubSplitColon));
            AddPunctCheck("Dấu ba chấm ...", nameof(vm.TextToSubSplitEllipsis));
            AddPunctCheck("Dấu ngoặc kép \"", nameof(vm.TextToSubSplitQuote));
            AddPunctCheck("Dấu /", nameof(vm.TextToSubSplitSlash));
            AddPunctCheck("Dấu \\", nameof(vm.TextToSubSplitBackslash));
            AddPunctCheck("Dấu |", nameof(vm.TextToSubSplitPipe));
            AddPunctCheck("Dấu gạch ngắn -", nameof(vm.TextToSubSplitHyphen));
            AddPunctCheck("Dấu gạch dài –", nameof(vm.TextToSubSplitEnDash));
            stackDauCau.Children.Add(wrapDau);

            var chkOutline = new CheckBox
            {
                Content = "Giữ chung dòng số thứ tự / tiêu mục (1. 1: 1- I. a. A.)",
                Foreground = new SolidColorBrush(Color.Parse("#4EC9B0")),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold
            };
            chkOutline.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.TextToSubKeepOutline)) { Mode = BindingMode.TwoWay });
            stackDauCau.Children.Add(chkOutline);

            pnlDauCau.Child = stackDauCau;
            stack.Children.Add(pnlDauCau);

            // Row 5: Each line is one subtitle
            var chkEachLine = new CheckBox
            {
                Content = "Each line is one subtitle (Mỗi dòng là một phụ đề - Tự xóa dòng trống)",
                Foreground = new SolidColorBrush(Color.Parse("#FFB74D")),
                FontSize = 12
            };
            chkEachLine.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.TextToSubEachLine)) { Mode = BindingMode.TwoWay });
            stack.Children.Add(chkEachLine);

            if (includeKeepContent)
            {
                var chkKeepContent = new CheckBox
                {
                    Content = "Keep content of input subtitle (Giữ nguyên từng dòng phụ đề - Chỉ chỉnh timing theo CPS)",
                    Foreground = new SolidColorBrush(Color.Parse("#CE93D8")),
                    FontSize = 12
                };
                chkKeepContent.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.AdjustDurKeepContent)) { Mode = BindingMode.TwoWay });
                stack.Children.Add(chkKeepContent);
            }

            pnl.Child = stack;
            return pnl;
        }

        // Helper: Build Footer
        Border BuildFooter(string title, string desc)
        {
            var f = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1A1A1A")),
                BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(12, 6)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = "Tác giả: ", Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = "Ma Minh Toàn 1993", Foreground = new SolidColorBrush(Color.Parse("#0078D4")), FontSize = 12, FontWeight = FontWeight.SemiBold });
            sp.Children.Add(new TextBlock { Text = "  |  ", Foreground = new SolidColorBrush(Color.Parse("#505050")), FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = title, Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = "  |  ", Foreground = new SolidColorBrush(Color.Parse("#505050")), FontSize = 12 });
            sp.Children.Add(new TextBlock { Text = desc, Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 12 });
            f.Child = sp;
            return f;
        }

        // =====================================================================
        // SUB-TAB 1: ✂️ Text to Subtitle
        // =====================================================================
        var pnlTextSub = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var gridSub1 = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        gridSub1.Add(MakeEditorPanel("📄 Full Text Input (Nhập văn bản cần chia phụ đề):", nameof(vm.TxtTextToSubInput)), 0, 0);

        var rightSub1 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };

        rightSub1.Add(BuildSettingsPanel(false), 0, 0);

        // Output Panel subtab 1
        var outSub1 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };

        var outGrid1 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        outGrid1.Add(new TextBlock { Text = "📝 Output (ASS Format):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) }, 0, 0);
        var tbOut1 = CreateEditorTextBox(nameof(vm.TxtTextToSubOutput), isReadOnly: true);
        outGrid1.Add(tbOut1, 1, 0);

        var lblStats1 = new TextBlock { Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 11, Margin = new Thickness(0, 4, 0, 4) };
        lblStats1.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtTextToSubStats)));
        outGrid1.Add(lblStats1, 2, 0);

        var btnBar1 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnConv1 = UiUtil.MakeButton("🔄 Convert", vm.ConvertTextToSubtitleActionCommand);
        btnConv1.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv1.Foreground = Brushes.White;
        var btnCopy1 = UiUtil.MakeButton("📋 Copy", vm.CopyTextToSubFullCommand);
        var btnExport1 = UiUtil.MakeButton("💾 Export ASS", vm.ExportTextToSubAssCommand);
        var btnExportSrt1 = UiUtil.MakeButton("💾 Export SRT", vm.ExportTextToSubSrtCommand);

        btnBar1.Children.Add(btnConv1);
        btnBar1.Children.Add(btnCopy1);
        btnBar1.Children.Add(btnExport1);
        btnBar1.Children.Add(btnExportSrt1);
        outGrid1.Add(btnBar1, 3, 0);

        outSub1.Child = outGrid1;
        rightSub1.Add(outSub1, 1, 0);

        gridSub1.Add(rightSub1, 0, 1);
        pnlTextSub.Add(gridSub1, 0, 0);
        pnlTextSub.Add(BuildFooter("Text to Subtitle GMTPC", "Chia văn bản thành phụ đề ASS tự động"), 1, 0);

        // =====================================================================
        // SUB-TAB 2: 🎭 Text to Subtitle with Actor
        // =====================================================================
        var pnlActor = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var gridSub2 = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        // Left 2: Input + Quick tools
        var leftSub2 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        leftSub2.Add(MakeEditorPanel("📄 Full Text Input (Hội thoại kèm tên nhân vật):", nameof(vm.TxtActorSubInput)), 0, 0);
        var barLeft2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 4, 4) };
        var btnSample2 = UiUtil.MakeButton("💡 Nạp mẫu", vm.ActorSampleCommand);
        var btnClear2 = UiUtil.MakeButton("🗑️ Xóa trắng", null);
        btnClear2.Click += (_, _) => vm.TxtActorSubInput = string.Empty;
        barLeft2.Children.Add(btnSample2);
        barLeft2.Children.Add(btnClear2);
        leftSub2.Add(barLeft2, 1, 0);
        gridSub2.Add(leftSub2, 0, 0);

        // Right 2: Actor Management + Settings + Output
        var rightSub2 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };

        // Actor Management Box
        var actorBox = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var actorGrid = new StackPanel { Spacing = 6 };
        var topActBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        topActBar.Children.Add(new TextBlock { Text = "🎭 Quản lý Diễn viên & Style", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#38B6FF")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        var btnScan2 = UiUtil.MakeButton("🔍 Quét từ Text", vm.ActorScanCommand);
        btnScan2.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnScan2.Foreground = Brushes.White;
        var btnAdd2 = UiUtil.MakeButton("➕ Thêm", vm.ActorAddCommand);
        var btnDel2 = UiUtil.MakeButton("➖ Xóa", vm.ActorDeleteCommand);
        topActBar.Children.Add(btnScan2);
        topActBar.Children.Add(btnAdd2);
        topActBar.Children.Add(btnDel2);
        actorGrid.Children.Add(topActBar);

        var lstActors = new ListBox
        {
            ItemsSource = vm.ActorsList,
            Height = 85,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1)
        };
        lstActors.Bind(ListBox.SelectedItemProperty, new Binding(nameof(vm.SelectedActor)) { Mode = BindingMode.TwoWay });
        actorGrid.Children.Add(lstActors);

        // Edit row
        var editActRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var tbTag = MakeSimpleTextBox(80, nameof(vm.TxtActorEditTag));
        var tbAct = MakeSimpleTextBox(90, nameof(vm.TxtActorEditActorName));
        var tbSty = MakeSimpleTextBox(80, nameof(vm.TxtActorEditStyleName));
        var btnSaveAct = UiUtil.MakeButton("💾 Lưu", vm.ActorSaveEditCommand);

        editActRow.Children.Add(new TextBlock { Text = "Tag:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        editActRow.Children.Add(tbTag);
        editActRow.Children.Add(new TextBlock { Text = "Actor:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        editActRow.Children.Add(tbAct);
        editActRow.Children.Add(new TextBlock { Text = "Style:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        editActRow.Children.Add(tbSty);
        editActRow.Children.Add(btnSaveAct);
        actorGrid.Children.Add(editActRow);

        actorBox.Child = actorGrid;
        rightSub2.Add(actorBox, 0, 0);

        rightSub2.Add(BuildSettingsPanel(false), 1, 0);

        var outSub2 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var outGrid2 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        outGrid2.Add(new TextBlock { Text = "📝 Output (ASS Format kèm Style & Actor):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) }, 0, 0);
        outGrid2.Add(CreateEditorTextBox(nameof(vm.TxtActorSubOutput), isReadOnly: true), 1, 0);
        var lblStats2 = new TextBlock { Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 11, Margin = new Thickness(0, 4, 0, 4) };
        lblStats2.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtActorSubStats)));
        outGrid2.Add(lblStats2, 2, 0);

        var btnBar2 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnConv2 = UiUtil.MakeButton("🔄 Convert", vm.ConvertActorSubActionCommand);
        btnConv2.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv2.Foreground = Brushes.White;
        var btnCopy2 = UiUtil.MakeButton("📋 Copy", vm.CopyActorSubCommand);
        btnBar2.Children.Add(btnConv2);
        btnBar2.Children.Add(btnCopy2);
        outGrid2.Add(btnBar2, 3, 0);
        outSub2.Child = outGrid2;
        rightSub2.Add(outSub2, 2, 0);

        gridSub2.Add(rightSub2, 0, 1);
        pnlActor.Add(gridSub2, 0, 0);
        pnlActor.Add(BuildFooter("Text to Subtitle with Actor GMTPC", "Chuyển đổi hội thoại thành phụ đề ASS theo từng nhân vật"), 1, 0);

        // =====================================================================
        // SUB-TAB 3: 🔁 Multiple Replace
        // =====================================================================
        var pnlMultiRep = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var gridSub3 = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var leftSub3 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1.4, GridUnitType.Star) },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        leftSub3.Add(MakeEditorPanel("📄 Subtitle Input (Nhập phụ đề .ASS / .SRT hoặc văn bản):", nameof(vm.TxtMultiReplaceInput)), 0, 0);

        var rulesBox = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var rulesGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        var rulesTop = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 4) };
        rulesTop.Children.Add(new TextBlock { Text = "📝 Danh sách thay thế (Từ gốc||Từ thay thế):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#38B6FF")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        var btnToggleDir = UiUtil.MakeButton("⇄ Đảo chiều", vm.MultiReplaceToggleDirectionCommand);
        btnToggleDir.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnToggleDir.Foreground = Brushes.White;
        var btnClearRules = UiUtil.MakeButton("🗑️ Xóa", vm.MultiReplaceClearRulesCommand);
        rulesTop.Children.Add(btnToggleDir);
        rulesTop.Children.Add(btnClearRules);
        rulesGrid.Add(rulesTop, 0, 0);

        var tbRules = CreateEditorTextBox(nameof(vm.TxtMultiReplaceRules));
        tbRules.Foreground = new SolidColorBrush(Color.Parse("#98C379"));
        rulesGrid.Add(tbRules, 1, 0);
        rulesBox.Child = rulesGrid;
        leftSub3.Add(rulesBox, 1, 0);
        gridSub3.Add(leftSub3, 0, 0);

        // Right 3: Options + Output + Stats
        var rightSub3 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var rightGrid3 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        rightGrid3.Add(new TextBlock { Text = "📝 Output (Kết quả sau khi thay thế):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) }, 0, 0);

        var optsStack3 = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        var chkCase = new CheckBox { Content = "Match case", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 11, Margin = new Thickness(0, 0, 10, 2) };
        chkCase.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.MultiReplaceMatchCase)) { Mode = BindingMode.TwoWay });
        var chkWord = new CheckBox { Content = "Match whole word", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 11, Margin = new Thickness(0, 0, 10, 2) };
        chkWord.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.MultiReplaceWholeWord)) { Mode = BindingMode.TwoWay });
        var chkWrap = new CheckBox { Content = "Wrap around", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 11, Margin = new Thickness(0, 0, 10, 2) };
        chkWrap.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.MultiReplaceWrapAround)) { Mode = BindingMode.TwoWay });
        var chkOnlyDia = new CheckBox { Content = "Only replace dialogue text", Foreground = new SolidColorBrush(Color.Parse("#00E5FF")), FontSize = 11, Margin = new Thickness(0, 0, 10, 2) };
        chkOnlyDia.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.MultiReplaceOnlyDialogue)) { Mode = BindingMode.TwoWay });
        optsStack3.Children.Add(chkCase);
        optsStack3.Children.Add(chkWord);
        optsStack3.Children.Add(chkWrap);
        optsStack3.Children.Add(chkOnlyDia);
        rightGrid3.Add(optsStack3, 1, 0);

        rightGrid3.Add(CreateEditorTextBox(nameof(vm.TxtMultiReplaceOutput), isReadOnly: true), 2, 0);
        var lblStats3 = new TextBlock { Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 11, Margin = new Thickness(0, 4, 0, 4) };
        lblStats3.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtMultiReplaceStats)));
        rightGrid3.Add(lblStats3, 3, 0);

        var bar3 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnExec3 = UiUtil.MakeButton("🔄 Replace", vm.RunMultipleReplaceActionCommand);
        btnExec3.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnExec3.Foreground = Brushes.White;
        var btnCopy3 = UiUtil.MakeButton("📋 Copy", vm.CopyMultiReplaceCommand);
        bar3.Children.Add(btnExec3);
        bar3.Children.Add(btnCopy3);
        rightGrid3.Add(bar3, 4, 0);
        rightSub3.Child = rightGrid3;
        gridSub3.Add(rightSub3, 0, 1);

        pnlMultiRep.Add(gridSub3, 0, 0);
        pnlMultiRep.Add(BuildFooter("Multiple Replace GMTPC", "Thay thế danh sách từ 2 chiều thuận nghịch cho phụ đề ASS / SRT"), 1, 0);

        // =====================================================================
        // SUB-TAB 4: ⏱️ Adjust Duration
        // =====================================================================
        var pnlAdjust = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var gridSub4 = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        gridSub4.Add(MakeEditorPanel("📄 Subtitle Input (Nhập phụ đề ASS hoặc SRT):", nameof(vm.TxtAdjustDurInput)), 0, 0);

        var rightSub4 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        rightSub4.Add(BuildSettingsPanel(true), 0, 0);

        var outSub4 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var outGrid4 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        outGrid4.Add(new TextBlock { Text = "📝 Output (ASS Format):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) }, 0, 0);
        outGrid4.Add(CreateEditorTextBox(nameof(vm.TxtAdjustDurOutput), isReadOnly: true), 1, 0);
        var lblStats4 = new TextBlock { Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 11, Margin = new Thickness(0, 4, 0, 4) };
        lblStats4.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtAdjustDurStats)));
        outGrid4.Add(lblStats4, 2, 0);

        var btnBar4 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnConv4 = UiUtil.MakeButton("🔄 Convert", vm.RunAdjustDurationActionCommand);
        btnConv4.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv4.Foreground = Brushes.White;
        var btnCopy4 = UiUtil.MakeButton("📋 Copy", vm.CopyAdjustDurCommand);
        btnBar4.Children.Add(btnConv4);
        btnBar4.Children.Add(btnCopy4);
        outGrid4.Add(btnBar4, 3, 0);
        outSub4.Child = outGrid4;
        rightSub4.Add(outSub4, 1, 0);
        gridSub4.Add(rightSub4, 0, 1);

        pnlAdjust.Add(gridSub4, 0, 0);
        pnlAdjust.Add(BuildFooter("Adjust Duration GMTPC", "Điều chỉnh thời lượng và chia phụ đề theo CPS/Chars/Gap"), 1, 0);

        // =====================================================================
        // SUB-TAB 5: 🔤 Sentence to Word by Word
        // =====================================================================
        var pnlWord = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var gridSub5 = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        gridSub5.Add(MakeEditorPanel("📄 Long Subtitle Input (Nhập phụ đề câu/long - ASS hoặc SRT):", nameof(vm.TxtSentenceToWordInput)), 0, 0);

        var rightSub5 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };

        var setBox5 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10, 8),
            Margin = new Thickness(4)
        };
        var setStack5 = new StackPanel { Spacing = 6 };
        setStack5.Children.Add(new TextBlock { Text = "⚙️ Settings", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13 });
        var rowW = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        rowW.Children.Add(new TextBlock { Text = "🔤 Words/Sub:", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        var tbWordsSub = MakeSimpleTextBox(60, nameof(vm.SentenceToWordWordsPerSub));
        rowW.Children.Add(tbWordsSub);
        rowW.Children.Add(new TextBlock { Text = "⏸️ Word Gap (ms):", Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        var tbGap5 = MakeSimpleTextBox(60, nameof(vm.SentenceToWordGap));
        rowW.Children.Add(tbGap5);
        setStack5.Children.Add(rowW);

        var chkKeepPunct5 = new CheckBox
        {
            Content = "Keep punctuation in words (Giữ dấu câu kèm theo từ)",
            Foreground = new SolidColorBrush(Color.Parse("#00E5FF")),
            FontSize = 12
        };
        chkKeepPunct5.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.SentenceToWordKeepPunct)) { Mode = BindingMode.TwoWay });
        setStack5.Children.Add(chkKeepPunct5);

        var chkPreserveGaps5 = new CheckBox
        {
            Content = "Preserve gaps between sentences (Bảo lưu khoảng lặng gốc giữa các câu)",
            Foreground = new SolidColorBrush(Color.Parse("#FFB74D")),
            FontSize = 12
        };
        chkPreserveGaps5.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(vm.SentenceToWordPreserveGaps)) { Mode = BindingMode.TwoWay });
        setStack5.Children.Add(chkPreserveGaps5);

        setBox5.Child = setStack5;
        rightSub5.Add(setBox5, 0, 0);

        var outSub5 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4)
        };
        var outGrid5 = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        outGrid5.Add(new TextBlock { Text = "📝 Output (ASS Format):", FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#B0B0B0")), FontSize = 13, Margin = new Thickness(0, 0, 0, 4) }, 0, 0);
        outGrid5.Add(CreateEditorTextBox(nameof(vm.TxtSentenceToWordOutput), isReadOnly: true), 1, 0);
        var lblStats5 = new TextBlock { Foreground = new SolidColorBrush(Color.Parse("#808080")), FontSize = 11, Margin = new Thickness(0, 4, 0, 4) };
        lblStats5.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtSentenceToWordStats)));
        outGrid5.Add(lblStats5, 2, 0);

        var btnBar5 = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Margin = new Thickness(0, 4, 0, 0) };
        var btnConv5 = UiUtil.MakeButton("🔄 Convert", vm.RunSentenceToWordActionCommand);
        btnConv5.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv5.Foreground = Brushes.White;
        var btnCopy5 = UiUtil.MakeButton("📋 Copy", vm.CopySentenceToWordCommand);
        btnBar5.Children.Add(btnConv5);
        btnBar5.Children.Add(btnCopy5);
        outGrid5.Add(btnBar5, 3, 0);
        outSub5.Child = outGrid5;
        rightSub5.Add(outSub5, 1, 0);
        gridSub5.Add(rightSub5, 0, 1);

        pnlWord.Add(gridSub5, 0, 0);
        pnlWord.Add(BuildFooter("Sentence to Word by Word GMTPC", "Tách câu thành từng từ Word by Word cho phụ đề ASS / SRT"), 1, 0);

        tc.Items.Add(CreateSubTab(tc, "✂️ Text to Subtitle", pnlTextSub));
        tc.Items.Add(CreateSubTab(tc, "🎭 Text to Sub with Actor", pnlActor));
        tc.Items.Add(CreateSubTab(tc, "🔁 Multiple Replace", pnlMultiRep));
        tc.Items.Add(CreateSubTab(tc, "⏱️ Adjust Duration", pnlAdjust));
        tc.Items.Add(CreateSubTab(tc, "🔤 Sentence to Word", pnlWord));

        tc.SelectedIndex = 0;
        return tc;
    }

    // =========================================================================
    // HELPER: CREATE EDITOR PANEL
    // =========================================================================
    private Control MakeEditorPanel(string title, string bindingProp, IRelayCommand? copyCmd = null, string? badgeBindingProp = null, bool isReadOnly = false, IRelayCommand? actionCmd = null, string? actionText = null)
    {
        var grid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(4)
        };

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            },
            Margin = new Thickness(0, 0, 0, 4)
        };

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var lbl = new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            FontSize = 12
        };
        titleStack.Children.Add(lbl);

        if (!string.IsNullOrEmpty(badgeBindingProp))
        {
            var badge = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.Parse("#38B6FF")),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Bind(TextBlock.TextProperty, new Binding(badgeBindingProp));
            titleStack.Children.Add(badge);
        }

        header.Add(titleStack, 0, 0);

        var rightStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };

        if (actionCmd != null && !string.IsNullOrEmpty(actionText))
        {
            var btnAction = UiUtil.MakeButton(actionText, actionCmd);
            btnAction.Padding = new Thickness(8, 2);
            btnAction.FontSize = 11;
            btnAction.Background = new SolidColorBrush(Color.Parse("#107C41"));
            btnAction.Foreground = Brushes.White;
            rightStack.Children.Add(btnAction);
        }

        if (copyCmd != null)
        {
            var btnCopy = UiUtil.MakeButton("📋 Copy", copyCmd);
            btnCopy.Padding = new Thickness(8, 2);
            btnCopy.FontSize = 11;
            btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
            btnCopy.Foreground = Brushes.White;
            rightStack.Children.Add(btnCopy);
        }

        if (rightStack.Children.Count > 0)
        {
            header.Add(rightStack, 0, 1);
        }

        grid.Add(header, 0, 0);

        var tb = CreateEditorTextBox(bindingProp, isReadOnly);
        grid.Add(tb, 1, 0);

        return grid;
    }
}
