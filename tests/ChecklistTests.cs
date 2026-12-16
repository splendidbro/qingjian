using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class ChecklistTests
{
    static int checks;
    static void Check(bool ok, string label) { if (!ok) throw new Exception("Checklist FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    static bool Reject(Action action) { try { action(); return false; } catch { return true; } }
    public static int Run(string root)
    {
        checks = 0; Store store = new Store(Path.Combine(root, "checklist")); store.Load(); Note n = store.Add("todo");
        Todo a = new Todo { Text = "甲" }, b = new Todo { Text = "乙" }, c = new Todo { Text = "丙" }, d = new Todo { Text = "已完成", Done = true }; n.Todos.AddRange(new[] { a, b, c, d });
        a.ReminderAt = new DateTime(2026, 9, 12, 9, 0, 0); a.Repeat = "daily"; a.SnoozeUntil = a.ReminderAt.Value.AddMinutes(10); a.ReminderPending = true;
        Check(Checklist.Move(n, c, a, true) && n.Todos.SequenceEqual(new[] { c, a, b, d }), "Reorder can move a task before an earlier task without affecting completed group");
        Check(Checklist.Move(n, c, b, false) && n.Todos.SequenceEqual(new[] { a, b, c, d }), "Reorder can move a task after a later task");
        Check(a.ReminderAt.HasValue && a.SnoozeUntil.HasValue && a.ReminderPending && !a.Done, "Reorder preserves text, completion and independent reminder state");
        Check(!Checklist.Move(n, a, d, true) && !Checklist.Move(n, a, a, false) && !Checklist.MoveBy(n, a, -1), "Cross-group, self and boundary moves are harmless no-ops");
        Check(Checklist.MoveBy(n, b, -1) && n.Todos.First() == b && Checklist.MoveBy(n, b, 1) && n.Todos[1] == b, "Keyboard-style up and down moves follow the current group");
        n.Deleted = true; Check(!Checklist.MoveBy(n, b, -1) && !Checklist.Remove(n, b), "Recycle-bin lists cannot be reordered or have tasks deleted"); n.Deleted = false;
        Check(!Checklist.Remove(n, new Todo()) && !Checklist.Move(n, new Todo(), a, true), "Stale or foreign tasks cannot change the checklist");
        Check(Checklist.Remove(n, a) && n.RemovedTodos.Count == 1 && !n.Todos.Contains(a) && ReminderEngine.Pending(store.Data).Count == 0, "Deleting a pending task removes it from reminder scheduling");
        Check(n.RemovedTodos[0].Item.ReminderAt.HasValue && n.RemovedTodos[0].Item.SnoozeUntil.HasValue, "Delete history retains original reminder schedule and snooze");
        Todo undone = Checklist.UndoRemove(n);
        Check(undone == a && n.Todos[0] == a && !a.ReminderPending && a.Repeat == "daily" && a.SnoozeUntil.HasValue, "Undo restores original location and reminder without a stuck pending flag");
        Checklist.Remove(n, b); Checklist.Remove(n, c);
        Check(Checklist.UndoRemove(n) == c && Checklist.UndoRemove(n) == b && n.Todos.SequenceEqual(new[] { a, b, c, d }), "Consecutive deletes undo in reverse order with original neighbors");
        Checklist.Remove(n, b); Checklist.Move(n, c, a, true); Checklist.UndoRemove(n);
        Check(n.Todos.IndexOf(b) + 1 == n.Todos.IndexOf(c), "Undo uses a surviving neighbor after intervening sorting");
        n.CompletedExpanded = false; Checklist.Remove(n, d); Checklist.UndoRemove(n);
        Check(n.CompletedExpanded && d.Done && !d.ReminderAt.HasValue, "Undoing a completed task expands its group without inventing reminders");
        Note alone = store.Add("todo"); Todo sole = new Todo { Text = "唯一一项" }; alone.Todos.Add(sole); Checklist.Remove(alone, sole);
        Check(Checklist.UndoRemove(alone) == sole && alone.Todos.Single() == sole, "Undo restores an item when neither neighbor exists");
        Note many = store.Add("todo"); for (int i = 0; i < 25; i++) many.Todos.Add(new Todo { Text = i.ToString() });
        foreach (Todo t in many.Todos.ToList()) Checklist.Remove(many, t);
        Check(many.RemovedTodos.Count == 20 && many.RemovedTodos[0].Item.Text == "5" && many.RemovedTodos.Last().Item.Text == "24", "Undo history keeps the latest twenty deletions per checklist");
        Check(n.RemovedTodos.Count == 0, "Delete history is isolated between checklists");
        Checklist.Remove(n, a); n.TextSize = 19; n.LineSpacing = 125; n.Dense = true; n.CompletedExpanded = false; store.Touch(null, n); store.Save();
        Store reloaded = new Store(store.DirectoryPath); reloaded.Load(); Note copy = reloaded.Data.Notes.Single(x => x.Id == n.Id);
        Check(copy.TextSize == 19 && copy.LineSpacing == 125 && copy.Dense && !copy.CompletedExpanded && copy.Todos.Select(t => t.Id).SequenceEqual(n.Todos.Select(t => t.Id)), "Typography, fold state and task order survive restart");
        Todo recovered = Checklist.UndoRemove(copy);
        Check(recovered.Id == a.Id && recovered.Repeat == "daily" && recovered.SnoozeUntil == a.SnoozeUntil, "Deletion can be undone after restart with its original reminder");
        string oldPath = Path.Combine(root, "pre-v05.json"); File.WriteAllText(oldPath, "{\"Version\":1,\"Notes\":[{\"Id\":\"old-note\",\"Kind\":\"todo\",\"Repeat\":\"none\",\"Todos\":[{\"Id\":\"old-item\",\"Text\":\"旧事项\"}]}]}");
        Note old = Store.Read(oldPath).Notes.Single();
        Check(old.TextSize == 0 && old.LineSpacing == 155 && !old.Dense && !old.CompletedExpanded && old.RemovedTodos.Count == 0 && old.Todos[0].Text == "旧事项", "Old backups gain default typography and an empty undo history without losing content");
        old.TextSize = 500; old.LineSpacing = -50; Document clamped = new Document(); clamped.Notes.Add(old); Store.Validate(clamped);
        Check(old.TextSize == 24 && old.LineSpacing == 155, "Out-of-range imported typography is normalized");
        Store imported = new Store(Path.Combine(root, "import-v05")); imported.Load(); imported.ImportSnapshot(store.Snapshot(), false);
        Note importedNote = imported.Data.Notes.Single(x => x.Title == n.Title && x.TextSize == 19);
        Check(importedNote.RemovedTodos.Count == 1 && importedNote.TextSize == 19 && importedNote.Dense, "Backup restore retains deletion history and typography");
        Check(Checklist.UndoRemove(importedNote).ReminderAt == null, "Restoring with reminders off also clears reminders in undo history");
        int unchanged = store.Data.Notes.Count; Document invalid = new Document(); Note invalidNote = new Note { Kind = "todo" }; Todo duplicate = new Todo(); invalidNote.Todos.Add(duplicate); invalidNote.RemovedTodos.Add(new RemovedTodo { Item = duplicate }); invalid.Notes.Add(invalidNote);
        Check(Reject(() => Store.Validate(invalid)) && store.Data.Notes.Count == unchanged, "Invalid overlapping live and deleted task IDs are rejected");
        Note input = store.Add("todo"); Todo original = new Todo { Text = "保留原事项", ReminderAt = DateTime.Today.AddDays(2), Repeat = "daily", TextCollapsed = true }; input.Todos.Add(original);
        string[] lines = Checklist.PasteLines(" 第一项\r\n\r\n第二项\r第三项\n ");
        Check(lines.SequenceEqual(new[] { "第一项", "第二项", "第三项" }), "Multiline paste handles Windows, Unix and legacy line breaks and skips blank rows");
        Todo[] inserted = Checklist.InsertItems(input, original, lines);
        Check(inserted.Length == 3 && input.Todos.Skip(1).SequenceEqual(inserted) && inserted.All(x => !x.Done && x.ReminderAt == null), "Split paste inserts new independent tasks immediately after its anchor");
        Check(original.Text == "保留原事项" && original.Repeat == "daily" && original.ReminderAt.HasValue, "Splitting clipboard text preserves the original item and its reminder");
        int prior = input.Todos.Count;
        Check(Checklist.InsertItems(input, original, new[] { "有效", new string('长', 2001) }).Length == 0 && input.Todos.Count == prior, "Oversized pasted tasks reject the entire batch without partial insertion");
        Check(Checklist.InsertItems(input, new Todo(), lines).Length == 0 && input.Todos.Count == prior, "A stale paste anchor cannot insert tasks elsewhere");
        input.Deleted = true; Check(Checklist.InsertItems(input, original, lines).Length == 0, "Deleted checklists reject pending paste operations"); input.Deleted = false;
        input.DockOrder = 3; store.Touch(null, input); store.Save(); reloaded.Load(); Note inputCopy = reloaded.Data.Notes.Single(x => x.Id == input.Id);
        Check(inputCopy.DockOrder == 3 && inputCopy.Todos[0].TextCollapsed && inputCopy.Todos.Skip(1).Select(x => x.Text).SequenceEqual(lines), "Dock order, long-text folding and split tasks survive a save and reload");
        return checks;
    }
}
