using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Qingjian
{
    internal sealed class DockManager
    {
        readonly Store store;
        readonly List<StickyWindow> windows = new List<StickyWindow>();
        readonly Dictionary<StickyWindow, Rect> slots = new Dictionary<StickyWindow, Rect>();
        bool arranging;
        int batches;
        internal void Batch(Action action) { batches++; try { action(); } finally { batches--; if (batches == 0) Reflow(); } }
        internal DockManager(Store s) { store = s; }
        internal void Register(StickyWindow window) { windows.Add(window); }
        internal void Unregister(StickyWindow window) { windows.Remove(window); slots.Remove(window); Reflow(); }
        string GroupKey(StickyWindow window) { return window.DockSide + ":" + window.DockArea.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        List<StickyWindow> Group(StickyWindow window)
        { string key = GroupKey(window); return windows.Where(x => x.DockEligible && GroupKey(x) == key).OrderBy(x => x.DockNote.DockOrder).ThenBy(x => x.DockNote.Id).ToList(); }
        internal void Reflow()
        {
            if (arranging || batches > 0) return; arranging = true;
            try
            {
                foreach (StickyWindow window in windows.Where(x => !x.DockNote.EdgeHide).ToList()) window.RestoreDockPresentation();
                var eligible = windows.Where(x => x.DockEligible).ToList();
                foreach (StickyWindow window in eligible.Where(x => x.DockNote.DockOrder == 0))
                {
                    long next = store.Data.Notes.Select(x => x.DockOrder).DefaultIfEmpty(0).Max() + 1;
                    if (next > 1000000000L) { long rank = 0; foreach (Note n in store.Data.Notes.OrderBy(x => x.DockOrder)) n.DockOrder = ++rank; next = rank + 1; }
                    window.DockNote.DockOrder = next; store.Dirty = true;
                }
                foreach (var group in eligible.GroupBy(GroupKey))
                {
                    var members = group.OrderBy(x => x.DockNote.DockOrder).ThenBy(x => x.DockNote.Id).ToList();
                    Rect area = members[0].DockArea; string side = members[0].DockSide;
                    double anchor = members.Min(x => side == "top" ? x.ExpandedBounds.Left : x.ExpandedBounds.Top);
                    Rect[] positions = Pack(area, side, members.Select(x => x.DockTabWidth).ToArray(), anchor);
                    double extent = side == "left" ? positions.Max(x => x.Right) - area.Left : side == "right" ? area.Right - positions.Min(x => x.Left) : positions.Max(x => x.Bottom) - area.Top;
                    bool reserve = members.Count > 1 && members.Any(x => x.IsCollapsed);
                    for (int i = 0; i < members.Count; i++)
                    {
                        StickyWindow window = members[i]; slots[window] = positions[i];
                        if (window.IsCollapsed) window.ApplyTabLayout(positions[i]);
                        else if (reserve)
                        {
                            Rect home = window.ExpandedBounds; double left = area.Left, top = area.Top, right = area.Right, bottom = area.Bottom;
                            if (side == "left") left += extent + 6; else if (side == "right") right -= extent + 6; else top += extent + 6;
                            double width = Math.Min(home.Width, Math.Max(220, right - left)), height = Math.Min(home.Height, Math.Max(140, bottom - top));
                            double x = side == "left" ? left : side == "right" ? right - width : DesktopGeometry.Clamp(home.Left, left, right - width);
                            double y = side == "top" ? top : DesktopGeometry.Clamp(home.Top, top, bottom - height);
                            window.PresentBesideTabs(new Rect(x, y, width, height));
                        }
                        else window.RestoreDockPresentation();
                    }
                }
            }
            finally { arranging = false; }
        }
        internal static Rect[] Pack(Rect area, string side, double[] widths, double anchor)
        {
            const double gap = 4; double h = DesktopGeometry.TabHeight;
            Rect[] result = new Rect[widths.Length]; if (widths.Length == 0) return result;
            if (side == "top")
            {
                double total = widths.Sum() + gap * (widths.Length - 1);
                double x = total <= area.Width ? DesktopGeometry.Clamp(anchor, area.Left, area.Right - total) : area.Left, y = area.Top;
                for (int i = 0; i < widths.Length; i++) { if (x + widths[i] > area.Right + .1) { x = area.Left; y += h + gap; } result[i] = new Rect(x, y, widths[i], h); x += widths[i] + gap; }
            }
            else
            {
                int rows = Math.Max(1, (int)Math.Floor((area.Height + gap) / (h + gap)));
                double column = widths.Max() + gap, start = widths.Length <= rows ? DesktopGeometry.Clamp(anchor, area.Top, area.Bottom - widths.Length * (h + gap) + gap) : area.Top;
                for (int i = 0; i < widths.Length; i++) { double x = side == "left" ? area.Left + i / rows * column : area.Right - i / rows * column - widths[i]; result[i] = new Rect(x, start + i % rows * (h + gap), widths[i], h); }
            }
            return result;
        }
        internal Dictionary<Note, long> CaptureOrder(StickyWindow window) { return Group(window).ToDictionary(x => x.DockNote, x => x.DockNote.DockOrder); }
        internal void Opening(StickyWindow window)
        { if (!window.DockNote.EdgeHide) return; foreach (StickyWindow other in Group(window).Where(x => x != window && !x.IsCollapsed).ToList()) other.CollapseToEdge(); }
        internal bool PointerOverSlot(StickyWindow window, Point screenPointer)
        { Rect slot; return slots.TryGetValue(window, out slot) && slot.Contains(DesktopNative.FromDevice(window).Transform(screenPointer)); }
        internal void RestoreOrder(Dictionary<Note, long> order) { if (order == null) return; foreach (var pair in order) pair.Key.DockOrder = pair.Value; store.Touch(this, null); Reflow(); }
        internal bool Reorder(StickyWindow window, Point screenPointer)
        {
            var group = Group(window); if (group.Count < 2 || !window.IsCollapsed) return false;
            Point point = DesktopNative.FromDevice(window).Transform(screenPointer); int old = group.IndexOf(window), nearest = -1; double distance = double.MaxValue;
            for (int i = 0; i < group.Count; i++)
            {
                Rect slot; if (!slots.TryGetValue(group[i], out slot)) continue;
                double d = (point - new Point(slot.Left + slot.Width / 2, slot.Top + slot.Height / 2)).LengthSquared;
                if (d < distance) { distance = d; nearest = i; }
            }
            if (nearest < 0 || nearest == old) return false;
            group.RemoveAt(old); group.Insert(nearest, window);
            for (int i = 0; i < group.Count; i++) group[i].DockNote.DockOrder = i + 1;
            store.Touch(this, null); Reflow(); return true;
        }
    }
}
