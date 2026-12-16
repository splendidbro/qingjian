using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    // Real WPF controls rendered with fixture data only.
    internal static class DesktopUiChecks
    {
        static void Check(bool value, string label, List<string> log) { if (!value) throw new Exception("Desktop UI: " + label); log.Add("PASS: " + label); }
        static void Layout(FrameworkElement root, int width, int height) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static T Tagged<T>(DependencyObject root, object tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Appearance(Note note, Store store, Action<AppearancePanel> edit)
        {
            using (AppearancePanel panel = new AppearancePanel(note, store, delegate { })) { Layout(panel, 300, 425); edit(panel); }
        }
        public static string Run(Controller controller, string artifacts)
        {
            List<string> log = new List<string>(); Store store = controller.Store;
            Note note = store.Add("todo"); note.Title = "今日任务"; note.Color = "sage";
            Todo first = new Todo { Text = "整理实验记录，补充结果图和下一步计划", ReminderAt = DateTime.Today.AddDays(1).AddHours(9), Repeat = "weekdays" };
            Todo second = new Todo { Text = "阅读文献，记下方法与待验证的问题" };
            note.Todos.AddRange(new[] { first, second, new Todo { Text = "准备组会提纲" }, new Todo { Text = "备份实验数据", Done = true } });
            StickyWindow window = new StickyWindow(controller, note) { PreserveOnClose = true }; FrameworkElement root = (FrameworkElement)window.Content;
            try
            {
                Layout(root, 300, 320); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                Grid row = Tagged<Grid>(editor, first); Point start = row.TranslatePoint(new Point(0, 0), root);
                Check(start.Y < 45 && editor.TitleBox.Parent != editor, "Desktop content starts directly below a single thin title bar", log);
                Check(Tagged<Button>(editor, first).Visibility == Visibility.Visible && Tagged<Button>(editor, second).Visibility == Visibility.Collapsed, "Only configured item reminders consume a line in the desktop list", log);
                Check(!UiChecks.Find<TextBlock>(editor).Any(x => x.IsVisible && x.Text.Contains("自动保存到本机")), "Routine save status stays out of the desktop reading area", log);
                ContextMenu menu = Tagged<Button>(root, "note-menu").ContextMenu;
                Check(menu.Items.OfType<MenuItem>().Any(x => object.Equals(x.Header, "颜色、透明度与排版…")) && menu.Items.OfType<MenuItem>().Any(x => object.Equals(x.Header, "整张便签提醒…")) && menu.Items.OfType<MenuItem>().Any(x => object.Equals(x.Header, "贴边自动隐藏") && x.IsChecked), "Desktop menu retains appearance, whole-note reminders and the saved edge-hiding toggle", log);
                Button grip = Tagged<Button>(Tagged<Grid>(editor, second), "sort-grip");
                Check(grip.ContextMenu.Items.OfType<MenuItem>().Any(x => object.Equals(x.Header, "设置此项提醒…")), "An unscheduled task still has a reachable reminder action", log);
                TextBox entry = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); entry.Text = "尚未提交的新事项";
                second.Text = "阅读文献，记录可复现的方法"; store.Touch(null, note); Layout(root, 300, 320);
                Check(entry.Text == "尚未提交的新事项", "Compact add field preserves an unfinished entry during cross-window updates", log);
                Click(UiChecks.Find<Button>(editor).Single(x => object.Equals(x.Content, "＋"))); Layout(root, 300, 320);
                Check(note.Todos.Last().Text == "尚未提交的新事项" && entry.Text == "", "Compact add control saves the item and clears its input", log);
                Check(editor.DropTodo(second, false, 0) && note.Todos.First() == second, "Compact task rows retain actual-geometry drag reordering", log);
                Layout(root, 300, 320); Click(Tagged<Button>(editor, "completed-toggle"));
                Program.Render(root, 300, 320, Path.Combine(artifacts, "desktop-v07-checklist.png"));
                Program.Render(root, 220, 240, Path.Combine(artifacts, "desktop-v07-narrow.png"));
                Appearance(note, store, delegate(AppearancePanel view)
                {
                    Click(Tagged<Button>(view, "color-blue")); Tagged<Slider>(view, "background-transparency").Value = 60;
                    Check(note.Color == "blue" && note.Transparency == 60 && Math.Abs(((System.Windows.Media.SolidColorBrush)window.Background).Opacity - .4) < .001, "Color and transparency update the actual desktop immediately while the panel remains open", log);
                    Check(!UiChecks.Find<Button>(view).Any(x => object.Equals(x.Content, "保存外观") || object.Equals(x.Content, "取消")), "Live appearance panel has no save or cancel step", log);
                    Program.Render(view, 300, 425, Path.Combine(artifacts, "desktop-v08-appearance.png"));
                });
                Check(note.Color == "blue" && note.Transparency == 60, "Dismissing appearance retains the immediately-applied settings", log);
                Appearance(note, store, delegate(AppearancePanel view)
                {
                    Check(Tagged<Slider>(view, "background-transparency").Value == 60, "Reopened appearance starts with the current per-note transparency", log);
                    note.Transparency = 35; store.Touch(null, note);
                    Check(Tagged<Slider>(view, "background-transparency").Value == 35, "An open appearance panel follows changes made in another editor", log);
                    Tagged<Slider>(view, "background-transparency").Value = 60;
                });
                ContextMenu rowMenu = grip.ContextMenu; Layout(menu, 274, 352); Layout(rowMenu, 240, 244);
                Check(UiChecks.Find<Border>(menu).Any(x => x.CornerRadius.TopLeft == 10) && UiChecks.Find<Border>(rowMenu).Any(x => x.CornerRadius.TopLeft == 10), "Note and task menus use the shared rounded popup chrome", log);
                Program.Render(menu, 274, (int)Math.Ceiling(menu.DesiredSize.Height), Path.Combine(artifacts, "desktop-v08-menu.png"));
                Program.Render(rowMenu, 240, (int)Math.Ceiling(rowMenu.DesiredSize.Height), Path.Combine(artifacts, "desktop-v08-task-menu.png"));
                store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load(); Note restored = loaded.Data.Notes.Single(x => x.Id == note.Id);
                Check(restored.Color == "blue" && restored.Transparency == 60 && restored.Todos.Count == 5, "New appearance and checklist edits survive restart together", log);
                return string.Join("\r\n", log);
            }
            finally { window.Close(); }
        }
    }
}
