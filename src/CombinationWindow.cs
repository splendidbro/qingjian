using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    public sealed class CombinationWindow : Window
    {
        readonly Controller controller;
        readonly Store store;
        readonly CombinationState state;
        readonly EditorPanel editor;
        readonly ListBox list;
        readonly TextBox search;
        readonly ComboBox filter;
        readonly List<string> filterKeys = new List<string>();
        readonly TextBlock empty, count;
        readonly Button pin, edgeBtn;
        readonly FrameworkElement normalFrame;
        readonly Border edgeStrip;
        readonly TextBlock edgeLabel;
        readonly DispatcherTimer refresh, pointerTimer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool updating, ready, collapsed, changingBounds;
        string dockEdge;
        Rect expandedBounds;
        double? outsideSince, hoverSince;
        double holdUntil;
        internal EditorPanel Editor { get { return editor; } }
        internal bool IsCollapsed { get { return collapsed; } }
        public CombinationWindow(Controller c)
        {
            controller = c; store = c.Store;
            state = store.Data.Combination ?? (store.Data.Combination = new CombinationState()); state.Normalize();
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "轻笺 · 桌面组合"; MinWidth = 640; MinHeight = 360; Width = state.Width; Height = state.Height;
            Left = state.X; Top = state.Y; WindowStartupLocation = WindowStartupLocation.Manual; Topmost = state.Pinned;
            Rect virtualArea = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (!virtualArea.IntersectsWith(new Rect(Left, Top, Width, Height))) { Left = SystemParameters.WorkArea.Left + 40; Top = SystemParameters.WorkArea.Top + 40; }
            Grid root = new Grid(); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
            Grid bar = new Grid { Margin = new Thickness(12, 8, 12, 8) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) }); bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Border topBar = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = bar };
            topBar.SetResourceReference(Border.BackgroundProperty, "AppSurface"); topBar.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            root.Children.Add(topBar);
            filter = new ComboBox { Tag = "combination-filter", Height = 30, Margin = new Thickness(0, 0, 8, 0) };
            RebuildFilterChoices(); bar.Children.Add(filter);
            Border searchWrap = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 8, 0), Height = 30 };
            searchWrap.SetResourceReference(Border.BackgroundProperty, "AppInputBg"); searchWrap.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            Grid searchGrid = new Grid(); searchWrap.Child = searchGrid;
            search = new TextBox { Tag = "combination-search", ToolTip = "搜索标题、正文、待办或拼音首字母", Background = System.Windows.Media.Brushes.Transparent, MinWidth = 90, Padding = new Thickness(26, 4, 8, 4), FontSize = 12.5 };
            searchGrid.Children.Add(search);
            FrameworkElement searchIcon = Icons.Glyph("search", 12.5, null); searchIcon.HorizontalAlignment = HorizontalAlignment.Left; searchIcon.Margin = new Thickness(8, 0, 0, 0); searchGrid.Children.Add(searchIcon);
            TextBlock searchHint = Ui.Text("搜索便签…", 12, Ui.Muted); searchHint.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); searchHint.Margin = new Thickness(26, 0, 8, 0); searchHint.VerticalAlignment = VerticalAlignment.Center; searchHint.IsHitTestVisible = false; searchGrid.Children.Add(searchHint);
            search.TextChanged += delegate { searchHint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            Grid.SetColumn(searchWrap, 1); bar.Children.Add(searchWrap);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(actions, 2); bar.Children.Add(actions);
            edgeBtn = Ui.Button("", delegate { state.EdgeHide = !state.EdgeHide; if (!state.EdgeHide) Expand(); else SnapAtRest(); UpdateEdgeButton(); store.Touch(this, null); }); edgeBtn.Tag = "combination-edge-hide"; edgeBtn.Height = 30; edgeBtn.Padding = new Thickness(8, 0, 8, 0); edgeBtn.Margin = new Thickness(0, 0, 4, 0); actions.Children.Add(edgeBtn); UpdateEdgeButton();
            pin = Ui.Button("", delegate { state.Pinned = !state.Pinned; Topmost = collapsed || state.Pinned; UpdatePin(); store.Touch(this, null); }); pin.Tag = "combination-pin"; pin.Height = 30; pin.Padding = new Thickness(8, 0, 8, 0); pin.Margin = new Thickness(0, 0, 4, 0); actions.Children.Add(pin); UpdatePin();
            Button create = Ui.Button("", delegate { Create("note"); }); create.Content = Icons.LabelWithGlyph("plus", "便签", 12, 12.5); create.Height = 30; create.Padding = new Thickness(8, 0, 8, 0); create.Margin = new Thickness(0, 0, 4, 0); create.Tag = "combination-new-note"; actions.Children.Add(create);
            Button todo = Ui.Button("", delegate { Create("todo"); }); todo.Content = Icons.LabelWithGlyph("plus", "待办", 12, 12.5); todo.Height = 30; todo.Padding = new Thickness(8, 0, 8, 0); todo.Tag = "combination-new-todo"; actions.Children.Add(todo);
            Grid content = new Grid(); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(176) }); content.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(content, 1); root.Children.Add(content);
            DockPanel side = new DockPanel();
            Border sideFrame = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
            sideFrame.SetResourceReference(Border.BackgroundProperty, "AppSidebar"); sideFrame.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            content.Children.Add(sideFrame);
            count = Ui.Text("", 11.5, Ui.Muted); count.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); System.Windows.Documents.Typography.SetNumeralAlignment(count, FontNumeralAlignment.Tabular); count.Margin = new Thickness(12, 8, 12, 10); DockPanel.SetDock(count, Dock.Bottom); side.Children.Add(count);
            list = new ListBox { Tag = "combination-list", Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(6, 6, 6, 4) }; side.Children.Add(list);
            Grid details = new Grid(); Grid.SetColumn(details, 1); content.Children.Add(details);
            Border paper = new Border { Background = Ui.Paper("cream") }; details.Children.Add(paper);
            editor = new EditorPanel(store, c, false) { Margin = new Thickness(16) }; paper.Child = editor;
            editor.TrashRequested += delegate(Note note) { note.Deleted = true; note.ReminderPending = false; foreach (Todo item in note.Todos) item.ReminderPending = false; c.CloseSticky(note, true); store.Touch(this, note); Refresh(); };
            empty = Ui.Text("暂无便签，点击「＋ 便签」或「＋ 待办」开始。", 14, Ui.Muted); empty.Margin = new Thickness(25); empty.VerticalAlignment = VerticalAlignment.Center; details.Children.Add(empty);
            Grid host = new Grid();
            normalFrame = WindowFrame.Wrap(this, root);
            host.Children.Add(normalFrame);
            edgeLabel = Ui.Text("轻笺组合", 12, Brushes.White); edgeLabel.FontWeight = FontWeights.SemiBold; edgeLabel.VerticalAlignment = VerticalAlignment.Center; edgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            edgeStrip = new Border { Tag = "combination-edge-tab", CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 0, 10, 0), Visibility = Visibility.Collapsed, Cursor = Cursors.Hand, Child = edgeLabel };
            edgeStrip.SetResourceReference(Border.BackgroundProperty, "AppAccent");
            edgeStrip.MouseLeftButtonUp += delegate { Expand(); };
            host.Children.Add(edgeStrip);
            Content = host;
            refresh = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; refresh.Tick += delegate { refresh.Stop(); Refresh(); };
            pointerTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
            pointerTimer.Tick += delegate
            {
                if (!IsVisible || !state.EdgeHide || WindowState != WindowState.Normal) return;
                Point pt; if (DesktopNative.TryCursor(out pt)) ProcessEdgePointer(pt, (DesktopNative.GetAsyncKeyState(1) & 0x8000) != 0, clock.Elapsed.TotalMilliseconds);
            };
            filter.SelectionChanged += delegate
            {
                if (updating || filter.SelectedIndex < 0 || filter.SelectedIndex >= filterKeys.Count) return;
                state.Filter = filterKeys[filter.SelectedIndex]; store.Touch(this, null); Refresh();
            };
            search.TextChanged += delegate { Refresh(); };
            list.SelectionChanged += delegate { if (!updating && list.SelectedItem is ListBoxItem) Select((Note)((ListBoxItem)list.SelectedItem).Tag); };
            store.Changed += Changed;
            Loaded += delegate { ready = true; ClampToScreen(); SnapAtRest(); CaptureGeometry(); pointerTimer.Start(); };
            IsVisibleChanged += delegate { outsideSince = hoverSince = null; if (IsVisible && ready) pointerTimer.Start(); else pointerTimer.Stop(); };
            LocationChanged += delegate { if (!changingBounds && !collapsed) { CaptureGeometry(); SnapAtRest(); } };
            SizeChanged += delegate { if (!changingBounds && !collapsed) CaptureGeometry(); };
            Closing += delegate { pointerTimer.Stop(); Expand(); PrepareHide(); CaptureGeometry(); if (!c.Exiting) { state.Open = false; store.Touch(this, null); } };
            Closed += delegate { pointerTimer.Stop(); refresh.Stop(); store.Changed -= Changed; Ui.ThemeChanged -= OnThemeChanged; editor.Dispose(); c.CombinationClosed(this); };
            Ui.ThemeChanged += OnThemeChanged;
            Refresh();
        }
        void OnThemeChanged() { UpdatePin(); UpdateEdgeButton(); Refresh(); }
        void UpdateEdgeButton()
        {
            edgeBtn.Content = state.EdgeHide ? "已贴边" : "贴边";
            edgeBtn.Background = state.EdgeHide ? Ui.AccentSoft : System.Windows.Media.Brushes.Transparent;
            edgeBtn.Foreground = state.EdgeHide ? Ui.Green : Ui.Muted;
            edgeBtn.ToolTip = "开启后拖动组合窗口靠近屏幕左、右或上边缘，移开鼠标自动收起";
        }
        void RebuildFilterChoices()
        {
            bool wasUpdating = updating; updating = true;
            try
            {
                filter.Items.Clear(); filterKeys.Clear();
                filter.Items.Add("全部便签"); filterKeys.Add("all");
                filter.Items.Add("文字便签"); filterKeys.Add("note");
                filter.Items.Add("待办清单"); filterKeys.Add("todo");
                foreach (NoteCategory cat in store.Data.Categories ?? new List<NoteCategory>())
                {
                    filter.Items.Add("· " + cat.Name);
                    filterKeys.Add("cat:" + cat.Id);
                }
                int idx = filterKeys.IndexOf(state.Filter);
                if (idx < 0) { state.Filter = "all"; idx = 0; }
                filter.SelectedIndex = idx;
            }
            finally { updating = wasUpdating; }
        }
        internal void ClampToScreen()
        {
            if (collapsed) return;
            Rect area = DesktopNative.WorkArea(this, null);
            double w = Math.Min(Width, Math.Max(MinWidth, area.Width));
            double h = Math.Min(Height, Math.Max(MinHeight, area.Height));
            changingBounds = true;
            try { Left = DesktopGeometry.Clamp(Left, area.Left, area.Right - w); Top = DesktopGeometry.Clamp(Top, area.Top, area.Bottom - h); Width = w; Height = h; }
            finally { changingBounds = false; }
        }
        void SnapAtRest()
        {
            if (!state.EdgeHide || collapsed || WindowState != WindowState.Normal) { dockEdge = null; return; }
            Rect snapped = DesktopGeometry.Snap(new Rect(Left, Top, Width, Height), DesktopNative.WorkArea(this, null), out dockEdge);
            if (dockEdge != null)
            {
                changingBounds = true;
                try { Left = snapped.Left; Top = snapped.Top; }
                finally { changingBounds = false; }
            }
        }
        internal void ProcessEdgePointer(Point screenPointer, bool leftDown, double now)
        {
            if (!state.EdgeHide || !IsVisible || !IsEnabled || leftDown || now < holdUntil) { outsideSince = hoverSince = null; return; }
            Rect hit = DesktopNative.Bounds(this);
            if (hit.IsEmpty) return;
            bool inside = hit.Contains(screenPointer);
            if (collapsed)
            {
                outsideSince = null;
                if (!inside) { hoverSince = null; return; }
                if (!hoverSince.HasValue) hoverSince = now;
                if (now - hoverSince.Value >= 150) { Expand(); holdUntil = now + 350; }
            }
            else
            {
                hoverSince = null;
                if (inside) { outsideSince = null; return; }
                if (!outsideSince.HasValue) outsideSince = now;
                if (now - outsideSince.Value >= 450) CollapseToEdge();
            }
        }
        internal void CollapseToEdge()
        {
            if (collapsed || !state.EdgeHide || WindowState != WindowState.Normal) return;
            SnapAtRest();
            if (dockEdge == null) return;
            CaptureGeometry();
            expandedBounds = new Rect(Left, Top, Width, Height);
            collapsed = true; changingBounds = true;
            try
            {
                normalFrame.Visibility = Visibility.Collapsed;
                edgeStrip.Visibility = Visibility.Visible;
                MinWidth = 96; MinHeight = 26;
                Rect area = DesktopNative.WorkArea(this, null);
                edgeLabel.Text = dockEdge == "right" ? "‹ 轻笺组合" : dockEdge == "top" ? "轻笺组合 ⌄" : "轻笺组合 ›";
                Width = 104; Height = 28;
                Left = dockEdge == "right" ? area.Right - Width : dockEdge == "left" ? area.Left : DesktopGeometry.Clamp(expandedBounds.Left, area.Left, area.Right - Width);
                Top = dockEdge == "top" ? area.Top : DesktopGeometry.Clamp(expandedBounds.Top, area.Top, area.Bottom - Height);
                Topmost = true;
            }
            finally { changingBounds = false; }
        }
        internal void Expand()
        {
            if (!collapsed) return;
            collapsed = false; changingBounds = true;
            try
            {
                edgeStrip.Visibility = Visibility.Collapsed;
                normalFrame.Visibility = Visibility.Visible;
                MinWidth = 640; MinHeight = 360;
                Left = expandedBounds.Left; Top = expandedBounds.Top; Width = expandedBounds.Width; Height = expandedBounds.Height;
                Topmost = state.Pinned;
            }
            finally { changingBounds = false; }
            ClampToScreen();
        }
        void UpdatePin()
        {
            pin.Content = Icons.LabelWithGlyph("pin", state.Pinned ? "已置顶" : "置顶", 12, 12.5);
            pin.Background = state.Pinned ? Ui.AccentSoft : System.Windows.Media.Brushes.Transparent;
            pin.Foreground = state.Pinned ? Ui.Green : Ui.Muted;
            pin.ToolTip = "切换组合窗口置顶";
        }
        void Changed(object source) { refresh.Stop(); refresh.Start(); }
        internal void PrepareHide() { editor.CloseFloatingEditors(); }
        internal void CaptureGeometry()
        {
            if (!ready || collapsed || WindowState != WindowState.Normal) return;
            if (state.X == Left && state.Y == Top && state.Width == ActualWidth && state.Height == ActualHeight) return;
            state.X = Left; state.Y = Top; state.Width = Math.Max(MinWidth, ActualWidth); state.Height = Math.Max(MinHeight, ActualHeight); store.Touch(this, null);
        }
        internal void Select(Note note)
        {
            if (note == null || note.Deleted || !store.Data.Notes.Contains(note)) return;
            editor.Bind(note);
            if (state.SelectedId != note.Id) { state.SelectedId = note.Id; store.Touch(this, null); }
            empty.Visibility = Visibility.Collapsed;
        }
        void Create(string kind)
        {
            Note note = store.Add(kind);
            if (state.Filter != null && state.Filter.StartsWith("cat:"))
                store.SetNoteCategory(note, state.Filter.Substring(4));
            else
                filter.SelectedIndex = 0;
            search.Clear(); state.SelectedId = note.Id; Refresh(); editor.FocusContent();
        }
        internal void Refresh()
        {
            if (updating) return;
            updating = true;
            try
            {
                RebuildFilterChoices();
                string query = search.Text.Trim();
                var notes = store.Data.Notes.Where(n => !n.Deleted && (state.Filter == "all" || state.Filter == n.Kind || (state.Filter.StartsWith("cat:") && n.CategoryId == state.Filter.Substring(4))) &&
                    PinyinSearch.MatchesNote(n, query)).OrderByDescending(n => n.ListPinned).ThenByDescending(n => n.Updated).ToList();
                Note selected = notes.FirstOrDefault(n => n.Id == state.SelectedId) ?? notes.FirstOrDefault();
                list.Items.Clear();
                foreach (Note note in notes)
                {
                    TextBlock label = Ui.Text("", 13, Ui.Ink); label.SetResourceReference(TextBlock.ForegroundProperty, "AppInk"); label.TextTrimming = TextTrimming.CharacterEllipsis; label.TextWrapping = TextWrapping.NoWrap;
                    Ui.SetHighlightedText(label, note.DisplayTitle, query);
                    ListBoxItem item = new ListBoxItem { Tag = note, Content = new Border { Padding = new Thickness(9, 10, 9, 10), Child = label }, ToolTip = note.DisplayTitle }; list.Items.Add(item);
                    if (ReferenceEquals(selected, note)) list.SelectedItem = item;
                }
                count.Text = notes.Count + " 张便签";
                if (selected != null) Select(selected); else { editor.Bind(null); empty.Text = query.Length == 0 ? "暂无便签，点击上方按钮新建。" : "没有匹配的便签。"; empty.Visibility = Visibility.Visible; }
            }
            finally { updating = false; }
        }
    }
}
