using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Qingjian
{
    internal static class Icons
    {
        public static readonly BitmapImage Notebook = Load("Qingjian.Notebook.png");
        public static readonly BitmapImage Pin = Load("Qingjian.Pin.png");
        static Stream Resource(string name)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) throw new InvalidOperationException("Missing embedded icon: " + name);
            return stream;
        }
        static BitmapImage Load(string name)
        {
            using (Stream stream = Resource(name))
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
                return bitmap;
            }
        }
        public static Image Image(BitmapSource source, double size)
        {
            Image image = new Image { Source = source, Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            return image;
        }
        public static FrameworkElement Glyph(string key, double size = 14, Brush stroke = null)
        {
            string data = GlyphData(key);
            Canvas canvas = new Canvas { Width = 16, Height = 16, IsHitTestVisible = false };
            System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = true
            };
            if (key == "more")
            {
                path.StrokeThickness = 0;
                if (stroke != null) path.Fill = stroke;
                else path.SetBinding(Shape.FillProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1) });
            }
            else
            {
                if (stroke != null) path.Stroke = stroke;
                else path.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1) });
            }
            canvas.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Child = canvas, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        }
        public static StackPanel LabelWithGlyph(string key, string label, double iconSize = 14, double fontSize = 13, Brush stroke = null, Brush textBrush = null)
        {
            StackPanel panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            FrameworkElement icon = Glyph(key, iconSize, stroke);
            icon.Margin = new Thickness(0, 0, 6, 0);
            panel.Children.Add(icon);
            TextBlock text = Ui.Text(label, fontSize, textBrush ?? Ui.Ink);
            text.VerticalAlignment = VerticalAlignment.Center;
            text.TextWrapping = TextWrapping.NoWrap;
            if (textBrush == null) text.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1) });
            panel.Children.Add(text);
            return panel;
        }
        static string GlyphData(string key)
        {
            switch (key)
            {
                case "all": return "M 2.5,3.5 C 2.5,2.7 3.2,2 4,2 L 12,2 C 12.8,2 13.5,2.7 13.5,3.5 L 13.5,12.5 C 13.5,13.3 12.8,14 12,14 L 4,14 C 3.2,14 2.5,13.3 2.5,12.5 Z M 5.2,6 L 10.8,6 M 5.2,9.2 L 9.2,9.2";
                case "note": return "M 3.5,2.2 L 9.8,2.2 L 12.8,5.2 L 12.8,13.8 L 3.5,13.8 Z M 9.6,2.2 L 9.6,5.4 L 12.8,5.4 M 5.8,8.4 L 10.4,8.4 M 5.8,11 L 8.8,11";
                case "todo": return "M 2.5,3.8 C 2.5,3 3.2,2.3 4,2.3 L 12,2.3 C 12.8,2.3 13.5,3 13.5,3.8 L 13.5,12.2 C 13.5,13 12.8,13.7 12,13.7 L 4,13.7 C 3.2,13.7 2.5,13 2.5,12.2 Z M 5.3,8.1 L 7.2,10 L 10.9,6.2";
                case "reminder":
                case "bell": return "M 4.4,6.8 A 3.6,3.6 0 0 1 11.6,6.8 C 11.6,9.8 12.9,10.9 12.9,10.9 L 3.1,10.9 C 3.1,10.9 4.4,9.8 4.4,6.8 Z M 6.7,13.1 A 1.4,1.4 0 0 0 9.3,13.1";
                case "overview":
                case "calendar": return "M 2.4,3.5 L 13.6,3.5 L 13.6,13.6 L 2.4,13.6 Z M 5.2,1.8 L 5.2,4.2 M 10.8,1.8 L 10.8,4.2 M 2.4,6.6 L 13.6,6.6";
                case "trash": return "M 3,4.4 L 13,4.4 M 6.2,4.4 L 6.2,2.8 L 9.8,2.8 L 9.8,4.4 M 4.4,4.4 L 5,13.2 C 5,13.6 5.4,14 5.9,14 L 10.1,14 C 10.6,14 11,13.6 11,13.2 L 11.6,4.4";
                case "combination":
                case "grid": return "M 2.4,2.4 L 6.9,2.4 L 6.9,6.9 L 2.4,6.9 Z M 9.1,2.4 L 13.6,2.4 L 13.6,6.9 L 9.1,6.9 Z M 2.4,9.1 L 6.9,9.1 L 6.9,13.6 L 2.4,13.6 Z M 9.1,9.1 L 13.6,9.1 L 13.6,13.6 L 9.1,13.6 Z";
                case "settings": return "M 8,5.8 A 2.2,2.2 0 1 0 8,10.2 A 2.2,2.2 0 1 0 8,5.8 Z M 8,2 L 8,3.6 M 8,12.4 L 8,14 M 2,8 L 3.6,8 M 12.4,8 L 14,8 M 3.8,3.8 L 4.9,4.9 M 11.1,11.1 L 12.2,12.2 M 12.2,3.8 L 11.1,4.9 M 4.9,11.1 L 3.8,12.2";
                case "search": return "M 7.1,2.6 A 4.5,4.5 0 1 0 7.1,11.6 A 4.5,4.5 0 1 0 7.1,2.6 Z M 10.5,10.5 L 13.6,13.6";
                case "plus": return "M 8,3.2 L 8,12.8 M 3.2,8 L 12.8,8";
                case "popout": return "M 9.4,2.6 L 13.4,2.6 L 13.4,6.6 M 13.4,2.6 L 7.6,8.4 M 6.8,3.6 L 3.4,3.6 C 2.9,3.6 2.5,4 2.5,4.5 L 2.5,12.5 C 2.5,13 2.9,13.4 3.4,13.4 L 11.4,13.4 C 11.9,13.4 12.3,13 12.3,12.5 L 12.3,9.2";
                case "palette": return "M 8,2.4 A 5.6,5.6 0 1 0 8,13.6 A 5.6,5.6 0 1 0 8,2.4 Z M 8,2.4 L 8,13.6 M 8,5.6 L 12.6,5.6 M 8,8.5 L 13.4,8.5 M 8,11.2 L 12.2,11.2";
                case "pin": return "M 9.8,2.4 L 13.6,6.2 L 12.2,7.6 L 11.1,7.2 L 8.6,9.7 L 9,11.3 L 7.8,12.5 L 5.6,10.3 L 2.7,13.2 M 5.6,10.3 L 3.5,8.2 L 4.7,7 L 6.3,7.4 L 8.8,4.9 L 8.4,3.8 Z";
                case "folder": return "M 2.2,4.2 C 2.2,3.4 2.8,2.8 3.6,2.8 L 6.4,2.8 L 7.8,4.4 L 12.4,4.4 C 13.2,4.4 13.8,5 13.8,5.8 L 13.8,11.8 C 13.8,12.6 13.2,13.2 12.4,13.2 L 3.6,13.2 C 2.8,13.2 2.2,12.6 2.2,11.8 Z";
                case "quadrant": return "M 2.4,2.4 L 7,2.4 L 7,7 L 2.4,7 Z M 9,2.4 L 13.6,2.4 L 13.6,7 L 9,7 Z M 2.4,9 L 7,9 L 7,13.6 L 2.4,13.6 Z M 9,9 L 13.6,9 L 13.6,13.6 L 9,13.6 Z";
                case "image": return "M 2.4,3.2 L 13.6,3.2 L 13.6,12.8 L 2.4,12.8 Z M 5.4,6.2 A 1,1 0 1 0 5.4,6.3 Z M 2.6,11.2 L 6.2,7.8 L 9.2,10.6 L 11.1,8.8 L 13.4,11.2";
                case "close": return "M 3.6,3.6 L 12.4,12.4 M 12.4,3.6 L 3.6,12.4";
                case "alert": return "M 8,2.2 A 5.8,5.8 0 1 0 8,13.8 A 5.8,5.8 0 1 0 8,2.2 Z M 8,5.2 L 8,8.8 M 8,10.9 L 8,11.1";
                case "info": return "M 8,2.2 A 5.8,5.8 0 1 0 8,13.8 A 5.8,5.8 0 1 0 8,2.2 Z M 8,7.2 L 8,11 M 8,5 L 8,5.2";
                case "more": return "M 3.6,6.9 A 1.1,1.1 0 1 0 3.6,9.1 A 1.1,1.1 0 1 0 3.6,6.9 Z M 8,6.9 A 1.1,1.1 0 1 0 8,9.1 A 1.1,1.1 0 1 0 8,6.9 Z M 12.4,6.9 A 1.1,1.1 0 1 0 12.4,9.1 A 1.1,1.1 0 1 0 12.4,6.9 Z";
                default: return "M 4,6 L 8,10 L 12,6";
            }
        }
        public static System.Drawing.Icon CreateTrayIcon()
        {
            using (Stream stream = Resource("Qingjian.App.ico"))
            using (System.Drawing.Icon icon = new System.Drawing.Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize))
                return (System.Drawing.Icon)icon.Clone();
        }
    }
}
