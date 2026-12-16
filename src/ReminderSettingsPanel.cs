using System;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    internal sealed class ReminderSettingsPanel : StackPanel
    {
        readonly RadioButton snooze, dismiss;
        readonly ComboBox minutes;
        readonly TextBlock summary;
        internal ReminderSettingsPanel(AppSettings settings)
        {
            Children.Add(Ui.Text("关闭提醒窗口时", 16, Ui.Ink));
            string group = "reminder-close-" + Guid.NewGuid().ToString("N");
            snooze = new RadioButton { Content = "稍后再提醒", GroupName = group, Margin = new Thickness(0, 12, 0, 8), Tag = "reminder-close-snooze", IsChecked = settings.ReminderCloseAction == "snooze" }; Children.Add(snooze);
            minutes = new ComboBox { MinHeight = 32, Width = 150, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(20, 0, 0, 8), Tag = "reminder-close-minutes" };
            foreach (int value in ReminderOptions.Minutes) minutes.Items.Add(ReminderOptions.MinutesLabel(value));
            minutes.SelectedIndex = Array.IndexOf(ReminderOptions.Minutes, settings.ReminderCloseMinutes); Children.Add(minutes);
            dismiss = new RadioButton { Content = "结束本次提醒", GroupName = group, Margin = new Thickness(0, 4, 0, 8), Tag = "reminder-close-dismiss", IsChecked = settings.ReminderCloseAction == "dismiss" }; Children.Add(dismiss);
            summary = Ui.Text("", 12, Ui.Muted); summary.Tag = "reminder-close-summary"; summary.LineHeight = 19; Children.Add(summary);
            TextBlock help = Ui.Text("对窗口内所有未处理提醒生效。修改后点击「保存设置」。\n延后按钮单独记住上次选项，不改变这里的关闭规则。", 11, Ui.Muted); help.Margin = new Thickness(0, 8, 0, 0); Children.Add(help);
            snooze.Checked += delegate { Update(); }; dismiss.Checked += delegate { Update(); }; minutes.SelectionChanged += delegate { Update(); }; Update();
        }
        void Update()
        {
            minutes.IsEnabled = snooze.IsChecked == true;
            AppSettings draft = new AppSettings(); ApplyTo(draft); summary.Text = ReminderOptions.CloseDescription(draft);
        }
        internal void ApplyTo(AppSettings settings)
        { settings.ReminderCloseAction = dismiss.IsChecked == true ? "dismiss" : "snooze"; settings.ReminderCloseMinutes = ReminderOptions.Minutes[Math.Max(0, minutes.SelectedIndex)]; }
    }
}
