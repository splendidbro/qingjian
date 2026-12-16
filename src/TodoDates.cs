using System;
using System.Globalization;

namespace Qingjian
{
    public static class TodoDates
    {
        public static bool CanSet(Note note, Todo item) { return Checklist.CanEdit(note, item) && !item.Done; }
        public static bool Set(Note note, Todo item, DateTime? date)
        {
            if (!CanSet(note, item)) return false;
            DateTime? day = date.HasValue ? (DateTime?)date.Value.Date : null;
            if (item.DueDate == day) return false;
            item.DueDate = day; return true;
        }
        public static bool IsOverdue(Todo item, DateTime now)
        { return !item.Done && item.DueDate.HasValue && item.DueDate.Value.Date < now.Date; }
        static string Day(DateTime date, DateTime now)
        { return date.ToString(date.Year == now.Year ? "MM-dd" : "yyyy-MM-dd", CultureInfo.InvariantCulture); }
        public static string DueLabel(Todo item, DateTime now)
        {
            if (!item.DueDate.HasValue) return "";
            DateTime day = item.DueDate.Value.Date;
            if (IsOverdue(item, now)) return "逾期 " + (now.Date - day).Days + " 天 · " + Day(day, now);
            int days = (day - now.Date).Days;
            return (days == 0 ? "今天" : days == 1 ? "明天" : Day(day, now)) + "截止";
        }
        public static string CompletedLabel(Todo item, DateTime now)
        {
            if (!item.Done || !item.CompletedAt.HasValue) return "";
            DateTime time = item.CompletedAt.Value;
            return "完成于 " + (time.Date == now.Date ? "今天" : Day(time, now)) + " " + time.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
