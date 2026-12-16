using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class ChecklistUiChecks
    {
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Checklist UI: " + label); log.Add("PASS: " + label); }
        static void Layout(FrameworkElement root, int width = 1120, int height = 720) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static T Tagged<T>(DependencyObject root, object tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static Button Button(DependencyObject root, string label) { return UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, label)); }
        static Grid Row(EditorPanel editor, Todo item) { return Tagged<Grid>(editor, item); }
        static TextBox Text(EditorPanel editor, Todo item) { return UiChecks.Find<TextBox>(Row(editor, item)).Single(); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
        static void EditAppearance(Note note, Store store, Action<AppearancePanel> edit)
        {
            using (AppearancePanel panel = new AppearancePanel(note, store, delegate { })) { Layout(panel, 300, 425); edit(panel); }
        }
        public static string Run(Controller controller, MainWindow main, string artifacts)
        {
            List<string> log = new List<string>(); Store store = controller.Store; Note n = store.Add("todo"); n.Title = "今天，逐件完成";
            Todo a = new Todo { Text = "整理今天的实验记录", ReminderAt = DateTime.Now.AddHours(1), Repeat = "daily" };
            Todo b = new Todo { Text = "准备周会提纲" }, c = new Todo { Text = "核对参考文献" }, d = new Todo { Text = "备份昨天的数据", Done = true };
            n.Todos.AddRange(new[] { a, b, c, d }); store.Touch(null, n); main.SelectNote(n);
            FrameworkElement root = (FrameworkElement)main.Content; Layout(root); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
            StickyWindow sticky = new StickyWindow(controller, n) { PreserveOnClose = true }; FrameworkElement stickyRoot = (FrameworkElement)sticky.Content; Layout(stickyRoot, 355, 600); EditorPanel desktop = UiChecks.Find<EditorPanel>(stickyRoot).Single();
            try
            {
                StackPanel pending = Tagged<StackPanel>(editor, "pending-rows"), completed = Tagged<StackPanel>(editor, "completed-rows");
                Check(pending.Children.Count == 3 && completed.Children.Count == 1 && completed.Visibility == Visibility.Collapsed && ((string)Tagged<Button>(editor, "completed-toggle").Content).Contains("1"), "Checklist initially separates pending and completed tasks with completed group collapsed", log);
                Click(Tagged<Button>(editor, "completed-toggle")); Layout(root); Layout(stickyRoot, 355, 600);
                Check(n.CompletedExpanded && completed.Visibility == Visibility.Visible && Tagged<StackPanel>(desktop, "completed-rows").Visibility == Visibility.Visible, "Completed-group toggle synchronizes between main and desktop editors", log);
                UiChecks.Find<CheckBox>(Row(editor, b)).Single().IsChecked = true; Layout(root);
                Check(b.Done && pending.Children.Count == 2 && completed.Children.Count == 2 && Row(editor, b).Parent == completed, "Checking a task moves its existing row into completed group", log);
                UiChecks.Find<CheckBox>(Row(editor, b)).Single().IsChecked = false; Layout(root);
                Check(!b.Done && Row(editor, b).Parent == pending, "Unchecking a completed row moves it back to pending", log);
                TextBox editing = Text(editor, b); editing.Text = "准备周会提纲与结果图"; editing.Select(3, 4); store.Touch(null, null); Layout(root);
                Check(object.ReferenceEquals(Text(editor, b), editing) && editing.SelectionStart == 3 && editing.SelectionLength == 4, "Unrelated refresh preserves the editing control and current text selection", log);
                Check(Text(desktop, b).Text == editing.Text, "Task text continues to synchronize without rebuilding all rows", log);

                DateTime? reminder = a.ReminderAt;
                Click(Button(Row(editor, a), "×")); Layout(root); Layout(stickyRoot, 355, 600);
                Check(!n.Todos.Contains(a) && n.RemovedTodos.Count == 1 && Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Visible && !UiChecks.Find<Grid>(desktop).Any(x => x.Tag == a), "Delete button removes task in both editors and exposes undo", log);
                Click(Tagged<Button>(desktop, "undo-delete")); Layout(root); Layout(stickyRoot, 355, 600);
                Check(n.Todos[0] == a && a.ReminderAt == reminder && a.Repeat == "daily" && Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Collapsed, "Undo from the desktop restores position and original reminder in both editors", log);
                Todo anchor; bool before; string order = string.Join(",", n.Todos.Select(t => t.Id));
                Check(editor.LocateDrop(c, false, 1, out anchor, out before) && anchor == a && before && order == string.Join(",", n.Todos.Select(t => t.Id)), "Drag targeting uses actual row geometry and leaves order unchanged until drop", log);
                Check(editor.DropTodo(c, false, 1), "Dropping above the first row applies the requested order", log); Layout(root); Layout(stickyRoot, 355, 600);
                Check(n.Todos.First() == c && ((Grid)pending.Children[0]).Tag == c && ((Grid)Tagged<StackPanel>(desktop, "pending-rows").Children[0]).Tag == c, "Reordered rows stay synchronized between editors", log);
                Check(!editor.DropTodo(d, false, 1) && d.Done && n.Todos.First() == c, "Dragging from another completion group cannot accidentally change state", log);
                Check(editor.DropTodo(c, false, pending.ActualHeight + 10), "Dropping below the final row can move a task to group end", log); Layout(root);
                Button grip = Tagged<Button>(Row(editor, c), "sort-grip"); grip.ContextMenu.Items.OfType<MenuItem>().Single(x => object.Equals(x.Header, "上移")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Layout(root);
                Check(n.Todos.Where(t => !t.Done).ElementAt(1) == c, "Grip context menu moves a task up using the same ordering rules", log);

                EditAppearance(n, store, delegate(AppearancePanel content)
                {
                    for (int i = 0; i < 4; i++) Click(Tagged<Button>(content, "font-larger"));
                    Click(Tagged<Button>(content, "spacing-185")); Tagged<CheckBox>(content, "dense").IsChecked = true;
                }); Layout(root); Layout(stickyRoot, 355, 600);
                Check(n.TextSize == 18 && n.LineSpacing == 185 && n.Dense && Text(editor, a).FontSize == 18 && Text(desktop, a).FontSize == 18, "Appearance controls immediately synchronize typography to both editors without saving", log);
                Check(Math.Abs(TextBlock.GetLineHeight(Text(editor, a)) - 33.3) < .01 && Row(editor, a).Margin.Bottom == 3, "Saved line height and compact row spacing are applied to editable text", log);
                EditAppearance(n, store, delegate(AppearancePanel content) { Check(Tagged<TextBlock>(content, "text-size").Text == "18" && Tagged<CheckBox>(content, "dense").IsChecked == true, "Reopening appearance preserves the already-applied typography", log); });
                EditAppearance(n, store, delegate(AppearancePanel content) { Click(Tagged<Button>(content, "reset-appearance")); });
                Check(n.TextSize == 0 && n.LineSpacing == 155 && !n.Dense, "Restore-defaults applies immediately without a second confirmation", log);
                EditAppearance(n, store, delegate(AppearancePanel content)
                {
                    Click(Tagged<Button>(content, "font-larger")); Click(Tagged<Button>(content, "font-larger")); Click(Tagged<Button>(content, "spacing-125")); Tagged<CheckBox>(content, "dense").IsChecked = true;
                    Program.Render(content, 300, 425, Path.Combine(artifacts, "appearance-settings.png"));
                });
                Click(Button(Row(editor, c), "×")); Layout(root); Layout(stickyRoot, 355, 600);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "checklist-v05-main.png"));
                Program.Render(stickyRoot, 355, 600, Path.Combine(artifacts, "checklist-v05-desktop.png"));
                store.Save(); Store restarted = new Store(store.DirectoryPath); restarted.Load(); Note restored = restarted.Data.Notes.Single(x => x.Id == n.Id);
                Check(restored.CompletedExpanded && restored.TextSize == 16 && restored.Dense && restored.RemovedTodos.Single().Item.Id == c.Id && restored.Todos.Select(t => t.Id).SequenceEqual(n.Todos.Select(t => t.Id)), "Grouping, appearance, sorting and undo history survive saving and restart", log);
                Note textNote = store.Add("note"); textNote.Title = "给想法留一点空间"; textNote.Body = "今天的重点\n完成实验记录，整理结果图。\n\n下一次讨论\n确认还需要补充哪些数据。"; textNote.TextSize = 20; textNote.LineSpacing = 185; textNote.Dense = true; store.Touch(null, textNote); main.SelectNote(textNote); Layout(root);
                TextBox body = UiChecks.Find<TextBox>(editor).Single(t => object.Equals(t.Tag, "note-body"));
                Check(body.FontSize == 20 && Math.Abs(TextBlock.GetLineHeight(body) - 37) < .01 && Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Collapsed, "Plain notes also apply their own font and line spacing without checklist undo controls", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "typography-note.png"));
                main.SelectNote(n); Layout(root);
                Check(Text(editor, a).FontSize == 16 && n.TextSize == 16, "Switching notes preserves each note's independent typography", log);
                return string.Join("\r\n", log);
            }
            finally { bool exiting = controller.Exiting; controller.Exiting = true; sticky.Close(); controller.Exiting = exiting; }
        }
    }
}
