using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Qingjian;

public static class V022Tests
{
    sealed class MockCloudClient : ICloudBackupClient
    {
        public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        public Task Initialize(CancellationToken cancel) { return Task.FromResult(0); }
        public Task<CloudFile> Read(string name, CancellationToken cancel)
        {
            byte[] data;
            return Task.FromResult(Files.TryGetValue(name, out data) ? new CloudFile { Bytes = data, ETag = "\"v1\"" } : null);
        }
        public Task Write(string name, byte[] bytes, CancellationToken cancel) { Files[name] = bytes; return Task.FromResult(0); }
        public Task<List<string>> List(CancellationToken cancel) { return Task.FromResult(Files.Keys.ToList()); }
        public Task Delete(string name, string etag, CancellationToken cancel) { Files.Remove(name); return Task.FromResult(0); }
        public void Dispose() { }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        string dir = Path.Combine(root, "v022");
        Directory.CreateDirectory(dir);

        // 1. Advanced recurrence: interval_days
        DateTime baseTime = new DateTime(2026, 4, 1, 9, 30, 0);
        check(Schedule.ValidRepeat("interval_days") && Schedule.ValidRepeat("yearly") && Schedule.ValidRepeat("lunar_yearly"),
            "v0.22: Schedule recognizes interval_days, yearly, and lunar_yearly");
        DateTime? next3 = Schedule.Next(baseTime, "interval_days", 3, baseTime);
        check(next3.HasValue && next3.Value == new DateTime(2026, 4, 4, 9, 30, 0),
            "v0.22: interval_days advances by exact N days");
        DateTime? catchUp = Schedule.Next(baseTime, "interval_days", 3, baseTime.AddDays(10));
        check(catchUp.HasValue && catchUp.Value == new DateTime(2026, 4, 13, 9, 30, 0),
            "v0.22: interval_days catches up cleanly after missed cycles");
        check(Schedule.Describe("interval_days", 0, 3) == "每 3 天",
            "v0.22: interval_days description formats correctly");
        Note rNote = new Note { Title = "间隔测试" };
        string err;
        bool badInterval = new ReminderTarget(rNote).Configure(baseTime.AddHours(1), "interval_days", baseTime, 0, 1, out err);
        check(!badInterval && !string.IsNullOrEmpty(err), "v0.22: interval_days rejects intervals below 2 days");
        bool goodInterval = new ReminderTarget(rNote).Configure(baseTime.AddHours(1), "interval_days", baseTime, 0, 5, out err);
        check(goodInterval && rNote.Repeat == "interval_days" && rNote.RepeatDay == 5,
            "v0.22: interval_days configures Repeat and RepeatDay via ReminderTarget");

        // 2. Advanced recurrence: yearly (including Feb 29 leap year)
        DateTime leap = new DateTime(2028, 2, 29, 8, 0, 0);
        int leapCode = 229;
        DateTime? y2029 = Schedule.Next(leap, "yearly", leapCode, leap);
        check(y2029.HasValue && y2029.Value == new DateTime(2029, 2, 28, 8, 0, 0),
            "v0.22: yearly Feb 29 clamps to Feb 28 in non-leap year");
        DateTime? y2032 = Schedule.Next(y2029.Value, "yearly", leapCode, new DateTime(2031, 3, 1, 8, 0, 0));
        check(y2032.HasValue && y2032.Value == new DateTime(2032, 2, 29, 8, 0, 0),
            "v0.22: yearly Feb 29 restores Feb 29 in next leap year");
        check(Schedule.Describe("yearly", 0, 229) == "每年 2 月 29 日",
            "v0.22: yearly description formats month and day");

        // 3. Advanced recurrence: lunar_yearly
        DateTime sampleSolar = new DateTime(2026, 2, 17, 9, 0, 0); // 2026 Spring Festival (正月初一)
        int lunarCode = LunarSchedule.EncodeFromSolar(sampleSolar);
        check(lunarCode == 101, "v0.22: LunarSchedule encodes 2026-02-17 as lunar 1/1 (101)");
        string lunarDesc = LunarSchedule.DescribeCode(lunarCode);
        check(lunarDesc == "每年农历正月初一", "v0.22: LunarSchedule describes lunar date in Chinese (" + lunarDesc + ")");
        DateTime? nextLunar = Schedule.Next(sampleSolar, "lunar_yearly", lunarCode, sampleSolar);
        check(nextLunar.HasValue && nextLunar.Value.Date == new DateTime(2027, 2, 6) && nextLunar.Value.TimeOfDay == sampleSolar.TimeOfDay,
            "v0.22: lunar_yearly advances to 2027-02-06 (next 正月初一) preserving time");
        // Verify leap-month year fires once (e.g. 2025 has leap 6th month; lunar 6/15 should map cleanly to regular 6/15)
        DateTime? lunar615 = LunarSchedule.ToSolar(2025, 6, 15, new TimeSpan(10, 0, 0));
        check(lunar615.HasValue && LunarSchedule.EncodeFromSolar(lunar615.Value) == 615,
            "v0.22: LunarSchedule resolves regular lunar month accurately during leap-month years");

