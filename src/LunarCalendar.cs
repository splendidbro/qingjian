using System;
using System.Globalization;

namespace Qingjian
{
    public static class LunarSchedule
    {
        static readonly ChineseLunisolarCalendar Lunar = new ChineseLunisolarCalendar();
        static readonly string[] Months = { "", "正月", "二月", "三月", "四月", "五月", "六月", "七月", "八月", "九月", "十月", "冬月", "腊月" };
        static readonly string[] Days =
        {
            "", "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
        };

        public static int EncodeFromSolar(DateTime solar)
        {
            int month, day;
            if (!TrySolarToLunar(solar, out month, out day)) return solar.Month * 100 + solar.Day;
            return month * 100 + day;
        }

        public static bool TrySolarToLunar(DateTime solar, out int lunarMonth, out int lunarDay)
        {
            lunarMonth = 1; lunarDay = 1;
            DateTime d = solar.Date;
            if (d < Lunar.MinSupportedDateTime.Date || d > Lunar.MaxSupportedDateTime.Date) return false;
            int year = Lunar.GetYear(d);
            int rawMonth = Lunar.GetMonth(d);
            int leap = Lunar.GetLeapMonth(year);
            lunarMonth = leap > 0 && rawMonth >= leap ? rawMonth - 1 : rawMonth;
            lunarDay = Lunar.GetDayOfMonth(d);
            return true;
        }

        public static string DescribeLunarDate(DateTime solar)
        {
            int m, d;
            if (!TrySolarToLunar(solar, out m, out d)) return "";
            if (m < 1 || m >= Months.Length || d < 1 || d >= Days.Length) return "";
            return "农历" + Months[m] + Days[d];
        }

        public static string DescribeCode(int code)
        {
            int m = code / 100, d = code % 100;
            if (m < 1 || m >= Months.Length || d < 1 || d >= Days.Length) return "每年农历";
            return "每年农历" + Months[m] + Days[d];
        }

        public static DateTime? ToSolar(int lunarYear, int lunarMonth, int lunarDay, TimeSpan timeOfDay)
        {
            if (lunarYear < Lunar.GetYear(Lunar.MinSupportedDateTime) || lunarYear > Lunar.GetYear(Lunar.MaxSupportedDateTime))
                return null;
            if (lunarMonth < 1 || lunarMonth > 12 || lunarDay < 1 || lunarDay > 30) return null;
            try
            {
                int leap = Lunar.GetLeapMonth(lunarYear);
                // Always map to the regular (non-leap) lunar month so annual birthdays fire once per lunar year.
                int calendarMonth = leap > 0 && lunarMonth >= leap ? lunarMonth + 1 : lunarMonth;
                int maxDay = Lunar.GetDaysInMonth(lunarYear, calendarMonth);
                int clampedDay = Math.Min(lunarDay, maxDay);
                DateTime solar = Lunar.ToDateTime(lunarYear, calendarMonth, clampedDay, 0, 0, 0, 0);
                return solar.Date.Add(timeOfDay);
            }
            catch { return null; }
        }

        public static DateTime? NextAfter(DateTime anchor, int code, DateTime after)
        {
            int targetMonth = code / 100, targetDay = code % 100;
            if (targetMonth < 1 || targetMonth > 12 || targetDay < 1 || targetDay > 30)
            {
                int fallback = EncodeFromSolar(anchor);
                targetMonth = fallback / 100; targetDay = fallback % 100;
            }
            DateTime probe = after.Date < Lunar.MinSupportedDateTime.Date ? Lunar.MinSupportedDateTime.Date : after.Date;
            if (probe > Lunar.MaxSupportedDateTime.Date) return null;
            int startYear = Math.Max(Lunar.GetYear(Lunar.MinSupportedDateTime), Lunar.GetYear(probe) - 1);
            int maxYear = Lunar.GetYear(Lunar.MaxSupportedDateTime);
            for (int y = startYear; y <= maxYear; y++)
            {
                DateTime? candidate = ToSolar(y, targetMonth, targetDay, anchor.TimeOfDay);
                if (candidate.HasValue && candidate.Value > after) return candidate.Value;
            }
            return null;
        }
    }
}
