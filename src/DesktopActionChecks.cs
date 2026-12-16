using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Qingjian
{
    internal static class DesktopActionChecks
    {
        sealed class NativeFixture : IShortcutNativeApi
        {
            internal readonly Dictionary<int, uint> Modifiers = new Dictionary<int, uint>();
            internal IntPtr Window;
            public bool Register(IntPtr window, int id, uint modifiers, uint key, out string error) { error = null; Window = window; Modifiers.Add(id, modifiers); return true; }
            public void Unregister(IntPtr window, int id) { Modifiers.Remove(id); }
        }
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Desktop actions: " + label); log.Add("PASS: " + label); }
        static void Flush(Window w) { w.UpdateLayout(); w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate { })); }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); var windows = new List<StickyWindow>();
            Store store = new Store(Path.Combine(artifacts, "desktop-actions-data")); store.Load(); Controller c = new Controller(store, new FixtureShortcutStartup()); c.Main = new MainWindow(c);
            c.Settings.Current.AutoBackup = false; c.Settings.Current.ReminderSound = false;
            FixtureShortcuts keys = new FixtureShortcuts(); c.InitializeShortcuts(keys);
            c.DesktopFactory = (owner, note) => { StickyWindow w = new StickyWindow(owner, note) { Opacity = 0, IsHitTestVisible = false, ShowActivated = false, PreserveOnClose = true }; windows.Add(w); return w; };
            ReminderWindow reminder = null;
            c.ReminderFactory = owner => reminder = new ReminderWindow(owner) { Opacity = 0, IsHitTestVisible = false, ShowActivated = false };
            try
            {
                Note folded = store.Add("note"), floating = store.Add("note"), expanded = store.Add("todo"); folded.Title = "贴边标签"; floating.Title = "浮动窗口"; expanded.Title = "保留草稿";
                folded.Pinned = false; floating.Pinned = false; floating.EdgeHide = false;
                foreach (Note n in new[] { folded, floating, expanded }) c.OpenSticky(n, false);
                StickyWindow a = c.DesktopWindow(folded), b = c.DesktopWindow(floating), d = c.DesktopWindow(expanded); Rect area = DesktopNative.WorkArea(a, null);
                a.Left = area.Left; a.Top = area.Top + 100; a.CaptureGeometry(); a.CollapseToEdge();
                b.Left = area.Left + 420; b.Top = area.Top + 150; b.Width = 310; b.Height = 240; b.CaptureGeometry();
                d.Left = area.Left; d.Top = area.Top + 220; d.CaptureGeometry(); c.Docking.Reflow(); Flush(d);
                EditorPanel editor = UiChecks.Find<EditorPanel>((FrameworkElement)d.Content).Single();
                TextBox draft = UiChecks.Find<TextBox>(editor).Single(x => object.Equals(x.ToolTip, "输入待办，按 Enter 添加")); draft.Text = "尚未添加的草稿";
                Rect[] bounds = { a.ExpandedBounds, b.ExpandedBounds, d.ExpandedBounds }; double[] storedX = { folded.X, floating.X, expanded.X };
                Check(a.IsCollapsed && !b.IsCollapsed && !d.IsCollapsed, "Fixture covers a collapsed edge tab, floating window and expanded docked note", log);
                keys.Fire(c.Settings.Current.ToggleShortcut); Flush(d);
                Check(c.DesktopHidden && !a.IsVisible && !b.IsVisible && !d.IsVisible && c.DesktopToggleLabel == "恢复桌面便签", "Global toggle hides all existing desktop windows and changes the tray action to restore", log);
                Check(new[] { folded, floating, expanded }.All(n => n.Floating) && !folded.Pinned && !floating.Pinned, "Temporary hiding preserves desktop membership and pin preferences", log);
                floating.ReminderAt = DateTime.Now.AddMinutes(-1); floating.Repeat = "daily"; c.CheckReminders();
                Check(floating.ReminderPending && reminder != null && reminder.IsVisible && !b.IsVisible, "The actual reminder controller still delivers due reminders while desktop notes are hidden", log);
                keys.Fire(c.Settings.Current.ToggleShortcut); Flush(d);
                Check(!c.DesktopHidden && a.IsVisible && b.IsVisible && d.IsVisible && a.IsCollapsed && !b.IsCollapsed && !d.IsCollapsed, "Restore returns each existing window to its prior collapsed or expanded state", log);
                Check(a.Topmost && !b.Topmost && d.Topmost && !folded.Pinned, "Restore retains expanded pin settings and the collapsed tab's topmost behavior", log);
                Check(a.ExpandedBounds == bounds[0] && b.ExpandedBounds == bounds[1] && d.ExpandedBounds == bounds[2] && folded.X == storedX[0] && floating.X == storedX[1] && expanded.X == storedX[2], "Show/hide round-trip preserves full geometry even for a note offset beside a label rail", log);
                Check(draft.Text == "尚未添加的草稿" && expanded.Todos.Count == 0, "A pending add-field draft survives hide and restore without being submitted", log);
                for (int i = 0; i < 3; i++) { c.ToggleDesktop(); c.ToggleDesktop(); }
                Check(a.IsCollapsed && a.ExpandedBounds == bounds[0] && d.ExpandedBounds == bounds[2], "Repeated visibility toggles do not accumulate position drift or expand edge tabs", log);
                c.HideDesktop(); int count = store.Data.Notes.Count; keys.Fire(c.Settings.Current.NoteShortcut); Note created = store.Data.Notes[0];
                Check(store.Data.Notes.Count == count + 1 && created.Kind == "note" && c.DesktopWindow(created).IsVisible && !a.IsVisible && !d.IsVisible && c.DesktopHidden, "Creating a note by shortcut while hidden shows only the new note", log);
                keys.Fire(c.Settings.Current.TodoShortcut); Note checklist = store.Data.Notes[0];
                Check(checklist.Kind == "todo" && checklist.Floating && c.DesktopWindow(checklist).IsVisible, "The todo shortcut creates a separate editable desktop checklist", log);
                c.OpenSticky(expanded, false);
                Check(d.IsVisible && !a.IsVisible && !b.IsVisible && c.DesktopHidden, "Explicitly reopening one hidden note does not reveal the remaining hidden notes", log);
                c.CloseSticky(floating, true); folded.Deleted = true; c.CloseSticky(folded, true); c.RestoreDesktop();
                Check(!c.DesktopHidden && !floating.Floating && c.DesktopWindow(folded) == null && c.DesktopWindow(floating) == null && d.IsVisible, "Closed or deleted hidden notes are not recreated by restore", log);
                int before = store.Data.Notes.Count; c.Main.IsEnabled = false; keys.Fire(c.Settings.Current.NoteShortcut); keys.Fire(c.Settings.Current.ToggleShortcut); c.Main.IsEnabled = true;
                Check(store.Data.Notes.Count == before && !c.DesktopHidden, "Shortcuts do not create or hide windows while their owner is disabled by a modal dialog", log);
                c.HideDesktop(); store.Save(); Store saved = new Store(store.DirectoryPath); saved.Load();
                Check(saved.Data.Notes.Single(n => n.Id == expanded.Id).Floating && saved.Data.Notes.Single(n => n.Id == expanded.Id).Width == expanded.Width, "Quitting while temporarily hidden can still restore desktop membership and full dimensions on the next launch", log);
                foreach (StickyWindow w in windows.ToList()) if (c.DesktopWindow(w.DockNote) != null) c.CloseSticky(w.DockNote, true);
                c.ToggleDesktop(); Check(!c.DesktopHidden && c.DesktopWindowCount == 0, "Toggling with no desktop notes does not create phantom visibility state", log);

                NativeFixture native = new NativeFixture(); WindowsShortcutBackend backend = new WindowsShortcutBackend(native);
                using (ShortcutService service = new ShortcutService(backend))
                {
                    AppSettings config = new AppSettings(); service.Apply(config, delegate { }); int invoked = 0; service.Invoked += action => invoked++;
                    Check(native.Window != IntPtr.Zero && native.Modifiers.Count == 3 && native.Modifiers.Values.All(x => (x & 0x4000) != 0), "The native message-only receiver requests no-repeat for every registered chord", log);
                    int id = native.Modifiers.Keys.First(); DesktopNative.SendMessage(native.Window, 0x0312, new IntPtr(id), new IntPtr(0x004E0007));
                    Check(invoked == 1, "WM_HOTKEY delivered to the real HWND reaches the shortcut dispatcher without synthetic keyboard input", log);
                    DesktopNative.SendMessage(native.Window, 0x0312, new IntPtr(1), IntPtr.Zero);
                    Check(invoked == 1, "Unknown native hotkey IDs are ignored", log);
                    config.HotkeysEnabled = false; service.Apply(config, delegate { }); DesktopNative.SendMessage(native.Window, 0x0312, new IntPtr(id), IntPtr.Zero);
                    Check(native.Modifiers.Count == 0 && invoked == 1, "Disabling shortcuts unregisters native IDs and ignores pending messages", log);
                }
                Check(native.Modifiers.Count == 0, "Disposing the native receiver leaves no owned hotkey registrations", log);
                return string.Join("\r\n", log);
            }
            finally { c.Exiting = true; foreach (StickyWindow w in windows) if (c.DesktopWindow(w.DockNote) != null) w.Close(); if (reminder != null) reminder.Close(); c.Main.Close(); c.Dispose(); }
        }
    }
}
