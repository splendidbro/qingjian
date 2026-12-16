using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qingjian
{
    internal sealed class ImageViewerWindow : Window
    {
        internal ImageViewerWindow(string filePath, NoteAttachment attachment)
        {
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "轻笺 · 图片预览";
            Width = Math.Min(820, SystemParameters.WorkArea.Width - 60);
            Height = Math.Min(640, SystemParameters.WorkArea.Height - 60);
            MinWidth = 420; MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Grid root = new Grid { Margin = new Thickness(16, 12, 16, 14) };
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border frame = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(8) };
            frame.SetResourceReference(Border.BackgroundProperty, "AppCard");
            frame.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            if (File.Exists(filePath))
            {
                BitmapImage bmp = LoadBitmap(filePath);
                Image img = new Image { Source = bmp, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                frame.Child = img;
            }
            else
            {
                TextBlock missing = Ui.Text("图片文件不存在或已被移走。", 13, Ui.Muted);
                missing.HorizontalAlignment = HorizontalAlignment.Center; missing.VerticalAlignment = VerticalAlignment.Center;
                frame.Child = missing;
            }
            root.Children.Add(frame);

            DockPanel footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            Grid.SetRow(footer, 1);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);
            if (File.Exists(filePath))
            {
                Button reveal = Ui.Button("打开文件位置", delegate
                {
                    try { Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "/select,\"" + filePath + "\"", UseShellExecute = true }); } catch { }
                });
                reveal.Margin = new Thickness(0, 0, 6, 0);
                actions.Children.Add(reveal);
            }
            actions.Children.Add(Ui.Button("关闭", Close, true));
            footer.Children.Add(actions);

            string meta = attachment != null && attachment.Width > 0 && attachment.Height > 0
                ? attachment.Width + " × " + attachment.Height + " · " + attachment.Created.ToString("yyyy-MM-dd HH:mm")
                : Path.GetFileName(filePath);
            TextBlock info = Ui.Text(meta, 12, Ui.Muted); info.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
            info.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(info);
            root.Children.Add(footer);

            Content = WindowFrame.Wrap(this, root, false, "关闭预览");
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
        }

        internal static BitmapImage LoadBitmap(string path, int decodePixelWidth = 0)
        {
            BitmapImage bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            if (decodePixelWidth > 0) bitmap.DecodePixelWidth = decodePixelWidth;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
