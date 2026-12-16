using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Qingjian
{
    internal static class TrayMenuChecks
    {
        static void Check(bool value, string label, List<string> log) { if (!value) throw new Exception("Tray menu: " + label); log.Add("PASS: " + label); }
        static void Render(TrayMenu menu, string path)
        {
            // Render the actual control without showing a popup or changing the foreground app.
            IntPtr handle = menu.Handle; menu.PerformLayout();
            using (Bitmap capture = new Bitmap(menu.Width, menu.Height))
            using (Bitmap image = new Bitmap(menu.Width + 32, menu.Height + 32))
            using (Graphics g = Graphics.FromImage(image))
            {
                menu.DrawToBitmap(capture, new Rectangle(0, 0, menu.Width, menu.Height));
                g.Clear(Color.FromArgb(237, 241, 232)); g.TranslateTransform(16, 16);
                using (GraphicsPath shape = TrayMenuRenderer.Round(new RectangleF(0, 0, menu.Width, menu.Height), 10 * menu.UiScale))
                { g.SetClip(shape); g.DrawImageUnscaled(capture, 0, 0); }
                image.Save(path, ImageFormat.Png);
            }
        }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(), invoked = new List<string>();
            using (TrayMenu menu = new TrayMenu(invoked.Add, m => m.SetDesktopState(false, 2, false)))
            {
                foreach (string key in new[] { "open", "note", "todo", "toggle", "settings", "quit" }) menu.Command(key).PerformClick();
                Check(invoked.SequenceEqual(new[] { "open", "note", "todo", "toggle", "settings", "quit" }), "Every restyled tray command dispatches exactly once to its original action", log);
                menu.SetDesktopState(false, 0, false); int before = invoked.Count; menu.Command("toggle").PerformClick();
                Check(!menu.Command("toggle").Enabled && invoked.Count == before, "No desktop windows leaves hide disabled and prevents its callback", log);
                Render(menu, Path.Combine(artifacts, "tray-v0131-empty.png"));
                menu.SetDesktopState(false, 2, false); menu.Command("note").Select();
                Render(menu, Path.Combine(artifacts, "tray-v0131-menu.png"));
                menu.SetDesktopState(true, 2, false); menu.Command("toggle").Select();
                Check(menu.Command("toggle").Text == "恢复桌面便签" && menu.Command("toggle").Enabled, "Restoring hidden desktop notes is correctly labelled and available", log);
                Render(menu, Path.Combine(artifacts, "tray-v0131-restore.png"));
                menu.SetDesktopState(false, 2, true); before = invoked.Count;
                menu.Command("note").PerformClick(); menu.Command("todo").PerformClick(); menu.Command("settings").PerformClick(); menu.Command("toggle").PerformClick();
                Check(invoked.Count == before && menu.Command("open").Enabled && menu.Command("quit").Enabled, "Modal state blocks creation settings and desktop toggles without removing open or exit", log);
                Check(menu.AutoClose && menu.Region != null && !menu.Region.IsVisible(0, 0) && menu.Region.IsVisible(menu.Width / 2, menu.Height / 2), "Menu retains native automatic dismissal and applies a real rounded window region", log);
                int regularWidth = menu.Width, regularRow = menu.Command("note").Height; menu.ApplyScale(menu.UiScale * 1.5f); menu.PerformLayout();
                Check(menu.Width >= regularWidth * 1.45 && menu.Command("note").Height >= regularRow * 1.45, "Menu hit targets and bounds scale together for larger system DPI", log);
                Check(!menu.Visible, "Rendering and menu-state checks never show a popup over the user's desktop", log);
            }

            Store store = new Store(Path.Combine(artifacts, "tray-menu-data")); store.Load(); Controller c = new Controller(store, new FixtureShortcutStartup());
            c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            List<StickyWindow> windows = new List<StickyWindow>();
            c.Main = new MainWindow(c) { Opacity = 0, ShowActivated = false, IsHitTestVisible = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
            c.DesktopFactory = delegate(Controller owner, Note note) { StickyWindow window = new StickyWindow(owner, note) { Opacity = 0, IsHitTestVisible = false, ShowActivated = false, PreserveOnClose = true }; windows.Add(window); return window; };
            TrayMenu owned = c.CreateTrayMenu();
            try
            {
                owned.Command("note").PerformClick(); owned.Command("todo").PerformClick();
                Check(store.Data.Notes.Count == 2 && store.Data.Notes.Any(n => n.Kind == "todo") && store.Data.Notes.All(n => n.Floating) && !c.Main.IsVisible, "Controller tray actions create both desktop note types while the main window stays minimized and hidden", log);
                owned.Command("toggle").PerformClick();
                Check(c.DesktopHidden && windows.All(w => !w.IsVisible) && owned.Command("toggle").Text == "恢复桌面便签", "Tray hide uses the real controller and updates its label immediately", log);
                owned.Command("toggle").PerformClick();
                Check(!c.DesktopHidden && windows.All(w => w.IsVisible) && owned.Command("toggle").Text == "隐藏桌面便签", "Tray restore returns the existing windows without creating duplicate notes", log);
                c.Main.IsEnabled = false; owned.RefreshState(); int count = store.Data.Notes.Count; owned.Command("note").PerformClick();
                Check(!owned.Command("note").Enabled && store.Data.Notes.Count == count, "Opening the tray during an owner-modal operation refreshes actual controller availability", log);
                c.Main.IsEnabled = true; owned.RefreshState();
            }
            finally { c.Exiting = true; foreach (StickyWindow window in windows) window.Close(); c.Main.Close(); c.Dispose(); }
            Check(owned.IsDisposed, "Controller shutdown disposes the tray menu and its drawing resources", log);
            return string.Join("\r\n", log);
        }
    }
}
