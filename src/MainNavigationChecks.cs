using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal static class MainNavigationChecks
    {
        static void Click<T>(T element, RoutedEvent routedEvent) where T : FrameworkElement
        { element.RaiseEvent(new RoutedEventArgs(routedEvent)); }

        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement
        { return UiChecks.Find<T>(root).Single(control => object.Equals(control.Tag, tag)); }

        static void Menu(ContextMenu menu, string caption)
        { Click(menu.Items.OfType<MenuItem>().Single(item => object.Equals(item.Header, caption)), MenuItem.ClickEvent); }

        static void Select(ListBox list, Note note)
        { list.SelectedItem = list.Items.OfType<ListBoxItem>().Single(item => ReferenceEquals(item.Tag, note)); }

        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>();
            Action<bool, string> check = delegate(bool passed, string label)
            { if (!passed) throw new Exception("Main navigation: " + label); log.Add("PASS: " + label); };
            Store store = new Store(Path.Combine(artifacts, "navigation-data")); store.Load();
            Note first = store.Add("note"); first.Title = "会议记录"; first.Body = "和团队讨论交接安排。";
            Note second = store.Add("note"); second.Title = "周会纪要"; second.Body = "整理本周进展，补齐实验记录和下周计划。";
            Note todo = store.Add("todo"); todo.Title = "实验清单"; todo.Todos.Add(new Todo { Text = "准备实验材料", DueDate = DateTime.Today });
            Note recycled = store.Add("note"); recycled.Title = "旧方案"; recycled.Deleted = true;
            Note another = store.Add("note"); another.Title = "旧草稿"; another.Deleted = true;
            Controller controller = new Controller(store, new FixtureShortcutStartup());
            MainWindow main = new MainWindow(controller); controller.Main = main;
            FrameworkElement root = (FrameworkElement)main.Content;
            try
            {
                root.Measure(new Size(900, 540)); root.Arrange(new Rect(0, 0, 900, 540)); root.UpdateLayout();
                ListBox list = Tagged<ListBox>(root, "main-note-list");
                TextBox search = Tagged<TextBox>(root, "main-search");
                EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                Button notes = Tagged<Button>(root, "文字便签"), todos = Tagged<Button>(root, "待办清单"), trash = Tagged<Button>(root, "回收站");
                Click(notes, Button.ClickEvent); Select(list, first);
                Click(todos, Button.ClickEvent);
                check(editor.Current == todo, "Switching category shows the appropriate note list");
                Click(notes, Button.ClickEvent);
                check(editor.Current == first, "Returning to a category restores the explicitly selected note");
                search.Text = "实验清单";
                check(list.Items.Count == 0 && Tagged<Button>(root, "main-search-all").Visibility == Visibility.Visible && ((string)search.ToolTip).Contains("文字便签"), "An empty filtered search exposes its scope and the search-all action");
                Program.Render(root, 900, 540, Path.Combine(artifacts, "main-search-scope.png"));
                Click(Tagged<Button>(root, "main-search-all"), Button.ClickEvent);
                check(editor.Current == todo && search.Text == "实验清单", "Searching all notes keeps the query and returns matches from another category");
                search.Clear(); Click(notes, Button.ClickEvent);
                check(editor.Current == first, "Temporary search selection leaves the category selection intact");

                Click(trash, Button.ClickEvent);
                check(list.Items.Count == 2 && list.Items.OfType<ListBoxItem>().All(row => row.ContextMenu.Items.OfType<MenuItem>().Count() == 2), "Every trash row provides Restore and Delete actions");
                Select(list, another);
                ContextMenu selectedRowMenu = ((ListBoxItem)list.SelectedItem).ContextMenu;
                int confirmationCount = 0;
                main.ConfirmTrashDeletion = delegate { confirmationCount++; return false; };
                Menu(selectedRowMenu, "删除…");
                check(confirmationCount == 1 && another.Deleted && store.Data.Notes.Contains(another), "Cancelling a row's delete confirmation retains the note");
                Menu(selectedRowMenu, "恢复");
                check(!another.Deleted && recycled.Deleted && list.Items.Count == 1, "Row restore affects only the note bound to that row");
                Menu(selectedRowMenu, "删除…");
                check(confirmationCount == 1 && store.Data.Notes.Contains(another), "A stale trash row menu cannot delete a restored note");

                main.ConfirmTrashDeletion = delegate { confirmationCount++; return true; };
                Menu(((ListBoxItem)list.Items[0]).ContextMenu, "删除…");
                check(!store.Data.Notes.Contains(recycled) && !Store.Read(store.FilePath).Notes.Any(note => note.Id == recycled.Id), "Confirmed row deletion reaches the saved document");
                recycled = store.Add("note"); recycled.Title = "测试恢复"; recycled.Deleted = true;
                Menu(trash.ContextMenu, "恢复全部");
                check(!recycled.Deleted && list.Items.Count == 0, "Sidebar restore restores all recycled entries");

                recycled.Deleted = true; another.Deleted = true;
                search.Text = "测试恢复";
                check(list.Items.Count == 1, "Trash search can hide some recycled entries");
                Menu(trash.ContextMenu, "清空回收站…");
                check(!store.Data.Notes.Any(note => note.Deleted) && !store.Data.Notes.Contains(another) && store.Data.Notes.Contains(first), "Emptying trash covers hidden matches while leaving active notes intact");
                search.Clear();
                Program.Render(root, 900, 540, Path.Combine(artifacts, "main-trash-empty.png"));
            }
            finally { controller.Exiting = true; main.Close(); controller.Dispose(); }
            return string.Join("\r\n", log);
        }
    }
}
