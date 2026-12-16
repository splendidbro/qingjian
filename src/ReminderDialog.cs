using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    public sealed class ReminderDialog : Window
    {
        public ReminderDialog(Note note, Store store) : this(new ReminderTarget(note), store) { }
        public ReminderDialog(ReminderTarget target, Store store)
        {
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "设置提醒 · " + target.Title; Width = 460; Height = Math.Min(535, SystemParameters.WorkArea.Height); ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            DialogUi.Install(this);
            Grid root = new Grid { Tag = "reminder-dialog-body", Margin = new Thickness(22, 18, 22, 18) }; Content = WindowFrame.Wrap(this, root, false, "关闭，保留原有提醒设置");
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            StackPanel heading = new StackPanel { Margin = new Thickness(0, 0, 0, 18) }; root.Children.Add(heading);
            TextBlock title = Ui.Text("设置提醒", 20, Ui.Ink); title.FontFamily = Ui.DisplayFont; title.FontWeight = FontWeights.SemiBold; title.Margin = new Thickness(0, 0, 0, 10); heading.Children.Add(title);
            StackPanel subjectPanel = new StackPanel(); subjectPanel.Children.Add(Ui.Text(target.Item == null ? "整张便签" : "单条待办", 11, Ui.Muted));
            TextBlock subject = Ui.Text(target.Title, 13.5, Ui.Ink); subject.MaxHeight = 42; subject.TextTrimming = TextTrimming.CharacterEllipsis; subject.Margin = new Thickness(0, 4, 0, 0); subject.ToolTip = target.Title; subjectPanel.Children.Add(subject);
            Border subjectBox = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9, 12, 9), Child = subjectPanel };
            subjectBox.SetResourceReference(Border.BackgroundProperty, "AppSubtle"); subjectBox.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            heading.Children.Add(subjectBox);
            StackPanel panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) }; ScrollViewer form = new ScrollViewer { Tag = "reminder-dialog-form", Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }; Grid.SetRow(form, 1); root.Children.Add(form);
            DateTime initial = target.At.HasValue && target.At.Value > DateTime.Now ? target.At.Value : DateTime.Now.AddMinutes(30);
            panel.Children.Add(Ui.Text("提醒日期", 12, Ui.Muted));
            DatePicker date = new DatePicker { Tag = "reminder-date", SelectedDate = initial.Date, Margin = new Thickness(0, 6, 0, 12), Height = 34 }; panel.Children.Add(date);
            Grid row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel timePanel = new StackPanel { Margin = new Thickness(0, 0, 12, 0) }; timePanel.Children.Add(Ui.Text("时间（24 小时制）", 12, Ui.Muted));
            TextBox time = new TextBox { Tag = "reminder-time", Text = initial.ToString("HH:mm"), MaxLength = 5, Background = System.Windows.Media.Brushes.White, BorderThickness = new Thickness(1), BorderBrush = Ui.ControlBorder, Margin = new Thickness(0, 6, 0, 0), Height = 34 }; timePanel.Children.Add(time); row.Children.Add(timePanel);
            StackPanel repeatPanel = new StackPanel(); repeatPanel.Children.Add(Ui.Text("重复", 12, Ui.Muted));
            ComboBox repeat = new ComboBox { Tag = "reminder-repeat", Margin = new Thickness(0, 6, 0, 0), Height = 34 };
            string[] keys = { "none", "daily", "weekdays", "weekly", "monthly", "weekly_multi", "monthly_multi", "interval_days", "yearly", "lunar_yearly" }; foreach (string key in keys) repeat.Items.Add(key == "weekdays" ? "工作日（周一至五）" : Schedule.Label(key)); repeat.SelectedIndex = Math.Max(0, Array.IndexOf(keys, target.Repeat)); repeatPanel.Children.Add(repeat); Grid.SetColumn(repeatPanel, 1); row.Children.Add(repeatPanel); panel.Children.Add(row);
            WrapPanel intervalPanel = new WrapPanel { Tag = "reminder-interval-panel", Margin = new Thickness(0, 10, 0, 0) };
            intervalPanel.Children.Add(Ui.Text("每隔", 12, Ui.Muted));
            TextBox intervalDays = new TextBox { Tag = "reminder-interval-days", Text = target.Repeat == "interval_days" && target.Day >= 2 ? target.Day.ToString() : "3", Width = 64, MaxLength = 3, Margin = new Thickness(8, 0, 8, 0), Height = 30, BorderThickness = new Thickness(1), BorderBrush = Ui.ControlBorder, Background = System.Windows.Media.Brushes.White };
            intervalPanel.Children.Add(intervalDays);
            intervalPanel.Children.Add(Ui.Text("天提醒一次（2–365）", 12, Ui.Muted));
            foreach (UIElement child in intervalPanel.Children) if (child is FrameworkElement) ((FrameworkElement)child).VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(intervalPanel);
            TextBlock lunarHint = Ui.Text("", 12, Ui.Muted); lunarHint.Tag = "reminder-lunar-hint"; lunarHint.Margin = new Thickness(0, 8, 0, 0); panel.Children.Add(lunarHint);
            WrapPanel weekPanel = new WrapPanel { Tag = "reminder-week-options", Margin = new Thickness(0, 12, 0, 0) };
            WrapPanel monthPanel = new WrapPanel { Tag = "reminder-month-options", Margin = new Thickness(0, 12, 0, 0) };
            List<CheckBox> weekChecks = new List<CheckBox>(), monthChecks = new List<CheckBox>();
            string[] weekNames = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
            Action refresh = delegate { };
            for (int i = 0; i < 32; i++)
            {
                CheckBox box = new CheckBox { Tag = i == 31 ? "reminder-month-end" : "reminder-monthday-" + (i + 1), Content = i == 31 ? "月底" : (i + 1).ToString(), Width = 51, Margin = new Thickness(0, 4, 0, 6), IsChecked = target.Repeat == "monthly_multi" && (target.Mask & (1L << i)) != 0 };
                box.Checked += delegate { refresh(); }; box.Unchecked += delegate { refresh(); }; monthChecks.Add(box); monthPanel.Children.Add(box);
                if (i < 7)
                {
                    CheckBox weekday = new CheckBox { Tag = "reminder-weekday-" + i, Content = weekNames[i], Width = 66, Margin = new Thickness(0, 4, 0, 6), IsChecked = target.Repeat == "weekly_multi" && (target.Mask & (1L << i)) != 0 };
                    weekday.Checked += delegate { refresh(); }; weekday.Unchecked += delegate { refresh(); }; weekChecks.Add(weekday); weekPanel.Children.Add(weekday);
                }
            }
            panel.Children.Add(weekPanel); panel.Children.Add(monthPanel);
            TextBlock monthHint = Ui.Text("缺少的日期会跳过；选择「月底」按当月最后一天提醒，同一天不会重复。", 12, Ui.Muted); monthHint.Margin = new Thickness(0, 6, 0, 0); panel.Children.Add(monthHint);
            TextBlock error = Ui.Text("", 12, Ui.Danger);
            TextBlock preview = Ui.Text("", 12, Ui.Ink); preview.Tag = "reminder-plan-preview"; preview.Margin = new Thickness(0, 12, 0, 0); panel.Children.Add(preview);
            Func<long> selectedMask = delegate
            {
                long mask = 0; List<CheckBox> boxes = repeat.SelectedIndex == 5 ? weekChecks : monthChecks;
                if (repeat.SelectedIndex != 5 && repeat.SelectedIndex != 6) return 0;
                for (int i = 0; i < boxes.Count; i++) if (boxes[i].IsChecked == true) mask |= 1L << i;
                return mask;
            };
            Func<int> selectedInterval = delegate
            {
                int daysVal;
                return int.TryParse((intervalDays.Text ?? "").Trim(), out daysVal) ? daysVal : 0;
            };
            refresh = delegate
            {
                error.Text = "";
                weekPanel.Visibility = repeat.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed;
                monthPanel.Visibility = monthHint.Visibility = repeat.SelectedIndex == 6 ? Visibility.Visible : Visibility.Collapsed;
                intervalPanel.Visibility = repeat.SelectedIndex == 7 ? Visibility.Visible : Visibility.Collapsed;
                lunarHint.Visibility = repeat.SelectedIndex == 9 ? Visibility.Visible : Visibility.Collapsed;
                if (repeat.SelectedIndex == 9 && date.SelectedDate.HasValue)
                    lunarHint.Text = "所选日期对应：" + LunarSchedule.DescribeLunarDate(date.SelectedDate.Value) + "（按每年农历同日循环，闰月不重复）";
                DateTime at; string problem;
                if (!ReminderOptions.ParseTime(date.SelectedDate, time.Text, DateTime.Now, out at, out problem)) { preview.Text = problem; return; }
                ReminderTarget draft = new ReminderTarget(new Note());
                if (repeat.SelectedIndex < 0 || !draft.Configure(at, keys[repeat.SelectedIndex], DateTime.Now, selectedMask(), selectedInterval(), out problem)) { preview.Text = problem ?? "请选择重复方式。"; return; }
                preview.Text = "首次提醒：" + ReminderOptions.TimeLabel(draft.At.Value) + (repeat.SelectedIndex == 9 ? "（" + LunarSchedule.DescribeLunarDate(draft.At.Value) + "）" : "");
                DateTime? next = draft.AfterDismiss(draft.At.Value);
                if (next.HasValue) preview.Text += "\n随后：" + ReminderOptions.TimeLabel(next.Value) + (repeat.SelectedIndex == 9 ? "（" + LunarSchedule.DescribeLunarDate(next.Value) + "）" : "");
            };
            repeat.SelectionChanged += delegate { refresh(); }; date.SelectedDateChanged += delegate { refresh(); }; time.TextChanged += delegate { refresh(); }; intervalDays.TextChanged += delegate { refresh(); }; refresh();
            TextBlock help = Ui.Text(target.Item == null ? "整张便签提醒与各待办提醒互不影响。" : "勾选完成后，会取消这条待办的提醒。", 12, Ui.Muted); help.Margin = new Thickness(0, 14, 0, 0); panel.Children.Add(help);
            panel.Children.Add(DialogUi.Details("重复规则与运行说明", "工作日为周一至周五，不含节假日调休。开始日期选在周末时，首次提醒顺延到周一。\n原「每月」单日规则遇缺少日期落在月底；「每月多选」跳过不存在的日期，可单独选择月底。\n待办取消勾选后，可重新设置提醒。\n托盘运行时提醒；退出期间错过的提醒下次启动补发。"));
            error.Tag = "reminder-dialog-error"; error.MinHeight = 22; error.Margin = new Thickness(0, 10, 0, 4); Grid.SetRow(error, 2); root.Children.Add(error);
            StackPanel buttons = new StackPanel { Tag = "reminder-dialog-actions", Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Grid.SetRow(buttons, 3); root.Children.Add(buttons);
            if (target.HasReminder)
                buttons.Children.Add(Ui.Button("取消提醒", delegate { target.Cancel(); store.Touch(this, target.Owner); DialogResult = true; }));
            buttons.Children.Add(Ui.Button("返回", delegate { DialogResult = false; }));
            buttons.Children.Add(Ui.Button("保存提醒", delegate
            {
                DateTime parsed;
                if (!date.SelectedDate.HasValue || !DateTime.TryParseExact(time.Text.Trim(), new[] {"H:mm", "HH:mm"}, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)) { error.Text = "请选择日期，并填写有效时间，例如 09:30。"; return; }
                DateTime at = date.SelectedDate.Value.Date.Add(parsed.TimeOfDay);
                string problem = null;
                if (repeat.SelectedIndex < 0 || !target.Configure(at, keys[repeat.SelectedIndex], DateTime.Now, selectedMask(), selectedInterval(), out problem)) { error.Text = repeat.SelectedIndex < 0 ? "请选择重复方式。" : problem; return; }
                store.Touch(this, target.Owner); DialogResult = true;
            }, true));
        }
    }
}
