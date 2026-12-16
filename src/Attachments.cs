using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Qingjian
{
    public static class AttachmentStore
    {
        public const long MaxImageBytes = 8 * 1024 * 1024;
        public const int MaxPerNote = 20;
        static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        public static string Folder(string dataDirectory)
        {
            return Path.Combine(Path.GetFullPath(dataDirectory), "attachments");
        }

        public static string SafeFilePath(Store store, NoteAttachment attachment)
        {
            if (store == null || attachment == null || string.IsNullOrEmpty(attachment.FileName)) return null;
            string name = attachment.FileName;
            if (name.Contains("..") || name.Contains("/") || name.Contains("\\")) return null;
            string folder = Folder(store.DirectoryPath);
            string full = Path.GetFullPath(Path.Combine(folder, name));
            if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }

        public static string NormalizeExtension(string ext)
        {
            string value = (ext ?? ".png").Trim().ToLowerInvariant();
            if (!value.StartsWith(".")) value = "." + value;
            return AllowedExtensions.Contains(value) ? value : null;
        }

        public static NoteAttachment SaveBytes(Store store, Note note, byte[] bytes, string extension, int width, int height, object source = null)
        {
            if (store == null || note == null || note.Deleted) throw new InvalidOperationException("当前便签不可添加图片。");
            if (bytes == null || bytes.Length == 0) throw new InvalidDataException("图片内容为空。");
            if (bytes.Length > MaxImageBytes) throw new InvalidDataException("单张图片不能超过 8 MB。");
            if (note.Attachments == null) note.Attachments = new List<NoteAttachment>();
            if (note.Attachments.Count >= MaxPerNote) throw new InvalidOperationException("单张便签最多添加 20 张图片。");
            string ext = NormalizeExtension(extension);
            if (ext == null) throw new InvalidDataException("仅支持 PNG、JPG、BMP、GIF 格式图片。");

            string id = Guid.NewGuid().ToString("N");
            string fileName = id + ext;
            string folder = Folder(store.DirectoryPath);
            Directory.CreateDirectory(folder);
            string dest = Path.Combine(folder, fileName);
            string temp = dest + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (FileStream fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                File.Move(temp, dest);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }

            NoteAttachment attachment = new NoteAttachment
            {
                Id = id,
                FileName = fileName,
                Width = Math.Max(0, width),
                Height = Math.Max(0, height),
                Created = DateTime.Now
            };
            note.Attachments.Add(attachment);
            store.Touch(source, note);
            return attachment;
        }

        public static bool Remove(Store store, Note note, NoteAttachment attachment, object source = null)
        {
            if (store == null || note == null || note.Deleted || attachment == null || note.Attachments == null) return false;
            if (!note.Attachments.Remove(attachment)) return false;
            bool referencedElsewhere = store.Data.Notes.Any(n => n.Attachments != null && n.Attachments.Any(a => string.Equals(a.FileName, attachment.FileName, StringComparison.OrdinalIgnoreCase)));
            if (!referencedElsewhere)
            {
                string path = SafeFilePath(store, attachment);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    try { File.Delete(path); } catch { }
                }
            }
            store.Touch(source, note);
            return true;
        }
    }
}
