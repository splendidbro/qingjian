using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    // Only synthetic notes: these previews never open or copy a user's data directory.
    internal static class MainLayoutChecks
    {
        static void Check(bool ok, string text, List<string> log) { if (!ok) throw new Exception("Main layout: " + text); log.Add("PASS: " + text); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(MenuItem item) { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        static void Layout(FrameworkElement root, int width = 1120, int height = 720) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "main-layout-data")); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            Note intro = store.Add("note"); intro.Title = "随手记下的想法"; intro.Body = "记录值得保留的片段。\n\n今天的讨论：\n下周集中整理实验结果与图表。";
            Note plan = store.Add("todo"); plan.Title = "今天要做的事"; plan.Color = "sage";
            plan.Todos.Add(new Todo { Text = "整理实验记录，补充结果图", ReminderAt = DateTime.Today.AddDays(1).AddHours(9), Repeat = "daily" });
            plan.Todos.Add(new Todo { Text = "阅读文献，记下值得讨论的问题" }); plan.Todos.Add(new Todo { Text = "准备周会的讨论提纲" }); plan.Todos.Add(new Todo { Text = "归档会议资料", Done = true });
            Note text = store.Add("note"); text.Title = "新的便签";
            Note blank = store.Add("todo"); blank.Title = "新的待办清单"; blank.Color = "#666A6D"; blank.Transparency = 15;
            Todo removed = new Todo { Text = "先前删除的事项", ReminderAt = DateTime.Today.AddDays(3).AddHours(10) }; blank.Todos.Add(removed); Checklist.Remove(blank, removed);
            c.Main = new MainWindow(c); MainWindow main = c.Main; FrameworkElement root = (FrameworkElement)main.Content;
            try
            {
                main.SelectNote(blank); Layout(root); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                Check(Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Collapsed && !UiChecks.Find<TextBlock>(editor).Any(x => x.IsVisible && (x.Text.Contains("待完成 · 0") || x.Text.Contains("已完成 0"))), "Opening an empty checklist suppresses old undo notices and redundant zero counts", log);
                Check(!UiChecks.Find<Slider>(editor).Any() && Tagged<Button>(editor, "editor-appearance").IsEnabled && blank.Color == "#666A6D" && blank.Transparency == 15, "Compact main editor keeps the appearance entry and preserves the chosen gray theme and transparency", log);
                main.Saved(null); Program.Render(root, 1120, 720, Path.Combine(artifacts, "main-v013-empty-gray.png"));
                ContextMenu history = editor.CreateEditorMenu(); MenuItem recover = history.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "editor-recover"));
                Check(recover.IsEnabled && ((string)recover.Header).Contains("1"), "Historical task recovery remains available from the editor menu", log);
                Click(recover); Layout(root);
                Check(blank.Todos.Single() == removed && removed.ReminderAt == DateTime.Today.AddDays(3).AddHours(10) && blank.RemovedTodos.Count == 0, "Menu recovery restores the original task object and its reminder", log);
                Button remove = UiChecks.Find<Button>(UiChecks.Find<Grid>(editor).Single(x => x.Tag == removed)).Single(x => object.Equals(x.Content, "×")); remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Layout(root);
                Check(Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Visible, "A fresh deletion still exposes an immediate undo action", log);
                editor.UpdateUndoNotice(DateTime.Now.AddSeconds(16));
                Check(Tagged<Button>(editor, "undo-delete").Visibility == Visibility.Collapsed && editor.CreateEditorMenu().Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "editor-recover")).IsEnabled, "Expiring the transient undo notice leaves persistent recovery available", log);
                MenuItem staleTrash = editor.CreateEditorMenu().Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "editor-trash")); main.SelectNote(plan); Layout(root); Click(staleTrash);
                Check(!blank.Deleted && !plan.Deleted, "A stale note menu cannot delete a different current selection", log);
                Todo plain = plan.Todos[1]; Grid row = UiChecks.Find<Grid>(editor).Single(x => x.Tag == plain); Button grip = Tagged<Button>(row, "sort-grip");
                Check(UiChecks.Find<Button>(row).Single(x => x.Tag == plain).Visibility == Visibility.Collapsed && grip.ContextMenu.Items.OfType<MenuItem>().Any(x => object.Equals(x.Header, "设置此项提醒…")), "Unset item reminders move into the task menu while remaining reachable", log);
                main.Saved(null); Program.Render(root, 1120, 720, Path.Combine(artifacts, "main-v013-checklist.png"));
                Layout(root, 900, 500);
                WrapPanel actions = Tagged<WrapPanel>(editor, "editor-actions"); Border paper = Tagged<Border>(root, "main-paper"); Grid header = Tagged<Grid>(root, "main-header");
                Check(actions.ActualHeight < 50 && paper.ActualWidth > 430 && header.ActualHeight < 50 && paper.TransformToAncestor(root).Transform(new Point()).Y < 100, "Small main window retains a single action row and brings the editor above the old tall header", log);
                Program.Render(root, 900, 500, Path.Combine(artifacts, "main-v013-small.png"));
                ContextMenu create = Tagged<Button>(root, "main-create").ContextMenu;
                Click(create.Items.OfType<MenuItem>().Single(x => object.Equals(x.Header, "待办清单"))); Layout(root); Note created = editor.Current;
                Check(created != plan && created.Kind == "todo" && store.Data.Notes.Contains(created), "Top-bar creation menu creates and selects a new checklist", log);
                Click(create.Items.OfType<MenuItem>().Single(x => object.Equals(x.Header, "文字便签"))); Layout(root);
                Check(editor.Current.Kind == "note" && editor.Current != text, "The same creation menu also creates editable text notes", log);
                ContextMenu appMenu = Tagged<Button>(root, "main-more").ContextMenu;
                Check(appMenu.Items.OfType<MenuItem>().Select(x => (string)x.Header).SequenceEqual(new[] { "导出备份…", "导入备份…", "使用说明", "退出轻笺" }), "Less frequent application actions remain available together in the More menu", log);
                main.SelectNote(blank); Layout(root); Click(editor.CreateEditorMenu().Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "editor-trash"))); main.SelectNote(blank); Layout(root);
                Check(blank.Deleted && editor.TitleBox.IsReadOnly && UiChecks.Find<Button>(editor).Single(x => object.Equals(x.Content, "恢复便签")).Visibility == Visibility.Visible, "A recycled note has a clear restore action and a read-only editor", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "main-v013-trash.png"));
                UiChecks.Find<Button>(editor).Single(x => object.Equals(x.Content, "恢复便签")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); main.SelectNote(blank); Layout(root);
                Check(!blank.Deleted && !editor.TitleBox.IsReadOnly && blank.Color == "#666A6D" && blank.RemovedTodos.Count == 1, "Restoring from the new action row retains appearance and removed-item history", log);
                using (AppearancePanel panel = new AppearancePanel(blank, store, delegate { }))
                { Layout(panel, 310, 900); Tagged<Button>(panel, "color-sage").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
                Layout(root); Check(blank.Color == "sage" && ((SolidColorBrush)paper.Background).Color == ((SolidColorBrush)Ui.Paper("sage")).Color, "Appearance-panel changes still reach the simplified main editor immediately", log);
                main.SelectNote(plan); Layout(root); TextBox entry = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); entry.Text = "尚未提交的草稿";
                store.Touch(null, null); main.RefreshList(); Layout(root);
                Check(entry.Text == "尚未提交的草稿" && editor.Current == plan, "List and status refreshes preserve the selected note and unfinished input draft", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; main.Close(); c.Dispose(); }
        }
    }
}
