using System;
using System.Windows;
using System.Windows.Controls;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        readonly TodoDatePopup datePopup;
        internal bool DatePopupOpen { get { return datePopup.IsOpen; } }
        internal void CloseFloatingPanels() { datePopup.Close(); appearancePopup.Close(); ClosePasteMenu(); CloseEditorMenu(); }
        internal bool RevealTodo(Todo item)
        {
            if (!Checklist.CanEdit(note, item)) return false;
            if (item.Done && !note.CompletedExpanded) { note.CompletedExpanded = true; store.Touch(this, note); }
            TodoRow view; if (!rowViews.TryGetValue(item, out view)) return false;
            UpdateLayout(); view.Root.BringIntoView(); view.Text.Focus(); return true;
        }
        void SetDueDate(Note owner, Todo item, DateTime? date)
        { if (note == owner && TodoDates.Set(owner, item, date)) store.Touch(this, owner); }
        void AddDateMenu(ContextMenu menu, TodoRow view, Note owner, Todo item)
        {
            MenuItem dates = new MenuItem { Header = "截止日期", Tag = "todo-dates" };
            MenuItem today = new MenuItem { Header = "今天", Tag = "due-today" };
            MenuItem tomorrow = new MenuItem { Header = "明天", Tag = "due-tomorrow" };
            MenuItem custom = new MenuItem { Header = "选择日期…", Tag = "due-custom" };
            MenuItem clear = new MenuItem { Header = "清除截止日期", Tag = "due-clear" };
            today.Click += delegate { SetDueDate(owner, item, DateTime.Today); };
            tomorrow.Click += delegate { SetDueDate(owner, item, DateTime.Today.AddDays(1)); };
            // Wait for the context menu to release mouse capture before opening another popup.
            custom.Click += delegate { Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(delegate { if (IsVisible && note == owner) datePopup.Open(view.Grip, owner, item); })); };
            clear.Click += delegate { SetDueDate(owner, item, null); };
            dates.Items.Add(today); dates.Items.Add(tomorrow); dates.Items.Add(custom); dates.Items.Add(new Separator()); dates.Items.Add(clear);
            menu.Items.Insert(0, dates);
            menu.Opened += delegate { dates.IsEnabled = note == owner && TodoDates.CanSet(owner, item); clear.IsEnabled = item.DueDate.HasValue; today.IsChecked = item.DueDate == DateTime.Today; tomorrow.IsChecked = item.DueDate == DateTime.Today.AddDays(1); };
        }
        internal void RefreshDateLabels(DateTime now)
        {
            if (note == null) return;
            foreach (var pair in rowViews)
            {
                Todo item = pair.Key; TodoRow view = pair.Value; bool overdue = TodoDates.IsOverdue(item, now);
                string due = TodoDates.DueLabel(item, now), done = TodoDates.CompletedLabel(item, now);
                view.DueText.Text = due; view.Due.Visibility = due.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                view.Due.IsEnabled = TodoDates.CanSet(note, item);
                view.DueText.Foreground = overdue ? Ui.NoteWarning(note.Color) : Ui.NoteMuted(note.Color); Ui.SetInkRole(view.DueText, overdue ? 3 : 2);
                view.Due.ToolTip = item.DueDate.HasValue ? "截止日期：" + item.DueDate.Value.ToString("yyyy-MM-dd") + (item.Done ? "" : "\n点击修改；截止日期不会触发提醒") : "";
                view.Completed.Text = done; view.Completed.Visibility = done.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                view.Completed.Foreground = Ui.NoteMuted(note.Color); Ui.SetInkRole(view.Completed, 2);
                view.Completed.ToolTip = item.CompletedAt.HasValue ? "完成于 " + item.CompletedAt.Value.ToString("yyyy-MM-dd HH:mm:ss") : "";
            }
        }
    }
}
