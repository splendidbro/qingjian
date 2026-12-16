using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qingjian
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool render = args.Length == 2 && args[0] == "--render";
            bool desktop = args.Length == 2 && args[0] == "--verify-desktop";
            bool verification = render || desktop;
            string folder = verification ? Path.Combine(Path.GetFullPath(args[1]), "fixture-data") : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            bool background = false;
            Mutex mutex = null;
            bool owned = false;
            Controller controller = null;
            try
            {
                if (!verification)
                {
                    LaunchOptions options = LaunchOptions.Parse(args, folder); folder = options.Directory; background = options.Background;
                    string hash;
                    using (SHA256 algorithm = SHA256.Create()) hash = BitConverter.ToString(algorithm.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(folder).ToUpperInvariant()))).Replace("-", "");
                    mutex = new Mutex(true, "Local\\Qingjian-" + hash, out owned);
                    if (!owned) { if (!background) MessageBox.Show("这个数据目录的轻笺已经在运行。请双击系统托盘中的轻笺图标打开。\n\n如果正在更新版本，请先在旧版托盘菜单中选择「退出轻笺」，再启动新版。", "轻笺 0.22.1"); return 0; }
                }
                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Ui.Install();
                Store store = new Store(folder); store.Load();
                if (!File.Exists(store.FilePath) && store.Data.Notes.Count == 0) Seed(store);
                controller = new Controller(store);
                MainWindow main = new MainWindow(controller); controller.Main = main; app.MainWindow = main;
                if (desktop)
                {
                    Directory.CreateDirectory(args[1]);
                    File.WriteAllText(Path.Combine(args[1], "desktop-success.txt"), NativeChecks.Run(controller, args[1]) + "\r\n" + DesktopActionChecks.Run(args[1]) + "\r\n" + MainChromeChecks.RunNative(args[1]) + "\r\n" + DialogWindowChecks.RunNative(args[1]) + "\r\n" + TodoOverviewExpandedChecks.RunNative(args[1]), Encoding.UTF8);
                    controller.Exiting = true; controller.Dispose(); app.Shutdown(); return 0;
                }
                if (render)
                {
                    Directory.CreateDirectory(args[1]);
                    Render((FrameworkElement)main.Content, 1120, 720, Path.Combine(args[1], "main.png"));
                    Render((FrameworkElement)main.Content, 900, 500, Path.Combine(args[1], "main-compact.png"));
                    Note checklist = store.Data.Notes.First(n => n.Kind == "todo"); main.SelectNote(checklist);
                    Render((FrameworkElement)main.Content, 1120, 720, Path.Combine(args[1], "checklist.png"));
                    StickyWindow sticky = new StickyWindow(controller, checklist);
                    Render((FrameworkElement)sticky.Content, 355, 430, Path.Combine(args[1], "sticky.png"));
                    checklist.Transparency = 65; store.Touch(null, null);
                    RenderOnDesk(sticky, Path.Combine(args[1], "transparency-preview.png"));
                    checklist.Transparency = 0; store.Touch(null, null);
                    ReminderDialog dialog = new ReminderDialog(checklist, store);
                    Render((FrameworkElement)dialog.Content, 460, 505, Path.Combine(args[1], "reminder.png"));
                    string uiVerification = UiChecks.Run(main, sticky, controller);
                    string reminderVerification = ReminderUiChecks.Run(controller, main, args[1]);
                    string backupVerification = BackupUiChecks.Run(args[1]);
                    string checklistVerification = ChecklistUiChecks.Run(controller, main, args[1]);
                    string davVerification = WebDavUiChecks.Run(args[1]);
                    string cloudVerification = CloudBackupUiChecks.Run(args[1]);
                    string desktopVerification = DesktopUiChecks.Run(controller, args[1]);
                    desktopVerification += "\r\n" + ChecklistInputChecks.Run(controller, args[1]);
                    desktopVerification += "\r\n" + AppearanceUiChecks.Run(controller, args[1]);
                    desktopVerification += "\r\n" + ShortcutUiChecks.Run(args[1]);
                    desktopVerification += "\r\n" + ReminderExperienceChecks.Run(args[1]);
                    desktopVerification += "\r\n" + MainLayoutChecks.Run(args[1]);
                    desktopVerification += "\r\n" + MainNavigationChecks.Run(args[1]);
                    desktopVerification += "\r\n" + TrayMenuChecks.Run(args[1]);
                    desktopVerification += "\r\n" + TodoDateChecks.Run(args[1]);
                    desktopVerification += "\r\n" + TodoOverviewChecks.Run(args[1]);
                    desktopVerification += "\r\n" + TodoOverviewExpandedChecks.Run(args[1]);
                    desktopVerification += "\r\n" + MainChromeChecks.Run(args[1]);
                    desktopVerification += "\r\n" + DialogWindowChecks.Run(args[1]);
                    desktopVerification += "\r\n" + EditorReliabilityChecks.Run(args[1]);
                    desktopVerification += "\r\n" + MultiDayReminderChecks.Run(args[1]);
                    desktopVerification += "\r\n" + CombinationChecks.Run(args[1]);
                    desktopVerification += "\r\n" + V021Checks.Run(args[1]);
                    desktopVerification += "\r\n" + V022Checks.Run(args[1]);
                    File.WriteAllText(Path.Combine(args[1], "render-success.txt"), "Rendered main, checklist, sticky, reminder, backup, typography and WebDAV views.\r\n" + uiVerification + "\r\n" + reminderVerification + "\r\n" + backupVerification + "\r\n" + checklistVerification + "\r\n" + davVerification + "\r\n" + cloudVerification + "\r\n" + desktopVerification, Encoding.UTF8);
                    controller.Exiting = true; controller.Dispose(); app.Shutdown(); return 0;
                }
                Controller active = controller;
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    e.Handled = true;
                    try { File.AppendAllText(Path.Combine(folder, "error.log"), DateTime.Now.ToString("s") + " " + e.Exception + Environment.NewLine); } catch { }
                    MessageBox.Show("遇到错误：" + e.Exception.Message + "\n建议导出备份后重新打开轻笺。", "轻笺");
                    active.ShowMain(null);
                };
                if (!background) main.Show(); controller.Start(background); store.Save();
                if (store.RecoveryMessage != null) { active.ShowMain(null); FluentDialog.Notify(main, "已恢复备份", "已自动恢复便签数据", store.RecoveryMessage); }
                if (controller.Settings.RecoveryMessage != null) { active.ShowMain(null); FluentDialog.Notify(main, "请检查设置", "已自动恢复设置文件", controller.Settings.RecoveryMessage); }
                app.Run(); return 0;
            }
            catch (Exception ex)
            {
                if (verification) { Directory.CreateDirectory(args[1]); File.WriteAllText(Path.Combine(args[1], "verification-error.txt"), ex.ToString(), Encoding.UTF8); }
                else MessageBox.Show("轻笺无法启动：\n" + ex.Message, "轻笺");
                return 1;
            }
            finally { if (controller != null) controller.Dispose(); if (mutex != null) { if (owned) mutex.ReleaseMutex(); mutex.Dispose(); } }
        }
        static void Seed(Store store)
        {
            Note todo = store.Add("todo"); todo.Title = "待办清单示例";
            todo.Todos.Add(new Todo { Text = "整理今天的工作要点", Done = true });
            todo.Todos.Add(new Todo { Text = "点击「贴到桌面」将清单常驻屏幕边缘" });
            todo.Todos.Add(new Todo { Text = "点击左侧把手为单条事项设置截止日期或提醒" });
            todo.Todos.Add(new Todo { Text = "完成后勾选左侧复选框" });
            Note intro = store.Add("note"); intro.Title = "使用提示";
            intro.Body = "内容实时保存在本机，关闭主窗口后程序会保留在系统托盘。\n\n桌面便签\n点击「贴到桌面」即可独立悬浮或置顶；拖动到屏幕左、右、上边缘可自动贴边收起。\n\n提醒与待办\n支持整张便签和单条待办独立设置单次或周期提醒，所有待办可在左侧「待办总览」中集中处理。";
            store.Save();
        }
        internal static void Render(FrameworkElement view, int width, int height, string path)
        {
            view.Measure(new Size(width, height)); view.Arrange(new Rect(0, 0, width, height)); view.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            DrawingVisual background = new DrawingVisual();
            Window owner = Window.GetWindow(view);
            using (DrawingContext context = background.RenderOpen()) context.DrawRectangle(owner != null ? owner.Background : Ui.Surface, null, new Rect(0, 0, width, height));
            bitmap.Render(background); bitmap.Render(view);
            PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using (FileStream file = File.Create(path)) encoder.Save(file);
        }
        static void RenderOnDesk(StickyWindow window, string path)
        {
            const int width = 355, height = 455;
            FrameworkElement view = (FrameworkElement)window.Content;
            view.Measure(new Size(width, height)); view.Arrange(new Rect(0, 0, width, height)); view.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            DrawingVisual desk = new DrawingVisual();
            using (DrawingContext dc = desk.RenderOpen())
            {
                dc.DrawRectangle(Ui.Brush("#DFE6EF"), null, new Rect(0, 0, width, height));
                for (int y = 15; y < height; y += 35)
                {
                    FormattedText text = new FormattedText("底层窗口内容 · 透明效果示例", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Microsoft YaHei UI"), 14, Ui.Brush("#8498AC"), 1.0);
                    dc.DrawText(text, new Point(25, y));
                }
                dc.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            }
            bitmap.Render(desk); bitmap.Render(view);
            PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using (FileStream stream = File.Create(path)) encoder.Save(stream);
        }
    }
}
