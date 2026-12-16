using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class DockChecks
    {
        static void Check(bool ok, string message, List<string> log) { if (!ok) throw new Exception("Dock: " + message); log.Add("PASS: " + message); }
        static void Flush(Window window) { window.UpdateLayout(); window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { })); }
        static bool Overlap(Rect a, Rect b) { Rect hit = Rect.Intersect(a, b); return !hit.IsEmpty && hit.Width > .5 && hit.Height > .5; }
        static bool Distinct(Rect[] values) { for (int i = 0; i < values.Length; i++) for (int j = i + 1; j < values.Length; j++) if (Overlap(values[i], values[j])) return false; return true; }
        internal static string Run(Controller controller, string artifacts)
        {
            List<string> log = new List<string>(); var windows = new List<StickyWindow>();
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    Note note = controller.Store.Add("note"); note.Title = new[] { "今日", "工作清单", "随手记" }[i]; note.Width = 300; note.Height = 320; note.Body = "标签沿边缘排列，展开时为邻近标签留出位置。";
                    StickyWindow window = new StickyWindow(controller, note) { Opacity = 0, ShowActivated = false, IsHitTestVisible = false, PreserveOnClose = true }; windows.Add(window); window.Show(); Flush(window);
                    Rect area = window.DockArea; window.Left = area.Left; window.Top = area.Top + 120; window.CollapseToEdge(); Flush(window);
                }
                StickyWindow first = windows[0], second = windows[1], last = windows[2]; Rect work = first.DockArea;
                Check(windows.All(x => x.IsCollapsed) && Distinct(windows.Select(DesktopNative.Bounds).ToArray()), "Three notes docked at the same position become separate reachable labels", log);
                Check(first.Top < second.Top && second.Top < last.Top, "Initial edge labels retain a stable ordered stack", log);
                Rect home = first.ExpandedBounds; first.Expand(); Flush(first);
                Check(!Overlap(DesktopNative.Bounds(first), DesktopNative.Bounds(second)) && !Overlap(DesktopNative.Bounds(first), DesktopNative.Bounds(last)), "Opening a note reserves a rail so other labels remain visible", log);
                Check(first.ExpandedBounds == home && first.DockNote.X == home.Left && first.DockNote.Width == home.Width, "Temporary display offset does not overwrite the user's stored window geometry", log);
                RenderScene(windows, Path.Combine(artifacts, "desktop-v09-dock-layout.png"));
                Point dragStart = new Point(DesktopNative.Bounds(first).Left + 40, DesktopNative.Bounds(first).Top + 15);
                first.BeginDrag(dragStart); first.MoveDrag(new Point(dragStart.X + 80, dragStart.Y + 50)); first.CancelDockDrag(); Flush(first);
                Check(first.ExpandedBounds == home && first.DockNote.X == home.Left, "Cancelling a drag from the reserved rail restores the original docked geometry", log);
                second.Expand(); Flush(second);
                Check(first.IsCollapsed && !second.IsCollapsed && !Overlap(DesktopNative.Bounds(second), DesktopNative.Bounds(first)), "Opening a neighboring label folds the previous note and keeps labels reachable", log);
                second.CollapseToEdge(); Flush(second);
                Point start = new Point(DesktopNative.Bounds(last).Left + 15, DesktopNative.Bounds(last).Top + 12);
                Point target = new Point(DesktopNative.Bounds(first).Left + 15, DesktopNative.Bounds(first).Top + 12);
                last.BeginTabReorder(start); last.MoveTabReorder(target); last.EndTabReorder(false); Flush(last);
                Check(last.Top < first.Top && last.DockNote.DockOrder < first.DockNote.DockOrder && windows.All(x => x.IsCollapsed), "Dragging a label moves it to the requested position without opening the note", log);
                var saved = windows.Select(x => x.DockNote.DockOrder).ToArray();
                last.BeginTabReorder(new Point(DesktopNative.Bounds(last).Left + 10, DesktopNative.Bounds(last).Top + 12));
                last.MoveTabReorder(new Point(DesktopNative.Bounds(second).Left + 10, DesktopNative.Bounds(second).Top + 12)); last.EndTabReorder(true); Flush(last);
                Check(windows.Select(x => x.DockNote.DockOrder).SequenceEqual(saved), "Cancelling label dragging restores the previous order", log);
                controller.Store.Save(); Store reload = new Store(controller.Store.DirectoryPath); reload.Load();
                Check(windows.All(x => reload.Data.Notes.Single(n => n.Id == x.DockNote.Id).DockOrder == x.DockNote.DockOrder), "Dragged label order is persisted to disk", log);
                foreach (StickyWindow window in windows) { window.Expand(); window.DockNote.EdgeHide = false; controller.Store.Touch(null, null); window.Left = work.Right - window.Width; window.Top = work.Top + 130; window.DockNote.EdgeHide = true; window.CollapseToEdge(); }
                controller.Docking.Reflow(); Flush(first);
                Check(Distinct(windows.Select(DesktopNative.Bounds).ToArray()) && windows.All(x => Math.Abs(x.Left + x.Width - work.Right) < 1), "Right-edge labels also stack inside the work area", log);
                first.Expand(); Flush(first); Check(!Overlap(DesktopNative.Bounds(first), DesktopNative.Bounds(second)), "A right-edge expanded note leaves the label rail unobstructed", log); first.CollapseToEdge();
                foreach (StickyWindow window in windows) { window.Expand(); window.DockNote.EdgeHide = false; controller.Store.Touch(null, null); window.Left = work.Left + 250; window.Top = work.Top; window.DockNote.EdgeHide = true; window.CollapseToEdge(); }
                controller.Docking.Reflow(); Flush(first);
                Check(Distinct(windows.Select(DesktopNative.Bounds).ToArray()) && windows.All(x => Math.Abs(x.Top - work.Top) < 1), "Top-edge labels form a nonoverlapping horizontal row", log);
                first.Expand(); Flush(first); Check(!Overlap(DesktopNative.Bounds(first), DesktopNative.Bounds(second)), "A top-edge expanded note sits below the label row", log); first.CollapseToEdge();
                last.DockNote.Title = new string('长', 100); controller.Store.Touch(null, null); Flush(last);
                Check(last.Width == 180 && Distinct(windows.Select(DesktopNative.Bounds).ToArray()), "Renaming a label repacks neighboring labels without overlap", log);
                Rect negative = new Rect(-1920, -200, 1920, 1040); Rect[] packed = DockManager.Pack(negative, "left", Enumerable.Repeat(120.0, 60).ToArray(), 700);
                Check(Distinct(packed) && packed.All(x => negative.Contains(x)) && packed.Any(x => x.Left > negative.Left), "A full label column wraps inward and supports negative screen coordinates", log);
                Rect[] top = DockManager.Pack(negative, "top", Enumerable.Repeat(120.0, 20).ToArray(), -50);
                Check(Distinct(top) && top.All(x => negative.Contains(x)) && top.Any(x => x.Top > negative.Top), "Top labels wrap to another row when horizontal space runs out", log);
                last.DockNote.Title = "随手记"; controller.Store.Touch(null, null); Flush(last);
                RenderTabs(windows, Path.Combine(artifacts, "desktop-v09-edge-tabs.png"));
                second.Close(); windows.Remove(second); controller.Docking.Reflow(); Flush(first);
                Check(Distinct(windows.Select(DesktopNative.Bounds).ToArray()), "Closing a docked note removes its label and repacks the remaining notes", log);
                return string.Join("\r\n", log);
            }
            finally { foreach (StickyWindow window in windows) window.Close(); }
        }
        static void RenderTabs(List<StickyWindow> windows, string path)
        {
            System.Windows.Controls.StackPanel preview = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(12) };
            foreach (StickyWindow window in windows.OrderBy(x => x.Left))
            {
                FrameworkElement content = (FrameworkElement)window.Content; content.Measure(new Size(window.Width, 24)); content.Arrange(new Rect(0, 0, window.Width, 24)); content.UpdateLayout();
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.Width, 24, 96, 96, PixelFormats.Pbgra32); bitmap.Render(content);
                preview.Children.Add(new System.Windows.Controls.Image { Source = bitmap, Width = window.Width, Height = 24, Margin = new Thickness(0, 0, 4, 0) });
            }
            Program.Render(preview, (int)windows.Sum(x => x.Width + 4) + 24, 48, path);
        }
        static void RenderScene(List<StickyWindow> windows, string path)
        {
            var canvas = new System.Windows.Controls.Canvas { Background = Ui.Brush("#E8ECE8") }; double left = windows.Min(x => x.Left), top = windows.Min(x => x.Top);
            foreach (StickyWindow window in windows)
            {
                FrameworkElement view = (FrameworkElement)window.Content; view.Measure(new Size(window.Width, window.Height)); view.Arrange(new Rect(0, 0, window.Width, window.Height)); view.UpdateLayout();
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.Width, (int)window.Height, 96, 96, PixelFormats.Pbgra32); DrawingVisual paper = new DrawingVisual();
                using (DrawingContext dc = paper.RenderOpen()) dc.DrawRectangle(window.Background, null, new Rect(0, 0, window.Width, window.Height)); bitmap.Render(paper); bitmap.Render(view);
                var image = new System.Windows.Controls.Image { Source = bitmap, Width = window.Width, Height = window.Height }; System.Windows.Controls.Canvas.SetLeft(image, window.Left - left + 12); System.Windows.Controls.Canvas.SetTop(image, window.Top - top + 12); canvas.Children.Add(image);
            }
            Program.Render(canvas, (int)(windows.Max(x => x.Left + x.Width) - left) + 24, (int)(windows.Max(x => x.Top + x.Height) - top) + 24, path);
        }
    }
}
