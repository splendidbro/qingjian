using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class ChecklistInputChecks
    {
        static void Check(bool ok, string message, List<string> log) { if (!ok) throw new Exception("Input: " + message); log.Add("PASS: " + message); }
        static void Layout(FrameworkElement view) { view.Measure(new Size(320, 440)); view.Arrange(new Rect(0, 0, 320, 440)); view.UpdateLayout(); }
        static TextBox Text(EditorPanel editor, Todo item) { return UiChecks.Find<TextBox>(UiChecks.Find<Grid>(editor).Single(x => x.Tag == item)).Single(); }
        static void Click(MenuItem item) { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); }
        internal static string Run(Controller controller, string artifacts)
        {
            List<string> log = new List<string>(); Store store = controller.Store; Note note = store.Add("todo"); note.Title = "连续记录与段落";
            Todo first = new Todo { Text = "整理实验记录", ReminderAt = DateTime.Today.AddDays(1).AddHours(9) }; note.Todos.Add(first);
            StickyWindow window = new StickyWindow(controller, note) { PreserveOnClose = true }; FrameworkElement root = (FrameworkElement)window.Content;
            try
            {
                Layout(root); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single(); TextBox text = Text(editor, first);
                Check(!editor.HandleEnter(text, first, false, true) && note.Todos.Count == 1, "Enter used to commit IME composition does not create an accidental task", log);
                editor.HandleEnter(text, first, false, false); Layout(root);
                Check(note.Todos.Count == 2 && note.Todos[0] == first && note.Todos[1].Text == "" && first.ReminderAt.HasValue, "Enter creates the next editable pending task and preserves the current reminder", log);
                Todo second = note.Todos[1]; TextBox next = Text(editor, second); editor.HandleEnter(next, second, false, false);
                Check(note.Todos.Count == 2, "Repeated Enter on a blank row does not create a series of empty tasks", log);
                next.Text = "第一段第二段"; next.CaretIndex = 3; editor.HandleEnter(next, second, true, false);
                Check(second.Text == "第一段" + Environment.NewLine + "第二段" && note.Todos.Count == 2, "Shift Enter inserts a paragraph break within the same task", log);
                int before = note.Todos.Count; ContextMenu split = editor.CreatePasteMenu(text, first, "准备材料\r\n核对时间\n发送提纲");
                Click(split.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-split"))); Layout(root);
                Check(note.Todos.Count == before + 3 && note.Todos[1].Text == "准备材料" && first.Text == "整理实验记录" && first.ReminderAt.HasValue, "Split-paste action creates ordered tasks while preserving the edited item", log);
                next = Text(editor, second); next.Select(0, next.Text.Length); ContextMenu keep = editor.CreatePasteMenu(next, second, "会议目标\n讨论方法\n安排后续");
                Click(keep.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-keep"))); Layout(root);
                Check(second.Text == "会议目标\n讨论方法\n安排后续" && note.Todos.Count == before + 3, "Keep-as-one paste replaces the selected text without splitting the item", log);
                ContextMenu stale = editor.CreatePasteMenu(next, second, "不应写入\n另一行"); next.Text = "后续编辑应当保留";
                Click(stale.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-keep")));
                Check(second.Text == "后续编辑应当保留", "A stale paste menu cannot overwrite intervening edits", log);
                TextBox entry = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); entry.Text = "还没提交的草稿";
                ContextMenu batch = editor.CreatePasteMenu(entry, null, "条目一\n条目二"); Click(batch.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-split")));
                Check(entry.Text == "还没提交的草稿" && note.Todos.Last().Text == "条目二", "Batch paste from the add field preserves an unrelated unfinished draft", log);
                ContextMenu oversized = editor.CreatePasteMenu(entry, null, new string('字', 1500) + "\n" + new string('字', 1500));
                Check(oversized.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-split")).IsEnabled && !oversized.Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "paste-keep")).IsEnabled, "Oversized multiline paste offers a lossless split instead of truncating a single item", log);
                second.Text = string.Join("\n", Enumerable.Range(1, 8).Select(i => "第 " + i + " 步：记录实验条件与观察结果。")); store.Touch(null, note); Layout(root);
                Grid row = UiChecks.Find<Grid>(editor).Single(x => x.Tag == second); Button fold = UiChecks.Find<Button>(row).Single(x => object.Equals(x.Tag, "fold-item")); fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Layout(root);
                Check(second.TextCollapsed && !double.IsInfinity(Text(editor, second).MaxHeight) && second.Text.Contains("第 8 步"), "Long-task folding limits its displayed height without removing any text", log);
                Program.Render(root, 320, 440, Path.Combine(artifacts, "desktop-v09-input.png"));
                fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Layout(root);
                Check(!second.TextCollapsed && double.IsInfinity(Text(editor, second).MaxHeight), "Expanding a folded task restores the entire editable text", log);
                ContextMenu preview = editor.CreatePasteMenu(entry, null, "整理资料\n准备会议\n归档笔记"); preview.Measure(new Size(310, 200)); preview.Arrange(new Rect(0, 0, 310, 200)); preview.UpdateLayout();
                Program.Render(preview, 310, (int)Math.Ceiling(preview.DesiredSize.Height), Path.Combine(artifacts, "desktop-v09-paste.png"));
                return string.Join("\r\n", log);
            }
            finally { window.Close(); }
        }
    }
}
