using System;
using System.IO;
using Qingjian;

public static class CombinationTests
{
    public static void Run(string root, Action<bool, string> check)
    {
        byte[] legacy = System.Text.Encoding.UTF8.GetBytes("{\"Version\":1,\"Notes\":[]}");
        Document old = Store.ReadSnapshot(legacy);
        check(old.Combination != null && !old.Combination.Open && old.Combination.Filter == "all", "Legacy backup defaults to closed combination without opening new windows");
        Document invalid = new Document { Combination = new CombinationState { Filter = "bad", Width = double.NaN, Height = -3, X = double.PositiveInfinity, SelectedId = null } };
        Store.Validate(invalid);
        check(invalid.Combination.Width == 760 && invalid.Combination.Height == 360 && invalid.Combination.X == 180 && invalid.Combination.Filter == "all", "Combination state normalizes invalid geometry and filter");
        Store store = new Store(Path.Combine(root, "combination")); store.Load(); Note note = store.Add("note");
        store.Data.Combination = new CombinationState { Open = true, SelectedId = note.Id, Filter = "note", X = -800, Y = 70, Width = 900, Height = 610, Pinned = false }; store.Save();
        Store reload = new Store(store.DirectoryPath); reload.Load();
        check(reload.Data.Combination.Open && reload.Data.Combination.X == -800 && !reload.Data.Combination.Pinned && reload.Data.Combination.SelectedId == note.Id, "Combination state survives local reload");
        byte[] snapshot = store.Snapshot(); Document exported = Store.ReadSnapshot(snapshot);
        check(exported.Combination.Width == 900 && exported.Combination.Filter == "note", "Snapshot retains combination layout");
        Store destination = new Store(Path.Combine(root, "combination-import")); destination.Load(); destination.Data.Combination.Width = 1000;
        destination.ImportSnapshot(snapshot, true);
        Store loaded = new Store(destination.DirectoryPath); loaded.Load();
        check(!destination.Data.Combination.Open && loaded.Data.Combination.Width == 1000 && !loaded.Data.Combination.Open, "Backup merge preserves current layout and never auto-opens imported combination");
        check(destination.Data.Notes.Count == 1 && !destination.Data.Notes[0].Floating, "Combination metadata does not duplicate note content or open imported individual windows");
    }
}
