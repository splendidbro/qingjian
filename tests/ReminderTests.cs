using System;
using System.IO;
using System.Linq;
using Qingjian;

internal static class ReminderTests
{
    static int checks;
    static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    public static int Run(string root)
    {
        DateTime friday = new DateTime(2026, 9, 11, 9, 0, 0), monday = friday.AddDays(3);
        Check(Schedule.Next(friday, "weekdays", 11, friday) == monday, "Weekday repeat skips Saturday and Sunday");
        Check(Schedule.Next(friday, "weekdays", 11, monday.AddHours(-1)) == monday, "Overdue weekday dismissal before today's time keeps today's occurrence");
        Check(Schedule.Next(friday, "weekdays", 11, friday.AddDays(1)) == monday, "Weekend catch-up schedules next Monday");
        Check(Schedule.Next(friday, "weekdays", 11, monday) == monday.AddDays(1), "Exact weekday dismissal advances to following day");
        Document doc = new Document(); Note note = new Note { Kind = "todo", Title = "工作清单", ReminderAt = friday };
        Todo a = new Todo { Text = "甲" }, b = new Todo { Text = "乙" }; note.Todos.Add(a); note.Todos.Add(b); doc.Notes.Add(note);
        ReminderTarget ra = new ReminderTarget(note, a), rb = new ReminderTarget(note, b);
        string error;
        Check(ra.Configure(friday.AddDays(1), "weekdays", friday, out error) && a.ReminderAt == monday && a.Repeat == "weekdays", "Weekday initial date on weekend moves to Monday at the selected time");
        DateTime? original = a.ReminderAt;
        Check(!ra.Configure(friday, "daily", friday, out error) && a.ReminderAt == original, "Past configuration is rejected without changing existing reminder");
        Check(!ra.Configure(monday, "invalid", friday, out error) && a.ReminderAt == original, "Invalid repeat mode cannot mutate reminder");
        ra.Configure(friday, "daily", friday.AddMinutes(-1), out error);
        rb.Configure(friday.AddHours(1), "weekly", friday.AddMinutes(-1), out error);
        Check(a.ReminderAt == friday && b.ReminderAt == friday.AddHours(1) && note.ReminderAt == friday, "Whole note and two items retain independent schedules");
        var due = ReminderEngine.ClaimDue(doc, friday);
        Check(due.Count == 2 && due.Any(t => t.Item == a) && due.Any(t => t.Item == null) && !b.ReminderPending, "Scheduler collects only due items and whole-note reminders");
        Check(ReminderEngine.ClaimDue(doc, friday).Count == 0, "Pending item reminders do not notify again each timer tick");
        ra.Snooze(friday, 10);
        Check(a.SnoozeUntil == friday.AddMinutes(10) && !a.ReminderPending && !ra.IsDue(friday.AddMinutes(9)), "Per-item snooze suppresses original time");
        Check(note.ReminderPending && !b.SnoozeUntil.HasValue, "Snoozing one item leaves siblings and note untouched");
        ReminderEngine.ClaimDue(doc, friday.AddMinutes(10)); ra.Dismiss(friday.AddMinutes(10));
        Check(a.ReminderAt == friday.AddDays(1) && a.SnoozeUntil == null && !a.ReminderPending, "Item acknowledgement advances repeat anchored to original time");
        ra.Dismiss(friday.AddDays(5));
        Check(a.ReminderAt == friday.AddDays(1), "Stale repeated acknowledgement cannot advance reminder again");
        ra.Cancel(); Check(!a.ReminderAt.HasValue && a.Repeat == "none" && b.ReminderAt.HasValue && note.ReminderPending, "Cancel only removes the chosen item reminder");
        rb.At = friday; rb.Pending = true; rb.SnoozeUntil = friday.AddMinutes(5); b.SetDone(true);
        Check(b.Done && !rb.HasReminder && !b.ReminderPending && b.SnoozeUntil == null && b.Repeat == "none", "Completing pending recurring task cancels schedule and snooze");
        b.SetDone(false); Check(!rb.HasReminder && !rb.IsDue(friday.AddYears(1)), "Reopening completed task does not resurrect cancelled reminders");
        b.SetDone(true); Check(!rb.Configure(monday, "daily", friday, out error), "Completed tasks cannot acquire new reminders");
        b.SetDone(false); rb.Configure(friday, "none", friday.AddMinutes(-1), out error);
        ReminderEngine.ClaimDue(doc, friday); rb.Dismiss(friday);
        Check(!b.ReminderAt.HasValue && !b.Done, "Acknowledging one-time task clears reminder without marking task done");
        ra.Configure(friday, "weekly", friday.AddMinutes(-1), out error); rb.Configure(friday, "daily", friday.AddMinutes(-1), out error);
        ReminderEngine.ClaimDue(doc, friday); ReminderEngine.SnoozePending(doc, friday, 5);
        Check(ReminderEngine.Pending(doc).Count == 0 && a.SnoozeUntil == friday.AddMinutes(5) && b.SnoozeUntil == friday.AddMinutes(5) && note.SnoozeUntil == friday.AddMinutes(5), "Closing combined reminder window snoozes all pending target types");
        ReminderEngine.ClaimDue(doc, friday.AddMinutes(5)); note.Deleted = true;
        Check(ReminderEngine.Pending(doc).Count == 0 && ReminderEngine.ClaimDue(doc, friday.AddYears(1)).Count == 0, "Recycle bin suppresses all reminders and pending cards for its items");
        note.Deleted = false; a.ReminderPending = false; b.ReminderPending = false; note.ReminderPending = false;
        Check(ReminderEngine.ClaimDue(doc, friday.AddMinutes(5)).Count == 3, "Restored overdue checklist can resume its remaining reminders");
        note.Todos.Remove(a); ra.Snooze(friday, 10); ra.Dismiss(friday.AddDays(20));
        Check(!ra.Enabled && ReminderEngine.Pending(doc).All(t => t.Item != a) && a.SnoozeUntil == friday.AddMinutes(5), "Removed task cannot remain actionable through a stale popup target");
        note.Todos.Add(a); a.ReminderPending = false; a.SnoozeUntil = null; a.Repeat = "weekdays"; a.ReminderAt = friday;
        DateTime muchLater = friday.AddDays(300);
        ReminderEngine.ClaimDue(doc, muchLater); ra.Dismiss(muchLater);
        Check(a.ReminderAt > muchLater && a.ReminderAt.Value.DayOfWeek != DayOfWeek.Saturday && a.ReminderAt.Value.DayOfWeek != DayOfWeek.Sunday, "Long downtime produces a single catch-up and next future weekday");
        Check(ra.Description(muchLater).Contains("周一至周五") && !ra.Description(muchLater).Contains("已逾期"), "Item status describes next weekday recurrence");
        rb.Pending = false; rb.At = friday; rb.SnoozeUntil = null;
        Check(rb.Description(friday).Contains("已逾期"), "Task status turns overdue at exact time");
        rb.SnoozeUntil = friday.AddMinutes(10); Check(!rb.Description(friday).Contains("已逾期"), "Future snooze removes overdue emphasis until it expires");

        Store saved = new Store(Path.Combine(root, "item-reminders")); saved.Load(); saved.Data = doc; saved.Touch(null, null);
        rb.Pending = true; rb.SnoozeUntil = null; saved.Save();
        Store reloaded = new Store(saved.DirectoryPath); reloaded.Load();
        Note copy = reloaded.Data.Notes.Single();
        Check(copy.Todos.First(t => t.Id == a.Id).Repeat == "weekdays" && copy.Todos.First(t => t.Id == b.Id).ReminderAt == friday, "Independent item schedules persist across restart");
        Check(!copy.Todos.Any(t => t.ReminderPending) && ReminderEngine.ClaimDue(reloaded.Data, friday).Any(t => t.Item != null && t.Item.Id == b.Id), "Restart reissues pending overdue task once");
        copy.Todos.First(t => t.Id == b.Id).SnoozeUntil = monday; reloaded.Touch(null, null); reloaded.Save();
        Store snoozedRestart = new Store(saved.DirectoryPath); snoozedRestart.Load();
        Check(!ReminderEngine.ClaimDue(snoozedRestart.Data, friday).Any(t => t.Item != null && t.Item.Id == b.Id), "Persisted snooze survives restart without premature reminder");
        string backup = Path.Combine(root, "item-backup.json"); reloaded.Export(backup);
        Store imported = new Store(Path.Combine(root, "item-import")); imported.Load(); imported.Import(backup);
        Check(imported.Data.Notes.Single().Todos.First(t => t.Id == a.Id).Repeat == "weekdays" && imported.Data.Notes.Single().Todos.First(t => t.Id == b.Id).SnoozeUntil == monday, "Item repeat and snooze survive backup export and import");
        string legacy = Path.Combine(root, "legacy-todos.json"); File.WriteAllText(legacy, "{\"Version\":1,\"Notes\":[{\"Id\":\"old\",\"Kind\":\"todo\",\"Repeat\":\"none\",\"Todos\":[{\"Id\":\"a\",\"Text\":\"旧事项\",\"Done\":false}]}]}");
        Todo old = Store.Read(legacy).Notes.Single().Todos.Single();
        Check(old.Text == "旧事项" && old.Repeat == "none" && old.ReminderAt == null, "Old checklist without reminder fields loads with no new alerts");
        string invalid = Path.Combine(root, "invalid-todos.json"); File.WriteAllText(invalid, File.ReadAllText(legacy).Replace("\"Done\":false", "\"Done\":false,\"Repeat\":\"garbage\""));
        bool rejected = false; int oldCount = imported.Data.Notes.Count;
        try { imported.Import(invalid); } catch { rejected = true; }
        Check(rejected && imported.Data.Notes.Count == oldCount, "Invalid per-item repeat is rejected before import mutation");
        return checks;
    }
}