        // 4. Quadrant, ListPinned, CombinationState persistence
        Store store = new Store(Path.Combine(dir, "store"));
        store.Load();
        NoteCategory cat = store.AddCategory("项目规划");
        Note n1 = store.Add("note");
        n1.Title = "链接与置顶测试";
        n1.Body = "参考文档 https://example.com/docs/v22, 以及 http://localhost:8080/test。";
        n1.ListPinned = true;
        store.SetNoteCategory(n1, cat.Id);
        Note t1 = store.Add("todo");
        t1.Title = "四象限清单";
        t1.Todos.Add(new Todo { Text = "紧急任务", Quadrant = 1, DueDate = new DateTime(2026, 5, 1) });
        t1.Todos.Add(new Todo { Text = "超出范围象限", Quadrant = 99 });
        store.Data.Combination.Filter = "cat:" + cat.Id;
        store.Data.Combination.EdgeHide = true;
        store.Save();

        Store reloaded = new Store(Path.Combine(dir, "store"));
        reloaded.Load();
        Note rn1 = reloaded.Data.Notes.First(x => x.Id == n1.Id);
        Note rt1 = reloaded.Data.Notes.First(x => x.Id == t1.Id);
        check(rn1.ListPinned, "v0.22: Note.ListPinned persists across reload");
        check(rt1.Todos[0].Quadrant == 1 && rt1.Todos[1].Quadrant == 0,
            "v0.22: Todo.Quadrant persists and invalid values clamp to 0");
        check(reloaded.Data.Combination.Filter == "cat:" + cat.Id && reloaded.Data.Combination.EdgeHide,
            "v0.22: CombinationState persists custom category filter and EdgeHide");

        // 5. Full ZIP export/import with image attachments + traversal guard + MD/TXT/CSV export
        byte[] fakePng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4 };
        NoteAttachment att = AttachmentStore.SaveBytes(reloaded, rn1, fakePng, ".png", 160, 100);
        reloaded.Save();
        string zipPath = Path.Combine(dir, "full-backup.zip");
        ExportPackages.ExportZip(reloaded, zipPath);
        check(File.Exists(zipPath), "v0.22: ExportZip creates archive file");

        Store targetStore = new Store(Path.Combine(dir, "import-target"));
        targetStore.Load();
        int imported = ExportPackages.ImportZip(targetStore, zipPath, true);
        Note importedNote = targetStore.Data.Notes.FirstOrDefault(x => x.Title == "链接与置顶测试");
        string importedAttPath = importedNote != null && importedNote.Attachments.Count == 1 ? AttachmentStore.SafeFilePath(targetStore, importedNote.Attachments[0]) : null;
        check(imported == 2 && importedNote != null && importedAttPath != null && File.Exists(importedAttPath) && File.ReadAllBytes(importedAttPath).SequenceEqual(fakePng),
            "v0.22: ImportZip restores notes and binary image attachments intact");

        // Reject path traversal zip
        string badZip = Path.Combine(dir, "traversal.zip");
        using (ZipArchive arc = ZipFile.Open(badZip, ZipArchiveMode.Create))
        {
            ZipArchiveEntry e1 = arc.CreateEntry("notes.json");
            using (Stream s = e1.Open()) { byte[] b = reloaded.Snapshot(); s.Write(b, 0, b.Length); }
            ZipArchiveEntry e2 = arc.CreateEntry("attachments/../../evil.png");
            using (Stream s = e2.Open()) { s.Write(fakePng, 0, fakePng.Length); }
        }
        bool zipRejected = false;
        try { ExportPackages.ImportZip(targetStore, badZip, false); }
        catch (InvalidDataException) { zipRejected = true; }
        check(zipRejected, "v0.22: ImportZip rejects path traversal entries");

