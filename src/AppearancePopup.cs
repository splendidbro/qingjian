using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Qingjian
{
    internal sealed partial class AppearancePanel : Border, IDisposable
    {
        readonly Note note;
        readonly Store store;
        readonly Dictionary<string, Button> swatches = new Dictionary<string, Button>();
        readonly Dictionary<int, Button> spacings = new Dictionary<int, Button>();
        readonly Slider transparency;
        readonly TextBlock percent, size;
        readonly Button smaller, larger;
        readonly CheckBox dense;
        bool binding;
        internal AppearancePanel(Note n, Store s, Action close)
        {
            note = n; store = s; Width = 284; Padding = new Thickness(18, 14, 18, 12); CornerRadius = new CornerRadius(10); Background = Brushes.White;
            BorderBrush = Ui.Brush("#DCE0E6"); BorderThickness = new Thickness(1); Margin = new Thickness(8);
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = .14 };
            TextElementSettings();
            StackPanel content = new StackPanel(); Child = content;
            DockPanel heading = new DockPanel(); Button dismiss = Ui.Button("×", close); dismiss.Tag = "dismiss-appearance"; dismiss.ToolTip = "收起外观面板"; dismiss.Padding = new Thickness(6, 0, 0, 0); dismiss.Foreground = Ui.Muted; DockPanel.SetDock(dismiss, Dock.Right); heading.Children.Add(dismiss);
            TextBlock caption = Ui.Text("外观", 15, Ui.Ink); caption.FontWeight = FontWeights.SemiBold; heading.Children.Add(caption); content.Children.Add(heading);
            TextBlock help = Ui.Text("只调整这张便签", 11, Ui.Muted); help.Margin = new Thickness(0, 3, 0, 12); content.Children.Add(help);
            BuildThemes(content);
            StackPanel palette = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-3, 0, 0, 13) }; content.Children.Add(palette);
            string[] colors = { "cream", "sage", "rose", "blue", "lilac" }, labels = { "奶油黄", "鼠尾草绿", "柔粉", "雾蓝", "浅紫" };
            for (int i = 0; i < colors.Length; i++)
            {
                string color = colors[i]; Button swatch = Ui.Button("", delegate { Change(delegate { note.Color = color; }); });
                swatch.Tag = "color-" + color; swatch.Style = (Style)Application.Current.FindResource("AppearanceSwatch"); swatch.Width = swatch.Height = 39; swatch.Margin = new Thickness(0, 0, 7, 0); swatch.Background = Ui.Paper(color); swatch.ToolTip = labels[i];
                System.Windows.Automation.AutomationProperties.SetName(swatch, labels[i]); swatches.Add(color, swatch); palette.Children.Add(swatch);
            }
            BuildCustomColors(content);
            DockPanel opacityHeading = new DockPanel(); percent = Ui.Text("", 12, Ui.Green); DockPanel.SetDock(percent, Dock.Right); opacityHeading.Children.Add(percent); opacityHeading.Children.Add(Ui.Text("背景透明度", 12, Ui.Ink)); content.Children.Add(opacityHeading);
            transparency = new Slider { Tag = "background-transparency", Minimum = 0, Maximum = 85, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 5, IsMoveToPointEnabled = true, Margin = new Thickness(0, 4, 0, 4), Style = (Style)Application.Current.FindResource("AppearanceSlider"), ToolTip = "0% 为不透明，文字保持清晰；贴边标签同步变化" }; content.Children.Add(transparency);
            transparency.ValueChanged += delegate { Change(delegate { note.Transparency = (int)Math.Round(transparency.Value); }); };
            TextBlock hint = Ui.Text("文字保持清晰 · 贴边标签同步", 10, Ui.Muted); content.Children.Add(hint);
            Border line = Ui.Line(); line.Margin = new Thickness(0, 13, 0, 11); content.Children.Add(line);
            DockPanel fontRow = new DockPanel(); StackPanel fontActions = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(fontActions, Dock.Right); fontRow.Children.Add(fontActions);
            smaller = Ui.Button("−", delegate { Change(delegate { note.TextSize = Math.Max(12, EffectiveSize() - 1); }); }); smaller.Tag = "font-smaller";
            larger = Ui.Button("＋", delegate { Change(delegate { note.TextSize = Math.Min(24, EffectiveSize() + 1); }); }); larger.Tag = "font-larger";
            smaller.ToolTip = "减小字号"; larger.ToolTip = "增大字号"; smaller.Width = larger.Width = 27; smaller.Padding = larger.Padding = new Thickness(0, 3, 0, 3);
            size = Ui.Text("", 12, Ui.Ink); size.Tag = "text-size"; size.Width = 34; size.TextAlignment = TextAlignment.Center; size.VerticalAlignment = VerticalAlignment.Center;
            fontActions.Children.Add(smaller); fontActions.Children.Add(size); fontActions.Children.Add(larger);
            Button autoFont = Ui.Button("默认", delegate { Change(delegate { note.TextSize = 0; }); }); autoFont.Tag = "font-default"; autoFont.Padding = new Thickness(9, 3, 0, 3); autoFont.FontSize = 11; fontActions.Children.Add(autoFont);
            TextBlock fontLabel = Ui.Text("文字大小", 12, Ui.Ink); fontLabel.VerticalAlignment = VerticalAlignment.Center; fontRow.Children.Add(fontLabel); content.Children.Add(fontRow);
            TextBlock spacingLabel = Ui.Text("行间距", 12, Ui.Ink); spacingLabel.Margin = new Thickness(0, 12, 0, 7); content.Children.Add(spacingLabel);
            UniformGrid spacingRow = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 9) }; content.Children.Add(spacingRow);
            int[] values = { 125, 155, 185 }; string[] names = { "紧密", "标准", "宽松" };
            for (int i = 0; i < values.Length; i++) { int value = values[i]; Button button = Ui.Button(names[i], delegate { Change(delegate { note.LineSpacing = value; }); }); button.Tag = "spacing-" + value; button.FontSize = 11; button.Padding = new Thickness(0, 6, 0, 6); button.Margin = new Thickness(0, 0, i == 2 ? 0 : 4, 0); spacings.Add(value, button); spacingRow.Children.Add(button); }
            dense = new CheckBox { Tag = "dense", Content = "紧凑排列", FontSize = 12, Margin = new Thickness(0), Style = (Style)Application.Current.FindResource("AppearanceToggle") }; content.Children.Add(dense);
            dense.Checked += delegate { Change(delegate { note.Dense = true; }); }; dense.Unchecked += delegate { Change(delegate { note.Dense = false; }); };
            Button reset = Ui.Button("恢复这张便签的初始外观", delegate { Change(delegate { note.Color = "cream"; note.Transparency = 0; note.TextSize = 0; note.LineSpacing = 155; note.Dense = false; }); }); reset.Tag = "reset-appearance"; reset.FontSize = 11; reset.Padding = new Thickness(0, 8, 0, 5); reset.HorizontalAlignment = HorizontalAlignment.Left; content.Children.Add(reset);
            BuildDefaults(content);
            content.Children.Add(Ui.Text("即改即存 · 点击空白处收起", 10, Ui.Muted));
            Refresh(); store.Changed += OnChanged;
        }
        void TextElementSettings() { System.Windows.Documents.TextElement.SetFontFamily(this, Ui.UiFont); System.Windows.Documents.TextElement.SetForeground(this, Ui.Ink); }
        int EffectiveSize() { return note.TextSize == 0 ? 14 : note.TextSize; }
        void Change(Action update) { if (binding || note.Deleted) return; update(); Refresh(); store.Touch(this, note); }
        void OnChanged(object source) { if (!ReferenceEquals(source, this)) Refresh(); }
        void Refresh()
        {
            binding = true;
            try
            {
                IsEnabled = !note.Deleted;
                foreach (var pair in swatches) { pair.Value.Content = pair.Key == note.Color ? "✓" : ""; pair.Value.BorderThickness = new Thickness(pair.Key == note.Color ? 2 : 0); }
                transparency.Value = note.Transparency; percent.Text = note.Transparency + "%";
                size.Text = EffectiveSize().ToString(); size.ToolTip = note.TextSize == 0 ? "默认字号" : "文字大小"; smaller.IsEnabled = EffectiveSize() > 12; larger.IsEnabled = EffectiveSize() < 24;
                foreach (var pair in spacings) { pair.Value.Background = pair.Key == note.LineSpacing ? Ui.AccentSoft : Ui.Brush("#ECEEF1"); pair.Value.Foreground = pair.Key == note.LineSpacing ? Ui.Green : Ui.Muted; }
                dense.IsChecked = note.Dense;
                RefreshColorOptions();
            }
            finally { binding = false; }
        }
        public void Dispose() { RememberColor(); store.Changed -= OnChanged; }
    }

    internal sealed class AppearancePopup : IDisposable
    {
        readonly Store store;
        readonly Popup popup;
        Window owner;
        AppearancePanel panel;
        internal bool IsOpen { get { return popup.IsOpen; } }
        internal AppearancePanel Panel { get { return panel; } }
        internal AppearancePopup(Store s)
        {
            store = s;
            popup = new Popup { AllowsTransparency = true, StaysOpen = false, Placement = PlacementMode.Bottom, PopupAnimation = PopupAnimation.Fade, HorizontalOffset = -8, VerticalOffset = 2 };
            popup.Closed += delegate { Release(); };
        }
        internal void Toggle(FrameworkElement anchor, Note note)
        {
            if (IsOpen) { Close(); return; }
            if (note == null || note.Deleted) return;
            owner = Window.GetWindow(anchor); popup.PlacementTarget = anchor;
            panel = new AppearancePanel(note, store, Close);
            panel.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
            // Cap height to the current monitor, letting small work areas scroll.
            double available = owner == null ? SystemParameters.WorkArea.Height : DesktopNative.WorkArea(owner, null).Height;
            popup.Child = new ScrollViewer { Content = panel, MaxHeight = Math.Max(120, available - 16), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            if (owner != null) { owner.Deactivated += OwnerChanged; owner.LocationChanged += OwnerChanged; owner.SizeChanged += OwnerSizeChanged; owner.Closed += OwnerChanged; }
            popup.IsOpen = true;
            if (owner == null || owner.IsHitTestVisible) panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        void OwnerChanged(object sender, EventArgs e) { Close(); }
        void OwnerSizeChanged(object sender, SizeChangedEventArgs e) { Close(); }
        internal void Close() { popup.IsOpen = false; Release(); }
        void Release()
        {
            if (owner != null) { owner.Deactivated -= OwnerChanged; owner.LocationChanged -= OwnerChanged; owner.SizeChanged -= OwnerSizeChanged; owner.Closed -= OwnerChanged; owner = null; }
            if (panel != null) { panel.Dispose(); panel = null; } popup.Child = null;
        }
        public void Dispose() { Close(); }
    }
}
