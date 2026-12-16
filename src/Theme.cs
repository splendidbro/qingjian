using System;
using Microsoft.Win32;

namespace Qingjian
{
    public static class AppThemeLogic
    {
        public static readonly string[] Modes = { "light", "dark", "system" };
        public static string Normalize(string mode)
        {
            string value = (mode ?? "").Trim().ToLowerInvariant();
            if (value == "dark" || value == "system") return value;
            return "light";
        }
        public static bool Valid(string mode)
        {
            return mode == "light" || mode == "dark" || mode == "system";
        }
        public static bool ResolveDark(string mode, Func<bool> systemDarkProbe = null)
        {
            string normalized = Normalize(mode);
            if (normalized == "dark") return true;
            if (normalized == "light") return false;
            return systemDarkProbe != null ? systemDarkProbe() : SystemUsesDarkTheme();
        }
        public static bool SystemUsesDarkTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object value = key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch { return false; }
        }
    }
}
