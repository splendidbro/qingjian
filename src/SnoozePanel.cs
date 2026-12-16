using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class SnoozePanel : Border
    {
        readonly ReminderWindow window;
        readonly ReminderTarget target;
        readonly DatePicker date;
        readonly TextBox time;
        readonly TextBlock preview, error;
        internal SnoozePanel(ReminderWindow owner, ReminderTarget reminder)
        {
            window = owner; target = reminder; Background = Brushes.White; BorderBrush = Ui.ControlBorder; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(7); Padding = new Thickness(12);
            StackPanel body = new StackPanel(); Child = body;
            DockPanel header = new DockPanel(); body.Children.Add(header);
            Button close = Ui.Button("收起", delegate { Visibility = Visibility.Collapsed; }); close.Padding = new Thickness(7, 3, 7, 3); DockPanel.SetDock(close, Dock.Right); header.Children.Add(close); header.Children.Add(Ui.Text("稍后再提醒", 14, Ui.Ink));
            WrapPanel presets = new WrapPanel { Margin = new Thickness(0, 7, 0, 8) }; body.Children.Add(presets);
            foreach (int value in ReminderOptions.Minutes)
            {
                int minutes = value; Button preset = Ui.Button(ReminderOptions.MinutesLabel(minutes), delegate { window.Snooze(target, DateTime.Now.AddMinutes(minutes), false, minutes); });
                preset.Tag = "snooze-" + minutes; preset.Padding = new Thickness(9, 6, 9, 6); preset.Margin = new Thickness(0, 0, 4, 4); preset.Background = Ui.Brush("#ECEEF1"); presets.Children.Add(preset);
            }
            body.Children.Add(Ui.Text("或指定日期与时间（本机时间）", 12, Ui.Muted));
            Grid row = new Grid { Margin = new Thickness(0, 7, 0, 8) }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) }); body.Children.Add(row);
            DateTime initial = DateTime.Now.AddMinutes(30);
            date = new DatePicker { SelectedDate = initial.Date, MinHeight = 33, Margin = new Thickness(0, 0, 8, 0), Tag = "snooze-date" }; row.Children.Add(date);
            time = new TextBox { Text = initial.ToString("HH:mm"), MinHeight = 33, MaxLength = 5, Background = Ui.Brush("#F3F5F8"), ToolTip = "24 小时制，例如 09:30", Tag = "snooze-time" }; Grid.SetColumn(time, 1); row.Children.Add(time);
            preview = Ui.Text("", 11, Ui.Muted); preview.Tag = "snooze-preview"; preview.Margin = new Thickness(0, 0, 0, 8); body.Children.Add(preview);
            error = Ui.Text("", 11, Ui.Danger); error.Tag = "snooze-error"; body.Children.Add(error);
            Button apply = Ui.Button("延后到此时", delegate
            {
                DateTime at; string problem;
                if (!ReadTime(out at, out problem)) { error.Text = problem; return; }
                error.Text = ""; window.Snooze(target, at, true, 0);
            }, true); apply.Tag = "snooze-custom-apply"; apply.HorizontalAlignment = HorizontalAlignment.Right; body.Children.Add(apply);
            date.SelectedDateChanged += delegate { error.Text = ""; UpdatePreview(); }; time.TextChanged += delegate { error.Text = ""; UpdatePreview(); };
            date.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(delegate { error.Text = ""; UpdatePreview(); }));
            UpdatePreview();
        }
        bool ReadTime(out DateTime at, out string problem)
        {
            at = DateTime.Now; problem = null;
            TextBox entry = date.Template == null ? null : date.Template.FindName("PART_TextBox", date) as TextBox;
            DateTime typed;
            if (entry != null && (!DateTime.TryParse(entry.Text, date.Language.GetSpecificCulture(), DateTimeStyles.AllowWhiteSpaces, out typed) || !date.SelectedDate.HasValue || typed.Date != date.SelectedDate.Value.Date))
            { problem = "日期未填写完整，请选择有效日期。"; return false; }
            return ReminderOptions.ParseTime(date.SelectedDate, time.Text, DateTime.Now, out at, out problem);
        }
        internal void UpdatePreview()
        {
            DateTime at; string problem;
            if (!ReadTime(out at, out problem)) { preview.Text = problem; return; }
            preview.Text = "再次提醒：" + ReminderOptions.TimeLabel(at);
            if (target.Repeat != "none") preview.Text += "\n" + ReminderOptions.NextDescription(target, at) + "\n原计划不变；跨过的重复时间不逐条补发。";
        }
    }
}
