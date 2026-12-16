using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class TodoOverviewChecks
    {
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Overview UI: " + text); log.Add("PASS: " + text); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, int width = 1120, int height = 720) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static Border Row(TodoOverviewPanel panel, Todo item) { return Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().Single(x => x.Tag == item); }
        static bool Has(TodoOverviewPanel panel, Todo item) { return Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().Any(x => x.Tag == item); }
        static void Menu(Border row, string tag) { row.ContextMenu.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, tag)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        static Grid DesktopRow(EditorPanel editor, Todo item) { return UiChecks.Find<Grid>(editor).Single(x => x.Tag == item); }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "overview-data")); store.Load(); store.Data.Notes.Clear();
            Controller controller = new Controller(store, new FixtureShortcutStartup()); controller.Settings.Current.AutoBackup = controller.Settings.Current.ReminderSound = false;
            Note study = store.Add("todo"); study.Title = "研究计划"; study.Color = "sage";
            Todo today = new Todo { Text = "整理实验记录，补全结果图", DueDate = DateTime.Today };
            Todo today2 = new Todo { Text = "核对参考文献与正文引用", DueDate = DateTime.Today, ReminderAt = DateTime.Today.AddDays(1).AddHours(9) };
            Todo overdue = new Todo { Text = "完善上次讨论的实验方案", DueDate = DateTime.Today.AddDays(-3) };
            Todo next = new Todo { Text = "准备下周组会的讨论提纲", DueDate = DateTime.Today.AddDays(4) }, far = new Todo { Text = "月底整理阶段报告", DueDate = DateTime.Today.AddDays(20) }, noDate = new Todo { Text = "待进一步思考的研究问题" };
            Todo done = new Todo { Text = "归档已有数据与会议记录" }; done.SetDone(true, DateTime.Today.AddDays(-1).AddHours(16));
            Todo legacy = new Todo { Text = "旧版已完成的阅读任务", Done = true };
            study.Todos.AddRange(new[] { today, today2, overdue, next, far, noDate, done, legacy });
            Note life = store.Add("todo"); life.Title = "生活安排";
            Todo book = new Todo { Text = "取回预约的图书", DueDate = DateTime.Today }, exercise = new Todo { Text = "晚饭后散步半小时", DueDate = DateTime.Today }, yesterday = new Todo { Text = "整理本月票据", DueDate = DateTime.Today.AddDays(-1) };
            life.Todos.AddRange(new[] { book, exercise, yesterday }); store.Touch(null, study);
            controller.Main = new MainWindow(controller); MainWindow main = controller.Main; FrameworkElement root = (FrameworkElement)main.Content; main.SelectNote(study); Layout(root);
            EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single(); TodoOverviewPanel panel = UiChecks.Find<TodoOverviewPanel>(root).Single();
            StickyWindow sticky = new StickyWindow(controller, study) { PreserveOnClose = true }; FrameworkElement desktopRoot = (FrameworkElement)sticky.Content; Layout(desktopRoot, 340, 600); EditorPanel desktop = UiChecks.Find<EditorPanel>(desktopRoot).Single();
            TextBox draft = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); draft.Text = "尚未提交的草稿";
            TextBox search = Tagged<TextBox>(root, "main-search");
            try
            {
                Click(Tagged<Button>(root, "待办总览")); Layout(root);
                Check(panel.Visibility == Visibility.Visible && !editor.IsVisible && Tagged<StackPanel>(panel, "overview-rows").Children.Count == 4, "Sidebar opens a dedicated overview gathering today's tasks across notes", log);
                Check((string)Tagged<Button>(panel, "overview-today").Content == "今天  4" && (string)Tagged<Button>(panel, "overview-overdue").Content == "已逾期  2" && (string)Tagged<Button>(panel, "overview-upcoming").Content == "未来七天  1", "Category counts distinguish today, overdue and the next seven days", log);
                Check(!Has(panel, noDate) && !Has(panel, far) && !Has(panel, legacy), "Today hides undated, distant and already completed tasks", log);
                main.Saved(null); Program.Render(root, 1120, 720, Path.Combine(artifacts, "overview-today.png"));
                UiChecks.Find<CheckBox>(Row(panel, today)).Single().IsChecked = true; Layout(root); Layout(desktopRoot, 340, 600);
                Check(today.Done && today.CompletedAt.HasValue && !Has(panel, today) && UiChecks.Find<CheckBox>(DesktopRow(desktop, today)).Single().IsChecked == true, "Completing in the overview immediately updates the original desktop row and removes it from pending results", log);
                Check(draft.Text == "尚未提交的草稿", "Overview updates leave the original editor's unsubmitted input intact", log);
                Click(Tagged<Button>(panel, "overview-done")); Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().First().Tag == today && Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().Last().Tag == legacy, "Completed view puts recent completion first and unknown legacy dates last", log);
                Check(((TextBlock)Tagged<Button>(Row(panel, legacy), "overview-date").Content).Text == "已完成" && legacy.CompletedAt == null, "Legacy completed overview entries have no invented completion date", log);
                Border completedRow = Row(panel, today); completedRow.ContextMenu.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
                Check(completedRow.ContextMenu.Items.OfType<MenuItem>().Where(x => ((string)x.Tag).StartsWith("overview-date-")).All(x => !x.IsEnabled), "Completed-item menus disable deadline edits", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "overview-completed.png"));
                UiChecks.Find<CheckBox>(completedRow).Single().IsChecked = false;
                Check(!today.Done && today.CompletedAt == null && !Has(panel, today), "Unchecking a completed overview item reopens the original task and clears its completion timestamp", log);
                Click(Tagged<Button>(panel, "overview-today")); Layout(root); DateTime? reminder = today2.ReminderAt; Border oldToday = Row(panel, today2);
                Menu(oldToday, "overview-date-tomorrow"); Layout(root);
                Check(today2.DueDate == DateTime.Today.AddDays(1) && !Has(panel, today2) && today2.ReminderAt == reminder, "Quick date edits move a task out of today without altering its reminder", log);
                Check(((TextBlock)Tagged<Button>(DesktopRow(desktop, today2), "todo-due").Content).Text == "明天截止", "Overview date edits immediately reach the desktop date label", log);
                Click(Tagged<Button>(panel, "overview-upcoming")); Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().First().Tag == today2 && Has(panel, next), "Upcoming view displays rescheduled tasks in deadline order", log);
                Menu(Row(panel, today2), "overview-date-clear"); Check(!today2.DueDate.HasValue && !Has(panel, today2), "Clearing a deadline removes it from dated categories while keeping the source task", log);
                TodoDates.Set(study, today2, DateTime.Today); store.Touch(null, study);
                Click(Tagged<Button>(panel, "overview-today")); search.Text = "研究计划"; Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Count == 2 && !Has(panel, book) && (string)Tagged<Button>(panel, "overview-overdue").Content == "已逾期  1", "Searching by source checklist filters both rows and all category counts", log);
                search.Text = "参考文献"; Layout(root); Check(Has(panel, today2) && !Has(panel, today), "Task-text search excludes sibling tasks whose content does not match", log);
                search.Text = "不存在的事项"; Layout(root);
                Check(Tagged<TextBlock>(panel, "overview-empty").Visibility == Visibility.Visible && Tagged<TextBlock>(panel, "overview-empty").Text.Contains("清空搜索"), "Empty search results provide a useful category-aware message", log);
                search.Clear(); Layout(root); Click(Tagged<Button>(panel, "overview-overdue")); Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Cast<Border>().Select(x => x.Tag).SequenceEqual(new object[] { overdue, yesterday }), "Overdue UI orders the earliest deadline first across checklists", log);
                Program.Render(root, 900, 500, Path.Combine(artifacts, "overview-small.png"));
                Check(UiChecks.Find<Button>(panel).Where(x => x.Tag is string && new[] { "overview-today", "overview-overdue", "overview-upcoming", "overview-done" }.Contains((string)x.Tag)).All(x => x.TranslatePoint(new Point(x.ActualWidth, 0), root).X <= 900), "All overview tabs fit the minimum main-window width", log);
                Click(Tagged<Button>(panel, "overview-today")); panel.Refresh(DateTime.Today.AddDays(1));
                Check(!Has(panel, today) && !Has(panel, book), "Midnight refresh removes yesterday's deadlines from today's overview", log); panel.Refresh(DateTime.Now);
                Border stale = Row(panel, book); life.Deleted = true; store.Touch(null, life); Check(!Has(panel, book) && !Has(panel, exercise), "Moving a source note to the recycle bin removes all its overview entries", log);
                Menu(stale, "overview-date-tomorrow"); UiChecks.Find<CheckBox>(stale).Single().IsChecked = true;
                Check(book.DueDate == DateTime.Today && !book.Done, "Detached stale controls cannot edit recycled source data", log); life.Deleted = false; store.Touch(null, life);
                Border removed = Row(panel, today); Checklist.Remove(study, today); store.Touch(null, study); Menu(removed, "overview-date-tomorrow");
                Check(!Has(panel, today) && today.DueDate == DateTime.Today, "Removing a source task drops the overview row and invalidates stale menu actions", log); Checklist.UndoRemove(study); store.Touch(null, study);
                today.Text = "更新后的实验记录"; study.Title = "研究任务与周会"; store.Touch(null, study);
                Check(((TextBlock)Tagged<Button>(Row(panel, today), "overview-open").Content).Text == today.Text && ((TextBlock)Tagged<Button>(Row(panel, today), "overview-source").Content).Text.Contains(study.Title), "Source content edits and renamed checklists update existing overview rows", log);
                Click(Tagged<Button>(Row(panel, today), "overview-open")); Layout(root);
                Check(panel.Visibility == Visibility.Collapsed && editor.Current == study && draft.Text == "尚未提交的草稿", "Clicking an overview item returns to its original note without discarding its draft", log);
                study.CompletedExpanded = false; store.Touch(null, study); Click(Tagged<Button>(root, "待办总览")); Click(Tagged<Button>(panel, "overview-done")); Layout(root);
                Click(Tagged<Button>(Row(panel, done), "overview-source")); Layout(root);
                Check(editor.Current == study && study.CompletedExpanded && Tagged<StackPanel>(editor, "completed-rows").Visibility == Visibility.Visible, "Jumping to a completed item expands the original completed group so the target is visible", log);
                store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load();
                Check(loaded.Data.Notes.Sum(n => n.Todos.Count) == store.Data.Notes.Sum(n => n.Todos.Count) && loaded.Data.Notes.Single(n => n.Id == study.Id).Todos.Single(t => t.Id == today2.Id).DueDate == DateTime.Today, "Overview edits persist without creating duplicate tasks or notes", log);
                Click(Tagged<Button>(root, "待办总览")); Click(Tagged<Button>(panel, "overview-today")); today.Text = new string('长', 90); store.Touch(null, study); Layout(root, 900, 500);
                Border longRow = Row(panel, today); TextBlock preview = (TextBlock)Tagged<Button>(longRow, "overview-open").Content;
                Check(preview.ActualHeight <= 44.5 && Tagged<Button>(longRow, "overview-date").TranslatePoint(new Point(0, 0), longRow).X >= Tagged<Button>(longRow, "overview-open").TranslatePoint(new Point(Tagged<Button>(longRow, "overview-open").ActualWidth, 0), longRow).X, "Long task previews stay within two lines and do not overlap date actions", log);
                Program.Render(root, 900, 500, Path.Combine(artifacts, "overview-long-text.png"));
                Note many = store.Add("todo"); many.Title = "较多完成记录";
                for (int i = 0; i < 125; i++) { Todo task = new Todo { Text = "已完成记录 " + (i + 1) }; task.SetDone(true, DateTime.Today.AddDays(-2).AddMinutes(i)); many.Todos.Add(task); }
                store.Touch(null, many); Click(Tagged<Button>(panel, "overview-done")); Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Count == 100 && Tagged<Button>(panel, "overview-load-more").Visibility == Visibility.Visible && ((string)Tagged<Button>(panel, "overview-done").Content).Contains("127"), "Large result sets initially render one hundred rows while tab counts reflect all matching tasks", log);
                Click(Tagged<Button>(panel, "overview-load-more")); Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Count == 127 && Tagged<Button>(panel, "overview-load-more").Visibility == Visibility.Collapsed, "Show-more reveals remaining tasks without dropping or duplicating records", log);
                search.Text = "已完成记录 125"; Layout(root);
                Check(Tagged<StackPanel>(panel, "overview-rows").Children.Count == 1 && Has(panel, many.Todos[124]), "Search reaches tasks beyond the initially displayed page", log);
                search.Clear(); Layout(root); Check(Tagged<StackPanel>(panel, "overview-rows").Children.Count == 100, "Changing the search resets pagination to keep the first results visible", log);
                using (TodoDatePanel dates = new TodoDatePanel(study, today2, store, delegate { }))
                {
                    Click(Tagged<Button>(panel, "overview-today")); Layout(dates, 304, 510);
                    Tagged<Calendar>(dates, "due-calendar").SelectedDate = DateTime.Today.AddDays(5); Layout(root);
                    Check(today2.DueDate == DateTime.Today.AddDays(5) && !Has(panel, today2), "Shared custom-date panel immediately moves its task out of the current overview category", log);
                    Click(Tagged<Button>(panel, "overview-upcoming")); Layout(root);
                    Check(Has(panel, today2), "A task rescheduled through the calendar appears in its new category", log);
                }
                return string.Join("\r\n", log);
            }
            finally { controller.Exiting = true; sticky.Close(); main.Close(); controller.Dispose(); }
        }
    }
}
