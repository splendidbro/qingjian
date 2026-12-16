using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class V022Checks
    {
        sealed class MockCloudClient : ICloudBackupClient
        {
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            public Task Initialize(CancellationToken cancel) { return Task.FromResult(0); }
            public Task<CloudFile> Read(string name, CancellationToken cancel)
            {
                byte[] data;
                return Task.FromResult(Files.TryGetValue(name, out data) ? new CloudFile { Bytes = data, ETag = "\"v1\"" } : null);
            }
            public Task Write(string name, byte[] bytes, CancellationToken cancel) { Files[name] = bytes; return Task.FromResult(0); }
            public Task<List<string>> List(CancellationToken cancel) { return Task.FromResult(Files.Keys.ToList()); }
            public Task Delete(string name, string etag, CancellationToken cancel) { Files.Remove(name); return Task.FromResult(0); }
            public void Dispose() { }
        }

        static void Check(bool ok, string label, List<string> log)
        { if (!ok) throw new Exception("v0.22 UI: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement
        { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, double w = 1120, double h = 720)
        { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }
        static void Pump(Func<bool> complete)
        {
            if (complete()) return;
            DispatcherFrame frame = new DispatcherFrame();
            DateTime until = DateTime.UtcNow.AddSeconds(10);
            DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += delegate { if (complete() || DateTime.UtcNow >= until) frame.Continue = false; };
            timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
            if (!complete()) throw new TimeoutException("v0.22 async UI check timed out");
        }
        static void Await(Task task) { Pump(() => task.IsCompleted); task.GetAwaiter().GetResult(); }

        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());

            Store store = new Store(Path.Combine(artifacts, "v022-data"));
            store.Load();
            MockCloudClient remote = new MockCloudClient();
            Controller c = new Controller(store, new FixtureShortcutStartup(), o => remote);
            c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;

            NoteCategory work = store.AddCategory("产品迭代");
            NoteCategory personal = store.AddCategory("个人事务");

            Note pinnedNote = store.Add("note");
            pinnedNote.Title = "v0.22 架构与设计文档";
            pinnedNote.Body = "详细规范请见 https://qingjian.example.com/spec/v022 与 https://github.com/example/qingjian。\n支持 Ctrl+点击直接打开链接。";
            pinnedNote.Updated = DateTime.Now.AddHours(-3);
            pinnedNote.ListPinned = true;
            store.SetNoteCategory(pinnedNote, work.Id);

            Note newerNote = store.Add("note");
            newerNote.Title = "会议随手记";
            newerNote.Body = "确认四象限与月历视觉对齐。";
            newerNote.Updated = DateTime.Now;
            store.SetNoteCategory(newerNote, personal.Id);

            Note todoNote = store.Add("todo");
            todoNote.Title = "本周冲刺清单";
            todoNote.Updated = DateTime.Now.AddMinutes(-10);
            store.SetNoteCategory(todoNote, work.Id);
            Todo q1 = new Todo { Text = "修复生产环境多屏坐标偏移", Quadrant = 1, DueDate = DateTime.Today };
            Todo q2 = new Todo { Text = "规划季度产品路线图", Quadrant = 2, DueDate = DateTime.Today.AddDays(2) };
            Todo q3 = new Todo { Text = "回复外部合作咨询邮件", Quadrant = 3, DueDate = DateTime.Today };
            Todo q4 = new Todo { Text = "整理归档历史截图", Quadrant = 4 };
            Todo doneTodo = new Todo { Text = "已完成的历史任务", Done = true };
            Todo unassigned = new Todo { Text = "待分配象限的新想法", DueDate = DateTime.Today.AddDays(1) };
            todoNote.Todos.Add(q1); todoNote.Todos.Add(q2); todoNote.Todos.Add(q3); todoNote.Todos.Add(q4);
            todoNote.Todos.Add(doneTodo); todoNote.Todos.Add(unassigned);
            store.Save();

            MainWindow main = c.Main = new MainWindow(c);
            FrameworkElement root = (FrameworkElement)main.Content;
            CombinationWindow combo = null;
            ReminderDialog reminderDialog = null;
            CloudHistoryWindow cloudWin = null;
            StickyWindow sticky = null;

            try
            {
                Layout(root);

                // 1. List pinning keeps older pinned note at top + clickable link chips
                ListBox list = Tagged<ListBox>(root, "main-note-list");
                Check(list.Items.Count == 3 && ReferenceEquals(((ListBoxItem)list.Items[0]).Tag, pinnedNote),
                    "List-pinned note stays at the top of the list ahead of newer unpinned notes", log);

                main.SelectNote(pinnedNote); Layout(root);
                EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                List<string> opened = new List<string>();
                editor.OpenUrlAction = url => opened.Add(url);
                WrapPanel linkStrip = Tagged<WrapPanel>(editor, "link-strip");
                List<Button> linkChips = UiChecks.Find<Button>(linkStrip).Where(b => object.Equals(b.Tag, "detected-link")).ToList();
                Check(linkStrip.Visibility == Visibility.Visible && linkChips.Count == 2,
                    "Editor detects URLs in note body and renders clickable link chips", log);
                Click(linkChips[0]);
                Check(opened.Count == 1 && opened[0] == "https://qingjian.example.com/spec/v022",
                    "Clicking a detected link chip dispatches the exact URL", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v022-links-pin.png"));

                // 2. Clear completed todos + checklist quadrant badge
                main.SelectNote(todoNote); Layout(root);
                List<TextBlock> qBadges = UiChecks.Find<TextBlock>(editor).Where(b => object.Equals(b.Tag, "todo-quadrant-tag") && b.Visibility == Visibility.Visible).ToList();
                Check(qBadges.Count == 4, "Checklist editor displays Q1-Q4 quadrant pills for tagged todos", log);
                int cleared = editor.ClearCompletedTodos();
                Layout(root);
                Check(cleared == 1 && !todoNote.Todos.Contains(doneTodo) && todoNote.RemovedTodos.Any(r => r.Item.Text == "已完成的历史任务"),
                    "ClearCompletedTodos removes finished items into recoverable RemovedTodos history", log);

                // 3. Calendar month view + lunar labels + quick add
                Click(Tagged<Button>(root, "日历视图")); Layout(root);
                CalendarPanel cal = UiChecks.Find<CalendarPanel>(root).Single();
                Check(cal.Visibility == Visibility.Visible && cal.SelectedDate == DateTime.Today,
                    "Calendar view opens on today with monthly grid visible", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v022-calendar.png"));
                TextBox quickAdd = Tagged<TextBox>(cal, "cal-quick-add");
                quickAdd.Text = "月历快捷新增事项";
                Button quickBtn = Tagged<Button>(cal, "cal-quick-add-btn");
                Click(quickBtn); Layout(root);
                Check(store.Data.Notes.Any(n => n.Kind == "todo" && n.Todos.Any(t => t.Text == "月历快捷新增事项" && t.DueDate == DateTime.Today)),
                    "Calendar quick-add creates a todo bound to the selected date", log);

                // 4. Quadrant 2x2 view + quick assign from unassigned strip
                Click(Tagged<Button>(root, "四象限")); Layout(root);
                QuadrantPanel quad = UiChecks.Find<QuadrantPanel>(root).Single();
                Check(quad.Visibility == Visibility.Visible && Tagged<Border>(quad, "quadrant-1") != null && Tagged<Border>(quad, "quadrant-4") != null,
                    "Quadrant view displays all four Eisenhower matrix quadrants", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v022-quadrant.png"));
                int q1Before = store.Data.Notes.SelectMany(n => n.Todos).Count(t => t.Quadrant == 1);
                Button assignBtn = UiChecks.Find<Button>(quad).First(b => object.Equals(b.Tag, "assign-q1"));
                Click(assignBtn); Layout(root);
                Check(store.Data.Notes.SelectMany(n => n.Todos).Count(t => t.Quadrant == 1) == q1Before + 1, "Quick-assigning from the unassigned strip moves the todo into Q1", log);

                // Switch back to all notes for subsequent checks
                Click(Tagged<Button>(root, "所有便签")); Layout(root);

                // 5. CombinationWindow custom category filter + edge hide
                combo = new CombinationWindow(c);
                FrameworkElement cr = (FrameworkElement)combo.Content;
                Layout(cr, 560, 460);
                ComboBox comboFilter = Tagged<ComboBox>(cr, "combination-filter");
                Check(comboFilter.Items.Count == 5, "CombinationWindow filter includes all/note/todo plus 2 custom categories", log);
                comboFilter.SelectedIndex = 3; // work category
                Layout(cr, 560, 460);
                ListBox comboList = Tagged<ListBox>(cr, "combination-list");
                Check(store.Data.Combination.Filter == "cat:" + work.Id && comboList.Items.Count == 2,
                    "Selecting a custom category in CombinationWindow filters its list accurately", log);
                Button edgeBtn = Tagged<Button>(cr, "combination-edge-hide");
                Click(edgeBtn);
                Check(store.Data.Combination.EdgeHide, "CombinationWindow edge-hide toggle persists to CombinationState", log);
                Program.Render(cr, 560, 460, Path.Combine(artifacts, "v022-combination-cat.png"));

                // 6. ReminderDialog interval_days & lunar_yearly
                reminderDialog = new ReminderDialog(pinnedNote, store);
                FrameworkElement rr = (FrameworkElement)reminderDialog.Content;
                Layout(rr, 460, 560);
                ComboBox repeatBox = Tagged<ComboBox>(rr, "reminder-repeat");
                Check(repeatBox.Items.Count == 10, "ReminderDialog exposes all 10 repeat modes including interval, yearly, and lunar yearly", log);
                repeatBox.SelectedIndex = 7; // interval_days
                Layout(rr, 460, 560);
                TextBox intervalBox = Tagged<TextBox>(rr, "reminder-interval-days");
                intervalBox.Text = "4";
                Check(Tagged<FrameworkElement>(rr, "reminder-interval-panel").Visibility == Visibility.Visible,
                    "Selecting interval_days reveals the custom N-day input row", log);
                repeatBox.SelectedIndex = 9; // lunar_yearly
                Layout(rr, 460, 560);
                TextBlock lunarHint = Tagged<TextBlock>(rr, "reminder-lunar-hint");
                Check(lunarHint.Visibility == Visibility.Visible && lunarHint.Text.Contains("农历"),
                    "Selecting lunar_yearly displays live Chinese lunar date preview", log);
                Program.Render(rr, 460, 560, Path.Combine(artifacts, "v022-reminder-lunar.png"));

                // 7. CloudHistoryWindow with mock WebDAV client
                AppSettings s = c.Settings.Current.Copy();
                s.WebDavUrl = "https://example.invalid/dav/";
                s.WebDavUser = "v022-user";
                s.WebDavFolder = "Qingjian";
                s.WebDavSecret = WebDavPassword.Protect(s, "v022-secret");
                c.Settings.Save(s);

                Store cloudSnapStore = new Store(Path.Combine(artifacts, "v022-cloud-src"));
                cloudSnapStore.Load();
                Note cn = cloudSnapStore.Add("note"); cn.Title = "来自云端的历史便签"; cn.Body = "这条记录保存在 WebDAV 快照中。";
                Note ct = cloudSnapStore.Add("todo"); ct.Title = "云端清单"; ct.Todos.Add(new Todo { Text = "验证云端恢复" });
                byte[] remoteBytes = cloudSnapStore.Snapshot();
                string snapName1 = "qingjian-" + s.BackupId + "-cloud-auto-20260415T100000000Z-11111111111111111111111111111111.json";
                string snapName2 = "qingjian-otherpc-cloud-auto-20260410T090000000Z-22222222222222222222222222222222.json";
                remote.Files[snapName1] = remoteBytes;
                remote.Files[snapName2] = remoteBytes;

                cloudWin = new CloudHistoryWindow(c, count => true);
                FrameworkElement hr = (FrameworkElement)cloudWin.Content;
                Layout(hr, 780, 660);
                Await(cloudWin.ReloadAsync());
                Layout(hr, 780, 660);
                ListBox cloudList = Tagged<ListBox>(hr, "cloud-history-list");
                TextBlock cloudPreview = Tagged<TextBlock>(hr, "cloud-history-preview");
                Button cloudRestore = Tagged<Button>(hr, "cloud-history-restore");
                Check(cloudList.Items.Count == 2 && cloudPreview.Text.Contains("来自云端的历史便签") && cloudRestore.IsEnabled,
                    "CloudHistoryWindow lists remote snapshots, downloads preview, and enables restore", log);
                Program.Render(hr, 780, 660, Path.Combine(artifacts, "v022-cloud-history.png"));

                int beforeCount = store.Data.Notes.Count;
                Await(cloudWin.RestoreAsync());
                Check(store.Data.Notes.Count == beforeCount + 2 && store.Data.Notes.Any(n => n.Title == "来自云端的历史便签") && c.Backups.List(c.Settings.Current).Count >= 1,
                    "Restoring from CloudHistoryWindow imports copies and creates a pre-restore local safety backup", log);

                // 8. Multi-monitor / wake-from-sleep screen clamping recovery
                sticky = new StickyWindow(c, pinnedNote);
                sticky.Left = -9999; sticky.Top = -9999;
                sticky.ClampToScreen();
                Rect bounds = DesktopNative.WorkArea(sticky, null);
                Check(sticky.Left >= bounds.Left - 1 && sticky.Top >= bounds.Top - 1,
                    "StickyWindow.ClampToScreen pulls off-screen coordinates back inside work area bounds", log);
                c.HandleDisplayChanged();
                c.HandlePowerResume();
                Check(true, "Controller display-change and power-resume handlers execute cleanly without errors", log);

                // 9. Fluent delete confirmation dialog visual & controls check
                FluentDialog deleteDialog = new FluentDialog("确认删除", "永久删除「旧会议纪要」？", "删除后无法从回收站恢复。", "trash", "永久删除", "取消", true);
                try
                {
                    FrameworkElement dr = (FrameworkElement)deleteDialog.Content;
                    Layout(dr, 400, 196);
                    Check(Tagged<TextBlock>(dr, "fluent-dialog-heading").Text.Contains("永久删除")
                        && Tagged<Button>(dr, "fluent-dialog-confirm").Content.Equals("永久删除")
                        && Tagged<Button>(dr, "fluent-dialog-cancel").Content.Equals("取消"),
                        "FluentDialog renders styled confirmation controls for permanent trash deletion", log);
                    Program.Render(dr, 400, 196, Path.Combine(artifacts, "v022-delete-dialog.png"));
                }
                finally { deleteDialog.Close(); }

                return string.Join("\r\n", log);
            }
            finally
            {
                Ui.ApplyTheme(false);
                c.Exiting = true;
                if (sticky != null) sticky.Close();
                if (cloudWin != null) cloudWin.Close();
                if (reminderDialog != null) reminderDialog.Close();
                if (combo != null) combo.Close();
                main.Close();
                c.Dispose();
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }
    }
}
