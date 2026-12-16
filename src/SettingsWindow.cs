using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace Qingjian
{
    public sealed class SettingsWindow : Window
    {
        readonly Controller controller;
        readonly CheckBox startup, sound, automatic, cloudPlanned;
        readonly ComboBox themeMode;
        readonly TextBox interval, retention, directory, cloudInterval, cloudRetention;
        readonly TextBlock cloudSummary, cloudStatus;
        readonly Button cancelCloud;
        readonly WebDavSettingsPanel davPanel;
        readonly ShortcutSettingsPanel shortcutPanel;
        readonly ReminderSettingsPanel reminderPanel;
        bool closeAfterVerification;
        readonly Button save, backupNow, history, cloudHistory;
        readonly TextBlock message, backupStatus;
        public SettingsWindow(Controller c) : this(c, null) { }
        internal SettingsWindow(Controller c, IWebDavVerifier verifier)
        {
            controller = c; AppSettings s = c.Settings.Current;
            Style = (Style)Application.Current.FindResource(typeof(Window)); Title = "轻笺 · 设置与备份";
            Width = 660; Height = Math.Min(730, SystemParameters.WorkArea.Height); MinWidth = 570; MinHeight = Math.Min(520, Height); WindowStartupLocation = WindowStartupLocation.CenterOwner;
            DialogUi.Install(this);
            Grid root = new Grid { Tag = "settings-body", Margin = new Thickness(22, 18, 22, 18) }; Content = WindowFrame.Wrap(this, root, false, "关闭设置，未保存的修改不生效");
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            StackPanel heading = new StackPanel { Margin = new Thickness(0, 0, 0, 14) }; TextBlock pageTitle = Ui.Text("设置与备份", 20, Ui.Ink); pageTitle.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); pageTitle.FontFamily = Ui.DisplayFont; pageTitle.FontWeight = FontWeights.SemiBold; heading.Children.Add(pageTitle); TextBlock subtitle = Ui.Text("管理启动、提醒、快捷键与本地／云端备份。", 12, Ui.Muted); subtitle.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); subtitle.Margin = new Thickness(0, 4, 0, 0); heading.Children.Add(subtitle); root.Children.Add(heading);
            TabControl tabs = new TabControl { Background = Brushes.Transparent, Tag = "settings-tabs" }; tabs.SetResourceReference(Control.BorderBrushProperty, "AppControlBorder"); Grid.SetRow(tabs, 1); root.Children.Add(tabs);
            StackPanel general = Tab(tabs, "常规");
            Grid themeRow = new Grid { Margin = new Thickness(0, 2, 0, 4) }; themeRow.ColumnDefinitions.Add(new ColumnDefinition()); themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            TextBlock themeLabel = Ui.Text("界面主题", 13, Ui.Ink); themeLabel.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); themeLabel.VerticalAlignment = VerticalAlignment.Center; themeRow.Children.Add(themeLabel);
            themeMode = new ComboBox { Tag = "theme-mode", Height = 32 };
            foreach (string label in new[] { "浅色", "深色", "跟随 Windows 系统" }) themeMode.Items.Add(label);
            themeMode.SelectedIndex = Math.Max(0, Array.IndexOf(AppThemeLogic.Modes, AppThemeLogic.Normalize(s.ThemeMode)));
            Grid.SetColumn(themeMode, 1); themeRow.Children.Add(themeMode); general.Children.Add(themeRow);
            Help(general, "切换主窗口、组合窗口、弹窗与托盘菜单的浅色／深色外观；保存后立即生效。");
            general.Children.Add(Ui.Line());
            startup = Toggle(general, "登录 Windows 时自动启动", s.LaunchAtLogin, "startup");
            Help(general, "启动后恢复桌面便签，主界面留在托盘。");
            general.Children.Add(Ui.Line());
            sound = Toggle(general, "提醒时播放提示音", s.ReminderSound, "sound");
            Help(general, "关闭声音后，仍会弹出提醒。");
            Button previewSound = Ui.Button("试听提示音", delegate { System.Media.SystemSounds.Exclamation.Play(); }); previewSound.HorizontalAlignment = HorizontalAlignment.Left; previewSound.Padding = new Thickness(0, 6, 10, 6); general.Children.Add(previewSound);
            general.Children.Add(Ui.Line()); reminderPanel = new ReminderSettingsPanel(s); general.Children.Add(reminderPanel);
            general.Children.Add(Ui.Line()); shortcutPanel = new ShortcutSettingsPanel(c); general.Children.Add(shortcutPanel);
            Closed += delegate { shortcutPanel.Dispose(); };
            general.Children.Add(Ui.Line()); general.Children.Add(DialogUi.Details("启动、声音与退出说明", "移动程序文件夹后，请手动启动一次以更新自启路径。\nWindows 自身的通知声音由系统设置管理。\n关闭主窗口后，便签和提醒仍在托盘运行。完全退出请使用托盘中的「退出轻笺」。"));

            StackPanel local = Tab(tabs, "本地备份");
            automatic = Toggle(local, "开启自动备份", s.AutoBackup, "auto-backup");
            Grid numbers = new Grid(); numbers.ColumnDefinitions.Add(new ColumnDefinition()); numbers.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel left = new StackPanel { Margin = new Thickness(0, 0, 14, 0) }, right = new StackPanel(); numbers.Children.Add(left); Grid.SetColumn(right, 1); numbers.Children.Add(right); local.Children.Add(numbers);
            interval = Field(left, "每多少天检查并备份", s.IntervalDays.ToString(), "interval");
            retention = Field(right, "自动快照保留多少天", s.RetentionDays.ToString(), "retention");
            Help(local, "间隔 1–365 天；保留 0–3650 天，0 表示一直保留。");
            automatic.Checked += delegate { interval.IsEnabled = retention.IsEnabled = true; };
            automatic.Unchecked += delegate { interval.IsEnabled = retention.IsEnabled = false; };
            interval.IsEnabled = retention.IsEnabled = s.AutoBackup;
            directory = Field(local, "备份文件夹（留空使用程序数据目录下的 backups）", s.BackupDirectory, "backup-directory");
            WrapPanel folders = new WrapPanel(); local.Children.Add(folders);
            folders.Children.Add(Ui.Button("选择文件夹…", delegate
            {
                using (Forms.FolderBrowserDialog picker = new Forms.FolderBrowserDialog { Description = "选择轻笺备份的保存文件夹" })
                { if (picker.ShowDialog() == Forms.DialogResult.OK) directory.Text = picker.SelectedPath; }
            }));
            folders.Children.Add(Ui.Button("使用默认位置", delegate { directory.Clear(); }));
            local.Children.Add(DialogUi.Details("备份与保留规则", "保留天数只影响历史自动备份，不会删除便签。始终保留最近一份有效快照；手动备份和恢复前备份不会自动清理。\n内容未变化时跳过重复快照；错过计划后，下次运行补做一次。\n可选另一块磁盘，以便程序目录损坏时仍能找回内容。切换目录会保留旧备份。"));
            local.Children.Add(Ui.Line());
            backupStatus = Ui.Text("", 12, Ui.Muted); backupStatus.Margin = new Thickness(0, 0, 0, 10); local.Children.Add(backupStatus);
            WrapPanel operations = new WrapPanel(); local.Children.Add(operations);
            backupNow = Ui.Button("立即备份", async delegate
            {
                try { await controller.CreateBackupAsync("manual"); message.Text = "已创建手动备份。"; message.Foreground = Ui.Green; }
                catch (Exception ex) { Error(ex.Message); }
            }, true); operations.Children.Add(backupNow);
            history = Ui.Button("查看与恢复备份", delegate { new BackupHistoryWindow(controller) { Owner = this }.ShowDialog(); }); operations.Children.Add(history);
            operations.Children.Add(Ui.Button("打开文件夹", delegate
            {
                try
                {
                    string path = controller.Settings.Current.LocalDirectory(controller.Store.DirectoryPath);
                    if (!Directory.Exists(path)) throw new DirectoryNotFoundException("备份文件夹尚不存在，请先完成一次备份。");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true });
                }
                catch (Exception ex) { Error(ex.Message); }
            }));
            Help(local, "修改配置后请先保存设置，再执行备份。关闭自动备份后仍可手动备份。");

            StackPanel dav = Tab(tabs, "WebDAV");
            davPanel = new WebDavSettingsPanel(s, verifier); dav.Children.Add(davPanel);

            StackPanel cloud = Tab(tabs, "云端自动备份");
            Help(cloud, "使用 WebDAV 页已保存的账号和应用密码，与本地备份独立。开启并保存后，首次备份立即执行。");
            cloudPlanned = Toggle(cloud, "开启云端自动备份", s.WebDavAutoBackup, "cloud-enabled");
            cloudPlanned.ToolTip = "默认关闭。旧版保存的备份计划不会自动变成此开关。";
            Grid cloudRuntime = new Grid { Margin = new Thickness(0, 0, 0, 4) }; cloudRuntime.ColumnDefinitions.Add(new ColumnDefinition()); cloudRuntime.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); cloud.Children.Add(cloudRuntime);
            cloudStatus = Ui.Text("", 12, Ui.Muted); cloudStatus.Tag = "cloud-status"; cloudStatus.LineHeight = 20; cloudRuntime.Children.Add(cloudStatus);
            cancelCloud = Ui.Button("取消本次备份", controller.CancelCloudBackup); cancelCloud.Tag = "cloud-cancel"; cancelCloud.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(cancelCloud, 1); cloudRuntime.Children.Add(cancelCloud);
            Grid cloudNumbers = new Grid(); cloudNumbers.ColumnDefinitions.Add(new ColumnDefinition()); cloudNumbers.ColumnDefinitions.Add(new ColumnDefinition()); cloud.Children.Add(cloudNumbers);
            StackPanel cloudLeft = new StackPanel { Margin = new Thickness(0, 0, 14, 0) }, cloudRight = new StackPanel(); cloudNumbers.Children.Add(cloudLeft); Grid.SetColumn(cloudRight, 1); cloudNumbers.Children.Add(cloudRight);
            cloudInterval = Field(cloudLeft, "每多少天检查并备份", s.WebDavIntervalDays.ToString(), "cloud-interval");
            cloudRetention = Field(cloudRight, "历史备份保留天数（0 = 永久）", s.WebDavRetentionDays.ToString(), "cloud-retention");
            Help(cloud, "间隔 1–365 天；保留 0–3650 天。开启前需在 WebDAV 页勾选记住密码；关闭并保存后保留已有备份。");
            cloudSummary = Ui.Text("", 12, Ui.Green); cloudSummary.Tag = "cloud-plan-summary"; cloudSummary.LineHeight = 20;
            Border cloudBox = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Child = cloudSummary };
            cloudBox.SetResourceReference(Border.BackgroundProperty, "AppAccentSoft"); cloudBox.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            cloud.Children.Add(cloudBox);
            WrapPanel cloudActions = new WrapPanel { Margin = new Thickness(0, 10, 0, 2) };
            cloudHistory = Ui.Button("查看与恢复云端备份", delegate { new CloudHistoryWindow(controller) { Owner = this }.ShowDialog(); });
            cloudHistory.Tag = "cloud-history";
            cloudActions.Children.Add(cloudHistory);
            cloud.Children.Add(cloudActions);
            cloudPlanned.Checked += delegate { UpdateCloudPlan(); }; cloudPlanned.Unchecked += delegate { UpdateCloudPlan(); };
            cloudInterval.TextChanged += delegate { UpdateCloudPlan(); }; cloudRetention.TextChanged += delegate { UpdateCloudPlan(); }; UpdateCloudPlan();
            cloud.Children.Add(DialogUi.Details("保留期限只影响历史备份", "设为 30 天，清理超过 30 天的旧云端备份，至少保留一份有效版本。便签、待办和提醒不受此期限影响；0 表示一直保留。\n快照包含便签、待办、提醒和回收站，不含账号密码。读回核对有效后才清理旧备份；内容不变时跳过重复上传。程序运行时执行，错过后下次启动补做一次。"));

            message = Ui.Text("修改后点击保存设置。", 12, Ui.Muted); message.Margin = new Thickness(0, 14, 0, 10); Grid.SetRow(message, 2); root.Children.Add(message);
            StackPanel buttons = new StackPanel { Tag = "settings-actions", Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Grid.SetRow(buttons, 3); root.Children.Add(buttons);
            buttons.Children.Add(Ui.Button("关闭", Close));
            save = Ui.Button("保存设置", Save, true); buttons.Children.Add(save);
            davPanel.BusyChanged += delegate
            {
                RefreshState();
                if (!davPanel.IsBusy && closeAfterVerification)
                {
                    closeAfterVerification = false;
                    if (davPanel.CleanupNeedsAttention) Error("测试文件未确认清理，请先查看 WebDAV 页的文件位置和错误信息。");
                    else Dispatcher.BeginInvoke(new Action(Close));
                }
            };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (davPanel.IsBusy) { e.Cancel = true; closeAfterVerification = true; davPanel.Cancel(); } };
            controller.BackupChanged += RefreshState; Closed += delegate { controller.BackupChanged -= RefreshState; davPanel.ClearPassword(); }; RefreshState();
        }
        static StackPanel Tab(TabControl tabs, string title)
        { StackPanel panel = new StackPanel { Margin = new Thickness(18) }; tabs.Items.Add(new TabItem { Header = title, Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } }); return panel; }
        static CheckBox Toggle(Panel parent, string title, bool value, string tag)
        { CheckBox box = new CheckBox { Content = title, IsChecked = value, Tag = tag, Margin = new Thickness(0, 4, 0, 2), Style = (Style)Application.Current.FindResource("AppearanceToggle") }; box.SetResourceReference(Control.ForegroundProperty, "AppInk"); parent.Children.Add(box); return box; }
        static TextBox Field(Panel panel, string label, string value, string tag)
        {
            TextBlock name = Ui.Text(label, 12, Ui.Muted); name.Margin = new Thickness(0, 12, 0, 6); panel.Children.Add(name);
            TextBox text = new TextBox { Text = value, Tag = tag, Background = Brushes.White, BorderThickness = new Thickness(1), BorderBrush = Ui.ControlBorder, MinHeight = 32, MaxLength = 2000 }; panel.Children.Add(text); return text;
        }
        static void Help(Panel parent, string text) { TextBlock help = Ui.Text(text, 12, Ui.Muted); help.Margin = new Thickness(0, 7, 0, 10); help.LineHeight = 19; parent.Children.Add(help); }
        void Error(string text) { message.Text = text; message.Foreground = Ui.Danger; }
        void UpdateCloudPlan()
        {
            bool enabled = cloudPlanned.IsChecked == true; cloudInterval.IsEnabled = cloudRetention.IsEnabled = enabled;
            int days, keep;
            if (!enabled) cloudSummary.Text = "当前选择：云端自动备份关闭。修改后点击保存设置生效。";
            else if (int.TryParse(cloudInterval.Text.Trim(), out days) && days >= 1 && days <= 365 && int.TryParse(cloudRetention.Text.Trim(), out keep) && keep >= 0 && keep <= 3650)
                cloudSummary.Text = "每 " + days + " 天检查一次，" + (keep == 0 ? "永久保留历史备份。" : "保留最近 " + keep + " 天的历史备份。") + "\n保存后生效，已有云端文件不与本地便签双向同步。";
            else cloudSummary.Text = "请填写有效的整数天数：间隔 1–365；保留 0–3650。";
        }
        void Save()
        {
            int days, keep;
            if (!int.TryParse(interval.Text.Trim(), out days) || !int.TryParse(retention.Text.Trim(), out keep)) { Error("间隔和保留时间请填写整数天数。"); return; }
            AppSettings next = controller.Settings.Current.Copy(); next.ThemeMode = AppThemeLogic.Modes[Math.Max(0, Math.Min(AppThemeLogic.Modes.Length - 1, themeMode.SelectedIndex))]; next.LaunchAtLogin = startup.IsChecked == true; next.ReminderSound = sound.IsChecked == true; next.AutoBackup = automatic.IsChecked == true;
            next.IntervalDays = days; next.RetentionDays = keep; next.BackupDirectory = directory.Text;
            int cloudDays, cloudKeep;
            if (!int.TryParse(cloudInterval.Text.Trim(), out cloudDays) || !int.TryParse(cloudRetention.Text.Trim(), out cloudKeep)) { Error("云端备份计划的间隔和保留时间请填写整数天数。"); return; }
            next.WebDavAutoBackup = cloudPlanned.IsChecked == true; next.WebDavIntervalDays = cloudDays; next.WebDavRetentionDays = cloudKeep;
            try { davPanel.ApplyTo(next); shortcutPanel.ApplyTo(next); reminderPanel.ApplyTo(next); controller.ApplySettings(next); shortcutPanel.Saved(); message.Text = "设置已保存。"; message.Foreground = Ui.Green; RefreshState(); }
            catch (Exception ex) { Error(ex.Message); }
        }
        void RefreshState()
        {
            save.IsEnabled = !controller.BackupBusy && !controller.CloudBackupBusy && !davPanel.IsBusy;
            backupNow.IsEnabled = history.IsEnabled = !controller.BackupBusy;
            cloudHistory.IsEnabled = !controller.BackupBusy && !controller.CloudBackupBusy;
            AppSettings s = controller.Settings.Current; DateTime? next = controller.Backups.NextCheck(s);
            backupStatus.Text = (controller.BackupBusy ? "正在备份，请稍候…" : controller.BackupStatus) + "\n" + (s.AutoBackup ? "下次检查：" + (next.HasValue ? next.Value.ToString("MM-dd HH:mm") + " 起，运行时执行" : "运行时检查") : "自动备份已关闭") + "\n保存位置：" + s.LocalDirectory(controller.Store.DirectoryPath);
            backupStatus.Foreground = controller.BackupFailed ? Ui.Danger : Ui.Muted;
            DateTime? cloudNext = controller.NextCloudCheck();
            cloudStatus.Text = (controller.CloudBackupBusy ? "正在执行云端备份…" : controller.CloudBackupStatus) + "\n" + (!s.WebDavAutoBackup ? "已保存的开关：关闭" : "下次计划：" + (cloudNext.HasValue ? cloudNext.Value.ToString("MM-dd HH:mm") + " 起，运行时执行" : "等待首次检查"));
            cloudStatus.Foreground = controller.CloudBackupFailed ? Ui.Danger : Ui.Muted;
            cancelCloud.IsEnabled = controller.CloudBackupBusy;
            cancelCloud.Visibility = controller.CloudBackupBusy ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public sealed class BackupHistoryWindow : Window
    {
        readonly Controller controller;
        readonly ListBox list;
        readonly TextBlock preview, message;
        readonly CheckBox includeReminders;
        readonly Button restore;
        readonly Func<int, bool> confirm;
        byte[] selectedSnapshot;
        int selection;
        public BackupHistoryWindow(Controller c, Func<int, bool> confirmRestore = null)
        {
            controller = c; confirm = confirmRestore ?? (count => FluentDialog.Confirm(this, "恢复备份", "恢复 " + count + " 张便签副本？", "现有便签会完整保留；恢复前将自动备份当前内容。", "恢复为副本", false, "取消", "info"));
            Style = (Style)Application.Current.FindResource(typeof(Window)); Title = "轻笺 · 查看与恢复备份"; Width = 760; Height = Math.Min(670, SystemParameters.WorkArea.Height); MinWidth = 640; MinHeight = Math.Min(500, Height); WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Grid root = new Grid { Margin = new Thickness(26) }; Content = root;
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 18) }; root.Children.Add(header); header.Children.Add(Ui.Text("找回之前的记录", 23, Ui.Ink)); header.Children.Add(Ui.Text("选择快照预览，恢复时作为副本加入。", 12, Ui.Muted));
            Grid body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(265) }); body.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetRow(body, 1); root.Children.Add(body);
            list = new ListBox { DisplayMemberPath = "Label", FontSize = 12, Tag = "backup-list", Margin = new Thickness(0, 0, 14, 0) }; body.Children.Add(list);
            list.DisplayMemberPath = "";
            list.ItemTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding Label}' TextWrapping='Wrap' Margin='10,10' ToolTip='{Binding Path}'/></DataTemplate>");
            list.SelectionChanged += async delegate { await PreviewAsync(list.SelectedItem as BackupEntry); };
            preview = Ui.Text("正在读取备份列表…", 13, Ui.Muted); preview.LineHeight = 23; ScrollViewer details = new ScrollViewer { Content = preview, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; Grid.SetColumn(details, 1); body.Children.Add(details);
            StackPanel footer = new StackPanel { Margin = new Thickness(0, 16, 0, 8) }; Grid.SetRow(footer, 2); root.Children.Add(footer);
            includeReminders = new CheckBox { Content = "同时恢复提醒（逾期事项可能立即提醒）", IsChecked = false }; footer.Children.Add(includeReminders);
            footer.Children.Add(Ui.Text("默认只恢复内容，提醒保持关闭，桌面窗口不自动弹出。", 11, Ui.Muted));
            message = Ui.Text("", 12, Ui.Muted); message.Margin = new Thickness(0, 9, 0, 0); footer.Children.Add(message);
            WrapPanel actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right }; Grid.SetRow(actions, 3); root.Children.Add(actions);
            actions.Children.Add(Ui.Button("选择备份文件…", async delegate
            {
                Microsoft.Win32.OpenFileDialog picker = new Microsoft.Win32.OpenFileDialog { Title = "选择轻笺 JSON 备份", Filter = "轻笺备份 (*.json)|*.json" };
                if (picker.ShowDialog(this) == true) { list.SelectedItem = null; await PreviewAsync(new BackupEntry { Path = picker.FileName, Kind = "manual", CreatedUtc = File.GetLastWriteTimeUtc(picker.FileName) }); }
            }));
            actions.Children.Add(Ui.Button("关闭", Close));
            restore = Ui.Button("恢复为副本", async delegate { await RestoreAsync(); }, true); restore.IsEnabled = false; actions.Children.Add(restore);
            Loaded += async delegate { await ReloadAsync(); };
        }
        internal async Task ReloadAsync()
        {
            try
            {
                AppSettings s = controller.Settings.Current.Copy(); var entries = await Task.Run(() => controller.Backups.List(s));
                list.ItemsSource = entries;
                if (entries.Count > 0) list.SelectedIndex = 0; else preview.Text = "当前目录还没有快照。\n\n可以先在设置中点击「立即备份」，也可以选择之前导出的 JSON 文件。";
            }
            catch (Exception ex) { preview.Text = "无法读取备份列表：" + ex.Message; }
        }
        internal async Task PreviewAsync(BackupEntry entry)
        {
            int request = ++selection; selectedSnapshot = null; restore.IsEnabled = false;
            if (entry == null) { preview.Text = "请选择备份。"; return; }
            try
            {
                byte[] bytes = await Task.Run(delegate { if (new FileInfo(entry.Path).Length > Store.MaxSnapshotBytes) throw new InvalidDataException("文件超过 32 MB。"); return File.ReadAllBytes(entry.Path); });
                Document doc = Store.ReadSnapshot(bytes); if (request != selection) return;
                selectedSnapshot = bytes;
                preview.Text = entry.Label + "\n\n" + doc.Notes.Count + " 张便签（含回收站 " + doc.Notes.Count(n => n.Deleted) + " 张）\n" + doc.Notes.Sum(n => n.Todos.Count) + " 条待办\n" + ReminderEngine.All(doc).Count(t => t.HasReminder) + " 项有效提醒\n\n内容预览\n" + string.Join("\n\n", doc.Notes.Take(6).Select(n => "• " + n.DisplayTitle + (n.Deleted ? "（回收站）" : "") + "\n" + Excerpt(n))) + (doc.Notes.Count > 6 ? "\n\n其余 " + (doc.Notes.Count - 6) + " 张未在预览中展开。" : "");
                preview.ToolTip = entry.Path;
                restore.IsEnabled = doc.Notes.Count > 0 && !controller.BackupBusy;
            }
            catch (Exception ex) { if (request == selection) preview.Text = "这份备份无法恢复：" + ex.Message; }
        }
        internal async Task RestoreAsync()
        {
            if (selectedSnapshot == null || controller.BackupBusy) return;
            byte[] bytes = selectedSnapshot; int count = Store.ReadSnapshot(bytes).Notes.Count;
            if (!confirm(count)) return;
            restore.IsEnabled = list.IsEnabled = false;
            try
            {
                int restored = await controller.RestoreBackupAsync(bytes, includeReminders.IsChecked == true);
                selectedSnapshot = null; ++selection; message.Text = "已恢复 " + restored + " 张副本，当前内容已另外备份。"; message.Foreground = Ui.Green;
                await ReloadAsync();
            }
            catch (Exception ex) { message.Text = "恢复未完成：" + ex.Message; message.Foreground = Ui.Danger; restore.IsEnabled = selectedSnapshot != null; }
            finally { list.IsEnabled = true; }
        }
        static string Excerpt(Note note)
        {
            string text = note.Kind == "todo" ? string.Join("\n", note.Todos.Take(4).Select(t => (t.Done ? "☑ " : "□ ") + t.Text)) + (note.Todos.Count > 4 ? "\n…" : "") : note.Body;
            return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
        }
    }
}
