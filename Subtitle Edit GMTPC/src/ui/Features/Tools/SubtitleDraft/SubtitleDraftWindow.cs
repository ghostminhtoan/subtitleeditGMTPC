using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services;
using Nikse.SubtitleEdit.Logic;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft;

public partial class SubtitleDraftWindow : Window
{
    private readonly SubtitleDraftViewModel _vm;
    private readonly List<TextBox> _wrappedTextBoxes = new();

    public SubtitleDraftWindow(SubtitleDraftViewModel vm)
    {
        _vm = vm;
        DataContext = vm;
        vm.Window = this;
        Activated += (_, _) => vm.OnWindowActivated();
        Closed += (_, _) => vm.DisposeRulesWatchers();

        Title = "Subtitle draft GMTPC - Phụ đề .SRT / .ASS";
        Width = 1150;
        Height = 700;
        MinWidth = 900;
        MinHeight = 550;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        CanResize = true;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse("#1E1E1E"));

        var rootGrid = new Grid
        {
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Top Tab Bar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }, // Main Body
                new RowDefinition { Height = GridLength.Auto }, // Footer Status
            }
        };

        // Top Header
        rootGrid.Add(MakeTopHeader(vm), 0, 0);

        // Main Tab Control (Parent Tabs - LuÃ´n luÃ´n ná»n Ä‘en chá»¯ tráº¯ng)
        var mainTabControl = new TabControl
        {
            Margin = new Thickness(8, 2, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
        };

        TabItem MakeParentTab(string title, Control content)
        {
            var headerBlock = new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                Foreground = Brushes.White,
                FontWeight = FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var headerBorder = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
                Padding = new Thickness(12, 7),
                Child = headerBlock
            };

            var tabItem = new TabItem
            {
                Header = headerBorder,
                Tag = title,
                Content = content,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
                Foreground = Brushes.White,
            };

            tabItem.PointerEntered += (_, _) =>
            {
                if (mainTabControl.SelectedItem != tabItem)
                {
                    headerBorder.Background = new SolidColorBrush(Color.Parse("#383838"));
                    headerBlock.Foreground = Brushes.White;
                }
            };

            tabItem.PointerExited += (_, _) =>
            {
                if (mainTabControl.SelectedItem != tabItem)
                {
                    headerBorder.Background = new SolidColorBrush(Color.Parse("#1E1E1E"));
                    headerBlock.Foreground = new SolidColorBrush(Color.Parse("#D4D4D4"));
                }
            };

            return tabItem;
        }

        var tabHardware = MakeParentTab("\U0001F4BB Hardware info", MakeHardwareInfoTab(vm));
        var tabTutorials = MakeParentTab("\U0001F4D6 Tutorials", MakeTutorialsTab(vm));
        var tabSubTools = MakeParentTab("\uD83D\uDEE0\uFE0F Subtitle Tools", MakeSubtitleToolsMasterTab(vm));
        var tabSubDraft = MakeParentTab("\U0001F4CB Subtitle Draft", MakeSubtitleDraftMasterTab(vm));
        var tabTextToSub = MakeParentTab("\u2692\uFE0F Convert Text to Subtitle", MakeConvertTextToSubMasterTab(vm));
        var tabKaraoke = MakeParentTab("\U0001F3A4 Karaoke", MakeKaraokeMasterTab(vm));

        mainTabControl.Items.Add(tabHardware);
        mainTabControl.Items.Add(tabTutorials);
        mainTabControl.Items.Add(tabSubTools);
        mainTabControl.Items.Add(tabSubDraft);
        mainTabControl.Items.Add(tabTextToSub);
        mainTabControl.Items.Add(tabKaraoke);

        void UpdateParentHeaders()
        {
            foreach (var item in mainTabControl.Items)
            {
                if (item is TabItem ti && ti.Header is Border bd && bd.Child is TextBlock tb)
                {
                    if (ti == mainTabControl.SelectedItem)
                    {
                        tb.Foreground = Brushes.White;
                        tb.FontWeight = FontWeight.Bold;
                        bd.Background = new SolidColorBrush(Color.Parse("#2D2D30"));
                        ti.Background = new SolidColorBrush(Color.Parse("#2D2D30"));
                    }
                    else
                    {
                        tb.Foreground = new SolidColorBrush(Color.Parse("#D4D4D4"));
                        tb.FontWeight = FontWeight.Normal;
                        bd.Background = new SolidColorBrush(Color.Parse("#1E1E1E"));
                        ti.Background = new SolidColorBrush(Color.Parse("#1E1E1E"));
                    }
                }
            }
        }

        mainTabControl.SelectionChanged += (_, _) =>
        {
            UpdateParentHeaders();
        };

        mainTabControl.Styles.Add(new Style(x => x.OfType<TabItem>())
        {
            Setters =
            {
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#1E1E1E"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
                new Setter(TabItem.FontSizeProperty, 12.5),
            }
        });
        mainTabControl.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":selected"))
        {
            Setters =
            {
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#2D2D30"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
                new Setter(TabItem.FontWeightProperty, FontWeight.Bold),
            }
        });
        mainTabControl.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TabItem.BackgroundProperty, new SolidColorBrush(Color.Parse("#383838"))),
                new Setter(TabItem.ForegroundProperty, Brushes.White),
            }
        });

        mainTabControl.SelectedItem = tabKaraoke;
        UpdateParentHeaders();

        var tabParentContainer = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            Child = mainTabControl,
        };
        rootGrid.Add(tabParentContainer, 1, 0);

        // Footer
        rootGrid.Add(MakeFooter(vm), 2, 0);

        // Toast overlay
        var toastBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#0078D4")),
            BorderBrush = new SolidColorBrush(Color.Parse("#005A9E")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 8),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 45, 0, 0),
            ZIndex = 999,
            [!Visual.IsVisibleProperty] = new Binding(nameof(vm.IsToastVisible)),
            Child = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                [!TextBlock.TextProperty] = new Binding(nameof(vm.ToastMessage)),
            }
        };

        var overlayContainer = new Panel();
        overlayContainer.Children.Add(rootGrid);
        overlayContainer.Children.Add(toastBorder);

        Content = overlayContainer;

        // Register word wrap toggle handler
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IsWordWrap))
            {
                UpdateWordWrap();
            }
        };

        UpdateWordWrap();
    }

    private void UpdateWordWrap()
    {
        var wrapping = _vm.IsWordWrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        foreach (var tb in _wrappedTextBoxes)
        {
            tb.TextWrapping = wrapping;
        }
    }

    private Control MakeTopHeader(SubtitleDraftViewModel vm)
    {
        var bar = new Grid
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            Margin = new Thickness(0, 0, 0, 2),
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };

        var rightStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(8, 4),
            Spacing = 8
        };

        var btnWordWrap = UiUtil.MakeButton("Word Wrap: ON", vm.ToggleWordWrapCommand);
        btnWordWrap.Padding = new Thickness(10, 4);
        btnWordWrap.FontSize = 11;
        btnWordWrap.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnWordWrap.Foreground = Brushes.White;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.IsWordWrap))
            {
                btnWordWrap.Content = vm.IsWordWrap ? "Word Wrap: ON" : "Word Wrap: OFF";
                btnWordWrap.Background = vm.IsWordWrap
                    ? new SolidColorBrush(Color.Parse("#0078D4"))
                    : new SolidColorBrush(Color.Parse("#444444"));
            }
        };

        rightStack.Children.Add(btnWordWrap);

        bar.Add(rightStack, 0, 1);
        return bar;
    }

    private Control MakeFooter(SubtitleDraftViewModel vm)
    {
        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1A1A1A")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 6),
            Child = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#A0A0A0")),
                [!TextBlock.TextProperty] = new Binding(nameof(vm.ActiveTabFooter))
            }
        };
    }

    private Control MakePlaceholderTab(string name)
    {
        return new Border
        {
            Padding = new Thickness(24),
            Child = new TextBlock
            {
                Text = $"Tab [{name}] sẽ được tích hợp tiếp theo trong các phiên bản sau theo yêu cầu.",
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.Parse("#888888")),
            }
        };
    }

    private Control MakeKaraokeMasterTab(SubtitleDraftViewModel vm)
    {
        var karaokeTabControl = new TabControl
        {
            Background = new SolidColorBrush(Color.Parse("#1E1E1E")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        TabItem MakeSubTab(string title, Control content)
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
                if (karaokeTabControl.SelectedItem != tabItem)
                {
                    headerBorder.Background = new SolidColorBrush(Color.Parse("#383838"));
                    headerBlock.Foreground = Brushes.White;
                }
            };

            tabItem.PointerExited += (_, _) =>
            {
                if (karaokeTabControl.SelectedItem != tabItem)
                {
                    headerBorder.Background = new SolidColorBrush(Color.Parse("#252526"));
                    headerBlock.Foreground = new SolidColorBrush(Color.Parse("#E0E0E0"));
                }
            };

            return tabItem;
        }

        var subAutoKaraoke = MakeSubTab("⚡ Auto Karaoke (Youka)", MakeSubTabAutoKaraoke(vm));
        var subZero = MakeSubTab("⏱️ Zero Time", MakeSubTabZeroTime(vm));
        var subViet = MakeSubTab("🇻🇳 Karaoke Vietnamese", MakeSubTabKaraokeViet(vm));
        var subEng = MakeSubTab("🇬🇧 Karaoke English", MakeSubTabKaraokeEng(vm));
        var subJap = MakeSubTab("🗾 Karaoke Japanese", MakeSubTabKaraokeJap(vm));
        var subChinesePinyin = MakeSubTab("🇨🇳 Karaoke Chinese (Pinyin)", MakeSubTabKaraokeChinesePinyin(vm));
        var subJapRomaji = MakeSubTab("🇯🇵 Japanese to Romaji", MakeSubTabJapToRomaji(vm));
        var subMerge = MakeSubTab("🔀 Karaoke Merge / Split", MakeSubTabKaraokeMerge(vm));
        var sub1to2 = MakeSubTab("🎤 1 to 2 Style Karaoke", MakeSubTabOneToTwoStyle(vm));
        var subSync = MakeSubTab("🎵 Karaoke Sync", MakeSubTabKaraokeSync(vm));
        var subEffect = MakeSubTab("✨ Effect", MakeSubTabEffect(vm));

        karaokeTabControl.Items.Add(subAutoKaraoke);
        karaokeTabControl.Items.Add(subZero);
        karaokeTabControl.Items.Add(subViet);
        karaokeTabControl.Items.Add(subEng);
        karaokeTabControl.Items.Add(subJap);
        karaokeTabControl.Items.Add(subChinesePinyin);
        karaokeTabControl.Items.Add(subJapRomaji);
        karaokeTabControl.Items.Add(subMerge);
        karaokeTabControl.Items.Add(sub1to2);
        karaokeTabControl.Items.Add(subSync);
        karaokeTabControl.Items.Add(subEffect);

        void UpdateHeaders()
        {
            foreach (var item in karaokeTabControl.Items)
            {
                if (item is TabItem ti && ti.Header is Border bd && bd.Child is TextBlock tb)
                {
                    if (ti == karaokeTabControl.SelectedItem)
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
        }

        karaokeTabControl.SelectionChanged += (_, _) =>
        {
            UpdateHeaders();

            if (karaokeTabControl.SelectedItem is TabItem ti)
            {
                var h = ti.Tag?.ToString() ?? (ti.Header is TextBlock tb ? tb.Text : ti.Header?.ToString()) ?? "";
                if (h.Contains("Auto Karaoke")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Auto Karaoke Transcript GMTPC (Youka-style Syllable Forced Alignment)";
                else if (h.Contains("Zero Time")) vm.ActiveTabFooter = "Tác giả: Ma Minh Toàn 1993 | Zero Time GMTPC | Đặt toàn bộ time code về 00:00:00,000";
                else if (h.Contains("Vietnamese")) vm.ActiveTabFooter = "Tác giả: Ma Minh Toàn 1993 | Karaoke Vietnamese GMTPC";
                else if (h.Contains("English")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Karaoke English GMTPC";
                else if (h.Contains("Japanese to Romaji")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Japanese to Romaji Generator GMTPC";
                else if (h.Contains("Japanese")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Karaoke Japanese Romaji GMTPC";
                else if (h.Contains("Chinese") || h.Contains("Pinyin")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Karaoke Chinese Pinyin GMTPC";
                else if (h.Contains("Merge")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | Karaoke Merge GMTPC";
                else if (h.Contains("1 to 2")) vm.ActiveTabFooter = "Author: Ma Minh Toàn 1993 | 1 to 2 Style Karaoke GMTPC (Chuyển đổi phụ đề Karaoke 2 Style Arirang / California)";
                else if (h.Contains("Sync")) vm.ActiveTabFooter = "Tác giả: Ma Minh Toàn 1993 | Karaoke Sync GMTPC | Đồng bộ time code phụ đề karaoke";
                else if (h.Contains("Effect")) vm.ActiveTabFooter = "Tác giả: Ma Minh Toàn 1993 | Effect GMTPC | Tạo hiệu ứng ASS Override Tags";
            }
        };

        vm.RequestSwitchTo1To2StyleTab = (tabName) =>
        {
            foreach (var item in karaokeTabControl.Items)
            {
                if (item is TabItem ti)
                {
                    var tag = ti.Tag?.ToString() ?? "";
                    if (tag.Contains(tabName, StringComparison.OrdinalIgnoreCase))
                    {
                        karaokeTabControl.SelectedItem = ti;
                        break;
                    }
                }
            }
        };

        karaokeTabControl.Styles.Add(new Style(x => x.OfType<TabItem>())
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, new SolidColorBrush(Color.Parse("#D4D4D4"))),
                new Setter(TabItem.FontSizeProperty, 12.0),
            }
        });
        karaokeTabControl.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":selected"))
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, new SolidColorBrush(Color.Parse("#38B6FF"))),
                new Setter(TabItem.FontWeightProperty, FontWeight.Bold),
            }
        });
        karaokeTabControl.Styles.Add(new Style(x => x.OfType<TabItem>().Class(":pointerover"))
        {
            Setters =
            {
                new Setter(TabItem.ForegroundProperty, Brushes.White),
            }
        });

        karaokeTabControl.SelectedItem = subAutoKaraoke;
        UpdateHeaders();

        return karaokeTabControl;
    }

    private TextBox CreateEditorTextBox(string bindingProperty, bool isReadOnly = false, bool isConsolas = false)
    {
        var tb = new TextBox
        {
            AcceptsReturn = true,
            AcceptsTab = true,
            IsReadOnly = isReadOnly,
            Background = new SolidColorBrush(Color.Parse("#181818")),
            Foreground = new SolidColorBrush(Color.Parse("#E0E0E0")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            FontSize = 13.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 4, 0, 0),
        };

        if (isConsolas)
        {
            tb.FontFamily = new FontFamily("Consolas, Courier New, monospace");
        }

        tb.Bind(TextBox.TextProperty, new Binding(bindingProperty) { Mode = isReadOnly ? BindingMode.OneWay : BindingMode.TwoWay });
        _wrappedTextBoxes.Add(tb);
        return tb;
    }

    private Border WrapPanelBorder(string title, Control content, Control? headerRight = null, Control? bottomButton = null)
    {
        var grid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto },
            }
        };

        var headerRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };

        var lbl = new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.SemiBold,
            FontSize = 12.5,
            Foreground = new SolidColorBrush(Color.Parse("#00BCF9")),
            VerticalAlignment = VerticalAlignment.Center,
        };
        headerRow.Add(lbl, 0, 0);

        if (headerRight != null)
        {
            headerRow.Add(headerRight, 0, 1);
        }

        grid.Add(headerRow, 0, 0);
        grid.Add(content, 1, 0);

        if (bottomButton != null)
        {
            var btnBox = new Border
            {
                Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = bottomButton
            };
            grid.Add(btnBox, 2, 0);
        }

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4),
            Child = grid
        };
    }

    // -------------------------------------------------------------
    // SUBTAB 1: ZERO TIME
    // -------------------------------------------------------------
    private Control MakeSubTabZeroTime(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtZeroFormat))
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtZeroInput));
        var p1 = WrapPanelBorder("📄 Input Subtitle (Paste vào đây)", tbIn, countText);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtZeroOutput), isReadOnly: true, isConsolas: true);
        var btnCopy = UiUtil.MakeButton("📋 Copy Zero Time", vm.CopyZeroCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var p2 = WrapPanelBorder("⏱️ Zero Time Output (00:00:00,000)", tbOut, null, btnCopy);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        return grid;
    }

    // -------------------------------------------------------------
    // HELPER: KARAOKE WORD LIST TOOLBAR (6 NÚT CHUẨN NET 4.8)
    // -------------------------------------------------------------
    private static WrapPanel MakeKaraokeWordListToolbar(
        CommunityToolkit.Mvvm.Input.IRelayCommand loadDefaultCmd,
        CommunityToolkit.Mvvm.Input.IRelayCommand editWordListCmd,
        CommunityToolkit.Mvvm.Input.IRelayCommand customSongCmd,
        CommunityToolkit.Mvvm.Input.IRelayCommand addWordCmd,
        CommunityToolkit.Mvvm.Input.IRelayCommand saveCmd,
        CommunityToolkit.Mvvm.Input.IRelayCommand loadCmd)
    {
        var toolStack = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 8)
        };

        Button MakeBtn(string text, CommunityToolkit.Mvvm.Input.IRelayCommand cmd)
        {
            var btn = UiUtil.MakeButton(text, cmd);
            btn.FontSize = 10;
            btn.Padding = new Thickness(10, 5);
            btn.Margin = new Thickness(0, 0, 4, 4);
            btn.Background = new SolidColorBrush(Color.Parse("#0078D4"));
            btn.Foreground = Brushes.White;
            btn.FontWeight = FontWeight.SemiBold;
            return btn;
        }

        toolStack.Children.Add(MakeBtn("🔄 Load Default", loadDefaultCmd));
        toolStack.Children.Add(MakeBtn("✏️ Edit Word List", editWordListCmd));
        toolStack.Children.Add(MakeBtn("🎵 Custom Song List", customSongCmd));
        toolStack.Children.Add(MakeBtn("➕ Add To Word List", addWordCmd));
        toolStack.Children.Add(MakeBtn("💾 Save", saveCmd));
        toolStack.Children.Add(MakeBtn("📂 Load", loadCmd));

        return toolStack;
    }

    // -------------------------------------------------------------
    // SUBTAB 2: KARAOKE VIETNAMESE
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeViet(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtKaraokeVietCount))
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtKaraokeVietInput));
        var p1 = WrapPanelBorder("📝 Lời bài hát (Paste vào đây)", tbIn, countText);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtKaraokeVietOutput), isReadOnly: true);
        var p2 = WrapPanelBorder("🎤 Karaoke Output (∞ và ♫)", tbOut);

        var toolStack = MakeKaraokeWordListToolbar(
            vm.LoadDefaultWordListVietCommand,
            vm.EditWordListVietCommand,
            vm.CustomSongListVietCommand,
            vm.AddToWordListVietCommand,
            vm.SaveWordListVietCommand,
            vm.LoadWordListVietCommand);

        var editContainer = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        editContainer.Add(toolStack, 0, 0);
        var tbEdit = CreateEditorTextBox(nameof(vm.TxtKaraokeVietEditable));
        editContainer.Add(tbEdit, 1, 0);

        var btnCopy = UiUtil.MakeButton("📋 Copy Karaoke", vm.CopyKaraokeVietCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var p3 = WrapPanelBorder("✏️ Karaoke Editable (Chỉnh sửa)", editContainer, null, btnCopy);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        grid.Add(p3, 0, 2);

        KaraokeSelectionSyncHelper.Attach(tbIn, tbOut, tbEdit, () => vm.CurrentVietMappingResult);

        return grid;
    }

    // -------------------------------------------------------------
    // SUBTAB 3: KARAOKE ENGLISH
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeEng(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtKaraokeEngCount))
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtKaraokeEngInput));
        var p1 = WrapPanelBorder("📝 English Lyrics (Paste here)", tbIn, countText);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtKaraokeEngOutput), isReadOnly: true);
        var p2 = WrapPanelBorder("🎤 Karaoke Output (∞ and ♫)", tbOut);

        var toolStack = MakeKaraokeWordListToolbar(
            vm.LoadDefaultWordListCommand,
            vm.EditWordListCommand,
            vm.CustomSongListCommand,
            vm.AddToWordListCommand,
            vm.SaveWordListCommand,
            vm.LoadWordListCommand);

        var editContainer = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        editContainer.Add(toolStack, 0, 0);
        var tbEdit = CreateEditorTextBox(nameof(vm.TxtKaraokeEngEditable));
        editContainer.Add(tbEdit, 1, 0);

        var btnCopy = UiUtil.MakeButton("📋 Copy Karaoke", vm.CopyKaraokeEngCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var p3 = WrapPanelBorder("✏️ Editable (Modify)", editContainer, null, btnCopy);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        grid.Add(p3, 0, 2);

        KaraokeSelectionSyncHelper.Attach(tbIn, tbOut, tbEdit, () => vm.CurrentEngMappingResult);

        return grid;
    }

    // -------------------------------------------------------------
    // SUBTAB 4: KARAOKE JAPANESE
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeJap(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtKaraokeJapCount))
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtKaraokeJapInput));
        var p1 = WrapPanelBorder("📝 Japanese Romaji Lyrics (Paste here)", tbIn, countText);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtKaraokeJapOutput), isReadOnly: true);
        var p2 = WrapPanelBorder("🎤 Karaoke Output (∞ and ♫)", tbOut);

        var toolStack = MakeKaraokeWordListToolbar(
            vm.LoadDefaultWordListJapCommand,
            vm.EditWordListJapCommand,
            vm.CustomSongListJapCommand,
            vm.AddToWordListJapCommand,
            vm.SaveWordListJapCommand,
            vm.LoadWordListJapCommand);

        var editContainer = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        editContainer.Add(toolStack, 0, 0);
        var tbEdit = CreateEditorTextBox(nameof(vm.TxtKaraokeJapEditable));
        editContainer.Add(tbEdit, 1, 0);

        var btnCopy = UiUtil.MakeButton("📋 Copy Karaoke", vm.CopyKaraokeJapCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var p3 = WrapPanelBorder("✏️ Editable (Modify)", editContainer, null, btnCopy);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        grid.Add(p3, 0, 2);

        KaraokeSelectionSyncHelper.Attach(tbIn, tbOut, tbEdit, () => vm.CurrentJapMappingResult);

        return grid;
    }

    // -------------------------------------------------------------
    // SUBTAB: KARAOKE CHINESE PINYIN
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeChinesePinyin(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtKaraokeChinesePinyinCount))
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtKaraokeChinesePinyinInput));
        var p1 = WrapPanelBorder("📝 Chinese Pinyin Lyrics (Paste here)", tbIn, countText);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtKaraokeChinesePinyinOutput), isReadOnly: true);
        var p2 = WrapPanelBorder("🎤 Karaoke Output (∞ and ♫)", tbOut);

        var toolStack = MakeKaraokeWordListToolbar(
            vm.LoadDefaultWordListChinesePinyinCommand,
            vm.EditWordListChinesePinyinCommand,
            vm.CustomSongListChinesePinyinCommand,
            vm.AddToWordListChinesePinyinCommand,
            vm.SaveWordListChinesePinyinCommand,
            vm.LoadWordListChinesePinyinCommand);

        var editContainer = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }
            }
        };
        editContainer.Add(toolStack, 0, 0);
        var tbEdit = CreateEditorTextBox(nameof(vm.TxtKaraokeChinesePinyinEditable));
        editContainer.Add(tbEdit, 1, 0);

        var btnCopy = UiUtil.MakeButton("📋 Copy Karaoke", vm.CopyKaraokeChinesePinyinCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var p3 = WrapPanelBorder("✏️ Editable (Modify)", editContainer, null, btnCopy);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        grid.Add(p3, 0, 2);

        KaraokeSelectionSyncHelper.Attach(tbIn, tbOut, tbEdit, () => vm.CurrentChinesePinyinMappingResult);

        return grid;
    }

    // -------------------------------------------------------------
    // SUBTAB 5: JAPANESE TO ROMAJI
    // -------------------------------------------------------------
    private Control MakeSubTabJapToRomaji(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        // Left Header buttons
        var leftHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var btnSample = UiUtil.MakeButton("📋 Dán mẫu thử", vm.PasteSampleJapCommand);
        btnSample.FontSize = 10.5;
        btnSample.Padding = new Thickness(6, 2);
        var btnClear = UiUtil.MakeButton("🧹 Xóa", vm.ClearJapToRomajiInputCommand);
        btnClear.FontSize = 10.5;
        btnClear.Padding = new Thickness(6, 2);
        leftHeader.Children.Add(btnSample);
        leftHeader.Children.Add(btnClear);

        var leftBox = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        var tbIn = CreateEditorTextBox(nameof(vm.TxtJapToRomajiInput));
        var chkAuto = new CheckBox
        {
            Content = "⚡ Tự động chuyển đổi khi nhập (Auto Convert)",
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.AutoConvertJapToRomaji)) { Mode = BindingMode.TwoWay }
        };
        leftBox.Add(tbIn, 0, 0);
        leftBox.Add(chkAuto, 1, 0);

        var p1 = WrapPanelBorder("📝 Japanese Input (Kanji / Kana)", leftBox, leftHeader);

        // Right panel with options
        var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var cmbMacron = new ComboBox
        {
            Width = 140,
            Height = 24,
            FontSize = 10.5,
            ItemsSource = new[] { "Wapuro (ou, uu)", "Hepburn dấu (ō, ū)", "Hepburn (o, u)" },
            [!SelectingItemsControl.SelectedIndexProperty] = new Binding(nameof(vm.SelectedMacronIndex)) { Mode = BindingMode.TwoWay }
        };
        var cmbCasing = new ComboBox
        {
            Width = 130,
            Height = 24,
            FontSize = 10.5,
            ItemsSource = new[] { "Mặc định", "Thường (lower)", "Đầu dòng (Sentence)", "Đầu từ (Title)" },
            [!SelectingItemsControl.SelectedIndexProperty] = new Binding(nameof(vm.SelectedCasingIndex)) { Mode = BindingMode.TwoWay }
        };
        rightHeader.Children.Add(cmbMacron);
        rightHeader.Children.Add(cmbCasing);

        var rightBox = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };
        var tbOut = CreateEditorTextBox(nameof(vm.TxtJapToRomajiOutput));
        var bottomActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var btnRun = UiUtil.MakeButton("🚀 Chuyển sang Romaji", vm.ConvertJapToRomajiCommand);
        btnRun.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnRun.Foreground = Brushes.White;
        var btnSend = UiUtil.MakeButton("🎤 Chuyển sang Karaoke Jap", vm.SendToKaraokeJapaneseCommand);
        btnSend.Background = new SolidColorBrush(Color.Parse("#2B579A"));
        btnSend.Foreground = Brushes.White;
        var btnCopy = UiUtil.MakeButton("📋 Copy Romaji", vm.CopyRomajiCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#107C41"));
        btnCopy.Foreground = Brushes.White;

        bottomActions.Children.Add(btnRun);
        bottomActions.Children.Add(btnSend);
        bottomActions.Children.Add(btnCopy);

        rightBox.Add(tbOut, 0, 0);
        rightBox.Add(bottomActions, 1, 0);

        var p2 = WrapPanelBorder("🈸 Romaji Output", rightBox, rightHeader);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        return grid;
    }

    // -------------------------------------------------------------
    // SUBTAB 6: KARAOKE MERGE & SPLIT
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeMerge(SubtitleDraftViewModel vm)
    {
        var mainGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Toolbar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } // Body
            }
        };

        // Top Toolbar
        var toolWrap = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(4, 2, 4, 4)
        };

        var lblMode = new TextBlock
        {
            Text = "Chế độ:",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#AAAAAA")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        };

        var cmbMode = new ComboBox
        {
            Background = new SolidColorBrush(Color.Parse("#2D2D2D")),
            Foreground = Brushes.White,
            FontSize = 11,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cmbMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "🔀 Gộp câu (Merge - các dòng âm tiết thành 1 câu {\\k})", Foreground = Brushes.White, FontSize = 11 } });
        cmbMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "✂️ Tách từ (Split - câu {\\k} thành từng dòng âm tiết)", Foreground = Brushes.White, FontSize = 11 } });
        cmbMode.Bind(SelectingItemsControl.SelectedIndexProperty, new Binding(nameof(vm.SelectedKaraokeMergeModeIndex)) { Mode = BindingMode.TwoWay });

        var btnMerge = UiUtil.MakeButton("🔀 Merge", vm.MergeKaraokeCommand);
        btnMerge.FontSize = 10.5;
        btnMerge.Padding = new Thickness(8, 2);
        btnMerge.Margin = new Thickness(0, 0, 4, 0);
        btnMerge.Background = new SolidColorBrush(Color.Parse("#238636"));
        btnMerge.Foreground = Brushes.White;

        var btnSplit = UiUtil.MakeButton("✂️ Split", vm.SplitKaraokeCommand);
        btnSplit.FontSize = 10.5;
        btnSplit.Padding = new Thickness(8, 2);
        btnSplit.Margin = new Thickness(0, 0, 8, 0);
        btnSplit.Background = new SolidColorBrush(Color.Parse("#8957E5"));
        btnSplit.Foreground = Brushes.White;

        var chkK = new CheckBox
        {
            Content = "Thẻ karaoke {\\k...}",
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkKaraokeMergeIncludeK)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkK, "Bật/tắt chèn thẻ {\\k...} khi thực hiện Gộp câu (Merge)");

        var chkSymbols = new CheckBox
        {
            Content = "Ký hiệu ∞ / ♫",
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkKaraokeSplitIncludeSymbols)) { Mode = BindingMode.TwoWay }
        };
        ToolTip.SetTip(chkSymbols, "Thêm ký hiệu ∞ ở đầu câu và ♫ ở cuối từ khi thực hiện Tách từ (Split)");

        var countText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#888888")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtKaraokeMergeCount))
        };

        toolWrap.Children.Add(lblMode);
        toolWrap.Children.Add(cmbMode);
        toolWrap.Children.Add(btnMerge);
        toolWrap.Children.Add(btnSplit);
        toolWrap.Children.Add(chkK);
        toolWrap.Children.Add(chkSymbols);
        toolWrap.Children.Add(countText);

        mainGrid.Add(toolWrap, 0, 0);

        // Body 2 columns
        var bodyGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var leftBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var btnPaste = UiUtil.MakeButton("📋 Dán", vm.PasteInputKaraokeMergeCommand);
        btnPaste.FontSize = 10;
        btnPaste.Padding = new Thickness(6, 2);
        var btnClr = UiUtil.MakeButton("🧹 Xóa", vm.ClearKaraokeMergeCommand);
        btnClr.FontSize = 10;
        btnClr.Padding = new Thickness(6, 2);
        leftBtns.Children.Add(btnPaste);
        leftBtns.Children.Add(btnClr);

        var tbIn = CreateEditorTextBox(nameof(vm.TxtKaraokeMergeInput), isConsolas: true);
        var p1 = WrapPanelBorder("📄 Input ASS Dialogue (Từng dòng hoặc câu {\\k...})", tbIn, leftBtns);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtKaraokeMergeOutput), isReadOnly: true, isConsolas: true);
        var btnCopy = UiUtil.MakeButton("📋 Copy Output", vm.CopyKaraokeMergeCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;

        var p2 = WrapPanelBorder("✅ Output Result", tbOut, null, btnCopy);

        bodyGrid.Add(p1, 0, 0);
        bodyGrid.Add(p2, 0, 1);
        mainGrid.Add(bodyGrid, 1, 0);

        return mainGrid;
    }

    // -------------------------------------------------------------
    // SUBTAB 7: 1 TO 2 STYLE KARAOKE
    // -------------------------------------------------------------
    private Control MakeSubTabOneToTwoStyle(SubtitleDraftViewModel vm)
    {
        var mainGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Toolbar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } // Body
            }
        };

        // Toolbar
        var toolWrap = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(4, 2, 4, 4),
        };

        var lblLayout = new TextBlock
        {
            Text = "Layout:",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#AAAAAA")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0)
        };
        var cmbLayoutMode = new ComboBox
        {
            Background = new SolidColorBrush(Color.Parse("#2D2D2D")),
            Foreground = Brushes.White,
            FontSize = 11,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        cmbLayoutMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "Top - Bottom", Foreground = Brushes.White, FontSize = 11 } });
        cmbLayoutMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "Top 1 - Top 2", Foreground = Brushes.White, FontSize = 11 } });
        cmbLayoutMode.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = "Bottom 1 - Bottom 2", Foreground = Brushes.White, FontSize = 11 } });
        cmbLayoutMode.Bind(SelectingItemsControl.SelectedIndexProperty, new Binding(nameof(vm.SelectedOneToTwoLayoutModeIndex)) { Mode = BindingMode.TwoWay });

        toolWrap.Children.Add(lblLayout);
        toolWrap.Children.Add(cmbLayoutMode);
        toolWrap.Children.Add(MakeFieldPair("V1:", nameof(vm.TxtOneToTwoStyleVertical1), 38));
        toolWrap.Children.Add(MakeFieldPair("V2:", nameof(vm.TxtOneToTwoStyleVertical2), 38));
        toolWrap.Children.Add(MakeFieldPair("Overlap(ms):", nameof(vm.TxtOneToTwoStyleOverlapMs), 46));
        toolWrap.Children.Add(MakeFieldPair("Style 1:", nameof(vm.TxtOneToTwoStyleName1), 85));
        toolWrap.Children.Add(MakeFieldPair("Style 2:", nameof(vm.TxtOneToTwoStyleName2), 85));

        var chkComp = new CheckBox
        {
            Content = "Bù {\\k} chờ",
            Foreground = new SolidColorBrush(Color.Parse("#CCCCCC")),
            FontSize = 11,
            Margin = new Thickness(4, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            [!CheckBox.IsCheckedProperty] = new Binding(nameof(vm.ChkOneToTwoStyleCompensateK)) { Mode = BindingMode.TwoWay }
        };
        toolWrap.Children.Add(chkComp);

        var btnAddV = UiUtil.MakeButton("➕ Thêm Verse (+)", vm.AddVerseOneToTwoCommand);
        btnAddV.FontSize = 10.5;
        btnAddV.Padding = new Thickness(6, 2);
        btnAddV.Margin = new Thickness(0, 0, 3, 0);

        var btnRemV = UiUtil.MakeButton("➖ Bớt Verse (-)", vm.RemoveVerseOneToTwoCommand);
        btnRemV.FontSize = 10.5;
        btnRemV.Padding = new Thickness(6, 2);
        btnRemV.Margin = new Thickness(0, 0, 3, 0);

        var btnAutoV = UiUtil.MakeButton("⚡ Tự dò Verse", vm.AutoDetectVerseOneToTwoCommand);
        btnAutoV.FontSize = 10.5;
        btnAutoV.Padding = new Thickness(6, 2);
        btnAutoV.Margin = new Thickness(0, 0, 6, 0);

        toolWrap.Children.Add(btnAddV);
        toolWrap.Children.Add(btnRemV);
        toolWrap.Children.Add(btnAutoV);

        var statText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.Parse("#00BCF9")),
            VerticalAlignment = VerticalAlignment.Center,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.TxtOneToTwoStyleVerseStats))
        };
        toolWrap.Children.Add(statText);

        mainGrid.Add(toolWrap, 0, 0);

        // Body 2 columns
        var bodyGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var leftBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var btnLoadMain = UiUtil.MakeButton("📥 Nạp từ MainWindow", vm.LoadFromMainWindowToOneToTwoCommand);
        btnLoadMain.FontSize = 10;
        btnLoadMain.Padding = new Thickness(6, 2);
        var btnPaste = UiUtil.MakeButton("📋 Dán", vm.PasteInputOneToTwoCommand);
        btnPaste.FontSize = 10;
        btnPaste.Padding = new Thickness(6, 2);
        var btnClr = UiUtil.MakeButton("🧹 Xóa", vm.ClearOneToTwoCommand);
        btnClr.FontSize = 10;
        btnClr.Padding = new Thickness(6, 2);
        leftBtns.Children.Add(btnLoadMain);
        leftBtns.Children.Add(btnPaste);
        leftBtns.Children.Add(btnClr);

        var tbIn = CreateEditorTextBox(nameof(vm.TxtOneToTwoStyleInput), isConsolas: true);
        var p1 = WrapPanelBorder("📄 Input ASS Dialogue", tbIn, leftBtns);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtOneToTwoStyleOutput), isReadOnly: true, isConsolas: true);
        var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var btnCopy = UiUtil.MakeButton("📋 Copy Output", vm.CopyOneToTwoCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopy.Foreground = Brushes.White;
        var btnSaveAss = UiUtil.MakeButton("💾 Lưu .ASS...", vm.SaveOneToTwoAssCommand);
        rightBtns.Children.Add(btnCopy);
        rightBtns.Children.Add(btnSaveAss);

        var p2 = WrapPanelBorder("✅ 2-Style Karaoke Output (Arirang/California)", tbOut, null, rightBtns);

        bodyGrid.Add(p1, 0, 0);
        bodyGrid.Add(p2, 0, 1);
        mainGrid.Add(bodyGrid, 1, 0);

        return mainGrid;
    }

    private StackPanel MakeFieldPair(string label, string bindingProp, double width)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new TextBlock { Text = label, FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#AAAAAA")), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) });
        var tb = new TextBox
        {
            Width = width,
            Height = 22,
            FontSize = 11,
            Padding = new Thickness(3, 1),
            Background = new SolidColorBrush(Color.Parse("#181818")),
            Foreground = Brushes.White,
            [!TextBox.TextProperty] = new Binding(bindingProp) { Mode = BindingMode.TwoWay }
        };
        sp.Children.Add(tb);
        return sp;
    }

    // -------------------------------------------------------------
    // SUBTAB 8: KARAOKE SYNC
    // -------------------------------------------------------------
    private Control MakeSubTabKaraokeSync(SubtitleDraftViewModel vm)
    {
        var mainGrid = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto }, // Toolbar
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) } // Body
            }
        };

        var toolStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 6),
            Spacing = 10
        };

        var lbl = new TextBlock { Text = "⏰ Desired Start Time:", FontWeight = FontWeight.SemiBold, FontSize = 13, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
        var tbTime = new TextBox
        {
            Width = 130,
            Height = 26,
            FontSize = 14,
            FontFamily = new FontFamily("Consolas, Courier New, monospace"),
            TextAlignment = TextAlignment.Center,
            Background = new SolidColorBrush(Color.Parse("#181818")),
            Foreground = Brushes.White,
            [!TextBox.TextProperty] = new Binding(nameof(vm.TxtSyncTimeInput)) { Mode = BindingMode.TwoWay }
        };
        var btnSync = UiUtil.MakeButton("🔄 Sync Time", vm.SyncTimeCommand);
        btnSync.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnSync.Foreground = Brushes.White;
        var btnCopy = UiUtil.MakeButton("📋 Copy Result", vm.CopySyncCommand);
        btnCopy.Background = new SolidColorBrush(Color.Parse("#107C41"));
        btnCopy.Foreground = Brushes.White;

        toolStack.Children.Add(lbl);
        toolStack.Children.Add(tbTime);
        toolStack.Children.Add(btnSync);
        toolStack.Children.Add(btnCopy);
        mainGrid.Add(toolStack, 0, 0);

        var bodyGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        var tbIn = CreateEditorTextBox(nameof(vm.TxtSyncInput), isConsolas: true);
        var p1 = WrapPanelBorder("📝 Input Subtitle (Manual Input)", tbIn);

        var tbOut = CreateEditorTextBox(nameof(vm.TxtSyncOutput), isReadOnly: true, isConsolas: true);
        var p2 = WrapPanelBorder("✅ Synced Output", tbOut);

        bodyGrid.Add(p1, 0, 0);
        bodyGrid.Add(p2, 0, 1);
        mainGrid.Add(bodyGrid, 1, 0);

        return mainGrid;
    }

    // -------------------------------------------------------------
    // SUBTAB 9: EFFECT
    // -------------------------------------------------------------
    private Control MakeSubTabEffect(SubtitleDraftViewModel vm)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(280, GridUnitType.Pixel) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            }
        };

        // Panel 1: Input
        var tbIn = CreateEditorTextBox(nameof(vm.TxtEffectInput), isConsolas: true);
        var p1 = WrapPanelBorder("📄 Input Subtitle", tbIn);

        // Panel 2: Effect Library & Config
        var p2Center = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = new GridLength(1, GridUnitType.Star) },
                new RowDefinition { Height = GridLength.Auto }
            }
        };

        var centerHeader = new TextBlock
        {
            Text = "🎨 Effect Groups",
            FontWeight = FontWeight.SemiBold,
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.Parse("#00BCF9")),
            Margin = new Thickness(0, 0, 0, 4)
        };
        p2Center.Add(centerHeader, 0, 0);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 0, 0, 4)
        };
        var effectStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 4 };

        // Position
        effectStack.Children.Add(MakeExpander("📍 Position & Movement", new[]
        {
            ("pos(x,y)", (Action)(() => vm.SelectEffect(AssTagType.Position, "Position", "X:", "960", true, "Y:", "540"))),
            ("move(x1,y1,x2,y2)", (Action)(() => vm.SelectEffect(AssTagType.Move, "Move", "x1,y1,x2,y2:", "0,540,960,540"))),
            ("an(1-9) Căn lề", (Action)(() => vm.SelectEffect(AssTagType.Alignment, "Alignment", "Alignment (1-9):", "8"))),
            ("org(x,y) Tâm xoay", (Action)(() => vm.SelectEffect(AssTagType.Origin, "Origin", "X,Y:", "960,540"))),
        }));

        // Rotation & Scale
        effectStack.Children.Add(MakeExpander("🔄 Transform & Rotation", new[]
        {
            ("frz Xoay trục Z", (Action)(() => vm.SelectEffect(AssTagType.RotateZ, "Rotate Z", "Độ xoay:", "45"))),
            ("frx Lật trục X", (Action)(() => vm.SelectEffect(AssTagType.RotateX, "Rotate X", "Độ xoay:", "30"))),
            ("fry Lật trục Y", (Action)(() => vm.SelectEffect(AssTagType.RotateY, "Rotate Y", "Độ xoay:", "30"))),
            ("fscx Co giãn X (%)", (Action)(() => vm.SelectEffect(AssTagType.ScaleX, "Scale X", "Phần trăm (%):", "120"))),
            ("fscy Co giãn Y (%)", (Action)(() => vm.SelectEffect(AssTagType.ScaleY, "Scale Y", "Phần trăm (%):", "120"))),
            ("fax Nghiêng X", (Action)(() => vm.SelectEffect(AssTagType.ShearX, "Shear X", "Độ nghiêng:", "0.5"))),
            ("fay Nghiêng Y", (Action)(() => vm.SelectEffect(AssTagType.ShearY, "Shear Y", "Độ nghiêng:", "0.5"))),
        }));

        // Font & Style
        effectStack.Children.Add(MakeExpander("🔤 Font & Style", new[]
        {
            ("fn Tên Font", (Action)(() => vm.SelectEffect(AssTagType.FontName, "Font Name", "Tên font:", "Arial"))),
            ("fs Cỡ chữ", (Action)(() => vm.SelectEffect(AssTagType.FontSize, "Font Size", "Cỡ chữ (px):", "60"))),
            ("b In đậm", (Action)(() => vm.SelectEffect(AssTagType.Bold, "Bold", "Đậm (1/0):", "1"))),
            ("i In nghiêng", (Action)(() => vm.SelectEffect(AssTagType.Italic, "Italic", "Nghiêng (1/0):", "1"))),
            ("u Gạch chân", (Action)(() => vm.SelectEffect(AssTagType.Underline, "Underline", "Gạch chân (1/0):", "1"))),
            ("s Gạch ngang", (Action)(() => vm.SelectEffect(AssTagType.Strikeout, "Strikeout", "Gạch ngang (1/0):", "1"))),
        }));

        // Border & Shadow
        effectStack.Children.Add(MakeExpander("🌑 Border & Shadow", new[]
        {
            ("bord Viền chữ", (Action)(() => vm.SelectEffect(AssTagType.Border, "Border", "Độ dày viền:", "3"))),
            ("shad Đổ bóng", (Action)(() => vm.SelectEffect(AssTagType.Shadow, "Shadow", "Độ xa bóng:", "2"))),
            ("blur Mờ viền", (Action)(() => vm.SelectEffect(AssTagType.Blur, "Blur", "Độ mờ:", "2"))),
            ("be Mờ cạnh", (Action)(() => vm.SelectEffect(AssTagType.EdgeBlur, "Edge Blur", "Độ mờ:", "2"))),
        }));

        // Fade & Karaoke
        effectStack.Children.Add(MakeExpander("⏱️ Fade & Karaoke", new[]
        {
            ("fad Mờ dần vào/ra", (Action)(() => vm.SelectEffect(AssTagType.Fade, "Fade", "Fade In (ms):", "300", true, "Fade Out (ms):", "300"))),
            ("k Karaoke từ", (Action)(() => vm.SelectEffect(AssTagType.KaraokeK, "Karaoke K", "Thời gian (cs):", "50"))),
            ("kf Karaoke quét màu", (Action)(() => vm.SelectEffect(AssTagType.KaraokeKF, "Karaoke KF", "Thời gian (cs):", "50"))),
            ("ko Karaoke xóa viền", (Action)(() => vm.SelectEffect(AssTagType.KaraokeKO, "Karaoke KO", "Thời gian (cs):", "50"))),
        }));

        // Presets
        effectStack.Children.Add(MakeExpander("⭐ Presets", new[]
        {
            ("Fade In", (Action)(() => vm.ApplyPreset("Fade In"))),
            ("Fade Out", (Action)(() => vm.ApplyPreset("Fade Out"))),
            ("Glow Viền sáng", (Action)(() => vm.ApplyPreset("Glow"))),
            ("Big Text To + Đậm", (Action)(() => vm.ApplyPreset("Big Text"))),
            ("Center Top", (Action)(() => vm.ApplyPreset("Center Top"))),
            ("Center Screen", (Action)(() => vm.ApplyPreset("Center Screen"))),
        }));

        scroll.Content = effectStack;
        p2Center.Add(scroll, 1, 0);

        // Config Box at bottom
        var configBorder = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1A1A1A")),
            BorderBrush = new SolidColorBrush(Color.Parse("#0078D4")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(0, 4, 0, 0),
            [!Visual.IsVisibleProperty] = new Binding(nameof(vm.IsEffectConfigVisible)),
        };
        var configGrid = new StackPanel { Spacing = 4 };
        configGrid.Children.Add(new TextBlock
        {
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brushes.White,
            [!TextBlock.TextProperty] = new Binding(nameof(vm.EffectConfigTitle))
        });

        var f1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        f1.Children.Add(new TextBlock { Width = 80, FontSize = 11, Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Center, [!TextBlock.TextProperty] = new Binding(nameof(vm.EffectParam1Label)) });
        f1.Children.Add(new TextBox { Width = 150, Height = 22, FontSize = 11, [!TextBox.TextProperty] = new Binding(nameof(vm.EffectParam1Value)) { Mode = BindingMode.TwoWay } });
        configGrid.Children.Add(f1);

        var f2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, [!Visual.IsVisibleProperty] = new Binding(nameof(vm.IsEffectParam2Visible)) };
        f2.Children.Add(new TextBlock { Width = 80, FontSize = 11, Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Center, [!TextBlock.TextProperty] = new Binding(nameof(vm.EffectParam2Label)) });
        f2.Children.Add(new TextBox { Width = 150, Height = 22, FontSize = 11, [!TextBox.TextProperty] = new Binding(nameof(vm.EffectParam2Value)) { Mode = BindingMode.TwoWay } });
        configGrid.Children.Add(f2);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var btnApp = UiUtil.MakeButton("✅ Apply", vm.ApplyEffectCommand);
        btnApp.FontSize = 10.5;
        btnApp.Padding = new Thickness(8, 2);
        btnApp.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnApp.Foreground = Brushes.White;

        var btnAppAll = UiUtil.MakeButton("📋 Apply All", vm.ApplyAllEffectCommand);
        btnAppAll.FontSize = 10.5;
        btnAppAll.Padding = new Thickness(8, 2);

        var btnCancel = UiUtil.MakeButton("❌", vm.CancelEffectCommand);
        btnCancel.FontSize = 10.5;
        btnCancel.Padding = new Thickness(8, 2);

        btnRow.Children.Add(btnApp);
        btnRow.Children.Add(btnAppAll);
        btnRow.Children.Add(btnCancel);
        configGrid.Children.Add(btnRow);

        configBorder.Child = configGrid;
        p2Center.Add(configBorder, 2, 0);

        var p2 = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#252526")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8),
            Margin = new Thickness(4),
            Child = p2Center
        };

        // Panel 3: Output
        var tbOut = CreateEditorTextBox(nameof(vm.TxtEffectOutput), isReadOnly: true, isConsolas: true);
        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var btnCopyEff = UiUtil.MakeButton("📋 Copy", vm.CopyEffectCommand);
        btnCopyEff.Background = new SolidColorBrush(Color.Parse("#0078D4"));
        btnCopyEff.Foreground = Brushes.White;
        var btnClrEff = UiUtil.MakeButton("🗑️ Clear Effects", vm.ClearEffectCommand);
        var btnResetEff = UiUtil.MakeButton("🔄 Reset", vm.ResetEffectCommand);

        rightActions.Children.Add(btnCopyEff);
        rightActions.Children.Add(btnClrEff);
        rightActions.Children.Add(btnResetEff);

        var p3 = WrapPanelBorder("✨ Output", tbOut, null, rightActions);

        grid.Add(p1, 0, 0);
        grid.Add(p2, 0, 1);
        grid.Add(p3, 0, 2);
        return grid;
    }

    private Expander MakeExpander(string header, (string name, Action click)[] buttons)
    {
        var exp = new Expander
        {
            Header = header,
            Background = new SolidColorBrush(Color.Parse("#2D2D30")),
            Foreground = new SolidColorBrush(Color.Parse("#E0E0E0")),
            BorderBrush = new SolidColorBrush(Color.Parse("#3E3E42")),
            FontSize = 11.5,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 1),
            Padding = new Thickness(4)
        };

        var stack = new StackPanel { Spacing = 2 };
        foreach (var b in buttons)
        {
            var btn = UiUtil.MakeButton(b.name, null);
            btn.FontSize = 10.5;
            btn.Padding = new Thickness(6, 3);
            btn.HorizontalAlignment = HorizontalAlignment.Stretch;
            btn.HorizontalContentAlignment = HorizontalAlignment.Left;
            btn.Background = new SolidColorBrush(Color.Parse("#333333"));
            btn.Foreground = Brushes.White;
            btn.Click += (_, _) => b.click();
            stack.Children.Add(btn);
        }

        exp.Content = stack;
        return exp;
    }
}

