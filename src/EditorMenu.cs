using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        ContextMenu editorMenu;
        RemovedTodo lastRemoval;
        int previousRemovalCount;
        DateTime undoUntil;
        void RequestTrashChange() { Action<Note> handler = TrashRequested; if (handler != null && note != null) handler(note); }
        internal ContextMenu CreateEditorMenu()
        {
            CloseEditorMenu(); Note selected = note;
            ContextMenu menu = editorMenu = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom };
            if (selected == null) return menu;
            if (!selected.Deleted)
            {
                if (!compact)
                {
                    MenuItem find = new MenuItem { Header = "在当前便签中查找…", InputGestureText = "Ctrl+Shift+F", Tag = "editor-find" };
                    find.Click += delegate { if (note == selected) OpenFindBar(); };
                    menu.Items.Add(find);
                }
                MenuItem insertImage = new MenuItem { Header = "插入图片…", Tag = "editor-insert-image", ToolTip = "也可直接按 Ctrl + V 粘贴剪贴板截图" };
                insertImage.Click += delegate { if (note == selected) InsertImageFromDialog(); };
                menu.Items.Add(insertImage);
                MenuItem listPin = new MenuItem { Header = selected.ListPinned ? "取消列表置顶" : "在列表中置顶", Tag = "editor-list-pin", IsCheckable = true, IsChecked = selected.ListPinned };
                listPin.Click += delegate { if (note == selected) { selected.ListPinned = !selected.ListPinned; store.Touch(this, selected); } };
                menu.Items.Add(listPin);
                MenuItem copyAll = new MenuItem { Header = "复制全文", Tag = "editor-copy" };
                copyAll.Click += delegate { if (note == selected) CopyNoteText(); };
                menu.Items.Add(copyAll);
                MenuItem categoryMenu = new MenuItem { Header = "归类到", Tag = "editor-category" };
                MenuItem noneCat = new MenuItem { Header = "未分类", IsCheckable = true, IsChecked = string.IsNullOrEmpty(selected.CategoryId) };
                noneCat.Click += delegate { if (note == selected) store.SetNoteCategory(selected, ""); };
                categoryMenu.Items.Add(noneCat);
                if (store.Data.Categories != null && store.Data.Categories.Count > 0)
                {
                    categoryMenu.Items.Add(new Separator());
                    foreach (NoteCategory cat in store.Data.Categories)
                    {
                        NoteCategory targetCat = cat;
                        MenuItem catItem = new MenuItem { Header = targetCat.Name, IsCheckable = true, IsChecked = selected.CategoryId == targetCat.Id };
                        catItem.Click += delegate { if (note == selected) store.SetNoteCategory(selected, targetCat.Id); };
                        categoryMenu.Items.Add(catItem);
                    }
                }
                menu.Items.Add(categoryMenu);
                menu.Items.Add(new Separator());
            }
            if (selected.Kind == "todo" && !selected.Deleted)
            {
                int doneCount = selected.Todos.Count(t => t.Done);
                MenuItem clearDone = new MenuItem { Header = "清空已完成待办（" + doneCount + "）", Tag = "editor-clear-done", IsEnabled = doneCount > 0 };
                clearDone.Click += delegate { if (note == selected) ClearCompletedTodos(); };
                menu.Items.Add(clearDone);
                MenuItem recover = new MenuItem { Header = "恢复最近删除的待办（" + selected.RemovedTodos.Count + "）", Tag = "editor-recover", IsEnabled = selected.RemovedTodos.Count > 0 && selected.Todos.Count < 10000, ToolTip = "逐次恢复最近删除的事项，保留原内容、位置和提醒；最多 20 项。" };
                recover.Click += delegate { if (note == selected) UndoRecentTodo(); }; menu.Items.Add(recover); menu.Items.Add(new Separator());
            }
            MenuItem trash = new MenuItem { Header = selected.Deleted ? "恢复便签" : "移到回收站", Tag = "editor-trash" };
            trash.Click += delegate { if (note == selected) RequestTrashChange(); }; menu.Items.Add(trash); return menu;
        }
        void ShowEditorMenu() { ContextMenu menu = CreateEditorMenu(); menu.IsOpen = true; }
        void CloseEditorMenu() { if (editorMenu != null) { editorMenu.IsOpen = false; editorMenu = null; } }
        void UndoRecentTodo()
        {
            Todo restored = Checklist.UndoRemove(note); if (restored == null) return;
            store.Touch(this, note);
            TodoRow view; if (rowViews.TryGetValue(restored, out view)) { view.Text.BringIntoView(); view.Text.Focus(); }
        }
        void ResetUndoNotice()
        {
            previousRemovalCount = note == null ? 0 : note.RemovedTodos.Count;
            lastRemoval = previousRemovalCount == 0 ? null : note.RemovedTodos[previousRemovalCount - 1]; undoUntil = DateTime.MinValue;
        }
        internal void UpdateUndoNotice(DateTime now)
        {
            if (note == null) return;
            int count = note.RemovedTodos.Count; RemovedTodo last = count == 0 ? null : note.RemovedTodos[count - 1];
            if (last != lastRemoval && last != null && count >= previousRemovalCount) undoUntil = now.AddSeconds(15);
            lastRemoval = last; previousRemovalCount = count;
            undoDelete.Visibility = note.Kind == "todo" && count > 0 && (compact || !note.Deleted && now < undoUntil) ? Visibility.Visible : Visibility.Collapsed;
            undoDelete.IsEnabled = !note.Deleted && note.Todos.Count < 10000;
            undoDelete.Content = compact ? "撤销删除 · " + count + " 项可恢复" : "已删除事项 · 撤销";
            undoDelete.ToolTip = count == 0 ? "" : "恢复最近删除的事项及原提醒：" + last.Item.Text + "\n每张清单保留最近 20 次删除，重启后仍可恢复。";
        }
    }
}
