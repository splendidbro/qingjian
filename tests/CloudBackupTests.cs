using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Qingjian;

public static class CloudBackupTests
{
    sealed class Remote : ICloudBackupClient
    {
        public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        public int Writes, Deletes, Lists, Opens;
        public bool FailWrite, CorruptUpload, FailDelete, NoVersion;
        public Task Initialize(CancellationToken token) { token.ThrowIfCancellationRequested(); Opens++; return Task.FromResult(0); }
        public Task<CloudFile> Read(string name, CancellationToken token)
        { token.ThrowIfCancellationRequested(); return Task.FromResult(Files.ContainsKey(name) ? new CloudFile { Bytes = Files[name].ToArray(), ETag = NoVersion ? null : "\"" + BackupManager.Hash(Files[name]) + "\"" } : null); }
        public Task Write(string name, byte[] bytes, CancellationToken token)
        { token.ThrowIfCancellationRequested(); if (FailWrite) throw new IOException("fixture upload failure"); if (Files.ContainsKey(name)) throw new IOException("file exists"); Files[name] = CorruptUpload ? Encoding.UTF8.GetBytes("broken upload") : bytes.ToArray(); Writes++; return Task.FromResult(0); }
        public Task<List<string>> List(CancellationToken token) { token.ThrowIfCancellationRequested(); Lists++; return Task.FromResult(Files.Keys.ToList()); }
        public Task Delete(string name, string etag, CancellationToken token)
        { token.ThrowIfCancellationRequested(); if (FailDelete || etag == null || etag != "\"" + BackupManager.Hash(Files[name]) + "\"") throw new IOException("version changed or delete denied"); Files.Remove(name); Deletes++; return Task.FromResult(0); }
        public void Dispose() { }
    }
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Dispatch;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { return Dispatch(request); }
    }
    static int checks;
    static void Check(bool ok, string text) { if (!ok) throw new Exception("Cloud backup FAIL: " + text); checks++; Console.WriteLine("PASS: " + text); }
    static bool Reject(Action work) { try { work(); return false; } catch { return true; } }
    static string Name(AppSettings s, DateTime at) { return "qingjian-" + s.BackupId + "-cloud-auto-" + at.ToString("yyyyMMdd'T'HHmmssfff'Z'") + "-" + Guid.NewGuid().ToString("N") + ".json"; }
    static BackupResult Run(CloudBackupManager manager, AppSettings s, byte[] bytes, DateTime now)
    { return manager.Run(s, bytes, now, CancellationToken.None).GetAwaiter().GetResult(); }
    static HttpResponseMessage Reply(int code, string text = "") { return new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(text) }; }
    public static int Run(string parent)
    {
        checks = 0; string root = Path.Combine(parent, "cloud-backups"); Directory.CreateDirectory(root);
        DateTime now = new DateTime(2026, 9, 28, 12, 0, 0, DateTimeKind.Utc);
        Store store = new Store(Path.Combine(root, "notes")); store.Load(); Note note = store.Add("todo"); note.Title = "云端测试"; note.Todos.Add(new Todo { Text = "保留提醒", ReminderAt = DateTime.Now.AddDays(1) }); byte[] bytes = store.Snapshot();
        AppSettings s = new AppSettings { AutoBackup = false, WebDavUrl = "https://example.invalid/dav/", WebDavUser = "fixture-account", WebDavAutoBackup = true, WebDavIntervalDays = 2, WebDavRetentionDays = 30 };
        s.WebDavSecret = WebDavPassword.Protect(s, "fixture-password");
        AppSettings legacy = JsonFile.Decode<AppSettings>(Encoding.UTF8.GetBytes("{\"Version\":1,\"WebDavBackupPlanned\":true}")); legacy.Validate();
        Check(legacy.WebDavBackupPlanned && !legacy.WebDavAutoBackup && legacy.WebDavIntervalDays == 1 && legacy.WebDavRetentionDays == 30, "Old planned checkbox never migrates into permission to upload");
        Remote remote = new Remote(); int factories = 0; Func<WebDavOptions, ICloudBackupClient> factory = o => { factories++; return remote; };
        CloudBackupManager manager = new CloudBackupManager(root, factory);
        Check(!manager.Due(legacy, now) && Run(manager, legacy, bytes, now) == null && factories == 0, "Disabled cloud backup never constructs a network client");
        AppSettings invalid = s.Copy(); invalid.WebDavSecret = ""; Check(Reject(() => invalid.Validate()), "Automatic cloud backup requires an explicitly saved application credential");
        invalid = s.Copy(); invalid.WebDavIntervalDays = 0; Check(Reject(() => invalid.Validate()), "Invalid cloud interval is rejected independently of local interval");
        invalid = s.Copy(); invalid.WebDavRetentionDays = -1; Check(Reject(() => invalid.Validate()), "Negative cloud retention is rejected");
        BackupResult first = Run(manager, s, bytes, now);
        Check(first != null && !first.Skipped && remote.Writes == 1 && remote.Files[first.Path].SequenceEqual(bytes), "Enabled automatic backup commits and reads back the exact note snapshot");
        Check(Store.ReadSnapshot(remote.Files[first.Path]).Notes.Single().Todos.Single().ReminderAt.HasValue && !Encoding.UTF8.GetString(remote.Files[first.Path]).Contains("fixture-password"), "Cloud snapshot preserves reminders and excludes account credentials");
        Check(manager.State.LastSuccessUtc == now && manager.State.LastAutoCheckUtc == now && manager.NextCheck(s) == now.AddDays(2).ToLocalTime(), "Cloud schedule advances only after read-back verification");
        manager = new CloudBackupManager(root, factory);
        Check(!manager.Due(s, now.AddDays(1)) && Run(manager, s, bytes, now.AddDays(1)) == null && remote.Writes == 1, "Cloud interval survives restart and prevents premature duplicate uploads");
        BackupResult skipped = Run(manager, s, bytes, now.AddDays(2));
        Check(skipped.Skipped && remote.Writes == 1 && manager.State.LastAutoCheckUtc == now.AddDays(2) && manager.State.LastSuccessUtc == now, "Unchanged content is remotely verified then skipped while check time advances");
        remote.Files.Remove(first.Path); BackupResult replaced = Run(manager, s, bytes, now.AddDays(4));
        Check(!replaced.Skipped && remote.Writes == 2, "Missing remote snapshot is replaced even when local content is unchanged");
        remote.Files[replaced.Path] = Encoding.UTF8.GetBytes("corrupt"); BackupResult repaired = Run(manager, s, bytes, now.AddDays(6));
        Check(!repaired.Skipped && remote.Writes == 3 && remote.Files.ContainsKey(replaced.Path), "Corrupt remote snapshot triggers a new valid copy without deleting the corrupt artifact");
        DateTime later = now.AddDays(90); string old = Name(s, now.AddDays(-10)), foreign = Name(new AppSettings(), now.AddDays(-100)), corrupt = Name(s, now.AddDays(-80));
        string manual = "qingjian-" + s.BackupId + "-manual-20260101T000000000Z-12345678.json";
        remote.Files[old] = bytes; remote.Files[foreign] = bytes; remote.Files[manual] = bytes; remote.Files[corrupt] = Encoding.UTF8.GetBytes("bad"); remote.Files["../" + old] = bytes;
        skipped = Run(manager, s, bytes, later);
        Check(skipped.Skipped && remote.Files.ContainsKey(repaired.Path) && remote.Files.Count(x => x.Value.SequenceEqual(bytes)) > 0, "At least one verified backup survives even after its retention age expires");
        Check(!remote.Files.ContainsKey(old) && remote.Files.ContainsKey(foreign) && remote.Files.ContainsKey(manual) && remote.Files.ContainsKey(corrupt) && remote.Files.ContainsKey("../" + old), "Retention deletes only owned readable expired cloud-auto files and protects foreign, manual, corrupt and traversal names");
        note.Title = "新版本"; byte[] changed = store.Snapshot(); remote.Files[old] = bytes; remote.FailWrite = true; DateTime? checkBefore = manager.State.LastAutoCheckUtc; int deletesBefore = remote.Deletes;
        Check(Reject(() => Run(manager, s, changed, later.AddDays(2))) && manager.State.LastAutoCheckUtc == checkBefore && remote.Deletes == deletesBefore && remote.Files.ContainsKey(repaired.Path), "Upload failure does not advance schedule or prune previously valid backups");
        remote.FailWrite = false; remote.CorruptUpload = true;
        Check(Reject(() => Run(manager, s, changed, later.AddDays(2))) && manager.State.LastAutoCheckUtc == checkBefore && remote.Deletes == deletesBefore, "Failed content verification never advances state or starts retention cleanup");
        remote.CorruptUpload = false; remote.FailDelete = true; BackupResult warned = Run(manager, s, changed, later.AddDays(2));
        Check(warned.Warning != null && remote.Files.ContainsKey(old) && manager.State.LastSuccessUtc == later.AddDays(2), "Cleanup failure preserves confirmed new backup and reports a warning");
        remote.FailDelete = false; Run(manager, s, changed, later.AddDays(4)); Check(!remote.Files.ContainsKey(old), "Next planned check retries cleanup without duplicate upload");
        remote.Files[old] = bytes; s.WebDavRetentionDays = 0; int listsBefore = remote.Lists; Run(manager, s, changed, later.AddDays(6));
        Check(remote.Files.ContainsKey(old) && remote.Lists == listsBefore, "Zero retention means forever and performs no listing or deletion");
        s.WebDavRetentionDays = 30; remote.NoVersion = true; warned = Run(manager, s, changed, later.AddDays(8));
        Check(warned.Warning != null && remote.Files.ContainsKey(old), "Missing file version marker preserves old backups instead of unconditional deletion");
        remote.NoVersion = false; int writesBefore = remote.Writes; s.WebDavFolder = "Other"; Run(manager, s, changed, later.AddDays(8));
        Check(remote.Writes == writesBefore + 1, "Changing remote directory requires its own verified snapshot");
        s.WebDavAutoBackup = false; int opensBefore = remote.Opens; Run(manager, s, bytes, later.AddDays(20));
        Check(remote.Opens == opensBefore && manager.NextCheck(s) == null, "Turning off cloud backup stops checks without touching retained files");
        s.WebDavAutoBackup = true;
        using (CancellationTokenSource stopped = new CancellationTokenSource())
        { stopped.Cancel(); DateTime? stamp = manager.State.LastAutoCheckUtc; Check(Reject(() => manager.Run(s, changed, later.AddDays(20), stopped.Token).GetAwaiter().GetResult()) && manager.State.LastAutoCheckUtc == stamp, "Cancellation preserves previous scheduling state"); }
        AppSettings badSecret = s.Copy(); badSecret.WebDavSecret = "broken";
        Check(Reject(() => Run(manager, badSecret, changed, later.AddDays(20))) && remote.Opens == opensBefore, "Undecryptable credentials cannot reach the server");
        string fallbackRoot = Path.Combine(root, "fallback"); SettingsStore settings = new SettingsStore(fallbackRoot); settings.Save(s); settings.Save(s); File.WriteAllText(settings.FilePath, "broken"); settings.Load();
        Check(!settings.Current.WebDavAutoBackup && settings.RecoveryMessage.Contains("暂停"), "Settings recovery never silently resumes cloud uploads with rolled-back configuration");

        WebDavOptions options = new WebDavOptions { Url = "https://example.invalid/dav/", User = "fixture", Password = "fixture", Folder = "Qingjian" };
        List<string> requests = new List<string>(); byte[] uploaded = null; bool deleted = false;
        Handler handler = new Handler { Dispatch = async request =>
        {
            requests.Add(request.Method.Method + " " + request.RequestUri.AbsolutePath);
            if (request.Method.Method == "GET")
            {
                if (uploaded == null || deleted) return Reply(404);
                HttpResponseMessage reply = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(uploaded) }; reply.Headers.ETag = new EntityTagHeaderValue("\"version1\""); return reply;
            }
            if (request.Method.Method == "PUT") { Check(request.Headers.IfNoneMatch.Single().Tag == "*", "Production upload sends If-None-Match to forbid overwrite"); uploaded = await request.Content.ReadAsByteArrayAsync(); return Reply(201); }
            if (request.Method.Method == "DELETE") { Check(request.Headers.IfMatch.Single().Tag == "\"version1\"", "Production deletion is conditional on the exact read-back version"); deleted = true; return Reply(204); }
            return Reply(405);
        } };
        using (WebDavBackupClient client = new WebDavBackupClient(options, handler))
        {
            byte[] large = new byte[70000]; client.Write("fixture.json", large, CancellationToken.None).GetAwaiter().GetResult();
            CloudFile read = client.Read("fixture.json", CancellationToken.None).GetAwaiter().GetResult();
            Check(read.Bytes.Length == large.Length && read.ETag == "\"version1\"", "Backup transport handles snapshots larger than verifier's 64 KB limit");
            int calls = requests.Count; Check(Reject(() => client.Write("fixture.json", large, CancellationToken.None).GetAwaiter().GetResult()) && requests.Count == calls + 1, "Existing remote file is checked before PUT and never overwritten");
            Check(Reject(() => client.Delete("fixture.json", null, CancellationToken.None).GetAwaiter().GetResult()) && !deleted, "Production client refuses deletion without a strong version marker");
            Check(Reject(() => client.Read("../outside.json", CancellationToken.None).GetAwaiter().GetResult()), "Production client rejects path traversal before sending a request");
            client.Delete("fixture.json", read.ETag, CancellationToken.None).GetAwaiter().GetResult(); Check(deleted && requests.Last().StartsWith("GET "), "Production deletion confirms absence with GET");
        }
        string[] hrefs = { "/dav/Qingjian/good.json", "https://evil.invalid/dav/Qingjian/foreign.json", "/dav/outside.json", "/dav/Qingjian/nested/file.json", "/dav/Qingjian/%2e%2e/outside.json", "/dav/Qingjian/denied.json" };
        string xml = "<d:multistatus xmlns:d='DAV:'>" + string.Join("", hrefs.Select(h => "<d:response><d:href>" + h + "</d:href><d:propstat><d:prop><d:resourcetype/></d:prop><d:status>HTTP/1.1 " + (h.Contains("denied") ? "403 Forbidden" : "200 OK") + "</d:status></d:propstat></d:response>")) + "</d:multistatus>";
        using (WebDavBackupClient client = new WebDavBackupClient(options, new Handler { Dispatch = request => { Check(request.Headers.GetValues("Depth").Single() == "1", "Retention lists direct children with Depth 1"); return Task.FromResult(Reply(207, xml)); } }))
        { Check(client.List(CancellationToken.None).GetAwaiter().GetResult().SequenceEqual(new[] { "good.json" }), "Server listing cannot redirect cleanup outside the configured directory or to inaccessible entries"); }
        return checks;
    }
}
