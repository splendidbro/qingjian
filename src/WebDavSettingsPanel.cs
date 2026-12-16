using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class WebDavSettingsPanel : StackPanel
    {
        readonly TextBox url, user, folder;
        readonly PasswordBox password;
        readonly CheckBox remember;
        readonly Button verify, cancel, preset;
        readonly TextBlock status;
        readonly IWebDavVerifier verifier;
        CancellationTokenSource cancellation;
        public bool IsBusy { get { return cancellation != null; } }
        public bool CleanupNeedsAttention { get; private set; }
        public event Action BusyChanged;

        public WebDavSettingsPanel(AppSettings settings, IWebDavVerifier service)
        {
            verifier = service ?? new WebDavVerifier();
            AddHelp("此页验证账号和文件读写权限，仅上传随机测试文件并清理。要自动备份便签，请另到「云端自动备份」开启。");
            url = Field(this, "服务器地址（HTTPS）", settings.WebDavUrl, "dav-url");
            Grid credentials = new Grid(); credentials.ColumnDefinitions.Add(new ColumnDefinition()); credentials.ColumnDefinitions.Add(new ColumnDefinition()); Children.Add(credentials);
            StackPanel account = new StackPanel { Margin = new Thickness(0, 0, 12, 0) }, secret = new StackPanel(); credentials.Children.Add(account); Grid.SetColumn(secret, 1); credentials.Children.Add(secret);
            user = Field(account, "账号", settings.WebDavUser, "dav-user");
            Label(secret, "密码 / 应用专用密码");
            password = new PasswordBox { Tag = "dav-password", MaxLength = 2000, Padding = new Thickness(8, 6, 8, 6), MinHeight = 32, Background = Brushes.White, BorderThickness = new Thickness(1), BorderBrush = Ui.ControlBorder }; secret.Children.Add(password);
            folder = Field(this, "远程相对目录", settings.WebDavFolder, "dav-folder");
            folder.ToolTip = "使用独立目录，例如 Qingjian 或 Qingjian/backups。目录会保留，测试文件会删除。";
            remember = new CheckBox { Content = "在此 Windows 用户下记住密码", Tag = "dav-remember", IsChecked = !string.IsNullOrEmpty(settings.WebDavSecret), Margin = new Thickness(0, 13, 0, 6) }; Children.Add(remember);
            AddHelp("坚果云请填写应用专用密码。勾选记住后需点「保存设置」；密码加密保存在本机，不进入便签备份。");
            WrapPanel actions = new WrapPanel { Margin = new Thickness(0, 3, 0, 8) }; Children.Add(actions);
            verify = Ui.Button("验证服务器", async delegate { await VerifyAsync(); }, true); verify.Tag = "dav-verify"; actions.Children.Add(verify);
            cancel = Ui.Button("取消验证", Cancel); cancel.Tag = "dav-cancel"; cancel.IsEnabled = false; actions.Children.Add(cancel);
            preset = Ui.Button("填入坚果云地址", delegate { url.Text = "https://dav.jianguoyun.com/dav/"; if (string.IsNullOrWhiteSpace(folder.Text)) folder.Text = "Qingjian"; }); actions.Children.Add(preset);
            status = Ui.Text("尚未验证。使用当前填写的信息测试，无需先保存。", 12, Ui.Muted); status.Tag = "dav-status"; status.LineHeight = 20;
            Children.Add(new Border { Background = Ui.Brush("#F0F2F5"), BorderBrush = Ui.BorderLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Child = status });
            try { password.Password = WebDavPassword.Read(settings); }
            catch { status.Text = "保存的密码无法在当前 Windows 用户下解密，请重新输入，或取消记住密码后保存。"; }
            url.TextChanged += delegate { EndpointChanged(); }; user.TextChanged += delegate { EndpointChanged(); };
            folder.TextChanged += delegate { ResetStatus(); };
            password.PasswordChanged += delegate { ResetStatus(); };
        }
        static void Label(Panel panel, string title) { TextBlock label = Ui.Text(title, 12, Ui.Muted); label.Margin = new Thickness(0, 9, 0, 5); panel.Children.Add(label); }
        static TextBox Field(Panel panel, string title, string value, string tag)
        { Label(panel, title); TextBox box = new TextBox { Text = value, Tag = tag, MaxLength = 2000, MinHeight = 32, Background = Brushes.White, BorderThickness = new Thickness(1), BorderBrush = Ui.ControlBorder }; panel.Children.Add(box); return box; }
        void AddHelp(string text) { TextBlock help = Ui.Text(text, 12, Ui.Muted); help.LineHeight = 19; help.Margin = new Thickness(0, 4, 0, 7); Children.Add(help); }
        void ResetStatus() { if (!IsBusy) { status.Text = "配置已修改，请重新验证服务器。"; status.Foreground = Ui.Muted; } }
        void EndpointChanged()
        {
            bool hadPassword = password.Password.Length > 0;
            password.Clear(); ResetStatus();
            if (hadPassword) status.Text = "地址或账号已更改，请重新输入密码并验证。";
        }
        public void ApplyTo(AppSettings next)
        {
            if (IsBusy) throw new InvalidOperationException("请等待验证或取消清理完成。");
            next.WebDavUrl = url.Text; next.WebDavUser = user.Text; next.WebDavFolder = folder.Text;
            if (remember.IsChecked == true && password.Password.Length == 0) throw new ArgumentException("请填写要记住的密码，或取消勾选记住密码。");
            try { next.WebDavSecret = remember.IsChecked == true ? WebDavPassword.Protect(next, password.Password) : ""; }
            catch { throw new InvalidOperationException("Windows 无法保护此密码，设置尚未保存。可取消勾选记住密码后重试。"); }
            next.Validate();
        }
        public void Cancel() { if (cancellation != null) { cancel.IsEnabled = false; status.Text = "正在取消并清理测试文件，请稍候…"; cancellation.Cancel(); } }
        public void ClearPassword() { password.Clear(); }
        internal async Task VerifyAsync()
        {
            if (IsBusy) return;
            WebDavOptions options = new WebDavOptions { Url = url.Text, User = user.Text, Password = password.Password, Folder = folder.Text };
            try { options.Validate(); }
            catch (Exception ex) { status.Text = ex.Message; status.Foreground = Ui.Danger; return; }
            CleanupNeedsAttention = false; cancellation = new CancellationTokenSource(); SetBusy(true);
            try
            {
                status.Text = "正在开始验证…"; status.Foreground = Ui.Muted;
                CancellationTokenSource request = cancellation;
                Progress<string> progress = new Progress<string>(text => { if (object.ReferenceEquals(cancellation, request)) status.Text = text; });
                WebDavResult result = await verifier.VerifyAsync(options, progress, cancellation.Token);
                CleanupNeedsAttention = !string.IsNullOrEmpty(result.CleanupWarning);
                status.Text = result.Message + (string.IsNullOrEmpty(result.CleanupWarning) ? "" : "\n" + result.CleanupWarning);
                status.Foreground = result.Success ? Ui.Green : result.Cancelled && string.IsNullOrEmpty(result.CleanupWarning) ? Ui.Muted : Ui.Danger;
            }
            catch { status.Text = "验证未完成，请检查网络与配置后重试。"; status.Foreground = Ui.Danger; }
            finally { cancellation.Dispose(); cancellation = null; SetBusy(false); }
        }
        void SetBusy(bool busy)
        {
            url.IsEnabled = user.IsEnabled = folder.IsEnabled = password.IsEnabled = remember.IsEnabled = preset.IsEnabled = verify.IsEnabled = !busy;
            cancel.IsEnabled = busy;
            if (BusyChanged != null) BusyChanged();
        }
    }
}
