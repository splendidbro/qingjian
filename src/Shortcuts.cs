using System;
using System.Collections.Generic;
using System.Linq;

namespace Qingjian
{
    public sealed class ShortcutChord
    {
        public readonly uint Modifiers, Key;
        public readonly string Text;
        ShortcutChord(uint modifiers, uint key, string text) { Modifiers = modifiers; Key = key; Text = text; }
        public static ShortcutChord Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string[] parts = value.Trim().ToUpperInvariant().Split('+'); uint modifiers = 0, key = 0; string name = null;
            foreach (string raw in parts)
            {
                string part = raw.Trim(); uint bit = part == "CTRL" ? 2U : part == "ALT" ? 1U : part == "SHIFT" ? 4U : 0U;
                if (bit != 0) { if ((modifiers & bit) != 0) throw Invalid(); modifiers |= bit; continue; }
                if (name != null) throw Invalid();
                int f;
                if (part.Length == 1 && (part[0] >= 'A' && part[0] <= 'Z' || part[0] >= '0' && part[0] <= '9')) key = part[0];
                else if (part.StartsWith("F") && int.TryParse(part.Substring(1), out f) && f >= 1 && f <= 11) key = (uint)(0x70 + f - 1);
                else throw Invalid();
                name = key >= 0x70 && key <= 0x7A ? "F" + (key - 0x70 + 1) : part;
            }
            if (name == null || modifiers != 3 && modifiers != 5 && modifiers != 6 && modifiers != 7) throw Invalid();
            string text = ((modifiers & 2) != 0 ? "Ctrl+" : "") + ((modifiers & 1) != 0 ? "Alt+" : "") + ((modifiers & 4) != 0 ? "Shift+" : "") + name;
            return new ShortcutChord(modifiers, key, text);
        }
        static ArgumentException Invalid() { return new ArgumentException("快捷键请使用 Ctrl、Alt、Shift 中至少两个，加字母、数字或 F1–F11；不支持 Windows 键及 F12。"); }
        public static string Normalize(string value) { ShortcutChord chord = Parse(value); return chord == null ? "" : chord.Text; }
        public static Dictionary<string, ShortcutChord> Bindings(AppSettings settings)
        {
            var result = new Dictionary<string, ShortcutChord>(); if (!settings.HotkeysEnabled) return result;
            string[] actions = { "note", "todo", "toggle" }, values = { settings.NoteShortcut, settings.TodoShortcut, settings.ToggleShortcut };
            for (int i = 0; i < values.Length; i++) { ShortcutChord chord = Parse(values[i]); if (chord != null) result.Add(actions[i], chord); }
            if (result.Values.Select(x => x.Text).Distinct().Count() != result.Count) throw new ArgumentException("不同操作不能使用相同的全局快捷键，请修改或清除重复项。");
            return result;
        }
        public static string ActionName(string action) { return action == "note" ? "新建桌面便签" : action == "todo" ? "新建桌面待办" : "隐藏／恢复桌面便签"; }
    }
    public interface IShortcutBackend : IDisposable
    {
        event Action<int> Pressed;
        bool Register(int id, ShortcutChord chord, out string error);
        void Unregister(int id);
    }
    public sealed class ShortcutService : IDisposable
    {
        sealed class Binding { public int Id; public string Action; public ShortcutChord Chord; }
        readonly IShortcutBackend backend;
        Dictionary<int, Binding> active = new Dictionary<int, Binding>();
        int nextId = 0x4100;
        bool updating, disposed;
        public Action<ShortcutChord> Capture;
        public event Action<string> Invoked;
        public int ActiveCount { get { return active.Count; } }
        public ShortcutService(IShortcutBackend registration) { backend = registration; backend.Pressed += Dispatch; }
        void Dispatch(int id)
        {
            Binding binding; if (disposed || updating || !active.TryGetValue(id, out binding)) return;
            if (Capture != null) Capture(binding.Chord); else { Action<string> handler = Invoked; if (handler != null) handler(binding.Action); }
        }
        // Reserve replacements first. A conflict or failed disk write leaves the old bindings intact.
        public void Apply(AppSettings settings, Action persist)
        {
            if (disposed) throw new ObjectDisposedException("ShortcutService");
            settings.Validate(); var desired = ShortcutChord.Bindings(settings); var pending = new Dictionary<int, Binding>(); var added = new List<int>(); updating = true;
            try
            {
                foreach (var item in desired)
                {
                    Binding old = active.Values.FirstOrDefault(x => x.Chord.Text == item.Value.Text); int id;
                    if (old != null) id = old.Id;
                    else
                    {
                        id = Allocate(); string error;
                        if (!backend.Register(id, item.Value, out error)) throw new InvalidOperationException(ShortcutChord.ActionName(item.Key) + "：" + item.Value.Text + " 注册失败（可能已被其他程序占用）。" + (string.IsNullOrEmpty(error) ? "" : "\n" + error) + "\n请换一个组合键，或清除该项。原设置保持不变。");
                        added.Add(id);
                    }
                    pending.Add(id, new Binding { Id = id, Action = item.Key, Chord = item.Value });
                }
                persist();
                var previous = active; active = pending;
                foreach (int id in previous.Keys.Where(x => !pending.ContainsKey(x))) backend.Unregister(id);
            }
            catch { foreach (int id in added) backend.Unregister(id); throw; }
            finally { updating = false; }
        }
        int Allocate()
        { for (int i = 0; i < 0x7E00; i++) { int id = nextId++; if (nextId > 0xBFFF) nextId = 0x4100; if (!active.ContainsKey(id)) return id; } throw new InvalidOperationException("快捷键标识已耗尽，请重新启动轻笺。"); }
        public void Dispose()
        { if (disposed) return; disposed = true; Capture = null; backend.Pressed -= Dispatch; foreach (int id in active.Keys) backend.Unregister(id); active.Clear(); backend.Dispose(); }
    }
}
