using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class MultiDayReminderChecks
    {
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(DependencyObject root, string text) { UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, text)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Multi-day UI: " + text); log.Add("PASS: " + text); }
        static bool? Edit(ReminderTarget target, Store store, Action<ReminderDialog> edit)
        {
            ReminderDialog dialog = new ReminderDialog(target, store) { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
            Exception failure = null;
            dialog.Loaded += delegate { dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            { try { edit(dialog); } catch (Exception ex) { failure = ex; dialog.Close(); } })); };
            bool? result = dialog.ShowDialog(); if (failure != null) throw failure; return result;
        }
        public static string Run(string artifacts)
        {
            List<string> log = new List<string>();
            Store store = new Store(Path.Combine(artifacts, "multi-day-ui-data")); store.Load();
            Note note = store.Add("todo"); Todo item = new Todo { Text = "每周整理实验记录" }; note.Todos.Add(item);
            ReminderTarget target = new ReminderTarget(note, item);
            DateTime start = DateTime.Today.AddDays(2).AddHours(9).AddMinutes(30);
            bool? result = Edit(target, store, delegate(ReminderDialog dialog)
            {
                DependencyObject root = (DependencyObject)dialog.Content;
                Tagged<DatePicker>(root, "reminder-date").SelectedDate = start.Date;
                Tagged<TextBox>(root, "reminder-time").Text = "09:30";
                Tagged<ComboBox>(root, "reminder-repeat").SelectedIndex = 5;
                Check(Tagged<WrapPanel>(root, "reminder-week-options").Visibility == Visibility.Visible && Tagged<WrapPanel>(root, "reminder-month-options").Visibility == Visibility.Collapsed, "Weekly mode displays only weekday controls", log);
                Click(root, "保存提醒");
                Check(target.At == null && Tagged<TextBlock>(root, "reminder-dialog-error").Text.Contains("至少"), "Empty weekly selection keeps editor open and target unchanged", log);
                Tagged<CheckBox>(root, "reminder-weekday-0").IsChecked = true;
                Tagged<CheckBox>(root, "reminder-weekday-2").IsChecked = true;
                Tagged<CheckBox>(root, "reminder-weekday-4").IsChecked = true;
                Check(Tagged<TextBlock>(root, "reminder-plan-preview").Text.Contains("首次提醒") && target.At == null, "Live preview does not mutate persisted reminder", log);
                Program.Render((FrameworkElement)root, 460, 535, Path.Combine(artifacts, "reminder-week-multi.png"));
                Click(root, "保存提醒");
            });
            Check(result == true && target.Repeat == "weekly_multi" && target.Mask == 21 && target.At == Schedule.Selected(start, "weekly_multi", 21, true), "Real dialog saves selected weekdays and aligned first occurrence", log);
            DateTime? before = target.At;
            Edit(target, store, delegate(ReminderDialog dialog)
            {
                DependencyObject root = (DependencyObject)dialog.Content;
                Check(Tagged<CheckBox>(root, "reminder-weekday-0").IsChecked == true && Tagged<CheckBox>(root, "reminder-weekday-4").IsChecked == true, "Reopened dialog restores persisted weekday choices", log);
                Tagged<ComboBox>(root, "reminder-repeat").SelectedIndex = 6;
                Tagged<CheckBox>(root, "reminder-monthday-31").IsChecked = true;
                Tagged<CheckBox>(root, "reminder-month-end").IsChecked = true;
                Click(root, "返回");
            });
            Check(target.Mask == 21 && target.At == before, "Returning discards the new month-selection draft", log);
            result = Edit(target, store, delegate(ReminderDialog dialog)
            {
                DependencyObject root = (DependencyObject)dialog.Content;
                Tagged<ComboBox>(root, "reminder-repeat").SelectedIndex = 6;
                Tagged<CheckBox>(root, "reminder-monthday-1").IsChecked = true;
                Tagged<CheckBox>(root, "reminder-monthday-15").IsChecked = true;
                Tagged<CheckBox>(root, "reminder-month-end").IsChecked = true;
                Check(Tagged<WrapPanel>(root, "reminder-week-options").Visibility == Visibility.Collapsed && Tagged<WrapPanel>(root, "reminder-month-options").Children.Count == 32, "Monthly mode includes 31 dates and a month-end choice", log);
                ScrollViewer form = Tagged<ScrollViewer>(root, "reminder-dialog-form"); form.ScrollToBottom();
                Program.Render((FrameworkElement)root, 460, 535, Path.Combine(artifacts, "reminder-month-multi.png"));
                Click(root, "保存提醒");
            });
            Check(result == true && target.Repeat == "monthly_multi" && target.Mask == (1L | (1L << 14) | (1L << 31)), "Real month dialog saves month end without losing low date bits", log);
            Check(target.Description(DateTime.Now).Contains("月底") && ReminderOptions.NextDescription(target, target.At.Value).Contains("下次"), "Reminder summaries and popup preview use the selected rule", log);
            store.Touch(null, note); store.Save(); Store reload = new Store(store.DirectoryPath); reload.Load();
            Check(reload.Data.Notes.Single().Todos.Single().RepeatMask == target.Mask, "UI-created selections survive reload", log);
            // Force write failure to exercise completion rollback, including the new mask.
            item.ReminderPending = true; string problem; Directory.CreateDirectory(store.FilePath + ".block");
            File.Move(store.FilePath, store.FilePath + ".saved"); Directory.CreateDirectory(store.FilePath);
            try
            {
                bool applied = ReminderCommit.Apply(store, new[] { target }, delegate { target.Complete(); }, out problem);
                Check(!applied && !item.Done && item.ReminderPending && target.Mask == (1L | (1L << 14) | (1L << 31)), "Failed completion write restores recurrence selection and pending task state", log);
            }
            finally { Directory.Delete(store.FilePath); File.Move(store.FilePath + ".saved", store.FilePath); }
            return string.Join("\r\n", log);
        }
    }
}

