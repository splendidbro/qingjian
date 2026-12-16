using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Qingjian;

public static class WebDavTests
{
    sealed class StalledStream : MemoryStream
    {
        readonly TaskCompletionSource<int> pending = new TaskCompletionSource<int>();
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) { return pending.Task; }
        protected override void Dispose(bool disposing) { pending.TrySetException(new ObjectDisposedException("fixture stream")); base.Dispose(disposing); }
    }
    sealed class Server : HttpMessageHandler
    {
        public readonly HashSet<string> Directories = new HashSet<string> { "/dav/" };
        public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        public readonly List<string> Calls = new List<string>();
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Before;
        public bool ProtocolValid = true;
        public static HttpResponseMessage Reply(int status, string body = "") { return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) }; }
        public static HttpResponseMessage Collection(string path)
        { return Reply(207, "<d:multistatus xmlns:d='DAV:'><d:response><d:href>" + SecurityElement.Escape(path) + "</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response></d:multistatus>"); }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested(); string method = request.Method.Method, path = request.RequestUri.AbsolutePath;
            Calls.Add(method + " " + path);
            ProtocolValid &= request.RequestUri.Scheme == "https" && request.Headers.Authorization != null && request.Headers.Authorization.Scheme == "Basic" && Encoding.UTF8.GetString(Convert.FromBase64String(request.Headers.Authorization.Parameter)) == "account:fixture-password";
            if (Before != null) { HttpResponseMessage response = await Before(request, token); if (response != null) return response; }
            if (method == "PROPFIND") { ProtocolValid &= request.Headers.GetValues("Depth").Single() == "0" && (await request.Content.ReadAsStringAsync()).Contains("resourcetype"); return Directories.Contains(path) ? Collection(path) : Reply(404); }
            if (method == "MKCOL") { if (!Directories.Contains(path.Substring(0, path.TrimEnd('/').LastIndexOf('/') + 1))) return Reply(409); Directories.Add(path); return Reply(201); }
            if (method == "PUT") { ProtocolValid &= request.Headers.GetValues("If-None-Match").Single() == "*"; if (Files.ContainsKey(path)) return Reply(412); Files[path] = await request.Content.ReadAsByteArrayAsync(); return Reply(201); }
            if (method == "GET") return Files.ContainsKey(path) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Files[path]) } : Reply(404);
            if (method == "DELETE") { bool removed = Files.Remove(path); return Reply(removed ? 204 : 404); }
            return Reply(405);
        }
    }
    static int count;
    static void Check(bool ok, string label) { if (!ok) throw new Exception("WebDAV FAIL: " + label); count++; Console.WriteLine("PASS: " + label); }
    static bool Reject(Action action) { try { action(); return false; } catch { return true; } }
    static WebDavOptions Options() { return new WebDavOptions { Url = "https://example.invalid/dav", User = "account", Password = "fixture-password", Folder = "Qingjian/backups" }; }
    static WebDavResult Run(Server server, CancellationToken token = default(CancellationToken))
    { return new WebDavVerifier(() => server, TimeSpan.FromMilliseconds(150)).VerifyAsync(Options(), null, token).GetAwaiter().GetResult(); }
    static Task<HttpResponseMessage> Done(HttpResponseMessage response) { return Task.FromResult(response); }
    public static int Run(string parent)
    {
        count = 0; WebDavOptions options = Options();
        Check(options.Target().AbsoluteUri == "https://example.invalid/dav/Qingjian/backups/", "Endpoint without trailing slash retains dav directory");
        options.Folder = "轻笺/实验 记录";
        Check(Uri.UnescapeDataString(options.Target().AbsolutePath) == "/dav/轻笺/实验 记录/", "Chinese and space folder names are encoded as path segments");
        foreach (string path in new[] { "../outside", "%2e%2e/outside", "//outside", "Qingjian\\outside", "Qingjian?x=1", "Qingjian/#x", "a/./b", "" })
        { options = Options(); options.Folder = path; Check(Reject(() => options.Validate()), "Unsafe or empty relative path rejected: " + path); }
        foreach (string url in new[] { "http://example.invalid/dav", "https://account:pw@example.invalid/dav", "https://example.invalid/dav?token=x", "https://example.invalid/dav#x" })
        { options = Options(); options.Url = url; Check(Reject(() => options.Validate()), "Unsafe endpoint rejected before any request"); }
        options = Options(); options.Password = ""; Check(Reject(() => options.Validate()), "Missing password rejected before network access");
        Server normal = new Server(); normal.Files["/dav/Qingjian/existing.json"] = new byte[] { 3, 7 };
        WebDavResult result = Run(normal);
        Check(result.Success && normal.ProtocolValid, "Authenticated PROPFIND, MKCOL and conditional PUT use expected WebDAV headers");
        Check(normal.Directories.Contains("/dav/Qingjian/backups/") && normal.Files.Count == 1 && normal.Files.Values.Single().SequenceEqual(new byte[] { 3, 7 }), "Nested target created and test file removed without changing preexisting files");
        Check(normal.Calls.Last().StartsWith("GET ") && normal.Calls.Count(x => x.StartsWith("DELETE ")) == 1, "Successful verification confirms deletion with another GET");
        foreach (int code in new[] { 401, 403, 404, 405, 429, 507, 503, 302 })
        {
            Server server = new Server { Before = (r, t) => Done(Server.Reply(code, "private-server-body fixture-password")) };
            result = Run(server);
            Check(!result.Success && result.Message.Contains(code.ToString()) && server.Calls.Count == 1 && !result.Message.Contains("fixture-password"), "HTTP " + code + " stops validation without mutation or private response text");
        }
        foreach (string body in new[] { "<html>login</html>", "<!DOCTYPE x [<!ENTITY a SYSTEM 'file:///private'>]><x>&a;</x>", "<d:multistatus xmlns:d='DAV:'/>" })
        { Server server = new Server { Before = (r, t) => Done(Server.Reply(207, body)) }; result = Run(server); Check(!result.Success && server.Calls.Count == 1, "Invalid or unsafe XML cannot pass WebDAV directory validation"); }
        Server different = new Server { Before = (r, t) => Done(Server.Collection("/other/")) };
        Check(!Run(different).Success, "A different resource in multistatus does not validate requested directory");
        Server deniedProperties = new Server { Before = (r, t) => Done(Server.Reply(207, "<d:multistatus xmlns:d='DAV:'><d:response><d:href>/dav/</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype></d:prop><d:status>HTTP/1.1 403 Forbidden</d:status></d:propstat></d:response></d:multistatus>")) };
        Check(!Run(deniedProperties).Success, "A 207 response with denied properties is not accepted");
        Server html = new Server { Before = (r, t) => Done(Server.Reply(200, "<html>login</html>")) };
        Check(!Run(html).Success, "A reachable login webpage is not a valid WebDAV server");
        Server oversized = new Server { Before = (r, t) => Done(Server.Reply(207, new string('x', 70000))) };
        Check(!Run(oversized).Success, "Oversized response is stopped at the configured read limit");
        Server readonlyServer = new Server { Before = (r, t) => Done(r.Method.Method == "PUT" ? Server.Reply(403) : null) };
        result = Run(readonlyServer); Check(!result.Success && result.Message.Contains("上传") && !readonlyServer.Calls.Any(x => x.StartsWith("DELETE ")), "Read-only server fails upload without deleting anything");
        Server cannotCreate = new Server { Before = (r, t) => Done(r.Method.Method == "MKCOL" ? Server.Reply(403) : null) };
        Check(!Run(cannotCreate).Success && !cannotCreate.Calls.Any(x => x.StartsWith("PUT ")), "Denied directory creation stops before upload");
        Server mismatch = new Server(); mismatch.Before = (r, t) => Done(r.Method.Method == "GET" && mismatch.Files.Count > 0 ? Server.Reply(200, "wrong content") : null);
        result = Run(mismatch); Check(!result.Success && result.Message.Contains("不一致") && mismatch.Files.Count == 0 && result.CleanupWarning == null, "Wrong read-back content fails integrity check and still cleans uploaded test file");
        Server readDenied = new Server(); readDenied.Before = (r, t) => Done(r.Method.Method == "GET" && readDenied.Files.Count > 0 ? Server.Reply(403) : null);
        result = Run(readDenied); Check(!result.Success && readDenied.Files.Count == 0, "Read permission failure still cleans a confirmed upload");
        Server deleteDenied = new Server { Before = (r, t) => Done(r.Method.Method == "DELETE" ? Server.Reply(403) : null) };
        result = Run(deleteDenied); Check(!result.Success && result.CleanupWarning.Contains("qingjian-verify-") && !result.CleanupWarning.Contains("fixture-password") && deleteDenied.Files.Count == 1, "Cleanup failure displays exact temporary file path without claiming success");
        Server pretendDelete = new Server { Before = (r, t) => Done(r.Method.Method == "DELETE" ? Server.Reply(204) : null) };
        result = Run(pretendDelete); Check(!result.Success && result.CleanupWarning != null, "DELETE success status with file still present does not pass verification");
        Server collision = new Server { Before = (r, t) => Done(r.Method.Method == "PUT" ? Server.Reply(412) : null) };
        Check(!Run(collision).Success && !collision.Calls.Any(x => x.StartsWith("DELETE ")), "Conditional upload collision never deletes the conflicting file");
        using (CancellationTokenSource stop = new CancellationTokenSource())
        {
            Server interrupted = new Server(); interrupted.Before = async (r, t) =>
            {
                if (r.Method.Method != "PUT") return null;
                interrupted.Files[r.RequestUri.AbsolutePath] = await r.Content.ReadAsByteArrayAsync(); stop.Cancel(); t.ThrowIfCancellationRequested(); return null;
            };
            result = Run(interrupted, stop.Token); Check(result.Cancelled && interrupted.Files.Count == 0 && result.CleanupWarning == null, "Cancellation after server accepts PUT uses a fresh token to identify and clean its own marker");
        }
        using (CancellationTokenSource stop = new CancellationTokenSource())
        { stop.Cancel(); Server server = new Server(); result = Run(server, stop.Token); Check(result.Cancelled && server.Calls.Count == 0, "Cancelled validation sends no new requests"); }
        Server slow = new Server { Before = async (r, t) => { await Task.Delay(5000, t); return null; } };
        result = Run(slow); Check(!result.Success && result.Message.Contains("秒") && !result.Cancelled, "Request timeout gives actionable failure instead of hanging");
        Server stalled = new Server { Before = (r, t) => Done(new HttpResponseMessage((HttpStatusCode)207) { Content = new StreamContent(new StalledStream()) }) };
        Task<WebDavResult> stalledTask = new WebDavVerifier(() => stalled, TimeSpan.FromMilliseconds(100)).VerifyAsync(Options(), null, CancellationToken.None);
        Check(stalledTask.Wait(2000) && !stalledTask.Result.Success && stalledTask.Result.Message.Contains("秒"), "Response body timeout closes streams that ignore cancellation tokens");
        Server network = new Server { Before = (r, t) => { throw new HttpRequestException("private password fixture-password"); } };
        result = Run(network); Check(!result.Success && !result.Message.Contains("fixture-password"), "Network exceptions cannot leak credential text into user errors");
        AppSettings saved = new AppSettings { WebDavUrl = Options().Url, WebDavUser = "account" }; saved.WebDavSecret = WebDavPassword.Protect(saved, "fixture-secret-密码");
        string root = Path.Combine(parent, "webdav-credentials"); SettingsStore store = new SettingsStore(root); store.Save(saved); SettingsStore reload = new SettingsStore(root); reload.Load();
        Check(WebDavPassword.Read(reload.Current) == "fixture-secret-密码" && !File.ReadAllText(store.FilePath).Contains("fixture-secret"), "Windows user protected credentials survive settings reload without plaintext storage");
        AppSettings changed = saved.Copy(); changed.WebDavUrl = "https://another.invalid/dav/"; Check(Reject(() => WebDavPassword.Read(changed)), "Saved password is bound to exact server scope");
        changed = saved.Copy(); changed.WebDavUser = "another-account"; Check(Reject(() => WebDavPassword.Read(changed)), "Saved password is bound to account");
        changed = saved.Copy(); changed.WebDavSecret = "broken"; Check(Reject(() => WebDavPassword.Read(changed)), "Corrupt saved credentials require re-entry");
        saved.WebDavSecret = ""; store.Save(saved); reload.Load(); Check(WebDavPassword.Read(reload.Current) == "", "Forgetting password removes it from active settings");
        return count;
    }
}
