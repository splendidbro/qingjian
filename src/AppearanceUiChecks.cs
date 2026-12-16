using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    internal static class AppearanceUiChecks
    {
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Appearance UI: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, object tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button b) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, int w, int h) { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }
        static void RenderPanel(AppearancePanel panel, string path)
        { Layout(panel, 300, 1000); panel.Measure(new Size(300, double.PositiveInfinity)); panel.UpdateLayout(); Program.Render(panel, 300, (int)Math.Ceiling(panel.DesiredSize.Height), path); }
        static bool ColorIs(Brush brush, string color) { return ((SolidColorBrush)brush).Color == Ui.Brush(color).Color; }
        public static string Run(Controller controller, string artifacts)
        {
            List<string> log = new List<string>(); Store store = controller.Store;
            NoteAppearance oldDefault = store.Data.DefaultAppearance; List<string> oldRecent = store.Data.RecentColors.ToList();
            Note note = store.Add("todo"); note.Title = "今日任务"; note.CompletedExpanded = true;
            Todo active = new Todo { Text = "整理实验记录，补充结果图和下一步计划", ReminderAt = DateTime.Today.AddDays(-1).AddHours(9) };
            note.Todos.AddRange(new[] { active, new Todo { Text = "阅读文献，记下方法与待验证的问题" }, new Todo { Text = "准备组会提纲", Done = true } });
            Note other = store.Add("note"); other.Body = "保留内容与提醒"; other.ReminderAt = DateTime.Today.AddDays(2);
            Note deleted = store.Add("note"); deleted.Deleted = true; deleted.Color = "rose";
            StickyWindow window = new StickyWindow(controller, note) { PreserveOnClose = true };
            FrameworkElement root = (FrameworkElement)window.Content;
            try
            {
                using (AppearancePanel panel = new AppearancePanel(note, store, delegate { }))
                {
                    Layout(root, 300, 340); Layout(panel, 300, 900); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                    Click(Tagged<Button>(panel, "theme-gray")); Layout(root, 300, 340);
                    Check(note.Color == "#666A6D" && note.Transparency == 15 && note.Dense && note.LineSpacing == 125, "Gray theme applies color, transparency and typography in one live action", log);
                    TextBox text = UiChecks.Find<TextBox>(Tagged<Grid>(editor, active)).Single();
                    Check(ColorIs(text.Foreground, "#FFFFFF") && ColorIs(editor.TitleBox.Foreground, "#FFFFFF") && ColorIs(window.Background, "#666A6D"), "Gray theme renders white title and todo text on its actual desktop background", log);
                    TextBlock reminder = (TextBlock)Tagged<Button>(editor, active).Content;
                    Check(ColorIs(reminder.Foreground, "#FFD2BE") && reminder.Text.Contains("已逾期"), "Overdue reminder remains legible and distinct on a dark note", log);
                    TextBox entry = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); entry.Text = "正在输入的草稿";
                    TextBox hex = Tagged<TextBox>(panel, "custom-hex"); hex.Text = "#00";
                    Check(note.Color == "#666A6D" && Tagged<TextBlock>(panel, "color-error").Visibility == Visibility.Visible, "An incomplete color code shows validation without changing the note", log);
                    hex.Text = "#102030";
                    Check(note.Color == "#102030" && ColorIs(window.Background, "#102030") && Tagged<TextBlock>(panel, "color-error").Visibility == Visibility.Collapsed && entry.Text == "正在输入的草稿", "Valid custom color updates immediately without destroying a pending todo draft", log);
                    Tagged<Expander>(panel, "color-picker").IsExpanded = true; Layout(panel, 300, 1000);
                    Tagged<Slider>(panel, "rgb-0").Value = 48;
                    Check(note.Color == "#302030" && hex.Text == "#302030" && ColorIs(window.Background, "#302030"), "RGB picker updates the hex field and live desktop together", log);
                    Tagged<Slider>(panel, "background-transparency").Value = 65;
                    Check(Math.Abs(((SolidColorBrush)window.Background).Opacity - .35) < .001 && text.Opacity == 1, "Custom-color transparency affects only the background, not pending text", log);
                    // Read-only layout render; no clipboard, pointer or real application data involved.
                    Click(Tagged<Button>(panel, "theme-gray")); Tagged<Expander>(panel, "color-picker").IsExpanded = false;
                    hex.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, 0, hex, null) { RoutedEvent = UIElement.LostKeyboardFocusEvent });
                    RenderPanel(panel, Path.Combine(artifacts, "desktop-v010-appearance.png"));
                    Tagged<Expander>(panel, "color-picker").IsExpanded = true;
                    RenderPanel(panel, Path.Combine(artifacts, "desktop-v010-color-picker.png"));
                    Program.Render(root, 300, 340, Path.Combine(artifacts, "desktop-v010-gray.png"));
                    Click(Tagged<Button>(panel, "theme-dark")); Program.Render(root, 300, 340, Path.Combine(artifacts, "desktop-v010-dark.png"));
                    Click(Tagged<Button>(panel, "theme-paper")); Layout(root, 300, 340);
                    Check(note.Color == "cream" && !note.Dense && note.Transparency == 0 && text.Foreground.ToString() == Ui.Ink.ToString(), "Switching back to paper restores light colors and regular typography", log);
                    Click(Tagged<Button>(panel, "theme-green"));
                    Check(note.Color == "sage" && note.Transparency == 10 && note.TextSize == 14, "Green theme applies its complete preset", log);
                    hex.Text = "#252B32"; Click(Tagged<Button>(panel, "set-default-appearance"));
                    Check(store.Data.DefaultAppearance.Color == "#252B32" && other.Color == "cream", "Save-default action leaves all existing notes unchanged", log);
                    Note created = store.Add("todo");
                    Check(created.Color == "#252B32" && created.Transparency == 10, "A new checklist immediately uses the saved default", log);
                    hex.Text = "#666A6D";
                    Check(store.Data.DefaultAppearance.Color == "#252B32", "Editing the source note later does not silently rewrite the saved default", log);
                    Click(Tagged<Button>(panel, "apply-all-appearance"));
                    Check(other.Color == "cream" && Tagged<Button>(panel, "confirm-all-appearance").Content.ToString().Contains("张"), "Opening bulk-apply only presents an explicit target count without mutating notes", log);
                    Click(Tagged<Button>(panel, "cancel-all-appearance"));
                    Check(other.Color == "cream", "Cancelling bulk-apply preserves other note styles", log);
                    Click(Tagged<Button>(panel, "apply-all-appearance")); Click(Tagged<Button>(panel, "confirm-all-appearance"));
                    Check(other.Color == "#666A6D" && other.Body == "保留内容与提醒" && other.ReminderAt.HasValue && deleted.Color == "rose" && active.ReminderAt.HasValue, "Confirmed bulk styling preserves notes, reminders and the recycle bin", log);
                    Click(Tagged<Button>(panel, "clear-default-appearance"));
                    Check(store.Data.DefaultAppearance == null && store.Add("todo").Color == "sage" && other.Color == "#666A6D", "Clearing the new-note default does not reset existing notes", log);
                    hex.Text = "#102030";
                }
                using (AppearancePanel reopened = new AppearancePanel(note, store, delegate { }))
                {
                    Layout(reopened, 300, 1000);
                    Check(store.Data.RecentColors.Contains("#102030") && Tagged<Button>(reopened, "recent-#102030") != null, "Completed custom-color edits appear in recent colors when reopening the panel", log);
                    Click(Tagged<Button>(reopened, "theme-paper")); Click(Tagged<Button>(reopened, "recent-#102030"));
                    Check(note.Color == "#102030", "A recent color can be reapplied in one click", log);
                    note.Deleted = true; store.Touch(null, note);
                    Check(!reopened.IsEnabled, "Deleting a note disables its already-open appearance controls", log); note.Deleted = false;
                }
                store.Save(); Store saved = new Store(store.DirectoryPath); saved.Load();
                Check(saved.Data.Notes.Single(x => x.Id == note.Id).Color == "#102030" && saved.Data.RecentColors.Contains("#102030"), "UI color changes and recent colors survive saving and reopening the store", log);
                controller.Main.SelectNote(note); Layout((FrameworkElement)controller.Main.Content, 1120, 720);
                EditorPanel full = UiChecks.Find<EditorPanel>((FrameworkElement)controller.Main.Content).Single();
                Check(ColorIs(full.TitleBox.Foreground, "#FFFFFF"), "Main-window detail editor follows the same dark-note text colors", log);
                Program.Render((FrameworkElement)controller.Main.Content, 1120, 720, Path.Combine(artifacts, "desktop-v010-main.png"));
                active.ReminderPending = true;
                ReminderWindow popup = new ReminderWindow(controller) { Opacity = 0, ShowActivated = false };
                try
                {
                    popup.Refresh(); Layout((FrameworkElement)popup.Content, 430, 500);
                    TextBlock heading = UiChecks.Find<TextBlock>((FrameworkElement)popup.Content).Single(x => x.Text == active.Text);
                    Check(ColorIs(heading.Foreground, "#FFFFFF"), "Reminder popup cards also use readable text on custom dark backgrounds", log);
                    Check(UiChecks.Find<Button>((FrameworkElement)popup.Content).Where(x => object.Equals(x.Content, "标记完成")).All(x => ColorIs(x.Foreground, "#FFFFFF")), "Primary reminder actions retain white text on their own green surface", log);
                    Program.Render((FrameworkElement)popup.Content, 430, 500, Path.Combine(artifacts, "desktop-v010-reminder.png"));
                }
                finally { active.ReminderPending = false; popup.Hide(); }
                return string.Join("\r\n", log);
            }
            finally { window.Close(); store.Data.DefaultAppearance = oldDefault; store.Data.RecentColors = oldRecent; store.Touch(null, null); }
        }
    }
}
