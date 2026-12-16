using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class ShortcutSettingsPanel : StackPanel, IDisposable
    {
        readonly Controller controller;
        readonly CheckBox enabled, manual;
        readonly TextBox[] fields = new TextBox[3];
        readonly TextBlock status, feedback;
        Action<ShortcutChord> capture;
        TextBox recording;
        internal ShortcutSettingsPanel(Controller c)
        {
            controller = c; AppSettings settings = c.Settings.Current;
            enabled = new CheckBox { Tag = "hotkeys-enabled", Content = "启用全局快捷键", IsChecked = settings.HotkeysEnabled, Margin = new Thickness(0, 5, 0, 7), Style = (Style)Application.Current.FindResource("AppearanceToggle") }; Children.Add(enabled);
            Children.Add(Ui.Text("在其他程序中也可使用。点击输入框后直接按组合键，Backspace 清除单项。", 11, Ui.Muted));
            string[] names = { "新建桌面便签", "新建桌面待办", "隐藏／恢复桌面便签" }, tags = { "shortcut-note", "shortcut-todo", "shortcut-toggle" }, values = { settings.NoteShortcut, settings.TodoShortcut, settings.ToggleShortcut };
            for (int i = 0; i < 3; i++)
            {
                Grid row = new Grid { Margin = new Thickness(0, 7, 0, 0) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(158) }); row.ColumnDefinitions.Add(new ColumnDefinition()); Children.Add(row);
                TextBlock label = Ui.Text(names[i], 12, Ui.Ink); label.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(label);
                TextBox field = fields[i] = new TextBox { Tag = tags[i], Text = values[i], IsReadOnly = true, IsUndoEnabled = false, MinHeight = 30, Background = Brushes.White, BorderBrush = Ui.ControlBorder, BorderThickness = new Thickness(1), FontFamily = Ui.MonoFont, FontSize = 12, Padding = new Thickness(8, 4, 8, 4), ToolTip = "点击后按组合键；Backspace 清除，Esc 撤回此次输入" }; Grid.SetColumn(field, 1); row.Children.Add(field);
                System.Windows.Automation.AutomationProperties.SetName(field, names[i] + "快捷键");
                string original = field.Text;
                field.GotKeyboardFocus += delegate { original = field.Text; recording = field; field.SelectAll(); capture = chord => { field.Text = chord.Text; field.SelectAll(); Hint("已记录组合键，点击保存设置后生效。"); }; if (controller.Shortcuts != null) controller.Shortcuts.Capture = capture; };
                field.LostKeyboardFocus += delegate { if (recording == field) ClearCapture(); };
                field.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
                {
                    Key key = e.Key == Key.System ? e.SystemKey : e.Key;
                    if (key == Key.Tab || key == Key.ImeProcessed) return;
                    if (key == Key.Escape) { e.Handled = true; field.Text = original; field.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); return; }
                    if (manual.IsChecked == true) return;
                    e.Handled = true; if (e.IsRepeat) return;
                    if ((key == Key.Back || key == Key.Delete) && Keyboard.Modifiers == ModifierKeys.None) { field.Clear(); Hint("该项将停用，点击保存设置后生效。"); return; }
                    if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin) return;
                    Record(field, key, Keyboard.Modifiers);
                };
            }
            manual = new CheckBox { Tag = "shortcut-manual", Content = "手动填写组合键", FontSize = 11, Margin = new Thickness(0, 9, 0, 0), ToolTip = "组合键被其他软件截获时，可直接输入如 Ctrl+Alt+Shift+N，再保存检查是否可用。" }; Children.Add(manual);
            manual.Checked += delegate { foreach (TextBox field in fields) field.IsReadOnly = false; Hint("可直接输入或粘贴组合键，如 Ctrl+Alt+Shift+N；保存时检查冲突。"); };
            manual.Unchecked += delegate { foreach (TextBox field in fields) field.IsReadOnly = true; Hint("点击输入框后直接按组合键，Backspace 清除单项。"); };
            feedback = Ui.Text("使用 Ctrl、Alt、Shift 中至少两个，加字母、数字或 F1–F11。", 11, Ui.Muted); feedback.Tag = "shortcut-feedback"; feedback.Margin = new Thickness(0, 8, 0, 4); Children.Add(feedback);
            Button reset = Ui.Button("恢复快捷键默认值", delegate { fields[0].Text = "Ctrl+Alt+Shift+N"; fields[1].Text = "Ctrl+Alt+Shift+T"; fields[2].Text = "Ctrl+Alt+Shift+H"; enabled.IsChecked = true; Hint("已填入默认组合键，点击保存设置后生效。"); }); reset.Tag = "shortcut-reset"; reset.FontSize = 11; reset.Padding = new Thickness(0, 5, 0, 5); reset.HorizontalAlignment = HorizontalAlignment.Left; Children.Add(reset);
            status = Ui.Text("", 11, Ui.Muted); status.Tag = "shortcut-status"; status.Margin = new Thickness(0, 5, 0, 4); Children.Add(status);
            enabled.Checked += delegate { UpdateEnabled(); }; enabled.Unchecked += delegate { UpdateEnabled(); };
            controller.ShortcutStatusChanged += RefreshStatus; UpdateEnabled(); RefreshStatus();
        }
        internal void Record(TextBox field, Key key, ModifierKeys modifiers)
        {
            try
            {
                uint vk = (uint)KeyInterop.VirtualKeyFromKey(key); string main = vk >= 0x30 && vk <= 0x39 || vk >= 0x41 && vk <= 0x5A ? ((char)vk).ToString() : vk >= 0x70 && vk <= 0x7A ? "F" + (vk - 0x70 + 1) : "unsupported";
                string input = ((modifiers & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((modifiers & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((modifiers & ModifierKeys.Shift) != 0 ? "Shift+" : "") + ((modifiers & ModifierKeys.Windows) != 0 ? "Win+" : "") + main;
                field.Text = ShortcutChord.Parse(input).Text; feedback.Text = "已记录组合键，点击保存设置后生效。"; feedback.Foreground = Ui.Muted;
            }
            catch (ArgumentException ex) { feedback.Text = ex.Message; feedback.Foreground = Ui.Danger; }
        }
        void Hint(string text) { feedback.Text = text; feedback.Foreground = Ui.Muted; }
        internal void Saved() { Hint("快捷键设置已保存。"); }
        void UpdateEnabled() { foreach (TextBox field in fields) field.IsEnabled = enabled.IsChecked == true; manual.IsEnabled = enabled.IsChecked == true; }
        void RefreshStatus() { status.Text = controller.ShortcutStatus ?? "组合键将在正常启动轻笺时注册。"; status.Foreground = controller.ShortcutError ? Ui.Danger : Ui.Green; }
        void ClearCapture() { if (controller.Shortcuts != null && controller.Shortcuts.Capture == capture) controller.Shortcuts.Capture = null; recording = null; capture = null; }
        internal void ApplyTo(AppSettings settings) { settings.HotkeysEnabled = enabled.IsChecked == true; settings.NoteShortcut = fields[0].Text; settings.TodoShortcut = fields[1].Text; settings.ToggleShortcut = fields[2].Text; }
        public void Dispose() { ClearCapture(); controller.ShortcutStatusChanged -= RefreshStatus; }
    }
}
