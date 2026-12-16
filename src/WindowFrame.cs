using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace Qingjian
{
    internal sealed class WindowFrame
    {
        internal const double TitleBarHeight = 32;
        readonly Window owner;
        Border windowFrame;
        Grid frameContent;
        Button maximizeButton;
        Path maximizeGlyph;
        internal static FrameworkElement Wrap(Window owner, FrameworkElement body, bool main = false, string closeLabel = "关闭")
        { return new WindowFrame(owner, body, main, closeLabel).windowFrame; }
        WindowFrame(Window owner, FrameworkElement body, bool main, string closeLabel)
        {
            this.owner = owner;
            bool resizable = owner.ResizeMode == ResizeMode.CanResize || owner.ResizeMode == ResizeMode.CanResizeWithGrip;
            // Retain native hit testing and work-area maximization; replace only the visuals.
            // An opaque native surface keeps resizing and work-area maximization reliable.
            owner.WindowStyle = WindowStyle.SingleBorderWindow;
            WindowChrome.SetWindowChrome(owner, new WindowChrome
            {
                CaptionHeight = TitleBarHeight, ResizeBorderThickness = new Thickness(resizable ? 6 : 0),
                GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(8), UseAeroCaptionButtons = false
            });
            windowFrame = new Border { Tag = main ? "main-frame" : "dialog-frame", BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
            windowFrame.SetResourceReference(Border.BackgroundProperty, "AppSurface");
            windowFrame.SetResourceReference(Border.BorderBrushProperty, "AppWindowBorder");
            frameContent = new Grid(); frameContent.RowDefinitions.Add(new RowDefinition { Height = new GridLength(TitleBarHeight) }); frameContent.RowDefinitions.Add(new RowDefinition()); windowFrame.Child = frameContent;
            Grid caption = new Grid { Tag = main ? "main-titlebar" : "dialog-titlebar" };
            caption.SetResourceReference(Grid.BackgroundProperty, main ? "AppSurface" : "AppSidebar");
            caption.ColumnDefinitions.Add(new ColumnDefinition { Width = main ? new GridLength(168) : new GridLength(1, GridUnitType.Star) }); caption.ColumnDefinitions.Add(new ColumnDefinition { Width = main ? new GridLength(1, GridUnitType.Star) : new GridLength(0) }); caption.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); frameContent.Children.Add(caption);
            Border brand = new Border { Tag = main ? "main-caption-brand" : "dialog-caption-brand", Padding = new Thickness(16, 0, 0, 0) }; brand.SetResourceReference(Border.BackgroundProperty, "AppSidebar"); caption.Children.Add(brand);
            TextBlock title = Ui.Text("", 11.5, Ui.Muted); title.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted"); title.SetBinding(TextBlock.TextProperty, new Binding("Title") { Source = owner }); title.TextTrimming = TextTrimming.CharacterEllipsis; title.Tag = "window-caption-title"; title.VerticalAlignment = VerticalAlignment.Center; title.TextWrapping = TextWrapping.NoWrap; title.IsHitTestVisible = false; brand.Child = title;
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal }; Grid.SetColumn(buttons, 2); caption.Children.Add(buttons);
            Path ignored;
            if (owner.ResizeMode != ResizeMode.NoResize) buttons.Children.Add(CaptionButton("minimize", "最小化", "M1.5,6.5 L10.5,6.5", delegate { SystemCommands.MinimizeWindow(owner); }, false, out ignored));
            if (resizable) { maximizeButton = CaptionButton("maximize", "最大化", MaximizeGeometry(false), delegate { if (owner.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(owner); else SystemCommands.MaximizeWindow(owner); }, false, out maximizeGlyph); buttons.Children.Add(maximizeButton); }
            buttons.Children.Add(CaptionButton("close", closeLabel, "M1.5,1.5 L10.5,10.5 M10.5,1.5 L1.5,10.5", delegate { SystemCommands.CloseWindow(owner); }, true, out ignored));
            Grid.SetRow(body, 1); frameContent.Children.Add(body);
            owner.StateChanged += delegate { UpdateWindowFrame(); };
            owner.LocationChanged += delegate { UpdateMaximizedInsets(); };
            owner.SizeChanged += delegate { UpdateMaximizedInsets(); };
            frameContent.SizeChanged += delegate { UpdateFrameClip(); };
            UpdateWindowFrame();
        }
        static string MaximizeGeometry(bool restored)
        { return restored ? "M4.5,1.5 L10.5,1.5 L10.5,7.5 M1.5,4.5 L7.5,4.5 L7.5,10.5 L1.5,10.5 Z" : "M1.5,1.5 L10.5,1.5 L10.5,10.5 L1.5,10.5 Z"; }
        static Button CaptionButton(string key, string label, string geometry, Action action, bool close, out Path glyph)
        {
            Button button = Ui.Button("", action); button.Tag = "window-" + key; button.ToolTip = label;
            button.Style = (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Setter Property='Width' Value='44'/><Setter Property='Height' Value='32'/><Setter Property='Foreground' Value='{DynamicResource AppCaptionFg}'/><Setter Property='Background' Value='Transparent'/><Setter Property='Padding' Value='0'/><Setter Property='Cursor' Value='Arrow'/><Setter Property='Focusable' Value='True'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='Plate' Background='{TemplateBinding Background}' CornerRadius='4' Margin='2,3' BorderThickness='1' BorderBrush='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='" + (close ? "#C42B1C" : "{DynamicResource AppCaptionHover}") + @"'/><Setter Property='Foreground' Value='" + (close ? "White" : "{DynamicResource AppInk}") + @"'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='Plate' Property='Opacity' Value='0.78'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Plate' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='Plate' Property='Opacity' Value='0.4'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
            Canvas icon = new Canvas { Width = 12, Height = 12, IsHitTestVisible = false };
            glyph = new Path { Data = Geometry.Parse(geometry), StrokeThickness = 1, SnapsToDevicePixels = true };
            glyph.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button }); icon.Children.Add(glyph); button.Content = icon;
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            System.Windows.Automation.AutomationProperties.SetName(button, label); return button;
        }
        void UpdateWindowFrame()
        {
            bool maximized = owner.WindowState == WindowState.Maximized;
            if (maximizeButton != null)
            {
                maximizeGlyph.Data = Geometry.Parse(MaximizeGeometry(maximized));
                maximizeButton.ToolTip = maximized ? "恢复窗口" : "最大化";
                System.Windows.Automation.AutomationProperties.SetName(maximizeButton, (string)maximizeButton.ToolTip);
            }
            windowFrame.BorderThickness = new Thickness(maximized ? 0 : 1); windowFrame.CornerRadius = new CornerRadius(maximized ? 0 : 8);
            UpdateMaximizedInsets();
            UpdateFrameClip();
        }
        void UpdateMaximizedInsets()
        {
            if (owner.WindowState != WindowState.Maximized) { windowFrame.Margin = new Thickness(0); return; }
            IntPtr handle = new WindowInteropHelper(owner).Handle; if (handle == IntPtr.Zero) return;
            Rect outer = DesktopNative.Bounds(owner); if (outer.IsEmpty) return;
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            Matrix fromDevice = DesktopNative.FromDevice(owner);
            // A maximized native resizable frame extends beyond the work area. Keep all of our
            // visible content inside it, including when the taskbar is on the left or top.
            windowFrame.Margin = new Thickness(Math.Max(0, work.Left - outer.Left) * fromDevice.M11,
                Math.Max(0, work.Top - outer.Top) * fromDevice.M22, Math.Max(0, outer.Right - work.Right) * fromDevice.M11,
                Math.Max(0, outer.Bottom - work.Bottom) * fromDevice.M22);
        }
        void UpdateFrameClip()
        {
            double radius = owner.WindowState == WindowState.Maximized ? 0 : 7;
            frameContent.Clip = new RectangleGeometry(new Rect(0, 0, frameContent.ActualWidth, frameContent.ActualHeight), radius, radius);
        }
    }
}
