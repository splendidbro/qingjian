using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Qingjian
{
    internal static class DesktopGeometry
    {
        public const double SnapDistance = 32;
        public const double TabHeight = 24;
        public static string Edge(Rect window, Rect area)
        {
            // Include overshoot when the cursor reaches the edge after the window.
            double left = window.Left - area.Left, right = area.Right - window.Right, top = window.Top - area.Top;
            double nearest = Math.Min(left, Math.Min(right, top));
            if (nearest > SnapDistance) return null;
            return nearest == left ? "left" : nearest == right ? "right" : "top";
        }
        public static Rect Snap(Rect window, Rect area, out string edge)
        {
            edge = Edge(window, area);
            double x = window.X, y = window.Y;
            if (edge == "left") x = area.Left;
            if (edge == "right") x = area.Right - window.Width;
            if (edge == "top") y = area.Top;
            return new Rect(Clamp(x, area.Left, area.Right - window.Width), Clamp(y, area.Top, area.Bottom - window.Height), window.Width, window.Height);
        }
        public static double Clamp(double value, double min, double max) { return Math.Max(min, Math.Min(value, Math.Max(min, max))); }
        public static Rect Resize(Rect start, Vector delta, int horizontal, int vertical)
        {
            double width = horizontal == 0 ? start.Width : Clamp(start.Width + horizontal * delta.X, 220, 1200);
            double height = vertical == 0 ? start.Height : Clamp(start.Height + vertical * delta.Y, 140, 1200);
            return new Rect(horizontal < 0 ? start.Right - width : start.Left, vertical < 0 ? start.Bottom - height : start.Top, width, height);
        }
    }

    internal static class DesktopNative
    {
        [StructLayout(LayoutKind.Sequential)] internal struct NativePoint { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out NativePoint point);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        public static bool TryCursor(out Point point)
        { NativePoint p; bool ok = GetCursorPos(out p); point = new Point(p.X, p.Y); return ok; }
        public static Rect Bounds(Window window)
        {
            NativeRect r;
            if (!GetWindowRect(new WindowInteropHelper(window).Handle, out r)) return Rect.Empty;
            return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }
        public static Matrix FromDevice(Window window)
        { PresentationSource source = PresentationSource.FromVisual(window); return source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformFromDevice : Matrix.Identity; }
        public static Rect WorkArea(Window window, Point? pointer)
        {
            System.Windows.Forms.Screen screen = pointer.HasValue ? System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)pointer.Value.X, (int)pointer.Value.Y)) : System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle);
            System.Drawing.Rectangle r = screen.WorkingArea; Matrix m = FromDevice(window);
            return new Rect(m.Transform(new Point(r.Left, r.Top)), m.Transform(new Point(r.Right, r.Bottom)));
        }
    }
}
