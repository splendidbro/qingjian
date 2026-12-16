using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Qingjian
{
    public sealed partial class Controller
    {
        readonly HashSet<string> hiddenDesktop = new HashSet<string>();
        internal Func<Controller, Note, StickyWindow> DesktopFactory;
        internal Func<Controller, ReminderWindow> ReminderFactory;
        public bool DesktopHidden { get { return hiddenDesktop.Count > 0 || combinationHidden; } }
        public int DesktopWindowCount { get { return sticky.Count + (combination == null ? 0 : 1); } }
        public string DesktopToggleLabel { get { return DesktopHidden ? "恢复桌面便签" : "隐藏桌面便签"; } }
        public event Action DesktopVisibilityChanged;
        public ShortcutService Shortcuts { get; private set; }
        public bool ShortcutError { get; private set; }
        public string ShortcutStatus { get; private set; }
        public event Action ShortcutStatusChanged;
        internal void InitializeShortcuts(IShortcutBackend backend = null)
        {
            if (Shortcuts != null) return;
            try
            {
                Shortcuts = new ShortcutService(backend ?? new WindowsShortcutBackend()); Shortcuts.Invoked += ExecuteShortcut;
                Shortcuts.Apply(Settings.Current, delegate { }); RefreshShortcutStatus();
            }
            catch (Exception ex) { ShortcutError = true; ShortcutStatus = "全局快捷键未启用：" + ex.Message; NotifyShortcutStatus(); }
        }
        void RefreshShortcutStatus()
        {
            ShortcutError = false;
            ShortcutStatus = !Settings.Current.HotkeysEnabled ? "全局快捷键已关闭" : Shortcuts.ActiveCount == 0 ? "尚未分配组合键" : "全局快捷键已启用 · " + Shortcuts.ActiveCount + " 项";
            NotifyShortcutStatus();
        }
        void NotifyShortcutStatus() { Action handler = ShortcutStatusChanged; if (handler != null) handler(); }
        bool QuickActionBlocked()
        { return Exiting || quitting || Main != null && !Main.IsEnabled || combination != null && combination.IsVisible && !combination.IsEnabled || sticky.Values.Any(x => x.IsVisible && !x.IsEnabled); }
        internal void ExecuteShortcut(string action)
        { if (QuickActionBlocked()) return; if (action == "note" || action == "todo") CreateDesktopNote(action); else if (action == "toggle") ToggleDesktop(); }
        public void CreateDesktopNote(string kind)
        {
            if (QuickActionBlocked() || kind != "note" && kind != "todo") return;
            Note note = Store.Add(kind); OpenSticky(note); sticky[note.Id].FocusContent();
        }
        public void ToggleDesktop()
        {
            if (QuickActionBlocked()) return;
            if (DesktopHidden) RestoreDesktop(); else HideDesktop();
        }
        internal void HideDesktop()
        {
            if (QuickActionBlocked()) return;
            if (combination != null && combination.IsVisible) { combination.PrepareHide(); combination.CaptureGeometry(); combinationHidden = true; combination.Hide(); }
            Docking.Batch(delegate
            {
                foreach (var pair in sticky.Where(x => x.Value.IsVisible).ToList())
                { pair.Value.PrepareTemporaryHide(); pair.Value.CaptureGeometry(); hiddenDesktop.Add(pair.Key); pair.Value.Hide(); }
            });
            NotifyDesktopVisibility();
        }
        internal void RestoreDesktop()
        {
            if (QuickActionBlocked()) return;
            if (combination != null && combinationHidden) { combination.Show(); combinationHidden = false; }
            Docking.Batch(delegate
            {
                foreach (string id in hiddenDesktop.ToList())
                {
                    StickyWindow window;
                    if (sticky.TryGetValue(id, out window) && !window.DockNote.Deleted && window.DockNote.Floating) window.RestoreTemporaryVisibility();
                    hiddenDesktop.Remove(id);
                }
            });
            NotifyDesktopVisibility();
        }
        void NotifyDesktopVisibility() { UpdateDesktopMenu(); Action handler = DesktopVisibilityChanged; if (handler != null) handler(); }
        void UpdateDesktopMenu()
        { if (trayMenu != null) trayMenu.RefreshState(); }
        internal StickyWindow DesktopWindow(Note note) { StickyWindow value; return sticky.TryGetValue(note.Id, out value) ? value : null; }
    }
    public sealed partial class StickyWindow
    {
        internal void FocusContent() { if (IsHitTestVisible) editor.FocusContent(); }
        internal void PrepareTemporaryHide()
        {
            appearancePopup.Close(); noteMenu.IsOpen = false; editor.CloseFloatingEditors();
            if (moving) { CancelDockDrag(); dragBar.ReleaseMouseCapture(); }
            if (tabPressed) { EndTabReorder(true); strip.ReleaseMouseCapture(); }
            FinishTitle(); ResetDwell();
        }
        internal void RestoreTemporaryVisibility()
        { Show(); Topmost = collapsed || note.Pinned; ResetDwell(); holdUntil = clock.Elapsed.TotalMilliseconds + 500; }
    }
    public sealed partial class EditorPanel
    {
        internal void FocusContent() { if (note == null) return; if (note.Kind == "todo") add.Focus(); else { body.Focus(); body.CaretIndex = body.Text.Length; } }
        internal void CloseFloatingEditors() { appearancePopup.Close(); ClosePasteMenu(); foreach (var row in rowViews.Values) if (row.Grip.ContextMenu != null) row.Grip.ContextMenu.IsOpen = false; }
    }
}
