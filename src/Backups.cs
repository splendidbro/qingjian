using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Qingjian
{
    [DataContract]
    public sealed class BackupState
    {
        [DataMember] public string Destination;
        [DataMember] public DateTime? LastAutoCheckUtc;
        [DataMember] public string AutoHash;
        [DataMember] public string AutoFile;
        [DataMember] public DateTime? LastSuccessUtc;
        [DataMember] public string LastFile;
    }
    public sealed class BackupEntry
    {
        public string Path;
        public DateTime CreatedUtc;
        public string Kind;
        public string Label { get { return CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") + "  ·  " + (Kind == "auto" ? "自动" : Kind == "manual" ? "手动" : "恢复前"); } }
    }
    public sealed class BackupResult
    {
        public string Path;
        public bool Skipped;
        public string Warning;
    }

    // Local snapshots use this synchronous destination. CloudBackups owns the asynchronous remote workflow.
    public interface IBackupDestination
    { void Commit(string filename, byte[] snapshot); }
    public sealed class LocalBackupDestination : IBackupDestination
    {
        readonly string directory;
        public LocalBackupDestination(string path) { directory = path; }
        public void Commit(string filename, byte[] snapshot)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, filename), temp = Path.Combine(directory, ".qingjian-" + Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                using (FileStream file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { file.Write(snapshot, 0, snapshot.Length); file.Flush(true); }
                Store.Read(temp);
                if (BackupManager.Hash(File.ReadAllBytes(temp)) != BackupManager.Hash(snapshot)) throw new IOException("备份写入后的校验不一致。");
                File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public sealed class BackupManager
    {
        readonly string dataDirectory, statePath;
        // Published as an immutable replacement after each successful operation. All writes are serialized by Controller.
        public BackupState State { get; private set; }
        public BackupManager(string directory)
        {
            dataDirectory = directory; statePath = Path.Combine(directory, "backup-state.json");
            try { State = JsonFile.Read<BackupState>(statePath) ?? new BackupState(); } catch { State = new BackupState(); }
        }
        public static string Hash(byte[] bytes) { using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", ""); }
        static bool SameDirectory(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        public bool Due(AppSettings s, DateTime utc)
        {
            if (!s.AutoBackup) return false;
            string dir = s.LocalDirectory(dataDirectory);
            return !SameDirectory(State.Destination, dir) || !State.LastAutoCheckUtc.HasValue || State.LastAutoCheckUtc.Value > utc || (utc - State.LastAutoCheckUtc.Value).TotalDays >= s.IntervalDays || string.IsNullOrEmpty(State.AutoFile) || !File.Exists(State.AutoFile);
        }
        public DateTime? NextCheck(AppSettings s)
        { return s.AutoBackup && SameDirectory(State.Destination, s.LocalDirectory(dataDirectory)) && State.LastAutoCheckUtc.HasValue ? (DateTime?)State.LastAutoCheckUtc.Value.AddDays(s.IntervalDays).ToLocalTime() : null; }
        static Regex Pattern(AppSettings s)
        { return new Regex("^qingjian-" + Regex.Escape(s.BackupId) + "-(auto|manual|restore)-(\\d{8}T\\d{9}Z)-[a-f0-9]{8}\\.json$", RegexOptions.CultureInvariant); }
        public List<BackupEntry> List(AppSettings s)
        {
            s.Validate(); string directory = s.LocalDirectory(dataDirectory); List<BackupEntry> result = new List<BackupEntry>();
            if (!Directory.Exists(directory)) return result;
            Regex pattern = Pattern(s);
            foreach (string path in Directory.EnumerateFiles(directory, "qingjian-" + s.BackupId + "-*.json", SearchOption.TopDirectoryOnly))
            {
                Match match = pattern.Match(Path.GetFileName(path)); DateTime stamp;
                if (!match.Success || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 || !DateTime.TryParseExact(match.Groups[2].Value, "yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out stamp)) continue;
                result.Add(new BackupEntry { Path = path, CreatedUtc = stamp, Kind = match.Groups[1].Value });
            }
            return result.OrderByDescending(x => x.CreatedUtc).ThenByDescending(x => x.Path).ToList();
        }
        public BackupResult Run(AppSettings settings, byte[] bytes, string kind, DateTime utc)
        {
            AppSettings s = settings.Copy(); s.Validate(); Store.ReadSnapshot(bytes);
            if (kind != "auto" && kind != "manual" && kind != "restore") throw new ArgumentException("未知备份类型。");
            string dir = s.LocalDirectory(dataDirectory); string hash = Hash(bytes);
            BackupState next = JsonFile.Decode<BackupState>(JsonFile.Encode(State));
            bool same = SameDirectory(next.Destination, dir);
            if (!same) { next = new BackupState { Destination = dir }; }
            BackupResult result = new BackupResult();
            // Check actual bytes too: a missing/corrupted snapshot must never suppress a replacement.
            if (kind == "auto" && same && next.AutoHash == hash && List(s).Any(x => x.Kind == "auto" && x.Path == next.AutoFile))
            {
                try { result.Skipped = Hash(File.ReadAllBytes(next.AutoFile)) == hash; } catch { }
            }
            if (result.Skipped) result.Path = next.AutoFile;
            else
            {
                string filename = "qingjian-" + s.BackupId + "-" + kind + "-" + utc.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json";
                IBackupDestination destination = new LocalBackupDestination(dir); destination.Commit(filename, bytes);
                result.Path = Path.Combine(dir, filename); next.LastSuccessUtc = utc; next.LastFile = result.Path;
            }
            if (kind == "auto") { next.LastAutoCheckUtc = utc; next.AutoHash = hash; next.AutoFile = result.Path; }
            JsonFile.Write(statePath, next); State = next;
            if (kind == "auto" && s.RetentionDays > 0)
            {
                try { Prune(s, utc, result.Path); }
                catch (Exception ex) { result.Warning = "备份已完成，但部分过期快照未清理：" + ex.Message; }
            }
            return result;
        }
        void Prune(AppSettings s, DateTime now, string keep)
        {
            DateTime cutoff = now.AddDays(-s.RetentionDays);
            foreach (BackupEntry entry in List(s).Where(x => x.Kind == "auto" && x.CreatedUtc < cutoff && x.Path != keep))
            {
                // Only directly owned, readable auto snapshots are eligible; manual/safety copies and foreign files stay untouched.
                try { Store.Read(entry.Path); } catch { continue; }
                if (SameDirectory(Path.GetDirectoryName(Path.GetFullPath(entry.Path)), s.LocalDirectory(dataDirectory)) && (File.GetAttributes(entry.Path) & FileAttributes.ReparsePoint) == 0) File.Delete(entry.Path);
            }
        }
    }
}
