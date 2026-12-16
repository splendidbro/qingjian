using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class MultiDayReminderTests
{
    public static void Run(string root, Action<bool, string> check)
    {
        DateTime monday = new DateTime(2026, 10, 26, 9, 30, 0);
        Note note = new Note(); ReminderTarget target = new ReminderTarget(note); string error;
        check(target.Configure(monday, "weekly_multi", monday.AddDays(-1), 21, out error) && target.At == monday, "Multi-day first occurrence can equal the selected start");
        check(target.AfterDismiss(monday) == monday.AddDays(2), "Mon Wed Fri advances to Wednesday at original time");
        check(target.AfterDismiss(monday.AddDays(4).AddMinutes(2)) == monday.AddDays(7), "Missed weekly cycles skip forward to the next selected day");
        check(target.AfterDismiss(monday.AddDays(2).AddMinutes(-1)) == monday.AddDays(2), "Catch-up before today's time retains today's selected occurrence");
        check(!target.Configure(monday, "weekly_multi", monday.AddDays(-1), 0, out error) && target.Mask == 21, "Empty selection rejected without replacing the existing rule");
        check(!target.Configure(monday, "weekly_multi", monday.AddDays(-1), 128, out error), "Out-of-range weekday rejected");
        check(!target.Configure(monday, "monthly_multi", monday.AddDays(-1), 1L << 32, out error), "Out-of-range month date rejected");
        long thirtyOne = 1L << 30, lastDay = 1L << 31;
        DateTime jan = new DateTime(2028, 1, 31, 9, 30, 0);
        check(Schedule.Next(jan, "monthly_multi", 0, jan, thirtyOne) == new DateTime(2028, 3, 31, 9, 30, 0), "Selected 31 skips the short month");
        check(Schedule.Next(jan, "monthly_multi", 0, jan, lastDay) == new DateTime(2028, 2, 29, 9, 30, 0), "Month end handles leap February");
        check(Schedule.Next(jan, "monthly_multi", 0, jan, thirtyOne | lastDay) == new DateTime(2028, 2, 29, 9, 30, 0), "Month end and a date share one notification per date");
        DateTime feb = new DateTime(2028, 2, 29, 9, 30, 0);
        check(Schedule.Next(jan, "monthly_multi", 0, feb, thirtyOne | lastDay) == new DateTime(2028, 3, 31, 9, 30, 0), "Exact duplicate day advances strictly to next month");
        check(Schedule.Next(jan, "monthly_multi", 0, new DateTime(2030, 2, 28, 10, 0, 0), lastDay) == new DateTime(2030, 3, 31, 9, 30, 0), "Long missed interval preserves original clock time");
        check(Schedule.Selected(new DateTime(2026, 12, 31, 9, 30, 0), "monthly_multi", 1, true) == new DateTime(2027, 1, 1, 9, 30, 0), "Month selection crosses year boundary");
        check(Schedule.Next(DateTime.MaxValue, "monthly_multi", 0, DateTime.MaxValue, lastDay) == null && Schedule.Next(DateTime.MaxValue, "weekly_multi", 0, DateTime.MaxValue, 127) == null, "Calendar upper boundary returns no next occurrence");
        // Independent bounded day-by-day oracle for masks and month boundaries.
        bool agrees = true;
        foreach (long mask in new long[] { 1, 21, 64, 127 })
            for (int offset = 0; offset < 400; offset += 13)
            {
                DateTime now = monday.AddDays(offset).AddHours(1), expected = now.Date.AddDays(1).Add(monday.TimeOfDay);
                while ((mask & (1L << (((int)expected.DayOfWeek + 6) % 7))) == 0) expected = expected.AddDays(1);
                agrees &= Schedule.Next(monday, "weekly_multi", 0, now, mask) == expected;
            }
        check(agrees, "Weekly schedules agree with an independent date enumeration across 400 days");
        agrees = true;
        foreach (long mask in new long[] { 1, thirtyOne, lastDay, 1 | (1L << 14) | thirtyOne | lastDay })
            for (int offset = 0; offset < 800; offset += 17)
            {
                DateTime now = jan.AddDays(offset).AddHours(1), expected = now.Date.AddDays(1).Add(jan.TimeOfDay);
                while ((mask & (1L << (expected.Day - 1))) == 0 && !(expected.Day == DateTime.DaysInMonth(expected.Year, expected.Month) && (mask & lastDay) != 0)) expected = expected.AddDays(1);
                agrees &= Schedule.Next(jan, "monthly_multi", 0, now, mask) == expected;
            }
        check(agrees, "Monthly schedules agree with a daily oracle across leap and ordinary years");
        Store store = new Store(Path.Combine(root, "multi-day")); store.Load(); store.Data.Notes.Add(note);
        note.Kind = "todo"; Todo item = new Todo(); note.Todos.Add(item); ReminderTarget task = new ReminderTarget(note, item);
        check(task.Configure(monday, "monthly_multi", monday.AddDays(-1), lastDay | 1, out error) && note.RepeatMask == 21, "Note and todo store independent date selections");
        item.ReminderPending = true; task.SnoozeTo(monday.AddDays(1), monday, out error);
        check(task.Mask == (lastDay | 1), "Snooze preserves selected dates");
        store.Touch(null, note); store.Save(); Store loaded = new Store(store.DirectoryPath); loaded.Load();
        check(loaded.Data.Notes[0].RepeatMask == 21 && loaded.Data.Notes[0].Todos[0].RepeatMask == (lastDay | 1), "Selections survive JSON reload for both targets");
        string export = Path.Combine(root, "multi-export.json"); store.Export(export); Store imported = new Store(Path.Combine(root, "multi-import")); imported.Load(); imported.Import(export);
        check(imported.Data.Notes[0].Todos[0].RepeatMask == (lastDay | 1), "Backup import preserves month-end selection");
        item.SetDone(true); check(item.RepeatMask == 0 && item.Repeat == "none", "Completing task clears its new recurrence fields");
        target.Cancel(); check(note.RepeatMask == 0 && note.ReminderAt == null, "Cancelling a note clears selection");
        Document invalid = new Document(); invalid.Notes.Add(new Note { Repeat = "weekly_multi" }); bool rejected = false;
        try { Store.Validate(invalid); } catch (InvalidDataException) { rejected = true; }
        check(rejected, "Import validation rejects empty multi-day rules");
    }
}
