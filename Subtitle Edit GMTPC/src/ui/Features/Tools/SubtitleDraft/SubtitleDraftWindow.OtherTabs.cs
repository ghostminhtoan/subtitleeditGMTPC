using System;
using System.Collections.Generic;
using System.Windows.Input;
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
    private TabItem CreateSubTab(TabControl parentTabControl, string title, Control content)
    {
        var headerBlock = new TextBlock
        {
            Text = title,
            FontSize = 12.0,
            Foreground = Brushes.White,
            FontWeight = FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var headerBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 5),
            Child = headerBlock
        };

        var tabItem = new TabItem
        {
            Header = headerBorder,
            Tag = title,
            Content = content,
            Padding = new Thickness(2),
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Foreground = Brushes.White,
        };

        tabItem.PointerEntered += (_, _) =>
        {
            if (parentTabControl.SelectedItem != tabItem)
            {
                headerBorder.Background = new SolidColorBrush(Color.Parse("#383838"));
                headerBlock.Foreground = Brushes.White;
            }
        };

        tabItem.PointerExited += (_, _) =>
        {
            if (parentTabControl.SelectedItem != tabItem)
            {
                headerBorder.Background = new SolidColorBrush(Color.Parse("#252526"));
                headerBlock.Foreground = new SolidColorBrush(Color.Parse("#E0E0E0"));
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
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#1E1E1E"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
                new Setter(TabItem.FontSizeProperty, 12.0),
            }
        });
        tc.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":selected"))
        {
            Setters =
            {
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#0078D4"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
                new Setter(TabItem.FontWeightProperty, FontWeight.Bold),
            }
        });
        tc.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#383838"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
            }
        });

        tc.SelectionChanged += (_, _) =>
        {
            foreach (var item in tc.Items)
            {
                if (item is TabItem ti && ti.Header is Border bd && bd.Child is TextBlock tb)
                {
                    if (ti == tc.SelectedItem)
                    {
                        bd.Background = new SolidColorBrush(Color.Parse("#0078D4"));
                        tb.Foreground = Brushes.White;
                        tb.FontWeight = FontWeight.Bold;
                    }
                    else
                    {
                        bd.Background = new SolidColorBrush(Color.Parse("#252526"));
                        tb.Foreground = new SolidColorBrush(Color.Parse("#E0E0E0"));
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

        Control MakeHwCard(string title, string bindingProp, IRelayCommand copyCmd)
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
            header.Add(btnCopy, 1, 0);

            g.Add(header, 0, 0);

            var tb = CreateEditorTextBox(bindingProp, isReadOnly: true);
            g.Add(tb, 0, 1);

            pnl.Child = g;
            return pnl;
        }

        var cardGpu = MakeHwCard("🎮 Card đồ họa (GPU)", nameof(vm.TxtHwGpu), vm.CopyHwGpuCommand);
        var cardCpu = MakeHwCard("⚡ Bộ xử lý (CPU)", nameof(vm.TxtHwCpu), vm.CopyHwCpuCommand);
        var cardRam = MakeHwCard("💾 Bộ nhớ trong (RAM)", nameof(vm.TxtHwRam), vm.CopyHwRamCommand);
        var cardMb = MakeHwCard("🎛️ Bo mạch chủ (Mainboard)", nameof(vm.TxtHwMainboard), vm.CopyHwMainboardCommand);

        gridCards.Add(cardGpu, 0, 0);
        gridCards.Add(cardCpu, 1, 0);
        gridCards.Add(cardRam, 0, 1);
        gridCards.Add(cardMb, 1, 1);

        root.Add(gridCards, 0, 1);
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

        btnOverview.Click += (_, _) => { vm.SelectedTutorialCategoryIndex = 0; HighlightTutorialButton(0); };
        btnWorkflow.Click += (_, _) => { vm.SelectedTutorialCategoryIndex = 1; HighlightTutorialButton(1); };
        btnShortcuts.Click += (_, _) => { vm.SelectedTutorialCategoryIndex = 2; HighlightTutorialButton(2); };
        HighlightTutorialButton(0);

        var btnCopy = UiUtil.MakeButton("📋 Copy tài liệu", vm.CopyTutorialCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#252526"));
        btnCopy.Foreground = Brushes.White;

        topBar.Children.Add(btnOverview);
        topBar.Children.Add(btnWorkflow);
        topBar.Children.Add(btnShortcuts);
        topBar.Children.Add(btnCopy);

        root.Add(topBar, 0, 0);

        var tbViewer = CreateEditorTextBox(nameof(vm.TxtTutorialMarkdown), isReadOnly: true);
        tbViewer.FontFamily = new FontFamily("Consolas, Courier New, monospace");
        root.Add(tbViewer, 0, 1);

        return root;
    }

    // =========================================================================
    // 3. TAB: SUBTITLE TOOLS
    // =========================================================================
    private Control MakeSubtitleToolsMasterTab(SubtitleDraftViewModel vm)
    {
        var tc = new TabControl();
        ApplyDarkSubTabControlStyles(tc);

        // Subtab 1: Dialogue
        var pnlDialogue = new Grid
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
            },
            Margin = new Thickness(6)
        };

        pnlDialogue.Add(MakeEditorPanel("📥 1. Phụ đề gốc (SRT / ASS):", nameof(vm.TxtDialogueInput), null, nameof(vm.TxtDialogueFormat)), 0, 0);
        pnlDialogue.Add(MakeEditorPanel("📤 2. Lời thoại Dialogue (STT & Text):", nameof(vm.TxtDialogueOutput), vm.CopyDialogueOutputCommand, isReadOnly: true), 1, 0);
        pnlDialogue.Add(MakeEditorPanel("✍️ 3. Nhập bản dịch (3 cột Tab hoặc 3 dòng):", nameof(vm.TxtDialogueManual)), 0, 1);
        pnlDialogue.Add(MakeEditorPanel("🎯 4. Phụ đề hoàn chỉnh đã ghép (Merged):", nameof(vm.TxtDialogueMerged), vm.CopyDialogueMergedCommand, isReadOnly: true), 1, 1);

        // Subtab 2: Dialogue Normalize
        var pnlNorm = new Grid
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
            },
            Margin = new Thickness(6)
        };

        pnlNorm.Add(MakeEditorPanel("📥 1. Input Dialogue:", nameof(vm.TxtDialogueNormInput), null, nameof(vm.TxtDialogueNormCount)), 0, 0);
        pnlNorm.Add(MakeEditorPanel("🔗 2. Ghép câu tự động (∞ & ♫):", nameof(vm.TxtDialogueNormSentence), vm.CopyDialogueNormSentenceCommand, isReadOnly: true), 1, 0);
        pnlNorm.Add(MakeEditorPanel("✏️ 3. Soạn thảo câu (Chỉnh sửa dấu ∞ & ♫):", nameof(vm.TxtDialogueNormEdited)), 0, 1);
        pnlNorm.Add(MakeEditorPanel("📤 4. Output Dialogue chuẩn hóa:", nameof(vm.TxtDialogueNormOutput), vm.CopyDialogueNormOutputCommand, isReadOnly: true), 1, 1);

        // Subtab 3: Translate Sentence
        var pnlTransSentence = new Grid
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
            },
            Margin = new Thickness(6)
        };
        pnlTransSentence.Add(MakeEditorPanel("📥 1. Phụ đề đầu vào:", nameof(vm.TxtTransSentenceInput)), 0, 0);
        pnlTransSentence.Add(MakeEditorPanel("💡 2. Prompt chỉ thị dịch AI:", nameof(vm.TxtTransSentencePrompt)), 1, 0);
        var transSentOut = MakeEditorPanel("📋 3. Nội dung kèm Prompt (Sẵn sàng paste AI):", nameof(vm.TxtTransSentenceOutput), vm.CopyTransSentenceCommand, isReadOnly: true);
        pnlTransSentence.Add(transSentOut, 0, 1);

        var pnlAiButton = new StackPanel { Spacing = 10, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
        var btnQwen1 = UiUtil.MakeButton("🌐 Mở Qwen AI Dịch Thuật", vm.OpenQwenAiCommand);
        btnQwen1.Background = new SolidColorBrush(Color.Parse("#722ED1"));
        btnQwen1.Foreground = Brushes.White;
        btnQwen1.Padding = new Thickness(14, 8);
        pnlAiButton.Children.Add(btnQwen1);
        pnlTransSentence.Add(pnlAiButton, 1, 1);

        // Subtab 4: Translate One Word
        var pnlTransWord = new Grid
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
            },
            Margin = new Thickness(6)
        };
        pnlTransWord.Add(MakeEditorPanel("📥 1. Phụ đề đầu vào:", nameof(vm.TxtTransOneWordInput)), 0, 0);
        pnlTransWord.Add(MakeEditorPanel("💡 2. Prompt One Word:", nameof(vm.TxtTransOneWordPrompt)), 1, 0);
        pnlTransWord.Add(MakeEditorPanel("📋 3. Nội dung One Word kèm Prompt:", nameof(vm.TxtTransOneWordOutput), vm.CopyTransOneWordCommand, isReadOnly: true), 0, 1);
        var btnQwen2 = UiUtil.MakeButton("🌐 Mở Qwen AI Dịch Thuật", vm.OpenQwenAiCommand);
        btnQwen2.Background = new SolidColorBrush(Color.Parse("#722ED1"));
        btnQwen2.Foreground = Brushes.White;
        btnQwen2.Padding = new Thickness(14, 8);
        pnlTransWord.Add(new StackPanel { Children = { btnQwen2 }, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) }, 1, 1);

        // Subtab 5: Search Fonts
        var pnlFonts = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };
        pnlFonts.Add(MakeEditorPanel("📥 1. Paste nội dung file ASS:", nameof(vm.TxtSearchFontsInput), null, nameof(vm.TxtSearchFontsStats)), 0, 0);
        pnlFonts.Add(MakeEditorPanel("✅ 2. Các Font CÓ SẴN trong máy:", nameof(vm.TxtFoundFonts), isReadOnly: true), 1, 0);
        pnlFonts.Add(MakeEditorPanel("⚠️ 3. Các Font ĐANG THIẾU:", nameof(vm.TxtMissingFonts), vm.CopyMissingFontsCommand, isReadOnly: true), 2, 0);

        var btnSearchGoogle = UiUtil.MakeButton("🔍 Tự động tìm kiếm Font thiếu trên Google", vm.SearchMissingFontsGoogleCommand);
        btnSearchGoogle.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnSearchGoogle.Foreground = Brushes.White;
        btnSearchGoogle.Padding = new Thickness(12, 6);
        btnSearchGoogle.Margin = new Thickness(4);
        pnlFonts.Add(btnSearchGoogle, 2, 1);

        // Subtab 6: ASS Font Adjust
        var pnlAssFont = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var fontControls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnMinus = UiUtil.MakeButton("➖ Giảm Size (-1)", vm.AssFontMinusCommand);
        var btnPlus = UiUtil.MakeButton("➕ Tăng Size (+1)", vm.AssFontPlusCommand);
        var tbDelta = new TextBlock { Text = "Delta: ", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White };
        var tbDeltaVal = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#38B6FF")), FontWeight = FontWeight.Bold };
        tbDeltaVal.Bind(TextBlock.TextProperty, new Binding(nameof(vm.AssFontSizeDelta)));

        var tbRenameFont = new TextBox { Width = 140, PlaceholderText = "Tên Font mới...", Background = new SolidColorBrush(Color.Parse("#181818")), Foreground = Brushes.White };
        tbRenameFont.Bind(TextBox.TextProperty, new Binding(nameof(vm.TxtNewFontName)) { Mode = BindingMode.TwoWay });
        var btnApplyFont = UiUtil.MakeButton("Áp dụng đổi Font", vm.ApplyNewFontNameToStylesCommand);

        fontControls.Children.Add(btnMinus);
        fontControls.Children.Add(btnPlus);
        fontControls.Children.Add(tbDelta);
        fontControls.Children.Add(tbDeltaVal);
        fontControls.Children.Add(new TextBlock { Text = "  |  ", Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center });
        fontControls.Children.Add(tbRenameFont);
        fontControls.Children.Add(btnApplyFont);

        pnlAssFont.Add(fontControls, 0, 0);
        Grid.SetColumnSpan(fontControls, 2);

        pnlAssFont.Add(MakeEditorPanel("📥 1. Paste đoạn [V4+ Styles] hoặc toàn bộ file ASS:", nameof(vm.TxtAssFontInput), null, nameof(vm.TxtAssFontCount)), 0, 1);
        pnlAssFont.Add(MakeEditorPanel("📤 2. Styles sau khi điều chỉnh:", nameof(vm.TxtAssFontOutput), vm.CopyAssFontOutputCommand, isReadOnly: true), 1, 1);

        // Subtab 7: Subtitle Merge
        var pnlMerge = new Grid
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
            },
            Margin = new Thickness(6)
        };
        pnlMerge.Add(MakeEditorPanel("🇬🇧 1. Engsub (Tiếng Anh / Phụ):", nameof(vm.TxtEngsubInput), null, nameof(vm.TxtEngsubCount)), 0, 0);
        pnlMerge.Add(MakeEditorPanel("🇻🇳 2. Vietsub (Tiếng Việt / Chính):", nameof(vm.TxtVietsubInput), null, nameof(vm.TxtVietsubCount)), 1, 0);
        pnlMerge.Add(MakeEditorPanel("🔀 3. Output Song ngữ (Giữ ngắt dòng):", nameof(vm.TxtMergeOutput), vm.CopyMergeOutputCommand, isReadOnly: true), 0, 1);
        pnlMerge.Add(MakeEditorPanel("📏 4. Output Song ngữ duỗi thẳng dòng (Unbreak):", nameof(vm.TxtMergeUnbreakOutput), vm.CopyMergeUnbreakOutputCommand, isReadOnly: true), 1, 1);

        tc.Items.Add(CreateSubTab(tc, "💬 Dialogue", pnlDialogue));
        tc.Items.Add(CreateSubTab(tc, "📐 Dialogue Normalize", pnlNorm));
        tc.Items.Add(CreateSubTab(tc, "🌐 Translate Sentence", pnlTransSentence));
        tc.Items.Add(CreateSubTab(tc, "🔤 Translate One Word", pnlTransWord));
        tc.Items.Add(CreateSubTab(tc, "🔍 Search Fonts", pnlFonts));
        tc.Items.Add(CreateSubTab(tc, "🎚️ ASS Font Adjust", pnlAssFont));
        tc.Items.Add(CreateSubTab(tc, "🔀 Subtitle Merge", pnlMerge));

        tc.SelectedIndex = 0;
        return tc;
    }

    // =========================================================================
    // 4. TAB: SUBTITLE DRAFT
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
        var btnPlus200 = UiUtil.MakeButton("⏱️ +200ms", vm.DraftShiftTimePlus200Command);
        var btnMinus200 = UiUtil.MakeButton("⏱️ -200ms", vm.DraftShiftTimeMinus200Command);
        var btnConnectGap = UiUtil.MakeButton("🔗 Connect Gap", vm.DraftConnectGapCommand);
        btnConnectGap.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConnectGap.Foreground = Brushes.White;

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

        pnlPanels.Add(MakeEditorPanel("📥 1. Phụ đề gốc (Paste vào đây):", nameof(vm.TxtDraftOriginal), null, nameof(vm.TxtDraftFormatBadge)), 0, 0);
        pnlPanels.Add(MakeEditorPanel("⏱️ 2. TimeCode (Sau khi dịch thời gian):", nameof(vm.TxtDraftTimeCode), isReadOnly: true), 1, 0);
        pnlPanels.Add(MakeEditorPanel("🔗 3. Connect Gap (Đã nối khoảng cách):", nameof(vm.TxtDraftConnectGap), isReadOnly: true), 0, 1);
        pnlPanels.Add(MakeEditorPanel("🎯 4. Kết quả Result (Hoàn tất):", nameof(vm.TxtDraftResult), vm.CopyDraftResultCommand, isReadOnly: true), 1, 1);

        root.Add(pnlPanels, 0, 1);
        return root;
    }

    // =========================================================================
    // 5. TAB: SUBTITLE GRID EDITOR
    // =========================================================================
    private Control MakeSubtitleGridEditorTab(SubtitleDraftViewModel vm)
    {
        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            },
            Margin = new Thickness(6)
        };

        var topBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8) };
        var btnLoad = UiUtil.MakeButton("📥 Nạp phụ đề từ Subtitle Draft", null);
        btnLoad.Click += (_, _) => vm.LoadSubtitleIntoGrid(null);
        var btnCopyAll = UiUtil.MakeButton("📋 Copy toàn bộ phụ đề", vm.CopyGridSubtitlesCommand);
        var lblStats = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#38B6FF")), FontWeight = FontWeight.Bold };
        lblStats.Bind(TextBlock.TextProperty, new Binding(nameof(vm.TxtGridTotalStats)));

        topBar.Children.Add(btnLoad);
        topBar.Children.Add(btnCopyAll);
        topBar.Children.Add(lblStats);
        root.Add(topBar, 0, 0);

        var tableView = TableViewExtras.MakeTableView(multiSelect: false);
        tableView.Width = double.NaN;
        tableView.Height = double.NaN;
        tableView.DataContext = vm;
        tableView.ItemsSource = vm.SubtitleGridRows;
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "#",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Number)),
            Width = new GridLength(45),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "Start Time",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.StartTime)),
            Width = new GridLength(110),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "End Time",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.EndTime)),
            Width = new GridLength(110),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "Duration",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Duration)),
            Width = new GridLength(75),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "Text",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Text)),
            Width = new GridLength(1, GridUnitType.Star),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "Style",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Style)),
            Width = new GridLength(90),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "Actor",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Actor)),
            Width = new GridLength(80),
        });
        tableView.Columns.Add(new SeTableViewColumn
        {
            Header = "CPS",
            CellTheme = UiUtil.TableViewCellTheme,
            HeaderTheme = UiUtil.TableViewColumnHeaderTheme,
            Binding = new Binding(nameof(SubtitleGridRowModel.Cps)),
            Width = new GridLength(55),
        });

        tableView.Bind(TableView.SelectedItemProperty, new Binding(nameof(vm.SelectedGridRow)) { Source = vm, Mode = BindingMode.TwoWay });
        root.Add(tableView, 0, 1);

        // Edit bar bên dưới
        var editBoxBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 8, 0, 0)
        };

        var editGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var timeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        timeRow.Children.Add(new TextBlock { Text = "Start:", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White });
        var tbStart = new TextBox { Width = 110, Background = new SolidColorBrush(Color.Parse("#181818")), Foreground = Brushes.White };
        tbStart.Bind(TextBox.TextProperty, new Binding(nameof(vm.CurrentGridStartTime)) { Mode = BindingMode.TwoWay });
        timeRow.Children.Add(tbStart);

        timeRow.Children.Add(new TextBlock { Text = "End:", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White });
        var tbEnd = new TextBox { Width = 110, Background = new SolidColorBrush(Color.Parse("#181818")), Foreground = Brushes.White };
        tbEnd.Bind(TextBox.TextProperty, new Binding(nameof(vm.CurrentGridEndTime)) { Mode = BindingMode.TwoWay });
        timeRow.Children.Add(tbEnd);

        var btnMinus100 = UiUtil.MakeButton("-100ms", vm.ShiftSelectedGridTimeMinus100Command);
        var btnPlus100 = UiUtil.MakeButton("+100ms", vm.ShiftSelectedGridTimePlus100Command);
        timeRow.Children.Add(btnMinus100);
        timeRow.Children.Add(btnPlus100);

        var btnSave = UiUtil.MakeButton("💾 Lưu dòng", vm.ApplyCurrentGridEditCommand);
        btnSave.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnSave.Foreground = Brushes.White;
        timeRow.Children.Add(btnSave);

        editGrid.Add(timeRow, 0, 0);

        var tbText = new TextBox
        {
            Height = 60,
            AcceptsReturn = true,
            Background = new SolidColorBrush(Color.Parse("#181818")),
            Foreground = Brushes.White,
            FontSize = 13
        };
        tbText.Bind(TextBox.TextProperty, new Binding(nameof(vm.CurrentGridText)) { Mode = BindingMode.TwoWay });
        editGrid.Add(tbText, 0, 1);

        editBoxBorder.Child = editGrid;
        root.Add(editBoxBorder, 0, 2);

        return root;
    }

    // =========================================================================
    // 6. TAB: CONVERT TEXT TO SUBTITLE
    // =========================================================================
    private Control MakeConvertTextToSubMasterTab(SubtitleDraftViewModel vm)
    {
        var tc = new TabControl();
        ApplyDarkSubTabControlStyles(tc);

        // Subtab 1: Text to Subtitle
        var pnlTextSub = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topSub1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnConv1 = UiUtil.MakeButton("⚙️ Chuyển văn bản sang Phụ đề", vm.ConvertTextToSubtitleActionCommand);
        btnConv1.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv1.Foreground = Brushes.White;
        topSub1.Children.Add(btnConv1);
        pnlTextSub.Add(topSub1, 0, 0);
        Grid.SetColumnSpan(topSub1, 2);

        pnlTextSub.Add(MakeEditorPanel("📥 1. Nhập đoạn văn bản thô (Tự ngắt câu):", nameof(vm.TxtTextToSubInput)), 0, 1);
        pnlTextSub.Add(MakeEditorPanel("📤 2. Phụ đề kết quả (SRT):", nameof(vm.TxtTextToSubOutput), vm.CopyTextToSubCommand, isReadOnly: true), 1, 1);

        // Subtab 2: Text to Subtitle with Actor
        var pnlActor = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topSub2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnConv2 = UiUtil.MakeButton("🎭 Tạo phụ đề có Actor (ASS)", vm.ConvertActorSubActionCommand);
        btnConv2.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnConv2.Foreground = Brushes.White;
        topSub2.Children.Add(btnConv2);
        pnlActor.Add(topSub2, 0, 0);
        Grid.SetColumnSpan(topSub2, 2);

        pnlActor.Add(MakeEditorPanel("📥 1. Nhập kịch bản (VD: [Nam]: Xin chào | Lan: Chào bạn):", nameof(vm.TxtActorSubInput)), 0, 1);
        pnlActor.Add(MakeEditorPanel("📤 2. Phụ đề ASS có gắn Actor tương ứng:", nameof(vm.TxtActorSubOutput), vm.CopyActorSubCommand, isReadOnly: true), 1, 1);

        // Subtab 3: Multiple Replace
        var pnlMultiRep = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topSub3 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnRunRep = UiUtil.MakeButton("🔄 Thực hiện Thay thế hàng loạt", vm.RunMultipleReplaceActionCommand);
        btnRunRep.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRunRep.Foreground = Brushes.White;
        topSub3.Children.Add(btnRunRep);
        pnlMultiRep.Add(topSub3, 0, 0);
        Grid.SetColumnSpan(topSub3, 3);

        pnlMultiRep.Add(MakeEditorPanel("📥 1. Văn bản / Phụ đề cần thay thế:", nameof(vm.TxtMultiReplaceInput)), 0, 1);
        pnlMultiRep.Add(MakeEditorPanel("📋 2. Quy tắc (TừCầnTìm|TừThayThế):", nameof(vm.TxtMultiReplaceRules)), 1, 1);
        pnlMultiRep.Add(MakeEditorPanel("📤 3. Kết quả sau khi thay thế:", nameof(vm.TxtMultiReplaceOutput), vm.CopyMultiReplaceCommand, isReadOnly: true), 2, 1);

        // Subtab 4: Adjust Duration
        var pnlAdjust = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topSub4 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnRunAdj = UiUtil.MakeButton("⏱️ Cân chỉnh thời lượng phụ đề", vm.RunAdjustDurationActionCommand);
        btnRunAdj.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRunAdj.Foreground = Brushes.White;
        topSub4.Children.Add(btnRunAdj);
        pnlAdjust.Add(topSub4, 0, 0);
        Grid.SetColumnSpan(topSub4, 2);

        pnlAdjust.Add(MakeEditorPanel("📥 1. Phụ đề cần cân chỉnh:", nameof(vm.TxtAdjustDurInput)), 0, 1);
        pnlAdjust.Add(MakeEditorPanel("📤 2. Phụ đề sau khi chuẩn hóa Duration:", nameof(vm.TxtAdjustDurOutput), vm.CopyAdjustDurCommand, isReadOnly: true), 1, 1);

        // Subtab 5: Sentence to Word by Word
        var pnlWordByWord = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            },
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
            },
            Margin = new Thickness(6)
        };

        var topSub5 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 6) };
        var btnRunWord = UiUtil.MakeButton("🔤 Tách câu thành từng từ (Word by Word)", vm.RunSentenceToWordActionCommand);
        btnRunWord.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRunWord.Foreground = Brushes.White;
        topSub5.Children.Add(btnRunWord);
        pnlWordByWord.Add(topSub5, 0, 0);
        Grid.SetColumnSpan(topSub5, 2);

        pnlWordByWord.Add(MakeEditorPanel("📥 1. Phụ đề câu nguyên bản:", nameof(vm.TxtSentenceToWordInput)), 0, 1);
        pnlWordByWord.Add(MakeEditorPanel("📤 2. Phụ đề chia nhỏ từng từ kèm Timecode:", nameof(vm.TxtSentenceToWordOutput), vm.CopySentenceToWordCommand, isReadOnly: true), 1, 1);

        tc.Items.Add(CreateSubTab(tc, "⚒️ Text to Subtitle", pnlTextSub));
        tc.Items.Add(CreateSubTab(tc, "🎭 Text to Sub with Actor", pnlActor));
        tc.Items.Add(CreateSubTab(tc, "🔄 Multiple Replace", pnlMultiRep));
        tc.Items.Add(CreateSubTab(tc, "⏱️ Adjust Duration", pnlAdjust));
        tc.Items.Add(CreateSubTab(tc, "🔤 Sentence to Word", pnlWordByWord));

        tc.SelectedIndex = 0;
        return tc;
    }

    private Control MakeEditorPanel(string title, string bindingProp, IRelayCommand? copyCmd = null, string? badgeBindingProp = null, bool isReadOnly = false)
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

        if (copyCmd != null)
        {
            var btnCopy = UiUtil.MakeButton("📋 Copy", copyCmd);
            btnCopy.Padding = new Thickness(8, 2);
            btnCopy.FontSize = 11;
            btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
            btnCopy.Foreground = Brushes.White;
            header.Add(btnCopy, 1, 0);
        }

        grid.Add(header, 0, 0);

        var tb = CreateEditorTextBox(bindingProp, isReadOnly);
        grid.Add(tb, 0, 1);

        return grid;
    }
}

