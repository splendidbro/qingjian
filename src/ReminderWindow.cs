using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    public sealed class ReminderWindow : Window
    {
        readonly Controller controller;
        readonly StackPanel cards;
        readonly TextBlock closeHint, count, error;
        readonly Dictionary<string, ReminderCard> current = new Dictionary<string, ReminderCard>();
        readonly DispatcherTimer clock;
        public ReminderWindow(Controller c)
        {
            controller = c; Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "轻笺 · 到时间了"; Width = 490; Height = Math.Min(650, SystemParameters.WorkArea.Height); MinWidth = 370; MinHeight = Math.Min(340, Height);
            Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            DialogUi.Install(this);
            DockPanel root = new DockPanel { Tag = "reminder-body", Margin = new Thickness(22, 18, 22, 18) }; Content = WindowFrame.Wrap(this, root, false, "按设置处理全部待提醒事项并关闭");
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) }; DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
            DockPanel heading = new DockPanel(); header.Children.Add(heading);
            count = Ui.Text("", 12, Ui.Muted); count.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(count, Dock.Right); heading.Children.Add(count); TextBlock headingTitle = Ui.Text("到时间了", 20, Ui.Ink); headingTitle.FontFamily = Ui.DisplayFont; headingTitle.FontWeight = FontWeights.SemiBold; heading.Children.Add(headingTitle);
            closeHint = Ui.Text("", 12, Ui.Muted); closeHint.Tag = "reminder-close-hint"; closeHint.LineHeight = 19;
            Border hintBox = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 10, 0, 0), Child = closeHint, ToolTip = "关闭方式可在「设置与备份 → 常规」修改。" };
            hintBox.SetResourceReference(Border.BackgroundProperty, "AppSubtle"); hintBox.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            header.Children.Add(hintBox);
            error = Ui.Text("", 12, Ui.Danger); error.Tag = "reminder-action-error"; error.Visibility = Visibility.Collapsed; error.Margin = new Thickness(0, 0, 0, 10); DockPanel.SetDock(error, Dock.Top); root.Children.Add(error);
            cards = new StackPanel(); root.Children.Add(new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; clock.Tick += delegate { Refresh(); };
            IsVisibleChanged += delegate { if (IsVisible) { Refresh(); if (IsVisible) clock.Start(); } else clock.Stop(); };
            Closed += delegate { clock.Stop(); };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (controller.Exiting) return;
                e.Cancel = true; string problem; DateTime now = DateTime.Now;
                if (ReminderCommit.Apply(controller.Store, ReminderEngine.Pending(controller.Store.Data), delegate { ReminderOptions.ClosePending(controller.Store.Data, controller.Settings.Current, now); }, out problem))
                { SetError(null); Refresh(); Hide(); }
                else SetError(problem);
            };
        }
        void SetError(string message) { error.Text = message ?? ""; error.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible; }
        public void Refresh()
        {
            closeHint.Text = ReminderOptions.CloseDescription(controller.Settings.Current);
            List<ReminderTarget> pending = ReminderEngine.Pending(controller.Store.Data);
            HashSet<string> keys = new HashSet<string>(); DateTime now = DateTime.Now;
            foreach (ReminderTarget target in pending)
            {
                string key = target.Owner.Id + ":" + (target.Item == null ? "note" : target.Item.Id); keys.Add(key);
                ReminderCard card;
                if (current.TryGetValue(key, out card) && (card.Target.Owner != target.Owner || card.Target.Item != target.Item))
                { cards.Children.Remove(card); current.Remove(key); card = null; }
                if (card == null) { card = new ReminderCard(this, target); current.Add(key, card); cards.Children.Add(card); }
                card.Update(controller.Settings.Current, now);
            }
            foreach (string key in current.Keys.Where(k => !keys.Contains(k)).ToList()) { cards.Children.Remove(current[key]); current.Remove(key); }
            count.Text = pending.Count + " 项待处理";
            if (pending.Count == 0) Hide();
        }
        bool Valid(ReminderTarget target) { return controller.Store.Data.Notes.Contains(target.Owner) && target.Enabled && target.Pending; }
        internal bool Snooze(ReminderTarget target, DateTime at, bool custom, int minutes)
        {
            DateTime now = DateTime.Now;
            if (!Valid(target) || at <= now) { SetError(at <= now ? "请选择未来的提醒时间。" : "此提醒已经处理，请重新选择。"); return false; }
            AppSettings next = controller.Settings.Current.Copy(); next.LastSnoozeCustom = custom; if (!custom) next.LastSnoozeMinutes = minutes;
            try { if (next.LastSnoozeCustom != controller.Settings.Current.LastSnoozeCustom || next.LastSnoozeMinutes != controller.Settings.Current.LastSnoozeMinutes) controller.Settings.Save(next); }
            catch (Exception ex) { SetError("未能记住延后选项，此提醒仍保留。" + ex.Message); return false; }
            return Commit(target, delegate { string problem; if (!target.SnoozeTo(at, now, out problem)) throw new InvalidOperationException(problem); });
        }
        bool Commit(ReminderTarget target, Action action)
        {
            if (!Valid(target)) { SetError("此提醒已经处理，请重新选择。"); Refresh(); return false; }
            string problem;
            if (!ReminderCommit.Apply(controller.Store, new[] { target }, action, out problem)) { SetError(problem); return false; }
            SetError(null); Refresh(); return true;
        }
        sealed class ReminderCard : Border
        {
            internal readonly ReminderTarget Target;
            readonly ReminderWindow window;
            readonly StackPanel details;
            readonly TextBlock origin, title, due, next, help, preview;
            readonly Button quick, dismiss;
            readonly SnoozePanel picker;
            internal ReminderCard(ReminderWindow parent, ReminderTarget target)
            {
                Target = target; window = parent; Tag = target; CornerRadius = new CornerRadius(8); BorderThickness = new Thickness(1); BorderBrush = Ui.Brush("#1F000000"); Margin = new Thickness(0, 0, 0, 10); Padding = new Thickness(16);
                StackPanel body = new StackPanel(); Child = body; details = new StackPanel(); body.Children.Add(details);
                origin = Ui.Text("", 11, Ui.Muted); details.Children.Add(origin);
                title = Ui.Text("", 18, Ui.Ink); title.MaxHeight = 80; title.TextTrimming = TextTrimming.CharacterEllipsis; title.Margin = new Thickness(0, 7, 0, 6); details.Children.Add(title);
                preview = Ui.Text("", 12, Ui.Muted); preview.MaxHeight = 44; preview.Margin = new Thickness(0, 0, 0, 8); details.Children.Add(preview);
                due = Ui.Text("", 12, Ui.Muted); details.Children.Add(due);
                next = Ui.Text("", 12, Ui.Muted); next.Tag = "reminder-next"; next.Margin = new Thickness(0, 4, 0, 12); details.Children.Add(next);
                WrapPanel actions = new WrapPanel(); details.Children.Add(actions);
                dismiss = Ui.Button("", delegate { window.Commit(target, delegate { target.Dismiss(DateTime.Now); }); }, true); actions.Children.Add(dismiss);
                if (target.Item != null) { Button done = Ui.Button("标记完成", delegate { window.Commit(target, delegate { target.Complete(); target.Owner.Updated = DateTime.Now; }); }); done.ToolTip = "完成此待办，同时取消此项后续提醒"; actions.Children.Add(done); }
                actions.Children.Add(Ui.Button("查看", delegate { window.controller.ShowMain(target.Owner); }));
                WrapPanel snooze = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) }; details.Children.Add(snooze);
                quick = Ui.Button("", delegate
                {
                    AppSettings settings = window.controller.Settings.Current;
                    if (settings.LastSnoozeCustom) ShowPicker(true);
                    else window.Snooze(target, DateTime.Now.AddMinutes(settings.LastSnoozeMinutes), false, settings.LastSnoozeMinutes);
                }); quick.Tag = "reminder-quick-snooze"; snooze.Children.Add(quick);
                Button choose = Ui.Button("更多时间 ▾", delegate { ShowPicker(false); }); choose.Tag = "reminder-snooze-options"; snooze.Children.Add(choose);
                help = Ui.Text("", 11, Ui.Muted); help.Margin = new Thickness(0, 9, 0, 0); details.Children.Add(help);
                picker = new SnoozePanel(window, target) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) }; body.Children.Add(picker);
            }
            void ShowPicker(bool custom)
            {
                bool show = custom || picker.Visibility != Visibility.Visible;
                picker.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                if (show) { picker.UpdatePreview(); picker.BringIntoView(); }
            }
            internal void Update(AppSettings settings, DateTime now)
            {
                Note note = Target.Owner; Background = Ui.Paper(note.Color);
                origin.Text = (Target.Item == null ? "整张便签" : "待办 · " + note.DisplayTitle) + " · " + Schedule.Describe(Target.Repeat, Target.Mask);
                title.Text = Target.Title; title.ToolTip = Target.Title;
                preview.Text = Target.Item == null ? note.Preview : ""; preview.Visibility = string.IsNullOrWhiteSpace(preview.Text) ? Visibility.Collapsed : Visibility.Visible;
                due.Text = "本次提醒：" + (Target.EffectiveAt.HasValue ? ReminderOptions.TimeLabel(Target.EffectiveAt.Value) : "待处理") + (Target.SnoozeUntil.HasValue ? " · 已延后" : "");
                next.Text = ReminderOptions.NextDescription(Target, now);
                dismiss.Content = Target.Repeat == "none" ? "知道了" : "本次已处理";
                dismiss.ToolTip = next.Text + (Target.Item != null ? "（不勾选待办）" : "");
                quick.Content = settings.LastSnoozeCustom ? "指定时间…" : ReminderOptions.MinutesLabel(settings.LastSnoozeMinutes);
                help.Text = Target.Item == null ? "稍后提醒仅延后本次，重复计划保持不变。" : (Target.Repeat == "none" ? "「知道了」不勾选待办；「标记完成」完成此项。" : "「本次已处理」保留待办；「标记完成」结束此项和后续提醒。");
                Ui.TintNote(details, note);
            }
        }
    }
}
