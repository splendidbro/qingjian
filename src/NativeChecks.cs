using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class NativeChecks
    {
        static void Check(bool value, string message, List<string> log) { if (!value) throw new Exception(message); log.Add("PASS: " + message); }
        static bool Near(double a, double b) { return Math.Abs(a - b) < 1.1; }
        static void Flush(Window window) { window.UpdateLayout(); window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { })); }
        static Point Center(Rect rect) { return new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2); }
        static IntPtr PointParam(Point p) { return new IntPtr(unchecked((int)(((uint)(ushort)(int)p.Y << 16) | (ushort)(int)p.X))); }
        public static string Run(Controller controller, string artifacts)
        {
            List<string> log = new List<string>();
            Note n = controller.Store.Add("note"); n.Pinned = false; n.Title = "新的待办清单";
            StickyWindow window = new StickyWindow(controller, n) { Opacity = 0, ShowActivated = false, IsHitTestVisible = false, PreserveOnClose = true };
            try
            {
                window.Show(); Flush(window);
                IntPtr handle = new WindowInteropHelper(window).Handle;
                Rect area = DesktopNative.WorkArea(window, null);
                Matrix pixelsToDip = DesktopNative.FromDevice(window), dipToPixels = pixelsToDip; dipToPixels.Invert();
                int nativeStyle = DesktopNative.GetWindowLong(handle, -16);
                Check(handle != IntPtr.Zero && window.AllowsTransparency && window.ResizeMode == ResizeMode.NoResize && (nativeStyle & (0x00C00000 | 0x00040000)) == 0, "Actual native window style has no system caption or resizing frame", log);

                // Exercise the production drag path, starting away from the edge.
                window.Width = 340; window.Height = 420; window.Left = area.Left + 180; window.Top = area.Top + 100; Flush(window);
                Point start = dipToPixels.Transform(new Point(window.Left + 40, window.Top + 18));
                window.BeginDrag(start);
                window.MoveDrag(dipToPixels.Transform(new Point(area.Left + 65, area.Top + 118)));
                Check(window.IsDragging && Near(window.Left, area.Left) && window.WindowState == WindowState.Normal, "Custom drag snaps within 32 DIPs without maximize or Snap state", log);
                window.EndDrag(); Flush(window);
                Point outside = dipToPixels.Transform(new Point(area.Right - 50, area.Bottom - 50));
                window.ProcessPointer(outside, false, 10000); window.ProcessPointer(outside, false, 10399);
                Check(!window.IsCollapsed, "Leave delay prevents instant accidental collapse", log);
                window.ProcessPointer(outside, false, 10401); Flush(window);
                Rect tab = DesktopNative.Bounds(window);
                Check(window.IsCollapsed && Near(tab.Height, dipToPixels.M22 * 24) && Near(tab.Left, dipToPixels.Transform(area.TopLeft).X), "Automatic leave collapses to a compact 24-DIP native title tab", log);
                Check(window.TabTitle == n.Title && window.Width >= 44 && window.Width <= 180 && window.Topmost, "Tab fits its title and remains reachable when note is unpinned", log);
                Program.Render((FrameworkElement)window.Content, (int)window.Width, (int)window.Height, System.IO.Path.Combine(artifacts, "edge-tab.png"));
                Check(n.Width == 340 && n.Height == 420 && Near(n.X, area.Left), "Collapsed native rectangle does not overwrite stored expanded dimensions", log);
                Point tabLeft = new Point(tab.Left + 1, tab.Top + tab.Height / 2);
                Check(DesktopNative.SendMessage(handle, 0x84, IntPtr.Zero, PointParam(tabLeft)).ToInt32() == 1, "Outermost tab pixel is native HTCLIENT rather than resize border", log);
                window.ProcessPointer(tabLeft, false, 11000); window.ProcessPointer(tabLeft, false, 11100);
                Check(window.IsCollapsed, "Brief cursor pass does not unfold the tab", log);
                window.ProcessPointer(tabLeft, false, 11160); Flush(window);
                Check(!window.IsCollapsed && Near(DesktopNative.Bounds(window).Width, 340 * dipToPixels.M11) && !window.Topmost, "Hover path restores full native window and original pin preference", log);

                window.Left = area.Right - window.Width - 25; window.Top = area.Top + 90; window.CollapseToEdge(); Flush(window);
                tab = DesktopNative.Bounds(window);
                Check(window.IsCollapsed && Near(tab.Right, dipToPixels.Transform(area.BottomRight).X), "Right-edge near miss snaps flush inside working area", log);
                Point tabRight = new Point(tab.Right - 1, tab.Top + 10);
                Check(DesktopNative.SendMessage(handle, 0x84, IntPtr.Zero, PointParam(tabRight)).ToInt32() == 1, "Rightmost tab pixel also remains client-hittable", log);
                window.ProcessPointer(tabRight, false, 20000); window.ProcessPointer(tabRight, false, 20200); Flush(window);
                Check(!window.IsCollapsed && Near(window.Left + window.Width, area.Right), "Right-edge hover restores flush position", log);

                window.Left = area.Left + 90; window.Top = area.Top + 20; window.CollapseToEdge(); Flush(window);
                tab = DesktopNative.Bounds(window);
                Check(window.IsCollapsed && Near(tab.Top, dipToPixels.Transform(area.TopLeft).Y), "Top-edge near miss creates a horizontal title tab", log);
                Point tabTop = new Point(tab.Left + 25, tab.Top + 1);
                window.ProcessPointer(tabTop, false, 30000); window.ProcessPointer(tabTop, false, 30200); Flush(window);
                Check(!window.IsCollapsed && Near(window.Top, area.Top), "Top-edge hover restores full window", log);

                window.CollapseToEdge(); Flush(window); n.Title = "改名后的主题"; controller.Store.Touch(null, n);
                Check(window.TabTitle == n.Title, "Collapsed title updates when main editor renames note", log);
                n.Title = "今日"; controller.Store.Touch(null, n); Flush(window);
                double shortWidth = window.Width; Check(shortWidth < 80, "Short titles produce a small edge tab without a fixed wide minimum", log);
                n.Title = new string('长', 100); controller.Store.Touch(null, n); Flush(window);
                Check(window.Width == 180 && window.Width > shortWidth && Near(window.Top, area.Top), "Renaming a collapsed tab updates its width and caps long titles at the screen edge", log);
                n.Title = "今日任务"; controller.Store.Touch(null, n);
                Border strip = (Border)((Grid)window.Content).Children[1];
                strip.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
                strip.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Check(!window.IsCollapsed, "Clicking tab is a second way to unfold", log);

                n.Transparency = 65; controller.Store.Touch(null, n);
                Check(Math.Abs(((SolidColorBrush)window.Background).Opacity - 0.35) < 0.001, "65 percent transparency is applied to desktop background", log);
                window.CollapseToEdge(); Flush(window);
                Check(Math.Abs(((SolidColorBrush)strip.Background).Opacity - .35) < .001 && strip.Opacity == 1, "Title tab background follows the note transparency while title text stays opaque", log);
                n.Color = "#252B32"; controller.Store.Touch(null, n); Flush(window);
                Check(((SolidColorBrush)strip.Background).Color == Ui.Brush("#252B32").Color && UiChecks.Find<TextBlock>(strip).All(x => x.Foreground.ToString() == Brushes.White.ToString()), "A collapsed custom dark note updates its label color and white text immediately", log);
                Program.Render(strip, (int)Math.Ceiling(strip.ActualWidth), 24, System.IO.Path.Combine(artifacts, "desktop-v010-dark-tab.png"));
                n.Color = "cream"; controller.Store.Touch(null, n); Flush(window);
                Check(((SolidColorBrush)strip.Background).Color == ((SolidColorBrush)Ui.Paper("cream")).Color && UiChecks.Find<TextBlock>(strip).All(x => x.Foreground.ToString() == Ui.Ink.ToString()), "Returning a collapsed note to paper restores matching light label and dark text", log);
                n.Transparency = 85; controller.Store.Touch(null, n); Flush(window);
                tab = DesktopNative.Bounds(window); Point transparentEdge = new Point(tab.Left + 15, tab.Top + 1);
                Check(Math.Abs(((SolidColorBrush)strip.Background).Opacity - .15) < .001 && DesktopNative.SendMessage(handle, 0x84, IntPtr.Zero, PointParam(transparentEdge)).ToInt32() == 1, "High-transparency title tabs still expose a native client hit area", log);
                n.Transparency = 65; controller.Store.Touch(null, n);
                window.Expand(); Check(Math.Abs(((SolidColorBrush)window.Background).Opacity - 0.35) < 0.001, "Unfold restores selected background transparency", log);
                n.EdgeHide = false; window.Left = area.Left; window.CollapseToEdge(); Check(!window.IsCollapsed, "Turning edge hiding off disables collapse", log);
                n.EdgeHide = true; window.Left = area.Left + 80; window.Top = area.Top + 80;
                window.ProcessPointer(outside, false, 40000); window.ProcessPointer(outside, false, 41000); Check(!window.IsCollapsed, "Non-docked windows remain open after mouse leaves", log);
                window.Left = area.Left; window.ProcessPointer(outside, true, 42000); window.ProcessPointer(outside, true, 43000); Check(!window.IsCollapsed, "Held mouse button suppresses collapse during gestures", log);
                System.Windows.Controls.ContextMenu menu = null;
                foreach (Button button in UiChecks.Find<Button>((FrameworkElement)window.Content)) if (object.Equals(button.Tag, "note-menu")) menu = button.ContextMenu;
                window.HoldForMenu(true); window.ProcessPointer(outside, false, 44000); window.ProcessPointer(outside, false, 45000); window.CollapseToEdge();
                Check(!window.IsCollapsed && menu != null, "Open menu protection keeps an edge note expanded while settings are being used", log); window.HoldForMenu(false);
                EditorPanel editor = null; foreach (EditorPanel panel in UiChecks.Find<EditorPanel>((FrameworkElement)window.Content)) editor = panel;
                editor.TitleBox.IsReadOnly = false; window.ProcessPointer(outside, false, 46000); window.ProcessPointer(outside, false, 47000); window.CollapseToEdge();
                Check(!window.IsCollapsed, "Editing the header title prevents edge collapse while the pointer is outside", log); editor.TitleBox.IsReadOnly = true;
                controller.Store.Save(); Store reload = new Store(controller.Store.DirectoryPath); reload.Load();
                Check(reload.Data.Notes.Find(x => x.Id == n.Id).Width == 340 && reload.Data.Notes.Find(x => x.Id == n.Id).Transparency == 65, "Transparency and full window dimensions survive reload", log);

                string edge; Rect negativeMonitor = new Rect(-1920, -200, 1920, 1040);
                Rect snapped = DesktopGeometry.Snap(new Rect(-1900, 100, 340, 420), negativeMonitor, out edge);
                Check(edge == "left" && snapped.Left == -1920, "Docking supports negative monitor coordinates", log);
                snapped = DesktopGeometry.Snap(new Rect(-2030, -40, 340, 420), negativeMonitor, out edge);
                Check(edge == "left" && snapped.Left == -1920, "Dragging beyond a monitor edge still snaps back", log);
                Rect original = new Rect(100, 100, 340, 420);
                Rect resized = DesktopGeometry.Resize(original, new Vector(70, 80), 1, 1);
                Check(resized.Width == 410 && resized.Height == 500 && resized.TopLeft == original.TopLeft, "Custom bottom-right resizing preserves opposite corner", log);
                resized = DesktopGeometry.Resize(original, new Vector(-40, -50), -1, -1);
                Check(resized.Width == 380 && resized.Height == 470 && resized.BottomRight == original.BottomRight, "Custom top-left resizing preserves opposite corner", log);
                resized = DesktopGeometry.Resize(original, new Vector(3000, 3000), -1, -1);
                Check(resized.Width == 220 && resized.Height == 140 && resized.BottomRight == original.BottomRight, "Custom resizing supports compact notes while keeping the opposite corner fixed", log);
                n.EdgeHide = false; n.Title = "小便签"; n.Body = "记下今天最重要的一件事。"; controller.Store.Touch(null, n); window.Height = 600; window.FitHeight(); Flush(window);
                Check(window.Height >= 140 && window.Height < 220 && n.Body == "记下今天最重要的一件事。", "Fit-height shrinks an old tall window to its content without modifying the note", log);
                window.Width = 220; window.Height = 140; window.CaptureGeometry(); controller.Store.Save(); reload.Load();
                Check(reload.Data.Notes.Find(x => x.Id == n.Id).Width == 220 && reload.Data.Notes.Find(x => x.Id == n.Id).Height == 140, "Small desktop window dimensions persist across reload without growing back", log);
                Program.Render((FrameworkElement)window.Content, 220, 140, System.IO.Path.Combine(artifacts, "desktop-small-note.png"));
                // Hide test popup surfaces through fixture-scoped styling, never show a settings panel over the user's desktop.
                object scrollStyle = Application.Current.Resources[typeof(ScrollViewer)];
                Style invisible = new Style(typeof(ScrollViewer)); invisible.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0)); Application.Current.Resources[typeof(ScrollViewer)] = invisible;
                try
                {
                    n.EdgeHide = true; window.Left = area.Left; window.Top = area.Top + 90; Flush(window);
                    Button appearanceButton = UiChecks.Find<Button>((FrameworkElement)window.Content).Single(x => object.Equals(x.Tag, "appearance-button"));
                    appearanceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(window);
                    AppearancePopup popup = window.ActiveAppearance;
                    Check(popup.IsOpen && popup.Panel != null && popup.Panel.IsLoaded, "One click on the title-bar appearance button opens the real anchored popup", log);
                    window.ProcessPointer(outside, false, 50000); window.ProcessPointer(outside, false, 52000); window.CollapseToEdge();
                    Check(!window.IsCollapsed && popup.IsOpen, "An open appearance popup prevents a docked note from hiding while the pointer is in the panel", log);
                    Slider slider = UiChecks.Find<Slider>(popup.Panel).Single(); slider.Value = 47; Flush(window);
                    Check(n.Transparency == 47 && Math.Abs(((SolidColorBrush)window.Background).Opacity - .53) < .001 && popup.IsOpen, "Dragging the popup slider updates the live note without closing the panel", log);
                    var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, PresentationSource.FromVisual(popup.Panel), 0, System.Windows.Input.Key.Escape) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
                    popup.Panel.RaiseEvent(escape); Flush(window);
                    Check(!popup.IsOpen && popup.Panel == null && n.Transparency == 47, "Escape dismisses and releases the real popup without reverting its changes", log);
                    appearanceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Flush(window);
                    Check(popup.IsOpen && UiChecks.Find<Slider>(popup.Panel).Single().Value == 47, "Reopening the real popup restores the latest setting", log);
                    window.Top += 10; Flush(window);
                    Check(!popup.IsOpen && popup.Panel == null, "Moving the owner closes the popup instead of leaving a detached panel", log);
                    DispatcherFrame saveFrame = new DispatcherFrame(); DateTime deadline = DateTime.UtcNow.AddSeconds(3);
                    DispatcherTimer saveWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
                    saveWait.Tick += delegate { if (!controller.Store.Dirty || DateTime.UtcNow > deadline) saveFrame.Continue = false; }; saveWait.Start();
                    try { Dispatcher.PushFrame(saveFrame); } finally { saveWait.Stop(); }
                    reload.Load();
                    Check(!controller.Store.Dirty && reload.Data.Notes.Find(x => x.Id == n.Id).Transparency == 47, "Live popup changes reach disk through the existing automatic-save timer without pressing Save", log);
                }
                finally { window.ActiveAppearance.Close(); if (scrollStyle == null) Application.Current.Resources.Remove(typeof(ScrollViewer)); else Application.Current.Resources[typeof(ScrollViewer)] = scrollStyle; }
                n.EdgeHide = false; controller.Store.Touch(null, n);
                return string.Join("\r\n", log) + "\r\n" + DockChecks.Run(controller, artifacts);
            }
            finally { window.Close(); }
        }
    }
}
