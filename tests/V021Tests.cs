using System;
using System.IO;
using System.Linq;
using Qingjian;

public static class V021Tests
{
    public static void Run(string root, Action<bool, string> check)
    {
        // 1. Theme settings & resolution
        check(AppThemeLogic.Normalize(null) == "light" && AppThemeLogic.Normalize("DARK") == "dark" && AppThemeLogic.Normalize("system") == "system",
            "Theme mode normalizes legacy null and valid values safely");
        check(AppThemeLogic.ResolveDark("dark", () => false) && !AppThemeLogic.ResolveDark("light", () => true)
            && AppThemeLogic.ResolveDark("system", () => true) && !AppThemeLogic.ResolveDark("system", () => false),
            "Theme mode resolves light, dark and system modes accurately");
        string themeDir = Path.Combine(root, "theme-settings");
        SettingsStore settings = new SettingsStore(themeDir);
        settings.Current.ThemeMode = "dark";
        settings.Save(settings.Current);
        SettingsStore reloadedSettings = new SettingsStore(themeDir);
        reloadedSettings.Load();
        check(reloadedSettings.Current.ThemeMode == "dark", "Saved theme preference survives settings reload");
        bool badThemeRejected = false;
        try { AppSettings bad = new AppSettings { ThemeMode = "neon" }; bad.Validate(); } catch (InvalidDataException) { badThemeRejected = true; }
        check(badThemeRejected, "Invalid theme modes are rejected during settings validation");

        // 2. Custom categories CRUD, reload & snapshot merge
        Store store = new Store(Path.Combine(root, "categories"));
        store.Load();
        NoteCategory work = store.AddCategory("工作");
        NoteCategory study = store.AddCategory("学习");
        bool dupRejected = false;
        try { store.AddCategory(" 工作 "); } catch (ArgumentException) { dupRejected = true; }
        check(dupRejected && store.Data.Categories.Count == 2, "Custom categories reject duplicate names after trimming");
        Note n1 = store.Add("note"); n1.Title = "周会纪要";
        Note n2 = store.Add("todo"); n2.Title = "实验清单";
        check(store.SetNoteCategory(n1, work.Id) && n1.CategoryId == work.Id, "Assigning a note to a custom category persists on the note");
        check(store.RenameCategory(work.Id, "日常工作") && store.CategoryName(work.Id) == "日常工作", "Renaming a category updates its display name without breaking note links");
        store.Save();
        Store reloaded = new Store(store.DirectoryPath); reloaded.Load();
        check(reloaded.Data.Categories.Count == 2 && reloaded.Data.Notes.Single(x => x.Id == n1.Id).CategoryId == work.Id, "Custom categories and assignments survive disk reload");

        byte[] snapshot = store.Snapshot();
        Store target = new Store(Path.Combine(root, "categories-import")); target.Load();
        NoteCategory existingWork = target.AddCategory("日常工作");
        int importedCount = target.ImportSnapshot(snapshot, false);
        check(importedCount == 2 && target.Data.Categories.Count == 2 && target.Data.Notes.Any(x => x.Title == "周会纪要" && x.CategoryId == existingWork.Id),
            "Backup import merges matching category names and remaps imported notes cleanly");

        check(store.DeleteCategory(work.Id) && n1.CategoryId == "" && store.Data.Notes.Contains(n1),
            "Deleting a category unassigns its notes without deleting any note content");

        // 3. Pinyin initial search & span accuracy
        int s, len;
        check(PinyinSearch.FindMatch("周会纪要", "zh", out s, out len) && s == 0 && len == 2,
            "Pinyin initial search locates exact Hanzi span for zh -> 周会");
        check(PinyinSearch.FindMatch("整理今天的实验记录", "syjl", out s, out len) && s == 5 && len == 4,
            "Pinyin initial search locates middle Hanzi span for syjl -> 实验记录");
        check(PinyinSearch.FindMatch("轻笺桌面便签", "qj", out s, out len) && s == 0 && len == 2,
            "Pinyin initial search covers Level-2 character 笺 in 轻笺");
        check(PinyinSearch.FindAllMatches("周会前看周会纪要", "zh").Count == 2,
            "In-note search enumerates every pinyin-initial occurrence");
        n2.Todos.Add(new Todo { Text = "准备实验材料" });
        check(PinyinSearch.MatchesNote(n2, "sycl") && TodoOverview.Search(store.Data, "sycl").Count == 1,
            "Pinyin search reaches checklist items and todo overview");

        // 4. Image attachments storage, validation & orphan cleanup
        Store attStore = new Store(Path.Combine(root, "attachments")); attStore.Load();
        Note imgNote = attStore.Add("note"); imgNote.Title = "图片测试";
        byte[] fakePng = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        NoteAttachment a1 = AttachmentStore.SaveBytes(attStore, imgNote, fakePng, ".png", 120, 80);
        string a1Path = AttachmentStore.SafeFilePath(attStore, a1);
        check(File.Exists(a1Path) && imgNote.Attachments.Count == 1 && a1.Width == 120 && a1.Height == 80,
            "Saving an image attachment writes to attachments folder and records metadata");
        attStore.Save();
        Store attReloaded = new Store(attStore.DirectoryPath); attReloaded.Load();
        check(attReloaded.Data.Notes.Single().Attachments.Single().FileName == a1.FileName,
            "Attachment metadata persists cleanly in notes.json without bloating JSON");

        bool badExtRejected = false;
        try { AttachmentStore.SaveBytes(attStore, imgNote, fakePng, ".exe", 10, 10); } catch (InvalidDataException) { badExtRejected = true; }
        check(badExtRejected, "Unsupported attachment extensions are rejected");

        NoteAttachment traversal = new NoteAttachment { Id = "x", FileName = "..\\secret.txt" };
        check(AttachmentStore.SafeFilePath(attStore, traversal) == null, "Attachment path resolver rejects traversal filenames");

        check(AttachmentStore.Remove(attStore, imgNote, a1) && !File.Exists(a1Path) && imgNote.Attachments.Count == 0,
            "Removing an unreferenced attachment cleans up its disk file");

        Note trashedImgNote = attStore.Add("note"); trashedImgNote.Deleted = true;
        NoteAttachment a2 = AttachmentStore.SaveBytes(attStore, imgNote, fakePng, ".png", 64, 64);
        string a2Path = AttachmentStore.SafeFilePath(attStore, a2);
        imgNote.Deleted = true; attStore.Save();
        attStore.PurgeTrash(new[] { imgNote }, null);
        check(!File.Exists(a2Path), "Permanently purging a trashed note deletes its orphaned attachment files");
    }
}
