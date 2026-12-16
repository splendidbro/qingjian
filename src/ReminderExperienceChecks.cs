using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    internal static class ReminderExperienceChecks
    {
        static void Check(bool value, string label, List<string> log) { if (!value) throw new Exception("Reminder experience: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, int width = 490, int height = 610) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); }
        static Border Card(FrameworkElement root, Todo todo) { return UiChecks.Find<Border>(root).Single(x => x.Tag is ReminderTarget && ((ReminderTarget)x.Tag).Item == todo); }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "reminder-experience-data")); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            Note note = store.Add("todo"); note.Title = "周会与研究记录"; note.Color = "#252B32";
            DateTime anchor = DateTime.Now.AddMinutes(-2);
            Todo a = new Todo { Text = "整理实验记录", ReminderAt = anchor, Repeat = "daily" }, b = new Todo { Text = "归档会议资料", ReminderAt = anchor, Repeat = "none" }; note.Todos.Add(a); note.Todos.Add(b);
            ReminderWindow popup = null; SettingsWindow settings = null;
            c.ReminderFactory = delegate(Controller value) { popup = new ReminderWindow(value) { Opacity = 0, IsHitTestVisible = false, ShowActivated = false, ShowInTaskbar = false }; return popup; };
            try
            {
                c.CheckReminders(); FrameworkElement root = (FrameworkElement)popup.Content; Layout(root);
                Border card = Card(root, a);
                Check(Tagged<TextBlock>(root, "reminder-close-hint").Text.Contains("5 分钟后") && Tagged<TextBlock>(card, "reminder-next").Text.Contains(a.ReminderAt.Value.AddDays(1).ToString("yyyy-MM-dd")), "Popup states active close rule and next original-plan occurrence", log);
                Click(Tagged<Button>(card, "reminder-snooze-options")); Layout(root);
                DatePicker date = Tagged<DatePicker>(card, "snooze-date"); TextBox time = Tagged<TextBox>(card, "snooze-time");
                date.SelectedDate = DateTime.Today.AddDays(3); time.Text = "14:35";
                note.Title = "研究与周会"; store.Touch(null, note); Layout(root);
                Check(object.ReferenceEquals(time, Tagged<TextBox>(Card(root, a), "snooze-time")) && time.Text == "14:35" && date.SelectedDate == DateTime.Today.AddDays(3), "Unrelated note edits preserve an open custom-time draft and input controls", log);
                Todo arrival = new Todo { Text = "新到达的提醒", ReminderAt = anchor }; note.Todos.Add(arrival); c.CheckReminders(); Layout(root);
                Check(Card(root, arrival) != null && object.ReferenceEquals(time, Tagged<TextBox>(Card(root, a), "snooze-time")), "Another reminder arriving does not reset the active custom-time draft", log);
                Button apply = Tagged<Button>(card, "snooze-custom-apply"); time.Text = "99:99"; Click(apply);
                Check(a.ReminderPending && a.SnoozeUntil == null && Tagged<TextBlock>(card, "snooze-error").Text.Length > 0, "Invalid custom time remains in place with a visible error and no state change", log);
                time.Text = "14:35"; date.SelectedDate = DateTime.Today.AddDays(-1); Click(apply);
                Check(a.ReminderPending && Tagged<TextBlock>(card, "snooze-error").Text.Contains("未来"), "Past custom date is rejected in the real panel", log);
                date.SelectedDate = DateTime.Today.AddDays(3);
                TextBox dateEntry = (TextBox)date.Template.FindName("PART_TextBox", date); string validDate = dateEntry.Text; dateEntry.Text = "incomplete"; Click(apply);
                Check(a.ReminderPending && Tagged<TextBlock>(card, "snooze-error").Text.Contains("日期"), "Uncommitted invalid date text cannot silently reuse the previous selected date", log);
                dateEntry.Text = validDate; Layout(root);
                Check(time.Foreground.ToString() == Ui.Ink.ToString() && UiChecks.Find<TextBlock>(card).Single(x => x.Text == a.Text).Foreground.ToString() == Brushes.White.ToString(), "Custom picker stays readable on a light surface inside a dark reminder card", log);
                ScrollViewer scroll = UiChecks.Find<ScrollViewer>(root).First(x => x.Content is StackPanel); scroll.ScrollToTop(); Layout(root);
                Program.Render(root, 490, 680, Path.Combine(artifacts, "reminder-v012-custom.png"));
                Click(apply); Layout(root);
                Check(!a.ReminderPending && a.SnoozeUntil == DateTime.Today.AddDays(3).AddHours(14).AddMinutes(35) && a.ReminderAt == anchor && a.Repeat == "daily" && !a.Done, "Custom UI action sets a future time without shifting or completing the recurring task", log);
                SettingsStore loadedSettings = new SettingsStore(store.DirectoryPath); loadedSettings.Load();
                Check(loadedSettings.Current.LastSnoozeCustom && object.Equals(Tagged<Button>(Card(root, b), "reminder-quick-snooze").Content, "指定时间…"), "Choosing a custom time persists its mode and updates the other quick buttons", log);
                Border other = Card(root, b); Click(Tagged<Button>(other, "reminder-quick-snooze")); Layout(root);
                Check(Tagged<DatePicker>(other, "snooze-date").SelectedDate <= DateTime.Today.AddDays(1) && b.ReminderPending, "Remembered custom mode opens a fresh future suggestion without reusing an old absolute timestamp", log);
                Click(Tagged<Button>(other, "snooze-30")); Layout(root);
                Check(b.SnoozeUntil > DateTime.Now.AddMinutes(29) && !b.Done && !c.Settings.Current.LastSnoozeCustom && c.Settings.Current.LastSnoozeMinutes == 30 && c.Settings.Current.ReminderCloseMinutes == 5, "Preset selection is immediate and remembered independently of the close interval", log);
                Store reload = new Store(store.DirectoryPath); reload.Load();
                Check(reload.Data.Notes.Single().Todos.Single(x => x.Id == a.Id).SnoozeUntil == a.SnoozeUntil && reload.Data.Notes.Single().Todos.Single(x => x.Id == b.Id).SnoozeUntil.HasValue, "UI snooze choices are already on disk before the delayed autosave timer", log);
                Border last = Card(root, arrival); Click(Tagged<Button>(last, "reminder-quick-snooze")); Layout(root);
                Check(arrival.SnoozeUntil > DateTime.Now.AddMinutes(29) && !popup.IsVisible, "Remembered quick preset applies to another reminder and hides an empty popup", log);

                a.ReminderPending = b.ReminderPending = true; a.SnoozeUntil = b.SnoozeUntil = null; popup.Refresh(); popup.Show(); Layout(root);
                settings = new SettingsWindow(c); FrameworkElement settingsRoot = (FrameworkElement)settings.Content; Layout(settingsRoot, 660, 690);
                Tagged<RadioButton>(settingsRoot, "reminder-close-dismiss").IsChecked = true;
                Check(c.Settings.Current.ReminderCloseAction == "snooze" && !Tagged<ComboBox>(settingsRoot, "reminder-close-minutes").IsEnabled && Tagged<TextBlock>(settingsRoot, "reminder-close-summary").Text.Contains("待办不会"), "Close settings edit a clear draft and disable irrelevant interval controls", log);
                Click(UiChecks.Find<Button>(settingsRoot).Single(x => object.Equals(x.Content, "保存设置"))); Layout(root);
                Check(c.Settings.Current.ReminderCloseAction == "dismiss" && Tagged<TextBlock>(root, "reminder-close-hint").Text.Contains("结束全部") && c.Settings.Current.LastSnoozeMinutes == 30, "Saving close settings updates the existing popup and preserves the last quick choice", log);
                Program.Render(settingsRoot, 660, 690, Path.Combine(artifacts, "reminder-v012-settings.png"));
                Program.Render(root, 490, 610, Path.Combine(artifacts, "reminder-v012-overview.png"));
                popup.Width = 370; popup.Height = 480; popup.UpdateLayout(); Layout(root, 370, 440);
                Check(Tagged<DockPanel>(root, "reminder-body").ActualWidth < 350 && Card(root, a).ActualWidth <= Tagged<DockPanel>(root, "reminder-body").ActualWidth, "Resizing the actual reminder window reflows cards within its narrow viewport", log);
                Program.Render(root, 370, 440, Path.Combine(artifacts, "reminder-v012-narrow.png"));
                Click(Tagged<Button>(Card(root, a), "reminder-snooze-options")); Layout(root, 370, 440);
                Button narrowApply = Tagged<Button>(Card(root, a), "snooze-custom-apply"); narrowApply.BringIntoView(); Layout(root, 370, 440);
                Check(narrowApply.ActualWidth < Card(root, a).ActualWidth && Tagged<TextBox>(Card(root, a), "snooze-time").ActualWidth >= 60, "Custom date and apply controls stay usable in a narrow scrollable card", log);
                Program.Render(root, 370, 440, Path.Combine(artifacts, "reminder-v012-narrow-custom.png"));
                DateTime? expected = new ReminderTarget(note, a).AfterDismiss(DateTime.Now); popup.Close();
                Check(!popup.IsVisible && !a.ReminderPending && !b.ReminderPending && a.ReminderAt == expected && b.ReminderAt == null && !a.Done && !b.Done, "Actual window close ends all pending occurrences without completing tasks or cancelling recurrence", log);
                Check(arrival.SnoozeUntil > DateTime.Now.AddMinutes(29), "Closing does not change an already snoozed reminder", log);
                Tagged<RadioButton>(settingsRoot, "reminder-close-snooze").IsChecked = true; Tagged<ComboBox>(settingsRoot, "reminder-close-minutes").SelectedIndex = 3;
                settings.Close(); settings = null;
                Check(c.Settings.Current.ReminderCloseAction == "dismiss", "Closing settings discards unsaved close-behavior edits", log);
                a.ReminderAt = anchor; a.ReminderPending = true; popup.Refresh(); popup.Show(); Layout(root);
                Click(UiChecks.Find<Button>(Card(root, a)).Single(x => object.Equals(x.Content, "标记完成")));
                Check(a.Done && a.ReminderAt == null && a.Repeat == "none" && !a.ReminderPending, "Explicit completion still cancels the recurring task and all its reminders", log);
                c.Exiting = true; b.ReminderAt = anchor; b.ReminderPending = true; popup.Close();
                Check(b.ReminderPending && b.ReminderAt == anchor, "Application exit bypasses the user-close policy so pending reminders survive for restart", log);
            }
            finally { c.Exiting = true; if (settings != null) settings.Close(); if (popup != null) popup.Close(); c.Dispose(); }

            Store failed = new Store(Path.Combine(artifacts, "reminder-experience-write-failure")); failed.Load();
            Controller failing = new Controller(failed, new FixtureShortcutStartup()); failing.Settings.Current.AutoBackup = false;
            Note blocked = failed.Add("note"); blocked.ReminderAt = DateTime.Now.AddMinutes(-1); blocked.ReminderPending = true;
            Directory.CreateDirectory(failed.FilePath);
            ReminderWindow blockedPopup = new ReminderWindow(failing) { Opacity = 0, IsHitTestVisible = false, ShowActivated = false, ShowInTaskbar = false };
            try
            {
                blockedPopup.Refresh(); blockedPopup.Show(); Layout((FrameworkElement)blockedPopup.Content); blockedPopup.Close();
                Check(blockedPopup.IsVisible && blocked.ReminderPending && blocked.SnoozeUntil == null && Tagged<TextBlock>((FrameworkElement)blockedPopup.Content, "reminder-action-error").Text.Contains("未能保存"), "Write failure during close keeps the popup open and every reminder available for retry", log);
            }
            finally { failing.Exiting = true; blockedPopup.Close(); failing.Dispose(); }
            return string.Join("\r\n", log);
        }
    }
}
