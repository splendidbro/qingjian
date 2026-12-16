using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Qingjian
{
    // Fixtures never register real global keys or alter the user's startup registration.
    internal sealed class FixtureShortcuts : IShortcutBackend
    {
        internal readonly Dictionary<int, ShortcutChord> Active = new Dictionary<int, ShortcutChord>();
        internal string Blocked;
        public event Action<int> Pressed;
        public bool Register(int id, ShortcutChord chord, out string error)
        { error = null; if (chord.Text == Blocked || Active.Values.Any(x => x.Text == chord.Text)) { error = "fixture conflict"; return false; } Active.Add(id, chord); return true; }
        public void Unregister(int id) { Active.Remove(id); }
        internal void Fire(string chord) { int id = Active.Single(x => x.Value.Text == chord).Key; Action<int> handler = Pressed; if (handler != null) handler(id); }
        public void Dispose() { Active.Clear(); }
    }
    internal sealed class FixtureShortcutStartup : IStartupRegistration
    { public string Read(string name) { return null; } public void Write(string name, string command) { } }
    internal static class ShortcutUiChecks
    {
        static void Check(bool ok, string label, List<string> log) { if (!ok) throw new Exception("Shortcut UI: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement view) { view.Measure(new Size(660, 690)); view.Arrange(new Rect(0, 0, 660, 690)); view.UpdateLayout(); }
        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>(); Store store = new Store(Path.Combine(artifacts, "shortcut-settings-data")); store.Load(); store.Add("note");
            Controller c = new Controller(store, new FixtureShortcutStartup()); c.Settings.Current.AutoBackup = false;
            FixtureShortcuts backend = new FixtureShortcuts(); c.InitializeShortcuts(backend); c.Main = new MainWindow(c);
            SettingsWindow settings = new SettingsWindow(c);
            try
            {
                FrameworkElement root = (FrameworkElement)settings.Content; Layout(root); ShortcutSettingsPanel panel = UiChecks.Find<ShortcutSettingsPanel>(root).Single();
                TextBox note = Tagged<TextBox>(root, "shortcut-note"), todo = Tagged<TextBox>(root, "shortcut-todo"); CheckBox enabled = Tagged<CheckBox>(root, "hotkeys-enabled");
                Button save = UiChecks.Find<Button>(root).Single(x => object.Equals(x.Content, "保存设置"));
                Check(backend.Active.Count == 3 && note.Text == "Ctrl+Alt+Shift+N" && Tagged<TextBlock>(root, "shortcut-status").Text.Contains("3 项"), "Settings show the saved default chords and actual registration status", log);
                panel.Record(note, Key.Q, ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift);
                Check(note.Text == "Ctrl+Alt+Shift+Q" && c.Settings.Current.NoteShortcut.EndsWith("+N"), "Key recording edits a draft without prematurely changing active shortcuts", log);
                panel.Record(note, Key.F12, ModifierKeys.Control | ModifierKeys.Alt);
                Check(note.Text.EndsWith("+Q") && Tagged<TextBlock>(root, "shortcut-feedback").Text.Contains("不支持"), "Unsupported captured keys show inline feedback and preserve the previous draft", log);
                Tagged<CheckBox>(root, "shortcut-manual").IsChecked = true;
                Check(!note.IsReadOnly && !todo.IsReadOnly, "Manual-entry mode permits typing or pasting a chord intercepted by another app", log);
                note.Text = "Ctrl+Alt+F12"; Click(save);
                Check(c.Settings.Current.NoteShortcut.EndsWith("+N") && backend.Active.Count == 3, "Invalid manually-entered shortcuts are rejected without altering active bindings", log);
                note.Text = "Ctrl+Alt+Shift+Q"; Tagged<CheckBox>(root, "shortcut-manual").IsChecked = false;
                todo.Text = note.Text; Click(save);
                Check(c.Settings.Current.NoteShortcut.EndsWith("+N") && backend.Active.Count == 3 && UiChecks.Find<TextBlock>(root).Any(x => x.Text.Contains("不能使用相同")), "Duplicate UI bindings fail before changing settings or registrations", log);
                todo.Clear(); Click(save);
                Check(c.Settings.Current.NoteShortcut.EndsWith("+Q") && c.Settings.Current.TodoShortcut == "" && backend.Active.Count == 2, "Saving a cleared individual binding disables only that action", log);
                backend.Blocked = "Ctrl+Alt+Shift+D"; note.Text = backend.Blocked; Tagged<CheckBox>(root, "sound").IsChecked = false; Click(save);
                Check(c.Settings.Current.NoteShortcut.EndsWith("+Q") && c.Settings.Current.ReminderSound && backend.Active.Count == 2 && UiChecks.Find<TextBlock>(root).Any(x => x.Text.Contains("可能已被其他程序占用")), "An OS registration conflict reports the chord and preserves all other settings", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "desktop-v011-shortcut-conflict.png"));
                backend.Blocked = null; Click(save);
                Check(c.Settings.Current.NoteShortcut.EndsWith("+D") && !c.Settings.Current.ReminderSound, "Resolving a conflict commits the new chord and other settings together", log);
                int count = store.Data.Notes.Count;
                note.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, note) { RoutedEvent = UIElement.GotKeyboardFocusEvent });
                backend.Fire(c.Settings.Current.ToggleShortcut);
                Check(note.Text == c.Settings.Current.ToggleShortcut && store.Data.Notes.Count == count && !c.DesktopHidden, "Recording an already-owned global chord fills the field instead of invoking its action", log);
                note.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, note, null) { RoutedEvent = UIElement.LostKeyboardFocusEvent });
                Check(c.Shortcuts.Capture == null, "Leaving the recorder releases capture mode", log);
                enabled.IsChecked = false; Click(save);
                Check(!note.IsEnabled && backend.Active.Count == 0 && !c.Settings.Current.HotkeysEnabled, "Master switch disables recorders and releases all global keys on save", log);
                Click(Tagged<Button>(root, "shortcut-reset")); Click(save); Layout(root);
                Check(backend.Active.Count == 3 && c.Settings.Current.NoteShortcut.EndsWith("+N"), "Reset-default controls restore distinct keys when saved", log);
                SettingsStore reloaded = new SettingsStore(store.DirectoryPath); reloaded.Load();
                Check(reloaded.Current.HotkeysEnabled && reloaded.Current.NoteShortcut == c.Settings.Current.NoteShortcut, "Changes from real settings controls survive restart", log);
                Program.Render(root, 660, 690, Path.Combine(artifacts, "desktop-v011-shortcuts.png"));
                ScrollViewer scroll = UiChecks.Find<ScrollViewer>(root).First(x => x.Content is StackPanel && ((StackPanel)x.Content).Children.Contains(panel));
                scroll.ScrollToBottom(); Layout(root); Program.Render(root, 660, 690, Path.Combine(artifacts, "desktop-v011-shortcuts-bottom.png"));
                note.Text = "Ctrl+Alt+Shift+Z"; settings.Close();
                Check(c.Settings.Current.NoteShortcut.EndsWith("+N") && c.Shortcuts.Capture == null, "Closing settings discards unsaved chord drafts and clears capture", log);
                c.Exiting = true; c.Main.Close(); c.Dispose(); backend = new FixtureShortcuts { Blocked = "Ctrl+Alt+Shift+T" }; c = new Controller(store, new FixtureShortcutStartup()); c.InitializeShortcuts(backend);
                Check(c.ShortcutError && backend.Active.Count == 0 && c.ShortcutStatus.Contains("+T"), "Startup conflict leaves the application usable and exposes a clear inactive status", log);
                return string.Join("\r\n", log);
            }
            finally { settings.Close(); c.Exiting = true; c.Dispose(); }
        }
    }
}
