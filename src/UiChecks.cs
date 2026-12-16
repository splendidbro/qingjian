using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    // Runs only with --render, against a separate fixture data directory.
    internal static class UiChecks
    {
        internal static IEnumerable<T> Find<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent is T) yield return (T)parent;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                foreach (T match in Find<T>(VisualTreeHelper.GetChild(parent, i))) yield return match;
        }
        static void Layout(FrameworkElement view) { view.Measure(new Size(1120, 720)); view.Arrange(new Rect(0, 0, 1120, 720)); view.UpdateLayout(); }
        static void Check(bool result, string label, List<string> log) { if (!result) throw new Exception("UI check failed: " + label); log.Add("PASS: " + label); }
        public static string Run(MainWindow main, StickyWindow sticky, Controller controller)
        {
            List<string> log = new List<string>();
            FrameworkElement root = (FrameworkElement)main.Content;
            EditorPanel compact = Find<EditorPanel>((FrameworkElement)sticky.Content).Single();
            Note shared = compact.Current;
            TextBox compactTitle = compact.TitleBox;
            compactTitle.Text = "跨窗口同步验证";
            EditorPanel full = Find<EditorPanel>(root).Single();
            Check(full.TitleBox.Text == compactTitle.Text && shared.Title == compactTitle.Text, "Desktop edits synchronize to main editor", log);
            using (AppearancePanel panel = new AppearancePanel(shared, controller.Store, delegate { }))
            { Layout(panel); Find<Slider>(panel).Single(x => object.Equals(x.Tag, "background-transparency")).Value = 65; }
            Check(shared.Transparency == 65 && !Find<Slider>(full).Any() && !Find<Slider>(compact).Any(), "Both editors keep background settings in the immediate appearance panel", log);
            Check(Math.Abs(((SolidColorBrush)sticky.Background).Opacity - 0.35) < 0.001 && sticky.Opacity == 1, "Only the desktop background fades while text remains opaque", log);
            TextBox entry = Find<TextBox>(full).First(t => (string)t.ToolTip == "输入待办，按 Enter 添加");
            entry.Text = "新增事项测试";
            int before = shared.Todos.Count;
            Find<Button>(full).First(b => object.Equals(b.Content, "＋")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Layout(root);
            Check(shared.Todos.Count == before + 1 && shared.Todos.Last().Text == "新增事项测试", "Add task button mutates shared checklist", log);
            Find<CheckBox>(Find<Grid>(full).Single(g => g.Tag == shared.Todos.Last())).Single().IsChecked = true;
            Check(shared.Todos.Last().Done, "Checkbox marks task complete", log);
            main.NewNote("note"); Layout(root);
            full = Find<EditorPanel>(root).Single(); Note created = full.Current;
            full.TitleBox.Text = "输入验证";
            Find<TextBox>(full).First(t => object.Equals(t.Tag, "note-body")).Text = "第一行\n第二行";
            Check(created.Title == "输入验证" && created.Body == "第一行\n第二行", "New note title and multiline body save from editor", log);
            controller.Store.Save(); Store reload = new Store(controller.Store.DirectoryPath); reload.Load();
            Check(reload.Data.Notes.Any(n => n.Id == created.Id && n.Body == created.Body), "Editor changes survive store reload", log);
            TextBox search = Find<TextBox>(root).Single(t => object.Equals(t.Tag, "main-search"));
            search.Text = "第二行";
            Check(Find<ListBox>(root).Single().Items.Count == 1 && full.Current.Id == created.Id, "Search matches body text", log);
            search.Clear();
            full.CreateEditorMenu().Items.OfType<MenuItem>().Single(x => object.Equals(x.Tag, "editor-trash")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(created.Deleted, "Recycle action preserves note as deleted", log);
            main.SelectNote(created); Layout(root);
            Find<Button>(root).First(b => object.Equals(b.Content, "恢复便签")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!created.Deleted && created.Body == "第一行\n第二行", "Restore action preserves content", log);
            controller.Store.Save();
            return string.Join("\r\n", log);
        }
    }
}
