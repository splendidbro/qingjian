using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Qingjian;

public static class StorageLimitTests
{
    static int checks;
    static void Check(bool value, string label) { if (!value) throw new Exception("Storage limits: " + label); checks++; Console.WriteLine("PASS: " + label); }
    static bool TooLarge(Action action)
    { try { action(); return false; } catch (InvalidDataException ex) { return ex.Message.Contains("32 MB"); } }
    static string Hash(string path) { using (var hash = SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(hash.ComputeHash(stream)); }
    public static int Run(string root)
    {
        checks = 0;
        Store store = new Store(Path.Combine(root, "storage-boundary")); store.Load(); Note note = store.Add("note"); note.Body = "small original"; store.Save();
        note.Body = ""; int overhead = store.Snapshot().Length;
        note.Body = new string('x', Store.MaxSnapshotBytes - overhead); store.Dirty = true; store.Save();
        Check(new FileInfo(store.FilePath).Length == Store.MaxSnapshotBytes && !store.Dirty, "A snapshot exactly at the byte limit can be saved");
        Check(Store.Read(store.FilePath).Notes.Single().Body.Length == note.Body.Length, "A saved boundary-size document remains readable");
        Check(Store.ReadSnapshot(store.Snapshot()).Notes.Single().Id == note.Id, "In-memory snapshots use the same inclusive byte limit");
        string fileHash = Hash(store.FilePath), backupHash = Hash(store.FilePath + ".bak");
        note.Body += "x"; store.Dirty = true;
        Check(TooLarge(store.Save), "An ordinary save one byte beyond the limit is rejected before replacing the file");
        Check(store.Dirty && Hash(store.FilePath) == fileHash && Hash(store.FilePath + ".bak") == backupHash, "Failed capacity checks retain unsaved memory and both on-disk versions");
        Check(Directory.GetFiles(store.DirectoryPath, "*.tmp-*").Length == 0, "Rejected saves clean up their temporary files");
        Check(TooLarge(delegate { store.Snapshot(); }), "Oversized in-memory snapshots cannot enter local or cloud backup workflows");
        string export = Path.Combine(store.DirectoryPath, "existing-export.json"); File.WriteAllText(export, "preserve existing export");
        Check(TooLarge(delegate { store.Export(export); }) && File.ReadAllText(export) == "preserve existing export", "Rejected exports preserve an existing destination file");
        string fresh = Path.Combine(store.DirectoryPath, "new-export.json");
        Check(TooLarge(delegate { store.Export(fresh); }) && !File.Exists(fresh), "Rejected exports do not leave unreadable new backups");
        Store reopened = new Store(store.DirectoryPath); reopened.Load();
        Check(reopened.RecoveryMessage == null && reopened.Data.Notes.Single().Body.Length == Store.MaxSnapshotBytes - overhead, "Reopening after a failed oversized save uses the intact main file without fallback");
        note.Body = "reduced content"; store.Save();
        Check(!store.Dirty && Store.Read(store.FilePath).Notes.Single().Body == note.Body, "Reducing content allows the pending save to succeed normally");
        store.Export(export); Check(Store.Read(export).Notes.Single().Body == note.Body, "An export retry after reducing content produces a readable backup");

        Store chinese = new Store(Path.Combine(root, "storage-utf8")); chinese.Load(); Note utf = chinese.Add("note"); utf.Body = new string('中', Store.MaxSnapshotBytes / 3 + 1);
        Check(utf.Body.Length < Store.MaxSnapshotBytes && TooLarge(chinese.Save) && !File.Exists(chinese.FilePath) && chinese.Dirty, "The limit measures serialized bytes rather than Chinese character count");

        Store current = new Store(Path.Combine(root, "storage-merge")); current.Load(); Note original = current.Add("note"); original.Body = "backup version"; current.Save();
        original.Body = new string('a', 17 * 1024 * 1024); current.Touch(null, original); current.Save();
        Store incoming = new Store(Path.Combine(root, "storage-input")); incoming.Load(); incoming.Add("note").Body = new string('b', 17 * 1024 * 1024); byte[] bytes = incoming.Snapshot();
        fileHash = Hash(current.FilePath); backupHash = Hash(current.FilePath + ".bak"); original.Title = "unsaved local change"; current.Touch(null, original); int changed = 0; current.Changed += delegate { changed++; };
        Check(TooLarge(delegate { current.ImportSnapshot(bytes, false); }), "Two individually valid seventeen-MiB documents cannot merge beyond the readable size limit");
        Check(current.Data.Notes.Count == 1 && ReferenceEquals(current.Data.Notes[0], original) && original.Title == "unsaved local change" && current.Dirty && changed == 0, "Rejected merges preserve original objects, pending changes and notifications");
        Check(Hash(current.FilePath) == fileHash && Hash(current.FilePath + ".bak") == backupHash, "Rejected merges leave the main file and previous backup unchanged");
        reopened = new Store(current.DirectoryPath); reopened.Load();
        Check(reopened.RecoveryMessage == null && reopened.Data.Notes.Count == 1 && Directory.GetFiles(current.DirectoryPath, "*.damaged-*").Length == 0, "A rejected merge does not require startup recovery or damaged-file quarantine");
        Check(Directory.GetFiles(current.DirectoryPath, "*.tmp-*").Length == 0, "Rejected combined snapshots leave no unfinished import files");
        original.Body = "small enough";
        Check(current.ImportSnapshot(bytes, false) == 1 && current.Data.Notes.Count == 2 && !current.Dirty, "The same import succeeds after local content is reduced");
        reopened = new Store(current.DirectoryPath); reopened.Load();
        Check(reopened.RecoveryMessage == null && reopened.Data.Notes.Count == 2 && reopened.Data.Notes.Single(n => n.Id == original.Id).Title == "unsaved local change", "Successful imports retain pending local edits and survive reload without fallback");
        return checks;
    }
}
