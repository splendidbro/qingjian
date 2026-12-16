using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class CombinationChecks
    {
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { if (root is Window) root = (DependencyObject)((Window)root).Content; return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Combination: " + text); log.Add("PASS: " + text); }
        static void Select(CombinationWindow w, Note note) { ListBox list = Tagged<ListBox>(w, "combination-list"); list.SelectedItem = list.Items.Cast<ListBoxItem>().Single(x => x.Tag == note); w.UpdateLayout(); }
        static void Click(CombinationWindow w, string tag) { Tagged<Button>(w, tag).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        internal static CombinationWindow Invisible(Controller c) { return new CombinationWindow(c) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false, IsHitTestVisible = false }; }
        public static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Action<bool, string> check = delegate(bool value, string text) { Check(value, text, log); }; Store store = new Store(Path.Combine(artifacts, "combination-data")); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false; c.CombinationFactory = Invisible;
            MainWindow main = new MainWindow(c); c.Main = main;
            Note a = store.Add("note"); a.Title = "研究记录"; a.Body = "记录想法，整理今天的发现。";
            Note b = store.Add("todo"); b.Title = "本周计划"; b.Todos.Add(new Todo { Text = "整理实验数据" });
            Note d = store.Add("todo"); d.Title = "旅行清单"; d.Todos.Add(new Todo { Text = "确认车票和行程" });
            try
            {
                main.SelectNote(a); Program.Render((FrameworkElement)main.Content, 1120, 720, Path.Combine(artifacts, "combination-main-sync.png")); c.ShowCombination(false); CombinationWindow w = c.Combination;
                c.ShowCombination(false); check(ReferenceEquals(w, c.Combination) && c.DesktopWindowCount == 1, "Repeated open reuses one combination window");
                Select(w, a); Tagged<TextBox>(w.Editor, "note-body").Text = "组合窗口即时修改";
                check(a.Body == "组合窗口即时修改" && Tagged<TextBox>(main, "note-body").Text == a.Body, "Combination and main editor edit the same note object");
                Select(w, b); TextBox draft = UiChecks.Find<TextBox>(w.Editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); draft.Text = "尚未提交的条目"; draft.Select(2, 3);
                Select(w, d); Select(w, b);
                check(draft.Text == "尚未提交的条目" && draft.SelectionStart == 2 && draft.SelectionLength == 3 && b.Todos.Count == 1, "Switching notes preserves unsubmitted checklist draft and selection without creating tasks");
                Tagged<ComboBox>(w, "combination-filter").SelectedIndex = 2;
                check(Tagged<ListBox>(w, "combination-list").Items.Count == 2, "Type filter includes only checklist notes");
                Tagged<TextBox>(w, "combination-search").Text = "车票";
                check(w.Editor.Current == d && Tagged<ListBox>(w, "combination-list").Items.Count == 1, "Search matches checklist item content and selects the result");
                Tagged<TextBox>(w, "combination-search").Text = "没有这个词";
                check(w.Editor.Current == null, "No-result search clears editor without deleting notes");
                Tagged<TextBox>(w, "combination-search").Clear(); Select(w, b);
                c.HideDesktop(); check(!w.IsVisible && c.DesktopHidden && store.Data.Combination.Open, "Temporary hide keeps combination enabled and editor alive");
                c.RestoreDesktop(); check(w.IsVisible && !c.DesktopHidden && draft.Text == "尚未提交的条目", "Desktop restore retains the active checklist draft");
                Click(w, "combination-pin"); check(!w.Topmost && !store.Data.Combination.Pinned, "Pin control persists its independent combination state");
                w.Left = 120; w.Top = 90; w.Width = 820; w.Height = 560; w.UpdateLayout(); w.CaptureGeometry(); store.Save();
                Store reload = new Store(store.DirectoryPath); reload.Load();
                check(reload.Data.Combination.Open && reload.Data.Combination.Width == 820 && reload.Data.Combination.SelectedId == b.Id && !reload.Data.Combination.Pinned, "Active note geometry filter and pin survive disk reload");
                Program.Render((FrameworkElement)w.Content, 820, 560, Path.Combine(artifacts, "combination-checklist.png"));
                Click(w, "combination-new-note"); Note created = w.Editor.Current;
                check(created.Kind == "note" && !created.Floating && store.Data.Notes.Count == 4, "New note joins the combination without creating a separate desktop window");
                created.Title = "新的研究想法"; created.Body = "按主题切换便签，保留每一张的内容。"; store.Touch(null, created); w.Refresh();
                w.Width = 760; w.Height = 540; w.UpdateLayout();
                Program.Render((FrameworkElement)w.Content, 760, 540, Path.Combine(artifacts, "combination-notes.png"));
                w.Width = 640; w.Height = 360; w.UpdateLayout();
                Program.Render((FrameworkElement)w.Content, 640, 360, Path.Combine(artifacts, "combination-small.png"));
                created.Deleted = true; store.Touch(null, created); w.Refresh();
                check(w.Editor.Current != created && !Tagged<ListBox>(w, "combination-list").Items.Cast<ListBoxItem>().Any(x => x.Tag == created), "External recycling removes current note and selects a surviving note");
                foreach (Note note in store.Data.Notes) note.Deleted = true; store.Touch(null, null); w.Refresh();
                check(w.Editor.Current == null && Tagged<ListBox>(w, "combination-list").Items.Count == 0, "Recycling all notes leaves a usable empty combination");
                Click(w, "combination-new-todo"); check(w.Editor.Current.Kind == "todo", "Empty combination can create and select a new checklist");
                w.Close(); check(c.Combination == null && !store.Data.Combination.Open && c.DesktopWindowCount == 0, "User close disables startup restore without deleting notes");
                c.ShowCombination(false); store.Save(); c.Dispose();
                check(c.Combination == null && store.Data.Combination.Open, "Application disposal closes owned window while preserving startup restore intent");
                Controller next = new Controller(new Store(store.DirectoryPath), new FixtureShortcutStartup());
                next.Store.Load(); next.CombinationFactory = Invisible;
                try { next.ShowCombination(false); check(next.Combination.Editor.Current.Id == next.Store.Data.Combination.SelectedId, "Fresh controller restores the saved selected note"); }
                finally { next.Dispose(); }
            }
            catch (Exception ex) { throw new Exception("Combination after " + (log.Count == 0 ? "setup" : log.Last()), ex); }
            finally { c.Dispose(); c.Exiting = true; main.Close(); }
            return string.Join("\r\n", log);
        }
    }
}
