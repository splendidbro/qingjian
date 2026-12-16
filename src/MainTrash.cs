using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    public sealed partial class MainWindow
    {
        internal Func<string, bool> ConfirmTrashDeletion;

        ContextMenu CreateTrashMenu(Note note)
        {
            ContextMenu menu = new ContextMenu { FontFamily = FontFamily, FontSize = 14 };
            if (note == null)
            {
                AddMenu(menu, "恢复全部", delegate { RestoreTrash(null); });
                menu.Items.Add(new Separator());
                AddMenu(menu, "清空回收站…", delegate { DeleteTrash(null); });
                menu.Opened += delegate
                {
                    bool any = store.Data.Notes.Any(entry => entry.Deleted);
                    foreach (MenuItem item in menu.Items.OfType<MenuItem>()) item.IsEnabled = any;
                };
            }
            else
            {
                AddMenu(menu, "恢复", delegate { RestoreTrash(note); });
                AddMenu(menu, "删除…", delegate { DeleteTrash(note); });
            }
            return menu;
        }

        List<Note> TrashTargets(Note note)
        {
            return store.Data.Notes.Where(entry => entry.Deleted && (note == null || ReferenceEquals(entry, note))).ToList();
        }

        void RestoreTrash(Note note)
        {
            List<Note> targets = TrashTargets(note);
            if (targets.Count == 0) return;
            foreach (Note entry in targets) SetRecycled(entry, false);
            store.Touch(this, null);
            RefreshList();
        }

        void DeleteTrash(Note note)
        {
            List<Note> targets = TrashTargets(note);
            if (targets.Count == 0) return;
            string heading = note == null
                ? "清空回收站中的全部 " + targets.Count + " 张便签？"
                : "永久删除「" + note.DisplayTitle + "」？";
            string detail = "删除后无法从回收站恢复。";
            string prompt = heading + "\n" + detail;
            bool confirmed = ConfirmTrashDeletion == null
                ? FluentDialog.Confirm(this, "确认删除", heading, detail, note == null ? "清空回收站" : "永久删除", true, "取消", "trash")
                : ConfirmTrashDeletion(prompt);
            if (!confirmed) return;
            try { store.PurgeTrash(targets, this); }
            catch (Exception ex)
            {
                FluentDialog.Notify(this, "删除失败", "删除未保存", ex.Message, true);
                return;
            }
            RefreshList();
            Saved(null);
        }

        void SetRecycled(Note note, bool deleted)
        {
            note.Deleted = deleted;
            note.ReminderPending = false;
            foreach (Todo item in note.Todos) item.ReminderPending = false;
            if (deleted) controller.CloseSticky(note, true);
            note.Updated = DateTime.Now;
        }
    }
}
