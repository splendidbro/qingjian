using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using Forms = System.Windows.Forms;

namespace Qingjian
{
    // Keep NotifyIcon's native menu activation, keyboard navigation and outside-click dismissal.
    // Only this menu receives the custom renderer; other Windows applications are unaffected.
    internal sealed class TrayMenu : Forms.ContextMenuStrip
    {
        readonly Dictionary<string, Forms.ToolStripMenuItem> commands = new Dictionary<string, Forms.ToolStripMenuItem>();
        readonly Action<TrayMenu> refresh;
        readonly Font regularFont, headingFont;
        bool sizing;
        internal float UiScale { get; private set; }
        internal bool DesktopHidden { get; private set; }
        internal Font HeadingFont { get { return headingFont; } }
        internal TrayMenu(Action<string> execute, Action<TrayMenu> update)
        {
            refresh = update; UiScale = 1;
            regularFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            headingFont = new Font(regularFont, FontStyle.Bold); Font = regularFont;
            AutoSize = false; AutoClose = true; ShowImageMargin = ShowCheckMargin = false;
            BackColor = Color.White; ForeColor = TrayMenuRenderer.Ink; Renderer = new TrayMenuRenderer(); DropShadowEnabled = true;
            AccessibleName = "轻笺托盘菜单";
            Add("open", "打开轻笺", execute); Items.Add(new Forms.ToolStripSeparator());
            Add("note", "新建桌面便签", execute); Add("todo", "新建桌面待办", execute); Add("toggle", "隐藏桌面便签", execute);
            Items.Add(new Forms.ToolStripSeparator()); Add("settings", "设置与备份", execute); Add("quit", "退出轻笺", execute);
            ApplyScale(1); RefreshState();
        }
        void Add(string key, string label, Action<string> execute)
        {
            Forms.ToolStripMenuItem item = new Forms.ToolStripMenuItem(label) { Name = key, Tag = key, AutoSize = false };
            item.Click += delegate { execute(key); }; commands.Add(key, item); Items.Add(item);
        }
        internal Forms.ToolStripMenuItem Command(string key) { return commands[key]; }
        internal void RefreshState() { if (refresh != null) refresh(this); }
        internal void SetDesktopState(bool hidden, int windowCount, bool blocked)
        {
            DesktopHidden = hidden; commands["toggle"].Text = hidden ? "恢复桌面便签" : "隐藏桌面便签";
            commands["toggle"].Enabled = windowCount > 0 && !blocked;
            commands["note"].Enabled = commands["todo"].Enabled = commands["settings"].Enabled = !blocked;
            Invalidate();
        }
        protected override void OnOpening(CancelEventArgs e)
        {
            RefreshState();
            BackColor = TrayMenuRenderer.Surface;
            if (IsHandleCreated)
            {
                using (Graphics graphics = CreateGraphics())
                {
                    float scale = graphics.DpiX / 96f;
                    if (Math.Abs(scale - UiScale) > 0.01f) ApplyScale(scale);
                }
            }
            base.OnOpening(e);
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (Graphics graphics = CreateGraphics()) ApplyScale(graphics.DpiX / 96f);
        }
        internal void ApplyScale(float scale)
        {
            if (sizing || commands == null) return;
            sizing = true;
            try
            {
                UiScale = Math.Max(1, Math.Min(4, scale)); int inset = Pixels(6), width = Pixels(184), total = inset * 2;
                SuspendLayout(); Padding = new Forms.Padding(0, inset, 0, inset);
                foreach (Forms.ToolStripItem item in Items)
                {
                    item.AutoSize = false; item.Margin = Forms.Padding.Empty; item.Padding = Forms.Padding.Empty;
                    item.Size = new Size(width, Pixels(item is Forms.ToolStripSeparator ? 11 : 36)); total += item.Height;
                }
                Size = new Size(width, total); ResumeLayout(true); UpdateShape();
            }
            finally { sizing = false; }
        }
        int Pixels(int value) { return (int)Math.Round(value * UiScale); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (Width > 0 && Height > 0) UpdateShape(); }
        void UpdateShape()
        {
            using (GraphicsPath path = TrayMenuRenderer.Round(new RectangleF(0, 0, Width, Height), 10 * Math.Max(1, UiScale)))
            { Region previous = Region; Region = new Region(path); if (previous != null) previous.Dispose(); }
        }
        protected override void Dispose(bool disposing)
        { base.Dispose(disposing); if (disposing) { if (headingFont != null) headingFont.Dispose(); if (regularFont != null) regularFont.Dispose(); } }
    }

