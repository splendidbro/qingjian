using System.Windows;

namespace Qingjian
{
    public sealed partial class MainWindow
    {
        internal const double TitleBarHeight = WindowFrame.TitleBarHeight;
        FrameworkElement CreateWindowFrame(FrameworkElement body)
        { return WindowFrame.Wrap(this, body, true, "关闭主窗口，轻笺继续在托盘运行"); }
    }
}