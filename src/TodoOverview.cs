using System;
using System.Collections.Generic;
using System.Linq;

namespace Qingjian
{
    public sealed class TodoEntry
    {
        public readonly Note Note;
        public readonly Todo Item;
        public TodoEntry(Note note, Todo item) { Note = note; Item = item; }
    }
    public static class TodoOverview
    {
        public static List<TodoEntry> Search(Document document, string query)
        {
            string text = (query ?? "").Trim();
            return document.Notes.Where(n => !n.Deleted && n.Kind == "todo")
                .SelectMany(n => n.Todos.Select(t => new TodoEntry(n, t)))
                .Where(e => text.Length == 0 || PinyinSearch.Contains(e.Note.DisplayTitle, text) || PinyinSearch.Contains(e.Item.Text, text)).ToList();
        }
        public static bool Matches(TodoEntry entry, string group, DateTime now)
        {
            Todo item = entry.Item;
            if (entry.Note.Deleted || entry.Note.Kind != "todo") return false;
            if (group == "done") return item.Done;
            if (item.Done) return false;
            if (group == "all") return true;
            if (group == "undated") return !item.DueDate.HasValue;
            if (!item.DueDate.HasValue) return false;
            int days = (item.DueDate.Value.Date - now.Date).Days;
            return group == "today" ? days == 0 : group == "overdue" ? days < 0 : group == "upcoming" && days > 0 && days <= 7;
        }
        public static List<TodoEntry> Select(IEnumerable<TodoEntry> entries, string group, DateTime now)
        {
            IEnumerable<TodoEntry> visible = entries.Where(e => Matches(e, group, now));
            // Stable ordering preserves the original checklist order for equal dates.
            return group == "done" ? visible.OrderByDescending(e => e.Item.CompletedAt ?? DateTime.MinValue).ToList()
                : visible.OrderBy(e => !e.Item.DueDate.HasValue).ThenBy(e => e.Item.DueDate).ToList();
        }
        public static bool CanEdit(Document document, TodoEntry entry)
        { return entry != null && document.Notes.Contains(entry.Note) && Checklist.CanEdit(entry.Note, entry.Item); }
        public static bool SetDone(Document document, TodoEntry entry, bool done, DateTime now)
        {
            if (!CanEdit(document, entry) || entry.Item.Done == done) return false;
            entry.Item.SetDone(done, now); return true;
        }
        public static bool SetDate(Document document, TodoEntry entry, DateTime? date)
        { return CanEdit(document, entry) && TodoDates.Set(entry.Note, entry.Item, date); }
    }
}