    internal sealed class TrayMenuRenderer : Forms.ToolStripRenderer
    {
        internal static Color Ink { get { return Ui.IsDark ? Color.FromArgb(234, 236, 239) : Color.FromArgb(26, 28, 30); } }
        internal static Color Surface { get { return Ui.IsDark ? Color.FromArgb(35, 39, 47) : Color.White; } }
        static Color Bg { get { return Surface; } }
        static Color Green { get { return Ui.IsDark ? Color.FromArgb(76, 154, 255) : Color.FromArgb(0, 103, 192); } }
        static Color Muted { get { return Ui.IsDark ? Color.FromArgb(118, 126, 140) : Color.FromArgb(148, 155, 163); } }
        static Color Line { get { return Ui.IsDark ? Color.FromArgb(53, 59, 71) : Color.FromArgb(224, 228, 234); } }
        static Color NormalIcon { get { return Ui.IsDark ? Color.FromArgb(156, 163, 175) : Color.FromArgb(95, 102, 109); } }
        static Color HoverFill { get { return Ui.IsDark ? Color.FromArgb(47, 53, 65) : Color.FromArgb(240, 243, 247); } }
        static Color QuitHoverFill { get { return Ui.IsDark ? Color.FromArgb(66, 36, 38) : Color.FromArgb(252, 236, 235); } }
        static Color QuitInk { get { return Ui.IsDark ? Color.FromArgb(248, 113, 113) : Color.FromArgb(196, 43, 28); } }
        internal static GraphicsPath Round(RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)); GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path;
        }
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
        { e.Graphics.Clear(Bg); }
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            TrayMenu menu = (TrayMenu)e.ToolStrip; GraphicsState saved = e.Graphics.Save(); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Round(new RectangleF(.5f, .5f, menu.Width - 1, menu.Height - 1), 10 * menu.UiScale))
            using (Pen pen = new Pen(Line)) e.Graphics.DrawPath(pen, path); e.Graphics.Restore(saved);
        }
        protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e) { }
        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            TrayMenu menu = (TrayMenu)e.ToolStrip; float inset = 12 * menu.UiScale;
            float left = inset - e.Item.Bounds.Left, right = menu.Width - inset - e.Item.Bounds.Left;
            using (Pen pen = new Pen(Line)) e.Graphics.DrawLine(pen, left, e.Item.Height / 2f, right, e.Item.Height / 2f);
        }
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            TrayMenu menu = (TrayMenu)e.ToolStrip; float scale = menu.UiScale; GraphicsState saved = e.Graphics.Save(); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float margin = 6 * scale;
            if (e.Item.Selected && e.Item.Enabled)
                using (GraphicsPath path = Round(new RectangleF(margin - e.Item.Bounds.Left, 1, menu.Width - margin * 2, e.Item.Height - 2), 6 * scale))
                using (SolidBrush fill = new SolidBrush(e.Item.Name == "quit" ? QuitHoverFill : HoverFill)) e.Graphics.FillPath(fill, path);
            Color ink = !e.Item.Enabled ? Muted : e.Item.Name == "quit" && e.Item.Selected ? QuitInk : e.Item.Selected ? Green : NormalIcon;
            e.Graphics.TranslateTransform(14 * scale - e.Item.Bounds.Left, (e.Item.Height - 18 * scale) / 2f); e.Graphics.ScaleTransform(scale, scale);
            DrawGlyph(e.Graphics, e.Item.Name == "toggle" && menu.DesktopHidden ? "restore" : e.Item.Name, ink);
            e.Graphics.Restore(saved);
        }
        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            TrayMenu menu = (TrayMenu)e.ToolStrip;
            int leftOffset = (int)Math.Round(42 * menu.UiScale), rightPad = (int)Math.Round(12 * menu.UiScale);
            Color color = !e.Item.Enabled ? Muted : e.Item.Name == "quit" && e.Item.Selected ? QuitInk : Ink;
            Rectangle bounds = new Rectangle(leftOffset - e.Item.Bounds.Left, 0, Math.Max(1, menu.Width - leftOffset - rightPad), e.Item.Height);
            Forms.TextRenderer.DrawText(e.Graphics, e.Text, e.Item.Name == "open" ? menu.HeadingFont : menu.Font, bounds, color,
                Forms.TextFormatFlags.Left | Forms.TextFormatFlags.VerticalCenter | Forms.TextFormatFlags.SingleLine | Forms.TextFormatFlags.EndEllipsis | Forms.TextFormatFlags.NoPrefix);
        }
        static void DrawGlyph(Graphics g, string key, Color color)
        {
            using (Pen pen = new Pen(color, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (key == "open") { g.DrawRectangle(pen, 2, 3, 14, 12); g.DrawLine(pen, 2, 7, 16, 7); g.DrawLine(pen, 5, 5, 6, 5); }
                else if (key == "note") { g.DrawLines(pen, new[] { new PointF(11, 16), new PointF(3, 16), new PointF(3, 2), new PointF(12, 2), new PointF(15, 5), new PointF(15, 9) }); g.DrawLine(pen, 6, 6, 10, 6); g.DrawLine(pen, 6, 9, 10, 9); g.DrawLine(pen, 14, 11, 14, 17); g.DrawLine(pen, 11, 14, 17, 14); }
                else if (key == "todo") { using (GraphicsPath box = Round(new RectangleF(2, 2, 14, 14), 3)) g.DrawPath(pen, box); g.DrawLines(pen, new[] { new PointF(5, 9), new PointF(8, 12), new PointF(13, 6) }); }
                else if (key == "toggle" || key == "restore")
                {
                    g.DrawBezier(pen, 1, 9, 5, 2, 13, 2, 17, 9); g.DrawBezier(pen, 1, 9, 5, 16, 13, 16, 17, 9); g.DrawEllipse(pen, 7, 7, 4, 4);
                    if (key == "toggle") { using (Pen gap = new Pen(Bg, 3.4f)) g.DrawLine(gap, 2, 2, 16, 16); g.DrawLine(pen, 2, 2, 16, 16); }
                }
                else if (key == "settings")
                {
                    g.DrawEllipse(pen, 4, 4, 10, 10); g.DrawEllipse(pen, 7, 7, 4, 4);
                    for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(pen, 9 + (float)Math.Cos(a) * 5, 9 + (float)Math.Sin(a) * 5, 9 + (float)Math.Cos(a) * 7.5f, 9 + (float)Math.Sin(a) * 7.5f); }
                }
                else if (key == "quit") { g.DrawArc(pen, 3, 3, 12, 12, -50, 280); g.DrawLine(pen, 9, 1, 9, 9); }
            }
        }
    }
}
