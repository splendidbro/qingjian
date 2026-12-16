using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Qingjian
{
    public sealed partial class Controller : IDisposable
    {
        public readonly Store Store;
        internal readonly DockManager Docking;
        public readonly SettingsStore Settings;
        public readonly SettingsService Preferences;
        public readonly BackupManager Backups;
        public readonly CloudBackupManager CloudBackups;
        public bool CloudBackupBusy { get; private set; }
        public bool CloudBackupFailed { get; private set; }
        public string CloudBackupStatus { get; private set; }
        DateTime lastCloudAttempt = DateTime.MinValue;
        Task cloudOperation;
        CancellationTokenSource cloudCancellation;
        public bool BackupBusy { get; private set; }
        public string BackupStatus { get; private set; }
        public bool BackupFailed { get; private set; }
        public event Action BackupChanged;
        readonly DispatcherTimer backupTimer;
        DateTime lastBackupAttempt = DateTime.MinValue;
        Task activeOperation;
        bool quitting;
        public MainWindow Main;
        public bool Exiting;
        readonly Dictionary<string, StickyWindow> sticky = new Dictionary<string, StickyWindow>();
        readonly DispatcherTimer saveTimer;
        readonly DispatcherTimer reminderTimer;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        ReminderWindow reminders;
        bool trayExplained;
        bool saveErrorShown;
        public Controller(Store store, IStartupRegistration startup = null, Func<WebDavOptions, ICloudBackupClient> cloudFactory = null)
        {
            Store = store;
            Docking = new DockManager(store);
            Settings = new SettingsStore(store.DirectoryPath); Settings.Load();
            Preferences = new SettingsService(Settings, startup ?? new WindowsStartupRegistration(), System.Reflection.Assembly.GetExecutingAssembly().Location, store.DirectoryPath);
            Backups = new BackupManager(store.DirectoryPath);
            CloudBackups = new CloudBackupManager(store.DirectoryPath, cloudFactory);
            CloudBackupStatus = CloudBackups.State.LastSuccessUtc.HasValue ? "最近成功上传 · " + CloudBackups.State.LastSuccessUtc.Value.ToLocalTime().ToString("MM-dd HH:mm") : "尚无成功的云端备份";
            BackupStatus = Backups.State.LastSuccessUtc.HasValue ? "上次备份 · " + Backups.State.LastSuccessUtc.Value.ToLocalTime().ToString("MM-dd HH:mm") : "还没有快照备份";
            backupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; backupTimer.Tick += delegate { TryAutoBackup(); TryCloudAutoBackup(); };
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; saveTimer.Tick += delegate { saveTimer.Stop(); SaveNow(); };
            Store.Changed += Changed;
            reminderTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; reminderTimer.Tick += delegate { CheckReminders(); if (Store.Dirty) SaveNow(); };
        }
        void Changed(object source) { ScheduleSave(); if (reminders != null && reminders.IsVisible) reminders.Refresh(); }
        internal void ScheduleSave() { saveTimer.Stop(); saveTimer.Start(); }
        bool systemEventsHooked;
        public void Start(bool background = false)
        {
            Ui.ApplyTheme(AppThemeLogic.ResolveDark(Settings.Current.ThemeMode));
            if (!systemEventsHooked)
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
                systemEventsHooked = true;
            }
            trayIcon = Icons.CreateTrayIcon();
            tray = new Forms.NotifyIcon { Text = "轻笺 · 本地便签与提醒", Icon = trayIcon, Visible = true };
            tray.ContextMenuStrip = CreateTrayMenu();
            tray.DoubleClick += delegate { ShowMain(null); }; tray.BalloonTipClicked += delegate { if (reminders != null && ReminderEngine.Pending(Store.Data).Count > 0) { reminders.Show(); reminders.Activate(); } else ShowMain(null); };
            InitializeShortcuts();
            if (ShortcutError) tray.ShowBalloonTip(6000, "全局快捷键未启用", "组合键可能已被占用，请到「设置与备份 → 常规」修改。便签和提醒仍可正常使用。", Forms.ToolTipIcon.Warning);
            foreach (Note n in Store.Data.Notes.Where(n => n.Floating && !n.Deleted).ToList()) OpenSticky(n, !background);
            if (Store.Data.Combination != null && Store.Data.Combination.Open) ShowCombination(!background);
            reminderTimer.Start(); CheckReminders();
            try { Settings.Save(Settings.Current); Preferences.RefreshStartupPath(); }
            catch (Exception ex) { Settings.Current.AutoBackup = Settings.Current.WebDavAutoBackup = false; BackupFailed = true; BackupStatus = "设置或自启更新失败：" + ex.Message; NotifyBackup(); }
            backupTimer.Start(); TryAutoBackup(); TryCloudAutoBackup();
        }
        public void ShowSettings() { ShowMain(null); new SettingsWindow(this) { Owner = Main }.ShowDialog(); }
        public void ApplySettings(AppSettings settings)
        {
            if (BackupBusy || CloudBackupBusy) throw new InvalidOperationException("备份操作正在执行，请稍后保存设置；云端操作可先取消。");
            if (Shortcuts == null) Preferences.Apply(settings); else { Shortcuts.Apply(settings, delegate { Preferences.Apply(settings); }); RefreshShortcutStatus(); }
            Ui.ApplyTheme(AppThemeLogic.ResolveDark(settings.ThemeMode));
            if (reminders != null) reminders.Refresh();
            lastBackupAttempt = lastCloudAttempt = DateTime.MinValue; NotifyBackup(); TryAutoBackup(); TryCloudAutoBackup();
        }
        void NotifyBackup() { Action changed = BackupChanged; if (changed != null) changed(); }
        async void TryCloudAutoBackup() { await CheckCloudBackupAsync(DateTime.UtcNow); }
        internal Task CheckCloudBackupAsync(DateTime now)
        {
            if (Exiting || quitting || CloudBackupBusy || !Settings.Current.WebDavAutoBackup || !CloudBackups.Due(Settings.Current, now) || now >= lastCloudAttempt && (now - lastCloudAttempt).TotalMinutes < 30) return Task.FromResult(0);
            lastCloudAttempt = now; CloudBackupBusy = true; cloudCancellation = new CancellationTokenSource(); NotifyBackup();
            cloudOperation = PerformCloudBackupAsync(now, cloudCancellation.Token); return cloudOperation;
        }
        async Task PerformCloudBackupAsync(DateTime now, CancellationToken token)
        {
            bool previouslyFailed = CloudBackupFailed;
            try
            {
                if (!SaveNow()) throw new IOException("当前便签保存失败，未开始上传。");
                byte[] snapshot = Store.Snapshot(); AppSettings options = Settings.Current.Copy();
                CloudBackupStatus = "正在上传并核对云端快照…"; NotifyBackup();
                BackupResult result = await Task.Run(() => CloudBackups.Run(options, snapshot, now, token));
                if (result != null)
                {
                    CloudBackupFailed = !string.IsNullOrEmpty(result.Warning);
                    CloudBackupStatus = result.Warning ?? (result.Skipped ? "内容未变化，已有云端备份已核对有效" : "云端备份已完成 · " + DateTime.Now.ToString("MM-dd HH:mm"));
                }
            }
            catch (OperationCanceledException) { CloudBackupFailed = false; CloudBackupStatus = "本次云端备份已取消；仍开启时，30 分钟后重试。"; }
            catch (Exception ex)
            {
                CloudBackupFailed = true; CloudBackupStatus = "云端备份失败：" + ex.Message + "\n运行期间 30 分钟后重试。";
                if (!previouslyFailed && tray != null) tray.ShowBalloonTip(7000, "轻笺云端备份未完成", "本地便签仍保留。请到「设置与备份 → 云端自动备份」查看原因。", Forms.ToolTipIcon.Warning);
            }
            finally { CloudBackupBusy = false; cloudCancellation.Dispose(); cloudCancellation = null; NotifyBackup(); }
        }
        public void CancelCloudBackup() { if (cloudCancellation != null) cloudCancellation.Cancel(); }
        public DateTime? NextCloudCheck()
        {
            if (!Settings.Current.WebDavAutoBackup) return null;
            DateTime? planned = CloudBackups.NextCheck(Settings.Current);
            return lastCloudAttempt != DateTime.MinValue && (!planned.HasValue || planned.Value.ToUniversalTime() < lastCloudAttempt) ? (DateTime?)lastCloudAttempt.AddMinutes(30).ToLocalTime() : planned;
        }
        async void TryAutoBackup()
        {
            if (Exiting || quitting || BackupBusy || !Settings.Current.AutoBackup || DateTime.UtcNow >= lastBackupAttempt && (DateTime.UtcNow - lastBackupAttempt).TotalMinutes < 30) return;
            lastBackupAttempt = DateTime.UtcNow;
            try { await CreateBackupAsync("auto"); }
            catch { /* Failure is retained in settings and shown once in the tray by FinishBackup. */ }
        }
        public Task<BackupResult> CreateBackupAsync(string kind)
        {
            if (BackupBusy) throw new InvalidOperationException("已有备份操作正在执行。");
            BackupBusy = true; NotifyBackup();
            Task<BackupResult> task = PerformBackupAsync(kind); activeOperation = task; return task;
        }
        async Task<BackupResult> WriteBackup(string kind)
        {
            if (!SaveNow()) throw new IOException("当前便签保存失败，未创建新的快照。");
            byte[] snapshot = Store.Snapshot(); AppSettings options = Settings.Current.Copy();
            return await Task.Run(delegate
            {
                DateTime now = DateTime.UtcNow;
                if (kind == "auto" && !Backups.Due(options, now)) return null;
                return Backups.Run(options, snapshot, kind, now);
            });
        }
        void FinishBackup(BackupResult result, Exception failure)
        {
            bool wasFailed = BackupFailed;
            if (failure != null)
            {
                BackupFailed = true; BackupStatus = "备份失败：" + failure.Message;
                if (!wasFailed && tray != null) tray.ShowBalloonTip(7000, "轻笺备份未完成", "请在「设置与备份」检查保存位置，可点击立即备份重试。", Forms.ToolTipIcon.Warning);
            }
            else if (result != null)
            {
                BackupFailed = !string.IsNullOrEmpty(result.Warning);
                BackupStatus = result.Warning ?? (result.Skipped ? "内容未变化，已有快照有效" : "备份已完成 · " + DateTime.Now.ToString("MM-dd HH:mm"));
            }
            BackupBusy = false; NotifyBackup();
        }
        async Task<BackupResult> PerformBackupAsync(string kind)
        {
            BackupResult result = null; Exception failure = null;
            try { result = await WriteBackup(kind); return result; }
            catch (Exception ex) { failure = ex; throw; }
            finally { FinishBackup(result, failure); }
        }
        public Task<int> RestoreBackupAsync(byte[] snapshot, bool includeReminders)
        {
            if (BackupBusy) throw new InvalidOperationException("已有备份操作正在执行。");
            Store.ReadSnapshot(snapshot); BackupBusy = true; NotifyBackup();
            Task<int> task = PerformRestoreAsync(snapshot, includeReminders); activeOperation = task; return task;
        }
        async Task<int> PerformRestoreAsync(byte[] snapshot, bool includeReminders)
        {
            BackupResult result = null; Exception failure = null;
            try
            {
                if (Store.ReadSnapshot(snapshot).Notes.Count + Store.Data.Notes.Count > 10000) throw new InvalidDataException("恢复后便签数量超过 10000 张。");
                result = await WriteBackup("restore");
                int count = Store.ImportSnapshot(snapshot, includeReminders);
                if (Main != null) { Main.RefreshList(); Main.Saved(null); }
                return count;
            }
            catch (Exception ex) { failure = ex; throw; }
            finally { FinishBackup(result, failure); }
        }
        public void ExplainTray()
        { if (!trayExplained && tray != null) { tray.ShowBalloonTip(3500, "轻笺仍在运行", "便签和提醒继续工作。双击托盘图标打开主窗口。", Forms.ToolTipIcon.Info); trayExplained = true; } }
        bool SaveNow()
        {
            try { Store.Save(); if (Main != null) Main.Saved(null); saveErrorShown = false; return true; }
            catch (Exception ex)
            {
                if (Main != null) Main.Saved(ex.Message);
                if (!saveErrorShown && tray != null) tray.ShowBalloonTip(6000, "轻笺保存失败", "请打开主窗口查看原因。" + ex.Message, Forms.ToolTipIcon.Warning);
                saveErrorShown = true; return false;
            }
        }
        public void ShowMain(Note n)
        { Main.Show(); Main.WindowState = WindowState.Normal; if (n != null) Main.SelectNote(n); Main.Activate(); }
        public void OpenSticky(Note n, bool activate = true)
        {
            if (n.Deleted) return;
            StickyWindow window;
            if (!sticky.TryGetValue(n.Id, out window)) { window = DesktopFactory == null ? new StickyWindow(this, n) : DesktopFactory(this, n); sticky.Add(n.Id, window); }
            hiddenDesktop.Remove(n.Id); n.Floating = true; Store.Touch(this, null); window.Show(); window.Expand(); if (activate && window.IsHitTestVisible) window.Activate(); NotifyDesktopVisibility();
        }
        public void CloseSticky(Note n, bool clear)
        { StickyWindow window; if (sticky.TryGetValue(n.Id, out window)) window.Close(); if (clear) n.Floating = false; }
        public void StickyClosed(string id) { sticky.Remove(id); hiddenDesktop.Remove(id); NotifyDesktopVisibility(); }
        public void SetReminder(Note n, Window owner)
        { ReminderDialog dialog = new ReminderDialog(n, Store) { Owner = owner }; dialog.ShowDialog(); }
        public void SetTodoReminder(Note n, Todo todo, Window owner)
        {
            ReminderTarget target = new ReminderTarget(n, todo);
            if (!target.Enabled) return;
            ReminderDialog dialog = new ReminderDialog(target, Store) { Owner = owner }; dialog.ShowDialog();
        }
        public void Export()
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出轻笺备份或文档",
                Filter = "轻笺完整备份包 含图片 (*.zip)|*.zip|轻笺数据备份 (*.json)|*.json|Markdown 文档 (*.md)|*.md|纯文本 (*.txt)|*.txt|Excel 表格 (*.csv)|*.csv",
                FileName = "轻笺备份-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip"
            };
            if (dialog.ShowDialog(Main) != true) return;
            try
            {
                if (string.Equals(System.IO.Path.GetFullPath(dialog.FileName), Store.FilePath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("请选择其他文件名，避免覆盖正在使用的数据文件。");
                string ext = (System.IO.Path.GetExtension(dialog.FileName) ?? "").ToLowerInvariant();
                if (ext == ".zip") { ExportPackages.ExportZip(Store, dialog.FileName); FluentDialog.Notify(Main, "导出完成", "完整备份包已导出", "已包含便签、待办、分类、提醒、回收站与全部图片附件。"); }
                else if (ext == ".md") { ExportPackages.ExportMarkdown(Store, dialog.FileName); FluentDialog.Notify(Main, "导出完成", "Markdown 文档已导出", dialog.FileName); }
                else if (ext == ".txt") { ExportPackages.ExportText(Store, dialog.FileName); FluentDialog.Notify(Main, "导出完成", "纯文本文件已导出", dialog.FileName); }
                else if (ext == ".csv") { ExportPackages.ExportCsv(Store, dialog.FileName); FluentDialog.Notify(Main, "导出完成", "CSV 表格已导出", "已保存为 UTF-8 编码，可直接用 Excel 打开。"); }
                else { Store.Export(dialog.FileName); FluentDialog.Notify(Main, "导出完成", "JSON 备份已导出", "已包含便签、待办、分类、提醒设置与回收站。"); }
            }
            catch (Exception ex) { FluentDialog.Notify(Main, "导出失败", "无法导出文件", ex.Message, true); }
        }
        public void Import()
        {
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "导入轻笺备份（JSON / ZIP，作为副本添加）",
                Filter = "轻笺备份 (*.zip;*.json)|*.zip;*.json|完整备份包 (*.zip)|*.zip|JSON 备份 (*.json)|*.json"
            };
            if (dialog.ShowDialog(Main) != true) return;
            try
            {
                string ext = (System.IO.Path.GetExtension(dialog.FileName) ?? "").ToLowerInvariant();
                int count = ext == ".zip" ? ExportPackages.ImportZip(Store, dialog.FileName, true) : Store.Import(dialog.FileName);
                Main.RefreshList();
                FluentDialog.Notify(Main, "导入完成", "已添加 " + count + " 张便签副本", "现有内容已完整保留。");
            }
            catch (Exception ex) { FluentDialog.Notify(Main, "导入失败", "无法导入备份", ex.Message, true); }
        }
        void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (Application.Current != null && !Exiting)
                Application.Current.Dispatcher.BeginInvoke(new Action(HandleDisplayChanged));
        }
        void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume && Application.Current != null && !Exiting)
                Application.Current.Dispatcher.BeginInvoke(new Action(HandlePowerResume));
        }
        internal void HandleDisplayChanged()
        {
            if (Exiting) return;
            foreach (StickyWindow w in sticky.Values.ToList()) if (w.IsVisible) w.ClampToScreen();
            if (combination != null && combination.IsVisible) combination.ClampToScreen();
            Docking.Reflow();
        }
        internal void HandlePowerResume()
        {
            if (Exiting) return;
            HandleDisplayChanged();
            CheckReminders();
            if (Main != null) Main.RefreshList();
        }
        public void CheckReminders()
        {
            DateTime now = DateTime.Now;
            List<ReminderTarget> due = ReminderEngine.ClaimDue(Store.Data, now);
            if (due.Count == 0) return;
            Store.Touch(this, null); SaveNow();
            if (reminders == null) reminders = ReminderFactory == null ? new ReminderWindow(this) : ReminderFactory(this);
            reminders.Refresh(); reminders.Show(); if (reminders.IsHitTestVisible) reminders.Activate();
            if (Settings.Current.ReminderSound) System.Media.SystemSounds.Exclamation.Play();
            if (tray != null) tray.ShowBalloonTip(5000, "轻笺提醒", due.Count == 1 ? due[0].Title : due.Count + " 个事项到了提醒时间", Forms.ToolTipIcon.Info);
        }
        public async void Quit()
        {
            if (quitting) return;
            quitting = true;
            CancelCloudBackup();
            if (cloudOperation != null) { try { await cloudOperation; } catch { } }
            if (activeOperation != null) { try { await activeOperation; } catch { } }
            foreach (StickyWindow w in sticky.Values) w.CaptureGeometry();
            if (combination != null) combination.CaptureGeometry();
            if (!SaveNow()) { quitting = false; ShowMain(null); FluentDialog.Notify(Main, "暂时无法退出", "当前内容尚未保存成功", "请查看主窗口的错误提示，处理后再退出。", true); return; }
            Exiting = true; Dispose(); Application.Current.Shutdown();
        }
        public void Dispose()
        {
            if (systemEventsHooked)
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                systemEventsHooked = false;
            }
            CloseCombinationForExit(); if (Shortcuts != null) { Shortcuts.Dispose(); Shortcuts = null; } CancelCloudBackup(); saveTimer.Stop(); reminderTimer.Stop(); backupTimer.Stop(); Store.Changed -= Changed; if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; } if (trayMenu != null) { trayMenu.Dispose(); trayMenu = null; } if (trayIcon != null) { trayIcon.Dispose(); trayIcon = null; }
        }
    }

}
