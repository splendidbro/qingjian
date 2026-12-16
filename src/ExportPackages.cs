using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Qingjian
{
    public static class ExportPackages
    {
        public const long MaxPackageBytes = 128 * 1024 * 1024;
        public const int MaxPackageEntries = 2000;

        public static void ExportZip(Store store, string zipPath)
        {
            if (store == null) throw new ArgumentNullException("store");
            string fullZip = Path.GetFullPath(zipPath);
            string temp = fullZip + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                byte[] json = store.Snapshot();
                using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    ZipArchiveEntry notesEntry = archive.CreateEntry("notes.json", CompressionLevel.Optimal);
                    using (Stream entryStream = notesEntry.Open()) entryStream.Write(json, 0, json.Length);

                    HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (Note note in store.Data.Notes)
                    {
                        foreach (NoteAttachment att in note.Attachments ?? new List<NoteAttachment>())
                        {
                            if (!added.Add(att.FileName)) continue;
                            string src = AttachmentStore.SafeFilePath(store, att);
                            if (string.IsNullOrEmpty(src) || !File.Exists(src)) continue;
                            byte[] imgBytes = File.ReadAllBytes(src);
                            if (imgBytes.Length == 0 || imgBytes.Length > AttachmentStore.MaxImageBytes) continue;
                            ZipArchiveEntry imgEntry = archive.CreateEntry("attachments/" + att.FileName, CompressionLevel.NoCompression);
                            using (Stream imgStream = imgEntry.Open()) imgStream.Write(imgBytes, 0, imgBytes.Length);
                        }
                    }
                }
                if (File.Exists(fullZip)) File.Replace(temp, fullZip, null);
                else File.Move(temp, fullZip);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static int ImportZip(Store store, string zipPath, bool includeReminders)
        {
            if (store == null) throw new ArgumentNullException("store");
            FileInfo info = new FileInfo(zipPath);
            if (!info.Exists) throw new FileNotFoundException("找不到备份包文件。", zipPath);
            if (info.Length > MaxPackageBytes) throw new InvalidDataException("备份包体积超过 128 MB 上限。");

            byte[] notesBytes = null;
            Dictionary<string, byte[]> attachments = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long totalExtracted = 0;

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                if (archive.Entries.Count > MaxPackageEntries) throw new InvalidDataException("备份包条目过多。");
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string norm = entry.FullName.Replace('\\', '/');
                    if (norm.EndsWith("/")) continue;
                    if (norm.Contains("..") || norm.StartsWith("/")) throw new InvalidDataException("备份包包含非法路径。");
                    if (entry.Length > Store.MaxSnapshotBytes) throw new InvalidDataException("备份包内单个文件超出大小限制。");
                    totalExtracted += entry.Length;
                    if (totalExtracted > MaxPackageBytes) throw new InvalidDataException("备份包解压后超出 128 MB 上限。");

                    if (string.Equals(norm, "notes.json", StringComparison.OrdinalIgnoreCase))
                    {
                        notesBytes = ReadEntry(entry, Store.MaxSnapshotBytes);
                    }
                    else if (norm.StartsWith("attachments/", StringComparison.OrdinalIgnoreCase))
                    {
                        string fileName = norm.Substring("attachments/".Length);
                        if (fileName.Contains("/") || AttachmentStore.NormalizeExtension(Path.GetExtension(fileName)) == null)
                            continue;
                        byte[] img = ReadEntry(entry, AttachmentStore.MaxImageBytes);
                        if (img.Length > 0) attachments[fileName] = img;
                    }
                }
            }
            if (notesBytes == null) throw new InvalidDataException("备份包中缺少 notes.json。");

            // Validate before writing any attachment files to disk.
            Document preview = Store.ReadSnapshot(notesBytes);
            HashSet<string> needed = new HashSet<string>(
                preview.Notes.SelectMany(n => n.Attachments ?? new List<NoteAttachment>()).Select(a => a.FileName),
                StringComparer.OrdinalIgnoreCase);

            List<string> writtenFiles = new List<string>();
            try
            {
                string folder = AttachmentStore.Folder(store.DirectoryPath);
                foreach (string fileName in needed)
                {
                    byte[] imgBytes;
                    if (!attachments.TryGetValue(fileName, out imgBytes)) continue;
                    Directory.CreateDirectory(folder);
                    string dest = Path.Combine(folder, fileName);
                    if (!File.Exists(dest))
                    {
                        File.WriteAllBytes(dest, imgBytes);
                        writtenFiles.Add(dest);
                    }
                }
                return store.ImportSnapshot(notesBytes, includeReminders);
            }
            catch
            {
                foreach (string created in writtenFiles) { try { if (File.Exists(created)) File.Delete(created); } catch { } }
                throw;
            }
        }

        static byte[] ReadEntry(ZipArchiveEntry entry, long limit)
        {
            using (Stream s = entry.Open())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buffer = new byte[16384];
                int read;
                long total = 0;
                while ((read = s.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > limit) throw new InvalidDataException("备份包内文件超出允许上限。");
                    ms.Write(buffer, 0, read);
                }
                return ms.ToArray();
            }
        }

        public static void ExportMarkdown(Store store, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 轻笺导出");
            sb.AppendLine();
            sb.AppendLine("> 导出时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine();
            foreach (Note n in store.Data.Notes.Where(x => !x.Deleted).OrderByDescending(x => x.ListPinned).ThenByDescending(x => x.Updated))
            {
                sb.AppendLine("## " + n.DisplayTitle);
                List<string> meta = new List<string>();
                meta.Add(n.Kind == "todo" ? "待办清单" : "文字便签");
                string cat = store.CategoryName(n.CategoryId);
                if (cat.Length > 0) meta.Add("分类：" + cat);
                meta.Add("更新：" + n.Updated.ToString("yyyy-MM-dd HH:mm"));
                sb.AppendLine();
                sb.AppendLine("*" + string.Join(" · ", meta) + "*");
                sb.AppendLine();
                if (n.Kind == "todo")
                {
                    foreach (Todo t in n.Todos)
                    {
                        string mark = t.Done ? "- [x] " : "- [ ] ";
                        string extra = "";
                        if (t.Quadrant > 0) extra += " [" + QuadrantName(t.Quadrant) + "]";
                        if (t.DueDate.HasValue) extra += " (截止 " + t.DueDate.Value.ToString("yyyy-MM-dd") + ")";
                        sb.AppendLine(mark + t.Text.Replace("\r\n", " ").Replace("\n", " ") + extra);
                    }
                }
                else
                {
                    sb.AppendLine(n.Body ?? "");
                }
                if (n.Attachments != null && n.Attachments.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("图片附件：" + string.Join(", ", n.Attachments.Select(a => a.FileName)));
                }
                sb.AppendLine();
                sb.AppendLine("---");
                sb.AppendLine();
            }
            WriteUtf8(path, sb.ToString(), false);
        }

        public static void ExportText(Store store, string path)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Note n in store.Data.Notes.Where(x => !x.Deleted).OrderByDescending(x => x.ListPinned).ThenByDescending(x => x.Updated))
            {
                sb.AppendLine("【" + n.DisplayTitle + "】" + (store.CategoryName(n.CategoryId).Length > 0 ? " [" + store.CategoryName(n.CategoryId) + "]" : ""));
                sb.AppendLine("更新：" + n.Updated.ToString("yyyy-MM-dd HH:mm"));
                if (n.Kind == "todo")
                {
                    foreach (Todo t in n.Todos)
                        sb.AppendLine((t.Done ? "[已完成] " : "[待完成] ") + t.Text + (t.DueDate.HasValue ? "（截止 " + t.DueDate.Value.ToString("yyyy-MM-dd") + "）" : ""));
                }
                else sb.AppendLine(n.Body ?? "");
                sb.AppendLine();
                sb.AppendLine("----------------------------------------");
                sb.AppendLine();
            }
            WriteUtf8(path, sb.ToString(), false);
        }

        public static void ExportCsv(Store store, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("便签标题,类型,分类,状态,象限,内容,截止日期,更新时间");
            foreach (Note n in store.Data.Notes.Where(x => !x.Deleted).OrderByDescending(x => x.ListPinned).ThenByDescending(x => x.Updated))
            {
                string cat = store.CategoryName(n.CategoryId);
                string updated = n.Updated.ToString("yyyy-MM-dd HH:mm");
                if (n.Kind == "todo" && n.Todos.Count > 0)
                {
                    foreach (Todo t in n.Todos)
                    {
                        sb.AppendLine(string.Join(",", new[]
                        {
                            Csv(n.DisplayTitle), Csv("待办项"), Csv(cat), Csv(t.Done ? "已完成" : "未完成"),
                            Csv(QuadrantName(t.Quadrant)), Csv(t.Text),
                            Csv(t.DueDate.HasValue ? t.DueDate.Value.ToString("yyyy-MM-dd") : ""), Csv(updated)
                        }));
                    }
                }
                else
                {
                    sb.AppendLine(string.Join(",", new[]
                    {
                        Csv(n.DisplayTitle), Csv(n.Kind == "todo" ? "待办清单" : "文字便签"), Csv(cat), Csv("正常"),
                        Csv(""), Csv(n.Body ?? ""), Csv(""), Csv(updated)
                    }));
                }
            }
            WriteUtf8(path, sb.ToString(), true);
        }

        public static string QuadrantName(int q)
        {
            switch (q)
            {
                case 1: return "重要且紧急";
                case 2: return "重要不紧急";
                case 3: return "紧急不重要";
                case 4: return "不重要不紧急";
                default: return "";
            }
        }

        static string Csv(string value)
        {
            string s = value ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        static void WriteUtf8(string path, string content, bool bom)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, content, new UTF8Encoding(bom));
        }
    }
}
