using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace Qingjian
{
    public sealed class WebDavOptions
    {
        public string Url, User, Password, Folder;
        public Uri Endpoint()
        {
            Uri uri;
            if (!Uri.TryCreate((Url ?? "").Trim(), UriKind.Absolute, out uri) || uri.Scheme != "https" || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
                throw new ArgumentException("服务器地址请使用 HTTPS，账号和密码单独填写；地址不能带查询参数或片段。");
            return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        }
        public string[] Segments()
        {
            string value = (Folder ?? "").Trim();
            string[] parts = value.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (value.Length > 512 || value.StartsWith("/") || value.IndexOfAny(new[] { '\\', '%', '?', '#', ':' }) >= 0 || value.Any(char.IsControl) || parts.Length > 16 || parts.Any(p => p == "." || p == ".."))
                throw new ArgumentException("远程目录请填写相对路径，例如 Qingjian/backups；不要使用 ..、% 或网址符号。");
            return parts;
        }
        public void Validate()
        {
            Endpoint();
            if (Segments().Length == 0) throw new ArgumentException("请填写独立的远程目录，例如 Qingjian。");
            if (string.IsNullOrWhiteSpace(User) || User.Contains(":") || User.Any(char.IsControl)) throw new ArgumentException("请填写有效账号，账号不能包含冒号或换行。");
            if (string.IsNullOrEmpty(Password)) throw new ArgumentException("请输入密码或应用专用密码。");
        }
        public Uri Target()
        { Uri uri = Endpoint(); foreach (string part in Segments()) uri = new Uri(uri, Uri.EscapeDataString(part) + "/"); return uri; }
    }

    public static class WebDavPassword
    {
        static byte[] Entropy(AppSettings settings)
        { return Encoding.UTF8.GetBytes("Qingjian.WebDAV.v1\n" + new WebDavOptions { Url = settings.WebDavUrl }.Endpoint().AbsoluteUri + "\n" + settings.WebDavUser.Trim()); }
        public static string Protect(AppSettings settings, string password)
        {
            if (string.IsNullOrEmpty(password)) return "";
            byte[] bytes = Encoding.UTF8.GetBytes(password);
            try { return Convert.ToBase64String(ProtectedData.Protect(bytes, Entropy(settings), DataProtectionScope.CurrentUser)); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }
        public static string Read(AppSettings settings)
        {
            if (string.IsNullOrEmpty(settings.WebDavSecret)) return "";
            byte[] bytes = ProtectedData.Unprotect(Convert.FromBase64String(settings.WebDavSecret), Entropy(settings), DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(bytes); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }
    }

    public sealed class WebDavResult
    {
        public bool Success, Cancelled;
        public string Message, CleanupWarning;
    }
    public interface IWebDavVerifier
    { Task<WebDavResult> VerifyAsync(WebDavOptions options, IProgress<string> progress, CancellationToken cancel); }

    public sealed class WebDavVerifier : IWebDavVerifier
    {
        readonly Func<HttpMessageHandler> handlerFactory;
        readonly TimeSpan requestTimeout;
        public WebDavVerifier() : this(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false }, TimeSpan.FromSeconds(15)) { }
        internal WebDavVerifier(Func<HttpMessageHandler> factory, TimeSpan timeout) { handlerFactory = factory; requestTimeout = timeout; }
        internal sealed class Reply { public int Code; public byte[] Body; public string ETag; }
        sealed class DavException : Exception { public DavException(string text) : base(text) { } }
        internal static readonly byte[] Properties = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><d:propfind xmlns:d=\"DAV:\"><d:prop><d:resourcetype/></d:prop></d:propfind>");
        static void Report(IProgress<string> progress, string text) { if (progress != null) progress.Report(text); }

        internal async Task<Reply> Send(HttpClient client, string method, Uri uri, byte[] body, CancellationToken cancel, int limit = 65536, string depth = "0", string etag = null)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), uri))
            {
                timeout.CancelAfter(requestTimeout);
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                if (method == "PROPFIND") request.Headers.Add("Depth", depth);
                if (method == "PUT") request.Headers.TryAddWithoutValidation("If-None-Match", "*");
                if (etag != null) request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(etag));
                if (body != null) { request.Content = new ByteArrayContent(body); request.Content.Headers.ContentType = new MediaTypeHeaderValue(method == "PROPFIND" ? "application/xml" : "text/plain"); }
                try
                {
                    using (HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                    {
                        int code = (int)response.StatusCode;
                        // Error bodies can contain private server details; never display or retain them.
                        if (!((method == "GET" && code == 200) || (method == "PROPFIND" && code == 207))) return new Reply { Code = code, Body = new byte[0] };
                        // Some .NET Framework response streams ignore cancellation during ReadAsync.
                        // Closing the response also aborts those pending reads at the same deadline.
                        using (CancellationTokenRegistration abort = timeout.Token.Register(() => response.Dispose()))
                        using (Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (MemoryStream data = new MemoryStream())
                        {
                            byte[] buffer = new byte[4096]; int read;
                            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false)) > 0)
                            { if (data.Length + read > limit) throw new DavException("服务器返回内容超过允许大小，请检查服务器文件或接口地址。"); data.Write(buffer, 0, read); }
                            timeout.Token.ThrowIfCancellationRequested();
                            return new Reply { Code = code, Body = data.ToArray(), ETag = response.Headers.ETag == null ? null : response.Headers.ETag.ToString() };
                        }
                    }
                }
                catch (OperationCanceledException) { if (cancel.IsCancellationRequested) throw; throw new DavException("请求超过 " + requestTimeout.TotalSeconds + " 秒未完成，请检查网络后重试。"); }
                catch (Exception)
                {
                    if (timeout.IsCancellationRequested) { cancel.ThrowIfCancellationRequested(); throw new DavException("请求超过 " + requestTimeout.TotalSeconds + " 秒未完成，请检查网络后重试。"); }
                    throw;
                }
            }
        }
        internal static void Require(Reply reply, params int[] allowed)
        { if (!allowed.Contains(reply.Code)) throw new DavException(StatusError(reply.Code)); }
        static string StatusError(int code)
        {
            string help;
            switch (code)
            {
                case 401: help = "账号或密码未通过验证。坚果云请使用应用专用密码。"; break;
                case 403: help = "服务器拒绝访问，请检查该账号的目录和文件权限。"; break;
                case 404: help = "找不到服务器目录或测试文件，请检查 WebDAV 地址。"; break;
                case 405: case 501: help = "服务器不支持所需操作，请使用 WebDAV 接口地址并检查权限。"; break;
                case 409: help = "父目录不存在或目录冲突，请检查远程目录。"; break;
                case 412: help = "临时文件名冲突，已停止写入，请重新验证。"; break;
                case 423: help = "目标被锁定，请稍后重试。"; break;
                case 429: help = "请求过于频繁，请稍后重试。"; break;
                case 507: case 413: help = "服务器可用空间或配额不足。"; break;
                default: help = code >= 300 && code < 400 ? "服务器要求跳转。请填写最终 HTTPS WebDAV 地址，凭据不会被转发到跳转地址。" : code >= 500 ? "服务器暂时出错，请稍后重试。" : "服务器返回了非预期结果，请确认地址支持 WebDAV。"; break;
            }
            return help + "（HTTP " + code + "）";
        }
        internal static void Collection(Reply reply, Uri expected)
        {
            Require(reply, 207);
            try
            {
                XmlDocument doc = new XmlDocument { XmlResolver = null };
                using (MemoryStream stream = new MemoryStream(reply.Body))
                using (XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65536 })) doc.Load(reader);
                XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable); ns.AddNamespace("d", "DAV:");
                foreach (XmlNode response in doc.SelectNodes("/d:multistatus/d:response", ns))
                {
                    XmlNode href = response.SelectSingleNode("d:href", ns); Uri resource;
                    if (href == null || !Uri.TryCreate(expected, href.InnerText, out resource) || resource.GetLeftPart(UriPartial.Authority) != expected.GetLeftPart(UriPartial.Authority) || resource.Query.Length > 0 || resource.Fragment.Length > 0 || Uri.UnescapeDataString(resource.AbsolutePath).TrimEnd('/') != Uri.UnescapeDataString(expected.AbsolutePath).TrimEnd('/')) continue;
                    foreach (XmlNode prop in response.SelectNodes("d:propstat", ns))
                    {
                        XmlNode status = prop.SelectSingleNode("d:status", ns);
                        if (status != null && status.InnerText.Split(' ').Contains("200") && prop.SelectSingleNode("d:prop/d:resourcetype/d:collection", ns) != null) return;
                    }
                }
            }
            catch (XmlException) { }
            throw new DavException("未取得有效的 WebDAV 目录信息。请检查地址是否指向接口，而非网页登录页面。");
        }
        public async Task<WebDavResult> VerifyAsync(WebDavOptions options, IProgress<string> progress, CancellationToken cancel)
        {
            options.Validate(); Uri directory = options.Endpoint(), file = null;
            byte[] marker = Encoding.UTF8.GetBytes("Qingjian connection test " + Guid.NewGuid().ToString("N"));
            bool mayExist = false, created = false; string stage = "连接与认证";
            WebDavResult result = new WebDavResult();
            using (HttpClient client = new HttpClient(handlerFactory()) { Timeout = Timeout.InfiniteTimeSpan })
            using (CancellationTokenSource overall = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                overall.CancelAfter(TimeSpan.FromSeconds(90));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(options.User.Trim() + ":" + options.Password)));
                client.DefaultRequestHeaders.ExpectContinue = false;
                try
                {
                    Report(progress, "1/5 正在连接并验证账号…");
                    Collection(await Send(client, "PROPFIND", directory, Properties, overall.Token).ConfigureAwait(false), directory);
                    stage = "远程目录"; Report(progress, "2/5 连接通过，正在检查远程目录…");
                    foreach (string part in options.Segments())
                    {
                        directory = new Uri(directory, Uri.EscapeDataString(part) + "/");
                        Reply reply = await Send(client, "PROPFIND", directory, Properties, overall.Token).ConfigureAwait(false);
                        if (reply.Code == 404)
                        {
                            Reply mkdir = await Send(client, "MKCOL", directory, null, overall.Token).ConfigureAwait(false);
                            Require(mkdir, 201, 405); // A concurrent creator may have made this directory already.
                            reply = await Send(client, "PROPFIND", directory, Properties, overall.Token).ConfigureAwait(false);
                        }
                        Collection(reply, directory);
                    }
                    stage = "上传测试"; Report(progress, "3/5 目录可用，正在上传随机测试文件…");
                    file = new Uri(directory, "qingjian-verify-" + Guid.NewGuid().ToString("N") + ".txt");
                    Reply absent = await Send(client, "GET", file, null, overall.Token).ConfigureAwait(false);
                    if (absent.Code == 200) throw new DavException("随机测试文件已存在，未进行覆盖；请重试。");
                    Require(absent, 404);
                    mayExist = true;
                    Reply put = await Send(client, "PUT", file, marker, overall.Token).ConfigureAwait(false);
                    if (put.Code >= 300 && put.Code < 500) mayExist = false;
                    Require(put, 201, 200, 204); created = true;
                    stage = "读取校验"; Report(progress, "4/5 上传通过，正在读取并核对内容…");
                    Reply read = await Send(client, "GET", file, null, overall.Token).ConfigureAwait(false); Require(read, 200);
                    if (!marker.SequenceEqual(read.Body)) throw new DavException("读回内容与上传内容不一致，请检查服务器或代理缓存。");
                    result.Success = true;
                }
                catch (OperationCanceledException) { result.Cancelled = cancel.IsCancellationRequested; result.Message = result.Cancelled ? "已取消验证。" : "验证超过 90 秒，请稍后重试。"; }
                catch (DavException ex) { result.Message = stage + "失败：" + ex.Message; }
                catch (HttpRequestException ex)
                {
                    Exception cause = ex; while (cause.InnerException != null) cause = cause.InnerException;
                    WebException web = ex.InnerException as WebException;
                    result.Message = stage + "失败：" + (cause is System.Security.Authentication.AuthenticationException || (web != null && (web.Status == WebExceptionStatus.TrustFailure || web.Status == WebExceptionStatus.SecureChannelFailure)) ? "HTTPS 证书或安全连接无效，请检查服务器证书。" : "无法完成网络请求，请检查网络、服务器地址与 HTTPS 证书。");
                }
                catch (IOException) { result.Message = stage + "失败：网络连接中断，请重试。"; }
                catch (Exception) { result.Message = stage + "失败：无法完成验证，请检查配置后重试。"; }
                // C# 5 cannot await in finally; all operation errors above converge on this cleanup.
                {
                    if (mayExist && file != null)
                    {
                        Report(progress, "5/5 正在删除测试文件并确认清理…");
                        try
                        {
                            // Cleanup has its own deadline, including when the user cancels an in-flight PUT.
                            using (CancellationTokenSource cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                            {
                                bool needsDelete = created;
                                if (!created)
                                {
                                    Reply probe = await Send(client, "GET", file, null, cleanup.Token).ConfigureAwait(false);
                                    if (probe.Code != 404) { Require(probe, 200); if (!marker.SequenceEqual(probe.Body)) throw new DavException("无法确认临时文件内容，已保留文件。"); needsDelete = true; }
                                }
                                if (needsDelete)
                                {
                                    Require(await Send(client, "DELETE", file, null, cleanup.Token).ConfigureAwait(false), 200, 204, 404);
                                    Require(await Send(client, "GET", file, null, cleanup.Token).ConfigureAwait(false), 404);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            result.Success = false;
                            string reason = ex is DavException ? ex.Message : "网络中断或清理超时。";
                            result.CleanupWarning = "测试文件未确认清理：" + reason + "\n可在网盘中检查此文件：" + file.AbsoluteUri;
                        }
                    }
                }
            }
            if (result.Success) result.Message = "验证成功：连接、目录、上传、读取和删除均通过；测试文件已清理。";
            else if (string.IsNullOrEmpty(result.Message)) result.Message = "读写检查通过，删除检查未通过。";
            return result;
        }
    }
}
