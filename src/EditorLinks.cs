using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        WrapPanel linkStrip;
        internal Action<string> OpenUrlAction { get; set; }

        void InitializeLinks(StackPanel footerArea)
        {
            linkStrip = new WrapPanel { Tag = "link-strip", Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            footerArea.Children.Insert(0, linkStrip);
            body.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (Keyboard.Modifiers != ModifierKeys.Control || note == null || note.Kind != "note") return;
                int index = body.GetCharacterIndexFromPoint(e.GetPosition(body), false);
                string url = LinkDetector.UrlAt(body.Text, index);
                if (!string.IsNullOrEmpty(url)) { OpenUrl(url); e.Handled = true; }
            };
        }

        void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            Action<string> custom = OpenUrlAction;
            if (custom != null) { custom(url); return; }
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch { }
        }

        void BuildLinks()
        {
            if (linkStrip == null) return;
            linkStrip.Children.Clear();
            if (note == null || note.Kind != "note") { linkStrip.Visibility = Visibility.Collapsed; return; }
            List<string> urls = LinkDetector.FindUrls(note.Body);
            if (urls.Count == 0) { linkStrip.Visibility = Visibility.Collapsed; return; }
            linkStrip.Visibility = Visibility.Visible;
            bool dark = AppearanceColors.LightText(note.Color);
            foreach (string url in urls.Take(3))
            {
                string target = url;
                string display = target.Length > 42 ? target.Substring(0, 39) + "…" : target;
                Button chip = Ui.Button("↗ " + display, delegate { OpenUrl(target); });
                chip.Tag = "detected-link";
                chip.FontSize = 11.5; chip.Padding = new Thickness(7, 3, 7, 3); chip.Margin = new Thickness(0, 0, 6, 4);
                chip.Background = Ui.Brush(dark ? "#1FFFFFFF" : "#120067C0");
                chip.Foreground = dark ? Brushes.White : Ui.Green;
                Ui.SetInkRole(chip, dark ? 5 : 4);
                chip.ToolTip = "点击打开链接（也可在正文中按住 Ctrl 点击）：\n" + target;
                linkStrip.Children.Add(chip);
            }
        }

        internal void CopyNoteText()
        {
            if (note == null) return;
            string text = LinkDetector.FormatNoteForCopy(note);
            try { Clipboard.SetText(text); } catch { }
        }

        internal int ClearCompletedTodos()
        {
            if (note == null || note.Deleted || note.Kind != "todo") return 0;
            List<Todo> completed = note.Todos.Where(t => t.Done).ToList();
            if (completed.Count == 0) return 0;
            foreach (Todo item in completed) Checklist.Remove(note, item);
            store.Touch(this, note);
            return completed.Count;
        }
    }
}
