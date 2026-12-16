using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    public sealed partial class MainWindow : Window
    {
        readonly Controller controller;
        readonly Store store;
        readonly ListBox list;
        readonly TextBox search;
        readonly TextBlock heading, count, status, backupLabel, empty;
        readonly Border paper;
        readonly EditorPanel editor;
        readonly Grid noteContent;
        readonly TodoOverviewPanel overview;
        readonly CalendarPanel calendarView;
        readonly QuadrantPanel quadrantView;
        readonly TextBlock searchPlaceholder;
        readonly Button searchAll;
        readonly Dictionary<string, Button> navigation = new Dictionary<string, Button>();
        readonly Dictionary<string, TextBlock> navigationCounts = new Dictionary<string, TextBlock>();
        readonly Dictionary<string, Border> navigationIndicators = new Dictionary<string, Border>();
        readonly StackPanel userCategories;
        readonly Dictionary<string, string> lastSelection = new Dictionary<string, string>();
        readonly DispatcherTimer refresh;
        string filter = "all", selectedId;
        bool refreshing;
        public MainWindow(Controller c)
        {
            Style = (Style)Application.Current.FindResource(typeof(Window)); controller = c; store = c.Store;
            FontFamily = Ui.UiFont; FontSize = 13;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            Title = "轻笺 0.22.1"; Width = Math.Min(1120, SystemParameters.WorkArea.Width); Height = Math.Min(760, SystemParameters.WorkArea.Height);
            MinWidth = 900; MinHeight = 540; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Grid shell = new Grid(); shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) }); shell.ColumnDefinitions.Add(new ColumnDefinition()); Content = CreateWindowFrame(shell);
            Border sidebar = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(10, 8, 10, 12), Tag = "main-sidebar" }; sidebar.SetResourceReference(Border.BackgroundProperty, "AppSidebar"); sidebar.SetResourceReference(Border.BorderBrushProperty, "AppBorder"); shell.Children.Add(sidebar);
            Grid side = new Grid(); side.RowDefinitions.Add(new RowDefinition()); side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); sidebar.Child = side;
            StackPanel brand = new StackPanel(); side.Children.Add(new ScrollViewer { Content = brand, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            StackPanel logo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 2, 0, 14) }; logo.Children.Add(Icons.Image(Icons.Notebook, 22));
            TextBlock name = Ui.Text("轻笺", 16, Ui.Ink); name.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); name.FontFamily = Ui.DisplayFont; name.FontWeight = FontWeights.SemiBold; name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(8, 0, 0, 0); logo.Children.Add(name); brand.Children.Add(logo);
            AddNavigation(brand, "all", "所有便签", emphasized: true);
            StackPanel categories = new StackPanel();
            Border catWrap = new Border
            {
                Tag = "main-nav-note-categories",
                Margin = new Thickness(14, 2, 0, 8),
                Padding = new Thickness(4, 0, 0, 0),
                BorderThickness = new Thickness(1, 0, 0, 0),
                Child = categories
            };
            catWrap.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            brand.Children.Add(catWrap);
            AddNavigation(categories, "note", "文字便签", nested: true);
            AddNavigation(categories, "todo", "待办清单", nested: true);
            AddNavigation(categories, "reminder", "提醒事项", nested: true);
            AddNavigation(brand, "overview", "待办总览");
            AddNavigation(brand, "calendar", "日历视图");
            AddNavigation(brand, "quadrant", "四象限");
            Border catDivider = Ui.Line(); catDivider.Margin = new Thickness(8, 8, 8, 6); brand.Children.Add(catDivider);
            DockPanel catHeader = new DockPanel { Margin = new Thickness(8, 0, 4, 4) };
            Button addCat = Ui.Button("", PromptAddCategory); addCat.Content = Icons.Glyph("plus", 12, null); addCat.Tag = "main-add-category"; addCat.Width = 22; addCat.Height = 22; addCat.Padding = new Thickness(0); addCat.SetResourceReference(Control.ForegroundProperty, "AppMuted"); addCat.ToolTip = "新建自定义分类"; DockPanel.SetDock(addCat, Dock.Right); catHeader.Children.Add(addCat);
            TextBlock catHeading = Ui.Text("分类", 11.5, Ui.Muted); catHeading.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); catHeading.FontWeight = FontWeights.SemiBold; catHeading.VerticalAlignment = VerticalAlignment.Center; catHeader.Children.Add(catHeading);
            brand.Children.Add(catHeader);
            userCategories = new StackPanel { Tag = "main-user-categories" }; brand.Children.Add(userCategories);
            Border divider = Ui.Line(); divider.Margin = new Thickness(8, 8, 8, 8); brand.Children.Add(divider); AddNavigation(brand, "trash", "回收站");
            navigation["trash"].ContextMenu = CreateTrashMenu(null);
            navigation["trash"].ToolTip = "右键可恢复全部便签或清空回收站";
            StackPanel bottom = new StackPanel();
            Border bottomDivider = Ui.Line(); bottomDivider.Margin = new Thickness(4, 6, 4, 8); bottom.Children.Add(bottomDivider);
            Grid.SetRow(bottom, 1); side.Children.Add(bottom);
            Button combined = Ui.Button("", delegate { controller.ShowCombination(); }); combined.Content = Icons.LabelWithGlyph("combination", "桌面组合", 13.5, 12.5); combined.Tag = "main-combination"; combined.SetResourceReference(Control.ForegroundProperty, "AppMuted"); combined.Padding = new Thickness(9, 7, 9, 7); combined.HorizontalContentAlignment = HorizontalAlignment.Left; bottom.Children.Add(combined);
            Button preferences = Ui.Button("", controller.ShowSettings); preferences.Content = Icons.LabelWithGlyph("settings", "设置与备份", 13.5, 12.5); preferences.SetResourceReference(Control.ForegroundProperty, "AppMuted"); preferences.Padding = new Thickness(9, 7, 9, 7); preferences.HorizontalContentAlignment = HorizontalAlignment.Left; preferences.ToolTip = "启动、提醒、快捷键、本地备份与 WebDAV"; bottom.Children.Add(preferences);
            Button more = Ui.Button("", delegate { }); more.Content = Icons.LabelWithGlyph("more", "更多…", 13.5, 12.5); more.Tag = "main-more"; more.SetResourceReference(Control.ForegroundProperty, "AppMuted"); more.Padding = new Thickness(9, 7, 9, 7); more.HorizontalContentAlignment = HorizontalAlignment.Left; bottom.Children.Add(more);
            ContextMenu appMenu = new ContextMenu(); AddMenu(appMenu, "导出备份…", controller.Export); AddMenu(appMenu, "导入备份…", controller.Import); appMenu.Items.Add(new Separator()); AddMenu(appMenu, "使用说明", ShowHelp); appMenu.Items.Add(new Separator()); AddMenu(appMenu, "退出轻笺", controller.Quit); AttachMenu(more, appMenu);
            backupLabel = Ui.Text("", 11, Ui.Muted); backupLabel.Margin = new Thickness(9, 6, 6, 0); backupLabel.MaxHeight = 40; bottom.Children.Add(backupLabel); controller.BackupChanged += UpdateBackupStatus; UpdateBackupStatus();
            Grid workspace = new Grid { Margin = new Thickness(20, 6, 20, 10) }; Grid.SetColumn(workspace, 1); shell.Children.Add(workspace);
            workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); workspace.RowDefinitions.Add(new RowDefinition()); workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 14), Tag = "main-header" }; workspace.Children.Add(header);
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition()); header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) }); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heading = Ui.Text("所有便签", 19, Ui.Ink); heading.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); heading.FontFamily = Ui.DisplayFont; heading.FontWeight = FontWeights.SemiBold; heading.VerticalAlignment = VerticalAlignment.Center; header.Children.Add(heading);
            count = Ui.Text("", 12.5, Ui.Muted); count.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); System.Windows.Documents.Typography.SetNumeralAlignment(count, FontNumeralAlignment.Tabular); count.VerticalAlignment = VerticalAlignment.Center; count.Margin = new Thickness(10, 2, 14, 0); Grid.SetColumn(count, 1); header.Children.Add(count);
            Border searchBox = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 10, 0), Height = 32 }; searchBox.SetResourceReference(Border.BackgroundProperty, "AppInputBg"); searchBox.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder"); Grid.SetColumn(searchBox, 3); header.Children.Add(searchBox);
            search = new TextBox { Tag = "main-search", MinHeight = 30, FontSize = 12.5, Padding = new Thickness(28, 4, 28, 4), ToolTip = "搜索标题、正文、待办或拼音首字母（Ctrl + F）" };
            Grid searchLayout = new Grid(); searchLayout.Children.Add(search);
            FrameworkElement searchIcon = Icons.Glyph("search", 13, null); searchIcon.HorizontalAlignment = HorizontalAlignment.Left; searchIcon.Margin = new Thickness(9, 0, 0, 0); searchLayout.Children.Add(searchIcon);
            TextBlock placeholder = searchPlaceholder = Ui.Text("搜索便签…", 12, Ui.Muted); placeholder.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); placeholder.Margin = new Thickness(28, 0, 26, 0); placeholder.VerticalAlignment = VerticalAlignment.Center; placeholder.IsHitTestVisible = false; searchLayout.Children.Add(placeholder);
            Button clear = Ui.Button("×", delegate { search.Clear(); search.Focus(); }); clear.Width = 26; clear.Padding = new Thickness(0); clear.SetResourceReference(Control.ForegroundProperty, "AppMuted"); clear.HorizontalAlignment = HorizontalAlignment.Right; clear.ToolTip = "清空搜索"; clear.Visibility = Visibility.Collapsed; searchLayout.Children.Add(clear);
            search.TextChanged += delegate
            {
                bool hasQuery = search.Text.Length > 0;
                placeholder.Visibility = hasQuery ? Visibility.Collapsed : Visibility.Visible;
                clear.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;
                if (search.Text.Trim().Length == 0) lastSelection.TryGetValue(filter, out selectedId);
                RefreshList();
            };
            searchBox.Child = searchLayout;
            Button create = Ui.Button("", delegate { }, true); create.Content = Icons.LabelWithGlyph("plus", "新建 ▾", 12.5, 12.5, Brushes.White, Brushes.White); create.Height = 32; create.Padding = new Thickness(12, 0, 12, 0); create.Tag = "main-create"; create.ToolTip = "新建文字便签或待办清单（Ctrl + N 新建文字便签）"; Grid.SetColumn(create, 4); header.Children.Add(create);
            ContextMenu newMenu = new ContextMenu(); AddMenu(newMenu, "文字便签", delegate { NewNote("note"); }, "Ctrl+N"); AddMenu(newMenu, "待办清单", delegate { NewNote("todo"); }); AttachMenu(create, newMenu);
            Grid content = noteContent = new Grid(); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) }); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) }); content.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetRow(content, 1); workspace.Children.Add(content);
            list = new ListBox { Tag = "main-note-list", Padding = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Top }; content.Children.Add(list);
            list.SelectionChanged += delegate
            {
                if (refreshing || list.SelectedItem == null) return;
                selectedId = ((Note)((ListBoxItem)list.SelectedItem).Tag).Id;
                RememberSelection();
                SelectCurrent();
            };
            Grid details = new Grid(); Grid.SetColumn(details, 2); content.Children.Add(details);
            paper = new Border { CornerRadius = new CornerRadius(8), Background = Ui.Paper("cream"), BorderThickness = new Thickness(1), BorderBrush = Ui.Brush("#1E000000"), Tag = "main-paper" }; details.Children.Add(paper);
            editor = new EditorPanel(store, controller, false); editor.TrashRequested += ToggleTrash; paper.Child = editor;
            StackPanel emptyActions = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(15) };
            details.Children.Add(emptyActions);
            empty = Ui.Text("", 15, Ui.Muted); empty.TextAlignment = TextAlignment.Center; emptyActions.Children.Add(empty);
            searchAll = Ui.Button("在所有便签中搜索", delegate { Navigate("all"); search.Focus(); });
            searchAll.Tag = "main-search-all"; searchAll.Margin = new Thickness(0, 10, 0, 0);
            searchAll.HorizontalAlignment = HorizontalAlignment.Center; emptyActions.Children.Add(searchAll);
            overview = new TodoOverviewPanel(store, SelectTodo) { Visibility = Visibility.Collapsed }; Grid.SetRow(overview, 1); workspace.Children.Add(overview);
            overview.ResultsChanged += delegate(int items, int notes) { if (filter == "overview") { count.Text = items + " 项"; count.ToolTip = "来自 " + notes + " 张清单"; } };
            calendarView = new CalendarPanel(store, SelectFromView) { Visibility = Visibility.Collapsed }; Grid.SetRow(calendarView, 1); workspace.Children.Add(calendarView);
            calendarView.ResultsChanged += delegate(int items) { if (filter == "calendar") { count.Text = items + " 项"; count.ToolTip = "本月截止待办与提醒总数"; } };
            quadrantView = new QuadrantPanel(store, SelectFromView) { Visibility = Visibility.Collapsed }; Grid.SetRow(quadrantView, 1); workspace.Children.Add(quadrantView);
            quadrantView.ResultsChanged += delegate(int items) { if (filter == "quadrant") { count.Text = items + " 项"; count.ToolTip = "未完成待办总数"; } };
            status = Ui.Text("已保存到本机", 12, Ui.Muted); status.Tag = "main-save-status"; status.Margin = new Thickness(0, 10, 0, 0); status.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetRow(status, 2); workspace.Children.Add(status);
            refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; refresh.Tick += delegate { refresh.Stop(); RefreshList(); }; store.Changed += OnChanged;
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!controller.Exiting) { e.Cancel = true; Hide(); controller.ExplainTray(); } };
            Closed += delegate { store.Changed -= OnChanged; controller.BackupChanged -= UpdateBackupStatus; Ui.ThemeChanged -= OnThemeChanged; refresh.Stop(); editor.Dispose(); overview.Dispose(); calendarView.Dispose(); quadrantView.Dispose(); };
            Ui.ThemeChanged += OnThemeChanged;
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N) { NewNote("note"); e.Handled = true; }
                if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.F) { if (!IsSpecialView(filter)) editor.OpenFindBar(search.Text.Trim()); e.Handled = true; }
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { search.Focus(); search.SelectAll(); e.Handled = true; }
                if (e.Key == Key.Escape && search.IsKeyboardFocusWithin && search.Text.Length > 0) { search.Clear(); e.Handled = true; }
            };
            RefreshList();
        }
        static void AddMenu(ContextMenu menu, string label, Action action, string shortcut = "")
        { MenuItem item = new MenuItem { Header = label, InputGestureText = shortcut }; item.Click += delegate { action(); }; menu.Items.Add(item); }
        static void AttachMenu(Button button, ContextMenu menu)
        { button.ContextMenu = menu; button.Click += delegate { menu.PlacementTarget = button; menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; }; }
        void ShowHelp() { FluentDialog.Notify(this, "使用说明", "轻笺 0.22.1 · 本地桌面便签", "• 顶栏「新建」选择便签或待办；Ctrl + N 新建便签，Ctrl + F 全局搜索（支持拼音首字母），Ctrl + Shift + F 在当前便签中查找。\n• 左侧提供「待办总览」、「日历视图」（含农历与快捷新建）与「四象限」优先级矩阵，并支持自定义分类。\n• 便签支持链接自动识别（Ctrl + 点击或点击底部胶囊打开）、列表置顶、一键复制全文、一键清空已完成待办、Ctrl + V 粘贴图片。\n• 提醒支持单次、每天、工作日、每隔 N 天、每周/每月单日及多日、每年阳历与每年农历重复。\n• 支持完整 .zip 含图备份/恢复、Markdown/TXT/CSV 导出，以及 WebDAV 云端历史版本预览与直接恢复。\n• 桌面便签与「桌面组合」窗口均支持自定义分类筛选、贴边自动隐藏及多屏/休眠唤醒位置恢复。\n\n数据位置：\n" + store.DirectoryPath, false, 490); }
        void AddNavigation(StackPanel panel, string key, string label, bool nested = false, bool emphasized = false)
        {
            Button button = Ui.Button("", delegate { Navigate(key); });
            button.Tag = label;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(0, 1, 0, 1);
            button.Padding = nested ? new Thickness(8, 6, 9, 6) : new Thickness(8, 7, 9, 7);
            Grid host = new Grid();
            Border indicator = new Border { Width = 3, Height = 14, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-8, 0, 0, 0), Visibility = Visibility.Collapsed };
            indicator.SetResourceReference(Border.BackgroundProperty, "AppAccent");
            host.Children.Add(indicator);
            DockPanel row = new DockPanel();
            TextBlock number = Ui.Text("", 11.5, Ui.Muted); number.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
            System.Windows.Documents.Typography.SetNumeralAlignment(number, FontNumeralAlignment.Tabular);
            number.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            button.SetResourceReference(Control.ForegroundProperty, "AppMuted");
            FrameworkElement icon = Icons.Glyph(key, 13.5, null);
            icon.Margin = new Thickness(0, 0, 8, 0);
            left.Children.Add(icon);
            TextBlock caption = Ui.Text(label, 13, Ui.Ink); caption.SetResourceReference(TextBlock.ForegroundProperty, "AppInk");
            caption.VerticalAlignment = VerticalAlignment.Center;
            if (emphasized) caption.FontWeight = FontWeights.SemiBold;
            left.Children.Add(caption);
            row.Children.Add(left);
            host.Children.Add(row);
            button.Content = host;
            panel.Children.Add(button); navigation[key] = button; navigationCounts[key] = number; navigationIndicators[key] = indicator;
        }
        void OnThemeChanged() { RefreshList(); status.Foreground = Ui.Muted; }
        void PromptAddCategory()
        {
            CategoryDialog dialog = new CategoryDialog("新建分类", "", delegate(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) return "分类名称不能为空。";
                if (store.Data.Categories != null && store.Data.Categories.Any(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase))) return "已存在同名分类。";
                return null;
            }) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                try { NoteCategory created = store.AddCategory(dialog.EnteredName); Navigate("cat:" + created.Id); }
                catch (Exception ex) { FluentDialog.Notify(this, "轻笺", "无法创建分类", ex.Message, true); }
            }
        }
        void PromptRenameCategory(NoteCategory cat)
        {
            CategoryDialog dialog = new CategoryDialog("重命名分类", cat.Name, delegate(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) return "分类名称不能为空。";
                if (store.Data.Categories != null && store.Data.Categories.Any(c => c.Id != cat.Id && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase))) return "已存在同名分类。";
                return null;
            }) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                try { store.RenameCategory(cat.Id, dialog.EnteredName); RefreshList(); }
                catch (Exception ex) { FluentDialog.Notify(this, "轻笺", "无法重命名分类", ex.Message, true); }
            }
        }
        void PromptDeleteCategory(NoteCategory cat)
        {
            if (!FluentDialog.Confirm(this, "删除分类", "删除分类「" + cat.Name + "」？", "分类下的便签不会被删除，仅改为未分类。", "删除分类", true, "取消", "trash")) return;
            if (filter == "cat:" + cat.Id) filter = "all";
            store.DeleteCategory(cat.Id); RefreshList();
        }
        void RebuildUserCategories()
        {
            if (userCategories == null) return;
            foreach (string oldKey in navigation.Keys.Where(k => k.StartsWith("cat:")).ToList())
            { navigation.Remove(oldKey); navigationCounts.Remove(oldKey); navigationIndicators.Remove(oldKey); }
            userCategories.Children.Clear();
            List<NoteCategory> cats = store.Data.Categories ?? new List<NoteCategory>();
            if (filter.StartsWith("cat:") && !cats.Any(c => "cat:" + c.Id == filter)) filter = "all";
            foreach (NoteCategory cat in cats)
            {
                NoteCategory current = cat;
                string key = "cat:" + current.Id;
                Button button = Ui.Button("", delegate { Navigate(key); });
                button.Tag = key;
                button.ToolTip = current.Name + "（右键可重命名或删除）";
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.Margin = new Thickness(0, 1, 0, 1);
                button.Padding = new Thickness(8, 6, 9, 6);
                Grid host = new Grid();
                Border indicator = new Border { Width = 3, Height = 14, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-8, 0, 0, 0), Visibility = Visibility.Collapsed };
                indicator.SetResourceReference(Border.BackgroundProperty, "AppAccent");
                host.Children.Add(indicator);
                DockPanel row = new DockPanel();
                TextBlock number = Ui.Text("", 11.5, Ui.Muted); number.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
                System.Windows.Documents.Typography.SetNumeralAlignment(number, FontNumeralAlignment.Tabular);
                number.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(number, Dock.Right); row.Children.Add(number);
                StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                button.SetResourceReference(Control.ForegroundProperty, "AppMuted");
                FrameworkElement icon = Icons.Glyph("folder", 13.5, null); icon.Margin = new Thickness(0, 0, 8, 0); left.Children.Add(icon);
                TextBlock caption = Ui.Text(current.Name, 13, Ui.Ink); caption.SetResourceReference(TextBlock.ForegroundProperty, "AppInk");
                caption.TextTrimming = TextTrimming.CharacterEllipsis; caption.TextWrapping = TextWrapping.NoWrap; caption.VerticalAlignment = VerticalAlignment.Center;
                left.Children.Add(caption); row.Children.Add(left); host.Children.Add(row); button.Content = host;
                ContextMenu catMenu = new ContextMenu();
                AddMenu(catMenu, "重命名…", delegate { PromptRenameCategory(current); });
                AddMenu(catMenu, "删除分类…", delegate { PromptDeleteCategory(current); });
                button.ContextMenu = catMenu;
                userCategories.Children.Add(button);
                navigation[key] = button; navigationCounts[key] = number; navigationIndicators[key] = indicator;
            }
        }
        ContextMenu CreateNoteRowMenu(Note n)
        {
            ContextMenu menu = new ContextMenu();
            AddMenu(menu, "贴到桌面", delegate { if (store.Data.Notes.Contains(n) && !n.Deleted) controller.OpenSticky(n); });
            AddMenu(menu, n.ListPinned ? "取消列表置顶" : "在列表中置顶", delegate { if (store.Data.Notes.Contains(n) && !n.Deleted) { n.ListPinned = !n.ListPinned; store.Touch(this, n); RefreshList(); } });
            AddMenu(menu, "复制全文", delegate { if (store.Data.Notes.Contains(n)) { try { Clipboard.SetText(LinkDetector.FormatNoteForCopy(n)); } catch { } } });
            MenuItem move = new MenuItem { Header = "归类到" };
            MenuItem none = new MenuItem { Header = "未分类", IsCheckable = true, IsChecked = string.IsNullOrEmpty(n.CategoryId) };
            none.Click += delegate { if (store.Data.Notes.Contains(n) && !n.Deleted) { store.SetNoteCategory(n, ""); RefreshList(); } };
            move.Items.Add(none);
            if (store.Data.Categories != null && store.Data.Categories.Count > 0)
            {
                move.Items.Add(new Separator());
                foreach (NoteCategory cat in store.Data.Categories)
                {
                    NoteCategory target = cat;
                    MenuItem ci = new MenuItem { Header = target.Name, IsCheckable = true, IsChecked = n.CategoryId == target.Id };
                    ci.Click += delegate { if (store.Data.Notes.Contains(n) && !n.Deleted) { store.SetNoteCategory(n, target.Id); RefreshList(); } };
                    move.Items.Add(ci);
                }
            }
            menu.Items.Add(move);
            menu.Items.Add(new Separator());
            AddMenu(menu, "移到回收站", delegate { if (store.Data.Notes.Contains(n) && !n.Deleted) ToggleTrash(n); });
            return menu;
        }
        static bool IsSpecialView(string key) { return key == "overview" || key == "calendar" || key == "quadrant"; }
        void Navigate(string key)
        {
            if (filter == key) return;
            RememberSelection();
            filter = key;
            lastSelection.TryGetValue(key, out selectedId);
            RefreshList();
            if (list.SelectedItem != null && !IsSpecialView(key)) list.ScrollIntoView(list.SelectedItem);
        }
        void RememberSelection()
        {
            if (!IsSpecialView(filter) && selectedId != null && search.Text.Trim().Length == 0)
                lastSelection[filter] = selectedId;
        }
        void OnChanged(object source) { status.Text = "正在保存…"; refresh.Stop(); refresh.Start(); }
        void UpdateBackupStatus()
        {
            bool failed = controller.BackupFailed || controller.Settings.Current.WebDavAutoBackup && controller.CloudBackupFailed, busy = controller.BackupBusy || controller.CloudBackupBusy;
            backupLabel.Text = failed ? "备份未完成 · 请检查设置" : busy ? "正在备份…" : ""; backupLabel.Visibility = failed || busy ? Visibility.Visible : Visibility.Collapsed;
            backupLabel.ToolTip = controller.BackupStatus + "\n" + controller.CloudBackupStatus; backupLabel.Foreground = failed ? Ui.Danger : Ui.Muted;
        }
        public void Saved(string error)
        { status.Text = error == null ? "已保存到本机" : "保存失败：" + error; status.ToolTip = error == null ? "最近保存：" + DateTime.Now.ToString("HH:mm:ss") : error; status.Foreground = error == null ? Ui.Muted : Ui.Danger; }
        bool Matches(Note n, string key)
        {
            if (key == "trash") return n.Deleted;
            if (n.Deleted) return false;
            if (key.StartsWith("cat:")) return n.CategoryId == key.Substring(4);
            return key == "all" || key == n.Kind || key == "reminder" && ReminderEngine.ForNote(n).Any(t => t.HasReminder);
        }
        public void RefreshList()
        {
            if (list == null) return; refreshing = true;
            RebuildUserCategories();
            foreach (var entry in navigation)
            {
                navigationCounts[entry.Key].Text = IsSpecialView(entry.Key) ? "" : store.Data.Notes.Count(n => Matches(n, entry.Key)).ToString();
                bool active = entry.Key == filter;
                entry.Value.Background = active ? Ui.NavActiveSurface : Brushes.Transparent;
                navigationIndicators[entry.Key].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            }
            heading.Text = filter.StartsWith("cat:") ? store.CategoryName(filter.Substring(4)) : (string)navigation[filter].Tag;
            string query = search.Text.Trim();
            bool inOverview = filter == "overview", inCalendar = filter == "calendar", inQuadrant = filter == "quadrant";
            searchPlaceholder.Text = "在" + heading.Text + "中搜索…";
            search.ToolTip = IsSpecialView(filter) ? "搜索事项内容、清单名或拼音首字母（Ctrl + F）" : "在「" + heading.Text + "」中搜索标题、正文、待办或拼音首字母（Ctrl + F）";
            System.Windows.Automation.AutomationProperties.SetName(search, searchPlaceholder.Text);
            noteContent.Visibility = IsSpecialView(filter) ? Visibility.Collapsed : Visibility.Visible;
            if (!inOverview) overview.Deactivate();
            if (!inCalendar) calendarView.Deactivate();
            if (!inQuadrant) quadrantView.Deactivate();
            if (inOverview) { editor.CloseFloatingPanels(); overview.Activate(query); refreshing = false; return; }
            if (inCalendar) { editor.CloseFloatingPanels(); calendarView.Activate(query); refreshing = false; return; }
            if (inQuadrant) { editor.CloseFloatingPanels(); quadrantView.Activate(query); refreshing = false; return; }
            List<Note> visible = store.Data.Notes.Where(n => Matches(n, filter) && PinyinSearch.MatchesNote(n, query)).OrderByDescending(n => n.ListPinned).ThenByDescending(n => n.Updated).ToList();
            count.Text = visible.Count + (query.Length > 0 ? " 个结果" : " 张"); count.ToolTip = filter == "trash" ? "右键便签可恢复或删除。" : ""; list.Items.Clear();
            foreach (Note n in visible)
            {
                StackPanel card = new StackPanel { Margin = new Thickness(12, 9, 10, 9) }; DockPanel row = new DockPanel();
                TextBlock date = Ui.Text(n.Updated.ToString("MM-dd"), 11.5, Ui.Muted); date.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); System.Windows.Documents.Typography.SetNumeralAlignment(date, FontNumeralAlignment.Tabular); date.Margin = new Thickness(8, 0, 0, 0); date.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(date, Dock.Right); row.Children.Add(date);
                if (n.ListPinned)
                {
                    FrameworkElement pinMark = Icons.Glyph("pin", 11, Ui.Green); pinMark.Margin = new Thickness(4, 0, 0, 0); pinMark.ToolTip = "已在列表中置顶";
                    DockPanel.SetDock(pinMark, Dock.Right); row.Children.Add(pinMark);
                }
                System.Windows.Shapes.Ellipse dot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Ui.Paper(n.Color), Stroke = Ui.Brush("#30000000"), StrokeThickness = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
                DockPanel.SetDock(dot, Dock.Left); row.Children.Add(dot);
                TextBlock title = Ui.Text("", 13.5, Ui.Ink); title.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; title.ToolTip = n.DisplayTitle;
                Ui.SetHighlightedText(title, n.DisplayTitle, query); row.Children.Add(title); card.Children.Add(row);
                TextBlock preview = Ui.Text("", 12, Ui.Muted); preview.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); preview.TextWrapping = TextWrapping.NoWrap; preview.TextTrimming = TextTrimming.CharacterEllipsis; preview.Margin = new Thickness(14, 3, 0, 0);
                if (!string.IsNullOrWhiteSpace(n.Preview)) { Ui.SetHighlightedText(preview, n.Preview, query); card.Children.Add(preview); }
                List<ReminderTarget> reminders = ReminderEngine.ForNote(n).Where(t => t.HasReminder).ToList(); List<string> meta = new List<string>();
                if (!filter.StartsWith("cat:")) { string catLabel = store.CategoryName(n.CategoryId); if (catLabel.Length > 0) meta.Add(catLabel); }
                if (n.Kind == "todo") meta.Add(n.Todos.Count == 0 ? "待办清单" : n.Todos.Count(t => t.Done) + "/" + n.Todos.Count + " 项完成");
                if (n.Attachments != null && n.Attachments.Count > 0) meta.Add(n.Attachments.Count + " 张图片");
                if (reminders.Count > 0) meta.Add(reminders.Count + " 项提醒"); int overdue = reminders.Count(t => t.Overdue(DateTime.Now)); if (overdue > 0) meta.Add(overdue + " 项逾期");
                if (meta.Count > 0) { TextBlock detail = Ui.Text(string.Join(" · ", meta), 11.5, overdue > 0 ? Ui.Danger : Ui.Muted); if (overdue == 0) detail.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); System.Windows.Documents.Typography.SetNumeralAlignment(detail, FontNumeralAlignment.Tabular); detail.TextWrapping = TextWrapping.NoWrap; detail.TextTrimming = TextTrimming.CharacterEllipsis; detail.Margin = new Thickness(14, 4, 0, 0); detail.ToolTip = string.Join("\n", reminders.Select(t => t.Description(DateTime.Now))); card.Children.Add(detail); }
                ListBoxItem item = new ListBoxItem { Content = card, Tag = n, Margin = new Thickness(0, 0, 0, 4) };
                if (filter == "trash")
                {
                    item.ContextMenu = CreateTrashMenu(n);
                    item.PreviewMouseRightButtonDown += delegate { if (!item.IsSelected) item.IsSelected = true; };
                }
                else
                {
                    item.ContextMenu = CreateNoteRowMenu(n);
                    item.PreviewMouseRightButtonDown += delegate { if (!item.IsSelected) item.IsSelected = true; };
                }
                list.Items.Add(item); if (n.Id == selectedId) list.SelectedItem = item;
            }
            if (list.SelectedItem == null && list.Items.Count > 0) list.SelectedIndex = 0;
            selectedId = list.SelectedItem == null ? null : ((Note)((ListBoxItem)list.SelectedItem).Tag).Id;
            RememberSelection(); refreshing = false; SelectCurrent();
        }
        void SelectCurrent()
        {
            Note n = store.Data.Notes.FirstOrDefault(x => x.Id == selectedId); if (editor.Current != n) editor.Bind(n);
            paper.Visibility = n == null ? Visibility.Collapsed : Visibility.Visible; empty.Visibility = n == null ? Visibility.Visible : Visibility.Collapsed;
            bool searching = search.Text.Trim().Length > 0;
            searchAll.Visibility = n == null && searching && filter != "all" ? Visibility.Visible : Visibility.Collapsed;
            empty.Text = searching ? "在「" + heading.Text + "」中未找到匹配的便签" : filter == "trash" ? "回收站是空的" : "暂无便签";
        }
        void ToggleTrash(Note n)
        {
            if (n == null || !store.Data.Notes.Contains(n)) return;
            SetRecycled(n, !n.Deleted); store.Touch(this, n); RefreshList();
        }
        public void NewNote(string kind)
        {
            Note n = store.Add(kind);
            if (filter.StartsWith("cat:"))
            {
                store.SetNoteCategory(n, filter.Substring(4));
                search.Clear(); selectedId = n.Id; RefreshList();
            }
            else SelectNote(n);
            editor.FocusTitle();
        }
        public void SelectNote(Note n)
        { RememberSelection(); filter = n.Deleted ? "trash" : "all"; search.Clear(); selectedId = n.Id; RefreshList(); }
        void SelectTodo(Note note, Todo item)
        {
            if (!TodoOverview.CanEdit(store.Data, new TodoEntry(note, item))) return;
            SelectNote(note); editor.RevealTodo(item);
        }
        void SelectFromView(Note note, Todo item)
        {
            if (note == null || note.Deleted || !store.Data.Notes.Contains(note)) return;
            SelectNote(note);
            if (item != null && note.Todos.Contains(item)) editor.RevealTodo(item);
        }
    }
}
