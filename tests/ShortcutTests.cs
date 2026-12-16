using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Qingjian;

public static class ShortcutTests
{
    sealed class FakeBackend : IShortcutBackend
    {
        public readonly Dictionary<int, string> Active = new Dictionary<int, string>();
        public string Blocked;
        public bool Disposed;
        public bool FireDuringRegister;
        public event Action<int> Pressed;
        public bool Register(int id, ShortcutChord chord, out string error)
        { error = null; if (chord.Text == Blocked || Active.ContainsValue(chord.Text)) { error = "fixture conflict"; return false; } Active.Add(id, chord.Text); if (FireDuringRegister) Fire(id); return true; }
        public void Unregister(int id) { Active.Remove(id); }
        public void Fire(int id) { Action<int> h = Pressed; if (h != null) h(id); }
        public int Id(string chord) { return Active.Single(x => x.Value == chord).Key; }
        public void Dispose() { Active.Clear(); Disposed = true; }
    }
    static int checks;
    static void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
    static bool Reject(Action action) { try { action(); return false; } catch { return true; } }
    public static int Run(string root)
    {
        checks = 0;
        Check(ShortcutChord.Normalize(" shift + alt + ctrl + n ") == "Ctrl+Alt+Shift+N" && ShortcutChord.Normalize("Ctrl+Alt+F01") == "Ctrl+Alt+F1", "Shortcut parsing canonicalizes modifier order, casing and function keys");
        Check(ShortcutChord.Parse("Ctrl+Shift+9").Key == 0x39 && ShortcutChord.Parse("Ctrl+Alt+F11").Key == 0x7A && ShortcutChord.Parse("") == null, "Shortcut parsing maps letter, number and function-key codes and accepts disabled entries");
        Check(new[] { "N", "Ctrl+N", "Shift+F1", "Win+Ctrl+N", "Ctrl+Alt+F12", "Ctrl+Ctrl+N", "Ctrl+Alt+N+T" }.All(x => Reject(() => ShortcutChord.Parse(x))), "Unsafe, unsupported and malformed combinations are rejected before registration");
        AppSettings settings = new AppSettings { AutoBackup = false }; settings.Validate();
        Check(ShortcutChord.Bindings(settings).Count == 3 && settings.NoteShortcut == "Ctrl+Alt+Shift+N", "New settings provide distinct default shortcuts for all three actions");
        AppSettings duplicate = settings.Copy(); duplicate.TodoShortcut = duplicate.NoteShortcut;
        Check(Reject(() => duplicate.Validate()), "Duplicate enabled shortcuts fail settings validation");
        string folder = Path.Combine(root, "shortcuts"); Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{\"Version\":1}"); SettingsStore prefs = new SettingsStore(folder); prefs.Load();
        Check(prefs.Current.HotkeysEnabled && prefs.Current.NoteShortcut == settings.NoteShortcut, "Older settings receive complete shortcut defaults during deserialization");
        AppSettings saved = prefs.Current.Copy(); saved.NoteShortcut = ""; saved.HotkeysEnabled = false; prefs.Save(saved); prefs.Load();
        Check(!prefs.Current.HotkeysEnabled && prefs.Current.NoteShortcut == "", "Master disable and individually cleared bindings survive restart");
        FakeBackend backend = new FakeBackend(); ShortcutService service = new ShortcutService(backend); List<string> fired = new List<string>(); service.Invoked += fired.Add;
        bool persisted = false; service.Apply(settings, () => persisted = true);
        Check(persisted && backend.Active.Count == 3 && service.ActiveCount == 3, "Initial registration commits all desired bindings and settings together");
        backend.Fire(backend.Id(settings.NoteShortcut)); backend.Fire(backend.Id(settings.TodoShortcut)); backend.Fire(backend.Id(settings.ToggleShortcut));
        Check(fired.SequenceEqual(new[] { "note", "todo", "toggle" }), "Registered IDs dispatch exactly their intended action");
        string captured = null; service.Capture = chord => captured = chord.Text; int before = fired.Count; backend.Fire(backend.Id(settings.NoteShortcut));
        Check(captured == settings.NoteShortcut && fired.Count == before, "Recording an already-registered shortcut captures its chord without running the action"); service.Capture = null;
        int oldId = backend.Id(settings.NoteShortcut); AppSettings swap = settings.Copy(); swap.NoteShortcut = settings.TodoShortcut; swap.TodoShortcut = settings.NoteShortcut; service.Apply(swap, delegate { }); backend.Fire(oldId);
        Check(backend.Active.Count == 3 && fired.Last() == "todo", "Swapping two actions reuses owned registrations without conflicting with itself");
        var stable = backend.Active.ToDictionary(x => x.Key, x => x.Value); AppSettings changed = swap.Copy(); changed.NoteShortcut = "Ctrl+Alt+Shift+A"; changed.TodoShortcut = "Ctrl+Alt+Shift+B"; backend.Blocked = changed.TodoShortcut; persisted = false;
        Check(Reject(() => service.Apply(changed, () => persisted = true)) && !persisted && backend.Active.Count == 3 && stable.All(x => backend.Active.ContainsKey(x.Key) && backend.Active[x.Key] == x.Value), "A partial replacement conflict releases provisional keys and retains the entire old configuration");
        backend.Fire(oldId); Check(fired.Last() == "todo", "Old shortcut actions still work after a failed replacement"); backend.Blocked = null;
        Check(Reject(() => service.Apply(changed, delegate { throw new IOException("fixture write failure"); })) && backend.Active.Count == 3 && stable.All(x => backend.Active.ContainsKey(x.Key)), "A disk-save failure releases new bindings and preserves existing registrations");
        before = fired.Count; backend.FireDuringRegister = true; service.Apply(changed, delegate { }); backend.FireDuringRegister = false;
        Check(fired.Count == before && backend.Active.Count == 3 && !backend.Active.ContainsKey(oldId), "Queued hotkeys are suppressed during updates and obsolete registrations are released after commit");
        backend.Fire(oldId); Check(fired.Count == before, "Messages for retired registration IDs cannot trigger new actions");
        AppSettings partial = changed.Copy(); partial.NoteShortcut = ""; service.Apply(partial, delegate { });
        Check(backend.Active.Count == 2 && !backend.Active.ContainsValue(changed.NoteShortcut), "Clearing one shortcut releases only that action");
        partial.HotkeysEnabled = false; service.Apply(partial, delegate { });
        Check(backend.Active.Count == 0 && service.ActiveCount == 0, "Master disable releases all registered global shortcuts");
        service.Apply(settings, delegate { }); service.Dispose(); service.Dispose(); backend.Fire(oldId);
        Check(backend.Disposed && backend.Active.Count == 0 && fired.Count == before, "Shutdown releases all registrations and ignores later input safely");
        return checks;
    }
}
