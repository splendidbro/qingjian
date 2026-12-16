using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Qingjian;

public static class BackupTests
{
    sealed class FakeStartup : IStartupRegistration
    {
        public Dictionary<string, string> Values = new Dictionary<string, string>();
        public bool Fail;
        public string Read(string key) { return Values.ContainsKey(key) ? Values[key] : null; }
        public void Write(string key, string command) { if (Fail) throw new IOException("registry unavailable"); if (command == null) Values.Remove(key); else Values[key] = command; }
    }
    static int count;
    static void Check(bool ok, string label) { if (!ok) throw new Exception("Backup FAIL: " + label); count++; Console.WriteLine("PASS: " + label); }
    static bool Reject(Action action) { try { action(); return false; } catch { return true; } }
    public static int Run(string parent)
    {
        count = 0; string root = Path.Combine(parent, "backup-tests"); Directory.CreateDirectory(root);
        SettingsStore settings = new SettingsStore(root); settings.Load(); AppSettings options = settings.Current;
        Check(options.AutoBackup && options.IntervalDays == 1 && options.RetentionDays == 30 && !options.LaunchAtLogin && options.ReminderSound, "Fresh settings use daily 30-day backups and opt-in startup");
        options.AutoBackup = false; options.IntervalDays = 7; options.RetentionDays = 0; options.WebDavUrl = "https://example.invalid/dav/"; options.WebDavUser = "test-user"; options.WebDavFolder = "Qingjian/backups";
        settings.Save(options); string id = options.BackupId; SettingsStore reloaded = new SettingsStore(root); reloaded.Load();
        Check(!reloaded.Current.AutoBackup && reloaded.Current.IntervalDays == 7 && reloaded.Current.RetentionDays == 0 && reloaded.Current.BackupId == id && reloaded.Current.WebDavUrl == options.WebDavUrl, "All backup controls and reserved WebDAV fields survive reload");
        AppSettings invalid = options.Copy(); invalid.IntervalDays = 0;
        Check(Reject(() => settings.Save(invalid)) && settings.Current.IntervalDays == 7, "Invalid backup interval is rejected without changing saved settings");
        invalid = options.Copy(); invalid.RetentionDays = -1; Check(Reject(() => invalid.Validate()), "Negative retention is rejected");
        invalid = options.Copy(); invalid.BackupDirectory = "relative-folder"; Check(Reject(() => invalid.Validate()), "Relative backup locations are rejected");
        invalid = options.Copy(); invalid.WebDavUrl = "https://name:secret@example.invalid/dav/"; Check(Reject(() => invalid.Validate()), "WebDAV reservation refuses credentials embedded in URL");
        invalid = options.Copy(); invalid.WebDavFolder = "../outside"; Check(Reject(() => invalid.Validate()), "WebDAV reservation refuses parent traversal");
        string partial = Path.Combine(root, "partial-settings"); Directory.CreateDirectory(partial); File.WriteAllText(Path.Combine(partial, "settings.json"), "{\"Version\":1}"); SettingsStore legacy = new SettingsStore(partial); legacy.Load();
        Check(legacy.Current.AutoBackup && legacy.Current.IntervalDays == 1 && legacy.Current.ReminderSound, "Missing setting fields receive safe versioned defaults");
        settings.Save(options); File.WriteAllText(settings.FilePath, "broken"); reloaded.Load();
        Check(reloaded.RecoveryMessage != null && reloaded.Current.BackupId == id && Directory.GetFiles(root, "settings.json.damaged-*").Length == 1, "Corrupt settings recover previous settings and preserve original");
        string corrupt = Path.Combine(root, "corrupt-settings"); Directory.CreateDirectory(corrupt); File.WriteAllText(Path.Combine(corrupt, "settings.json"), "broken"); SettingsStore bad = new SettingsStore(corrupt); bad.Load();
        Check(bad.RecoveryMessage != null && !bad.Current.AutoBackup && !bad.Current.LaunchAtLogin, "Unrecoverable settings disable automation pending user review");
        FakeStartup startup = new FakeStartup(); SettingsService service = new SettingsService(settings, startup, Path.Combine(root, "app with spaces.exe"), root);
        options.LaunchAtLogin = true; service.Apply(options); string name = SettingsService.StartupName(options);
        Check(startup.Read(name) == SettingsService.StartupCommand(Path.Combine(root, "app with spaces.exe"), root), "Enabling startup registers quoted executable with background and data path");
        SettingsService upgraded = new SettingsService(settings, startup, Path.Combine(root, "Qingjian-vNext.exe"), root); upgraded.RefreshStartupPath();
        Check(startup.Read(name).Contains("Qingjian-vNext.exe") && settings.Current.LaunchAtLogin, "A manual launch after upgrade refreshes the registered executable path");
        Check(SettingsService.StartupCommand(@"C:\a.exe", @"C:\").EndsWith("\"C:\\\\\""), "Startup command correctly escapes a root directory ending in backslash");
        options.LaunchAtLogin = false; service.Apply(options); Check(startup.Read(name) == null, "Disabling startup removes only app-owned entry");
        startup.Fail = true; options.LaunchAtLogin = true;
        Check(Reject(() => service.Apply(options)) && !settings.Current.LaunchAtLogin, "Registry failure leaves persisted settings unchanged"); startup.Fail = false;
        string blockedSettings = Path.Combine(root, "blocked-settings"); Directory.CreateDirectory(Path.Combine(blockedSettings, "settings.json")); SettingsStore cannotSave = new SettingsStore(blockedSettings);
        SettingsService rollback = new SettingsService(cannotSave, startup, Path.Combine(root, "other.exe"), root); AppSettings wantingStartup = cannotSave.Current.Copy(); wantingStartup.LaunchAtLogin = true;
        Check(Reject(() => rollback.Apply(wantingStartup)) && startup.Read(SettingsService.StartupName(wantingStartup)) == null, "Settings disk failure rolls back startup registration");
        LaunchOptions launch = LaunchOptions.Parse(new[] { "--background", "--data-dir", root }, "C:\\default");
        Check(launch.Background && launch.Directory == root && !LaunchOptions.Parse(new string[0], root).Background, "Startup supports silent launch while ordinary launch stays visible");
        Check(Reject(() => LaunchOptions.Parse(new[] { "--data-dir" }, root)), "Malformed startup arguments fail before touching data");

        string dataRoot = Path.Combine(root, "notes"); Store store = new Store(dataRoot); store.Load(); Note n = store.Add("todo"); n.Title = "实验清单"; n.Todos.Add(new Todo { Text = "整理数据", ReminderAt = DateTime.Now.AddDays(-1), Repeat = "daily" }); store.Save();
        BackupManager manager = new BackupManager(dataRoot); AppSettings config = new AppSettings { IntervalDays = 3, RetentionDays = 5 }; DateTime now = new DateTime(2026, 9, 8, 10, 30, 0, DateTimeKind.Utc);
        Check(manager.Due(config, now), "First enabled automatic backup is due");
        BackupResult first = manager.Run(config, store.Snapshot(), "auto", now);
        Check(File.Exists(first.Path) && Store.Read(first.Path).Notes[0].Todos[0].ReminderAt.HasValue && !first.Skipped, "Snapshot round-trips complete checklist and reminders");
        Check(!manager.Due(config, now.AddDays(3).AddSeconds(-1)) && manager.Due(config, now.AddDays(3)), "Backup interval uses elapsed days at the exact scheduled boundary");
        Check(new BackupManager(dataRoot).State.AutoFile == first.Path && !new BackupManager(dataRoot).Due(config, now.AddDays(1)), "Schedule and last successful snapshot survive restart");
        BackupResult unchanged = manager.Run(config, store.Snapshot(), "auto", now.AddDays(3));
        Check(unchanged.Skipped && manager.List(config).Count == 1 && !manager.Due(config, now.AddDays(4)), "Unchanged content skips duplicate and advances next check");
        BackupResult manual = manager.Run(config, store.Snapshot(), "manual", now.AddDays(4));
        Check(!manual.Skipped && manager.List(config).Count == 2, "Manual backup always writes its own retained snapshot");
        n.Body = "new data"; store.Touch(null, n); store.Save();
        BackupResult next = manager.Run(config, store.Snapshot(), "auto", now.AddDays(7));
        Check(!File.Exists(first.Path) && File.Exists(manual.Path) && File.Exists(next.Path), "Retention removes expired automatic files but retains manual snapshot");
        BackupResult sameLongAfter = manager.Run(config, store.Snapshot(), "auto", now.AddDays(100));
        Check(sameLongAfter.Skipped && File.Exists(next.Path), "Newest valid automatic snapshot remains even beyond retention when unchanged");
        AppSettings disabled = config.Copy(); disabled.AutoBackup = false;
        Check(!manager.Due(disabled, now.AddDays(200)), "Disabled automatic backups never become due");
        BackupResult onDemand = manager.Run(disabled, store.Snapshot(), "manual", now.AddDays(101));
        Check(File.Exists(onDemand.Path), "Manual backup still works when automatic backup is disabled");
        File.WriteAllText(next.Path, "corrupt"); BackupResult repaired = manager.Run(config, store.Snapshot(), "auto", now.AddDays(103));
        Check(!repaired.Skipped && Store.Read(repaired.Path).Notes.Count == 1 && File.Exists(next.Path), "Corrupted latest snapshot is replaced and damaged original is kept");
        File.Delete(repaired.Path); Check(manager.Due(config, now.AddDays(103).AddMinutes(1)), "Missing latest automatic snapshot requests immediate replacement");
        AppSettings newDir = config.Copy(); newDir.BackupDirectory = Path.Combine(root, "external-local-backups");
        Check(manager.Due(newDir, now.AddDays(104)), "Changing destination triggers a snapshot for the new directory");
        manager.Run(newDir, store.Snapshot(), "auto", now.AddDays(104));
        Check(manager.List(newDir).Count == 1 && File.Exists(manual.Path), "New destination works while old destination files remain intact");
        string unsafeFile = Path.Combine(newDir.BackupDirectory, "notes.json"); File.WriteAllText(unsafeFile, "unrelated");
        AppSettings otherOwner = newDir.Copy(); otherOwner.BackupId = Guid.NewGuid().ToString("N"); BackupManager other = new BackupManager(Path.Combine(root, "another-instance")); other.Run(otherOwner, store.Snapshot(), "auto", now.AddDays(-100)); string foreign = other.List(otherOwner)[0].Path;
        n.Body += " again"; store.Touch(null, n); manager.Run(newDir, store.Snapshot(), "auto", now.AddDays(120));
        Check(File.ReadAllText(unsafeFile) == "unrelated" && File.Exists(foreign), "Retention cannot touch unrelated files or another instance's snapshots");
        AppSettings forever = newDir.Copy(); forever.RetentionDays = 0; n.Body += " forever"; store.Touch(null, n); string retained = manager.Run(forever, store.Snapshot(), "auto", now.AddDays(121)).Path;
        n.Body += " later"; store.Touch(null, n); manager.Run(forever, store.Snapshot(), "auto", now.AddDays(500));
        Check(File.Exists(retained), "Zero-day retention preserves all automatic snapshots");
        AppSettings impossible = config.Copy(); impossible.BackupDirectory = Path.Combine(root, "not-a-directory"); File.WriteAllText(impossible.BackupDirectory, "occupied"); string lastGood = manager.State.LastFile;
        Check(Reject(() => manager.Run(impossible, store.Snapshot(), "manual", now.AddDays(501))) && manager.State.LastFile == lastGood, "Failed backup does not advance successful state or prune previous files");
        Check(Reject(() => manager.Run(config, new byte[] { 1, 2, 3 }, "manual", now)) && manager.State.LastFile == lastGood, "Invalid snapshot fails validation before any backup is written");
        string missingState = Path.Combine(root, "reconstruct-state"); Directory.CreateDirectory(missingState); File.WriteAllText(Path.Combine(missingState, "backup-state.json"), "broken");
        Check(new BackupManager(missingState).Due(config, now), "Corrupt schedule state safely falls back to taking a new snapshot");

        byte[] before = store.Snapshot(); int beforeCount = store.Data.Notes.Count; string oldId = n.Id;
        store.ImportSnapshot(before, false); Note copy = store.Data.Notes.Last();
        Check(store.Data.Notes.Count == beforeCount + 1 && store.Data.Notes.First().Id == oldId && copy.Id != oldId && !copy.Floating, "Restore appends copies without modifying current notes or opening desktop windows");
        Check(!copy.Todos[0].ReminderAt.HasValue && n.Todos[0].ReminderAt.HasValue, "Default restore clears copied reminders and preserves existing schedules");
        store.ImportSnapshot(before, true); Check(store.Data.Notes.Last().Todos[0].ReminderAt.HasValue && !store.Data.Notes.Last().Todos[0].ReminderPending, "Opt-in restore includes reminder schedules without stuck pending state");
        string cannotRestore = Path.Combine(root, "cannot-restore"); Store denied = new Store(cannotRestore); denied.Load(); denied.Add("note"); Directory.CreateDirectory(denied.FilePath);
        Check(Reject(() => denied.ImportSnapshot(before, false)) && denied.Data.Notes.Count == 1, "Restore write failure leaves in-memory notes unchanged");
        Check(Directory.GetFiles(dataRoot, "*.partial", SearchOption.AllDirectories).Length == 0, "Snapshot commits leave no partial files behind");
        return count;
    }
}
