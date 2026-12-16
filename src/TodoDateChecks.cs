using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    internal static class TodoDateChecks
    {
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Todo date UI: " + text); log.Add("PASS: " + text); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Layout(FrameworkElement root, int width = 1120, int height = 720) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static Grid Row(EditorPanel editor, Todo item) { return UiChecks.Find<Grid>(editor).Single(x => x.Tag == item); }
        static MenuItem DateMenu(EditorPanel editor, Todo item) { return Row(editor, item).ContextMenu.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "todo-dates")); }
        static void Menu(EditorPanel editor, Todo item, string tag) { DateMenu(editor, item).Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, tag)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static string Due(EditorPanel editor, Todo item) { return ((TextBlock)Tagged<Button>(Row(editor, item), "todo-due").Content).Text; }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "todo-dates-data")); store.Load(); store.Data.Notes.Clear();
            Controller controller = new Controller(store, new FixtureShortcutStartup()); controller.Settings.Current.AutoBackup = controller.Settings.Current.ReminderSound = false;
            Note note = store.Add("todo"); note.Title = "把今天的事情安排好"; note.Color = "sage"; note.CompletedExpanded = true;
            Todo overdue = new Todo { Text = "整理实验记录，补全结果图", DueDate = DateTime.Today.AddDays(-2) };
            Todo today = new Todo { Text = "准备周会的讨论提纲" };
            Todo both = new Todo { Text = "核对参考文献与引用", DueDate = DateTime.Today.AddDays(1), ReminderAt = DateTime.Today.AddDays(1).AddHours(9) };
            Todo noDate = new Todo { Text = "随手记下一个想法，暂不安排日期" };
            Todo done = new Todo { Text = "归档上周的会议资料", DueDate = DateTime.Today.AddDays(-1) }; done.SetDone(true, DateTime.Today.AddHours(9).AddMinutes(20));
            Todo legacy = new Todo { Text = "以前已完成的事项", Done = true };
            note.Todos.AddRange(new[] { overdue, today, both, noDate, done, legacy }); store.Touch(null, note);
            controller.Main = new MainWindow(controller); MainWindow main = controller.Main; FrameworkElement root = (FrameworkElement)main.Content; main.SelectNote(note); Layout(root);
            EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
            StickyWindow sticky = new StickyWindow(controller, note) { PreserveOnClose = true }; FrameworkElement desktopRoot = (FrameworkElement)sticky.Content; Layout(desktopRoot, 320, 560); EditorPanel desktop = UiChecks.Find<EditorPanel>(desktopRoot).Single();
            try
            {
                Check(Tagged<Button>(Row(editor, noDate), "todo-due").Visibility == Visibility.Collapsed && Tagged<TextBlock>(Row(editor, noDate), "todo-completed-at").Visibility == Visibility.Collapsed, "Undated tasks have no date labels or completion placeholders", log);
                Check(Tagged<TextBlock>(Row(editor, legacy), "todo-completed-at").Visibility == Visibility.Collapsed, "Legacy completed rows do not display invented completion dates", log);
                TextBox text = UiChecks.Find<TextBox>(Row(editor, today)).Single(); text.Select(2, 3);
                Menu(editor, today, "due-today"); Layout(root); Layout(desktopRoot, 320, 560);
                Check(today.DueDate == DateTime.Today && Due(editor, today) == "今天截止" && Due(desktop, today) == "今天截止", "Today action immediately synchronizes the main and desktop date labels", log);
                Check(ReferenceEquals(text, UiChecks.Find<TextBox>(Row(editor, today)).Single()) && text.SelectionStart == 2 && text.SelectionLength == 3, "Deadline changes preserve text controls and current selection", log);
                Menu(desktop, today, "due-tomorrow"); Check(today.DueDate == DateTime.Today.AddDays(1) && Due(editor, today) == "明天截止", "Tomorrow action from desktop reaches the main editor without saving manually", log);
                Menu(editor, today, "due-clear"); Check(!today.DueDate.HasValue && Tagged<Button>(Row(desktop, today), "todo-due").Visibility == Visibility.Collapsed, "Clear date removes metadata in both views", log);
                Menu(editor, today, "due-today"); editor.RefreshDateLabels(DateTime.Today.AddDays(1));
                Check(Due(editor, today).Contains("逾期 1 天"), "A midnight refresh changes today to overdue without editing the task", log); editor.RefreshDateLabels(DateTime.Now);
                Check(Due(editor, overdue).Contains("逾期 2 天") && ((SolidColorBrush)((TextBlock)Tagged<Button>(Row(editor, overdue), "todo-due").Content).Foreground).Color == ((SolidColorBrush)Ui.NoteWarning(note.Color)).Color, "Overdue deadline uses the theme-aware warning color", log);
                Check(Tagged<Button>(Row(editor, both), "todo-due").Visibility == Visibility.Visible && UiChecks.Find<Button>(Row(editor, both)).Single(x => x.Tag == both).Visibility == Visibility.Visible, "Reminder time and deadline can coexist independently under one item", log);
                UiChecks.Find<CheckBox>(Row(editor, today)).Single().IsChecked = true; Layout(root);
                Check(today.CompletedAt.HasValue && Tagged<TextBlock>(Row(editor, today), "todo-completed-at").Text.StartsWith("完成于 今天") && !Tagged<Button>(Row(editor, today), "todo-due").IsEnabled, "Checking a row records and displays completion time while locking the finished deadline", log);
                DateTime? completedAt = today.CompletedAt; store.Touch(null, note); Check(today.CompletedAt == completedAt, "Unrelated UI refresh does not change a completion timestamp", log);
                Menu(editor, today, "due-tomorrow"); Check(today.DueDate == DateTime.Today, "Even a stale menu command cannot edit the deadline of a completed item", log);
                UiChecks.Find<CheckBox>(Row(editor, today)).Single().IsChecked = false;
                Check(today.CompletedAt == null && Tagged<TextBlock>(Row(desktop, today), "todo-completed-at").Visibility == Visibility.Collapsed, "Reopening removes completion metadata from both editors", log);
                using (TodoDatePanel panel = new TodoDatePanel(note, today, store, delegate { }))
                {
                    Layout(panel, 304, 500); Calendar calendar = Tagged<Calendar>(panel, "due-calendar"); calendar.SelectedDate = DateTime.Today.AddMonths(2).AddDays(4);
                    Check(today.DueDate == calendar.SelectedDate && Due(editor, today) == TodoDates.DueLabel(today, DateTime.Now), "Selecting a custom calendar date applies immediately to the real note and editor", log);
                    DateTime? at = both.ReminderAt;
                    Click(Tagged<Button>(panel, "date-clear")); Check(today.DueDate == null && !Tagged<Button>(panel, "date-clear").IsEnabled && calendar.SelectedDate == null, "Popup clear updates the calendar, note and disabled state immediately", log);
                    Click(Tagged<Button>(panel, "date-today")); Check(today.DueDate == DateTime.Today && at == both.ReminderAt, "Popup shortcuts affect only the intended task deadline", log);
                    Layout(panel, 304, 500);
                    var selected = UiChecks.Find<System.Windows.Controls.Primitives.CalendarDayButton>(calendar).Single(x => x.IsSelected);
                    Check(((SolidColorBrush)selected.Background).Color == ((SolidColorBrush)Ui.Green).Color, "Calendar highlights the selected day with the application accent", log);
                    panel.Measure(new Size(304, double.PositiveInfinity)); int height = (int)Math.Ceiling(panel.DesiredSize.Height);
                    Program.Render(panel, 304, height, Path.Combine(artifacts, "todo-date-panel.png"));
                    Check(UiChecks.Find<TextBlock>(panel).Where(x => x.Text.Contains("不会弹出提醒")).All(x => x.TranslatePoint(new Point(0, x.ActualHeight), panel).Y <= panel.ActualHeight), "Date-panel explanation fits inside the rendered panel without clipping", log);
                    Checklist.Remove(note, today); store.Touch(null, note); Click(Tagged<Button>(panel, "date-tomorrow"));
                    Check(!panel.IsEnabled && today.DueDate == DateTime.Today, "An open date panel becomes inert if its task is removed", log);
                    Checklist.UndoRemove(note); store.Touch(null, note);
                }
                store.Save(); Store reload = new Store(store.DirectoryPath); reload.Load(); Todo copied = reload.Data.Notes.Single().Todos.Single(x => x.Id == done.Id);
                Check(copied.CompletedAt == done.CompletedAt && copied.DueDate == done.DueDate, "Dates edited through real UI controls survive a fixture save and reload", log);
                main.Saved(null); Program.Render(root, 1120, 720, Path.Combine(artifacts, "todo-dates-main.png")); Program.Render(desktopRoot, 320, 560, Path.Combine(artifacts, "todo-dates-desktop.png"));
                Program.Render(root, 900, 500, Path.Combine(artifacts, "todo-dates-main-small.png"));
                note.Color = "#252B32"; store.Touch(null, note); Layout(desktopRoot, 250, 570);
                Check(((SolidColorBrush)((TextBlock)Tagged<Button>(Row(desktop, overdue), "todo-due").Content).Foreground).Color == ((SolidColorBrush)Ui.NoteWarning(note.Color)).Color, "Dark theme switches overdue text to a readable light warning color", log);
                Check(Tagged<TextBlock>(Row(desktop, done), "todo-completed-at").ActualWidth <= Row(desktop, done).ActualWidth && !Due(desktop, done).Contains("逾期"), "Narrow completed rows wrap metadata and suppress obsolete overdue warnings", log);
                Program.Render(desktopRoot, 250, 570, Path.Combine(artifacts, "todo-dates-dark-narrow.png"));
                note.Deleted = true; store.Touch(null, note); DateTime? previous = today.DueDate; Menu(editor, today, "due-tomorrow");
                Check(today.DueDate == previous && !Tagged<Button>(Row(editor, today), "todo-due").IsEnabled, "Recycle-bin date metadata is read-only even for stale menu commands", log);
                return string.Join("\r\n", log);
            }
            finally { controller.Exiting = true; sticky.Close(); main.Close(); controller.Dispose(); }
        }
    }
}
