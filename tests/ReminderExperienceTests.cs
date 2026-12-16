using System;
using System.IO;
using System.Linq;
using System.Text;
using Qingjian;

internal static class ReminderExperienceTests
{
    static int checks;
    static void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    static bool Invalid(AppSettings value) { try { value.Validate(); return false; } catch (InvalidDataException) { return true; } }
    public static int Run(string root)
    {
        AppSettings legacy = JsonFile.Decode<AppSettings>(Encoding.UTF8.GetBytes("{}")); legacy.Validate();
        Check(legacy.ReminderCloseAction == "snooze" && legacy.ReminderCloseMinutes == 5 && legacy.LastSnoozeMinutes == 10 && !legacy.LastSnoozeCustom, "Legacy settings retain five-minute close and ten-minute quick snooze");
        AppSettings settings = legacy.Copy(); settings.ReminderCloseAction = "dismiss"; settings.ReminderCloseMinutes = 30; settings.LastSnoozeMinutes = 60; settings.LastSnoozeCustom = true;
        SettingsStore preferences = new SettingsStore(Path.Combine(root, "reminder-options")); preferences.Save(settings); preferences.Load();
        Check(preferences.Current.LastSnoozeCustom && preferences.Current.LastSnoozeMinutes == 60 && preferences.Current.ReminderCloseAction == "dismiss" && preferences.Current.ReminderCloseMinutes == 30, "Close behavior and independent last snooze choice persist together");
        AppSettings bad = settings.Copy(); bad.ReminderCloseAction = "invalid"; Check(Invalid(bad), "Unknown close action is rejected");
        bad = settings.Copy(); bad.ReminderCloseMinutes = 0; Check(Invalid(bad), "Zero close interval is rejected");
        bad = settings.Copy(); bad.LastSnoozeMinutes = 99; Check(Invalid(bad), "Unsupported quick interval is rejected");
        DateTime now = new DateTime(2026, 9, 30, 9, 0, 0); string error; DateTime parsed;
        Check(!ReminderOptions.ParseTime(now, "99:99", now, out parsed, out error) && error.Length > 0, "Invalid custom time has actionable validation");
        Check(!ReminderOptions.ParseTime(null, "09:30", now, out parsed, out error), "Missing custom date is rejected");
        Check(!ReminderOptions.ParseTime(now, "9:00", now, out parsed, out error) && !ReminderOptions.ParseTime(now, "08:59", now, out parsed, out error), "Exact-now and past custom times are rejected");
        Check(ReminderOptions.ParseTime(now.AddDays(1), " 9:30 ", now, out parsed, out error) && parsed == now.AddDays(1).AddMinutes(30), "Future custom date accepts one-digit hour and surrounding spaces");
        Note note = new Note { Kind = "todo", ReminderAt = now, Repeat = "daily", ReminderPending = true };
        Todo todo = new Todo { Text = "周期任务", ReminderAt = now, Repeat = "daily", ReminderPending = true };
        note.Todos.Add(todo); ReminderTarget target = new ReminderTarget(note, todo);
        foreach (int minutes in ReminderOptions.Minutes)
        {
            target.Pending = true; target.Snooze(now, minutes);
            Check(target.SnoozeUntil == now.AddMinutes(minutes) && !target.Pending && target.At == now && target.Repeat == "daily" && !todo.Done, "Preset " + minutes + " delays only this occurrence and preserves recurrence anchor");
        }
        target.Pending = true; DateTime? old = target.SnoozeUntil; target.Snooze(now, -5); target.Snooze(now, 0);
        Check(target.Pending && target.SnoozeUntil == old && !target.SnoozeTo(now, now, out error), "Invalid snooze never mutates a pending reminder");
        DateTime custom = now.AddDays(5).AddHours(1);
        Check(target.SnoozeTo(custom, now, out error) && !target.IsDue(custom.AddSeconds(-1)) && target.IsDue(custom), "Custom snooze suppresses all intervening recurring occurrences until the chosen time");
        Check(!target.SnoozeTo(custom.AddDays(1), now, out error) && target.SnoozeUntil == custom, "Stale custom action cannot change an already handled reminder");
        DateTime? next = target.AfterDismiss(custom); target.Pending = true; target.Dismiss(custom);
        Check(next == now.AddDays(6) && target.At == next && !target.SnoozeUntil.HasValue && !todo.Done, "Displayed daily next occurrence matches dismissal after a multiday snooze");
        target.At = new DateTime(2026, 9, 25, 9, 0, 0); target.Repeat = "weekdays";
        Check(target.AfterDismiss(new DateTime(2026, 9, 25, 10, 0, 0)) == new DateTime(2026, 9, 28, 9, 0, 0), "Weekday next-time preview skips the weekend");
        target.At = now; target.Repeat = "weekly";
        Check(target.AfterDismiss(now.AddDays(9)) == now.AddDays(14), "Weekly next-time preview preserves the original weekday");
        target.At = new DateTime(2026, 1, 31, 9, 0, 0); target.Repeat = "monthly"; target.Day = 31;
        Check(target.AfterDismiss(new DateTime(2026, 2, 28, 10, 0, 0)) == new DateTime(2026, 3, 31, 9, 0, 0), "Monthly next-time preview restores the original day after February");
        Check(ReminderOptions.NextDescription(target, new DateTime(2026, 2, 28, 10, 0, 0)).Contains("2026-03-31"), "Reminder summary includes an unambiguous next date and time");
        target.At = DateTime.MaxValue.AddMinutes(-1); target.Repeat = "daily";
        Check(target.AfterDismiss(DateTime.MaxValue) == null, "End-of-calendar preview does not overflow");
        target.Repeat = "none"; Check(target.AfterDismiss(now) == null && ReminderOptions.NextDescription(target, now).Contains("不再提醒"), "One-time reminder makes absence of another occurrence explicit");
        Store store = new Store(Path.Combine(root, "reminder-experience")); store.Load(); store.Data.Notes.Add(note);
        target.At = now; target.Repeat = "daily"; target.Pending = true; target.SnoozeUntil = null;
        Todo future = new Todo { Text = "未来事项", ReminderAt = now.AddDays(2) }; note.Todos.Add(future);
        Todo snoozed = new Todo { Text = "已延后", ReminderAt = now, SnoozeUntil = now.AddHours(2) }; note.Todos.Add(snoozed);
        settings.ReminderCloseAction = "snooze"; settings.ReminderCloseMinutes = 30;
        Check(ReminderCommit.Apply(store, ReminderEngine.Pending(store.Data), delegate { ReminderOptions.ClosePending(store.Data, settings, now); }, out error), "Closing all pending reminders saves successfully");
        Check(note.SnoozeUntil == now.AddMinutes(30) && todo.SnoozeUntil == now.AddMinutes(30) && !todo.ReminderPending && !note.ReminderPending, "Configured close interval applies to note and item pending reminders");
        Check(future.ReminderAt == now.AddDays(2) && snoozed.SnoozeUntil == now.AddHours(2), "Closing leaves future and previously snoozed cards unchanged");
        Store loaded = new Store(store.DirectoryPath); loaded.Load();
        Check(ReminderEngine.ClaimDue(loaded.Data, now.AddMinutes(29)).Count == 0 && ReminderEngine.ClaimDue(loaded.Data, now.AddMinutes(30)).Count == 2, "Close snooze is persisted before return and survives a restart");
        note.ReminderPending = target.Pending = true; note.Repeat = "none"; settings.ReminderCloseAction = "dismiss";
        Check(ReminderCommit.Apply(store, ReminderEngine.Pending(store.Data), delegate { ReminderOptions.ClosePending(store.Data, settings, now); }, out error) && note.ReminderAt == null && target.At == now.AddDays(1) && !todo.Done && target.SnoozeUntil == null, "Dismiss-on-close clears a single occurrence but keeps recurring tasks unfinished and scheduled");
        Store failure = new Store(Path.Combine(root, "reminder-write-failure")); failure.Load(); failure.Data.Notes.Add(note); Directory.CreateDirectory(failure.FilePath);
        target.At = now; target.Repeat = "monthly"; target.Day = 30; target.SnoozeUntil = now.AddMinutes(10); target.Pending = true;
        Check(!ReminderCommit.Apply(failure, new[] { target }, target.Complete, out error) && error.Contains("未能保存"), "Failed reminder write is surfaced rather than reported as handled");
        Check(!todo.Done && target.Pending && target.Repeat == "monthly" && target.Day == 30 && target.At == now && target.SnoozeUntil == now.AddMinutes(10), "Failed completion restores all reminder fields and task state for retry");
        todo.Done = true; Check(!target.SnoozeTo(custom, now, out error), "Completed item rejects a stale custom snooze");
        todo.Done = false; note.Deleted = true; Check(!target.SnoozeTo(custom, now, out error), "Deleted note rejects a stale custom snooze");
        return checks;
    }
}
