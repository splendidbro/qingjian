using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class ReminderUiChecks
    {
        static void Check(bool value, string message, List<string> log) { if (!value) throw new Exception("Reminder UI: " + message); log.Add("PASS: " + message); }
        static void Layout(FrameworkElement root, int w = 1120, int h = 720) { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }
        static Button Button(DependencyObject root, string label) { return UiChecks.Find<Button>(root).First(b => object.Equals(b.Content, label)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)); }
        static bool? EditDialog(ReminderTarget target, Store store, Action<ReminderDialog> edit)
        {
            ReminderDialog dialog = new ReminderDialog(target, store) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
            Exception failure = null;
            dialog.Loaded += delegate { dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try { edit(dialog); } catch (Exception ex) { failure = ex; dialog.Close(); }
            })); };
            bool? result = dialog.ShowDialog();
            if (failure != null) throw failure;
            return result;
        }
        public static string Run(Controller controller, MainWindow main, string artifacts)
        {
            List<string> log = new List<string>(); Store store = controller.Store;
            Note n = store.Add("todo"); n.Title = "今天的小计划";
            Todo a = new Todo { Text = "整理实验记录", ReminderAt = DateTime.Now.AddMinutes(-30), Repeat = "none" };
            Todo b = new Todo { Text = "准备周会提纲", ReminderAt = Schedule.OnWeekday(DateTime.Today.AddDays(1).AddHours(9)), Repeat = "weekdays" };
            Todo c = new Todo { Text = "归档参考资料" };
            n.Todos.Add(a); n.Todos.Add(b); n.Todos.Add(c); store.Touch(null, n); main.SelectNote(n);
            FrameworkElement root = (FrameworkElement)main.Content; Layout(root);
            EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
            StickyWindow sticky = new StickyWindow(controller, n) { PreserveOnClose = true };
            ReminderWindow popup = new ReminderWindow(controller) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
            try
            {
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "item-reminders-main.png"));
                Program.Render((FrameworkElement)sticky.Content, 355, 520, Path.Combine(artifacts, "item-reminders-sticky.png"));
                Button aButton = UiChecks.Find<Button>(editor).Single(x => x.Tag == a);
                Check(((TextBlock)aButton.Content).Text.Contains("已逾期") && ((TextBlock)aButton.Content).Foreground.ToString() == Ui.Danger.ToString(), "Past item time appears in red with overdue label", log);
                editor.RefreshReminderLabels(DateTime.Now.AddDays(10));
                Check(((TextBlock)UiChecks.Find<Button>(editor).Single(x => x.Tag == b).Content).Text.Contains("已逾期"), "Time-only refresh updates overdue labels without rebuilding text fields", log);
                editor.RefreshReminderLabels(DateTime.Now);
                var nav = UiChecks.Find<Button>(root).Single(x => object.Equals(x.Tag, "提醒事项")); Click(nav); Layout(root);
                Check(UiChecks.Find<ListBox>(root).Single().Items.Cast<ListBoxItem>().Any(x => x.Tag == n), "Reminder filter includes a checklist with only item reminders", log);
                main.SelectNote(n); Layout(root);
                ReminderTarget target = new ReminderTarget(n, c);
                DateTime desired = DateTime.Today.AddDays(2).AddHours(14).AddMinutes(35);
                bool? saved = EditDialog(target, store, delegate(ReminderDialog dialog)
                {
                    DatePicker date = UiChecks.Find<DatePicker>((FrameworkElement)dialog.Content).Single(); date.SelectedDate = desired.Date;
                    TextBox time = UiChecks.Find<TextBox>((FrameworkElement)dialog.Content).Single(x => x.Parent is StackPanel); time.Text = "14:35";
                    UiChecks.Find<ComboBox>((FrameworkElement)dialog.Content).Single().SelectedIndex = 2;
                    Click(Button((FrameworkElement)dialog.Content, "保存提醒"));
                });
                Check(saved == true && c.ReminderAt == Schedule.OnWeekday(desired) && c.Repeat == "weekdays" && !n.ReminderAt.HasValue, "Reminder dialog saves chosen time and repeat only to selected item", log);
                Layout((FrameworkElement)sticky.Content, 355, 520);
                Button cStickyButton = UiChecks.Find<Button>((FrameworkElement)sticky.Content).Single(x => x.Tag == c);
                Check(((TextBlock)cStickyButton.Content).Text.Contains("14:35") && ((TextBlock)cStickyButton.Content).Text.Contains("周一至周五"), "Saved item reminder appears in the second editor", log);
                DateTime? previous = c.ReminderAt;
                EditDialog(target, store, delegate(ReminderDialog dialog)
                {
                    TextBox time = UiChecks.Find<TextBox>((FrameworkElement)dialog.Content).Single(x => x.Parent is StackPanel); time.Text = "99:99";
                    Click(Button((FrameworkElement)dialog.Content, "保存提醒"));
                    Check(c.ReminderAt == previous && dialog.IsVisible, "Invalid time leaves dialog open and original reminder unchanged", log);
                    Click(Button((FrameworkElement)dialog.Content, "返回"));
                });
                EditDialog(target, store, delegate(ReminderDialog dialog) { Click(Button((FrameworkElement)dialog.Content, "取消提醒")); });
                Check(c.ReminderAt == null && a.ReminderAt.HasValue && b.ReminderAt.HasValue, "Cancel-reminder button preserves siblings", log);
                var row = UiChecks.Find<Grid>(editor).Single(x => x.Tag == b); UiChecks.Find<CheckBox>(row).Single().IsChecked = true;
                Check(b.Done && b.ReminderAt == null && !UiChecks.Find<Button>(editor).Single(x => x.Tag == b).IsEnabled, "Checklist completion cancels repeat and disables item reminder button", log);
                UiChecks.Find<CheckBox>(row).Single().IsChecked = false;
                Check(!b.Done && b.ReminderAt == null && UiChecks.Find<Button>(editor).Single(x => x.Tag == b).IsEnabled, "Unchecking task enables new reminder without reviving old one", log);

                DateTime now = DateTime.Now; b.ReminderAt = now.AddMinutes(-1); b.Repeat = "daily";
                ReminderEngine.ClaimDue(store.Data, now); popup.Refresh(); Layout((FrameworkElement)popup.Content, 430, 460);
                Program.Render((FrameworkElement)popup.Content, 430, 460, Path.Combine(artifacts, "item-reminders-popup.png"));
                Check(UiChecks.Find<Button>((FrameworkElement)popup.Content).Count(x => object.Equals(x.Content, "标记完成")) == 2, "Combined popup exposes two independently actionable tasks", log);
                Click(Button((FrameworkElement)popup.Content, "本次已处理"));
                Check(b.ReminderAt > now && !b.Done && !b.ReminderPending && a.ReminderPending, "Popup handles one recurring occurrence without completing task or affecting sibling", log);
                Click(Button((FrameworkElement)popup.Content, "标记完成"));
                Check(a.Done && a.ReminderAt == null && ReminderEngine.Pending(store.Data).Count == 0, "Popup completion updates the matching task and removes pending card", log);
                a.SetDone(false); a.ReminderAt = now.AddMinutes(-1); a.Repeat = "none"; ReminderEngine.ClaimDue(store.Data, now); popup.Refresh(); Layout((FrameworkElement)popup.Content, 430, 460);
                Click(Button((FrameworkElement)popup.Content, "10 分钟后"));
                Check(!a.ReminderPending && a.SnoozeUntil > now.AddMinutes(9) && !a.Done, "Popup snooze postpones selected task without completion", log);
                a.SnoozeUntil = null; ReminderEngine.ClaimDue(store.Data, now); popup.Refresh();
                n.Todos.Remove(a); store.Touch(null, n); popup.Refresh();
                Check(!UiChecks.Find<Button>((FrameworkElement)popup.Content).Any(x => object.Equals(x.Content, "标记完成")), "Deleted item disappears from reminder popup", log);
                store.Save(); Store reloaded = new Store(store.DirectoryPath); reloaded.Load();
                DateTime? restored = reloaded.Data.Notes.Single(x => x.Id == n.Id).Todos.Single(x => x.Id == b.Id).ReminderAt;
                Check(restored.HasValue && Math.Abs((restored.Value - b.ReminderAt.Value).TotalMilliseconds) < 1, "Reminder changes from real UI survive disk reload at JSON millisecond precision", log);
                return string.Join("\r\n", log);
            }
            finally
            {
                // These fixture windows never join the user's tray or use their data.
                bool exiting = controller.Exiting; controller.Exiting = true; popup.Close(); sticky.Close(); controller.Exiting = exiting;
            }
        }
    }
}
