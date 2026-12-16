using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class AppearanceTests
{
    static int count;
    static void Check(bool value, string label) { if (!value) throw new Exception("FAIL: " + label); count++; Console.WriteLine("PASS: " + label); }
    public static int Run(string root)
    {
        count = 0; string hex;
        Check(AppearanceColors.TryHex(" abcDEF ", out hex) && hex == "#ABCDEF", "Custom hex input normalizes case and an optional hash");
        Check(!AppearanceColors.TryHex("#123", out hex) && !AppearanceColors.TryHex("#GG0000", out hex) && !AppearanceColors.TryHex("#FF000000", out hex), "Incomplete, non-hex and alpha-bearing colors cannot replace a note color");
        Check(AppearanceColors.Normalize(null) == "cream" && AppearanceColors.Normalize("sage") == "sage", "Legacy named colors and invalid-color fallback stay compatible");
        Check(AppearanceColors.LightText("#666A6D") && AppearanceColors.LightText("#252B32") && !AppearanceColors.LightText("#FBF1D5"), "Gray and dark themes choose white text; light paper chooses dark text");
        bool contrast = true;
        for (int i = 0; i < 256; i++) { string c = string.Format("#{0:X2}{0:X2}{0:X2}", i); double l = AppearanceColors.Luminance(c); double ratio = AppearanceColors.LightText(c) ? 1.05 / (l + .05) : (l + .05) / .05; if (ratio < 4.5) contrast = false; }
        Check(contrast, "Automatic primary text maintains at least 4.5 contrast across all opaque grays");
        Store store = new Store(Path.Combine(root, "appearance")); store.Load(); Note n = store.Add("note"), todo = store.Add("todo");
        Check(n.Color == "cream" && todo.Color == "sage" && store.Data.DefaultAppearance == null, "Without a saved default, both note types retain their original colors");
        n.Body = "保留正文"; n.X = -300; n.DockOrder = 9; n.ReminderAt = DateTime.Today.AddDays(1); n.Repeat = "daily";
        NoteAppearance.Theme("dark").Apply(n); AppearanceColors.Remember(store.Data, n.Color); store.SetDefaultAppearance(n);
        Check(todo.Color == "sage", "Setting a new-note default does not restyle an existing note");
        Note next = store.Add("todo");
        Check(next.Color == n.Color && next.Transparency == 5 && next.TextSize == 14 && next.Body == "" && next.DockOrder == 0 && !next.ReminderAt.HasValue, "New notes inherit only appearance, never content, docking order or reminders");
        NoteAppearance.Theme("gray").Apply(n);
        Check(store.Data.DefaultAppearance.Color == "#252B32", "Saved appearance is a detached snapshot, not linked to later source changes");
        Note deleted = store.Add("note"); deleted.Deleted = true; deleted.Color = "rose";
        todo.Todos.Add(new Todo { Text = "项目提醒", ReminderAt = DateTime.Today.AddHours(8) });
        int changed = store.ApplyAppearanceToAll(n);
        Check(changed == 3 && todo.Color == "#666A6D" && todo.Dense && deleted.Color == "rose", "Explicit bulk styling targets live notes and leaves the recycle bin intact");
        Check(n.Body == "保留正文" && n.X == -300 && n.DockOrder == 9 && n.Repeat == "daily" && n.ReminderAt.HasValue && todo.Todos[0].ReminderAt.HasValue, "Bulk styling preserves content, geometry, task and note reminders");
        store.Save(); Store reloaded = new Store(store.DirectoryPath); reloaded.Load();
        Check(reloaded.Data.DefaultAppearance.Color == "#252B32" && reloaded.Data.RecentColors.Single() == "#252B32" && reloaded.Data.Notes.Single(x => x.Id == n.Id).Color == "#666A6D", "Custom colors, defaults and recent colors survive restart");
        for (int i = 0; i < 12; i++) AppearanceColors.Remember(store.Data, string.Format("#0000{0:X2}", i)); AppearanceColors.Remember(store.Data, "#00000a");
        Check(store.Data.RecentColors.Count == 8 && store.Data.RecentColors[0] == "#00000A" && store.Data.RecentColors.Distinct().Count() == 8, "Recent colors are deduplicated, most-recent first and limited to eight");
        byte[] snapshot = store.Snapshot(); Document decoded = Store.ReadSnapshot(snapshot);
        Check(decoded.DefaultAppearance.Color == "#252B32" && decoded.RecentColors.SequenceEqual(store.Data.RecentColors), "Backup snapshots retain appearance preferences and recent colors");
        Store destination = new Store(Path.Combine(root, "appearance-import")); destination.Load(); Note local = destination.Add("note"); local.Color = "blue"; destination.SetDefaultAppearance(local); AppearanceColors.Remember(destination.Data, "#FFFFFF"); destination.Save();
        destination.ImportSnapshot(snapshot, false); destination.Load();
        Check(destination.Data.DefaultAppearance.Color == "blue" && destination.Data.RecentColors.Single() == "#FFFFFF" && destination.Data.Notes.Any(x => x.Color == "#666A6D"), "Merge import preserves local defaults and imported note colors on disk");
        Check(destination.Data.Notes.Skip(1).All(x => !x.ReminderAt.HasValue), "Custom-themed imports still honor the no-reminders restoration option");
        store.Data.DefaultAppearance = null; store.Touch(null, null); store.Save(); reloaded.Load();
        Check(reloaded.Add("todo").Color == "sage" && reloaded.Add("note").Color == "cream", "Clearing the saved default restores original new-note behavior across restart");
        Document malformed = new Document { DefaultAppearance = new NoteAppearance { Color = "bad", Transparency = 999, TextSize = 2, LineSpacing = 17 }, RecentColors = new System.Collections.Generic.List<string> { "bad", "#abcdef", "#ABCDEF" } }; Store.Validate(malformed);
        Check(malformed.DefaultAppearance.Color == "cream" && malformed.DefaultAppearance.Transparency == 85 && malformed.DefaultAppearance.TextSize == 12 && malformed.DefaultAppearance.LineSpacing == 155 && malformed.RecentColors.Count == 1, "Malformed imported appearance preferences are bounded and normalized");
        return count;
    }
}
