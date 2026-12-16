using System;
using System.Linq;
using System.Runtime.Serialization;

namespace Qingjian
{
    [DataContract]
    public sealed class RemovedTodo
    {
        [DataMember] public Todo Item;
        [DataMember] public int Index;
        [DataMember] public string PreviousId;
        [DataMember] public string NextId;
        [DataMember] public DateTime RemovedAt;
    }

    public static class Checklist
    {
        public const int UndoLimit = 20;
        public static string[] PasteLines(string text)
        { return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(); }
        public static Todo[] InsertItems(Note n, Todo after, string[] texts)
        {
            if (n == null || n.Deleted || n.Kind != "todo" || texts == null || texts.Length == 0 || n.Todos.Count + texts.Length > 10000 || texts.Any(x => x == null || x.Length > 2000) || after != null && !CanEdit(n, after)) return new Todo[0];
            Todo[] added = texts.Select(x => new Todo { Text = x }).ToArray();
            int at = after == null ? n.Todos.Count : n.Todos.IndexOf(after) + 1;
            n.Todos.InsertRange(at, added); return added;
        }
        public static bool CanEdit(Note n, Todo item)
        { return n != null && !n.Deleted && n.Kind == "todo" && item != null && n.Todos.Contains(item); }
        public static bool Remove(Note n, Todo item)
        {
            if (!CanEdit(n, item)) return false;
            int index = n.Todos.IndexOf(item);
            n.RemovedTodos.Add(new RemovedTodo { Item = item, Index = index, PreviousId = index > 0 ? n.Todos[index - 1].Id : null, NextId = index + 1 < n.Todos.Count ? n.Todos[index + 1].Id : null, RemovedAt = DateTime.Now });
            item.ReminderPending = false; n.Todos.RemoveAt(index);
            while (n.RemovedTodos.Count > UndoLimit) n.RemovedTodos.RemoveAt(0);
            return true;
        }
        public static Todo UndoRemove(Note n)
        {
            if (n == null || n.Deleted || n.Kind != "todo" || n.RemovedTodos.Count == 0 || n.Todos.Count >= 10000) return null;
            RemovedTodo undo = n.RemovedTodos[n.RemovedTodos.Count - 1];
            if (n.Todos.Any(t => t.Id == undo.Item.Id)) return null;
            int next = n.Todos.FindIndex(t => t.Id == undo.NextId), previous = n.Todos.FindIndex(t => t.Id == undo.PreviousId);
            int index = next >= 0 ? next : previous >= 0 ? previous + 1 : Math.Min(undo.Index, n.Todos.Count);
            undo.Item.ReminderPending = false; n.Todos.Insert(index, undo.Item); n.RemovedTodos.RemoveAt(n.RemovedTodos.Count - 1);
            if (undo.Item.Done) n.CompletedExpanded = true;
            return undo.Item;
        }
        public static bool Move(Note n, Todo item, Todo anchor, bool before)
        {
            if (!CanEdit(n, item) || !CanEdit(n, anchor) || item == anchor || item.Done != anchor.Done) return false;
            int old = n.Todos.IndexOf(item), at = n.Todos.IndexOf(anchor) + (before ? 0 : 1);
            if (old < at) at--;
            if (old == at) return false;
            n.Todos.RemoveAt(old); n.Todos.Insert(at, item); return true;
        }
        public static bool MoveBy(Note n, Todo item, int direction)
        {
            if (!CanEdit(n, item) || direction != -1 && direction != 1) return false;
            var group = n.Todos.Where(t => t.Done == item.Done).ToList(); int at = group.IndexOf(item) + direction;
            return at >= 0 && at < group.Count && Move(n, item, group[at], direction < 0);
        }
    }
}
