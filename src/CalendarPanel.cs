using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class CalendarPanel : Grid, IDisposable
    {
        sealed class DayEvent
        {
            public Note Note;
            public Todo Todo;
            public string Label;
            public bool IsReminder;
            public bool Done;
            public bool Overdue;
        }

        readonly Store store;
        readonly Action<Note, Todo> openNote;
        readonly TextBlock monthLabel, agendaHeading, agendaSub;
        readonly UniformGrid grid;
        readonly StackPanel agendaRows;
        readonly TextBox quickAdd;
        DateTime monthStart;
        DateTime selectedDate;
        internal DateTime SelectedDate { get { return selectedDate; } }
        string query = "";
        bool active;
        internal event Action<int> ResultsChanged;

        internal CalendarPanel(Store store, Action<Note, Todo> openNote)
        {
            this.store = store; this.openNote = openNote; Tag = "calendar-panel";
            selectedDate = DateTime.Today;
            monthStart = new DateTime(selectedDate.Year, selectedDate.Month, 1);

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(252) });

            // Left: Month controls + 7-col grid
            Grid left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition());
            Children.Add(left);

            DockPanel nav = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            StackPanel navBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(navBtns, Dock.Right);
            Button prev = Ui.Button("‹", delegate { ShiftMonth(-1); }); prev.Tag = "cal-prev"; prev.Padding = new Thickness(10, 4, 10, 4); prev.Margin = new Thickness(0, 0, 4, 0); navBtns.Children.Add(prev);
            Button today = Ui.Button("今天", delegate { selectedDate = DateTime.Today; monthStart = new DateTime(selectedDate.Year, selectedDate.Month, 1); Refresh(); }); today.Tag = "cal-today"; today.Padding = new Thickness(10, 4, 10, 4); today.Margin = new Thickness(0, 0, 4, 0); navBtns.Children.Add(today);
            Button next = Ui.Button("›", delegate { ShiftMonth(1); }); next.Tag = "cal-next"; next.Padding = new Thickness(10, 4, 10, 4); navBtns.Children.Add(next);
            nav.Children.Add(navBtns);
            monthLabel = Ui.Text("", 16, Ui.Ink); monthLabel.FontFamily = Ui.DisplayFont; monthLabel.FontWeight = FontWeights.SemiBold; monthLabel.VerticalAlignment = VerticalAlignment.Center;
            nav.Children.Add(monthLabel);
            left.Children.Add(nav);

            UniformGrid weekdays = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 4) };
            foreach (string d in new[] { "一", "二", "三", "四", "五", "六", "日" })
            {
                TextBlock wd = Ui.Text(d, 11.5, Ui.Muted); wd.HorizontalAlignment = HorizontalAlignment.Center; wd.Margin = new Thickness(0, 2, 0, 2);
                weekdays.Children.Add(wd);
            }
            Grid.SetRow(weekdays, 1); left.Children.Add(weekdays);

            grid = new UniformGrid { Columns = 7, Rows = 6, Tag = "cal-month-grid" };
            Grid.SetRow(grid, 2); left.Children.Add(grid);

            // Right: Selected day agenda drawer
            Border agendaCard = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 14, 12), Tag = "cal-agenda" };
            agendaCard.SetResourceReference(Border.BackgroundProperty, "AppCard");
            agendaCard.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            Grid.SetColumn(agendaCard, 2); Children.Add(agendaCard);

            Grid agenda = new Grid();
            agenda.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            agenda.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            agenda.RowDefinitions.Add(new RowDefinition());
            agenda.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            agendaCard.Child = agenda;

            agendaHeading = Ui.Text("", 15, Ui.Ink); agendaHeading.FontFamily = Ui.DisplayFont; agendaHeading.FontWeight = FontWeights.SemiBold;
            agenda.Children.Add(agendaHeading);
            agendaSub = Ui.Text("", 11.5, Ui.Muted); agendaSub.Margin = new Thickness(0, 3, 0, 10);
            Grid.SetRow(agendaSub, 1); agenda.Children.Add(agendaSub);

            agendaRows = new StackPanel { Tag = "cal-agenda-rows" };
            ScrollViewer agendaScroll = new ScrollViewer { Content = agendaRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(agendaScroll, 2); agenda.Children.Add(agendaScroll);

            // Quick add todo for selectedDate
            Border addWrap = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(6, 2, 4, 2) };
            addWrap.SetResourceReference(Border.BackgroundProperty, "AppInputBg"); addWrap.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            DockPanel addRow = new DockPanel();
            Button addBtn = Ui.Button("＋", AddQuickTodo); addBtn.Tag = "cal-quick-add-btn"; addBtn.Padding = new Thickness(6, 2, 6, 2); DockPanel.SetDock(addBtn, Dock.Right); addRow.Children.Add(addBtn);
            Grid inputHost = new Grid();
            quickAdd = new TextBox { Tag = "cal-quick-add", FontSize = 12, Padding = new Thickness(2, 4, 4, 4), ToolTip = "在所选日期快速添加一条待办（Enter 确认）" };
            TextBlock hint = Ui.Text("在当天添加待办…", 11.5, Ui.Muted); hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new Thickness(4, 0, 0, 0); hint.IsHitTestVisible = false;
            quickAdd.TextChanged += delegate { hint.Visibility = quickAdd.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            quickAdd.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { AddQuickTodo(); e.Handled = true; } };
            inputHost.Children.Add(quickAdd); inputHost.Children.Add(hint);
            addRow.Children.Add(inputHost); addWrap.Child = addRow;
            Grid.SetRow(addWrap, 3); agenda.Children.Add(addWrap);

            store.Changed += OnStoreChanged;
            Ui.ThemeChanged += OnThemeChanged;
        }

        void OnStoreChanged(object source) { if (active) Refresh(); }
        void OnThemeChanged() { if (active) Refresh(); }

        internal void Activate(string searchQuery)
        {
            query = (searchQuery ?? "").Trim();
            active = true; Visibility = Visibility.Visible;
            Refresh();
        }
        internal void Deactivate() { active = false; Visibility = Visibility.Collapsed; }
        internal void SelectDate(DateTime day)
        {
            selectedDate = day.Date;
            monthStart = new DateTime(selectedDate.Year, selectedDate.Month, 1);
            Refresh();
        }
        void ShiftMonth(int delta)
        {
            monthStart = monthStart.AddMonths(delta);
            selectedDate = new DateTime(monthStart.Year, monthStart.Month, Math.Min(selectedDate.Day, DateTime.DaysInMonth(monthStart.Year, monthStart.Month)));
            Refresh();
        }

        void AddQuickTodo()
        {
            string text = (quickAdd.Text ?? "").Trim();
            if (text.Length == 0) return;
            Note target = store.Data.Notes.FirstOrDefault(n => !n.Deleted && n.Kind == "todo");
            if (target == null) { target = store.Add("todo"); target.Title = "日程待办"; }
            Todo item = new Todo { Text = text, DueDate = selectedDate.Date };
            target.Todos.Insert(0, item);
            quickAdd.Clear();
            store.Touch(this, target);
            Refresh();
        }

        Dictionary<DateTime, List<DayEvent>> CollectMonthEvents(DateTime start, DateTime end)
        {
            Dictionary<DateTime, List<DayEvent>> map = new Dictionary<DateTime, List<DayEvent>>();
            Action<DateTime, DayEvent> add = delegate(DateTime d, DayEvent ev)
            {
                DateTime key = d.Date;
                if (key < start || key > end) return;
                List<DayEvent> bucket;
                if (!map.TryGetValue(key, out bucket)) { bucket = new List<DayEvent>(); map[key] = bucket; }
                bucket.Add(ev);
            };
            DateTime now = DateTime.Now;
            foreach (Note n in store.Data.Notes)
            {
                if (n.Deleted) continue;
                bool noteTitleHit = query.Length == 0 || PinyinSearch.Contains(n.DisplayTitle, query);
                if (n.ReminderAt.HasValue && (noteTitleHit || PinyinSearch.Contains(n.Body, query)))
                {
                    DateTime at = (n.SnoozeUntil ?? n.ReminderAt).Value;
                    add(at.Date, new DayEvent { Note = n, Label = at.ToString("HH:mm") + " " + n.DisplayTitle, IsReminder = true, Overdue = at <= now });
                }
                if (n.Kind != "todo") continue;
                foreach (Todo t in n.Todos)
                {
                    if (!noteTitleHit && !PinyinSearch.Contains(t.Text, query)) continue;
                    if (t.DueDate.HasValue)
                    {
                        add(t.DueDate.Value.Date, new DayEvent
                        {
                            Note = n, Todo = t, Label = string.IsNullOrWhiteSpace(t.Text) ? "未命名待办" : t.Text,
                            Done = t.Done, Overdue = !t.Done && t.DueDate.Value.Date < now.Date
                        });
                    }
                    else if (!t.Done && (t.SnoozeUntil ?? t.ReminderAt).HasValue)
                    {
                        DateTime at = (t.SnoozeUntil ?? t.ReminderAt).Value;
                        add(at.Date, new DayEvent
                        {
                            Note = n, Todo = t, Label = at.ToString("HH:mm") + " " + (string.IsNullOrWhiteSpace(t.Text) ? "未命名待办" : t.Text),
                            IsReminder = true, Overdue = at <= now
                        });
                    }
                }
            }
            return map;
        }

        internal void Refresh()
        {
            monthLabel.Text = monthStart.ToString("yyyy年MM月");
            int firstDow = ((int)monthStart.DayOfWeek + 6) % 7; // Monday = 0
            DateTime gridStart = monthStart.AddDays(-firstDow);
            DateTime gridEnd = gridStart.AddDays(41);
            Dictionary<DateTime, List<DayEvent>> events = CollectMonthEvents(gridStart, gridEnd);

            grid.Children.Clear();
            int totalInMonth = 0;
            for (int i = 0; i < 42; i++)
            {
                DateTime day = gridStart.AddDays(i);
                bool inMonth = day.Month == monthStart.Month;
                bool isToday = day == DateTime.Today;
                bool isSel = day == selectedDate;
                List<DayEvent> dayEvents;
                events.TryGetValue(day, out dayEvents);
                if (inMonth && dayEvents != null) totalInMonth += dayEvents.Count;

                Border cell = new Border
                {
                    Tag = "cal-day-" + day.ToString("yyyy-MM-dd"),
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(isSel ? 1.5 : 1),
                    Margin = new Thickness(2),
                    Padding = new Thickness(6, 4, 6, 4),
                    Cursor = Cursors.Hand,
                    Opacity = inMonth ? 1 : 0.45
                };
                cell.SetResourceReference(Border.BackgroundProperty, isSel ? "AppAccentSoft" : "AppCard");
                cell.SetResourceReference(Border.BorderBrushProperty, isSel ? "AppAccent" : "AppBorder");
                DateTime captured = day;
                cell.MouseLeftButtonUp += delegate { selectedDate = captured; if (captured.Month != monthStart.Month) monthStart = new DateTime(captured.Year, captured.Month, 1); Refresh(); };

                StackPanel content = new StackPanel();
                DockPanel top = new DockPanel();
                string lunarFull = LunarSchedule.DescribeLunarDate(day);
                string lunarShort = lunarFull.Length >= 4 ? lunarFull.Substring(lunarFull.Length - 2) : "";
                if (lunarShort == "初一" && lunarFull.Length >= 6) lunarShort = lunarFull.Substring(2, 2);
                TextBlock lunar = Ui.Text(lunarShort, 10, Ui.Muted); lunar.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(lunar, Dock.Right); top.Children.Add(lunar);

                TextBlock num = Ui.Text(day.Day.ToString(), 12, isToday ? Ui.Green : Ui.Ink);
                System.Windows.Documents.Typography.SetNumeralAlignment(num, FontNumeralAlignment.Tabular);
                num.FontWeight = isToday || isSel ? FontWeights.SemiBold : FontWeights.Normal;
                top.Children.Add(num);
                content.Children.Add(top);

                if (dayEvents != null && dayEvents.Count > 0)
                {
                    foreach (DayEvent ev in dayEvents.Take(2))
                    {
                        Border chip = new Border
                        {
                            CornerRadius = new CornerRadius(3),
                            Padding = new Thickness(4, 1, 4, 1),
                            Margin = new Thickness(0, 2, 0, 0),
                            Background = ev.Overdue ? Ui.Brush(Ui.IsDark ? "#4A2224" : "#FCECEB") : ev.Done ? Ui.SubtleSurface : Ui.AccentSoft
                        };
                        TextBlock txt = Ui.Text(ev.Label, 10.5, ev.Overdue ? Ui.Danger : ev.Done ? Ui.Muted : Ui.Ink);
                        txt.TextWrapping = TextWrapping.NoWrap; txt.TextTrimming = TextTrimming.CharacterEllipsis;
                        if (ev.Done) txt.TextDecorations = TextDecorations.Strikethrough;
                        chip.Child = txt; content.Children.Add(chip);
                    }
                    if (dayEvents.Count > 2)
                    {
                        TextBlock more = Ui.Text("+" + (dayEvents.Count - 2) + " 项", 10, Ui.Muted);
                        more.Margin = new Thickness(2, 1, 0, 0); content.Children.Add(more);
                    }
                }
                cell.Child = content;
                grid.Children.Add(cell);
            }

            // Update agenda drawer
            agendaHeading.Text = selectedDate.ToString("MM月dd日") + (selectedDate == DateTime.Today ? " · 今天" : "");
            agendaSub.Text = LunarSchedule.DescribeLunarDate(selectedDate) + " · " + selectedDate.ToString("dddd", System.Globalization.CultureInfo.GetCultureInfo("zh-CN"));
            agendaRows.Children.Clear();
            List<DayEvent> selectedEvents;
            if (!events.TryGetValue(selectedDate, out selectedEvents) || selectedEvents.Count == 0)
            {
                TextBlock empty = Ui.Text("当天暂无截止待办或提醒。", 12, Ui.Muted);
                empty.Margin = new Thickness(0, 12, 0, 0);
                agendaRows.Children.Add(empty);
            }
            else
            {
                foreach (DayEvent ev in selectedEvents)
                {
                    DayEvent item = ev;
                    Border row = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(8, 7, 8, 7), Margin = new Thickness(0, 0, 0, 6) };
                    row.SetResourceReference(Border.BackgroundProperty, "AppSurface"); row.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
                    DockPanel dp = new DockPanel();
                    if (item.Todo != null && !item.IsReminder)
                    {
                        CheckBox cb = new CheckBox { IsChecked = item.Todo.Done, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 7, 0) };
                        RoutedEventHandler toggle = delegate { item.Todo.SetDone(cb.IsChecked == true); store.Touch(this, item.Note); Refresh(); };
                        cb.Checked += toggle; cb.Unchecked += toggle;
                        DockPanel.SetDock(cb, Dock.Left); dp.Children.Add(cb);
                    }
                    StackPanel body = new StackPanel();
                    Button openBtn = Ui.Button("", delegate { if (openNote != null) openNote(item.Note, item.Todo); });
                    openBtn.HorizontalContentAlignment = HorizontalAlignment.Left; openBtn.Padding = new Thickness(0);
                    TextBlock label = Ui.Text(item.Label, 12.5, item.Overdue ? Ui.Danger : item.Done ? Ui.Muted : Ui.Ink);
                    if (item.Done) label.TextDecorations = TextDecorations.Strikethrough;
                    openBtn.Content = label; body.Children.Add(openBtn);
                    TextBlock src = Ui.Text((item.IsReminder ? "提醒 · " : "") + item.Note.DisplayTitle, 11, Ui.Muted);
                    src.Margin = new Thickness(0, 2, 0, 0); body.Children.Add(src);
                    dp.Children.Add(body); row.Child = dp;
                    agendaRows.Children.Add(row);
                }
            }

            Action<int> handler = ResultsChanged; if (handler != null) handler(totalInMonth);
        }

        public void Dispose() { active = false; store.Changed -= OnStoreChanged; Ui.ThemeChanged -= OnThemeChanged; }
    }
}
