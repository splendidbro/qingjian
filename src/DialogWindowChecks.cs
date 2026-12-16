using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class DialogWindowChecks
    {
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Dialog windows: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Layout(FrameworkElement root, double w, double h) { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        internal static void Flush(Window window) { window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { })); window.UpdateLayout(); }
        internal static void ShowInvisible(Window window)
        {
            window.Opacity = 0; window.ShowActivated = false; window.ShowInTaskbar = false;
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
            // Fixture only: exercise native commands without stealing the user's foreground window.
            SetWindowLong(handle, -20, DesktopNative.GetWindowLong(handle, -20) | 0x08000000);
            window.Show(); Flush(window);
        }
        internal static void CloseThroughCaption(Window window)
        { Click(Tagged<Button>((FrameworkElement)window.Content, "window-close")); Flush(window); }
        static bool Inside(FrameworkElement child, FrameworkElement root)
        {
            Point start = child.TranslatePoint(new Point(0, 0), root), end = child.TranslatePoint(new Point(child.ActualWidth, child.ActualHeight), root);
            return start.X >= 0 && start.Y >= 0 && end.X <= root.ActualWidth + 1 && end.Y <= root.ActualHeight + 1;
        }
        static Controller Fixture(string path)
        {
            Store store = new Store(path); store.Load(); store.Data.Notes.Clear();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false; return c;
        }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Controller c = Fixture(Path.Combine(artifacts, "dialog-window-data"));
            Note note = c.Store.Add("todo"); note.Title = "准备周会材料，与同事核对实验记录和待办进度，再整理下一周的计划与资料";
            Todo item = new Todo { Text = note.Title }; note.Todos.Add(item);
            SettingsWindow settings = new SettingsWindow(c); ReminderDialog edit = new ReminderDialog(new ReminderTarget(note, item), c.Store); ReminderWindow reminder = new ReminderWindow(c);
            try
            {
                FrameworkElement sr = (FrameworkElement)settings.Content; TabControl tabs;
                Program.Render(sr, 660, 730, Path.Combine(artifacts, "dialogs-settings.png")); tabs = Tagged<TabControl>(sr, "settings-tabs");
                Check(Tagged<CheckBox>(sr, "startup").FontWeight == FontWeights.Normal && UiChecks.Find<TextBlock>(sr).Any(x => x.Text == "启动后恢复桌面便签，主界面留在托盘。" && x.FontWeight == FontWeights.Normal), "Selected tab emphasis does not leak into settings form text", log);
                for (int i = 0; i < 4; i++)
                {
                    tabs.SelectedIndex = i; Layout(sr, 570, 520);
                    ScrollViewer scroll = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
                    Check(Inside(Tagged<StackPanel>(sr, "settings-actions"), sr) && Inside(tabs, sr) && scroll.ViewportHeight > 100 && scroll.ExtentWidth <= scroll.ViewportWidth + 1, "Settings page " + i + " keeps footer accessible and content scrollable at minimum size", log);
                    scroll.ScrollToBottom(); Layout(sr, 570, 520);
                    Check(scroll.VerticalOffset > 0 && Inside(Tagged<Button>(sr, "window-close"), sr), "Settings page " + i + " reaches its lower content without moving the close button", log);
                    Program.Render(sr, 570, 520, Path.Combine(artifacts, "dialogs-settings-small-" + i + ".png"));
                }
                tabs.SelectedIndex = 1; Layout(sr, 660, 730); ((ScrollViewer)((TabItem)tabs.SelectedItem).Content).ScrollToTop();
                Program.Render(sr, 660, 730, Path.Combine(artifacts, "dialogs-backup.png"));

                FrameworkElement er = (FrameworkElement)edit.Content; Layout(er, 460, 535);
                Check(WindowChrome.GetWindowChrome(edit).ResizeBorderThickness == new Thickness(0) && UiChecks.Find<Button>(er).Count(x => object.Equals(x.Tag, "window-maximize") || object.Equals(x.Tag, "window-minimize")) == 0, "Fixed reminder editor exposes only Close and has no resize hit area", log);
                Check(Tagged<TextBlock>(er, "window-caption-title").Text == edit.Title && Inside(Tagged<Button>(er, "window-close"), er), "Long reminder title is bound and constrained before the close button", log);
                TextBox time = Tagged<TextBox>(er, "reminder-time"); ScrollViewer textHost = (ScrollViewer)time.Template.FindName("PART_ContentHost", time);
                Check(textHost.ActualHeight >= time.FontSize * 1.4, "Rounded time field leaves enough height for an unclipped line of text", log);
                DatePicker date = Tagged<DatePicker>(er, "reminder-date"); Popup calendarPopup = (Popup)date.Template.FindName("PART_Popup", date);
                Check(date.Template.FindName("PART_TextBox", date) is DatePickerTextBox && date.Template.FindName("PART_Button", date) is Button && calendarPopup.Child is Calendar, "Custom date field retains native editable text and calendar template parts", log);
                ((Calendar)calendarPopup.Child).SelectedDate = DateTime.Today.AddDays(2);
                Check(date.SelectedDate == DateTime.Today.AddDays(2), "Calendar selection still updates the reminder date through its native control", log);
                ComboBox repeat = Tagged<ComboBox>(er, "reminder-repeat"); Popup choices = (Popup)repeat.Template.FindName("PART_Popup", repeat);
                FrameworkElement choiceList = (FrameworkElement)choices.Child; Layout(choiceList, repeat.ActualWidth, 220);
                ComboBoxItem monthly = (ComboBoxItem)repeat.ItemContainerGenerator.ContainerFromIndex(4); monthly.IsSelected = true;
                Check(repeat.SelectedIndex == 4 && object.Equals(repeat.SelectedItem, Schedule.Label("monthly")), "Styled repeat menu selection still updates the native combo-box selection", log);
                Program.Render(choiceList, 195, 220, Path.Combine(artifacts, "dialogs-repeat-options.png")); repeat.SelectedIndex = 0;
                Program.Render(er, 460, 535, Path.Combine(artifacts, "dialogs-set-reminder.png"));
                Expander details = UiChecks.Find<Expander>(er).Single(); details.IsExpanded = true; Layout(er, 460, 420);
                ScrollViewer form = Tagged<ScrollViewer>(er, "reminder-dialog-form"); form.ScrollToBottom(); Layout(er, 460, 420);
                Check(form.ScrollableHeight > 0 && form.VerticalOffset > 0 && Inside(Tagged<StackPanel>(er, "reminder-dialog-actions"), er), "Expanded reminder rules scroll within a short viewport while Save remains visible", log);
                Program.Render(er, 460, 420, Path.Combine(artifacts, "dialogs-set-reminder-small.png"));

                item.Text = "整理今天的实验记录"; item.ReminderAt = DateTime.Now.AddMinutes(-2); item.ReminderPending = true; item.Repeat = "daily";
                note.Color = "#252B32"; note.Todos.Add(new Todo { Text = "归档会议资料", ReminderAt = DateTime.Now.AddMinutes(-1), ReminderPending = true }); reminder.Refresh();
                FrameworkElement rr = (FrameworkElement)reminder.Content; Program.Render(rr, 490, 650, Path.Combine(artifacts, "dialogs-due-reminder.png"));
                Layout(rr, 370, 340); ScrollViewer cards = UiChecks.Find<ScrollViewer>(rr).Single(); cards.ScrollToBottom(); Layout(rr, 370, 340);
                Check(cards.ScrollableHeight > 0 && cards.VerticalOffset > 0 && Inside(Tagged<Button>(rr, "window-close"), rr), "Multiple long reminder cards remain reachable at the minimum window size", log);
                Program.Render(rr, 370, 340, Path.Combine(artifacts, "dialogs-due-reminder-small.png"));
                Check(c.Store.Data.Notes.Count == 1 && !item.Done && item.ReminderPending, "Rendering and resizing dialogs do not process reminders or change note contents", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; settings.Close(); edit.Close(); reminder.Close(); c.Dispose(); }
        }
        internal static string RunNative(string artifacts)
        {
            List<string> log = new List<string>(); IntPtr before = GetForegroundWindow(); Controller c = Fixture(Path.Combine(artifacts, "dialog-native-data"));
            Note note = c.Store.Add("todo"); Todo item = new Todo { Text = "原有提醒", ReminderAt = DateTime.Now.AddHours(1), Repeat = "daily" }; note.Todos.Add(item);
            DateTime? original = item.ReminderAt; SettingsWindow settings = new SettingsWindow(c); ReminderDialog edit = new ReminderDialog(new ReminderTarget(note, item), c.Store); ReminderWindow reminder = new ReminderWindow(c);
            try
            {
                ShowInvisible(settings); FrameworkElement sr = (FrameworkElement)settings.Content;
                bool closed = false; settings.Closed += delegate { closed = true; }; bool sound = c.Settings.Current.ReminderSound;
                Tagged<CheckBox>(sr, "sound").IsChecked = !sound;
                Click(Tagged<Button>(sr, "window-maximize")); Flush(settings);
                System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(settings).Handle).WorkingArea;
                Point end = sr.PointToScreen(new Point(sr.ActualWidth, sr.ActualHeight));
                Check(settings.WindowState == WindowState.Maximized && Math.Abs(end.X - work.Right) < 2 && Math.Abs(end.Y - work.Bottom) < 2, "Settings native maximization keeps the fixed footer inside the taskbar work area", log);
                Click(Tagged<Button>(sr, "window-maximize")); Flush(settings); CloseThroughCaption(settings);
                Check(closed && c.Settings.Current.ReminderSound == sound && !c.Exiting, "Settings caption close discards unsaved edits and leaves the application running", log);
                ShowInvisible(edit); FrameworkElement er = (FrameworkElement)edit.Content; bool editorClosed = false; edit.Closed += delegate { editorClosed = true; };
                Tagged<TextBox>(er, "reminder-time").Text = "18:42"; Tagged<ComboBox>(er, "reminder-repeat").SelectedIndex = 0; CloseThroughCaption(edit);
                Check(editorClosed && item.ReminderAt == original && item.Repeat == "daily", "Reminder editor caption close preserves the original time and recurrence", log);
                item.ReminderAt = DateTime.Now.AddMinutes(-1); item.ReminderPending = true; reminder.Refresh(); ShowInvisible(reminder);
                bool reminderClosed = false; reminder.Closed += delegate { reminderClosed = true; };
                c.Settings.Current.ReminderCloseAction = "snooze"; c.Settings.Current.ReminderCloseMinutes = 10; CloseThroughCaption(reminder);
                Check(!reminder.IsVisible && !reminderClosed && !item.ReminderPending && item.SnoozeUntil > DateTime.Now.AddMinutes(9) && !item.Done && item.Repeat == "daily", "Due-reminder caption close persists snooze without completing or cancelling the recurring task", log);
                item.SnoozeUntil = null; item.ReminderPending = true; c.Settings.Current.ReminderCloseAction = "dismiss"; reminder.Refresh(); reminder.Show(); Flush(reminder); CloseThroughCaption(reminder);
                Check(!reminder.IsVisible && !item.ReminderPending && item.ReminderAt > DateTime.Now && !item.Done && item.Repeat == "daily", "Due-reminder caption close follows the alternative dismiss policy and retains the next recurrence", log);
                Check(GetForegroundWindow() == before, "Auxiliary native-window checks preserve the user's foreground window", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; settings.Close(); edit.Close(); reminder.Close(); c.Dispose(); }
        }
    }
}
