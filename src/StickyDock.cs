using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    public sealed partial class StickyWindow
    {
        bool presented, tabPressed, tabMoved;
        Rect dockHome;
        Rect? gestureHome;
        Point tabStart;
        Dictionary<Note, long> originalOrder;
        internal Note DockNote { get { return note; } }
        internal Rect DockArea { get { return DesktopNative.WorkArea(this, null); } }
        internal string DockSide { get { return collapsed || presented ? dock : DesktopGeometry.Edge(ExpandedBounds, DockArea); } }
        internal bool DockEligible { get { return ready && IsVisible && note.EdgeHide && !moving && !resizing && DockSide != null; } }
        internal double DockTabWidth
        {
            get
            {
                FormattedText text = new FormattedText(note.DisplayTitle, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 12, Brushes.White, 1.0);
                return Math.Max(44, Math.Min(180, Math.Ceiling(text.WidthIncludingTrailingWhitespace) + 29));
            }
        }
        internal void PresentBesideTabs(Rect rect)
        {
            if (collapsed || moving || resizing) return;
            if (!presented) { dock = DockSide; dockHome = new Rect(Left, Top, Width, Height); }
            presented = true; SetBounds(rect);
        }
        internal void RestoreDockPresentation()
        { if (!presented) return; presented = false; SetBounds(dockHome); }
        void CompleteDockResize()
        {
            if (!presented) return;
            Rect area = DockArea; double x = dock == "left" ? area.Left : dock == "right" ? area.Right - Width : dockHome.Left + Left - gestureStart.Left;
            double y = dock == "top" ? area.Top : dockHome.Top + Top - gestureStart.Top;
            dockHome = new Rect(x, y, Width, Height); RestoreDockPresentation();
        }
        internal void CancelDockDrag()
        { if (!moving) return; moving = false; SetBounds(gestureHome ?? gestureStart); gestureHome = null; CaptureGeometry(); ResetDwell(); controller.Docking.Reflow(); }
        void ConfigureTabDragging()
        {
            strip.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                Point pointer; if (!DesktopNative.TryCursor(out pointer)) pointer = strip.PointToScreen(e.GetPosition(strip));
                BeginTabReorder(pointer); if (!strip.CaptureMouse()) { EndTabReorder(false); Expand(); } e.Handled = true;
            };
            strip.MouseMove += delegate { Point pointer; if (tabPressed && DesktopNative.TryCursor(out pointer)) MoveTabReorder(pointer); };
            strip.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            { if (!tabPressed) return; bool click = !tabMoved; EndTabReorder(false); strip.ReleaseMouseCapture(); if (click) { Expand(); Activate(); } e.Handled = true; };
            strip.LostMouseCapture += delegate { if (tabPressed) EndTabReorder(false); };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape && tabPressed) { EndTabReorder(true); strip.ReleaseMouseCapture(); e.Handled = true; } };
        }
        internal void BeginTabReorder(Point screenPointer)
        { if (!collapsed) return; tabPressed = true; tabMoved = false; tabStart = screenPointer; originalOrder = controller.Docking.CaptureOrder(this); ResetDwell(); }
        internal void MoveTabReorder(Point screenPointer)
        {
            if (!tabPressed) return; Vector delta = DesktopNative.FromDevice(this).Transform(screenPointer - tabStart);
            if (!tabMoved && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            tabMoved = true; controller.Docking.Reorder(this, screenPointer);
        }
        internal void EndTabReorder(bool cancel)
        { if (!tabPressed) return; tabPressed = false; if (cancel) controller.Docking.RestoreOrder(originalOrder); originalOrder = null; ResetDwell(); holdUntil = clock.Elapsed.TotalMilliseconds + 300; }
    }
}
