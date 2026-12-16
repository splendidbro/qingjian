using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class DomainTests
{
    static int checks;
    static void Check(bool condition, string label) { if (!condition) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    public static int Main(string[] args)
    {
        try { return Run(args); }
        catch (Exception ex) { Console.Error.WriteLine(ex.GetType().FullName + ": " + ex.Message); return 1; }
    }
    static int Run(string[] args)
    {
        string root = Path.Combine(Path.GetFullPath(args[0]), "run-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        Store store = new Store(root); store.Load();
        Note note = store.Add("note"); note.Title = "中文与 emoji 📝"; note.Body = "首行\n下一行\t制表符"; note.Floating = true; note.X = -700; store.Save();
        note.Body += "\n第二次保存"; store.Touch(null, note); store.Save();
        Store loaded = new Store(root); loaded.Load();
        Check(loaded.Data.Notes.Single().Title == note.Title && loaded.Data.Notes.Single().Body == note.Body, "Unicode and multiline persistence");
        Check(loaded.Data.Notes.Single().Floating && loaded.Data.Notes.Single().X == -700, "Desktop placement persistence across restart");
        Check(Store.Read(store.FilePath + ".bak").Notes.Single().Body != note.Body, "Previous-version backup preserved");
        Note todo = store.Add("todo"); todo.Todos.Add(new Todo { Text = "写入待办", Done = true }); todo.Deleted = true; store.Save();
        loaded.Load(); Check(loaded.Data.Notes.First(n => n.Id == todo.Id).Todos[0].Done && loaded.Data.Notes.First(n => n.Id == todo.Id).Deleted, "Checklist completion and recycle bin persist");
        string export = Path.Combine(root, "export.json"); store.Export(export); int before = store.Data.Notes.Count; int imported = store.Import(export);
        Check(imported == before && store.Data.Notes.Count == before * 2 && store.Data.Notes.Select(n => n.Id).Distinct().Count() == before * 2, "Backup import merges copies without overwrite");
        Check(!store.Data.Notes.Last().Floating, "Imported copies do not spawn desktop windows");
        string invalid = Path.Combine(root, "invalid.json"); File.WriteAllText(invalid, "{\"Version\":2,\"Notes\":[]}");
        bool rejected = false; try { store.Import(invalid); } catch { rejected = true; }
        Check(rejected && store.Data.Notes.Count == before * 2, "Invalid import is rejected without mutation");
        File.WriteAllText(store.FilePath, "{broken"); loaded.Load();
        Check(loaded.RecoveryMessage != null && loaded.Data.Notes.Count > 0 && Directory.GetFiles(root, "*.damaged-*").Length == 1, "Corruption recovers backup and preserves damaged file");
        string failRoot = Path.Combine(root, "unrecoverable"); Directory.CreateDirectory(failRoot); File.WriteAllText(Path.Combine(failRoot, "notes.json"), "broken");
        rejected = false; try { new Store(failRoot).Load(); } catch { rejected = true; }
        Check(rejected && File.ReadAllText(Path.Combine(failRoot, "notes.json")) == "broken", "Unrecoverable data is never silently overwritten");
        DateTime jan31 = new DateTime(2026, 1, 31, 9, 0, 0);
        Check(Schedule.Next(jan31, "none", 31, jan31) == null, "Single reminder clears on dismissal");
        Check(Schedule.Next(jan31, "daily", 31, jan31.AddDays(300).AddHours(2)) == jan31.AddDays(301), "Daily catch-up jumps ahead without notification flood");
        Check(Schedule.Next(jan31, "weekly", 31, jan31.AddDays(15)) == jan31.AddDays(21), "Weekly reminder retains weekday and time");
        DateTime feb28 = new DateTime(2026, 2, 28, 9, 0, 0);
        Check(Schedule.Next(jan31, "monthly", 31, jan31) == feb28, "Monthly day 31 clamps to February end");
        Check(Schedule.Next(feb28, "monthly", 31, feb28) == new DateTime(2026, 3, 31, 9, 0, 0), "Monthly reminder restores original day after February");
        Check(Schedule.Next(new DateTime(2028, 1, 31, 9, 0, 0), "monthly", 31, new DateTime(2028, 2, 1)) == new DateTime(2028, 2, 29, 9, 0, 0), "Monthly reminder handles leap year");
        Note reminder = new Note { ReminderAt = jan31, Repeat = "daily", RepeatDay = 31 };
        Check(reminder.IsDue(jan31), "Reminder fires at exact due time");
        reminder.ReminderPending = true; Check(!reminder.IsDue(jan31), "Visible reminder is not emitted repeatedly");
        reminder.ReminderPending = false; reminder.SnoozeUntil = jan31.AddMinutes(10);
        Check(!reminder.IsDue(jan31) && reminder.IsDue(jan31.AddMinutes(10)), "Snooze suppresses original due time until snooze expires");
        reminder.Dismiss(jan31.AddMinutes(10)); Check(reminder.ReminderAt == jan31.AddDays(1) && reminder.SnoozeUntil == null, "Snoozed repeat keeps original daily schedule");
        reminder.Deleted = true; Check(!reminder.IsDue(jan31.AddDays(50)), "Trashed notes never notify");
        string legacy = Path.Combine(root, "legacy.json");
        File.WriteAllText(legacy, "{\"Version\":1,\"Notes\":[{\"Id\":\"legacy\",\"Title\":\"旧便签\",\"Body\":\"原文字\",\"Kind\":\"note\",\"Color\":\"cream\",\"Repeat\":\"none\",\"Todos\":[],\"Width\":340,\"Height\":420}]}");
        Note migrated = Store.Read(legacy).Notes.Single();
        Check(migrated.Transparency == 0 && migrated.Body == "原文字", "Old backups without transparency load unchanged and fully opaque");
        loaded.Data.Notes[0].Transparency = 65; loaded.Touch(null, null); loaded.Save();
        Store settingsReload = new Store(root); settingsReload.Load();
        Check(settingsReload.Data.Notes[0].Transparency == 65, "Per-note transparency survives restart");
        loaded.Export(export); Store destination = new Store(Path.Combine(root, "import-transparency")); destination.Load(); destination.Import(export);
        Check(destination.Data.Notes[0].Transparency == 65, "Backup export and import retain transparency");
        Document bounds = new Document(); bounds.Notes.Add(new Note { Transparency = 1000 }); bounds.Notes.Add(new Note { Transparency = -40 }); Store.Validate(bounds);
        Check(bounds.Notes[0].Transparency == 85 && bounds.Notes[1].Transparency == 0, "Imported transparency is clamped to supported limits");
        checks += ReminderTests.Run(root); checks += ReminderExperienceTests.Run(root);
        checks += BackupTests.Run(root);
        checks += ChecklistTests.Run(root);
        checks += TodoDateTests.Run(root);
        checks += TodoOverviewTests.Run(root);
        checks += AppearanceTests.Run(root);
        checks += ShortcutTests.Run(root);
        checks += WebDavTests.Run(root);
        checks += CloudBackupTests.Run(root);
        checks += StorageLimitTests.Run(root);
        MultiDayReminderTests.Run(root, Check);
        CombinationTests.Run(root, Check);
        V021Tests.Run(root, Check);
        V022Tests.Run(root, Check);
        string purgeRoot = Path.Combine(root, "trash-write-failure");
        Store purgeStore = new Store(purgeRoot); purgeStore.Load();
        Note active = purgeStore.Add("note");
        Note discarded = purgeStore.Add("note"); discarded.Deleted = true;
        Directory.CreateDirectory(purgeStore.FilePath);
        rejected = false;
        try { purgeStore.PurgeTrash(new[] { active, discarded }, null); } catch (IOException) { rejected = true; } catch (UnauthorizedAccessException) { rejected = true; }
        Check(rejected && purgeStore.Dirty && purgeStore.Data.Notes.Contains(discarded), "A failed trash purge preserves live objects and pending edits");
        Directory.Delete(purgeStore.FilePath);
        Check(purgeStore.PurgeTrash(new[] { active, discarded }, null) == 1 && Store.Read(purgeStore.FilePath).Notes.Single().Id == active.Id, "Trash purge ignores active notes and persists pending edits alongside removal");
        Console.WriteLine("All " + checks + " checks passed. Fixtures: " + root); return 0;
    }
}
