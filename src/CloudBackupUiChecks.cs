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
    internal static class CloudBackupUiChecks
    {
        sealed class Startup : IStartupRegistration { public string Read(string name) { return null; } public void Write(string name, string command) { throw new Exception("Unexpected startup mutation"); } }
        sealed class Remote : ICloudBackupClient
        {
            public int Writes, Opens;
            public bool Fail;
            public TaskCompletionSource<bool> Gate = new TaskCompletionSource<bool>();
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            public Task Initialize(CancellationToken token) { token.ThrowIfCancellationRequested(); Interlocked.Increment(ref Opens); return Task.FromResult(0); }
            public Task<CloudFile> Read(string name, CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.FromResult(Files.ContainsKey(name) ? new CloudFile { Bytes = Files[name], ETag = "\"fixture\"" } : null); }
            public async Task Write(string name, byte[] bytes, CancellationToken token)
            {
                Interlocked.Increment(ref Writes);
                using (token.Register(() => Gate.TrySetCanceled())) await Gate.Task.ConfigureAwait(false);
                token.ThrowIfCancellationRequested(); if (Fail) throw new IOException("模拟断网"); Files[name] = bytes;
            }
            public Task<List<string>> List(CancellationToken token) { return Task.FromResult(Files.Keys.ToList()); }
            public Task Delete(string name, string etag, CancellationToken token) { throw new Exception("Fresh fixture must not be deleted"); }
            public void Dispose() { }
        }
        static T Tagged<T>(FrameworkElement root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static Button Button(FrameworkElement root, string label) { return UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, label)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
        static void Layout(FrameworkElement root) { root.Measure(new Size(660, 690)); root.Arrange(new Rect(0, 0, 660, 690)); root.UpdateLayout(); }
        static void Pump(Func<bool> complete)
        {
            if (complete()) return; DispatcherFrame frame = new DispatcherFrame(); DateTime until = DateTime.UtcNow.AddSeconds(10);
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) }; timer.Tick += delegate { if (complete() || DateTime.UtcNow >= until) frame.Continue = false; };
            timer.Start(); Dispatcher.PushFrame(frame); timer.Stop(); if (!complete()) throw new TimeoutException("Cloud UI operation did not complete");
        }
        static void Await(Task task) { Pump(() => task.IsCompleted); task.GetAwaiter().GetResult(); }
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Cloud UI: " + label); log.Add("PASS: " + label); }
        public static string Run(string artifacts)
        {
            List<string> log = new List<string>(); SynchronizationContext previous = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Store store = new Store(Path.Combine(artifacts, "cloud-ui-data")); store.Load(); store.Add("todo").Title = "仅用于模拟云备份的清单"; store.Save(); byte[] original = File.ReadAllBytes(store.FilePath);
            Remote remote = new Remote(); Controller c = new Controller(store, new Startup(), options => remote);
            AppSettings preferences = c.Settings.Current.Copy(); preferences.AutoBackup = false; preferences.WebDavBackupPlanned = true; c.Settings.Save(preferences);
            SettingsWindow window = new SettingsWindow(c);
            try
            {
                FrameworkElement root = (FrameworkElement)window.Content; Layout(root); TabControl tabs = Tagged<TabControl>(root, "settings-tabs"); tabs.SelectedIndex = 3; Layout(root);
                Check(Tagged<CheckBox>(root, "cloud-enabled").IsChecked == false && !Tagged<TextBox>(root, "cloud-interval").IsEnabled && remote.Opens == 0, "Old saved plan remains off in the actual cloud backup switch", log);
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = true; Tagged<TextBox>(root, "cloud-interval").Text = "3"; Tagged<TextBox>(root, "cloud-retention").Text = "0";
                Check(Tagged<TextBlock>(root, "cloud-plan-summary").Text.Contains("永久"), "Retention zero is visibly explained as keeping history forever", log);
                Click(Button(root, "保存设置")); Check(!c.Settings.Current.WebDavAutoBackup && remote.Opens == 0 && UiChecks.Find<TextBlock>(root).Any(x => x.Text.Contains("勾选记住密码")), "Enable without saved credentials is rejected without starting network activity", log);
                tabs.SelectedIndex = 2; Layout(root); Tagged<TextBox>(root, "dav-url").Text = "https://example.invalid/dav/"; Tagged<TextBox>(root, "dav-user").Text = "fixture-account"; Tagged<PasswordBox>(root, "dav-password").Password = "fixture-password"; Tagged<CheckBox>(root, "dav-remember").IsChecked = true;
                tabs.SelectedIndex = 3; Layout(root); Click(Button(root, "保存设置")); Pump(() => remote.Writes == 1);
                Check(c.CloudBackupBusy && c.Settings.Current.WebDavAutoBackup && !c.Settings.Current.AutoBackup && c.Settings.Current.WebDavIntervalDays == 3 && c.Settings.Current.IntervalDays == 1, "Explicit enable and save starts cloud upload with schedule independent from local backup", log);
                Check(!Button(root, "保存设置").IsEnabled && Tagged<Button>(root, "cloud-cancel").IsEnabled, "Active cloud upload prevents conflicting saves and exposes cancellation", log);
                remote.Gate.SetResult(true); Pump(() => !c.CloudBackupBusy);
                Check(!c.CloudBackupFailed && c.CloudBackupStatus.Contains("已完成") && remote.Files.Count == 1 && remote.Files.Values.Single().SequenceEqual(original), "Actual controller shows successful simulated upload and preserves exact snapshot contents", log);
                SettingsStore reload = new SettingsStore(store.DirectoryPath); reload.Load(); Check(reload.Current.WebDavAutoBackup && reload.Current.WebDavIntervalDays == 3 && reload.Current.WebDavRetentionDays == 0, "Automatic cloud switch and schedule survive settings reload", log);
                Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "cloud-backup-success-fixture.png"));
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = false; Click(Button(root, "保存设置")); int attempts = remote.Opens;
                Await(c.CheckCloudBackupAsync(DateTime.UtcNow.AddDays(10))); Check(!c.Settings.Current.WebDavAutoBackup && remote.Opens == attempts && remote.Files.Count == 1, "Disable and save stops future cloud operations without deleting backups", log);
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = true; Click(Button(root, "保存设置")); remote.Fail = true; remote.Files.Clear();
                DateTime later = DateTime.UtcNow.AddDays(4); Await(c.CheckCloudBackupAsync(later));
                Check(c.CloudBackupFailed && c.CloudBackupStatus.Contains("模拟断网") && c.CloudBackupStatus.Contains("30 分钟"), "Cloud failure is visible with a scheduled retry while application remains usable", log);
                attempts = remote.Opens; Await(c.CheckCloudBackupAsync(later.AddMinutes(1))); Check(remote.Opens == attempts, "Repeated timer checks respect the 30 minute failure retry delay", log);
                Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "cloud-backup-failure-fixture.png"));
                remote.Fail = false; remote.Gate = new TaskCompletionSource<bool>(); Task pending = c.CheckCloudBackupAsync(later.AddMinutes(31)); Pump(() => c.CloudBackupBusy && remote.Writes >= 3);
                Click(Tagged<Button>(root, "cloud-cancel")); Await(pending);
                Check(!c.CloudBackupBusy && c.CloudBackupStatus.Contains("取消") && Button(root, "保存设置").IsEnabled, "Cancellation completes without blocking the UI or losing save access", log);
                Tagged<CheckBox>(root, "cloud-enabled").IsChecked = false; Click(Button(root, "保存设置"));
                Check(File.ReadAllBytes(store.FilePath).SequenceEqual(original) && c.Backups.List(c.Settings.Current).Count == 0, "Cloud success, failure and cancellation never alter source notes or enable local backups", log);
                return string.Join("\r\n", log);
            }
            finally { c.CancelCloudBackup(); Pump(() => !c.CloudBackupBusy); window.Close(); c.Dispose(); SynchronizationContext.SetSynchronizationContext(previous); }
        }
    }
}
