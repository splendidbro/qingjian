using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Qingjian
{
    [DataContract]
    public sealed class Todo
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string Text = "";
        [DataMember] public bool Done;
        [DataMember] public DateTime? DueDate;
        [DataMember] public DateTime? CompletedAt;
        [DataMember] public bool TextCollapsed;
        [DataMember] public DateTime? ReminderAt;
        [DataMember] public string Repeat = "none";
        [DataMember] public int RepeatDay;
        [DataMember] public long RepeatMask;
        [DataMember] public DateTime? SnoozeUntil;
        [DataMember] public bool ReminderPending;
        [DataMember] public int Quadrant;

        public void ClearReminder()
        { ReminderAt = null; SnoozeUntil = null; ReminderPending = false; Repeat = "none"; RepeatDay = 0; RepeatMask = 0; }
        public void SetDone(bool value) { SetDone(value, DateTime.Now); }
        public void SetDone(bool value, DateTime now)
        {
            // Only a new completion has a known time. Never invent one for old completed items.
            if (value && !Done) CompletedAt = now;
            if (!value) CompletedAt = null;
            Done = value; if (value) ClearReminder();
        }
    }

    [DataContract]
    public sealed class NoteCategory
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string Name = "";
    }

    [DataContract]
    public sealed class NoteAttachment
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string FileName = "";
        [DataMember] public int Width;
        [DataMember] public int Height;
        [DataMember] public DateTime Created = DateTime.Now;
    }

    [DataContract]
    public sealed class Note
    {
        [DataMember] public string Id = Guid.NewGuid().ToString("N");
        [DataMember] public string Title = "新便签";
        [DataMember] public string Body = "";
        [DataMember] public string Kind = "note";
        [DataMember] public string Color = "cream";
        [DataMember] public string CategoryId = "";
        [DataMember] public List<Todo> Todos = new List<Todo>();
        [DataMember] public List<RemovedTodo> RemovedTodos = new List<RemovedTodo>();
        [DataMember] public List<NoteAttachment> Attachments = new List<NoteAttachment>();
        [DataMember] public bool CompletedExpanded;
        [DataMember] public int TextSize;
        [DataMember] public int LineSpacing = 155;
        [DataMember] public bool Dense;
        [DataMember] public bool Deleted;
        [DataMember] public bool ListPinned;
        [DataMember] public bool Floating;
        [DataMember] public bool Pinned = true;
        [DataMember] public bool EdgeHide = true;
        [DataMember] public long DockOrder;
        [DataMember] public int Transparency;
        [DataMember] public double X = 160;
        [DataMember] public double Y = 140;
        [DataMember] public double Width = 300;
        [DataMember] public double Height = 320;
        [DataMember] public DateTime Created = DateTime.Now;
        [DataMember] public DateTime Updated = DateTime.Now;
        [DataMember] public DateTime? ReminderAt;
        [DataMember] public string Repeat = "none";
        [DataMember] public int RepeatDay;
        [DataMember] public long RepeatMask;
        [DataMember] public DateTime? SnoozeUntil;
        [DataMember] public bool ReminderPending;
        [DataMember] public int Quadrant;

        public string DisplayTitle { get { return string.IsNullOrWhiteSpace(Title) ? "无标题便签" : Title; } }
        public string Preview { get { return Kind == "todo" ? string.Join(" · ", Todos.Where(t => !t.Done).Take(3).Select(t => t.Text)) : Body.Replace("\r", " ").Replace("\n", " "); } }
        public bool IsDue(DateTime now)
        {
            return !Deleted && !ReminderPending && (SnoozeUntil.HasValue ? SnoozeUntil.Value <= now : ReminderAt.HasValue && ReminderAt.Value <= now);
        }
        public void Dismiss(DateTime now)
        {
            if (ReminderAt.HasValue) ReminderAt = Schedule.Next(ReminderAt.Value, Repeat, RepeatDay, now, RepeatMask);
            SnoozeUntil = null;
            ReminderPending = false;
        }
    }

    public static class Schedule
    {
        public static bool ValidRepeat(string repeat)
        { return new[] { "none", "daily", "weekdays", "weekly", "monthly", "weekly_multi", "monthly_multi", "interval_days", "yearly", "lunar_yearly" }.Contains(repeat); }
        public static bool ValidMask(string repeat, long mask)
        { return repeat == "weekly_multi" ? mask > 0 && mask <= 127 : repeat == "monthly_multi" ? mask > 0 && mask <= 0xffffffffL : mask == 0; }
        public static DateTime? Selected(DateTime start, string repeat, long mask, bool inclusive)
        {
            if (!ValidMask(repeat, mask)) throw new InvalidDataException("请选择有效的重复日期。");
            if (repeat == "weekly_multi")
            {
                for (int offset = inclusive ? 0 : 1; offset <= 7; offset++)
                {
                    if ((DateTime.MaxValue.Date - start.Date).TotalDays < offset) return null;
                    DateTime candidate = start.AddDays(offset);
                    if ((mask & (1L << (((int)candidate.DayOfWeek + 6) % 7))) != 0) return candidate;
                }
                return null;
            }
            DateTime month = new DateTime(start.Year, start.Month, 1);
            for (int step = 0; step < 13; step++)
            {
                int last = DateTime.DaysInMonth(month.Year, month.Month);
                for (int day = 1; day <= last; day++)
                {
                    if ((mask & (1L << (day - 1))) == 0 && !(day == last && (mask & (1L << 31)) != 0)) continue;
                    DateTime candidate = month.AddDays(day - 1).Add(start.TimeOfDay);
                    if (candidate > start || inclusive && candidate == start) return candidate;
                }
                if (month.Year == 9999 && month.Month == 12) return null;
                month = month.AddMonths(1);
            }
            return null;
        }
        public static DateTime OnWeekday(DateTime date)
        {
            while (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday) date = date.AddDays(1);
            return date;
        }
        public static DateTime? Next(DateTime due, string repeat, int day, DateTime now)
        { return Next(due, repeat, day, now, 0); }
        public static DateTime? Next(DateTime due, string repeat, int day, DateTime now, long mask)
        {
            if (repeat == "none") return null;
            if (repeat == "weekly_multi" || repeat == "monthly_multi")
            {
                if (due > now) return Selected(due, repeat, mask, true);
                DateTime start = now.Date.Add(due.TimeOfDay);
                return Selected(start, repeat, mask, start > now);
            }
            if (due > now) return due;
            if (repeat == "weekdays")
            {
                DateTime nextWeekday = now.Date.Add(due.TimeOfDay);
                if (nextWeekday <= now) nextWeekday = nextWeekday.AddDays(1);
                return OnWeekday(nextWeekday);
            }
            if (repeat == "daily" || repeat == "weekly" || repeat == "interval_days")
            {
                int interval = repeat == "weekly" ? 7 : repeat == "interval_days" ? Math.Max(2, Math.Min(365, day)) : 1;
                int steps = (int)Math.Floor((now - due).TotalDays / interval) + 1;
                return due.AddDays((double)steps * interval);
            }
            if (repeat == "yearly")
            {
                int wantedMonth = day >= 101 && day <= 1231 ? Math.Max(1, Math.Min(12, day / 100)) : due.Month;
                int wantedDayY = day >= 101 && day <= 1231 ? Math.Max(1, Math.Min(31, day % 100)) : due.Day;
                int year = now.Year;
                DateTime nextY = new DateTime(year, wantedMonth, Math.Min(wantedDayY, DateTime.DaysInMonth(year, wantedMonth))).Add(due.TimeOfDay);
                if (nextY <= now)
                {
                    if (year >= 9999) return null;
                    year++;
                    nextY = new DateTime(year, wantedMonth, Math.Min(wantedDayY, DateTime.DaysInMonth(year, wantedMonth))).Add(due.TimeOfDay);
                }
                return nextY;
            }
            if (repeat == "lunar_yearly") return LunarSchedule.NextAfter(due, day, now);
            if (repeat != "monthly") throw new InvalidDataException("未知的重复提醒类型。");
            int wantedDay = day < 1 || day > 31 ? due.Day : day;
            int months = (now.Year - due.Year) * 12 + now.Month - due.Month;
            DateTime month = new DateTime(due.Year, due.Month, 1).AddMonths(months);
            DateTime next = month.AddDays(Math.Min(wantedDay, DateTime.DaysInMonth(month.Year, month.Month)) - 1).Add(due.TimeOfDay);
            if (next <= now)
            {
                month = month.AddMonths(1);
                next = month.AddDays(Math.Min(wantedDay, DateTime.DaysInMonth(month.Year, month.Month)) - 1).Add(due.TimeOfDay);
            }
            return next;
        }
        public static string Label(string repeat)
        {
            return repeat == "interval_days" ? "每隔 N 天" : repeat == "yearly" ? "每年" : repeat == "lunar_yearly" ? "每年（农历）" : repeat == "weekly_multi" ? "每周多选" : repeat == "monthly_multi" ? "每月多选" : repeat == "daily" ? "每天" : repeat == "weekdays" ? "工作日（周一至周五）" : repeat == "weekly" ? "每周" : repeat == "monthly" ? "每月" : "单次";
        }
        public static string Describe(string repeat, long mask, int day = 0)
        {
            if (repeat == "interval_days") return "每 " + Math.Max(2, Math.Min(365, day)) + " 天";
            if (repeat == "yearly" && day >= 101 && day <= 1231) return "每年 " + (day / 100) + " 月 " + (day % 100) + " 日";
            if (repeat == "lunar_yearly") return day >= 101 ? LunarSchedule.DescribeCode(day) : "每年农历";
            if (repeat != "weekly_multi" && repeat != "monthly_multi") return Label(repeat);
            List<string> days = new List<string>();
            string[] week = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };
            int count = repeat == "weekly_multi" ? 7 : 32;
            for (int i = 0; i < count; i++) if ((mask & (1L << i)) != 0) days.Add(count == 7 ? week[i] : i == 31 ? "月底" : (i + 1) + "日");
            return Label(repeat) + " · " + (days.Count > 8 ? "已选 " + days.Count + " 项" : string.Join("、", days));
        }
    }

    [DataContract]
    public sealed class Document
    {
        [DataMember] public int Version = 1;
        [DataMember] public List<Note> Notes = new List<Note>();
        [DataMember] public List<NoteCategory> Categories = new List<NoteCategory>();
        [DataMember] public CombinationState Combination = new CombinationState();
        [DataMember] public NoteAppearance DefaultAppearance;
        [DataMember] public List<string> RecentColors = new List<string>();
    }

    public sealed class Store
    {
        public const int MaxSnapshotBytes = 32 * 1024 * 1024;
        public readonly string DirectoryPath;
        public string FilePath { get { return Path.Combine(DirectoryPath, "notes.json"); } }
        public Document Data = new Document();
        public string RecoveryMessage;
        public event Action<object> Changed;
        public bool Dirty;

        public Store(string directory) { DirectoryPath = Path.GetFullPath(directory); }
        public void Load()
        {
            Directory.CreateDirectory(DirectoryPath);
            if (!File.Exists(FilePath)) return;
            try { Data = Read(FilePath); }
            catch (Exception ex)
            {
                string backup = FilePath + ".bak";
                Document recovered = null;
                try { if (File.Exists(backup)) recovered = Read(backup); } catch { }
                string quarantine = FilePath + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                // Never overwrite data that could not be read. Preserve it before allowing saves.
                File.Copy(FilePath, quarantine, false);
                if (recovered == null) throw new InvalidDataException("便签文件无法读取，原文件已保留：\n" + quarantine + "\n请使用有效备份恢复。\n" + ex.Message, ex);
                Data = recovered;
                RecoveryMessage = "主文件异常，已从上一次保存的备份恢复。原文件保存在：\n" + quarantine;
                Dirty = true;
            }
            foreach (Note note in Data.Notes)
            {
                note.ReminderPending = false;
                foreach (Todo todo in note.Todos) todo.ReminderPending = false;
            }
        }
        public static Document Read(string path)
        {
            CheckSnapshotSize(new FileInfo(path).Length);
            Document doc;
            using (FileStream stream = File.OpenRead(path)) doc = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            Validate(doc);
            return doc;
        }
        public byte[] Snapshot()
        {
            using (MemoryStream stream = new MemoryStream()) { Serialize(stream, Data); return stream.ToArray(); }
        }
        public static Document ReadSnapshot(byte[] bytes)
        {
            if (bytes == null) throw new InvalidDataException("备份内容为空。");
            CheckSnapshotSize(bytes.Length);
            Document doc;
            using (MemoryStream stream = new MemoryStream(bytes)) doc = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
            Validate(doc); return doc;
        }
        public static void Validate(Document doc)
        {
            if (doc == null || doc.Version != 1 || doc.Notes == null || doc.Notes.Count > 10000) throw new InvalidDataException("不是受支持的轻笺备份文件。");
            doc.Combination = doc.Combination ?? new CombinationState(); doc.Combination.Normalize();
            if (doc.DefaultAppearance != null) doc.DefaultAppearance.Normalize();
            doc.RecentColors = (doc.RecentColors ?? new List<string>()).Where(x => { string hex; return AppearanceColors.TryHex(x, out hex); }).Select(AppearanceColors.Hex).Distinct().Take(8).ToList();
            List<NoteCategory> cleanCategories = new List<NoteCategory>();
            HashSet<string> categoryIds = new HashSet<string>();
            HashSet<string> categoryNames = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach (NoteCategory cat in doc.Categories ?? new List<NoteCategory>())
            {
                if (cat == null) continue;
                string name = (cat.Name ?? "").Trim();
                if (name.Length == 0) continue;
                if (name.Length > 40) name = name.Substring(0, 40);
                string cid = string.IsNullOrEmpty(cat.Id) ? Guid.NewGuid().ToString("N") : cat.Id;
                if (cleanCategories.Count < 100 && categoryIds.Add(cid) && categoryNames.Add(name))
                    cleanCategories.Add(new NoteCategory { Id = cid, Name = name });
            }
            doc.Categories = cleanCategories;
            HashSet<string> ids = new HashSet<string>();
            foreach (Note n in doc.Notes)
            {
                if (n == null || string.IsNullOrEmpty(n.Id) || !ids.Add(n.Id)) throw new InvalidDataException("便签标识无效或重复。");
                if (n.Kind != "note" && n.Kind != "todo") throw new InvalidDataException("便签类型无效。");
                if (!Schedule.ValidRepeat(n.Repeat)) throw new InvalidDataException("重复提醒类型无效。");
                if (!Schedule.ValidMask(n.Repeat, n.RepeatMask)) throw new InvalidDataException("便签重复日期无效。");
                n.Title = n.Title ?? ""; n.Body = n.Body ?? "";
                n.CategoryId = !string.IsNullOrEmpty(n.CategoryId) && categoryIds.Contains(n.CategoryId) ? n.CategoryId : "";
                n.Todos = n.Todos ?? new List<Todo>();
                n.RemovedTodos = n.RemovedTodos ?? new List<RemovedTodo>();
                n.Attachments = (n.Attachments ?? new List<NoteAttachment>())
                    .Where(a => a != null && !string.IsNullOrEmpty(a.Id) && !string.IsNullOrEmpty(a.FileName) && !a.FileName.Contains("..") && !a.FileName.Contains("/") && !a.FileName.Contains("\\"))
                    .Take(20).ToList();
                if (n.RemovedTodos.Count > Checklist.UndoLimit || n.RemovedTodos.Any(r => r == null || r.Item == null || r.Index < 0 || r.Index > 10000)) throw new InvalidDataException("待办撤销记录无效。");
                if (n.Todos.Count > 10000 || n.Todos.Any(t => t == null)) throw new InvalidDataException("待办数据无效。");
                HashSet<string> todoIds = new HashSet<string>();
                foreach (Todo t in n.Todos.Concat(n.RemovedTodos.Select(r => r.Item)))
                {
                    t.Text = t.Text ?? ""; if (string.IsNullOrEmpty(t.Id)) t.Id = Guid.NewGuid().ToString("N");
                    if (!todoIds.Add(t.Id)) throw new InvalidDataException("同一清单中的待办标识重复。");
                    // DataContract deserialization does not run field initializers.
                    t.Repeat = t.Repeat ?? "none";
                    if (!Schedule.ValidRepeat(t.Repeat)) throw new InvalidDataException("待办重复提醒类型无效。");
                    if (!Schedule.ValidMask(t.Repeat, t.RepeatMask)) throw new InvalidDataException("待办重复日期无效。");
                    if (t.DueDate.HasValue) t.DueDate = t.DueDate.Value.Date;
                    if (t.Quadrant < 0 || t.Quadrant > 4) t.Quadrant = 0;
                    if (!t.Done) t.CompletedAt = null;
                    if (t.Done) t.ClearReminder();
                }
                n.Color = AppearanceColors.Normalize(n.Color);
                n.Transparency = Math.Max(0, Math.Min(85, n.Transparency));
                n.DockOrder = Math.Max(0, Math.Min(1000000000L, n.DockOrder));
                if (n.TextSize != 0) n.TextSize = Math.Max(12, Math.Min(24, n.TextSize));
                if (!new[] { 125, 155, 185 }.Contains(n.LineSpacing)) n.LineSpacing = 155;
                n.Width = Finite(n.Width) ? Math.Max(220, Math.Min(1200, n.Width)) : 300;
                n.Height = Finite(n.Height) ? Math.Max(140, Math.Min(1200, n.Height)) : 320;
                if (!Finite(n.X)) n.X = 160;
                if (!Finite(n.Y)) n.Y = 140;
            }
        }
        static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
        public Note Add(string kind)
        {
            Note note = new Note { Kind = kind, Title = kind == "todo" ? "新的待办清单" : "新便签", Color = kind == "todo" ? "sage" : "cream" };
            if (Data.DefaultAppearance != null) Data.DefaultAppearance.Apply(note);
            Data.Notes.Insert(0, note); Touch(this, note); return note;
        }
        public NoteCategory AddCategory(string rawName)
        {
            string name = (rawName ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("分类名称不能为空。");
            if (name.Length > 40) throw new ArgumentException("分类名称最多 40 个字符。");
            if (Data.Categories == null) Data.Categories = new List<NoteCategory>();
            if (Data.Categories.Count >= 100) throw new InvalidOperationException("最多支持 100 个自定义分类。");
            if (Data.Categories.Any(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                throw new ArgumentException("已存在同名分类。");
            NoteCategory created = new NoteCategory { Name = name };
            Data.Categories.Add(created); Touch(this, null); return created;
        }
        public bool RenameCategory(string id, string rawName)
        {
            if (Data.Categories == null) return false;
            NoteCategory target = Data.Categories.FirstOrDefault(c => c.Id == id);
            if (target == null) return false;
            string name = (rawName ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("分类名称不能为空。");
            if (name.Length > 40) throw new ArgumentException("分类名称最多 40 个字符。");
            if (Data.Categories.Any(c => c.Id != id && string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                throw new ArgumentException("已存在同名分类。");
            if (target.Name == name) return false;
            target.Name = name; Touch(this, null); return true;
        }
        public bool DeleteCategory(string id)
        {
            if (Data.Categories == null) return false;
            int removed = Data.Categories.RemoveAll(c => c.Id == id);
            if (removed == 0) return false;
            foreach (Note n in Data.Notes) if (n.CategoryId == id) n.CategoryId = "";
            Touch(this, null); return true;
        }
        public bool SetNoteCategory(Note note, string categoryId)
        {
            if (note == null || !Data.Notes.Contains(note)) return false;
            string target = string.IsNullOrEmpty(categoryId) ? "" : (Data.Categories != null && Data.Categories.Any(c => c.Id == categoryId) ? categoryId : "");
            if (note.CategoryId == target) return false;
            note.CategoryId = target; Touch(this, note); return true;
        }
        public string CategoryName(string categoryId)
        {
            if (string.IsNullOrEmpty(categoryId) || Data.Categories == null) return "";
            NoteCategory cat = Data.Categories.FirstOrDefault(c => c.Id == categoryId);
            return cat == null ? "" : cat.Name;
        }
        public void SetDefaultAppearance(Note note)
        { if (note == null || note.Deleted) return; Data.DefaultAppearance = NoteAppearance.From(note); Touch(this, null); }
        public int ApplyAppearanceToAll(Note source)
        {
            if (source == null || source.Deleted) return 0;
            NoteAppearance appearance = NoteAppearance.From(source); int count = 0;
            foreach (Note n in Data.Notes.Where(x => !x.Deleted)) { appearance.Apply(n); n.Updated = DateTime.Now; count++; }
            Touch(this, null); return count;
        }
        public void Touch(object source, Note note)
        {
            if (note != null) note.Updated = DateTime.Now;
            Dirty = true;
            Action<object> handler = Changed; if (handler != null) handler(source);
        }
        public void Save()
        {
            if (!Dirty) return;
            Write(FilePath, Data, true);
            Dirty = false;
        }
        static void CheckSnapshotSize(long bytes)
        {
            if (bytes > MaxSnapshotBytes) throw new InvalidDataException("便签或备份的总大小超过 32 MB，未写入新内容。请先复制保留部分文字，减少内容后重试。");
        }
        static void Serialize(Stream stream, Document document)
        {
            new DataContractJsonSerializer(typeof(Document)).WriteObject(stream, document);
            CheckSnapshotSize(stream.Length);
        }
        static void Write(string path, Document doc, bool backup)
        {
            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serialize(stream, doc);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporary, path, backup ? path + ".bak" : null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        public void Export(string path) { Write(path, Data, false); }
        public int PurgeTrash(IEnumerable<Note> requested, object source)
        {
            HashSet<Note> targets = new HashSet<Note>(requested);
            List<Note> kept = Data.Notes.Where(note => !note.Deleted || !targets.Contains(note)).ToList();
            int removed = Data.Notes.Count - kept.Count;
            if (removed == 0) return 0;
            Document candidate = new Document
            {
                Notes = kept, Categories = Data.Categories, Combination = Data.Combination,
                DefaultAppearance = Data.DefaultAppearance, RecentColors = Data.RecentColors
            };
            // Save the new document before removing live entries. A failed write leaves the trash intact.
            Write(FilePath, candidate, true);
            List<string> removedFiles = Data.Notes.Where(note => note.Deleted && targets.Contains(note))
                .SelectMany(note => note.Attachments ?? new List<NoteAttachment>())
                .Select(a => a.FileName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Data.Notes.RemoveAll(note => note.Deleted && targets.Contains(note));
            HashSet<string> liveFiles = new HashSet<string>(Data.Notes.SelectMany(n => n.Attachments ?? new List<NoteAttachment>()).Select(a => a.FileName), StringComparer.OrdinalIgnoreCase);
            foreach (string fileName in removedFiles)
            {
                if (liveFiles.Contains(fileName)) continue;
                try { string p = Path.Combine(DirectoryPath, "attachments", fileName); if (File.Exists(p)) File.Delete(p); } catch { }
            }
            Dirty = false;
            Action<object> handler = Changed;
            if (handler != null) handler(source);
            return removed;
        }
        public int Import(string path)
        {
            CheckSnapshotSize(new FileInfo(path).Length);
            return ImportSnapshot(File.ReadAllBytes(path), true);
        }
        public int ImportSnapshot(byte[] bytes, bool includeReminders)
        {
            Document imported = ReadSnapshot(bytes);
            if (imported.Notes.Count + Data.Notes.Count > 10000) throw new InvalidDataException("导入后便签数量超过 10000 张。");
            List<NoteCategory> mergedCategories = new List<NoteCategory>(Data.Categories ?? new List<NoteCategory>());
            Dictionary<string, string> categoryMap = new Dictionary<string, string>();
            foreach (NoteCategory cat in imported.Categories ?? new List<NoteCategory>())
            {
                NoteCategory existing = mergedCategories.FirstOrDefault(c => string.Equals(c.Name, cat.Name, StringComparison.CurrentCultureIgnoreCase));
                if (existing != null) categoryMap[cat.Id] = existing.Id;
                else if (mergedCategories.Count < 100)
                {
                    NoteCategory added = new NoteCategory { Name = cat.Name };
                    mergedCategories.Add(added); categoryMap[cat.Id] = added.Id;
                }
            }
            // Import as independent copies so an older backup never overwrites newer edits.
            foreach (Note note in imported.Notes)
            {
                note.Id = Guid.NewGuid().ToString("N");
                note.Floating = false; note.ReminderPending = false;
                string mappedCat;
                note.CategoryId = !string.IsNullOrEmpty(note.CategoryId) && categoryMap.TryGetValue(note.CategoryId, out mappedCat) ? mappedCat : "";
                if (!includeReminders) new ReminderTarget(note).Cancel();
                foreach (Todo todo in note.Todos.Concat(note.RemovedTodos.Select(r => r.Item))) { todo.ReminderPending = false; if (!includeReminders) todo.ClearReminder(); }
            }
            Document candidate = new Document { Notes = Data.Notes.Concat(imported.Notes).ToList(), Categories = mergedCategories, DefaultAppearance = Data.DefaultAppearance, RecentColors = Data.RecentColors, Combination = Data.Combination };
            // Persist the complete candidate before mutating shared notes or notifying editors.
            Write(FilePath, candidate, true);
            Data.Categories = mergedCategories;
            Data.Notes.AddRange(imported.Notes); Touch(this, null); Dirty = false; return imported.Notes.Count;
        }
    }
}
