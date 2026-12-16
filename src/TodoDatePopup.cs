using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Markup;
using Calendar = System.Windows.Controls.Calendar;

namespace Qingjian
{
    internal sealed class TodoDatePanel : Border, IDisposable
    {
        readonly Note note;
        readonly Todo item;
        readonly Store store;
        readonly Calendar calendar;
        readonly TextBlock status;
        readonly Button clear;
        bool binding;
        internal TodoDatePanel(Note note, Todo item, Store store, Action close)
        {
            this.note = note; this.item = item; this.store = store;
            Width = 288; Padding = new Thickness(18, 15, 18, 13); Margin = new Thickness(8);
            CornerRadius = new CornerRadius(10); Background = Brushes.White; BorderBrush = Ui.Brush("#DCE0E6"); BorderThickness = new Thickness(1);
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = .14 };
            System.Windows.Documents.TextElement.SetFontFamily(this, Ui.UiFont);
            System.Windows.Documents.TextElement.SetForeground(this, Ui.Ink);
            StackPanel content = new StackPanel(); Child = content;
            DockPanel heading = new DockPanel(); Button dismiss = Ui.Button("×", close); dismiss.Padding = new Thickness(6, 0, 0, 0); dismiss.ToolTip = "收起日期面板"; DockPanel.SetDock(dismiss, Dock.Right); heading.Children.Add(dismiss);
            TextBlock caption = Ui.Text("截止日期", 15, Ui.Ink); caption.FontWeight = FontWeights.SemiBold; heading.Children.Add(caption); content.Children.Add(heading);
            TextBlock subject = Ui.Text(item.Text, 11, Ui.Muted); subject.TextWrapping = TextWrapping.NoWrap; subject.TextTrimming = TextTrimming.CharacterEllipsis; subject.Margin = new Thickness(0, 5, 0, 12); content.Children.Add(subject);
            UniformGrid shortcuts = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 9) };
            Button today = Ui.Button("今天", delegate { Set(DateTime.Today); }); today.Tag = "date-today"; today.Background = Ui.Brush("#ECEEF1"); today.Margin = new Thickness(0, 0, 5, 0);
            Button tomorrow = Ui.Button("明天", delegate { Set(DateTime.Today.AddDays(1)); }); tomorrow.Tag = "date-tomorrow"; tomorrow.Background = Ui.Brush("#ECEEF1"); shortcuts.Children.Add(today); shortcuts.Children.Add(tomorrow); content.Children.Add(shortcuts);
            calendar = new Calendar { Tag = "due-calendar", SelectionMode = CalendarSelectionMode.SingleDate, Language = XmlLanguage.GetLanguage("zh-CN"), FirstDayOfWeek = DayOfWeek.Monday, Background = Brushes.White, BorderThickness = new Thickness(0), DisplayDate = item.DueDate ?? DateTime.Today };
            calendar.CalendarDayButtonStyle = DayStyle();
            Viewbox calendarView = new Viewbox { Stretch = Stretch.Uniform, Child = calendar, Margin = new Thickness(0, 0, 0, 10) }; content.Children.Add(calendarView);
            status = Ui.Text("", 12, Ui.Green); status.Tag = "due-date-status"; status.Margin = new Thickness(0, 0, 0, 8); content.Children.Add(status);
            clear = Ui.Button("清除截止日期", delegate { Set(null); }); clear.Tag = "date-clear"; clear.HorizontalAlignment = HorizontalAlignment.Left; clear.Padding = new Thickness(0, 4, 0, 7); content.Children.Add(clear);
            content.Children.Add(Ui.Text("选择即生效 · 自动保存\n只标注日期，不会弹出提醒", 10, Ui.Muted));
            calendar.SelectedDatesChanged += delegate { if (!binding && calendar.SelectedDate.HasValue) Set(calendar.SelectedDate); };
            Refresh(); store.Changed += Changed;
        }
        void Set(DateTime? day)
        {
            if (binding || !TodoDates.CanSet(note, item)) return;
            if (TodoDates.Set(note, item, day)) store.Touch(this, note);
            if (day.HasValue) calendar.DisplayDate = day.Value;
            Refresh();
        }
        void Changed(object sender) { Refresh(); }
        void Refresh()
        {
            binding = true;
            try
            {
                IsEnabled = TodoDates.CanSet(note, item);
                calendar.SelectedDate = item.DueDate;
                clear.IsEnabled = item.DueDate.HasValue;
                status.Text = item.DueDate.HasValue ? item.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 截止" : "未设置截止日期";
            }
            finally { binding = false; }
        }
        public void Dispose() { store.Changed -= Changed; }
        static Style DayStyle()
        {
            return (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CalendarDayButton'>
<Setter Property='Foreground' Value='#1A1C1E'/><Setter Property='Background' Value='Transparent'/><Setter Property='BorderBrush' Value='Transparent'/><Setter Property='BorderThickness' Value='1'/><Setter Property='FontSize' Value='10'/><Setter Property='Margin' Value='1'/><Setter Property='Padding' Value='2'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CalendarDayButton'><Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='4' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></ControlTemplate></Setter.Value></Setter>
<Style.Triggers>
<Trigger Property='IsInactive' Value='True'><Setter Property='Foreground' Value='#98A0AA'/></Trigger>
<Trigger Property='IsToday' Value='True'><Setter Property='BorderBrush' Value='#0067C0'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#EEF2F7'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='#0067C0'/></Trigger>
<Trigger Property='IsSelected' Value='True'><Setter Property='Background' Value='#0067C0'/><Setter Property='Foreground' Value='White'/></Trigger>
<Trigger Property='IsBlackedOut' Value='True'><Setter Property='Opacity' Value='0.35'/></Trigger>
</Style.Triggers></Style>");
        }
    }

    internal sealed class TodoDatePopup : IDisposable
    {
        readonly Store store;
        readonly Popup popup = new Popup { AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Bottom };
        Window owner;
        TodoDatePanel panel;
        Note note;
        Todo item;
        internal bool IsOpen { get { return popup.IsOpen; } }
        internal TodoDatePanel Panel { get { return panel; } }
        internal TodoDatePopup(Store store) { this.store = store; popup.Closed += delegate { Release(); }; }
        internal void Open(FrameworkElement anchor, Note note, Todo item)
        {
            Close(); if (!TodoDates.CanSet(note, item)) return;
            this.note = note; this.item = item; owner = Window.GetWindow(anchor); popup.PlacementTarget = anchor;
            panel = new TodoDatePanel(note, item, store, Close);
            panel.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
            double available = owner == null ? SystemParameters.WorkArea.Height : DesktopNative.WorkArea(owner, null).Height;
            popup.Child = new ScrollViewer { Content = panel, MaxHeight = Math.Max(120, available - 16), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            if (owner != null) { owner.Deactivated += OwnerChanged; owner.LocationChanged += OwnerChanged; owner.SizeChanged += OwnerSizeChanged; owner.Closed += OwnerChanged; }
            popup.IsOpen = true;
            if (owner == null || owner.IsHitTestVisible) panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        internal void CheckOwner(Note current) { if (IsOpen && (current != note || !TodoDates.CanSet(note, item))) Close(); }
        void OwnerChanged(object sender, EventArgs e) { Close(); }
        void OwnerSizeChanged(object sender, SizeChangedEventArgs e) { Close(); }
        internal void Close() { popup.IsOpen = false; Release(); }
        void Release()
        {
            if (owner != null) { owner.Deactivated -= OwnerChanged; owner.LocationChanged -= OwnerChanged; owner.SizeChanged -= OwnerSizeChanged; owner.Closed -= OwnerChanged; owner = null; }
            if (panel != null) { panel.Dispose(); panel = null; }
            popup.Child = null; note = null; item = null;
        }
        public void Dispose() { Close(); }
    }
}
