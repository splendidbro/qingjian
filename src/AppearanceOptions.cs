using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Qingjian
{
    internal sealed partial class AppearancePanel
    {
        TextBox colorHex;
        TextBlock colorError, defaultStatus, operationStatus, recentHeading;
        Border colorPreview;
        StackPanel recentColors, batchConfirm;
        Slider[] rgb;
        TextBlock[] rgbValues;
        Button batchApply;
        DispatcherTimer rememberTimer;
        bool editingHex, pendingColor;
        void BuildThemes(StackPanel content)
        {
            UniformGrid themes = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 12) }; content.Children.Add(themes);
            string[] keys = { "paper", "green", "gray", "dark" }, names = { "纸张黄", "清新绿", "灰白", "深色" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i]; NoteAppearance style = NoteAppearance.Theme(key);
                Button theme = Ui.Button(names[i], delegate { Change(delegate { style.Apply(note); }); QueueColor(); });
                theme.Tag = "theme-" + key; theme.Background = Ui.Paper(style.Color); theme.Foreground = Ui.NoteInk(style.Color);
                theme.FontSize = 11; theme.Padding = new Thickness(0, 9, 0, 9); theme.Margin = new Thickness(0, 0, i == 3 ? 0 : 4, 0);
                theme.ToolTip = "同时应用颜色、透明度和排版"; themes.Children.Add(theme);
            }
        }
        void BuildCustomColors(StackPanel content)
        {
            rememberTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            rememberTimer.Tick += delegate { RememberColor(); };
            DockPanel colorRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) }; content.Children.Add(colorRow);
            colorPreview = new Border { Width = 25, Height = 25, CornerRadius = new CornerRadius(6), BorderBrush = Ui.Brush("#22000000"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0) };
            DockPanel.SetDock(colorPreview, Dock.Left); colorRow.Children.Add(colorPreview);
            colorHex = new TextBox { Tag = "custom-hex", Width = 95, MaxLength = 7, Padding = new Thickness(7, 4, 7, 4), FontFamily = Ui.MonoFont, FontSize = 12, Background = Ui.Brush("#F3F5F8"), ToolTip = "输入 6 位十六进制色号，例如 #666A6D" };
            DockPanel.SetDock(colorHex, Dock.Right); colorRow.Children.Add(colorHex);
            TextBlock label = Ui.Text("自定义颜色", 12, Ui.Ink); label.VerticalAlignment = VerticalAlignment.Center; colorRow.Children.Add(label);
            colorError = Ui.Text("", 10, Ui.Danger); colorError.Tag = "color-error"; colorError.Visibility = Visibility.Collapsed; content.Children.Add(colorError);
            colorHex.TextChanged += delegate
            {
                if (binding) return; string hex;
                if (!AppearanceColors.TryHex(colorHex.Text, out hex)) { colorError.Text = "请填写完整的 6 位色号，原颜色保持不变"; colorError.Visibility = Visibility.Visible; return; }
                editingHex = true; try { Change(delegate { note.Color = hex; }); } finally { editingHex = false; } QueueColor();
            };
            colorHex.LostKeyboardFocus += delegate { RememberColor(); };
            colorHex.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { RememberColor(); e.Handled = true; } };
            Expander picker = new Expander { Header = "展开调色板", Tag = "color-picker", FontSize = 11, Foreground = Ui.Green, Margin = new Thickness(0, 2, 0, 7) }; content.Children.Add(picker);
            StackPanel channels = new StackPanel { Margin = new Thickness(0, 6, 0, 3) }; picker.Content = channels;
            rgb = new Slider[3]; rgbValues = new TextBlock[3]; string[] channelNames = { "红 R", "绿 G", "蓝 B" };
            for (int i = 0; i < 3; i++)
            {
                DockPanel row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) }; channels.Children.Add(row);
                TextBlock channel = Ui.Text(channelNames[i], 11, Ui.Muted); channel.Width = 35; channel.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(channel, Dock.Left); row.Children.Add(channel);
                rgbValues[i] = Ui.Text("", 11, Ui.Ink); rgbValues[i].Width = 29; rgbValues[i].TextAlignment = TextAlignment.Right; rgbValues[i].VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(rgbValues[i], Dock.Right); row.Children.Add(rgbValues[i]);
                rgb[i] = new Slider { Tag = "rgb-" + i, Minimum = 0, Maximum = 255, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, SmallChange = 1, LargeChange = 10, Style = (Style)Application.Current.FindResource("AppearanceSlider") }; row.Children.Add(rgb[i]);
                System.Windows.Automation.AutomationProperties.SetName(rgb[i], channelNames[i]);
                rgb[i].ValueChanged += delegate { if (binding) return; string hex = string.Format("#{0:X2}{1:X2}{2:X2}", (int)Math.Round(rgb[0].Value), (int)Math.Round(rgb[1].Value), (int)Math.Round(rgb[2].Value)); Change(delegate { note.Color = hex; }); QueueColor(); };
            }
            recentHeading = Ui.Text("最近使用", 10, Ui.Muted); content.Children.Add(recentHeading);
            recentColors = new StackPanel { Tag = "recent-colors", Orientation = Orientation.Horizontal, Margin = new Thickness(-2, 0, 0, 9) }; content.Children.Add(recentColors);
        }
        void QueueColor()
        { if (note.Deleted) return; pendingColor = true; rememberTimer.Stop(); rememberTimer.Start(); }
        void RememberColor()
        {
            if (rememberTimer != null) rememberTimer.Stop(); if (!pendingColor || note.Deleted) return; pendingColor = false;
            string hex; if (!AppearanceColors.TryHex(note.Color, out hex)) return;
            AppearanceColors.Remember(store.Data, hex); store.Touch(this, null); RefreshRecent();
        }
        void RefreshRecent()
        {
            recentColors.Children.Clear();
            foreach (string entry in store.Data.RecentColors ?? Enumerable.Empty<string>())
            {
                string color = entry; Button swatch = Ui.Button("", delegate { Change(delegate { note.Color = color; }); QueueColor(); });
                swatch.Tag = "recent-" + color; swatch.ToolTip = "最近使用 " + color; swatch.Style = (Style)Application.Current.FindResource("AppearanceSwatch");
                swatch.Width = swatch.Height = 28; swatch.Background = Ui.Paper(color); recentColors.Children.Add(swatch);
            }
            recentHeading.Visibility = recentColors.Visibility = recentColors.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        void BuildDefaults(StackPanel content)
        {
            Border line = Ui.Line(); line.Margin = new Thickness(0, 7, 0, 9); content.Children.Add(line);
            Button save = Ui.Button("设为新便签默认样式", delegate { if (note.Deleted) return; store.SetDefaultAppearance(note); operationStatus.Text = "以后新建的文字便签和清单将沿用此样式"; });
            save.Tag = "set-default-appearance"; save.Padding = new Thickness(0, 6, 0, 6); save.HorizontalContentAlignment = HorizontalAlignment.Left; content.Children.Add(save);
            DockPanel statusRow = new DockPanel(); content.Children.Add(statusRow);
            Button clear = Ui.Button("清除", delegate { if (note.Deleted) return; store.Data.DefaultAppearance = null; store.Touch(this, null); operationStatus.Text = "新建便签恢复初始样式，已有便签保持原样"; });
            clear.Tag = "clear-default-appearance"; clear.ToolTip = "清除自定义默认样式"; clear.FontSize = 10; clear.Padding = new Thickness(5, 2, 0, 2); DockPanel.SetDock(clear, Dock.Right); statusRow.Children.Add(clear);
            defaultStatus = Ui.Text("", 10, Ui.Muted); defaultStatus.VerticalAlignment = VerticalAlignment.Center; statusRow.Children.Add(defaultStatus);
            Button all = Ui.Button("应用到全部已有便签…", delegate { if (note.Deleted) return; batchApply.Content = "确认应用到 " + store.Data.Notes.Count(x => !x.Deleted) + " 张"; batchConfirm.Visibility = Visibility.Visible; });
            all.Tag = "apply-all-appearance"; all.Padding = new Thickness(0, 8, 0, 5); all.HorizontalContentAlignment = HorizontalAlignment.Left; content.Children.Add(all);
            batchConfirm = new StackPanel { Visibility = Visibility.Collapsed }; content.Children.Add(batchConfirm);
            batchConfirm.Children.Add(Ui.Text("仅改外观；内容、提醒及回收站保持原样", 10, Ui.Muted));
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal }; batchConfirm.Children.Add(buttons);
            batchApply = Ui.Button("确认应用", delegate { if (note.Deleted) return; int count = store.ApplyAppearanceToAll(note); batchConfirm.Visibility = Visibility.Collapsed; operationStatus.Text = "已将当前样式应用到 " + count + " 张便签"; }, true);
            batchApply.Tag = "confirm-all-appearance"; batchApply.FontSize = 11; batchApply.Padding = new Thickness(8, 6, 8, 6); buttons.Children.Add(batchApply);
            Button cancel = Ui.Button("暂不", delegate { batchConfirm.Visibility = Visibility.Collapsed; }); cancel.Tag = "cancel-all-appearance"; cancel.FontSize = 11; cancel.Padding = new Thickness(12, 6, 6, 6); buttons.Children.Add(cancel);
            operationStatus = Ui.Text("", 10, Ui.Green); operationStatus.Margin = new Thickness(0, 2, 0, 5); content.Children.Add(operationStatus);
        }
        void RefreshColorOptions()
        {
            string hex = AppearanceColors.Hex(note.Color); Color value = ((SolidColorBrush)Ui.Paper(note.Color)).Color;
            if (!editingHex) colorHex.Text = hex; colorError.Visibility = Visibility.Collapsed; colorPreview.Background = Ui.Paper(note.Color);
            int[] channels = { value.R, value.G, value.B }; for (int i = 0; i < 3; i++) { rgb[i].Value = channels[i]; rgbValues[i].Text = channels[i].ToString(); }
            RefreshRecent(); defaultStatus.Text = store.Data.DefaultAppearance == null ? "当前：使用初始样式" : "当前：已设置自定义默认样式";
        }
    }
}
