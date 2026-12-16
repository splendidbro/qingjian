using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Qingjian
{
    public static class ReminderOptions
    {
        public static readonly int[] Minutes = { 5, 10, 30, 60 };
        public static string MinutesLabel(int minutes) { return minutes == 60 ? "1 小时后" : minutes + " 分钟后"; }
        public static void Validate(AppSettings settings)
        {
            if (settings.ReminderCloseAction != "snooze" && settings.ReminderCloseAction != "dismiss") throw new InvalidDataException("请选择有效的提醒窗口关闭方式。");
            if (!Minutes.Contains(settings.ReminderCloseMinutes) || !Minutes.Contains(settings.LastSnoozeMinutes)) throw new InvalidDataException("延后间隔请选择 5、10、30 分钟或 1 小时。");
        }
        public static string CloseDescription(AppSettings settings)
        {
            return settings.ReminderCloseAction == "dismiss"
                ? "关闭窗口：结束全部未处理的本次提醒。重复提醒继续，待办不会标记完成。"
                : "关闭窗口：全部未处理提醒将在 " + MinutesLabel(settings.ReminderCloseMinutes) + "再次提醒。";
        }
        public static string TimeLabel(DateTime time) { return time.ToString("yyyy-MM-dd（ddd）HH:mm", CultureInfo.GetCultureInfo("zh-CN")); }
        public static bool ParseTime(DateTime? date, string time, DateTime now, out DateTime at, out string error)
        {
            at = now; DateTime parsed; error = null;
            if (!date.HasValue || !DateTime.TryParseExact((time ?? "").Trim(), new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            { error = "请选择日期，并填写有效时间，例如 09:30。"; return false; }
            at = date.Value.Date.Add(parsed.TimeOfDay);
            if (at <= now) { error = "请选择未来的提醒时间。"; return false; }
            return true;
        }
        public static string NextDescription(ReminderTarget target, DateTime now)
        {
            DateTime? next = target.AfterDismiss(now);
            return next.HasValue ? "本次已处理后，下次：" + TimeLabel(next.Value) : "本次处理后，不再提醒。";
        }
        public static void ClosePending(Document document, AppSettings settings, DateTime now)
        {
            Validate(settings);
            foreach (ReminderTarget target in ReminderEngine.Pending(document))
            { if (settings.ReminderCloseAction == "dismiss") target.Dismiss(now); else target.Snooze(now, settings.ReminderCloseMinutes); }
        }
    }

    // Save reminder actions immediately. A failed write leaves each card actionable for retry.
    internal static class ReminderCommit
    {
        sealed class Before
        {
            internal ReminderTarget Target;
            internal DateTime? At, Snooze, CompletedAt;
            internal DateTime Updated;
            internal string Repeat;
            internal int Day;
            internal long Mask;
            internal bool Pending, Done;
            internal Before(ReminderTarget target)
            { Target = target; At = target.At; Snooze = target.SnoozeUntil; Updated = target.Owner.Updated; Repeat = target.Repeat; Day = target.Day; Mask = target.Mask; Pending = target.Pending; Done = target.Item != null && target.Item.Done; CompletedAt = target.Item == null ? null : target.Item.CompletedAt; }
            internal void Restore()
            { Target.At = At; Target.SnoozeUntil = Snooze; Target.Owner.Updated = Updated; Target.Repeat = Repeat; Target.Day = Day; Target.Mask = Mask; Target.Pending = Pending; if (Target.Item != null) { Target.Item.Done = Done; Target.Item.CompletedAt = CompletedAt; } }
        }
        internal static bool Apply(Store store, IEnumerable<ReminderTarget> targets, Action action, out string error)
        {
            List<Before> before = targets.Select(t => new Before(t)).ToList(); bool dirty = store.Dirty; error = null;
            try { action(); store.Dirty = true; store.Save(); }
            catch (Exception ex)
            {
                foreach (Before state in before) state.Restore(); store.Dirty = dirty;
                error = "未能保存，提醒仍保留，请重试。" + ex.Message; return false;
            }
            store.Touch(null, null); return true;
        }
    }
}
