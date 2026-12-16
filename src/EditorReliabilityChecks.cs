using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class EditorReliabilityChecks
    {
        static void Check(bool value, string label, List<string> log) { if (!value) throw new Exception("Editor reliability: " + label); log.Add("PASS: " + label); }
        static void Layout(FrameworkElement root) { root.Measure(new Size(1120, 720)); root.Arrange(new Rect(0, 0, 1120, 720)); root.UpdateLayout(); }
        static TextBox Body(EditorPanel editor) { return UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.Tag, "note-body")); }
        static TextBox Entry(EditorPanel editor) { return UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); }
        static void Append(TextBox field, string text) { field.Select(field.Text.Length, 0); field.SelectedText = text; }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        public static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "editor-reliability-data")); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            MainWindow main = new MainWindow(c); c.Main = main; FrameworkElement root = (FrameworkElement)main.Content;
            Note a = store.Add("note"), b = store.Add("note"); a.Title = "便签 A"; a.Body = "正文 A"; b.Title = "便签 B"; b.Body = "正文 B";
            main.SelectNote(a); Layout(root); EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single(); TextBox body = Body(editor), title = editor.TitleBox;
            StickyWindow sticky = new StickyWindow(c, a) { PreserveOnClose = true }; FrameworkElement compactRoot = (FrameworkElement)sticky.Content; Layout(compactRoot);
            EditorPanel compact = UiChecks.Find<EditorPanel>(compactRoot).Single();
            try
            {
                Append(body, "：本次编辑"); string edited = a.Body;
                Check(body.CanUndo && Body(compact).Text == edited, "User text edits retain undo while synchronizing to the other editor", log);
                body.Undo(); Check(a.Body == "正文 A", "Undo within the current note still edits that note correctly", log);
                body.Redo(); Check(a.Body == edited, "Redo within the current note restores the local edit", log);
                store.Touch(null, a);
                Check(body.CanUndo, "Unrelated refreshes with unchanged text retain the current note's undo history", log);
                Append(title, "：标题编辑"); string editedTitle = a.Title;
                main.SelectNote(b); Layout(root);
                Check(!body.CanUndo && !body.CanRedo && !title.CanUndo && !title.CanRedo, "Switching notes clears both title and body undo and redo histories", log);
                body.Undo(); body.Redo(); title.Undo(); title.Redo();
                Check(b.Body == "正文 B" && b.Title == "便签 B" && a.Body == edited && a.Title == editedTitle, "Undo and redo after navigation cannot copy another note's content into the current note", log);
                store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load();
                Check(loaded.Data.Notes.Single(n => n.Id == b.Id).Body == "正文 B" && loaded.Data.Notes.Single(n => n.Id == b.Id).Title == "便签 B", "Saved and reloaded content remains isolated after cross-note undo attempts", log);
                Append(body, " B 的本地编辑"); body.Undo();
                Check(b.Body == "正文 B" && body.CanRedo, "The next note can create its own independent undo and redo history", log);
                main.SelectNote(a); main.SelectNote(b); Layout(root); body.Redo();
                Check(!body.CanRedo && b.Body == "正文 B", "Returning to a note does not resurrect redo actions from an earlier binding", log);

                main.SelectNote(a); Layout(root); Append(body, "：另一处编辑");
                Append(Body(compact), "：桌面更新"); string remote = a.Body;
                Check(body.Text == remote && !body.CanUndo && !body.CanRedo, "Remote body updates establish a fresh undo baseline in the receiving editor", log);
                body.Undo(); Check(a.Body == remote, "Undo in a receiving editor cannot erase an externally synchronized body change", log);
                Append(compact.TitleBox, "：桌面标题更新"); string remoteTitle = a.Title; title.Undo();
                Check(a.Title == remoteTitle && !title.CanUndo, "Receiving title updates also clears stale undo actions", log);
                Append(Body(compact), "：桌面可撤销"); Body(compact).Undo();
                Check(a.Body == remote, "The originating desktop editor keeps undo for its own text edit", log);

                main.SelectNote(a); Append(body, "：相同文字测试"); b.Body = a.Body; b.Title = a.Title;
                main.SelectNote(b); Layout(root); string same = b.Body; body.Undo(); title.Undo();
                Check(b.Body == same && b.Title == a.Title && !body.CanUndo && !title.CanUndo, "History resets even when the two notes have identical bound text", log);
                main.SelectNote(a); Append(body, "：离开前编辑"); editor.Bind(null); editor.Bind(b); body.Undo();
                Check(b.Body == same && !body.CanUndo, "A temporary empty selection cannot leak the previous note's undo history", log);

                Note listA = store.Add("todo"), listB = store.Add("todo"); listA.Title = "草稿清单 A"; listB.Title = "草稿清单 B";
                main.SelectNote(listA); Layout(root); TextBox entry = Entry(editor); entry.Text = "  尚未提交的中文草稿\n第二段  "; entry.Select(3, 5); string draftA = entry.Text;
                main.SelectNote(listB); Layout(root);
                Check(entry.Text.Length == 0 && !entry.CanUndo && !entry.CanRedo && listA.Todos.Count == 0, "A new checklist begins with an empty independent add field without committing the previous draft", log);
                entry.Text = "清单 B 的草稿"; entry.Select(2, 3);
                main.SelectNote(listA); Layout(root);
                Check(entry.Text == draftA && entry.SelectionStart == 3 && entry.SelectionLength == 5, "Returning to a checklist restores its complete multiline draft and selection", log);
                entry.Undo(); entry.Redo();
                Check(entry.Text == draftA && !entry.CanUndo && !entry.CanRedo, "Restored drafts cannot undo or redo into another checklist's text", log);
                main.SelectNote(listB); Layout(root);
                Check(entry.Text == "清单 B 的草稿" && entry.SelectionStart == 2 && entry.SelectionLength == 3, "Each checklist keeps its own add-field draft and selection", log);
                main.SelectNote(a); main.SelectNote(listA); Layout(root);
                Check(entry.Text == draftA, "Visiting a text note preserves the checklist's draft", log);
                editor.Bind(null); editor.Bind(listA); Layout(root);
                Check(entry.Text == draftA, "Clearing and restoring selection also restores the same checklist draft", log);
                Append(entry, "补充"); string addedDraft = entry.Text; store.Touch(null, listA); entry.Undo();
                Check(entry.Text == draftA && addedDraft != draftA, "A local draft remains undoable after unrelated source refreshes", log);
                main.SelectNote(listB); main.SelectNote(listA); Layout(root);
                Click(UiChecks.Find<Button>(editor).Single(x => object.Equals(x.Content, "＋")));
                Check(entry.Text == "" && listA.Todos.Count == 1 && listA.Todos[0].Text == draftA.Trim(), "Submitting a restored draft creates exactly one task and clears the input", log);
                main.SelectNote(listB); main.SelectNote(listA); Layout(root);
                Check(entry.Text.Length == 0 && listA.Todos.Count == 1, "A submitted draft does not reappear or create duplicate tasks on later navigation", log);
                entry.Text = "手动清空前的草稿"; main.SelectNote(listB); main.SelectNote(listA); entry.Clear(); main.SelectNote(listB); main.SelectNote(listA);
                Check(entry.Text.Length == 0, "Manually clearing a restored draft removes its saved session copy", log);
                entry.Text = "筛选后还应保留";
                TextBox search = UiChecks.Find<TextBox>(root).Single(x => object.Equals(x.Tag, "main-search")); search.Text = "没有匹配的清单"; main.SelectNote(listA); Layout(root);
                Check(entry.Text == "筛选后还应保留", "Drafts survive search results temporarily removing the current checklist", log);
                listA.Deleted = true; store.Touch(null, listA); main.SelectNote(listB); listA.Deleted = false; store.Touch(null, listA); main.SelectNote(listA); Layout(root);
                Check(entry.Text == "筛选后还应保留" && listA.Todos.Count == 1, "Recycling and restoring a checklist preserves its session draft without submitting it", log);
                using (EditorPanel other = new EditorPanel(store, c, false))
                {
                    other.Bind(listA); Layout(other);
                    Check(Entry(other).Text.Length == 0 && entry.Text == "筛选后还应保留", "Independent editor windows keep separate unsubmitted drafts", log);
                }
                store.Save(); loaded = new Store(store.DirectoryPath); loaded.Load();
                Check(loaded.Data.Notes.Single(n => n.Id == listA.Id).Todos.Count == 1 && !loaded.Data.Notes.Any(n => n.Body.Contains("筛选后还应保留")), "Session drafts do not silently become stored note content or checklist items", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "checklist-session-draft.png"));
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; sticky.Close(); main.Close(); c.Dispose(); }
        }
    }
}
