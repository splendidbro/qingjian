using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class MainChromeChecks
    {
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static void Check(bool value, string text, List<string> log) { if (!value) throw new Exception("Main chrome: " + text); log.Add("PASS: " + text); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Flush(Window window) { window.UpdateLayout(); window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { })); }
        static bool Near(double a, double b) { return Math.Abs(a - b) < 2; }
        static bool Same(Rect a, Rect b) { return Near(a.Left, b.Left) && Near(a.Top, b.Top) && Near(a.Width, b.Width) && Near(a.Height, b.Height); }
        static IntPtr PointParam(Point p) { return new IntPtr(unchecked((int)(((uint)(ushort)(int)p.Y << 16) | (ushort)(int)p.X))); }
        static int Hit(IntPtr handle, Point point) { return DesktopNative.SendMessage(handle, 0x84, IntPtr.Zero, PointParam(point)).ToInt32(); }
        static Point Center(FrameworkElement element) { return element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2)); }
        static Controller Fixture(string path)
        {
            Store store = new Store(path); store.Load(); store.Data.Notes.Clear();
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            Note note = store.Add("todo"); note.Title = "新的待办清单"; note.Color = "#666A6D";
            note.Todos.Add(new Todo { Text = "整理今天的实验记录", DueDate = DateTime.Today }); note.Todos.Add(new Todo { Text = "准备下一次讨论的提纲" });
            c.Main = new MainWindow(c); c.Main.SelectNote(note); return c;
        }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Controller c = Fixture(Path.Combine(artifacts, "main-chrome-data")); MainWindow main = c.Main;
            try
            {
                FrameworkElement root = (FrameworkElement)main.Content; main.Saved(null); Program.Render(root, 1120, 750, Path.Combine(artifacts, "main-chrome.png"));
                WindowChrome chrome = WindowChrome.GetWindowChrome(main);
                Check(main.WindowStyle == WindowStyle.SingleBorderWindow && !main.AllowsTransparency && main.ResizeMode == ResizeMode.CanResize && chrome != null && chrome.GlassFrameThickness == new Thickness(0), "Main window replaces the caption visuals while retaining the native resizable frame style", log);
                Check(chrome.CaptionHeight == 32 && chrome.ResizeBorderThickness.Left == 6 && !chrome.UseAeroCaptionButtons, "Native caption and resize hit areas are configured without duplicate system caption buttons", log);
                Grid caption = Tagged<Grid>(root, "main-titlebar"); Border brand = Tagged<Border>(root, "main-caption-brand"), sidebar = Tagged<Border>(root, "main-sidebar");
                Check(((SolidColorBrush)brand.Background).Color == ((SolidColorBrush)sidebar.Background).Color && ((SolidColorBrush)caption.Background).Color == ((SolidColorBrush)main.Background).Color, "Caption colors continue the sidebar and main content backgrounds", log);
                Check(Near(brand.ActualWidth, sidebar.ActualWidth) && Near(brand.TranslatePoint(new Point(0, 0), root).X, sidebar.TranslatePoint(new Point(0, 0), root).X), "Sage caption segment aligns exactly with the sidebar", log);
                foreach (string key in new[] { "minimize", "maximize", "close" })
                {
                    Button button = Tagged<Button>(root, "window-" + key);
                    Check(WindowChrome.GetIsHitTestVisibleInChrome(button) && button.ActualWidth == 44 && button.ActualHeight == 32 && !string.IsNullOrEmpty(AutomationProperties.GetName(button)), "Custom " + key + " button has a full click target and accessible name", log);
                }
                Check(((string)Tagged<Button>(root, "window-close").ToolTip).Contains("托盘"), "Close-button tooltip explains that closing leaves the application in the tray", log);
                Program.Render(root, 900, 540, Path.Combine(artifacts, "main-chrome-small.png"));
                Button close = Tagged<Button>(root, "window-close");
                Check(close.TranslatePoint(new Point(close.ActualWidth, close.ActualHeight), root).X <= 900 && Tagged<Grid>(root, "main-header").ActualHeight < 50, "Caption controls and existing main header fit the minimum window size", log);
                Click(Tagged<Button>(root, "待办总览")); Program.Render(root, 1120, 750, Path.Combine(artifacts, "main-chrome-overview.png"));
                Check(UiChecks.Find<TodoOverviewPanel>(root).Single().Visibility == Visibility.Visible && Tagged<Grid>(root, "main-titlebar").ActualHeight == 32, "Overview navigation retains the same integrated title bar", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; main.Close(); c.Dispose(); }
        }
        internal static string RunNative(string artifacts)
        {
            List<string> log = new List<string>(); Controller c = Fixture(Path.Combine(artifacts, "main-chrome-native-data")); MainWindow main = c.Main;
            main.Opacity = 0; main.ShowActivated = false; main.ShowInTaskbar = false; main.WindowStartupLocation = WindowStartupLocation.Manual;
            main.Width = 940; main.Height = 650;
            IntPtr before = GetForegroundWindow(); bool closed = false; main.Closed += delegate { closed = true; };
            try
            {
                IntPtr handle = new WindowInteropHelper(main).EnsureHandle();
                // Fixture only: prevent native maximize/restore commands from taking focus.
                SetWindowLong(handle, -20, DesktopNative.GetWindowLong(handle, -20) | 0x08000000);
                Rect area = DesktopNative.WorkArea(main, null); main.Left = area.Left + 45; main.Top = area.Top + 45; main.Show(); Flush(main);
                FrameworkElement root = (FrameworkElement)main.Content; Grid caption = Tagged<Grid>(root, "main-titlebar");
                Rect original = DesktopNative.Bounds(main);
                Check(handle != IntPtr.Zero && main.IsVisible && main.WindowState == WindowState.Normal && main.Opacity == 0, "Native main-window checks run against an invisible independent fixture", log);
                Check(Near(caption.PointToScreen(new Point(0, 0)).Y, original.Top + 1 / DesktopNative.FromDevice(main).M22), "Custom title bar begins at the native top edge without an extra system caption strip", log);
                Check(Hit(handle, caption.PointToScreen(new Point(300, 16))) == 2, "Blank custom title-bar area remains native HTCAPTION for dragging and double-click", log);
                foreach (string key in new[] { "minimize", "maximize", "close" }) Check(Hit(handle, Center(Tagged<Button>(root, "window-" + key))) == 1, "Native hit testing leaves the " + key + " button client-clickable", log);
                Check(Hit(handle, Center(Tagged<TextBox>(root, "main-search"))) == 1 && Hit(handle, Center(Tagged<Button>(root, "main-create"))) == 1, "Search and new-note controls are outside the draggable caption region", log);
                Matrix toDip = DesktopNative.FromDevice(main), toPixels = toDip; toPixels.Invert(); double edge = toPixels.M11 * 2;
                Check(Hit(handle, new Point(original.Left + edge, original.Top + 160)) == 10 && Hit(handle, new Point(original.Right - edge, original.Top + 160)) == 11, "Left and right edges retain native resize hit testing", log);
                Check(Hit(handle, new Point(original.Left + 200, original.Top + edge)) == 12 && Hit(handle, new Point(original.Left + 200, original.Bottom - edge)) == 15, "Top and bottom edges retain native resize hit testing", log);
                Button max = Tagged<Button>(root, "window-maximize"); Click(max); Flush(main);
                Check(main.WindowState == WindowState.Maximized && object.Equals(max.ToolTip, "恢复窗口"), "Maximize button invokes the real native state change and becomes Restore", log);
                System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
                Point topLeft = root.PointToScreen(new Point(0, 0)), bottomRight = root.PointToScreen(new Point(root.ActualWidth, root.ActualHeight));
                Check(Near(topLeft.X, work.Left) && Near(topLeft.Y, work.Top) && Near(bottomRight.X, work.Right) && Near(bottomRight.Y, work.Bottom), "Maximized content fits the active monitor work area and leaves the taskbar available: " + topLeft + " / " + bottomRight + " vs " + work, log);
                Check(Tagged<Border>(root, "main-frame").BorderThickness == new Thickness(0), "Maximized frame removes the normal-window inset", log);
                Click(max); Flush(main);
                Check(main.WindowState == WindowState.Normal && Same(DesktopNative.Bounds(main), original) && object.Equals(max.ToolTip, "最大化"), "Restore returns to the original position and size and restores the maximize icon state", log);
                DesktopNative.SendMessage(handle, 0xA3, new IntPtr(2), PointParam(caption.PointToScreen(new Point(300, 16)))); Flush(main);
                Check(main.WindowState == WindowState.Maximized, "Native title-bar double-click still maximizes the window", log);
                DesktopNative.SendMessage(handle, 0xA3, new IntPtr(2), PointParam(caption.PointToScreen(new Point(300, 16)))); Flush(main);
                Check(main.WindowState == WindowState.Normal, "Native title-bar double-click restores a maximized window", log);
                Click(Tagged<Button>(root, "window-minimize")); Flush(main);
                Check(main.WindowState == WindowState.Minimized && !closed, "Minimize button minimizes without closing the window", log);
                SystemCommands.RestoreWindow(main); Flush(main);
                Check(main.WindowState == WindowState.Normal && Same(DesktopNative.Bounds(main), original), "Restoring after minimization retains the original window geometry", log);
                Click(max); Flush(main); Click(Tagged<Button>(root, "window-minimize")); Flush(main); SystemCommands.RestoreWindow(main); Flush(main);
                Check(main.WindowState == WindowState.Maximized && object.Equals(max.ToolTip, "恢复窗口"), "Minimizing a maximized window restores it to the maximized state", log);
                Point restoredBottom = root.PointToScreen(new Point(root.ActualWidth, root.ActualHeight));
                Check(Near(restoredBottom.X, work.Right) && Near(restoredBottom.Y, work.Bottom), "Maximized restore recomputes content insets without hiding the bottom controls under the taskbar", log);
                Click(max); Flush(main);
                EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single(); TextBox draft = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); draft.Text = "保留未提交的输入";
                int notes = c.Store.Data.Notes.Count; Click(Tagged<Button>(root, "window-close")); Flush(main);
                Check(!main.IsVisible && !closed && !c.Exiting && c.Store.Data.Notes.Count == notes, "Custom close button follows existing hide-to-tray behavior without terminating or removing notes", log);
                main.Show(); Flush(main);
                Check(main.IsVisible && draft.Text == "保留未提交的输入" && !closed, "The same main window reopens after close with its input draft intact", log);
                Check(GetForegroundWindow() == before, "Native caption checks leave the user's foreground window unchanged", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; main.Close(); c.Dispose(); }
        }
    }
}