        // Markdown / TXT / CSV export
        Note trashed = reloaded.Add("note"); trashed.Title = "已删除便签不应导出"; trashed.Deleted = true;
        reloaded.Save();
        string mdPath = Path.Combine(dir, "out.md"), txtPath = Path.Combine(dir, "out.txt"), csvPath = Path.Combine(dir, "out.csv");
        ExportPackages.ExportMarkdown(reloaded, mdPath);
        ExportPackages.ExportText(reloaded, txtPath);
        ExportPackages.ExportCsv(reloaded, csvPath);
        string mdText = File.ReadAllText(mdPath, Encoding.UTF8);
        string txtText = File.ReadAllText(txtPath, Encoding.UTF8);
        string csvText = File.ReadAllText(csvPath, Encoding.UTF8);
        check(mdText.Contains("链接与置顶测试") && mdText.Contains("[重要且紧急]") && !mdText.Contains("已删除便签不应导出"),
            "v0.22: ExportMarkdown includes active notes, quadrant tags, and omits trash");
        check(txtText.Contains("四象限清单") && txtText.Contains("[待完成] 紧急任务") && !txtText.Contains("已删除便签不应导出"),
            "v0.22: ExportText exports active notes and checklists cleanly");
        check(csvText.Contains("链接与置顶测试") && csvText.Contains("项目规划") && !csvText.Contains("已删除便签不应导出"),
            "v0.22: ExportCsv exports UTF-8 tabular data with category names");

        // 6. LinkDetector
        List<string> urls = LinkDetector.FindUrls("访问 https://example.com/a?x=1，以及 https://example.com/a?x=1 和 http://127.0.0.1:8000/hi! 忽略 javascript:alert(1) 和 file:///c:/a.txt");
        check(urls.Count == 2 && urls[0] == "https://example.com/a?x=1" && urls[1] == "http://127.0.0.1:8000/hi",
            "v0.22: LinkDetector extracts, trims, deduplicates http/https URLs and ignores unsafe schemes");
        string sampleLine = "文档 https://qingjian.app/guide 结尾";
        check(LinkDetector.UrlAt(sampleLine, 5) == "https://qingjian.app/guide" && LinkDetector.UrlAt(sampleLine, 0) == null,
            "v0.22: LinkDetector.UrlAt locates URL under caret accurately");
        string copied = LinkDetector.FormatNoteForCopy(rt1);
        check(copied.Contains("四象限清单") && copied.Contains("[ ] 紧急任务"),
            "v0.22: LinkDetector.FormatNoteForCopy formats checklist notes cleanly");

        // 7. CloudBackupManager remote history listing & snapshot download
        MockCloudClient mock = new MockCloudClient();
        byte[] snap1 = reloaded.Snapshot();
        AppSettings cs = new AppSettings
        {
            BackupId = "dev-local",
            WebDavUrl = "https://example.invalid/dav/",
            WebDavUser = "u1",
            WebDavFolder = "Qingjian"
        };
        cs.WebDavSecret = WebDavPassword.Protect(cs, "secret-pass");
        string fOld = "qingjian-dev-other-cloud-auto-20260401T080000000Z-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.json";
        string fNew = "qingjian-dev-local-cloud-auto-20260410T123000000Z-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb.json";
        mock.Files[fOld] = snap1;
        mock.Files[fNew] = snap1;
        mock.Files["unrelated-readme.txt"] = Encoding.UTF8.GetBytes("ignore me");
        CloudBackupManager mgr = new CloudBackupManager(Path.Combine(dir, "cloud-state"), o => mock);
        List<CloudSnapshotEntry> remoteList = mgr.ListSnapshotsAsync(cs, CancellationToken.None).GetAwaiter().GetResult();
        check(remoteList.Count == 2 && remoteList[0].Name == fNew && remoteList[0].CurrentDevice && !remoteList[1].CurrentDevice,
            "v0.22: CloudBackupManager.ListSnapshotsAsync lists current & other device snapshots newest-first");
        byte[] downloaded = mgr.DownloadSnapshotAsync(cs, fOld, CancellationToken.None).GetAwaiter().GetResult();
        check(downloaded.SequenceEqual(snap1), "v0.22: CloudBackupManager.DownloadSnapshotAsync downloads and validates snapshot bytes");
        mock.Files["qingjian-dev-local-cloud-auto-20260411T000000000Z-cccccccccccccccccccccccccccccccc.json"] = Encoding.UTF8.GetBytes("{corrupt");
        bool badCloudRejected = false;
        try { mgr.DownloadSnapshotAsync(cs, "qingjian-dev-local-cloud-auto-20260411T000000000Z-cccccccccccccccccccccccccccccccc.json", CancellationToken.None).GetAwaiter().GetResult(); }
        catch { badCloudRejected = true; }
        check(badCloudRejected, "v0.22: CloudBackupManager.DownloadSnapshotAsync rejects corrupted remote snapshots");
    }
}
