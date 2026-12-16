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
    internal static class WebDavUiChecks
    {
        sealed class Startup : IStartupRegistration { public string Read(string key) { return null; } public void Write(string key, string value) { throw new Exception("No real startup changes allowed"); } }
        sealed class Verifier : IWebDavVerifier
        {
            public int Calls;
            public WebDavOptions Options;
            public TaskCompletionSource<WebDavResult> Pending;
            public bool Cancelled;
            public Task<WebDavResult> VerifyAsync(WebDavOptions options, IProgress<string> progress, CancellationToken cancel)
            {
                Calls++; Options = options; Pending = new TaskCompletionSource<WebDavResult>(); Cancelled = false;
                cancel.Register(() => Cancelled = true); progress.Report("3/5 目录可用，正在上传随机测试文件…"); return Pending.Task;
            }
        }
        static T Tagged<T>(FrameworkElement root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static Button Button(FrameworkElement root, string text) { return UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, text)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
        static void Layout(FrameworkElement root) { root.Measure(new Size(660, 690)); root.Arrange(new Rect(0, 0, 660, 690)); root.UpdateLayout(); }
        static void Pump(Func<bool> done)
        {
            if (done()) return;
            DispatcherFrame frame = new DispatcherFrame(); DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += delegate { if (done() || DateTime.UtcNow >= deadline) frame.Continue = false; }; timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
            if (!done()) throw new TimeoutException("WebDAV UI did not finish");
        }
        static void Check(bool ok, string text, List<string> log) { if (!ok) throw new Exception("WebDAV UI: " + text); log.Add("PASS: " + text); }
        public static string Run(string artifacts)
        {
            SynchronizationContext previous = SynchronizationContext.Current; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "webdav-ui-data")); store.Load(); store.Add("note").Title = "验证保留的测试便签"; store.Save();
            byte[] notes = File.ReadAllBytes(store.FilePath); Controller c = new Controller(store, new Startup());
            AppSettings preferences = c.Settings.Current.Copy(); preferences.AutoBackup = false; c.Settings.Save(preferences);
            Verifier service = new Verifier(); SettingsWindow window = new SettingsWindow(c, service), reopened = null;
            try
            {
                FrameworkElement root = (FrameworkElement)window.Content; Layout(root); Tagged<TabControl>(root, "settings-tabs").SelectedIndex = 2; Layout(root);
                Click(Button(root, "验证服务器"));
                Check(service.Calls == 0 && Tagged<TextBlock>(root, "dav-status").Text.Contains("HTTPS"), "Missing endpoint is rejected inline without network calls", log);
                Click(Button(root, "填入坚果云地址")); Tagged<TextBox>(root, "dav-user").Text = "fixture-account";
                Check(Tagged<TextBox>(root, "dav-url").Text == "https://dav.jianguoyun.com/dav/" && Tagged<TextBox>(root, "dav-folder").Text == "Qingjian", "Provider preset fills only the address and preserves independent app directory", log);
                Click(Button(root, "验证服务器")); Check(service.Calls == 0 && Tagged<TextBlock>(root, "dav-status").Text.Contains("密码"), "Missing password cannot start verification", log);
                Tagged<TextBox>(root, "dav-url").Text = "https://example.invalid/dav/";
                Tagged<PasswordBox>(root, "dav-password").Password = "ui-fixture-secret";
                Click(Button(root, "验证服务器"));
                Check(service.Calls == 1 && service.Options.Password == "ui-fixture-secret" && c.Settings.Current.WebDavUrl == "", "Verify uses current unsaved controls without persisting configuration", log);
                Check(!Button(root, "验证服务器").IsEnabled && !Button(root, "保存设置").IsEnabled && !Tagged<TextBox>(root, "dav-url").IsEnabled && Button(root, "取消验证").IsEnabled, "Verification prevents duplicate submission and conflicting edits while exposing cancel", log);
                Click(Button(root, "验证服务器")); Check(service.Calls == 1, "Duplicate event cannot launch a second verification", log);
                Pump(() => Tagged<TextBlock>(root, "dav-status").Text.Contains("3/5"));
                service.Pending.SetResult(new WebDavResult { Success = true, Message = "验证成功：连接、目录、上传、读取和删除均通过；测试文件已清理。" }); Pump(() => Button(root, "验证服务器").IsEnabled);
                Check(Tagged<TextBlock>(root, "dav-status").Text.Contains("验证成功") && Button(root, "保存设置").IsEnabled, "Completed verification displays result and re-enables save", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "webdav-verified-fixture.png"));
                Click(Button(root, "保存设置")); Check(string.IsNullOrEmpty(c.Settings.Current.WebDavSecret), "Password is not persisted unless remember is selected", log);
                Tagged<CheckBox>(root, "dav-remember").IsChecked = true; Click(Button(root, "保存设置"));
                Check(WebDavPassword.Read(c.Settings.Current) == "ui-fixture-secret" && !File.ReadAllText(c.Settings.FilePath).Contains("ui-fixture-secret"), "Remember saves encrypted credentials through real settings UI", log);
                reopened = new SettingsWindow(c, service); FrameworkElement again = (FrameworkElement)reopened.Content; Layout(again); Tagged<TabControl>(again, "settings-tabs").SelectedIndex = 2; Layout(again);
                Check(Tagged<PasswordBox>(again, "dav-password").Password == "ui-fixture-secret" && Tagged<CheckBox>(again, "dav-remember").IsChecked == true, "Reopening settings loads saved password into masked input", log);
                Tagged<TextBox>(again, "dav-user").Text = "different-account";
                Check(Tagged<PasswordBox>(again, "dav-password").Password.Length == 0 && Tagged<TextBlock>(again, "dav-status").Text.Contains("重新输入"), "Changing account clears password before any request to a different identity", log);
                reopened.Close(); reopened = null;
                Tagged<TextBox>(root, "dav-folder").Text = "Qingjian/archive";
                Check(Tagged<TextBlock>(root, "dav-status").Text.Contains("重新验证"), "Changing target directory invalidates earlier verification result", log);
                Click(Button(root, "验证服务器")); Click(Button(root, "取消验证"));
                Check(service.Cancelled && !Button(root, "保存设置").IsEnabled, "Cancel requests cancellation while keeping save disabled during cleanup", log);
                service.Pending.SetResult(new WebDavResult { Cancelled = true, Message = "已取消验证。", CleanupWarning = "测试文件未确认清理：请检查 Qingjian/qingjian-verify-fixture.txt" }); Pump(() => Button(root, "验证服务器").IsEnabled);
                Check(Tagged<TextBlock>(root, "dav-status").Text.Contains("未确认清理"), "Cancelled verification still displays cleanup failure information", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "webdav-cleanup-warning-fixture.png"));
                Tagged<CheckBox>(root, "dav-remember").IsChecked = false; Click(Button(root, "保存设置")); Check(string.IsNullOrEmpty(c.Settings.Current.WebDavSecret), "Unchecking remember clears the active saved credential", log);
                Tagged<TextBox>(root, "dav-url").Text = "https://changed.invalid/dav/"; Check(Tagged<PasswordBox>(root, "dav-password").Password.Length == 0, "Changing endpoint clears password", log);
                Tagged<PasswordBox>(root, "dav-password").Password = "ui-fixture-secret"; Click(Button(root, "验证服务器"));
                bool closed = false; window.Closed += delegate { closed = true; }; DialogWindowChecks.ShowInvisible(window); DialogWindowChecks.CloseThroughCaption(window);
                Check(!closed && service.Cancelled, "Custom settings caption close requests cancellation and waits for verifier cleanup", log);
                service.Pending.SetResult(new WebDavResult { Cancelled = true, Message = "已取消验证。", CleanupWarning = "测试文件未确认清理。" }); Pump(() => Button(root, "验证服务器").IsEnabled);
                Check(!closed && UiChecks.Find<TextBlock>(root).Any(x => x.Text.Contains("请先查看 WebDAV")), "Cleanup failure after a close request keeps the warning visible", log);
                Click(Button(root, "验证服务器")); DialogWindowChecks.CloseThroughCaption(window);
                service.Pending.SetResult(new WebDavResult { Cancelled = true, Message = "已取消验证。" }); Pump(() => closed);
                Check(Tagged<PasswordBox>(root, "dav-password").Password.Length == 0, "Deferred close finishes and clears password control", log);
                Check(File.ReadAllBytes(store.FilePath).SequenceEqual(notes) && c.Backups.List(c.Settings.Current).Count == 0, "Server verification and credential saves do not mutate notes or trigger remote or local snapshots", log);
                return string.Join("\r\n", log);
            }
            finally { if (reopened != null) reopened.Close(); window.Close(); c.Dispose(); SynchronizationContext.SetSynchronizationContext(previous); }
        }
    }
}
