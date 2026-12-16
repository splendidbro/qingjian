using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    public static partial class Ui
    {
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI");
        public static readonly Brush PaperInk = Brush("#1A1C1E");
        public static readonly Brush PaperMuted = Brush("#5F666D");
        public static bool IsDark { get; private set; }
        public static event Action ThemeChanged;
        public static Brush Ink = Brush("#1A1C1E");
        public static Brush Muted = Brush("#5F666D");
        public static Brush Green = Brush("#0067C0");
        public static Brush Surface = Brush("#F9F9FA");
        public static Brush SidebarSurface = Brush("#F3F3F3");
        public static Brush CardSurface = Brushes.White;
        public static Brush SubtleSurface = Brush("#ECEEF1");
        public static Brush NavActiveSurface = Brush("#E6E9ED");
        public static Brush BorderLine = Brush("#E2E5E9");
        public static Brush ControlBorder = Brush("#D4D8DE");
        public static Brush AccentSoft = Brush("#E5F0FA");
        public static Brush Danger = Brush("#C42B1C");
        public static SolidColorBrush Brush(string color) { return (SolidColorBrush)new BrushConverter().ConvertFromString(color); }
        public static void ApplyTheme(bool dark)
        {
            IsDark = dark;
            Ink = Brush(dark ? "#EAECEF" : "#1A1C1E");
            Muted = Brush(dark ? "#9AA2AE" : "#5F666D");
            Green = Brush(dark ? "#4C9AFF" : "#0067C0");
            Surface = Brush(dark ? "#1B1D22" : "#F9F9FA");
            SidebarSurface = Brush(dark ? "#16181C" : "#F3F3F3");
            CardSurface = Brush(dark ? "#22252C" : "#FFFFFF");
            SubtleSurface = Brush(dark ? "#282C35" : "#ECEEF1");
            NavActiveSurface = Brush(dark ? "#2A2E38" : "#E6E9ED");
            BorderLine = Brush(dark ? "#2E333D" : "#E2E5E9");
            ControlBorder = Brush(dark ? "#3A404D" : "#D4D8DE");
            AccentSoft = Brush(dark ? "#1E324A" : "#E5F0FA");
            Danger = Brush(dark ? "#F87171" : "#C42B1C");
            if (Application.Current != null)
            {
                ResourceDictionary res = Application.Current.Resources;
                res["AppSurface"] = Surface;
                res["AppSidebar"] = SidebarSurface;
                res["AppCard"] = CardSurface;
                res["AppSubtle"] = SubtleSurface;
                res["AppHover"] = Brush(dark ? "#2D323D" : "#F0F2F5");
                res["AppBtnHover"] = Brush(dark ? "#1AFFFFFF" : "#0D000000");
                res["AppBtnPress"] = Brush(dark ? "#28FFFFFF" : "#18000000");
                res["AppNavActive"] = NavActiveSurface;
                res["AppBorder"] = BorderLine;
                res["AppControlBorder"] = ControlBorder;
                res["AppWindowBorder"] = Brush(dark ? "#353B47" : "#CFD4DC");
                res["AppInk"] = Ink;
                res["AppMuted"] = Muted;
                res["AppAccent"] = Green;
                res["AppAccentSoft"] = AccentSoft;
                res["AppDanger"] = Danger;
                res["AppCaptionFg"] = Brush(dark ? "#B8C0CC" : "#4A525A");
                res["AppCaptionHover"] = Brush(dark ? "#2C313B" : "#E6E8EC");
                res["AppScrollThumb"] = Brush(dark ? "#4B5260" : "#C0C6CE");
                res["AppScrollHover"] = Brush(dark ? "#697282" : "#8E97A3");
                res["AppInputBg"] = Brush(dark ? "#252931" : "#FFFFFF");
                res["AppMenuBg"] = Brush(dark ? "#23272F" : "#FFFFFF");
                res["AppMenuHighlight"] = Brush(dark ? "#2F3541" : "#F0F3F7");
                res["AppHighlightBg"] = Brush(dark ? "#5C4B12" : "#FFF0A6");
            }
            Action handler = ThemeChanged; if (handler != null) handler();
        }
        public static Brush Paper(string key)
        {
            return Brush(AppearanceColors.Hex(key));
        }
        public static Brush DesktopPaper(Note note)
        {
            SolidColorBrush brush = ((SolidColorBrush)Paper(note.Color)).Clone();
            brush.Opacity = 1 - Math.Max(0, Math.Min(85, note.Transparency)) / 100.0;
            return brush;
        }
        public static void Install()
        {
            ApplyTheme(false);
            string xaml = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='Window'><Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI'/><Setter Property='FontSize' Value='13'/><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='{DynamicResource AppSurface}'/><Setter Property='UseLayoutRounding' Value='True'/><Setter Property='SnapsToDevicePixels' Value='True'/><Setter Property='TextOptions.TextFormattingMode' Value='Display'/><Setter Property='TextOptions.TextRenderingMode' Value='ClearType'/></Style>
<Style TargetType='TextBox'><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='CaretBrush' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='8,6'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='SelectionBrush' Value='#99C7EC'/></Style>
<Style TargetType='Button'><Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='{DynamicResource AppAccent}'/><Setter Property='BorderBrush' Value='{DynamicResource AppControlBorder}'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='12,7'/><Setter Property='Cursor' Value='Hand'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5'><Grid><Border x:Name='overlay' Background='Transparent' CornerRadius='5' IsHitTestVisible='False'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='overlay' Property='Background' Value='{DynamicResource AppBtnHover}'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='overlay' Property='Background' Value='{DynamicResource AppBtnPress}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderThickness' Value='1'/><Setter TargetName='bd' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='CheckBox'><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,4'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent' VerticalAlignment='Center'><Border x:Name='box' Width='16' Height='16' CornerRadius='4' Background='#14FFFFFF' BorderBrush='#868E96' BorderThickness='1.35' VerticalAlignment='Center'><Path x:Name='mark' Data='M 3,7.2 L 6,10.2 L 11.5,4.2' Stroke='White' StrokeThickness='1.7' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ContentPresenter x:Name='content' Margin='7,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/></StackPanel><ControlTemplate.Triggers><Trigger Property='HasContent' Value='False'><Setter TargetName='content' Property='Visibility' Value='Collapsed'/><Setter TargetName='content' Property='Margin' Value='0'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='box' Property='Background' Value='{DynamicResource AppAccent}'/><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='mark' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='box' Property='BorderThickness' Value='1.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='RadioButton'><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='VerticalContentAlignment' Value='Center'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,4'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RadioButton'><StackPanel Orientation='Horizontal' Background='Transparent' VerticalAlignment='Center'><Border x:Name='ring' Width='16' Height='16' CornerRadius='8' Background='{DynamicResource AppInputBg}' BorderBrush='#868E96' BorderThickness='1.35' VerticalAlignment='Center'><Ellipse x:Name='dot' Width='6' Height='6' Fill='White' Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ContentPresenter Margin='8,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/></StackPanel><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='ring' Property='Background' Value='{DynamicResource AppAccent}'/><Setter TargetName='ring' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='dot' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='ring' Property='BorderBrush' Value='{DynamicResource AppAccent}'/><Setter TargetName='ring' Property='BorderThickness' Value='1.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBox'><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Background' Value='{DynamicResource AppInputBg}'/><Setter Property='BorderBrush' Value='{DynamicResource AppControlBorder}'/><Setter Property='BorderThickness' Value='1'/><Setter Property='Padding' Value='10,5'/><Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border x:Name='Field' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='5'><Path Data='M0,0 L4,4 L8,0' Stroke='{DynamicResource AppMuted}' StrokeThickness='1.25' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,10,0'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Field' Property='BorderBrush' Value='{DynamicResource AppAccent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton><ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='10,4,28,4' VerticalAlignment='Center' IsHitTestVisible='False'/><Border x:Name='Focus' BorderBrush='{DynamicResource AppAccent}' BorderThickness='1' CornerRadius='5' IsHitTestVisible='False' Visibility='Collapsed'/><Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'><Border Background='{DynamicResource AppMenuBg}' BorderBrush='{DynamicResource AppControlBorder}' BorderThickness='1' CornerRadius='8' Padding='4' Margin='0,4,0,0' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'><ScrollViewer MaxHeight='{TemplateBinding MaxDropDownHeight}' CanContentScroll='True' VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer></Border></Popup></Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Focus' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBoxItem'><Setter Property='Padding' Value='10,6'/><Setter Property='Foreground' Value='{DynamicResource AppInk}'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='Item' Background='Transparent' CornerRadius='4' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='Item' Property='Background' Value='{DynamicResource AppAccentSoft}'/><Setter Property='Foreground' Value='{DynamicResource AppAccent}'/></Trigger><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Item' Property='Background' Value='{DynamicResource AppMenuHighlight}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Background' Value='Transparent'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='pill' Background='{DynamicResource AppScrollThumb}' CornerRadius='3' Margin='2,2' Width='4' HorizontalAlignment='Center'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='pill' Property='Background' Value='{DynamicResource AppScrollHover}'/><Setter TargetName='pill' Property='Width' Value='6'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='pill' Property='Background' Value='{DynamicResource AppScrollHover}'/><Setter TargetName='pill' Property='Width' Value='6'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter><Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='8'/><Setter Property='MinHeight' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='False'><Track.Thumb><Thumb Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='pill' Background='{DynamicResource AppScrollThumb}' CornerRadius='3' Margin='2,2' Height='4' VerticalAlignment='Center'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='pill' Property='Background' Value='{DynamicResource AppScrollHover}'/><Setter TargetName='pill' Property='Height' Value='6'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>
<Style TargetType='ListBox'><Setter Property='BorderThickness' Value='0'/><Setter Property='Background' Value='Transparent'/><Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/></Style>
<Style TargetType='ListBoxItem'><Setter Property='Padding' Value='0'/><Setter Property='Margin' Value='0,0,0,4'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'><Border x:Name='card' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' CornerRadius='6'><Grid><Border x:Name='bar' Width='3' CornerRadius='1.5' Background='{DynamicResource AppAccent}' HorizontalAlignment='Left' Margin='1,8,0,8' Visibility='Collapsed'/><ContentPresenter/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='card' Property='Background' Value='{DynamicResource AppCard}'/><Setter TargetName='card' Property='BorderBrush' Value='{DynamicResource AppControlBorder}'/><Setter TargetName='bar' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='card' Property='Background' Value='{DynamicResource AppHover}'/></Trigger><MultiTrigger><MultiTrigger.Conditions><Condition Property='IsSelected' Value='True'/><Condition Property='IsMouseOver' Value='True'/></MultiTrigger.Conditions><Setter TargetName='card' Property='Background' Value='{DynamicResource AppCard}'/></MultiTrigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(xaml));
            Style windowStyle = new Style(typeof(Window), (Style)Application.Current.FindResource(typeof(Window)));
            windowStyle.Setters.Add(new Setter(Window.IconProperty, Icons.Notebook));
            Application.Current.Resources[typeof(Window)] = windowStyle;
            PopupTheme.Install();
        }
        public static TextBlock Text(string text, double size, Brush color)
        {
            TextBlock tb = new TextBlock { Text = text, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap };
            if (ReferenceEquals(color, Ink)) tb.SetResourceReference(TextBlock.ForegroundProperty, "AppInk");
            else if (ReferenceEquals(color, Muted)) tb.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
            else if (ReferenceEquals(color, Green)) tb.SetResourceReference(TextBlock.ForegroundProperty, "AppAccent");
            else if (ReferenceEquals(color, Danger)) tb.SetResourceReference(TextBlock.ForegroundProperty, "AppDanger");
            return tb;
        }
        public static void SetHighlightedText(TextBlock block, string text, string query)
        {
            text = text ?? "";
            block.Inlines.Clear();
            int start, length;
            if (string.IsNullOrWhiteSpace(query) || !PinyinSearch.FindMatch(text, query, out start, out length))
            {
                block.Text = text;
                return;
            }
            if (start > 0) block.Inlines.Add(new System.Windows.Documents.Run(text.Substring(0, start)));
            System.Windows.Documents.Run hit = new System.Windows.Documents.Run(text.Substring(start, length));
            hit.SetResourceReference(System.Windows.Documents.TextElement.BackgroundProperty, "AppHighlightBg");
            hit.FontWeight = FontWeights.SemiBold;
            block.Inlines.Add(hit);
            if (start + length < text.Length) block.Inlines.Add(new System.Windows.Documents.Run(text.Substring(start + length)));
        }
        public static Button Button(string text, Action action, bool primary = false)
        {
            Button b = new Button { Content = text };
            if (primary) { b.SetResourceReference(Control.BackgroundProperty, "AppAccent"); b.Foreground = Brushes.White; SetInkRole(b, 5); }
            b.Click += delegate { action(); }; return b;
        }
        public static Border Line()
        { Border line = new Border { Height = 1, Margin = new Thickness(0, 12, 0, 12) }; line.SetResourceReference(Border.BackgroundProperty, "AppBorder"); return line; }
        public static Border Pill(string text, Brush color)
        { string hex = ((SolidColorBrush)color).Color.ToString().Substring(3); return new Border { Background = color, CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 3, 7, 3), Child = Text(text, 11, NoteInk(hex)), HorizontalAlignment = HorizontalAlignment.Left }; }
        public static string ReminderText(Note n)
        {
            DateTime? at = n.SnoozeUntil ?? n.ReminderAt;
            return n.ReminderPending ? "提醒待处理" : at.HasValue ? at.Value.ToString("MM-dd HH:mm") + " · " + (n.SnoozeUntil.HasValue ? "稍后提醒" : Schedule.Describe(n.Repeat, n.RepeatMask)) : "未设提醒";
        }
    }

    public sealed partial class EditorPanel : Grid, IDisposable
    {
        readonly Store store;
        readonly Controller controller;
        readonly bool compact;
        Note note;
        bool binding;
        readonly TextBox title;
        readonly TextBox body;
        readonly StackPanel rows;
        readonly ScrollViewer todoScroll;
        readonly TextBox add;
        readonly StackPanel todoPanel;
        readonly Grid todoEntry;
        readonly Button reminder;
        readonly Button appearance;
        readonly AppearancePopup appearancePopup;
        readonly StackPanel toolbar;
        readonly TextBlock footer;
        readonly WrapPanel actions;
        readonly Button desktop, restore, more;
        readonly TextBlock addHint;
        internal event Action<Note> TrashRequested;
        readonly Dictionary<ReminderTarget, Button> itemReminderButtons = new Dictionary<ReminderTarget, Button>();
        readonly DispatcherTimer timeLabels;
        public Note Current { get { return note; } }
        internal TextBox TitleBox { get { return title; } }

        public EditorPanel(Store s, Controller c, bool small)
        {
            store = s; controller = c; compact = small;
            Margin = compact ? new Thickness(10, 4, 10, 6) : new Thickness(24, 18, 24, 18);
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            title = new TextBox { Tag = "note-title", FontFamily = compact ? Ui.UiFont : Ui.DisplayFont, FontSize = compact ? 12.5 : 20, FontWeight = FontWeights.SemiBold, Padding = compact ? new Thickness(0) : new Thickness(0, 2, 0, 6), MaxLength = 200, ToolTip = "便签标题" };
            title.TextChanged += delegate { if (!binding && note != null) { note.Title = title.Text; store.Touch(this, note); } };
            if (!compact) Children.Add(title);
            toolbar = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            appearancePopup = new AppearancePopup(store);
            datePopup = new TodoDatePopup(store);
            appearance = Ui.Button("", delegate { appearancePopup.Toggle(appearance, note); });
            appearance.Tag = "editor-appearance"; appearance.ToolTip = "调整颜色、透明度和排版，即改即存";
            actions = new WrapPanel { Tag = "editor-actions" };
            reminder = Ui.Button("", delegate { if (note != null) controller.SetReminder(note, Window.GetWindow(this)); });
            reminder.Tag = "editor-reminder"; reminder.ToolTip = "设置整张便签提醒；单条待办可在事项下方设置";
            if (!compact)
            {
                restore = Ui.Button("恢复便签", RequestTrashChange, true); restore.Visibility = Visibility.Collapsed; actions.Children.Add(restore);
                desktop = Ui.Button("", delegate { if (note != null) controller.OpenSticky(note); }); desktop.Content = Icons.LabelWithGlyph("popout", "贴到桌面", 13, 12.5); desktop.Tag = "editor-desktop"; actions.Children.Add(desktop);
            }
            actions.Children.Add(reminder);
            if (!compact)
            {
                appearance.Content = Icons.LabelWithGlyph("palette", "外观", 13, 12.5); actions.Children.Add(appearance);
                more = Ui.Button("", delegate { ShowEditorMenu(); }); more.Content = Icons.LabelWithGlyph("more", "操作", 13, 12.5); more.Tag = "editor-more"; more.ToolTip = "恢复删除事项、移到回收站"; actions.Children.Add(more);
            }
            foreach (Button button in actions.Children) { button.FontSize = 12.5; button.Padding = new Thickness(8, 5, 8, 5); button.Margin = new Thickness(0, 0, 4, 2); }
            if (!compact)
            {
                foreach (Button button in actions.Children.Cast<Button>().Where(button => button != restore))
                {
                    button.Foreground = Ui.Muted;
                    button.Background = Brushes.Transparent;
                    button.BorderThickness = new Thickness(0);
                }
            }
            if (compact) { reminder.FontSize = 11; reminder.MaxWidth = 240; reminder.Padding = new Thickness(0, 4, 8, 4); }
            toolbar.Children.Add(actions);
            if (!compact) toolbar.Children.Add(new Border { Height = 1, Background = Ui.Brush("#14000000"), Margin = new Thickness(0, 8, 0, 0) });
            InitializeFindBar();
            SetRow(toolbar, 1); Children.Add(toolbar);
            body = new TextBox { Tag = "note-body", FontSize = compact ? 13.5 : 14.5, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 4, 5, 8), VerticalContentAlignment = VerticalAlignment.Top, ToolTip = "在这里记录想法，内容会自动保存" };
            body.TextChanged += delegate { if (!binding && note != null) { note.Body = body.Text; store.Touch(this, note); } };
            SetRow(body, 2); Children.Add(body);
            todoPanel = new StackPanel();
            pendingHeading = Ui.Text("", 11, Ui.Muted); pendingHeading.Margin = new Thickness(0, 0, 0, 6); pendingHeading.Visibility = compact ? Visibility.Collapsed : Visibility.Visible; todoPanel.Children.Add(pendingHeading);
            rows = new StackPanel { Tag = "pending-rows" }; todoPanel.Children.Add(rows); SetupReorder(rows, false);
            Grid entry = todoEntry = new Grid { Margin = new Thickness(0, compact ? 2 : 8, 0, 0) };
            entry.ColumnDefinitions.Add(new ColumnDefinition()); entry.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            add = new TextBox { MinHeight = 35, ToolTip = "输入待办，按 Enter 添加", MaxLength = 2000, Background = Ui.Brush("#66FFFFFF"), Margin = new Thickness(0, 0, 6, 0) };
            add.AcceptsReturn = true; add.TextWrapping = TextWrapping.Wrap; ConfigureInput(add, null);
            entry.Children.Add(add);
            Button addButton = Ui.Button("＋", AddTodo); addButton.ToolTip = "添加待办"; SetColumn(addButton, 1); entry.Children.Add(addButton);
            if (compact)
            {
                entry.ColumnDefinitions[0].Width = new GridLength(28); entry.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
                SetColumn(addButton, 0); SetColumn(add, 1); addButton.Padding = new Thickness(0); addButton.Foreground = Ui.Muted;
                add.MinHeight = 27; add.FontSize = 12; add.Padding = new Thickness(0, 3, 0, 3); add.Background = Brushes.Transparent; add.Margin = new Thickness(0);
                TextBlock hint = Ui.Text("添加待办…", 12, Ui.Muted); hint.IsHitTestVisible = false; hint.VerticalAlignment = VerticalAlignment.Center; SetColumn(hint, 1); entry.Children.Add(hint);
                add.TextChanged += delegate { hint.Visibility = add.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            }
            todoPanel.Children.Add(entry);
            if (!compact)
            {
                addHint = Ui.Text("输入第一条待办，按 Enter 添加", 12, Ui.Muted); addHint.Margin = new Thickness(8, 0, 10, 0); addHint.VerticalAlignment = VerticalAlignment.Center; addHint.IsHitTestVisible = false; entry.Children.Add(addHint);
                add.TextChanged += delegate { addHint.Visibility = add.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            }
            InitializeCompletedGroup();
            todoScroll = new ScrollViewer { Content = todoPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            SetRow(todoScroll, 2); Children.Add(todoScroll);
            StackPanel footerArea = new StackPanel(); footer = Ui.Text("", 11, Ui.Muted); footer.Margin = new Thickness(0, 12, 0, 0); footerArea.Children.Add(footer); InitializeUndo(footerArea); InitializeAttachments(footerArea); InitializeLinks(footerArea); SetRow(footerArea, 3); Children.Add(footerArea);
            if (compact) footer.Visibility = Visibility.Collapsed;
            store.Changed += OnChanged;
            timeLabels = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timeLabels.Tick += delegate { if (IsVisible) { RefreshReminderLabels(DateTime.Now); RefreshDateLabels(DateTime.Now); UpdateUndoNotice(DateTime.Now); } };
            Loaded += delegate { timeLabels.Start(); };
            Unloaded += delegate { timeLabels.Stop(); datePopup.Close(); };
        }
        void OnChanged(object source)
        {
            if (note == null) return;
            if (ReferenceEquals(source, this)) { UpdateMeta(); return; }
            // A pending edit in the new-task field remains intact across remote edits.
            Bind(note);
        }
        public void Bind(Note n)
        {
            bool different = !ReferenceEquals(note, n);
            if (different) RememberEntryDraft();
            datePopup.CheckOwner(n);
            if (different || (n != null && n.Deleted)) { appearancePopup.Close(); ClosePasteMenu(); CloseEditorMenu(); if (different) CloseFindBar(); }
            note = n; if (different) ResetUndoNotice(); Visibility = n == null ? Visibility.Collapsed : Visibility.Visible;
            if (different) { rows.Children.Clear(); completedRows.Children.Clear(); rowViews.Clear(); itemReminderButtons.Clear(); }
            if (n == null) return;
            binding = true;
            try
            {
                ReplaceBoundText(title, n.Title, different);
                ReplaceBoundText(body, n.Body, different);
                if (different) RestoreEntryDraft();
                body.Visibility = n.Kind == "note" ? Visibility.Visible : Visibility.Collapsed;
                todoScroll.Visibility = n.Kind == "todo" ? Visibility.Visible : Visibility.Collapsed;
                if (!compact) title.IsReadOnly = n.Deleted;
                body.IsReadOnly = n.Deleted;
                todoPanel.IsEnabled = !n.Deleted; reminder.IsEnabled = appearance.IsEnabled = !n.Deleted;
                todoEntry.Visibility = n.Deleted ? Visibility.Collapsed : Visibility.Visible;
                if (!compact)
                {
                    desktop.Visibility = appearance.Visibility = reminder.Visibility = more.Visibility = n.Deleted ? Visibility.Collapsed : Visibility.Visible;
                    restore.Visibility = n.Deleted ? Visibility.Visible : Visibility.Collapsed;
                }
                UpdateMeta(); UpdatePaper();
            }
            finally { binding = false; }
        }
        void UpdatePaper() { Background = Brushes.Transparent; if (note != null && Parent is Border) ((Border)Parent).Background = compact ? Brushes.Transparent : Ui.Paper(note.Color); }
        void UpdateMeta()
        {
            datePopup.CheckOwner(note);
            bool hasReminder = note.ReminderAt.HasValue || note.SnoozeUntil.HasValue || note.ReminderPending;
            if (compact)
                reminder.Content = Ui.Text("整张提醒 · " + Ui.ReminderText(note), 11, Ui.Green);
            else
            {
                reminder.Content = Icons.LabelWithGlyph("bell", hasReminder ? "已设提醒" : "设置提醒", 13, 12.5);
                reminder.Foreground = hasReminder ? Ui.Green : Ui.Muted;
                Ui.SetInkRole(reminder, hasReminder ? 4 : 2);
            }
            reminder.ToolTip = hasReminder ? "整张便签：" + Ui.ReminderText(note) + "\n点击修改；各待办的提醒独立设置。" : "设置整张便签提醒；各待办的提醒独立设置。";
            if (compact) reminder.Visibility = hasReminder ? Visibility.Visible : Visibility.Collapsed;
            footer.Text = "此便签在回收站中，恢复后即可编辑";
            footer.Visibility = !compact && note.Deleted ? Visibility.Visible : Visibility.Collapsed;
            if (addHint != null) addHint.Text = note.Todos.Count == 0 ? "输入第一条待办，按 Enter 添加" : "添加待办…";
            ApplyTypography();
            add.Background = compact ? Brushes.Transparent : AppearanceColors.LightText(note.Color) ? Ui.Brush("#18FFFFFF") : Ui.Brush("#85FFFFFF");
            if (note.Kind == "todo") BuildTodos();
            BuildAttachments();
            BuildLinks();
            UpdateUndo();
            RefreshReminderLabels(DateTime.Now);
            RefreshDateLabels(DateTime.Now);
            Ui.TintNote(this, note);
        }
        internal void RefreshReminderLabels(DateTime now)
        {
            foreach (var entry in itemReminderButtons)
            {
                ReminderTarget target = entry.Key; Button button = entry.Value;
                bool overdue = target.Overdue(now);
                string label = (target.Item.Done ? "" : "◷ ") + target.Description(now);
                TextBlock content = button.Content as TextBlock;
                if (content == null || content.Text != label) { content = Ui.Text(label, 11, Ui.Muted); button.Content = content; }
                content.Foreground = overdue ? Ui.NoteWarning(note.Color) : Ui.NoteMuted(note.Color);
                Ui.SetInkRole(content, overdue ? 3 : 2);
                button.Background = overdue ? Ui.Brush("#18C42B1C") : Brushes.Transparent;
                button.IsEnabled = target.Enabled;
                button.ToolTip = target.Item.Done ? "该项已完成，提醒已取消" : "设置此项提醒 · " + target.Title;
                button.Visibility = !target.Item.Done && (target.Item.ReminderAt.HasValue || target.Item.SnoozeUntil.HasValue || target.Item.ReminderPending) ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        void AddTodo()
        {
            if (note == null || note.Deleted || string.IsNullOrWhiteSpace(add.Text)) return;
            if (note.Todos.Count >= 10000) return;
            if (Checklist.InsertItems(note, null, new[] { add.Text.Trim() }).Length == 0) return;
            add.Clear(); store.Touch(this, note); add.Focus();
        }
        public void FocusTitle() { title.Focus(); title.SelectAll(); }
        public void Dispose() { store.Changed -= OnChanged; timeLabels.Stop(); appearancePopup.Dispose(); datePopup.Dispose(); ClosePasteMenu(); CloseEditorMenu(); }
    }
}
