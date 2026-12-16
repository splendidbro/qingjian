using System;
using System.Collections.Generic;
using System.Linq;

namespace Qingjian
{
    // A common reminder surface keeps whole-note and per-item schedules independent.
    public sealed class ReminderTarget
    {
        public readonly Note Owner;
        public readonly Todo Item;
        public ReminderTarget(Note owner, Todo item = null) { Owner = owner; Item = item; }
        public string Title { get { return Item == null ? Owner.DisplayTitle : string.IsNullOrWhiteSpace(Item.Text) ? "未命名待办" : Item.Text; } }
        public bool Enabled { get { return !Owner.Deleted && (Item == null || Owner.Kind == "todo" && Owner.Todos.Contains(Item) && !Item.Done); } }
        public DateTime? At { get { return Item == null ? Owner.ReminderAt : Item.ReminderAt; } set { if (Item == null) Owner.ReminderAt = value; else Item.ReminderAt = value; } }
        public string Repeat { get { return Item == null ? Owner.Repeat : Item.Repeat; } set { if (Item == null) Owner.Repeat = value; else Item.Repeat = value; } }
        public int Day { get { return Item == null ? Owner.RepeatDay : Item.RepeatDay; } set { if (Item == null) Owner.RepeatDay = value; else Item.RepeatDay = value; } }
        public long Mask { get { return Item == null ? Owner.RepeatMask : Item.RepeatMask; } set { if (Item == null) Owner.RepeatMask = value; else Item.RepeatMask = value; } }
        public DateTime? SnoozeUntil { get { return Item == null ? Owner.SnoozeUntil : Item.SnoozeUntil; } set { if (Item == null) Owner.SnoozeUntil = value; else Item.SnoozeUntil = value; } }
        public bool Pending { get { return Item == null ? Owner.ReminderPending : Item.ReminderPending; } set { if (Item == null) Owner.ReminderPending = value; else Item.ReminderPending = value; } }
        public DateTime? EffectiveAt { get { return SnoozeUntil ?? At; } }
        public bool HasReminder { get { return Enabled && (At.HasValue || SnoozeUntil.HasValue || Pending); } }
        public bool Overdue(DateTime now) { return Enabled && EffectiveAt.HasValue && EffectiveAt.Value <= now; }
        public bool IsDue(DateTime now) { return Overdue(now) && !Pending; }
        public void Cancel() { At = null; SnoozeUntil = null; Pending = false; Repeat = "none"; Day = 0; Mask = 0; }
        public bool Configure(DateTime at, string repeat, DateTime now, out string error)
        { return Configure(at, repeat, now, 0, 0, out error); }
        public bool Configure(DateTime at, string repeat, DateTime now, long mask, out string error)
        { return Configure(at, repeat, now, mask, 0, out error); }
        public bool Configure(DateTime at, string repeat, DateTime now, long mask, int repeatParam, out string error)
        {
            error = null;
            if (!Enabled) { error = "此待办已完成或已删除，无法设置提醒。"; return false; }
            if (!Schedule.ValidRepeat(repeat)) { error = "请选择有效的重复方式。"; return false; }
            if (!Schedule.ValidMask(repeat, mask)) { error = "请至少选择一个有效的重复日期。"; return false; }
            if (repeat == "interval_days" && (repeatParam < 2 || repeatParam > 365)) { error = "间隔天数请填写 2–365 之间的整数。"; return false; }
            if (at <= now) { error = "请选择未来的时间。"; return false; }
            if (repeat == "weekdays") at = Schedule.OnWeekday(at);
            if (repeat == "weekly_multi" || repeat == "monthly_multi")
            {
                DateTime? selected = Schedule.Selected(at, repeat, mask, true);
                if (!selected.HasValue) { error = "此日期之后没有可用的提醒日期。"; return false; }
                at = selected.Value;
            }
            int storedDay = repeat == "interval_days" ? repeatParam : repeat == "yearly" ? at.Month * 100 + at.Day : repeat == "lunar_yearly" ? LunarSchedule.EncodeFromSolar(at) : at.Day;
            At = at; Repeat = repeat; Day = storedDay; Mask = mask; SnoozeUntil = null; Pending = false;
            return true;
        }
        public void Dismiss(DateTime now)
        {
            if (!Enabled || !Pending) return;
            if (At.HasValue) At = AfterDismiss(now);
            SnoozeUntil = null; Pending = false;
        }
        public void Snooze(DateTime now, int minutes)
        { string error; if (minutes > 0) SnoozeTo(now.AddMinutes(minutes), now, out error); }
        public bool SnoozeTo(DateTime at, DateTime now, out string error)
        {
            error = null;
            if (!Enabled || !Pending) { error = "此提醒已处理、完成或删除，请刷新后重试。"; return false; }
            if (at <= now) { error = "请选择未来的提醒时间。"; return false; }
            Pending = false; SnoozeUntil = at; return true;
        }
        public DateTime? AfterDismiss(DateTime now)
        {
            try { return Enabled && At.HasValue ? Schedule.Next(At.Value, Repeat, Day, now, Mask) : null; }
            catch (ArgumentOutOfRangeException) { return null; } // No representable future date at the end of the calendar.
        }
        public void Complete() { if (Enabled && Item != null) Item.SetDone(true); }
        public string Description(DateTime now)
        {
            if (Item != null && Item.Done) return "已完成";
            if (!HasReminder) return "设置提醒";
            string prefix = Overdue(now) ? "已逾期 · " : "";
            string at = EffectiveAt.HasValue ? EffectiveAt.Value.ToString("MM-dd HH:mm") : "";
            string mode = SnoozeUntil.HasValue ? "稍后提醒" : Repeat == "weekdays" ? "周一至周五" : Schedule.Describe(Repeat, Mask, Day);
            return prefix + at + " · " + mode + (Pending ? " · 待处理" : "");
        }
    }

    public static class ReminderEngine
    {
        public static IEnumerable<ReminderTarget> ForNote(Note note)
        {
            yield return new ReminderTarget(note);
            if (note.Kind == "todo") foreach (Todo todo in note.Todos) yield return new ReminderTarget(note, todo);
        }
        public static IEnumerable<ReminderTarget> All(Document document)
        { return document.Notes.SelectMany(ForNote); }
        public static List<ReminderTarget> Pending(Document document)
        { return All(document).Where(t => t.Enabled && t.Pending).ToList(); }
        public static List<ReminderTarget> ClaimDue(Document document, DateTime now)
        {
            List<ReminderTarget> due = All(document).Where(t => t.IsDue(now)).ToList();
            foreach (ReminderTarget target in due) target.Pending = true;
            return due;
        }
        public static void SnoozePending(Document document, DateTime now, int minutes)
        { foreach (ReminderTarget target in Pending(document)) target.Snooze(now, minutes); }
    }
}
