using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        sealed class TodoRow
        {
            public Grid Root;
            public TextBox Text;
            public CheckBox Done;
            public Button Grip, Remove, Reminder, Fold, Due;
            public TextBlock DueText, Completed, QuadrantTag;
            public Border Cue;
            public ReminderTarget Target;
        }
        sealed class DragItem
        {
            public Note Note;
            public Todo Item;
            public bool Done;
            public string Token = Guid.NewGuid().ToString("N");
        }
        const string DragFormat = "Qingjian.Checklist.Sort.v1";
        static DragItem activeDrag;
        readonly Dictionary<Todo, TodoRow> rowViews = new Dictionary<Todo, TodoRow>();
        StackPanel completedRows;
        TextBlock pendingHeading;
        Button completedToggle, undoDelete;
        bool syncingRows;

        void InitializeCompletedGroup()
        {
            completedToggle = Ui.Button("", delegate { if (note != null && !note.Deleted) { note.CompletedExpanded = !note.CompletedExpanded; store.Touch(this, note); } });
            completedToggle.Tag = "completed-toggle"; completedToggle.HorizontalContentAlignment = HorizontalAlignment.Left; completedToggle.Padding = new Thickness(0, 8, 0, 8); completedToggle.FontSize = 12; completedToggle.Foreground = Ui.Muted; completedToggle.Margin = new Thickness(0, 10, 0, 0); todoPanel.Children.Add(completedToggle);
            if (compact) { completedToggle.Padding = new Thickness(0, 5, 0, 5); completedToggle.Margin = new Thickness(0, 4, 0, 0); completedToggle.BorderThickness = new Thickness(0, 1, 0, 0); completedToggle.BorderBrush = Ui.Brush("#1C000000"); completedToggle.Foreground = Ui.Muted; }
            completedRows = new StackPanel { Tag = "completed-rows" }; todoPanel.Children.Add(completedRows); SetupReorder(completedRows, true);
        }
        void InitializeUndo(StackPanel parent)
        {
            undoDelete = Ui.Button("", UndoRecentTodo);
            undoDelete.Tag = "undo-delete"; undoDelete.HorizontalAlignment = HorizontalAlignment.Left; undoDelete.Padding = new Thickness(8, 4, 8, 4); undoDelete.Margin = new Thickness(0, 5, 0, 0); undoDelete.FontSize = 11.5; undoDelete.Background = Ui.AccentSoft; undoDelete.Foreground = Ui.Green; parent.Children.Add(undoDelete);
        }
        void UpdateUndo()
        { UpdateUndoNotice(DateTime.Now); }
        void ApplyTypography()
        {
            body.FontSize = note.TextSize == 0 ? (compact ? 14 : 16) : note.TextSize;
            if (!compact) { add.FontSize = body.FontSize; addHint.FontSize = body.FontSize; }
            SetLines(body, note); title.Padding = compact ? new Thickness(0) : note.Dense ? new Thickness(0, 3, 0, 4) : new Thickness(0, 6, 0, 8);
            toolbar.Margin = new Thickness(0, 0, 0, compact ? 0 : note.Dense ? 5 : 12);
        }
        static void SetLines(TextBox text, Note n)
        { TextBlock.SetLineHeight(text, text.FontSize * n.LineSpacing / 100.0); TextBlock.SetLineStackingStrategy(text, LineStackingStrategy.BlockLineHeight); }
        void BuildTodos()
        {
            syncingRows = true;
            try
            {
                foreach (Todo stale in rowViews.Keys.Where(t => !note.Todos.Contains(t)).ToList())
                {
                    TodoRow old = rowViews[stale]; Panel parent = old.Root.Parent as Panel; if (parent != null) parent.Children.Remove(old.Root);
                    itemReminderButtons.Remove(old.Target); rowViews.Remove(stale);
                }
                foreach (Todo item in note.Todos)
                {
                    TodoRow view; if (!rowViews.TryGetValue(item, out view)) { view = CreateRow(note, item); rowViews.Add(item, view); itemReminderButtons[view.Target] = view.Reminder; }
                    ReplaceBoundText(view.Text, item.Text);
                    if (view.Done.IsChecked != item.Done) view.Done.IsChecked = item.Done;
                    view.Text.FontSize = body.FontSize; SetLines(view.Text, note);
                    view.Text.Opacity = item.Done ? 0.8 : 1; Ui.SetInkRole(view.Text, item.Done ? 2 : 1);
                    view.Text.Foreground = item.Done ? Ui.NoteMuted(note.Color) : Ui.NoteInk(note.Color);
                    int padding = compact ? (note.Dense ? 1 : 3) : note.Dense ? 3 : 5;
                    view.Text.Padding = new Thickness(0, padding, 4, padding); view.Root.Margin = new Thickness(0, 0, 0, compact ? 1 : note.Dense ? 3 : 7);
                    view.Done.Margin = new Thickness(0, padding + 3, 0, 0); view.Grip.Margin = view.Remove.Margin = new Thickness(0, padding, 0, 0);
                    bool longText = item.Text.Length > 80 || item.Text.Contains("\n");
                    view.Fold.Visibility = longText ? Visibility.Visible : Visibility.Collapsed; view.Fold.Content = item.TextCollapsed ? "展开全文 ▾" : "收起 ▴";
                    view.Text.MaxHeight = longText && item.TextCollapsed ? view.Text.FontSize * note.LineSpacing / 100.0 * 3 + padding * 2 : double.PositiveInfinity;
                    if (longText && item.TextCollapsed) view.Text.ScrollToHome();
                    if (view.QuadrantTag != null)
                    {
                        bool showQ = !item.Done && item.Quadrant >= 1 && item.Quadrant <= 4;
                        view.QuadrantTag.Visibility = showQ ? Visibility.Visible : Visibility.Collapsed;
                        if (showQ)
                        {
                            view.QuadrantTag.Text = "Q" + item.Quadrant + " " + ExportPackages.QuadrantName(item.Quadrant);
                            view.QuadrantTag.Foreground = item.Quadrant == 1 ? Ui.NoteWarning(note.Color) : Ui.NoteMuted(note.Color);
                        }
                    }
                }
                ArrangeRows(rows, note.Todos.Where(t => !t.Done).Select(t => rowViews[t].Root).ToList());
                ArrangeRows(completedRows, note.Todos.Where(t => t.Done).Select(t => rowViews[t].Root).ToList());
                pendingHeading.Text = "待完成 · " + note.Todos.Count(t => !t.Done);
                pendingHeading.Visibility = !compact && note.Todos.Any(t => !t.Done) ? Visibility.Visible : Visibility.Collapsed;
                completedToggle.Content = (note.CompletedExpanded ? "▾ " : "▸ ") + "已完成 · " + note.Todos.Count(t => t.Done);
                completedToggle.Visibility = note.Todos.Any(t => t.Done) ? Visibility.Visible : Visibility.Collapsed;
                completedToggle.ToolTip = note.CompletedExpanded ? "收起已完成事项" : "展开已完成事项";
                completedRows.Visibility = note.CompletedExpanded ? Visibility.Visible : Visibility.Collapsed;
            }
            finally { syncingRows = false; }
        }
        static void ArrangeRows(StackPanel panel, List<Grid> desired)
        {
            foreach (UIElement child in panel.Children.Cast<UIElement>().Where(x => !desired.Contains(x)).ToList()) panel.Children.Remove(child);
            for (int index = 0; index < desired.Count; index++)
            {
                Grid row = desired[index]; if (index < panel.Children.Count && ReferenceEquals(panel.Children[index], row)) continue;
                Panel old = row.Parent as Panel; if (old != null) old.Children.Remove(row); panel.Children.Insert(index, row);
            }
        }
        TodoRow CreateRow(Note owner, Todo item)
        {
            TodoRow view = new TodoRow(); Grid row = view.Root = new Grid { Tag = item };
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(19) }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(23) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            if (compact) { row.ColumnDefinitions[0].Width = new GridLength(10); row.ColumnDefinitions[1].Width = new GridLength(20); row.ColumnDefinitions[3].Width = new GridLength(20); }
            view.Grip = Ui.Button("⠿", delegate { }); view.Grip.Tag = "sort-grip"; view.Grip.Padding = new Thickness(0); view.Grip.FontSize = 16; view.Grip.Foreground = Ui.Muted; view.Grip.Cursor = Cursors.SizeAll; view.Grip.VerticalAlignment = VerticalAlignment.Top; view.Grip.ToolTip = "拖动调整同组顺序；右键可上移/下移，或聚焦后按 Alt + ↑ / ↓"; row.Children.Add(view.Grip);
            view.Done = new CheckBox { IsChecked = item.Done, VerticalAlignment = VerticalAlignment.Top, ToolTip = "标记完成" }; SetColumn(view.Done, 1); row.Children.Add(view.Done);
            view.Text = new TextBox { Text = item.Text, TextWrapping = TextWrapping.Wrap, MaxLength = 2000, AcceptsReturn = true, ToolTip = "Enter 新增下一项；Shift + Enter 在当前事项内换行" }; SetColumn(view.Text, 2); row.Children.Add(view.Text); ConfigureInput(view.Text, item);
            view.Text.GotKeyboardFocus += delegate { if (item.TextCollapsed && Checklist.CanEdit(owner, item)) { item.TextCollapsed = false; store.Touch(this, owner); } };
            view.Text.TextChanged += delegate { if (!binding && !syncingRows && note == owner && Checklist.CanEdit(owner, item)) { item.Text = view.Text.Text; store.Touch(this, owner); } };
            RoutedEventHandler doneChanged = delegate { if (!binding && !syncingRows && note == owner && Checklist.CanEdit(owner, item)) { item.SetDone(view.Done.IsChecked == true); store.Touch(this, owner); } };
            view.Done.Checked += doneChanged; view.Done.Unchecked += doneChanged;
            view.Remove = Ui.Button("×", delegate { if (note == owner && Checklist.Remove(owner, item)) store.Touch(this, owner); }); view.Remove.Padding = new Thickness(3); view.Remove.ToolTip = "删除此待办（可撤销）"; view.Remove.VerticalAlignment = VerticalAlignment.Top; SetColumn(view.Remove, 3); row.Children.Add(view.Remove);
            view.Target = new ReminderTarget(owner, item); view.Reminder = Ui.Button("", delegate { if (note == owner) controller.SetTodoReminder(owner, item, Window.GetWindow(this)); });
            view.Reminder.Tag = item; view.Reminder.HorizontalContentAlignment = HorizontalAlignment.Left; view.Reminder.Padding = new Thickness(0, 2, 5, 4); SetColumn(view.Reminder, 2); SetRow(view.Reminder, 1); SetColumnSpan(view.Reminder, 2); row.Children.Add(view.Reminder);
            WrapPanel dates = new WrapPanel(); SetColumn(dates, 2); SetRow(dates, 2); SetColumnSpan(dates, 2); row.Children.Add(dates);
            view.DueText = Ui.Text("", 11, Ui.Muted);
            view.Due = Ui.Button("", delegate { if (note == owner) datePopup.Open(view.Due, owner, item); }); view.Due.Tag = "todo-due"; view.Due.Content = view.DueText; view.Due.Opacity = 1; view.Due.Padding = new Thickness(0, 2, 9, 3); dates.Children.Add(view.Due);
            view.Completed = Ui.Text("", 11, Ui.Muted); view.Completed.Tag = "todo-completed-at"; view.Completed.Margin = new Thickness(0, 2, 0, 3); dates.Children.Add(view.Completed);
            view.QuadrantTag = Ui.Text("", 10.5, Ui.Muted); view.QuadrantTag.Tag = "todo-quadrant-tag"; view.QuadrantTag.Margin = new Thickness(0, 2, 8, 3); view.QuadrantTag.Visibility = Visibility.Collapsed; dates.Children.Add(view.QuadrantTag);
            view.Fold = Ui.Button("", delegate { if (Checklist.CanEdit(owner, item)) { item.TextCollapsed = !item.TextCollapsed; store.Touch(this, owner); } }); view.Fold.Tag = "fold-item"; view.Fold.FontSize = 11; view.Fold.Foreground = Ui.Muted; view.Fold.Padding = new Thickness(0, 2, 0, 3); view.Fold.HorizontalAlignment = HorizontalAlignment.Left; SetColumn(view.Fold, 2); SetRow(view.Fold, 3); row.Children.Add(view.Fold);
            view.Cue = new Border { Height = 2, Background = Ui.Green, IsHitTestVisible = false, Visibility = Visibility.Collapsed }; SetColumnSpan(view.Cue, 4); SetRowSpan(view.Cue, 4); row.Children.Add(view.Cue);
            InitializeGrip(view.Grip, owner, item);
            {
                // Keep text editing's native context menu; the grip also opens task actions.
                ContextMenu menu = view.Grip.ContextMenu;
                MenuItem setReminder = new MenuItem { Header = "设置此项提醒…" };
                setReminder.Click += delegate { if (note == owner) controller.SetTodoReminder(owner, item, Window.GetWindow(this)); };
                menu.Items.Insert(0, setReminder); menu.Items.Insert(1, new Separator());
                AddDateMenu(menu, view, owner, item);
                MenuItem quadMenu = new MenuItem { Header = "四象限" };
                string[] qNames = { "未设象限", "Q1 · 重要且紧急", "Q2 · 重要不紧急", "Q3 · 紧急不重要", "Q4 · 不重要不紧急" };
                MenuItem[] qItems = new MenuItem[5];
                for (int qi = 1; qi <= 4; qi++)
                {
                    int targetQ = qi;
                    MenuItem qm = qItems[qi] = new MenuItem { Header = qNames[qi], IsCheckable = true };
                    qm.Click += delegate { if (note == owner && Checklist.CanEdit(owner, item)) { item.Quadrant = targetQ; store.Touch(this, owner); } };
                    quadMenu.Items.Add(qm);
                }
                quadMenu.Items.Add(new Separator());
                MenuItem qClear = qItems[0] = new MenuItem { Header = "清除象限" };
                qClear.Click += delegate { if (note == owner && Checklist.CanEdit(owner, item)) { item.Quadrant = 0; store.Touch(this, owner); } };
                quadMenu.Items.Add(qClear);
                menu.Items.Add(quadMenu);
                menu.Opened += delegate { bool editable = !item.Done && Checklist.CanEdit(owner, item); quadMenu.IsEnabled = editable; for (int qi = 1; qi <= 4; qi++) qItems[qi].IsChecked = item.Quadrant == qi; qClear.IsEnabled = editable && item.Quadrant > 0; };
                menu.Items.Add(new Separator()); MenuItem remove = new MenuItem { Header = "删除此项（可撤销）" };
                remove.Click += delegate { if (note == owner && Checklist.Remove(owner, item)) store.Touch(this, owner); }; menu.Items.Add(remove);
                menu.Opened += delegate { setReminder.IsEnabled = !item.Done && Checklist.CanEdit(owner, item); };
                row.ContextMenu = menu;
                view.Grip.ToolTip = "拖动排序；点击或右键设置截止日期、提醒等";
                Action reveal = delegate { bool active = row.IsMouseOver || row.IsKeyboardFocusWithin || menu.IsOpen; view.Grip.Opacity = active ? 1 : compact ? 0 : .4; view.Remove.Opacity = active ? 1 : 0; };
                row.MouseEnter += delegate { reveal(); }; row.MouseLeave += delegate { reveal(); }; row.IsKeyboardFocusWithinChanged += delegate { reveal(); }; menu.Opened += delegate { reveal(); }; menu.Closed += delegate { reveal(); }; reveal();
                view.Grip.Click += delegate { menu.PlacementTarget = view.Grip; menu.IsOpen = true; };
                System.Windows.Automation.AutomationProperties.SetName(view.Grip, "事项操作：" + item.Text);
                menu.Opened += delegate { StickyWindow window = Window.GetWindow(this) as StickyWindow; if (window != null) window.HoldForMenu(true); };
                menu.Closed += delegate { StickyWindow window = Window.GetWindow(this) as StickyWindow; if (window != null) window.HoldForMenu(false); };
            }
            return view;
        }
        void InitializeGrip(Button grip, Note owner, Todo item)
        {
            Point start = new Point(); bool pressed = false;
            grip.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { start = e.GetPosition(grip); pressed = true; };
            grip.PreviewMouseLeftButtonUp += delegate { pressed = false; };
            grip.PreviewMouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed || !Checklist.CanEdit(owner, item) || note != owner) return;
                Point current = e.GetPosition(grip);
                if (Math.Abs(current.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(current.X - start.X) < SystemParameters.MinimumHorizontalDragDistance) return;
                pressed = false; grip.ReleaseMouseCapture(); activeDrag = new DragItem { Note = owner, Item = item, Done = item.Done };
                try { DragDrop.DoDragDrop(grip, new DataObject(DragFormat, activeDrag.Token), DragDropEffects.Move); }
                finally { activeDrag = null; ClearDropCue(); }
                e.Handled = true;
            };
            Action<int> move = direction => { if (note == owner && Checklist.MoveBy(owner, item, direction)) { store.Touch(this, owner); grip.Focus(); } };
            ContextMenu menu = new ContextMenu(); MenuItem up = new MenuItem { Header = "上移", InputGestureText = "Alt+↑" }, down = new MenuItem { Header = "下移", InputGestureText = "Alt+↓" };
            up.Click += delegate { move(-1); }; down.Click += delegate { move(1); }; menu.Items.Add(up); menu.Items.Add(down); grip.ContextMenu = menu;
            menu.Opened += delegate { var group = owner.Todos.Where(t => t.Done == item.Done).ToList(); int at = group.IndexOf(item); up.IsEnabled = Checklist.CanEdit(owner, item) && at > 0; down.IsEnabled = Checklist.CanEdit(owner, item) && at < group.Count - 1; };
            grip.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { Key key = e.Key == Key.System ? e.SystemKey : e.Key; if (Keyboard.Modifiers == ModifierKeys.Alt && (key == Key.Up || key == Key.Down)) { move(key == Key.Up ? -1 : 1); e.Handled = true; } };
        }
        void SetupReorder(StackPanel section, bool done)
        {
            section.AllowDrop = true;
            section.DragOver += delegate(object sender, DragEventArgs e)
            {
                if (activeDrag == null) return;
                Todo anchor; bool before;
                bool valid = CurrentDrag(e, done) && LocateDrop(activeDrag.Item, done, e.GetPosition(section).Y, out anchor, out before);
                ClearDropCue();
                if (valid)
                {
                    LocateDrop(activeDrag.Item, done, e.GetPosition(section).Y, out anchor, out before);
                    rowViews[anchor].Cue.VerticalAlignment = before ? VerticalAlignment.Top : VerticalAlignment.Bottom; rowViews[anchor].Cue.Visibility = Visibility.Visible;
                    double y = e.GetPosition(todoScroll).Y;
                    if (y < 24) todoScroll.ScrollToVerticalOffset(todoScroll.VerticalOffset - 14);
                    else if (y > todoScroll.ActualHeight - 24) todoScroll.ScrollToVerticalOffset(todoScroll.VerticalOffset + 14);
                }
                e.Effects = valid ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true;
            };
            section.DragLeave += delegate { ClearDropCue(); };
            section.Drop += delegate(object sender, DragEventArgs e)
            {
                if (activeDrag == null) return;
                bool moved = CurrentDrag(e, done) && DropTodo(activeDrag.Item, done, e.GetPosition(section).Y);
                ClearDropCue(); e.Effects = moved ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true;
            };
        }
        bool CurrentDrag(DragEventArgs e, bool done)
        { return activeDrag != null && activeDrag.Note == note && activeDrag.Done == done && activeDrag.Item.Done == done && e.Data.GetDataPresent(DragFormat) && object.Equals(e.Data.GetData(DragFormat), activeDrag.Token); }
        void ClearDropCue() { foreach (TodoRow row in rowViews.Values) row.Cue.Visibility = Visibility.Collapsed; }
        internal bool LocateDrop(Todo item, bool done, double y, out Todo anchor, out bool before)
        {
            anchor = null; before = false;
            if (!Checklist.CanEdit(note, item) || item.Done != done || done && !note.CompletedExpanded || double.IsNaN(y) || double.IsInfinity(y)) return false;
            StackPanel panel = done ? completedRows : rows; var group = note.Todos.Where(t => t.Done == done).ToList();
            foreach (Todo candidate in group)
            {
                TodoRow view; if (!rowViews.TryGetValue(candidate, out view)) return false;
                double middle = view.Root.TranslatePoint(new Point(0, view.Root.ActualHeight / 2), panel).Y;
                if (y < middle) { anchor = candidate; before = true; return true; }
            }
            anchor = group.LastOrDefault(); return anchor != null;
        }
        internal bool DropTodo(Todo item, bool done, double y)
        {
            Todo anchor; bool before;
            if (!LocateDrop(item, done, y, out anchor, out before) || !Checklist.Move(note, item, anchor, before)) return false;
            store.Touch(this, note); return true;
        }
    }
}
