using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace Qingjian
{
    public sealed class CloudFile { public byte[] Bytes; public string ETag; }
    public sealed class CloudSnapshotEntry
    {
        public string Name { get; set; }
        public DateTime CreatedUtc { get; set; }
        public bool CurrentDevice { get; set; }
        public string Label
        {
            get
            {
                return CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm") + (CurrentDevice ? "  ·  云端备份" : "  ·  其他设备云端备份");
            }
        }
    }
    public interface ICloudBackupClient : IDisposable
    {
        Task Initialize(CancellationToken cancel);
        Task<CloudFile> Read(string name, CancellationToken cancel);
        Task Write(string name, byte[] bytes, CancellationToken cancel);
        Task<List<string>> List(CancellationToken cancel);
        Task Delete(string name, string etag, CancellationToken cancel);
    }

    public sealed class WebDavBackupClient : ICloudBackupClient
    {
        readonly HttpClient client;
        readonly WebDavVerifier transport;
        readonly WebDavOptions options;
        readonly Uri target;
        public WebDavBackupClient(WebDavOptions value) : this(value, new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false }) { }
        internal WebDavBackupClient(WebDavOptions value, HttpMessageHandler handler)
        {
            value.Validate(); options = value; target = value.Target();
            client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(value.User.Trim() + ":" + value.Password)));
            client.DefaultRequestHeaders.ExpectContinue = false;
            transport = new WebDavVerifier(null, TimeSpan.FromSeconds(60));
        }
        Uri FileUri(string name)
        { if (!Regex.IsMatch(name ?? "", "^[a-z0-9][a-z0-9.-]{0,200}$", RegexOptions.CultureInvariant)) throw new ArgumentException("云端文件名无效。"); return new Uri(target, name); }
        public async Task Initialize(CancellationToken cancel)
        {
            Uri uri = options.Endpoint();
            WebDavVerifier.Collection(await transport.Send(client, "PROPFIND", uri, WebDavVerifier.Properties, cancel).ConfigureAwait(false), uri);
            foreach (string segment in options.Segments())
            {
                uri = new Uri(uri, Uri.EscapeDataString(segment) + "/");
                WebDavVerifier.Reply reply = await transport.Send(client, "PROPFIND", uri, WebDavVerifier.Properties, cancel).ConfigureAwait(false);
                if (reply.Code == 404)
                {
                    WebDavVerifier.Require(await transport.Send(client, "MKCOL", uri, null, cancel).ConfigureAwait(false), 201, 405);
                    reply = await transport.Send(client, "PROPFIND", uri, WebDavVerifier.Properties, cancel).ConfigureAwait(false);
                }
                WebDavVerifier.Collection(reply, uri);
            }
        }
        public async Task<CloudFile> Read(string name, CancellationToken cancel)
        {
            WebDavVerifier.Reply reply = await transport.Send(client, "GET", FileUri(name), null, cancel, Store.MaxSnapshotBytes).ConfigureAwait(false);
            if (reply.Code == 404) return null;
            WebDavVerifier.Require(reply, 200); return new CloudFile { Bytes = reply.Body, ETag = reply.ETag };
        }
        public async Task Write(string name, byte[] bytes, CancellationToken cancel)
        {
            if (await Read(name, cancel).ConfigureAwait(false) != null) throw new IOException("云端文件已存在，已停止上传以避免覆盖。");
            WebDavVerifier.Require(await transport.Send(client, "PUT", FileUri(name), bytes, cancel).ConfigureAwait(false), 201, 200, 204);
        }
        public async Task<List<string>> List(CancellationToken cancel)
        {
            WebDavVerifier.Reply reply = await transport.Send(client, "PROPFIND", target, WebDavVerifier.Properties, cancel, 2 * 1024 * 1024, "1").ConfigureAwait(false);
            WebDavVerifier.Require(reply, 207);
            XmlDocument doc = new XmlDocument { XmlResolver = null };
            using (MemoryStream stream = new MemoryStream(reply.Body))
            using (XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 2 * 1024 * 1024 })) doc.Load(reader);
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable); ns.AddNamespace("d", "DAV:");
            if (doc.DocumentElement == null || doc.DocumentElement.LocalName != "multistatus" || doc.DocumentElement.NamespaceURI != "DAV:") throw new IOException("云端文件列表无效，已跳过清理。");
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlNode response in doc.SelectNodes("/d:multistatus/d:response", ns))
            {
                XmlNode href = response.SelectSingleNode("d:href", ns); Uri uri;
                if (href == null || !Uri.TryCreate(target, href.InnerText, out uri) || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.GetLeftPart(UriPartial.Authority) != target.GetLeftPart(UriPartial.Authority)) continue;
                string basePath = Uri.UnescapeDataString(target.AbsolutePath), path = Uri.UnescapeDataString(uri.AbsolutePath);
                if (!path.StartsWith(basePath, StringComparison.Ordinal)) continue;
                string name = path.Substring(basePath.Length);
                if (!Regex.IsMatch(name, "^[a-z0-9][a-z0-9.-]{0,200}$", RegexOptions.CultureInvariant)) continue;
                foreach (XmlNode prop in response.SelectNodes("d:propstat", ns))
                {
                    XmlNode status = prop.SelectSingleNode("d:status", ns), type = prop.SelectSingleNode("d:prop/d:resourcetype", ns);
                    if (status != null && status.InnerText.Split(' ').Contains("200") && type != null && !type.HasChildNodes) names.Add(name);
                }
            }
            return names.ToList();
        }
        public async Task Delete(string name, string etag, CancellationToken cancel)
        {
            EntityTagHeaderValue version;
            if (!EntityTagHeaderValue.TryParse(etag, out version) || version.IsWeak || version.Tag == "*") throw new IOException("服务器未提供可靠的文件版本标识，已保留旧备份。");
            WebDavVerifier.Require(await transport.Send(client, "DELETE", FileUri(name), null, cancel, 65536, "0", etag).ConfigureAwait(false), 200, 204, 404);
            if (await Read(name, cancel).ConfigureAwait(false) != null) throw new IOException("服务器尚未确认旧备份已删除。");
        }
        public void Dispose() { client.Dispose(); }
    }

    public sealed class CloudBackupManager
    {
        readonly string statePath;
        readonly Func<WebDavOptions, ICloudBackupClient> factory;
        public BackupState State { get; private set; }
        public CloudBackupManager(string dataDirectory, Func<WebDavOptions, ICloudBackupClient> clientFactory = null)
        {
            statePath = Path.Combine(dataDirectory, "webdav-backup-state.json"); factory = clientFactory ?? (o => new WebDavBackupClient(o));
            try { State = JsonFile.Read<BackupState>(statePath) ?? new BackupState(); } catch { State = new BackupState(); }
        }
        static WebDavOptions Options(AppSettings s, string password)
        { return new WebDavOptions { Url = s.WebDavUrl, User = s.WebDavUser, Folder = s.WebDavFolder, Password = password }; }
        static string Destination(AppSettings s) { return Options(s, "").Target().AbsoluteUri + "\n" + s.WebDavUser.Trim(); }
        static Regex Pattern(AppSettings s)
        { return new Regex("^qingjian-" + Regex.Escape(s.BackupId) + "-cloud-auto-(\\d{8}T\\d{9}Z)-[a-f0-9]{32}\\.json$", RegexOptions.CultureInvariant); }
        static readonly Regex AnyPattern = new Regex("^qingjian-([a-z0-9-]+)-cloud-auto-(\\d{8}T\\d{9}Z)-[a-f0-9]{32}\\.json$", RegexOptions.CultureInvariant);
        static DateTime? Stamp(Regex pattern, string name)
        {
            Match match = pattern.Match(name ?? ""); DateTime stamp;
            return match.Success && DateTime.TryParseExact(match.Groups[1].Value, "yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out stamp) ? (DateTime?)stamp : null;
        }
        static WebDavOptions ReadValidatedOptions(AppSettings settings)
        {
            AppSettings s = settings.Copy();
            string password;
            try { password = WebDavPassword.Read(s); } catch { throw new IOException("无法读取已保存的应用密码，请到 WebDAV 页重新输入并保存。"); }
            if (string.IsNullOrEmpty(password)) throw new IOException("尚未在 WebDAV 页保存应用密码。请先填写 WebDAV 配置、勾选记住密码并保存设置。");
            WebDavOptions options = Options(s, password); options.Validate();
            return options;
        }
        public async Task<List<CloudSnapshotEntry>> ListSnapshotsAsync(AppSettings settings, CancellationToken cancel)
        {
            WebDavOptions options = ReadValidatedOptions(settings);
            string localId = settings == null ? "" : (settings.BackupId ?? "");
            using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (ICloudBackupClient client = factory(options))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(60));
                CancellationToken token = deadline.Token;
                try
                {
                    await client.Initialize(token).ConfigureAwait(false);
                    List<string> names = await client.List(token).ConfigureAwait(false);
                    List<CloudSnapshotEntry> entries = new List<CloudSnapshotEntry>();
                    foreach (string name in names.Distinct(StringComparer.Ordinal))
                    {
                        Match m = AnyPattern.Match(name ?? "");
                        DateTime stamp;
                        if (!m.Success || !DateTime.TryParseExact(m.Groups[2].Value, "yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out stamp)) continue;
                        entries.Add(new CloudSnapshotEntry { Name = name, CreatedUtc = stamp, CurrentDevice = string.Equals(m.Groups[1].Value, localId, StringComparison.OrdinalIgnoreCase) });
                    }
                    return entries.OrderByDescending(e => e.CreatedUtc).ThenByDescending(e => e.Name, StringComparer.Ordinal).ToList();
                }
                catch (HttpRequestException) { throw new IOException("网络或 HTTPS 连接失败，请检查服务器地址、网络和证书。"); }
                catch (OperationCanceledException) { if (cancel.IsCancellationRequested) throw; throw new IOException("读取云端备份列表超时，请检查网络后重试。"); }
            }
        }
        public async Task<byte[]> DownloadSnapshotAsync(AppSettings settings, string fileName, CancellationToken cancel)
        {
            if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("未指定云端备份文件名。");
            WebDavOptions options = ReadValidatedOptions(settings);
            using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (ICloudBackupClient client = factory(options))
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(90));
                CancellationToken token = deadline.Token;
                try
                {
                    CloudFile file = await client.Read(fileName, token).ConfigureAwait(false);
                    if (file == null || file.Bytes == null) throw new IOException("云端已找不到该快照文件，可能已被清理或移动。");
                    if (file.Bytes.Length > Store.MaxSnapshotBytes) throw new InvalidDataException("云端快照超过 32 MB 限制。");
                    Store.ReadSnapshot(file.Bytes);
                    return file.Bytes;
                }
                catch (HttpRequestException) { throw new IOException("下载云端快照时网络中断，请稍后重试。"); }
                catch (OperationCanceledException) { if (cancel.IsCancellationRequested) throw; throw new IOException("下载云端快照超时，请检查网络后重试。"); }
            }
        }
        public bool Due(AppSettings s, DateTime now)
        { return s.WebDavAutoBackup && (State.Destination != Destination(s) || !State.LastAutoCheckUtc.HasValue || State.LastAutoCheckUtc.Value > now || (now - State.LastAutoCheckUtc.Value).TotalDays >= s.WebDavIntervalDays || !Stamp(Pattern(s), State.AutoFile).HasValue); }
        public DateTime? NextCheck(AppSettings s)
        { return s.WebDavAutoBackup && State.Destination == Destination(s) && State.LastAutoCheckUtc.HasValue ? (DateTime?)State.LastAutoCheckUtc.Value.AddDays(s.WebDavIntervalDays).ToLocalTime() : null; }
        public async Task<BackupResult> Run(AppSettings settings, byte[] bytes, DateTime now, CancellationToken cancel)
        {
            AppSettings s = settings.Copy(); s.Validate();
            if (!Due(s, now)) return null;
            if (bytes.Length > Store.MaxSnapshotBytes) throw new IOException("快照超过 32 MB，未上传云端。");
            Store.ReadSnapshot(bytes);
            string password;
            try { password = WebDavPassword.Read(s); } catch { throw new IOException("无法读取已保存的应用密码，请到 WebDAV 页重新输入并保存。"); }
            WebDavOptions options = Options(s, password); options.Validate();
            string hash = BackupManager.Hash(bytes), destination = Destination(s); Regex pattern = Pattern(s);
            BackupState next = new BackupState { Destination = destination };
            BackupResult result = new BackupResult();
            using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (ICloudBackupClient client = factory(options))
            {
                deadline.CancelAfter(TimeSpan.FromMinutes(5)); CancellationToken token = deadline.Token;
                try
                {
                    await client.Initialize(token).ConfigureAwait(false);
                    if (State.Destination == destination && State.AutoHash == hash && Stamp(pattern, State.AutoFile).HasValue)
                    {
                        CloudFile previous = await client.Read(State.AutoFile, token).ConfigureAwait(false);
                        result.Skipped = previous != null && BackupManager.Hash(previous.Bytes) == hash;
                    }
                    if (result.Skipped) { result.Path = State.AutoFile; next.LastSuccessUtc = State.LastSuccessUtc; next.LastFile = State.LastFile; }
                    else
                    {
                        result.Path = "qingjian-" + s.BackupId + "-cloud-auto-" + now.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".json";
                        await client.Write(result.Path, bytes, token).ConfigureAwait(false);
                        CloudFile uploaded = await client.Read(result.Path, token).ConfigureAwait(false);
                        if (uploaded == null || BackupManager.Hash(uploaded.Bytes) != hash) throw new IOException("云端读回内容与本地快照不一致，未确认备份成功，也未清理旧备份。");
                        next.LastSuccessUtc = now; next.LastFile = result.Path;
                    }
                    next.AutoFile = result.Path; next.AutoHash = hash; next.LastAutoCheckUtc = now;
                    JsonFile.Write(statePath, next); State = next;
                    if (s.WebDavRetentionDays > 0)
                    {
                        try
                        {
                            List<string> names = (await client.List(token).ConfigureAwait(false)).Where(n => Stamp(pattern, n).HasValue).Distinct().ToList();
                            // Also protect the globally newest name to avoid competing cleaners deleting each other's last copy.
                            string newest = names.OrderByDescending(n => Stamp(pattern, n).Value).ThenByDescending(n => n, StringComparer.Ordinal).FirstOrDefault();
                            foreach (string name in names)
                            {
                                if (name == result.Path || name == newest || Stamp(pattern, name).Value >= now.AddDays(-s.WebDavRetentionDays)) continue;
                                CloudFile old = await client.Read(name, token).ConfigureAwait(false);
                                if (old == null) continue;
                                try { Store.ReadSnapshot(old.Bytes); } catch { continue; }
                                await client.Delete(name, old.ETag, token).ConfigureAwait(false);
                            }
                        }
                        catch (Exception) { result.Warning = "云端备份已确认有效，部分旧备份未清理；将在下次计划检查时重试清理。"; }
                    }
                    return result;
                }
                catch (HttpRequestException) { throw new IOException("网络或 HTTPS 连接失败，请检查服务器地址、网络和证书。"); }
                catch (OperationCanceledException) { if (cancel.IsCancellationRequested) throw; throw new IOException("云端备份超过 5 分钟未完成，请检查网络后重试。"); }
            }
        }
    }
}
