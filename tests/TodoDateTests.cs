using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class TodoDateTests
{
    static int checks;
    static void Check(bool value, string text) { if (!value) throw new Exception("Todo dates: " + text); checks++; Console.WriteLine("PASS: " + text); }
    public static int Run(string root)
    {
        checks = 0; DateTime now = new DateTime(2026, 9, 30, 14, 35, 0);
        Store store = new Store(Path.Combine(root, "todo-dates")); store.Load(); store.Data.Notes.Clear(); Note note = store.Add("todo");
        Todo item = new Todo { Text = "日期与提醒独立" }; note.Todos.Add(item);
        Check(item.DueDate == null && item.CompletedAt == null && TodoDates.DueLabel(item, now) == "" && TodoDates.CompletedLabel(item, now) == "", "New tasks have no fabricated dates or empty metadata labels");
        Check(TodoDates.Set(note, item, now) && item.DueDate == now.Date, "Deadline is stored as a calendar date without time of day");
        Check(!TodoDates.Set(note, item, now.AddHours(2)), "Selecting the same calendar day is a no-op");
        Check(!TodoDates.IsOverdue(item, now.Date.AddDays(1).AddTicks(-1)) && TodoDates.IsOverdue(item, now.Date.AddDays(1)), "Today becomes overdue only after local midnight");
        Check(TodoDates.DueLabel(item, now) == "今天截止" && TodoDates.DueLabel(item, now.AddDays(-1)) == "明天截止", "Deadline labels distinguish today and tomorrow");
        Check(TodoDates.DueLabel(item, now.AddDays(2)).Contains("逾期 2 天"), "Overdue label counts elapsed calendar days");
        TodoDates.Set(note, item, new DateTime(2027, 1, 1));
        Check(TodoDates.DueLabel(item, now).Contains("2027-01-01"), "Dates in another year show their year");
        TodoDates.Set(note, item, now.AddDays(-3));
        Check(ReminderEngine.ClaimDue(store.Data, now).Count == 0 && item.ReminderAt == null && item.Repeat == "none", "An overdue deadline alone never schedules or claims a reminder");
        item.ReminderAt = now.AddHours(1); item.Repeat = "daily"; item.SnoozeUntil = now.AddHours(2); item.ReminderPending = true;
        TodoDates.Set(note, item, now.AddDays(3)); TodoDates.Set(note, item, null);
        Check(item.ReminderAt == now.AddHours(1) && item.Repeat == "daily" && item.SnoozeUntil == now.AddHours(2) && item.ReminderPending, "Setting and clearing deadlines preserve all reminder fields");
        TodoDates.Set(note, item, now.AddDays(-1)); new ReminderTarget(note, item).Cancel();
        Check(item.DueDate == now.Date.AddDays(-1), "Canceling a reminder leaves the independent deadline intact");
        item.ReminderAt = now; item.Repeat = "daily"; item.SetDone(true, now);
        Check(item.Done && item.CompletedAt == now && item.DueDate == now.Date.AddDays(-1) && item.ReminderAt == null, "Completion stamps actual time, preserves deadline and cancels the item reminder");
        Check(!TodoDates.IsOverdue(item, now) && !TodoDates.DueLabel(item, now).Contains("逾期") && TodoDates.CompletedLabel(item, now) == "完成于 今天 14:35", "Completed items show completion time without an overdue warning");
        item.SetDone(true, now.AddHours(1)); Check(item.CompletedAt == now, "Repeated completion does not rewrite the original completion timestamp");
        Check(!TodoDates.Set(note, item, now) && item.DueDate == now.Date.AddDays(-1), "A stale deadline action cannot modify a completed task");
        item.SetDone(false, now.AddHours(2));
        Check(!item.Done && item.CompletedAt == null && TodoDates.IsOverdue(item, now) && item.ReminderAt == null, "Reopening clears completion time and restores overdue status without resurrecting reminders");
        item.SetDone(true, now.AddHours(3)); Check(item.CompletedAt == now.AddHours(3), "Completing a reopened task records its new completion time");
        Todo legacy = new Todo { Text = "历史完成事项", Done = true }; legacy.SetDone(true, now); note.Todos.Add(legacy);
        Check(legacy.CompletedAt == null && TodoDates.CompletedLabel(legacy, now) == "", "Already-completed legacy items never acquire invented completion dates");
        note.Deleted = true; Check(!TodoDates.Set(note, legacy, now), "Recycle-bin tasks reject deadline edits"); note.Deleted = false;
        Check(!TodoDates.Set(note, new Todo(), now), "Foreign or removed tasks reject deadline edits");
        Checklist.Remove(note, item); store.Touch(null, note); store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load(); Note copy = loaded.Data.Notes.Single();
        Todo restored = Checklist.UndoRemove(copy);
        Check(restored.DueDate == item.DueDate && restored.CompletedAt == item.CompletedAt && restored.Done, "Deleted-item recovery after restart preserves deadline and completion history");
        Check(copy.Todos.Single(t => t.Id == legacy.Id).CompletedAt == null, "Loading completed legacy items leaves unknown dates empty");
        Store imported = new Store(Path.Combine(root, "todo-date-import")); imported.Load(); imported.ImportSnapshot(store.Snapshot(), false);
        Note importedNote = imported.Data.Notes.Single(n => n.RemovedTodos.Count == 1); Todo importedItem = Checklist.UndoRemove(importedNote);
        Check(importedItem.CompletedAt == item.CompletedAt && importedItem.DueDate == item.DueDate, "Backup import with reminders disabled retains deadline and completion records");
        string path = Path.Combine(root, "pre-v014-dates.json"); File.WriteAllText(path, "{\"Version\":1,\"Notes\":[{\"Id\":\"legacy-note\",\"Kind\":\"todo\",\"Repeat\":\"none\",\"Todos\":[{\"Id\":\"legacy-task\",\"Text\":\"旧事项\",\"Done\":true}]}]}");
        Todo old = Store.Read(path).Notes.Single().Todos.Single();
        Check(old.Done && old.DueDate == null && old.CompletedAt == null, "Pre-v0.14 JSON loads without adding historical dates");
        Todo malformed = new Todo { DueDate = now, CompletedAt = now, Done = false }; copy.Todos.Add(malformed); Store.Validate(loaded.Data);
        Check(malformed.DueDate == now.Date && malformed.CompletedAt == null, "Imported deadlines normalize to dates and unfinished tasks cannot retain completion timestamps");
        Todo fromReminder = new Todo { ReminderAt = now, ReminderPending = true }; note.Todos.Add(fromReminder); new ReminderTarget(note, fromReminder).Complete();
        Check(fromReminder.Done && fromReminder.CompletedAt.HasValue && fromReminder.CompletedAt.Value <= DateTime.Now, "Completing through a reminder also records completion time");
        Store failed = new Store(Path.Combine(root, "todo-date-failure")); failed.Load(); Note failedNote = failed.Add("todo"); Todo pending = new Todo { DueDate = now.Date, ReminderAt = now, ReminderPending = true }; failedNote.Todos.Add(pending); Directory.CreateDirectory(failed.FilePath);
        ReminderTarget target = new ReminderTarget(failedNote, pending); string error;
        Check(!ReminderCommit.Apply(failed, new[] { target }, target.Complete, out error) && !pending.Done && pending.CompletedAt == null && pending.ReminderPending && pending.DueDate == now.Date, "Failed completion save rolls back the timestamp along with task and reminder state");
        Todo boundary = new Todo { DueDate = DateTime.MaxValue.Date };
        Check(TodoDates.DueLabel(boundary, DateTime.MaxValue) == "今天截止" && !TodoDates.IsOverdue(boundary, DateTime.MinValue), "Date labels handle calendar boundaries without AddDays overflow");
        return checks;
    }
}
