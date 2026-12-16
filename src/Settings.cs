using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using Microsoft.Win32;

namespace Qingjian
{
    public sealed class LaunchOptions
    {
        public bool Background;
        public string Directory;
        public static LaunchOptions Parse(string[] args, string defaultDirectory)
        {
            LaunchOptions options = new LaunchOptions { Directory = Path.GetFullPath(defaultDirectory) };
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--background") options.Background = true;
                else if (args[i] == "--data-dir" && i + 1 < args.Length) options.Directory = Path.GetFullPath(args[++i]);
                else throw new ArgumentException("启动参数无效：" + args[i]);
            }
            return options;
        }
    }
    internal static class JsonFile
    {
        public static byte[] Encode<T>(T value)
        { using (MemoryStream s = new MemoryStream()) { new DataContractJsonSerializer(typeof(T)).WriteObject(s, value); return s.ToArray(); } }
        public static T Decode<T>(byte[] bytes)
        { using (MemoryStream s = new MemoryStream(bytes)) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s); }
        public static T Read<T>(string path)
        { if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("设置文件过大。"); return Decode<T>(File.ReadAllBytes(path)); }
        public static void Write<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                byte[] bytes = Encode(value);
                using (FileStream s = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { s.Write(bytes, 0, bytes.Length); s.Flush(true); }
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak"); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    [DataContract]
    public sealed class AppSettings
    {
        [DataMember] public int Version = 1;
        [DataMember] public string BackupId = Guid.NewGuid().ToString("N");
        [DataMember] public bool LaunchAtLogin;
        [DataMember] public string ThemeMode = "light";
        [DataMember] public bool ReminderSound = true;
        [DataMember] public string ReminderCloseAction = "snooze";
        [DataMember] public int ReminderCloseMinutes = 5;
        [DataMember] public int LastSnoozeMinutes = 10;
        [DataMember] public bool LastSnoozeCustom;
        [DataMember] public bool HotkeysEnabled = true;
        [DataMember] public string NoteShortcut = "Ctrl+Alt+Shift+N";
        [DataMember] public string TodoShortcut = "Ctrl+Alt+Shift+T";
        [DataMember] public string ToggleShortcut = "Ctrl+Alt+Shift+H";
        [DataMember] public bool AutoBackup = true;
        [DataMember] public int IntervalDays = 1;
        [DataMember] public int RetentionDays = 30;
        [DataMember] public string BackupDirectory = "";
        // Server/account settings do not enable uploads; the separate WebDavAutoBackup flag must be set.
        [DataMember] public string WebDavUrl = "";
        [DataMember] public string WebDavUser = "";
        [DataMember] public string WebDavFolder = "Qingjian";
        [DataMember] public string WebDavSecret = "";
        // Planning preferences only; never interpreted as permission to upload or delete remote files.
        [DataMember] public bool WebDavBackupPlanned;
        [DataMember] public bool WebDavAutoBackup;
        [DataMember] public int WebDavIntervalDays = 1;
        [DataMember] public int WebDavRetentionDays = 30;
        [OnDeserializing] void Defaults(StreamingContext context)
        { ThemeMode = "light"; ReminderCloseAction = "snooze"; ReminderCloseMinutes = 5; LastSnoozeMinutes = 10; LastSnoozeCustom = false; HotkeysEnabled = true; NoteShortcut = "Ctrl+Alt+Shift+N"; TodoShortcut = "Ctrl+Alt+Shift+T"; ToggleShortcut = "Ctrl+Alt+Shift+H"; Version = 1; BackupId = Guid.NewGuid().ToString("N"); ReminderSound = AutoBackup = true; IntervalDays = WebDavIntervalDays = 1; RetentionDays = WebDavRetentionDays = 30; BackupDirectory = WebDavUrl = WebDavUser = WebDavSecret = ""; WebDavFolder = "Qingjian"; WebDavBackupPlanned = WebDavAutoBackup = false; }
        [OnDeserialized] void ShortcutDefaults(StreamingContext context)
        { if (string.IsNullOrEmpty(ThemeMode)) ThemeMode = "light"; NoteShortcut = NoteShortcut ?? "Ctrl+Alt+Shift+N"; TodoShortcut = TodoShortcut ?? "Ctrl+Alt+Shift+T"; ToggleShortcut = ToggleShortcut ?? "Ctrl+Alt+Shift+H"; }
        public AppSettings Copy() { return (AppSettings)MemberwiseClone(); }
        public string LocalDirectory(string dataDirectory)
        { return Path.GetFullPath(string.IsNullOrWhiteSpace(BackupDirectory) ? Path.Combine(dataDirectory, "backups") : BackupDirectory); }
        public void Validate()
        {
            ReminderOptions.Validate(this);
            if (!AppThemeLogic.Valid(ThemeMode)) throw new InvalidDataException("界面主题设置无效。");
            NoteShortcut = ShortcutChord.Normalize(NoteShortcut); TodoShortcut = ShortcutChord.Normalize(TodoShortcut); ToggleShortcut = ShortcutChord.Normalize(ToggleShortcut); ShortcutChord.Bindings(this);
            Guid id;
            if (Version != 1 || !Guid.TryParseExact(BackupId, "N", out id)) throw new InvalidDataException("设置文件版本或备份标识无效。");
            if (IntervalDays < 1 || IntervalDays > 365) throw new InvalidDataException("备份间隔应为 1–365 天的整数。");
            if (RetentionDays < 0 || RetentionDays > 3650) throw new InvalidDataException("保留时间应为 0–3650 天的整数；0 表示一直保留。");
            if (WebDavIntervalDays < 1 || WebDavIntervalDays > 365) throw new InvalidDataException("云端备份计划间隔应为 1–365 天的整数。");
            if (WebDavRetentionDays < 0 || WebDavRetentionDays > 3650) throw new InvalidDataException("云端历史备份保留时间应为 0–3650 天的整数；0 表示一直保留。");
            BackupDirectory = (BackupDirectory ?? "").Trim(); WebDavUrl = (WebDavUrl ?? "").Trim(); WebDavUser = (WebDavUser ?? "").Trim(); WebDavFolder = (WebDavFolder ?? "").Trim();
            if (BackupDirectory.Length > 0 && (!Path.IsPathRooted(BackupDirectory) || Path.GetPathRoot(BackupDirectory).Length < 3)) throw new InvalidDataException("请选择完整的备份文件夹路径。");
            if (BackupDirectory.Length > 0) Path.GetFullPath(BackupDirectory);
            Uri endpoint;
            if (WebDavUrl.Length > 0 && (!Uri.TryCreate(WebDavUrl, UriKind.Absolute, out endpoint) || endpoint.Scheme != Uri.UriSchemeHttps || endpoint.UserInfo.Length > 0 || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0))
                throw new InvalidDataException("WebDAV 地址请使用 HTTPS，账号单独填写；地址中不要包含密码、查询参数或片段。");
            if (WebDavFolder.StartsWith("/") || WebDavFolder.Contains("\\") || Array.Exists(WebDavFolder.Split('/'), p => p == ".." || p == ".")) throw new InvalidDataException("远程目录请填写相对路径，例如 Qingjian/backups。");
            if (WebDavAutoBackup)
            {
                if (string.IsNullOrEmpty(WebDavSecret)) throw new InvalidDataException("开启云端自动备份需先在 WebDAV 页填写账号和应用密码，并勾选记住密码后保存。");
                new WebDavOptions { Url = WebDavUrl, User = WebDavUser, Folder = WebDavFolder, Password = "configured" }.Validate();
            }
        }
    }

    public sealed class SettingsStore
    {
        public readonly string FilePath;
        public AppSettings Current = new AppSettings();
        public string RecoveryMessage;
        public SettingsStore(string directory) { FilePath = Path.Combine(directory, "settings.json"); }
        static AppSettings Read(string path) { AppSettings s = JsonFile.Read<AppSettings>(path); if (s == null) throw new InvalidDataException("设置为空。"); s.Validate(); return s; }
        public void Load()
        {
            if (!File.Exists(FilePath)) return;
            try { Current = Read(FilePath); }
            catch
            {
                string damaged = FilePath + ".damaged-" + Guid.NewGuid().ToString("N"); File.Copy(FilePath, damaged);
                try { Current = Read(FilePath + ".bak"); Current.WebDavAutoBackup = false; RecoveryMessage = "设置文件异常，已恢复上一次设置。云端自动备份已暂停，请确认配置后重新开启。"; }
                catch { Current = new AppSettings { AutoBackup = false }; RecoveryMessage = "设置文件异常，已保留原文件。请在设置中重新确认自动备份和自启选项。"; }
            }
        }
        public void Save(AppSettings value) { value.Validate(); JsonFile.Write(FilePath, value); Current = value.Copy(); }
    }

    public interface IStartupRegistration
    {
        string Read(string name);
        void Write(string name, string command);
    }
    public sealed class WindowsStartupRegistration : IStartupRegistration
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public string Read(string name) { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key)) return key == null ? null : key.GetValue(name) as string; }
        public void Write(string name, string command)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Key))
            { if (command == null) key.DeleteValue(name, false); else key.SetValue(name, command, RegistryValueKind.String); }
        }
    }
    public sealed class SettingsService
    {
        readonly SettingsStore store;
        readonly IStartupRegistration registration;
        readonly string executable, directory;
        public SettingsService(SettingsStore s, IStartupRegistration r, string exe, string data) { store = s; registration = r; executable = exe; directory = data; }
        public static string StartupName(AppSettings s) { return "Qingjian-" + s.BackupId; }
        public static string StartupCommand(string executable, string directory)
        { return Quote(Path.GetFullPath(executable)) + " --background --data-dir " + Quote(Path.GetFullPath(directory)); }
        static string Quote(string value)
        { int trailing = value.Length - value.TrimEnd('\\').Length; return "\"" + value + new string('\\', trailing) + "\""; }
        public void Apply(AppSettings next)
        {
            next.Validate(); string name = StartupName(next); string old = registration.Read(name);
            string desired = next.LaunchAtLogin ? StartupCommand(executable, directory) : null;
            bool changed = old != desired;
            if (changed) registration.Write(name, desired);
            try { store.Save(next); }
            catch (Exception saveError)
            {
                if (changed) { try { registration.Write(name, old); } catch (Exception rollback) { throw new IOException("设置保存失败，且自启状态还原失败：" + rollback.Message, saveError); } }
                throw;
            }
        }
        public void RefreshStartupPath()
        { if (store.Current.LaunchAtLogin) { string name = StartupName(store.Current); string cmd = StartupCommand(executable, directory); if (registration.Read(name) != cmd) registration.Write(name, cmd); } }
    }
}
