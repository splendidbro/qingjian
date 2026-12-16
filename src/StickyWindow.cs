using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    public sealed partial class StickyWindow : Window
    {
        readonly Controller controller;
        readonly Store store;
        readonly Note note;
        readonly Grid normal;
        readonly Border strip;
        readonly Border frameBorder;
        readonly TextBlock tabTitle;
        readonly TextBlock tabArrow;
        readonly Border dragBar;
        readonly EditorPanel editor;
        readonly Button pin;
        readonly Button appearance;
        readonly AppearancePopup appearancePopup;
        readonly ContextMenu noteMenu;
        readonly MenuItem edge;
        readonly MenuItem pinMenu;
        readonly DispatcherTimer pointerTimer;
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool changing, ready, collapsed, menuOpen, moving, resizing;
        string dock;
        Rect expanded, gestureStart;
        Point pointerStart;
        double? outsideSince, hoverSince;
        double holdUntil;
        public bool PreserveOnClose;
        public bool IsCollapsed { get { return collapsed; } }
        internal string TabTitle { get { return tabTitle.Text; } }
        internal AppearancePopup ActiveAppearance { get { return appearancePopup; } }
        internal bool IsDragging { get { return moving; } }
        internal Rect ExpandedBounds { get { return collapsed ? expanded : presented ? dockHome : new Rect(Left, Top, Width, Height); } }

        public StickyWindow(Controller c, Note n)
        {
            Style = (Style)Application.Current.FindResource(typeof(Window));
            controller = c; store = c.Store; note = n;
            Title = n.DisplayTitle + " · 轻笺"; Width = n.Width; Height = n.Height; MinWidth = 220; MinHeight = 140; Left = n.X; Top = n.Y;
            // No native caption, resizing frame, SC_MOVE loop or Windows Snap gesture.
            WindowStyle = WindowStyle.None; AllowsTransparency = true; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = n.Pinned;
            Grid shell = new Grid(); Content = shell;
            normal = new Grid(); shell.Children.Add(normal);
            Grid content = new Grid(); content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); content.RowDefinitions.Add(new RowDefinition());
            frameBorder = new Border { BorderBrush = Ui.Brush("#2B000000"), BorderThickness = new Thickness(1), Child = content };
            normal.Children.Add(frameBorder);
            dragBar = new Border { Background = Ui.Brush("#07000000"), BorderBrush = Ui.Brush("#12000000"), BorderThickness = new Thickness(0, 0, 0, 1), Height = 30, Padding = new Thickness(10, 2, 4, 2), Cursor = Cursors.SizeAll, ToolTip = "拖动标题栏移动便签；双击标题或按 F2 改名" };
            DockPanel bar = new DockPanel(); dragBar.Child = bar; content.Children.Add(dragBar);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, Cursor = Cursors.Arrow }; DockPanel.SetDock(actions, Dock.Right); bar.Children.Add(actions);
            pin = Ui.Button("", delegate { note.Pinned = !note.Pinned; Topmost = collapsed || note.Pinned; UpdateButtons(); store.Touch(this, null); });
            pin.Content = Icons.Glyph("pin", 13); pin.Padding = new Thickness(0); pin.Width = 24; pin.Height = 24; actions.Children.Add(pin);
            appearancePopup = new AppearancePopup(store);
            appearance = Ui.Button("", delegate { noteMenu.IsOpen = false; appearancePopup.Toggle(appearance, note); }); appearance.Content = Icons.Glyph("palette", 13); appearance.Tag = "appearance-button"; appearance.ToolTip = "外观 · 颜色、透明度与排版"; appearance.Width = 24; appearance.Height = 24; appearance.Padding = new Thickness(0); appearance.Foreground = Ui.Muted; actions.Children.Add(appearance);
            System.Windows.Automation.AutomationProperties.SetName(appearance, "调整便签外观");
            noteMenu = new ContextMenu();
            MenuItem rename = MenuAction("重命名", EditTitle); rename.InputGestureText = "F2"; noteMenu.Items.Add(rename);
            noteMenu.Items.Add(MenuAction("颜色、透明度与排版…", delegate { Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (IsVisible) appearancePopup.Toggle(appearance, note); })); }));
            noteMenu.Items.Add(MenuAction("整张便签提醒…", delegate { controller.SetReminder(note, this); }));
            noteMenu.Items.Add(new Separator());
            pinMenu = MenuAction("置顶", delegate { note.Pinned = !note.Pinned; Topmost = collapsed || note.Pinned; UpdateButtons(); store.Touch(this, null); }); noteMenu.Items.Add(pinMenu);
            edge = MenuAction("贴边自动隐藏", delegate { note.EdgeHide = !note.EdgeHide; if (!note.EdgeHide) Expand(); else SnapAtRest(); ResetDwell(); UpdateButtons(); store.Touch(this, null); }); noteMenu.Items.Add(edge);
            noteMenu.Items.Add(MenuAction("缩到合适高度", FitHeight));
            noteMenu.Items.Add(new Separator());
            noteMenu.Items.Add(MenuAction("在主窗口中查看", delegate { controller.ShowMain(note); }));
            noteMenu.Items.Add(MenuAction("收回桌面便签", Close));
            noteMenu.Opened += delegate { HoldForMenu(true); UpdateButtons(); };
            noteMenu.Closed += delegate { HoldForMenu(false); };
            Button more = Ui.Button("", delegate { noteMenu.IsOpen = true; }); more.Content = Icons.Glyph("more", 13); more.Tag = "note-menu"; more.ToolTip = "便签菜单 · 外观、提醒和贴边设置"; more.Padding = new Thickness(0); more.Width = 24; more.Height = 24; more.Foreground = Ui.Muted; more.ContextMenu = noteMenu; noteMenu.PlacementTarget = more; noteMenu.Placement = PlacementMode.Bottom; actions.Children.Add(more);
            Button close = Ui.Button("", Close); close.Content = Icons.Glyph("close", 11); close.ToolTip = "收回桌面便签（内容保留）"; close.Padding = new Thickness(0); close.Width = 24; close.Height = 24; close.Foreground = Ui.Muted; actions.Children.Add(close);
            editor = new EditorPanel(store, controller, true);
            TextBox label = editor.TitleBox; label.VerticalAlignment = VerticalAlignment.Center; label.IsReadOnly = true; label.IsHitTestVisible = false; label.Focusable = false; bar.Children.Add(label);
            label.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter || e.Key == Key.Escape) { FinishTitle(); e.Handled = true; } };
            label.LostKeyboardFocus += delegate { FinishTitle(); };
            dragBar.ContextMenu = noteMenu;
            dragBar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.Handled) return;
                if (e.ClickCount == 2) { if (moving) EndDrag(); dragBar.ReleaseMouseCapture(); EditTitle(); e.Handled = true; return; }
                Point pointer; if (!DesktopNative.TryCursor(out pointer)) return;
                BeginDrag(pointer); dragBar.CaptureMouse(); e.Handled = true;
            };
            dragBar.MouseMove += delegate { if (moving) { Point pointer; if (DesktopNative.TryCursor(out pointer)) MoveDrag(pointer); } };
            dragBar.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) { if (moving) { EndDrag(); dragBar.ReleaseMouseCapture(); e.Handled = true; } };
            dragBar.LostMouseCapture += delegate { if (moving) EndDrag(); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            { if (e.Key == Key.F2) { EditTitle(); e.Handled = true; } else if (e.Key == Key.Escape && moving) { CancelDockDrag(); dragBar.ReleaseMouseCapture(); e.Handled = true; } };
            Border paper = new Border { Background = Brushes.Transparent, Child = editor }; Grid.SetRow(paper, 1); content.Children.Add(paper); editor.Bind(n);
            normal.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0,10 L 10,0 M 5,10 L 10,5"), Stroke = Ui.Muted, StrokeThickness = 1, Opacity = 0.5, Width = 10, Height = 10, Margin = new Thickness(0, 0, 3, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false });
            AddResizeHandles();
            tabTitle = Ui.Text(n.DisplayTitle, 12, Brushes.White); tabTitle.TextWrapping = TextWrapping.NoWrap; tabTitle.TextTrimming = TextTrimming.CharacterEllipsis; tabTitle.VerticalAlignment = VerticalAlignment.Center;
            tabArrow = Ui.Text("›", 12, Ui.Brush("#EEEEEE")); tabArrow.VerticalAlignment = VerticalAlignment.Center; tabArrow.Margin = new Thickness(4, 0, 0, 0);
            DockPanel tab = new DockPanel(); DockPanel.SetDock(tabArrow, Dock.Right); tab.Children.Add(tabArrow); tab.Children.Add(tabTitle);
            strip = new Border { Background = Ui.Brush("#737A76"), Padding = new Thickness(8, 0, 7, 0), Visibility = Visibility.Collapsed, Cursor = Cursors.Hand, Child = tab };
            shell.Children.Add(strip);
            ConfigureTabDragging();
            ContextMenuOpening += delegate { menuOpen = true; ResetDwell(); };
            ContextMenuClosing += delegate { menuOpen = false; ResetDwell(); };
            LocationChanged += delegate { CaptureGeometry(); if (!changing && !moving && !resizing) ResetDwell(); };
            SizeChanged += delegate { CaptureGeometry(); if (!changing && !moving && !resizing) ResetDwell(); };
            pointerTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
            pointerTimer.Tick += delegate
            {
                if (!IsVisible || !note.EdgeHide) return;
                Point pointer; if (DesktopNative.TryCursor(out pointer)) ProcessPointer(pointer, (DesktopNative.GetAsyncKeyState(1) & 0x8000) != 0, clock.Elapsed.TotalMilliseconds);
            };
            Loaded += delegate { if (!ready) { ClampToScreen(); ready = true; SnapAtRest(); CaptureGeometry(); } ResetDwell(); pointerTimer.Start(); controller.Docking.Reflow(); };
            IsVisibleChanged += delegate { ResetDwell(); if (IsVisible && ready) pointerTimer.Start(); else pointerTimer.Stop(); };
            Closing += delegate { pointerTimer.Stop(); CaptureGeometry(); if (!PreserveOnClose && !controller.Exiting) { note.Floating = false; store.Touch(this, null); } };
            Closed += delegate { store.Changed -= OnChanged; appearancePopup.Dispose(); editor.Dispose(); controller.Docking.Unregister(this); controller.StickyClosed(note.Id); };
            store.Changed += OnChanged; UpdateButtons(); UpdateAppearance(); controller.Docking.Register(this);
        }

        void OnChanged(object source)
        {
            Title = note.DisplayTitle + " · 轻笺"; tabTitle.Text = note.DisplayTitle;
            strip.ToolTip = note.DisplayTitle + "\n悬停或点击展开；沿边缘拖动调整顺序";
            UpdateAppearance(); UpdateButtons(); Topmost = collapsed || note.Pinned; controller.Docking.Reflow();
        }
        void UpdateAppearance()
        {
            Background = collapsed ? Brushes.Transparent : Ui.DesktopPaper(note);
            strip.Background = Ui.DesktopPaper(note);
            tabTitle.Foreground = tabArrow.Foreground = Ui.NoteInk(note.Color);
            bool dark = AppearanceColors.LightText(note.Color);
            frameBorder.BorderBrush = Ui.Brush(dark ? "#30FFFFFF" : "#26000000");
            Ui.TintNote(dragBar, note);
            dragBar.Background = Ui.Brush(dark ? "#12FFFFFF" : "#07000000");
            dragBar.BorderBrush = Ui.Brush(dark ? "#18FFFFFF" : "#12000000");
            UpdateButtons();
        }
        void UpdateButtons()
        {
            bool dark = AppearanceColors.LightText(note.Color);
            pin.Opacity = note.Pinned ? 1 : 0.62;
            pin.Foreground = note.Pinned ? (dark ? Brushes.White : Ui.Green) : Ui.NoteMuted(note.Color);
            Ui.SetInkRole(pin, note.Pinned ? 4 : 2);
            pin.Background = note.Pinned ? Ui.Brush(dark ? "#28FFFFFF" : "#180067C0") : Brushes.Transparent;
            pin.ToolTip = note.Pinned ? "取消置顶" : "置顶便签";
            System.Windows.Automation.AutomationProperties.SetName(pin, (string)pin.ToolTip);
            edge.IsChecked = note.EdgeHide; pinMenu.IsChecked = note.Pinned;
        }
        static MenuItem MenuAction(string label, Action action)
        { MenuItem item = new MenuItem { Header = label }; item.Click += delegate { action(); }; return item; }
        internal void HoldForMenu(bool open) { menuOpen = open; ResetDwell(); holdUntil = clock.Elapsed.TotalMilliseconds + 300; }
        internal void EditTitle()
        { if (note.Deleted) return; Expand(); Activate(); editor.TitleBox.IsReadOnly = false; editor.TitleBox.IsHitTestVisible = true; editor.TitleBox.Focusable = true; editor.TitleBox.Focus(); editor.TitleBox.SelectAll(); }
        void FinishTitle()
        { editor.TitleBox.IsReadOnly = true; editor.TitleBox.IsHitTestVisible = false; editor.TitleBox.Focusable = false; }
        internal void FitHeight()
        {
            Expand(); RestoreDockPresentation(); editor.Measure(new Size(Math.Max(1, Width - 2), double.PositiveInfinity));
            Height = Math.Max(MinHeight, Math.Min(DesktopNative.WorkArea(this, null).Height, editor.DesiredSize.Height + 31));
            ClampToScreen(); SnapAtRest(); CaptureGeometry(); controller.Docking.Reflow();
        }
        void ResetDwell() { outsideSince = null; hoverSince = null; }
        void SetBounds(Rect rect)
        {
            bool wasChanging = changing; changing = true;
            Width = rect.Width; Height = rect.Height; Left = rect.Left; Top = rect.Top;
            changing = wasChanging;
        }
        internal void ClampToScreen()
        {
            Rect area = DesktopNative.WorkArea(this, null);
            double width = Math.Min(Width, Math.Max(MinWidth, area.Width)), height = Math.Min(Height, Math.Max(MinHeight, area.Height));
            SetBounds(new Rect(DesktopGeometry.Clamp(Left, area.Left, area.Right - width), DesktopGeometry.Clamp(Top, area.Top, area.Bottom - height), width, height));
        }
        void SnapAtRest()
        {
            if (!note.EdgeHide || collapsed || presented) return;
            Rect snapped = DesktopGeometry.Snap(new Rect(Left, Top, Width, Height), DesktopNative.WorkArea(this, null), out dock);
            if (dock != null) SetBounds(snapped);
        }
        public void CaptureGeometry()
        {
            if (!ready || changing || collapsed || presented || moving || resizing || WindowState != WindowState.Normal) return;
            note.X = Left; note.Y = Top; note.Width = Width; note.Height = Height; store.Dirty = true; controller.ScheduleSave();
        }
        internal void BeginDrag(Point screenPointer)
        {
            if (collapsed) Expand();
            gestureHome = presented ? (Rect?)dockHome : null;
            presented = false;
            moving = true; ResetDwell(); pointerStart = screenPointer; gestureStart = new Rect(Left, Top, Width, Height);
        }
        internal void MoveDrag(Point screenPointer)
        {
            if (!moving) return;
            Vector delta = DesktopNative.FromDevice(this).Transform(screenPointer - pointerStart);
            Rect proposed = new Rect(gestureStart.Left + delta.X, gestureStart.Top + delta.Y, gestureStart.Width, gestureStart.Height);
            if (note.EdgeHide) proposed = DesktopGeometry.Snap(proposed, DesktopNative.WorkArea(this, screenPointer), out dock);
            SetBounds(proposed);
        }
        internal void EndDrag()
        { moving = false; SnapAtRest(); CaptureGeometry(); ResetDwell(); holdUntil = clock.Elapsed.TotalMilliseconds + 200; controller.Docking.Reflow(); }
        void AddResizeHandles()
        {
            AddResize(-1, 0, Cursors.SizeWE); AddResize(1, 0, Cursors.SizeWE); AddResize(0, -1, Cursors.SizeNS); AddResize(0, 1, Cursors.SizeNS);
            AddResize(-1, -1, Cursors.SizeNWSE); AddResize(1, 1, Cursors.SizeNWSE); AddResize(1, -1, Cursors.SizeNESW); AddResize(-1, 1, Cursors.SizeNESW);
        }
        void AddResize(int horizontal, int vertical, Cursor cursor)
        {
            Thumb thumb = new Thumb { Cursor = cursor, Focusable = false, Opacity = 0, Background = Brushes.Transparent };
            thumb.HorizontalAlignment = horizontal < 0 ? HorizontalAlignment.Left : horizontal > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
            thumb.VerticalAlignment = vertical < 0 ? VerticalAlignment.Top : vertical > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
            if (horizontal != 0) thumb.Width = vertical == 0 ? 5 : 9;
            if (vertical != 0) thumb.Height = horizontal == 0 ? 5 : 9;
            thumb.DragStarted += delegate { resizing = true; ResetDwell(); gestureStart = new Rect(Left, Top, Width, Height); DesktopNative.TryCursor(out pointerStart); };
            thumb.DragDelta += delegate
            {
                Point pointer; if (!DesktopNative.TryCursor(out pointer)) return;
                Vector delta = DesktopNative.FromDevice(this).Transform(pointer - pointerStart);
                SetBounds(DesktopGeometry.Resize(gestureStart, delta, horizontal, vertical));
            };
            thumb.DragCompleted += delegate { CompleteDockResize(); resizing = false; SnapAtRest(); CaptureGeometry(); ResetDwell(); controller.Docking.Reflow(); };
            normal.Children.Add(thumb);
        }
        internal void ProcessPointer(Point screenPointer, bool leftDown, double now)
        {
            if (!note.EdgeHide || !IsVisible || !IsEnabled || menuOpen || appearancePopup.IsOpen || editor.DatePopupOpen || moving || resizing || tabPressed || !editor.TitleBox.IsReadOnly || leftDown || now < holdUntil) { ResetDwell(); return; }
            Rect hit = DesktopNative.Bounds(this);
            if (hit.IsEmpty) return;
            bool inside = hit.Contains(screenPointer) || presented && controller.Docking.PointerOverSlot(this, screenPointer);
            if (collapsed)
            {
                outsideSince = null;
                if (!inside) { hoverSince = null; return; }
                if (!hoverSince.HasValue) hoverSince = now;
                if (now - hoverSince.Value >= 150) { Expand(); holdUntil = now + 300; }
            }
            else
            {
                hoverSince = null;
                if (inside) { outsideSince = null; return; }
                if (!outsideSince.HasValue) outsideSince = now;
                if (now - outsideSince.Value >= 400) CollapseToEdge();
            }
        }
        public void CollapseToEdge()
        {
            if (collapsed || !note.EdgeHide || !IsVisible || !IsEnabled || moving || resizing || menuOpen || appearancePopup.IsOpen || editor.DatePopupOpen || !editor.TitleBox.IsReadOnly) return;
            RestoreDockPresentation();
            SnapAtRest(); if (dock == null) return;
            CaptureGeometry(); expanded = new Rect(Left, Top, Width, Height);
            collapsed = true; changing = true; normal.Visibility = Visibility.Collapsed; strip.Visibility = Visibility.Visible;
            MinWidth = 44; MinHeight = DesktopGeometry.TabHeight;
            PositionTab();
            tabArrow.Text = dock == "right" ? "‹" : dock == "top" ? "⌄" : "›";
            tabTitle.Text = note.DisplayTitle; strip.ToolTip = note.DisplayTitle + "\n悬停或点击展开；沿边缘拖动调整顺序";
            Topmost = true; UpdateAppearance(); changing = false; ResetDwell(); controller.Docking.Reflow();
        }
        void PositionTab()
        {
            Rect area = DesktopNative.WorkArea(this, null);
            double width = DockTabWidth;
            double x = dock == "right" ? area.Right - width : dock == "left" ? area.Left : DesktopGeometry.Clamp(expanded.Left, area.Left, area.Right - width);
            double y = dock == "top" ? area.Top : DesktopGeometry.Clamp(expanded.Top, area.Top, area.Bottom - DesktopGeometry.TabHeight);
            ApplyTabLayout(new Rect(x, y, width, DesktopGeometry.TabHeight));
        }
        internal void ApplyTabLayout(Rect rect)
        {
            SetBounds(rect); double width = rect.Width;
            double h = DesktopGeometry.TabHeight;
            Point[] points = dock == "right" ? new[] { new Point(0, h / 2), new Point(5, 0), new Point(width, 0), new Point(width, h), new Point(5, h) }
                : dock == "left" ? new[] { new Point(0, 0), new Point(width - 5, 0), new Point(width, h / 2), new Point(width - 5, h), new Point(0, h) }
                : new[] { new Point(0, 0), new Point(width, 0), new Point(width, h - 4), new Point(width - 4, h), new Point(4, h), new Point(0, h - 4) };
            StreamGeometry shape = new StreamGeometry(); using (StreamGeometryContext context = shape.Open()) { context.BeginFigure(points[0], true, true); for (int i = 1; i < points.Length; i++) context.LineTo(points[i], true, false); } shape.Freeze(); strip.Clip = shape;
        }
        public void Expand()
        {
            if (!collapsed) return;
            controller.Docking.Opening(this);
            changing = true; strip.Visibility = Visibility.Collapsed; SetBounds(expanded);
            MinWidth = 220; MinHeight = 140; normal.Visibility = Visibility.Visible;
            collapsed = false; Topmost = note.Pinned; UpdateAppearance(); changing = false;
            ClampToScreen(); CaptureGeometry(); ResetDwell(); holdUntil = clock.Elapsed.TotalMilliseconds + 300; controller.Docking.Reflow();
        }
    }
}
