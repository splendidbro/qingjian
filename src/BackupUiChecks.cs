using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class BackupUiChecks
    {
        sealed class FakeStartup : IStartupRegistration
        {
            public string Command;
            public string Read(string name) { return Command; }
            public void Write(string name, string command) { Command = command; }
        }
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Backup UI: " + label); log.Add("PASS: " + label); }
        static void Layout(FrameworkElement root, int width = 660, int height = 690) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static T Tagged<T>(FrameworkElement root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static Button Button(FrameworkElement root, string label) { return UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, label)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
        static void Pump(Func<bool> complete)
        {
            if (complete()) return;
            DispatcherFrame frame = new DispatcherFrame(); DateTime until = DateTime.UtcNow.AddSeconds(20);
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += delegate { if (complete() || DateTime.UtcNow >= until) frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
            if (!complete()) throw new TimeoutException("Backup UI operation did not complete.");
        }
        static void Await(Task task) { Pump(() => task.IsCompleted); task.GetAwaiter().GetResult(); }
        public static string Run(string artifacts)
        {
            List<string> log = new List<string>();
            SynchronizationContext previous = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Store store = new Store(Path.Combine(artifacts, "settings-data")); store.Load(); Note original = store.Add("todo"); original.Title = "实验记录与计划"; original.Todos.Add(new Todo { Text = "检查测量结果", ReminderAt = DateTime.Now.AddDays(1), Repeat = "daily" }); store.Save();
            FakeStartup registration = new FakeStartup(); Controller c = new Controller(store, registration); MainWindow main = new MainWindow(c); c.Main = main;
            SettingsWindow settings = new SettingsWindow(c); BackupHistoryWindow history = null;
            try
            {
                FrameworkElement root = (FrameworkElement)settings.Content; Layout(root); TabControl tabs = Tagged<TabControl>(root, "settings-tabs");
                Tagged<CheckBox>(root, "startup").IsChecked = true; Tagged<CheckBox>(root, "sound").IsChecked = false;
                tabs.SelectedIndex = 1; Layout(root);
                Tagged<CheckBox>(root, "auto-backup").IsChecked = false;
                Check(!Tagged<TextBox>(root, "interval").IsEnabled && !Tagged<TextBox>(root, "retention").IsEnabled && Button(root, "立即备份").IsEnabled, "Turning off automatic backups disables schedule fields but leaves manual backup available", log);
                Tagged<TextBox>(root, "interval").Text = "3"; Tagged<TextBox>(root, "retention").Text = "14";
                tabs.SelectedIndex = 2; Layout(root); Tagged<TextBox>(root, "dav-url").Text = "https://example.invalid/dav/"; Tagged<TextBox>(root, "dav-user").Text = "my-account"; Tagged<TextBox>(root, "dav-folder").Text = "Qingjian/backups";
                Click(Button(root, "保存设置"));
                Check(!c.Settings.Current.AutoBackup && c.Settings.Current.IntervalDays == 3 && c.Settings.Current.RetentionDays == 14 && c.Settings.Current.LaunchAtLogin && !c.Settings.Current.ReminderSound && registration.Command.Contains("--background"), "Real settings controls save schedule, startup and sound together using injected registry", log);
                SettingsStore loaded = new SettingsStore(store.DirectoryPath); loaded.Load();
                Check(loaded.Current.WebDavUrl == "https://example.invalid/dav/" && loaded.Current.WebDavUser == "my-account", "Saving WebDAV settings persists configuration without starting verification", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "settings-webdav.png"));
                tabs.SelectedIndex = 3; Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "cloud-backup-default.png"));
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = true; Tagged<TextBox>(root, "cloud-interval").Text = "7"; Tagged<TextBox>(root, "cloud-retention").Text = "30";
                Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "cloud-backup-example.png"));
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = false;
                tabs.SelectedIndex = 1; Layout(root); Tagged<TextBox>(root, "interval").Text = "0"; Click(Button(root, "保存设置"));
                Check(c.Settings.Current.IntervalDays == 3 && UiChecks.Find<TextBlock>(root).Any(x => x.Text.Contains("1–365")), "Invalid interval reports an inline error and preserves saved settings", log); Tagged<TextBox>(root, "interval").Text = "3";
                Click(Button(root, "立即备份")); Check(c.BackupBusy && !Button(root, "保存设置").IsEnabled && !Button(root, "立即备份").IsEnabled, "Active backup disables conflicting settings and duplicate operations", log); Pump(() => !c.BackupBusy);
                Check(!c.BackupFailed && c.Backups.List(c.Settings.Current).Count == 1, "Manual backup button commits a readable snapshot while automatic backups are off", log);
                byte[] originalSnapshot = File.ReadAllBytes(c.Backups.List(c.Settings.Current)[0].Path);
                string occupied = Path.Combine(store.DirectoryPath, "occupied"); File.WriteAllText(occupied, "not a directory"); Tagged<TextBox>(root, "backup-directory").Text = occupied; Click(Button(root, "保存设置"));
                Click(Button(root, "立即备份")); Pump(() => !c.BackupBusy);
                Check(c.BackupFailed && c.BackupStatus.Contains("失败") && store.Data.Notes.Count == 1, "Invalid destination produces visible failure without changing notes", log);
                Task<int> failedRestore = c.RestoreBackupAsync(originalSnapshot, false); Pump(() => failedRestore.IsCompleted);
                Check(failedRestore.IsFaulted && store.Data.Notes.Count == 1, "Restore aborts before importing when the required safety backup fails", log); var observed = failedRestore.Exception;
                Tagged<TextBox>(root, "backup-directory").Clear(); Tagged<TextBox>(root, "retention").Text = "0"; Click(Button(root, "保存设置"));
                Click(Button(root, "立即备份")); Pump(() => !c.BackupBusy);
                Check(!c.BackupFailed && c.Settings.Current.RetentionDays == 0, "Manual retry clears failure status and unlimited retention saves from UI", log);

                history = new BackupHistoryWindow(c, count => true); FrameworkElement historyRoot = (FrameworkElement)history.Content; Layout(historyRoot, 760, 630);
                Await(history.ReloadAsync()); BackupEntry item = c.Backups.List(c.Settings.Current).First(); Await(history.PreviewAsync(item)); Layout(historyRoot, 760, 630);
                Check(Button(historyRoot, "恢复为副本").IsEnabled && UiChecks.Find<TextBlock>(historyRoot).Any(x => x.Text.Contains("实验记录与计划") && x.Text.Contains("条待办")), "History validates snapshot and previews titles, todo counts and reminders", log);
                Program.Render(historyRoot, 760, 630, Path.Combine(artifacts, "backup-history.png"));
                Click(Button(historyRoot, "恢复为副本")); Pump(() => !c.BackupBusy); Pump(() => UiChecks.Find<TextBlock>(historyRoot).Any(x => x.Text.Contains("已恢复 1 张副本")));
                Check(store.Data.Notes.Count == 2 && store.Data.Notes.Last().Todos[0].ReminderAt == null && original.Todos[0].ReminderAt.HasValue, "Restore button adds a copy with reminders off and preserves current reminder", log);
                Check(c.Backups.List(c.Settings.Current).Any(x => x.Kind == "restore" && Store.Read(x.Path).Notes.Count == 1), "Successful restore first saves the exact pre-restore content", log);
                string broken = Path.Combine(store.DirectoryPath, "invalid.json"); File.WriteAllText(broken, "broken"); Await(history.PreviewAsync(new BackupEntry { Path = broken, Kind = "manual" }));
                Check(!Button(historyRoot, "恢复为副本").IsEnabled && UiChecks.Find<TextBlock>(historyRoot).Any(x => x.Text.Contains("无法恢复")), "Unreadable snapshot disables restore without mutating notes", log);
                Store restart = new Store(store.DirectoryPath); restart.Load(); Check(restart.Data.Notes.Count == 2, "Restored copies survive restart", log);
                Tagged<CheckBox>(root, "auto-backup").IsChecked = true; Tagged<TextBox>(root, "retention").Text = "30"; Click(Button(root, "保存设置")); Pump(() => !c.BackupBusy);
                Check(c.Backups.List(c.Settings.Current).Any(x => x.Kind == "auto"), "Enabling automatic backup performs the first snapshot immediately", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "settings-local.png"));
                tabs.SelectedIndex = 0; Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "settings-general.png"));
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; if (history != null) history.Close(); settings.Close(); main.Close(); c.Dispose(); SynchronizationContext.SetSynchronizationContext(previous); }
        }
    }
}
