using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class QuadrantPanel : Grid, IDisposable
    {
        readonly Store store;
        readonly Action<Note, Todo> openNote;
        readonly StackPanel[] lists = new StackPanel[5];
        readonly TextBlock[] counts = new TextBlock[5];
        readonly Border unassignedCard;
        string query = "";
        bool active;
        internal event Action<int> ResultsChanged;

        static readonly string[] Titles = { "未设象限", "重要且紧急", "重要不紧急", "紧急不重要", "不重要不紧急" };
        static readonly string[] Accents = { "#868E96", "#C42B1C", "#0067C0", "#C27803", "#6B727A" };

        internal QuadrantPanel(Store store, Action<Note, Todo> openNote)
        {
            this.store = store; this.openNote = openNote; Tag = "quadrant-panel";
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            UniformGrid matrix = new UniformGrid { Columns = 2, Rows = 2, Tag = "quadrant-grid" };
            Children.Add(matrix);
            for (int q = 1; q <= 4; q++)
                matrix.Children.Add(BuildQuadrantCard(q));

            unassignedCard = BuildUnassignedStrip();
            Grid.SetRow(unassignedCard, 1);
            Children.Add(unassignedCard);

            store.Changed += OnStoreChanged;
            Ui.ThemeChanged += OnThemeChanged;
        }

        Border BuildQuadrantCard(int q)
        {
            Border card = new Border { Tag = "quadrant-" + q, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(q % 2 == 1 ? 0 : 6, q <= 2 ? 0 : 6, q % 2 == 1 ? 6 : 0, q <= 2 ? 6 : 0), Padding = new Thickness(12, 10, 12, 10) };
            card.SetResourceReference(Border.BackgroundProperty, "AppCard");
            card.SetResourceReference(Border.BorderBrushProperty, "AppBorder");

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            card.Child = g;

            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            counts[q] = Ui.Text("0", 11.5, Ui.Muted); System.Windows.Documents.Typography.SetNumeralAlignment(counts[q], FontNumeralAlignment.Tabular);
            counts[q].VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(counts[q], Dock.Right); header.Children.Add(counts[q]);
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = Ui.Brush(Accents[q]), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            TextBlock heading = Ui.Text("Q" + q + " · " + Titles[q], 13, Ui.Ink); heading.FontWeight = FontWeights.SemiBold;
            left.Children.Add(heading); header.Children.Add(left);
            g.Children.Add(header);

            lists[q] = new StackPanel { Tag = "quadrant-rows-" + q };
            ScrollViewer sv = new ScrollViewer { Content = lists[q], VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(sv, 1); g.Children.Add(sv);
            return card;
        }

        Border BuildUnassignedStrip()
        {
            Border card = new Border { Tag = "quadrant-unassigned", BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(12, 8, 12, 8), MaxHeight = 148 };
            card.SetResourceReference(Border.BackgroundProperty, "AppCard");
            card.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            card.Child = g;
            DockPanel header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            counts[0] = Ui.Text("0", 11.5, Ui.Muted); DockPanel.SetDock(counts[0], Dock.Right); header.Children.Add(counts[0]);
            TextBlock label = Ui.Text("未设象限（点右侧按钮快速归类）", 12, Ui.Muted); label.FontWeight = FontWeights.SemiBold; header.Children.Add(label);
            g.Children.Add(header);
            lists[0] = new StackPanel { Tag = "quadrant-rows-0" };
            ScrollViewer sv = new ScrollViewer { Content = lists[0], VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetRow(sv, 1); g.Children.Add(sv);
            return card;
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

        internal void Refresh()
        {
            for (int i = 0; i <= 4; i++) lists[i].Children.Clear();
            List<TodoEntry> entries = TodoOverview.Search(store.Data, query).Where(e => !e.Item.Done).ToList();
            int[] totals = new int[5];
            foreach (TodoEntry entry in entries)
            {
                int q = entry.Item.Quadrant >= 1 && entry.Item.Quadrant <= 4 ? entry.Item.Quadrant : 0;
                totals[q]++;
                lists[q].Children.Add(CreateRow(entry, q));
            }
            for (int i = 0; i <= 4; i++)
            {
                counts[i].Text = totals[i] + " 项";
                if (i >= 1 && totals[i] == 0)
                {
                    TextBlock empty = Ui.Text("暂无事项", 11.5, Ui.Muted); empty.Margin = new Thickness(2, 6, 0, 0);
                    lists[i].Children.Add(empty);
                }
            }
            unassignedCard.Visibility = totals[0] > 0 ? Visibility.Visible : Visibility.Collapsed;
            Action<int> handler = ResultsChanged; if (handler != null) handler(entries.Count);
        }

        Border CreateRow(TodoEntry entry, int q)
        {
            Border row = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 5, 6, 5), Margin = new Thickness(0, 0, 0, 4) };
            row.SetResourceReference(Border.BackgroundProperty, "AppSurface");
            DockPanel dp = new DockPanel();

            CheckBox cb = new CheckBox { IsChecked = entry.Item.Done, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 7, 0), ToolTip = "标记完成" };
            cb.Checked += delegate { entry.Item.SetDone(true); store.Touch(this, entry.Note); Refresh(); };
            DockPanel.SetDock(cb, Dock.Left); dp.Children.Add(cb);

            if (q == 0)
            {
                StackPanel assign = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(assign, Dock.Right);
                for (int target = 1; target <= 4; target++)
                {
                    int dest = target;
                    Button qb = Ui.Button("Q" + dest, delegate { entry.Item.Quadrant = dest; store.Touch(this, entry.Note); Refresh(); });
                    qb.Tag = "assign-q" + dest; qb.FontSize = 11; qb.Padding = new Thickness(6, 2, 6, 2); qb.Margin = new Thickness(3, 0, 0, 0);
                    qb.Foreground = Ui.Brush(Accents[dest]); qb.ToolTip = "归入「" + Titles[dest] + "」";
                    assign.Children.Add(qb);
                }
                dp.Children.Add(assign);
            }
            else
            {
                ContextMenu menu = new ContextMenu();
                for (int target = 1; target <= 4; target++)
                {
                    int dest = target;
                    MenuItem mi = new MenuItem { Header = "移至 Q" + dest + " · " + Titles[dest], IsCheckable = true, IsChecked = q == dest };
                    mi.Click += delegate { entry.Item.Quadrant = dest; store.Touch(this, entry.Note); Refresh(); };
                    menu.Items.Add(mi);
                }
                menu.Items.Add(new Separator());
                MenuItem clear = new MenuItem { Header = "移出四象限" };
                clear.Click += delegate { entry.Item.Quadrant = 0; store.Touch(this, entry.Note); Refresh(); };
                menu.Items.Add(clear);
                row.ContextMenu = menu;
            }

            StackPanel body = new StackPanel();
            Button openBtn = Ui.Button("", delegate { if (openNote != null) openNote(entry.Note, entry.Item); });
            openBtn.HorizontalContentAlignment = HorizontalAlignment.Left; openBtn.Padding = new Thickness(0);
            TextBlock title = Ui.Text(string.IsNullOrWhiteSpace(entry.Item.Text) ? "未命名待办" : entry.Item.Text, 12.5, Ui.Ink);
            title.TextTrimming = TextTrimming.CharacterEllipsis; title.MaxHeight = 36;
            openBtn.Content = title; body.Children.Add(openBtn);

            string meta = entry.Note.DisplayTitle + (entry.Item.DueDate.HasValue ? " · " + TodoDates.DueLabel(entry.Item, DateTime.Now) : "");
            TextBlock sub = Ui.Text(meta, 11, TodoDates.IsOverdue(entry.Item, DateTime.Now) ? Ui.Danger : Ui.Muted);
            sub.TextWrapping = TextWrapping.NoWrap; sub.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(sub);
            dp.Children.Add(body);
            row.Child = dp;
            return row;
        }

        public void Dispose() { active = false; store.Changed -= OnStoreChanged; Ui.ThemeChanged -= OnThemeChanged; }
    }
}
