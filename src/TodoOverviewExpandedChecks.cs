using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class TodoOverviewExpandedChecks
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Expanded overview: " + text); log.Add("PASS: " + text); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, int width = 1120, int height = 720) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static Border[] Rows(TodoOverviewPanel panel) { return Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().ToArray(); }
        static Border Row(TodoOverviewPanel panel, Todo item) { return Rows(panel).Single(x => x.Tag == item); }
        static bool Has(TodoOverviewPanel panel, Todo item) { return Rows(panel).Any(x => x.Tag == item); }
        static void Menu(Border row, string tag) { row.ContextMenu.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, tag)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        static Controller Fixture(string path)
        {
            Store store = new Store(path); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            c.Main = new MainWindow(c); return c;
        }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Controller c = Fixture(Path.Combine(artifacts, "expanded-overview-data")); Store store = c.Store;
            MainWindow main = c.Main; FrameworkElement root = (FrameworkElement)main.Content;
            Note note = store.Add("todo"); note.Title = "研究安排";
            Todo undated = new Todo { Text = "梳理下一阶段的研究思路", ReminderAt = DateTime.Today.AddDays(1).AddHours(9), Repeat = "daily" };
            Todo far = new Todo { Text = "汇总下个月的阶段报告", DueDate = DateTime.Today.AddDays(30) }, today = new Todo { Text = "整理今天的实验记录", DueDate = DateTime.Today };
            Todo duplicate = new Todo { Text = undated.Text }, completed = new Todo { Text = "已经完成的阅读任务", Done = true };
            note.Todos.AddRange(new[] { undated, far, today, duplicate, completed }); store.Touch(null, note);
            main.SelectNote(note); Layout(root);
            TodoOverviewPanel panel = UiChecks.Find<TodoOverviewPanel>(root).Single(); TextBox search = Tagged<TextBox>(root, "main-search");
            StickyWindow sticky = new StickyWindow(c, note) { PreserveOnClose = true }; FrameworkElement desktopRoot = (FrameworkElement)sticky.Content; Layout(desktopRoot, 340, 600);
            EditorPanel desktop = UiChecks.Find<EditorPanel>(desktopRoot).Single();
            try
            {
                Click(Tagged<Button>(root, "待办总览")); Layout(root);
                Check(panel.Group == "today" && Rows(panel).Length == 1, "First overview visit still defaults to today", log);
                Click(Tagged<Button>(panel, "overview-all")); Layout(root);
                Check(Rows(panel).Select(x => x.Tag).SequenceEqual(new object[] { today, far, undated, duplicate }), "All unfinished UI includes distant and undated tasks in date-first order", log);
                Check((string)Tagged<Button>(panel, "overview-all").Content == "全部未完成  4" && (string)Tagged<Button>(panel, "overview-undated").Content == "未设日期  2", "New category counts include every unfinished task exactly once", log);
                Button date = Tagged<Button>(Row(panel, undated), "overview-date");
                Check(((TextBlock)date.Content).Text == "设置日期" && date.IsEnabled && ((string)date.ToolTip).Contains("不会触发提醒"), "Undated rows expose a usable date action without reading a missing date", log);
                main.Saved(null); Program.Render(root, 1120, 720, Path.Combine(artifacts, "overview-all-unfinished.png"));
                Click(Tagged<Button>(panel, "overview-undated")); Layout(root);
                Check(Rows(panel).Select(x => x.Tag).SequenceEqual(new object[] { undated, duplicate }), "Undated UI preserves both same-text tasks in original source order", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "overview-undated.png"));
                DateTime? reminder = undated.ReminderAt; Menu(Row(panel, undated), "overview-date-tomorrow"); Layout(root); Layout(desktopRoot, 340, 600);
                Check(!Has(panel, undated) && Has(panel, duplicate) && undated.DueDate == DateTime.Today.AddDays(1) && undated.ReminderAt == reminder && undated.Repeat == "daily", "Scheduling from undated removes only the chosen object and preserves its recurring reminder", log);
                Grid desktopRow = UiChecks.Find<Grid>(desktop).Single(x => x.Tag == undated);
                Check(((TextBlock)Tagged<Button>(desktopRow, "todo-due").Content).Text == "明天截止" && (string)Tagged<Button>(panel, "overview-undated").Content == "未设日期  1", "Desktop date labels and new group counts update together", log);
                Click(Tagged<Button>(panel, "overview-all")); Menu(Row(panel, undated), "overview-date-clear"); Layout(root);
                Check(Has(panel, undated) && ((TextBlock)Tagged<Button>(Row(panel, undated), "overview-date").Content).Text == "设置日期" && Rows(panel).Select(x => x.Tag).SequenceEqual(new object[] { today, far, undated, duplicate }), "Clearing a date inside all unfinished retains the row and restores its undated position", log);
                search.Text = "下一阶段"; Layout(root);
                Check(Rows(panel).Length == 2 && (string)Tagged<Button>(panel, "overview-all").Content == "全部未完成  2" && (string)Tagged<Button>(panel, "overview-undated").Content == "未设日期  2" && Tagged<TextBlock>(panel, "overview-hint").Text.Contains("当前分类"), "Search updates both new counts and explains the current category scope", log);
                Click(Tagged<Button>(panel, "overview-today"));
                Check(Rows(panel).Length == 0 && Tagged<TextBlock>(panel, "overview-empty").Text.Contains("其他分类"), "An undated search match stays out of today and points to other categories", log);
                search.Text = "研究安排"; Click(Tagged<Button>(panel, "overview-undated")); Layout(root);
                Check(Rows(panel).Length == 2, "Undated search also matches the source checklist name", log);
                search.Clear(); Click(Tagged<Button>(panel, "overview-all")); UiChecks.Find<CheckBox>(Row(panel, undated)).Single().IsChecked = true;
                Check(!Has(panel, undated) && undated.Done && undated.CompletedAt.HasValue && undated.ReminderAt == null && (string)Tagged<Button>(panel, "overview-undated").Content == "未设日期  1", "Completion from all unfinished updates all categories and normal reminder cancellation", log);
                Click(Tagged<Button>(panel, "overview-done")); UiChecks.Find<CheckBox>(Row(panel, undated)).Single().IsChecked = false;
                Click(Tagged<Button>(panel, "overview-undated"));
                Check(Has(panel, undated) && undated.CompletedAt == null && undated.ReminderAt == null, "Reopened undated tasks return without reviving cancelled reminders", log);
                Border stale = Row(panel, undated); note.Deleted = true; store.Touch(null, note); Menu(stale, "overview-date-today");
                Check(Rows(panel).Length == 0 && !undated.DueDate.HasValue && Tagged<TextBlock>(panel, "overview-empty").Text.Contains("没有未设日期"), "Undated view removes recycled data and ignores its stale date menu", log);
                Click(Tagged<Button>(panel, "overview-all"));
                Check(Tagged<TextBlock>(panel, "overview-empty").Text.Contains("没有未完成"), "All unfinished has its own accurate empty-state message", log);
                note.Deleted = false; store.Touch(null, note); Click(Tagged<Button>(panel, "overview-undated"));
                Click(Tagged<Button>(Row(panel, undated), "overview-open")); Layout(root);
                Check(UiChecks.Find<EditorPanel>(root).Single().Current == note && panel.Visibility == Visibility.Collapsed, "Undated items still navigate to their original checklist", log);
                Note many = store.Add("todo"); many.Title = "长期与未安排事项";
                for (int i = 0; i < 125; i++) many.Todos.Add(new Todo { Text = "待安排事项 " + (i + 1) });
                store.Touch(null, many); Click(Tagged<Button>(root, "待办总览")); Click(Tagged<Button>(panel, "overview-undated")); Layout(root);
                Check(Rows(panel).Length == 100 && (string)Tagged<Button>(panel, "overview-undated").Content == "未设日期  127", "Undated pagination renders only the first hundred while counting all tasks", log);
                Click(Tagged<Button>(panel, "overview-load-more"));
                Check(Rows(panel).Length == 127 && Rows(panel).Select(x => x.Tag).Distinct().Count() == 127 && Tagged<Button>(panel, "overview-load-more").Visibility == Visibility.Collapsed, "Undated show-more includes all remaining distinct tasks", log);
                search.Text = "待安排事项 125"; Layout(root);
                Check(Rows(panel).Length == 1 && Has(panel, many.Todos[124]), "Undated search includes tasks outside the first page", log);
                search.Clear(); Click(Tagged<Button>(panel, "overview-all")); Layout(root);
                Check(Rows(panel).Length == 100 && (string)Tagged<Button>(panel, "overview-all").Content == "全部未完成  129", "All unfinished also resets pagination and counts distant tasks", log);
                Click(Tagged<Button>(panel, "overview-load-more"));
                Check(Rows(panel).Length == 129 && Rows(panel).Select(x => x.Tag).Distinct().Count() == 129, "All unfinished show-more retains every dated and undated item once", log);
                many.Deleted = true; undated.Text = new string('长', 120); store.Touch(null, note); Layout(root, 900, 540);
                WrapPanel tabs = Tagged<WrapPanel>(panel, "overview-tabs"); TextBlock hint = Tagged<TextBlock>(panel, "overview-hint");
                Check(tabs.Children.Count == 6 && tabs.Children.Cast<Button>().All(x => x.TranslatePoint(new Point(x.ActualWidth, x.ActualHeight), root).X <= 900 && x.TranslatePoint(new Point(0, x.ActualHeight), root).Y <= hint.TranslatePoint(new Point(), root).Y), "All six tabs wrap above the hint without clipping or overlap at minimum width", log);
                Border longRow = Row(panel, undated); Button text = Tagged<Button>(longRow, "overview-open"), action = Tagged<Button>(longRow, "overview-date");
                Check(((TextBlock)text.Content).ActualHeight <= 44.5 && action.TranslatePoint(new Point(), longRow).X >= text.TranslatePoint(new Point(text.ActualWidth, 0), longRow).X, "Long undated text leaves the date action clear in a narrow window", log);
                main.Saved(null); Program.Render(root, 900, 540, Path.Combine(artifacts, "overview-all-small.png"));
                Click(Tagged<Button>(panel, "overview-undated")); Program.Render(root, 900, 540, Path.Combine(artifacts, "overview-undated-small.png"));
                store.Save(); Store reloaded = new Store(store.DirectoryPath); reloaded.Load();
                Check(reloaded.Data.Notes.Single(n => n.Id == note.Id).Todos.Select(t => t.Id).SequenceEqual(note.Todos.Select(t => t.Id)) && TodoOverview.Select(TodoOverview.Search(reloaded.Data, ""), "all", DateTime.Now).Count == 4, "Extended overview edits persist without changing identities or checklist order", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; sticky.Close(); main.Close(); c.Dispose(); }
        }
        internal static string RunNative(string artifacts)
        {
            List<string> log = new List<string>(); Controller c = Fixture(Path.Combine(artifacts, "overview-popup-data")); MainWindow main = c.Main;
            FrameworkElement root = (FrameworkElement)main.Content; Note note = c.Store.Add("todo");
            Todo task = new Todo { Text = "独立测试：无日期待办", ReminderAt = DateTime.Today.AddDays(2).AddHours(9), Repeat = "daily" }; note.Todos.Add(task); c.Store.Touch(null, note);
            main.IsHitTestVisible = false; main.WindowStartupLocation = WindowStartupLocation.Manual;
            object previousStyle = Application.Current.Resources[typeof(ScrollViewer)];
            Style invisible = new Style(typeof(ScrollViewer), previousStyle as Style); invisible.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
            IntPtr foreground = GetForegroundWindow();
            try
            {
                // The real popup gets its own HWND. Hide its content as well as the owner.
                Application.Current.Resources[typeof(ScrollViewer)] = invisible; DialogWindowChecks.ShowInvisible(main);
                Click(Tagged<Button>(root, "待办总览")); TodoOverviewPanel panel = UiChecks.Find<TodoOverviewPanel>(root).Single(); Click(Tagged<Button>(panel, "overview-undated")); DialogWindowChecks.Flush(main);
                TodoDatePopup popup = panel.ActiveDatePopup; Button stale = Tagged<Button>(Row(panel, task), "overview-date"); Click(stale); DialogWindowChecks.Flush(main);
                Check(popup.IsOpen && popup.Panel != null && popup.Panel.IsLoaded && !Tagged<Button>(popup.Panel, "date-clear").IsEnabled, "Undated row date action opens the actual anchored calendar with no date selected", log);
                DateTime? reminder = task.ReminderAt; Click(Tagged<Button>(popup.Panel, "date-today")); DialogWindowChecks.Flush(main);
                Check(task.DueDate == DateTime.Today && !popup.IsOpen && popup.Panel == null && !Has(panel, task) && task.ReminderAt == reminder, "Choosing today closes the now-inapplicable undated popup and retains the reminder", log);
                Click(stale); Check(!popup.IsOpen, "Detached date buttons cannot reopen a popup for a row no longer shown", log);
                Click(Tagged<Button>(panel, "overview-all")); Click(Tagged<Button>(Row(panel, task), "overview-date")); DialogWindowChecks.Flush(main);
                Click(Tagged<Button>(popup.Panel, "date-clear")); DialogWindowChecks.Flush(main);
                Check(popup.IsOpen && Has(panel, task) && !task.DueDate.HasValue && ((TextBlock)Tagged<Button>(Row(panel, task), "overview-date").Content).Text == "设置日期", "Clearing a date in all unfinished keeps its live calendar and row usable", log);
                Tagged<Calendar>(popup.Panel, "due-calendar").SelectedDate = DateTime.Today.AddDays(20); DialogWindowChecks.Flush(main);
                Check(popup.IsOpen && task.DueDate == DateTime.Today.AddDays(20) && Has(panel, task) && task.ReminderAt == reminder, "The actual calendar can assign a distant date without removing an all-unfinished row", log);
                Click(Tagged<Button>(panel, "overview-undated")); Check(!popup.IsOpen, "Changing the overview category closes its active date popup", log);
                TodoDates.Set(note, task, null); c.Store.Touch(null, note); Click(Tagged<Button>(Row(panel, task), "overview-date")); DialogWindowChecks.Flush(main);
                UiChecks.Find<CheckBox>(Row(panel, task)).Single().IsChecked = true;
                Check(!popup.IsOpen && popup.Panel == null && task.Done, "Completing an undated task releases its open date panel", log);
                task.SetDone(false); c.Store.Touch(null, note); Click(Tagged<Button>(Row(panel, task), "overview-date")); DialogWindowChecks.Flush(main);
                Checklist.Remove(note, task); c.Store.Touch(null, note);
                Check(!popup.IsOpen && !Has(panel, task), "Deleting an undated source task closes its real anchored popup", log);
                Check(GetForegroundWindow() == foreground, "Overview calendar checks leave the user's foreground window unchanged", log);
                return string.Join("\r\n", log);
            }
            finally
            {
                c.Exiting = true; main.Close(); c.Dispose();
                if (previousStyle == null) Application.Current.Resources.Remove(typeof(ScrollViewer)); else Application.Current.Resources[typeof(ScrollViewer)] = previousStyle;
            }
        }
    }
}
