using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    internal sealed class TodoOverviewPanel : Grid, IDisposable
    {
        sealed class Row
        {
            internal Border Root;
            internal CheckBox Done;
            internal TextBlock Title, Source, Date;
            internal Button DateButton, More;
            internal ContextMenu Menu;
            internal TodoEntry Entry;
        }
        readonly Store store;
        readonly Action<Note, Todo> open;
        readonly TodoDatePopup datePopup;
        readonly StackPanel rows;
        readonly ScrollViewer scroll;
        readonly TextBlock empty, hint;
        readonly Button loadMore;
        readonly Dictionary<string, Button> tabs = new Dictionary<string, Button>();
        readonly Dictionary<Todo, Row> views = new Dictionary<Todo, Row>();
        readonly DispatcherTimer clock;
        TodoEntry dateEntry;
        string group = "today", query = "";
        bool active, syncing;
        const int PageSize = 100;
        int limit = PageSize;
        DateTime day;
        internal event Action<int, int> ResultsChanged;
        internal string Group { get { return group; } }
        internal TodoDatePopup ActiveDatePopup { get { return datePopup; } }
        internal TodoOverviewPanel(Store store, Action<Note, Todo> open)
        {
            this.store = store; this.open = open; datePopup = new TodoDatePopup(store); Tag = "todo-overview";
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
            WrapPanel tabRow = new WrapPanel { Tag = "overview-tabs", Margin = new Thickness(0, 0, 0, 6) }; Children.Add(tabRow);
            string[] keys = { "all", "today", "overdue", "upcoming", "undated", "done" }, labels = { "全部未完成", "今天", "已逾期", "未来七天", "未设日期", "已完成" };
            for (int index = 0; index < keys.Length; index++)
            {
                string key = keys[index]; Button tab = Ui.Button(labels[index], delegate { SelectGroup(key); }); tab.Tag = "overview-" + key; tab.ToolTip = labels[index];
                tab.FontSize = 12.5; tab.Padding = new Thickness(12, 6, 12, 6); tab.Margin = new Thickness(0, 0, 6, 6); tabs.Add(key, tab); tabRow.Children.Add(tab);
            }
            hint = Ui.Text("", 11, Ui.Muted); hint.Tag = "overview-hint"; hint.Margin = new Thickness(2, 0, 0, 15); SetRow(hint, 1); Children.Add(hint);
            Grid body = new Grid(); SetRow(body, 2); Children.Add(body);
            rows = new StackPanel { Margin = new Thickness(0, 0, 6, 0), Tag = "overview-rows" };
            StackPanel scrolling = new StackPanel(); scrolling.Children.Add(rows);
            loadMore = Ui.Button("显示更多", delegate { limit += PageSize; Refresh(DateTime.Now); }); loadMore.Tag = "overview-load-more"; loadMore.HorizontalAlignment = HorizontalAlignment.Center; loadMore.Margin = new Thickness(0, 8, 0, 12); scrolling.Children.Add(loadMore);
            scroll = new ScrollViewer { Content = scrolling, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; body.Children.Add(scroll);
            empty = Ui.Text("", 15, Ui.Muted); empty.Tag = "overview-empty"; empty.HorizontalAlignment = HorizontalAlignment.Center; empty.VerticalAlignment = VerticalAlignment.Center; empty.TextAlignment = TextAlignment.Center; empty.Margin = new Thickness(20); body.Children.Add(empty);
            clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clock.Tick += delegate { if (active && IsVisible && day != DateTime.Today) Refresh(DateTime.Now); };
            Loaded += delegate { if (active) { Refresh(DateTime.Now); clock.Start(); } };
            Unloaded += delegate { clock.Stop(); CloseActions(); };
            IsVisibleChanged += delegate { if (!IsVisible) CloseActions(); else if (active) Refresh(DateTime.Now); };
            store.Changed += Changed;
        }
        internal void Activate(string search)
        {
            bool resetScroll = query != search || !active;
            if (resetScroll) limit = PageSize;
            query = search ?? ""; active = true; Visibility = Visibility.Visible; Refresh(DateTime.Now); clock.Start();
            if (resetScroll) scroll.ScrollToTop();
        }
        internal void Deactivate() { active = false; clock.Stop(); CloseActions(); Visibility = Visibility.Collapsed; }
        internal void SelectGroup(string value)
        {
            if (!tabs.ContainsKey(value)) return;
            CloseActions(); group = value; limit = PageSize; Refresh(DateTime.Now); scroll.ScrollToTop();
        }
        void Changed(object sender) { if (active) Refresh(DateTime.Now); }
        internal void Refresh(DateTime now)
        {
            day = now.Date; List<TodoEntry> all = TodoOverview.Search(store.Data, query); List<TodoEntry> results = TodoOverview.Select(all, group, now);
            List<TodoEntry> visible = results.Take(limit).ToList();
            if (dateEntry != null && (!visible.Any(e => e.Item == dateEntry.Item && e.Note == dateEntry.Note) || !TodoOverview.CanEdit(store.Data, dateEntry) || dateEntry.Item.Done)) { datePopup.Close(); dateEntry = null; }
            foreach (var tab in tabs)
            {
                tab.Value.Content = (string)tab.Value.ToolTip + "  " + all.Count(e => TodoOverview.Matches(e, tab.Key, now));
                tab.Value.Background = tab.Key == group ? Ui.AccentSoft : Ui.SubtleSurface; tab.Value.Foreground = tab.Key == group ? Ui.Green : Ui.Muted;
                tab.Value.FontWeight = tab.Key == group ? FontWeights.SemiBold : FontWeights.Normal;
            }
            hint.Text = (query.Trim().Length > 0 ? "仅显示当前分类的搜索结果 · " : "") + GroupHint(now);
            syncing = true;
            try
            {
                HashSet<Todo> wanted = new HashSet<Todo>(visible.Select(e => e.Item));
                foreach (Todo stale in views.Keys.Where(t => !wanted.Contains(t)).ToList()) { Row old = views[stale]; old.Menu.IsOpen = false; rows.Children.Remove(old.Root); views.Remove(stale); }
                for (int at = 0; at < visible.Count; at++)
                {
                    TodoEntry entry = visible[at]; Row row;
                    if (!views.TryGetValue(entry.Item, out row)) { row = CreateRow(entry); views.Add(entry.Item, row); }
                    UpdateRow(row, now);
                    if (at >= rows.Children.Count || rows.Children[at] != row.Root) { rows.Children.Remove(row.Root); rows.Children.Insert(at, row.Root); }
                }
            }
            finally { syncing = false; }
            empty.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            loadMore.Visibility = visible.Count < results.Count ? Visibility.Visible : Visibility.Collapsed;
            loadMore.Content = "显示更多 · 还有 " + (results.Count - visible.Count) + " 项";
            empty.Text = EmptyMessage();
            Action<int, int> handler = ResultsChanged; if (handler != null) handler(results.Count, results.Select(e => e.Note).Distinct().Count());
        }
        string GroupHint(DateTime now)
        {
            switch (group)
            {
                case "all": return "所有未完成事项 · 按截止日期排列，未设日期的在最后";
                case "undated": return "尚未设置截止日期的未完成事项 · 点击「设置日期」安排时间，不会触发提醒";
                case "done": return "按完成时间从近到远排列 · 可取消勾选重新打开事项";
                case "upcoming": return "明天起的七天，不含今天 · 更远的事项可在「全部未完成」中查看";
                case "overdue": return "按截止日期排列，较早到期的在前 · 不包含已完成事项";
                default: return now.ToString("MM月dd日") + " 截止的未完成事项 · 无日期的事项可在「未设日期」中查看";
            }
        }
        string EmptyMessage()
        {
            if (query.Trim().Length > 0) return "当前分类中没有匹配的事项\n\n试试其他分类，或清空搜索。";
            switch (group)
            {
                case "all": return "没有未完成事项\n\n在待办清单中添加事项后，会自动出现在这里。";
                case "undated": return "没有未设日期的待办\n\n其他未完成事项可在「全部未完成」中查看。";
                case "today": return "今天没有到期的待办\n\n可到「未设日期」中安排事项，或查看「全部未完成」。";
                case "overdue": return "没有逾期事项";
                case "upcoming": return "未来七天暂无到期事项\n\n更远的事项可在「全部未完成」中查看。";
                default: return "还没有已完成事项\n\n勾选完成后，可在这里回看。";
            }
        }
        Row CreateRow(TodoEntry entry)
        {
            Row row = new Row { Entry = entry };
            row.Root = new Border { Tag = entry.Item, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(14, 11, 10, 11), Margin = new Thickness(0, 0, 0, 6) };
            row.Root.SetResourceReference(Border.BackgroundProperty, "AppCard"); row.Root.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            Grid grid = new Grid(); row.Root.Child = grid;
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.Done = new CheckBox { Tag = "overview-done", ToolTip = "标记完成", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) }; grid.Children.Add(row.Done);
            RoutedEventHandler completed = delegate { if (!syncing && TodoOverview.SetDone(store.Data, entry, row.Done.IsChecked == true, DateTime.Now)) store.Touch(this, entry.Note); };
            row.Done.Checked += completed; row.Done.Unchecked += completed;
            StackPanel text = new StackPanel { Margin = new Thickness(0, 0, 18, 0) }; SetColumn(text, 1); grid.Children.Add(text);
            row.Title = Ui.Text("", 14, Ui.Ink); row.Title.MaxHeight = 44; row.Title.TextTrimming = TextTrimming.CharacterEllipsis; TextBlock.SetLineHeight(row.Title, 22);
            Button title = Ui.Button("", delegate { Open(entry); }); title.Tag = "overview-open"; title.Content = row.Title; title.HorizontalContentAlignment = HorizontalAlignment.Left; title.Padding = new Thickness(0); title.ToolTip = "定位到原便签中的这条事项"; text.Children.Add(title);
            row.Source = Ui.Text("", 11, Ui.Muted); row.Source.TextWrapping = TextWrapping.NoWrap; row.Source.TextTrimming = TextTrimming.CharacterEllipsis;
            Button source = Ui.Button("", delegate { Open(entry); }); source.Tag = "overview-source"; source.Content = row.Source; source.HorizontalContentAlignment = HorizontalAlignment.Left; source.Padding = new Thickness(0, 4, 0, 0); text.Children.Add(source);
            row.Date = Ui.Text("", 12, Ui.Muted); row.Date.MaxWidth = 180; row.Date.TextAlignment = TextAlignment.Right;
            row.DateButton = Ui.Button("", delegate { ShowDate(row); }); row.DateButton.Tag = "overview-date"; row.DateButton.Content = row.Date; row.DateButton.Padding = new Thickness(6, 3, 6, 3); row.DateButton.VerticalAlignment = VerticalAlignment.Top; row.DateButton.Opacity = 1; SetColumn(row.DateButton, 2); grid.Children.Add(row.DateButton);
            row.More = Ui.Button("···", delegate { row.Menu.PlacementTarget = row.More; row.Menu.IsOpen = true; }); row.More.Tag = "overview-more"; row.More.Padding = new Thickness(2, 3, 2, 3); row.More.VerticalAlignment = VerticalAlignment.Top; row.More.ToolTip = "事项操作"; SetColumn(row.More, 3); grid.Children.Add(row.More);
            row.Menu = new ContextMenu(); row.More.ContextMenu = row.Menu; row.Root.ContextMenu = row.Menu;
            MenuItem today = Action(row.Menu, "今天截止", "overview-date-today", delegate { SetDate(entry, DateTime.Today); });
            MenuItem tomorrow = Action(row.Menu, "明天截止", "overview-date-tomorrow", delegate { SetDate(entry, DateTime.Today.AddDays(1)); });
            MenuItem choose = Action(row.Menu, "选择截止日期…", "overview-date-custom", delegate { Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (active && IsVisible && views.ContainsKey(entry.Item)) ShowDate(row); })); });
            MenuItem clear = Action(row.Menu, "清除截止日期", "overview-date-clear", delegate { SetDate(entry, null); }); row.Menu.Items.Add(new Separator());
            Action(row.Menu, "在原便签中查看", "overview-go-note", delegate { Open(entry); });
            row.Menu.Opened += delegate { bool edit = TodoOverview.CanEdit(store.Data, entry) && !entry.Item.Done; today.IsEnabled = tomorrow.IsEnabled = choose.IsEnabled = edit; clear.IsEnabled = edit && entry.Item.DueDate.HasValue; };
            Action reveal = delegate { row.More.Opacity = row.Root.IsMouseOver || row.Root.IsKeyboardFocusWithin || row.Menu.IsOpen ? 1 : .45; };
            row.Root.MouseEnter += delegate { reveal(); }; row.Root.MouseLeave += delegate { reveal(); }; row.Root.IsKeyboardFocusWithinChanged += delegate { reveal(); }; row.Menu.Opened += delegate { reveal(); }; row.Menu.Closed += delegate { reveal(); }; reveal();
            return row;
        }
        static MenuItem Action(ContextMenu menu, string text, string tag, Action execute)
        { MenuItem item = new MenuItem { Header = text, Tag = tag }; item.Click += delegate { execute(); }; menu.Items.Add(item); return item; }
        void UpdateRow(Row row, DateTime now)
        {
            Todo item = row.Entry.Item; bool overdue = TodoDates.IsOverdue(item, now);
            row.Done.IsChecked = item.Done; row.Done.ToolTip = item.Done ? "取消完成，重新打开事项" : "标记完成";
            System.Windows.Automation.AutomationProperties.SetName(row.Done, (string)row.Done.ToolTip + "：" + item.Text);
            row.Title.Text = string.IsNullOrWhiteSpace(item.Text) ? "未填写内容" : item.Text; row.Title.ToolTip = item.Text; row.Title.Foreground = item.Done ? Ui.Muted : Ui.Ink;
            row.Source.Text = row.Entry.Note.DisplayTitle + "  ↗"; row.Source.ToolTip = "所属便签：" + row.Entry.Note.DisplayTitle;
            row.Date.Text = item.Done ? (item.CompletedAt.HasValue ? TodoDates.CompletedLabel(item, now) : "已完成") : item.DueDate.HasValue ? TodoDates.DueLabel(item, now) : "设置日期";
            row.Date.Foreground = overdue ? Ui.Danger : !item.Done && !item.DueDate.HasValue ? Ui.Green : Ui.Muted; row.DateButton.IsEnabled = !item.Done;
            row.DateButton.ToolTip = item.Done ? (item.CompletedAt.HasValue ? "完成于 " + item.CompletedAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : "此历史事项未记录完成时间") : item.DueDate.HasValue ? "截止日期：" + item.DueDate.Value.ToString("yyyy-MM-dd") + "\n点击修改；不会触发提醒" : "设置截止日期；不会触发提醒";
            System.Windows.Automation.AutomationProperties.SetName(row.DateButton, row.Date.Text + "：" + item.Text);
        }
        void Open(TodoEntry entry) { if (TodoOverview.CanEdit(store.Data, entry)) { CloseActions(); open(entry.Note, entry.Item); } }
        void SetDate(TodoEntry entry, DateTime? date) { if (TodoOverview.SetDate(store.Data, entry, date)) store.Touch(this, entry.Note); }
        void ShowDate(Row row)
        {
            Row current;
            if (!active || !IsVisible || !views.TryGetValue(row.Entry.Item, out current) || current != row || !TodoOverview.CanEdit(store.Data, row.Entry) || row.Entry.Item.Done) return;
            dateEntry = row.Entry; datePopup.Open(row.DateButton, row.Entry.Note, row.Entry.Item);
        }
        void CloseActions() { datePopup.Close(); dateEntry = null; foreach (Row row in views.Values) row.Menu.IsOpen = false; }
        public void Dispose() { active = false; clock.Stop(); store.Changed -= Changed; CloseActions(); datePopup.Dispose(); }
    }
}
