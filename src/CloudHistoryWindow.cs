using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    public sealed class CloudHistoryWindow : Window
    {
        readonly Controller controller;
        readonly ListBox list;
        readonly TextBlock preview, message;
        readonly CheckBox includeReminders;
        readonly Button restore, refresh;
        readonly Func<int, bool> confirm;
        CancellationTokenSource activeCancel;
        byte[] selectedSnapshot;
        int selection;
        bool suppressSelection;

        public CloudHistoryWindow(Controller c, Func<int, bool> confirmRestore = null)
        {
            controller = c;
            confirm = confirmRestore ?? (count => FluentDialog.Confirm(this, "从云端恢复备份", "从云端恢复 " + count + " 张便签副本？", "现有便签会完整保留；恢复前将自动创建一份本地安全备份。", "恢复为副本", false, "取消", "info"));
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "轻笺 · 云端备份历史与恢复";
            Width = 780; Height = Math.Min(660, SystemParameters.WorkArea.Height);
            MinWidth = 640; MinHeight = Math.Min(500, Height);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            DialogUi.Install(this);

            Grid root = new Grid { Tag = "cloud-history-body", Margin = new Thickness(24, 18, 24, 20) };
            Content = WindowFrame.Wrap(this, root, false, "关闭云端备份历史");
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel titleStack = new StackPanel();
            TextBlock heading = Ui.Text("云端备份历史", 20, Ui.Ink);
            heading.FontFamily = Ui.DisplayFont; heading.FontWeight = FontWeights.SemiBold;
            titleStack.Children.Add(heading);
            TextBlock sub = Ui.Text("读取 WebDAV 远程目录中的轻笺快照；选择任意版本即可预览并恢复为副本。", 12, Ui.Muted);
            sub.Margin = new Thickness(0, 4, 0, 0);
            titleStack.Children.Add(sub);
            header.Children.Add(titleStack);
            refresh = Ui.Button("刷新列表", async delegate { await ReloadAsync(); });
            refresh.Tag = "cloud-history-refresh";
            refresh.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(refresh, 1);
            header.Children.Add(refresh);
            root.Children.Add(header);

            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            body.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            Border listCard = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 14, 0), Padding = new Thickness(4) };
            listCard.SetResourceReference(Border.BackgroundProperty, "AppCard");
            listCard.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            list = new ListBox { FontSize = 12, Tag = "cloud-history-list", BorderThickness = new Thickness(0), Background = Brushes.Transparent };
            list.ItemTemplate = (DataTemplate)System.Windows.Markup.XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><TextBlock Text='{Binding Label}' TextWrapping='Wrap' Margin='8,8' ToolTip='{Binding Name}'/></DataTemplate>");
            list.SelectionChanged += async delegate { if (!suppressSelection) await PreviewAsync(list.SelectedItem as CloudSnapshotEntry); };
            listCard.Child = list;
            body.Children.Add(listCard);

            Border previewCard = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(14) };
            previewCard.SetResourceReference(Border.BackgroundProperty, "AppCard");
            previewCard.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            preview = Ui.Text("正在连接 WebDAV 读取云端快照列表…", 13, Ui.Muted);
            preview.Tag = "cloud-history-preview";
            preview.LineHeight = 22;
            previewCard.Child = new ScrollViewer { Content = preview, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetColumn(previewCard, 1);
            body.Children.Add(previewCard);

            StackPanel footer = new StackPanel { Margin = new Thickness(0, 14, 0, 8) };
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);
            includeReminders = new CheckBox { Content = "同时恢复提醒（逾期事项可能立即提醒）", IsChecked = false, Tag = "cloud-history-reminders", Style = (Style)Application.Current.FindResource("AppearanceToggle") };
            includeReminders.SetResourceReference(Control.ForegroundProperty, "AppInk");
            footer.Children.Add(includeReminders);
            TextBlock hint = Ui.Text("默认只恢复内容，提醒保持关闭；恢复前会自动保留一份本地快照。", 11.5, Ui.Muted);
            hint.Margin = new Thickness(0, 4, 0, 0);
            footer.Children.Add(hint);
            message = Ui.Text("", 12, Ui.Muted);
            message.Tag = "cloud-history-message";
            message.Margin = new Thickness(0, 8, 0, 0);
            footer.Children.Add(message);

            WrapPanel actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(actions, 3);
            root.Children.Add(actions);
            actions.Children.Add(Ui.Button("关闭", Close));
            restore = Ui.Button("恢复为副本", async delegate { await RestoreAsync(); }, true);
            restore.Tag = "cloud-history-restore";
            restore.IsEnabled = false;
            actions.Children.Add(restore);

            Closed += delegate { CancelPending(); };
            Loaded += async delegate { await ReloadAsync(); };
        }

        void CancelPending()
        {
            if (activeCancel != null) { try { activeCancel.Cancel(); activeCancel.Dispose(); } catch { } activeCancel = null; }
        }

        CancellationToken NextToken()
        {
            CancelPending();
            activeCancel = new CancellationTokenSource();
            return activeCancel.Token;
        }

        internal async Task ReloadAsync()
        {
            int request = ++selection;
            selectedSnapshot = null;
            restore.IsEnabled = false;
            refresh.IsEnabled = false;
            list.IsEnabled = false;
            preview.Text = "正在连接 WebDAV 读取云端快照列表…";
            message.Text = "";
            CancellationToken token = NextToken();
            try
            {
                AppSettings s = controller.Settings.Current.Copy();
                List<CloudSnapshotEntry> entries = await Task.Run(() => controller.CloudBackups.ListSnapshotsAsync(s, token));
                if (request != selection) return;
                list.ItemsSource = entries;
                list.IsEnabled = true;
                refresh.IsEnabled = true;
                if (entries.Count > 0)
                {
                    message.Text = "共发现 " + entries.Count + " 份云端快照。";
                    message.Foreground = Ui.Muted;
                    suppressSelection = true;
                    list.SelectedIndex = 0;
                    suppressSelection = false;
                    await PreviewAsync(entries[0]);
                }
                else
                {
                    preview.Text = "当前远程目录还没有轻笺云端快照。\n\n可在「设置与备份 → 云端自动备份」中开启自动备份，上传完成后即可在此浏览与恢复。";
                    message.Text = "远程目录暂无快照。";
                    message.Foreground = Ui.Muted;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (request == selection)
                {
                    preview.Text = "无法读取云端备份列表：\n" + ex.Message;
                    message.Text = ex.Message;
                    message.Foreground = Ui.Danger;
                }
            }
            finally { list.IsEnabled = true; refresh.IsEnabled = true; }
        }

        internal async Task PreviewAsync(CloudSnapshotEntry entry)
        {
            int request = ++selection;
            selectedSnapshot = null;
            restore.IsEnabled = false;
            if (entry == null) { preview.Text = "请选择一份云端快照。"; return; }
            preview.Text = "正在下载并校验快照预览…\n" + entry.Name;
            CancellationToken token = NextToken();
            try
            {
                AppSettings s = controller.Settings.Current.Copy();
                byte[] bytes = await Task.Run(() => controller.CloudBackups.DownloadSnapshotAsync(s, entry.Name, token));
                Document doc = Store.ReadSnapshot(bytes);
                if (request != selection) return;
                selectedSnapshot = bytes;
                preview.Text = entry.Label + "\n文件名：" + entry.Name + "\n\n"
                    + doc.Notes.Count + " 张便签（含回收站 " + doc.Notes.Count(n => n.Deleted) + " 张）\n"
                    + doc.Notes.Sum(n => n.Todos.Count) + " 条待办\n"
                    + ReminderEngine.All(doc).Count(t => t.HasReminder) + " 项有效提醒\n\n内容预览\n"
                    + string.Join("\n\n", doc.Notes.Take(6).Select(n => "• " + n.DisplayTitle + (n.Deleted ? "（回收站）" : "") + "\n" + Excerpt(n)))
                    + (doc.Notes.Count > 6 ? "\n\n其余 " + (doc.Notes.Count - 6) + " 张未在预览中展开。" : "");
                preview.ToolTip = entry.Name;
                restore.IsEnabled = doc.Notes.Count > 0 && !controller.BackupBusy;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (request == selection) preview.Text = "这份云端快照无法预览或恢复：\n" + ex.Message;
            }
        }

        internal async Task RestoreAsync()
        {
            if (selectedSnapshot == null || controller.BackupBusy) return;
            byte[] bytes = selectedSnapshot;
            int count = Store.ReadSnapshot(bytes).Notes.Count;
            if (!confirm(count)) return;
            restore.IsEnabled = list.IsEnabled = refresh.IsEnabled = false;
            try
            {
                int restored = await controller.RestoreBackupAsync(bytes, includeReminders.IsChecked == true);
                selectedSnapshot = null;
                ++selection;
                message.Text = "已从云端恢复 " + restored + " 张副本，恢复前的本地内容已自动备份。";
                message.Foreground = Ui.Green;
            }
            catch (Exception ex)
            {
                message.Text = "恢复未完成：" + ex.Message;
                message.Foreground = Ui.Danger;
                restore.IsEnabled = selectedSnapshot != null;
            }
            finally { list.IsEnabled = true; refresh.IsEnabled = true; }
        }

        static string Excerpt(Note note)
        {
            string text = note.Kind == "todo"
                ? string.Join("\n", note.Todos.Take(4).Select(t => (t.Done ? "☑ " : "□ ") + t.Text)) + (note.Todos.Count > 4 ? "\n…" : "")
                : note.Body;
            return text.Length > 180 ? text.Substring(0, 180) + "…" : text;
        }
    }
}
