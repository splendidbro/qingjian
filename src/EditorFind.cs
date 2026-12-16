using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        Border findBar;
        TextBox findInput;
        TextBlock findCount;
        readonly List<Tuple<TextBox, int, int>> findMatches = new List<Tuple<TextBox, int, int>>();
        int findIndex = -1;

        void InitializeFindBar()
        {
            if (compact) return;
            findBar = new Border
            {
                Tag = "editor-find-bar",
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 4, 4, 4),
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed
            };
            findBar.SetResourceReference(Border.BackgroundProperty, "AppInputBg");
            findBar.SetResourceReference(Border.BorderBrushProperty, "AppControlBorder");
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            findInput = new TextBox { Tag = "editor-find-input", FontSize = 12, Padding = new Thickness(4, 2, 4, 2), MinHeight = 24, ToolTip = "在当前便签中查找（支持拼音首字母，Enter 下一个，Esc 关闭）" };
            findInput.SetResourceReference(Control.ForegroundProperty, "AppInk");
            findInput.SetResourceReference(TextBox.CaretBrushProperty, "AppInk");
            row.Children.Add(findInput);
            TextBlock hint = Ui.Text("在当前便签中查找…", 11.5, Ui.Muted); hint.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
            hint.Margin = new Thickness(6, 0, 6, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false;
            row.Children.Add(hint);
            findInput.TextChanged += delegate { hint.Visibility = findInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; RefreshFindMatches(true); };
            findInput.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { StepFind(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); e.Handled = true; }
                else if (e.Key == Key.Escape) { CloseFindBar(); e.Handled = true; }
            };
            findCount = Ui.Text("", 11, Ui.Muted); findCount.Tag = "editor-find-count"; findCount.SetResourceReference(TextBlock.ForegroundProperty, "AppMuted");
            findCount.VerticalAlignment = VerticalAlignment.Center; findCount.Margin = new Thickness(6, 0, 6, 0);
            Grid.SetColumn(findCount, 1); row.Children.Add(findCount);
            Button prev = Ui.Button("↑", delegate { StepFind(-1); }); prev.Tag = "editor-find-prev"; prev.Padding = new Thickness(6, 2, 6, 2); prev.ToolTip = "上一个匹配";
            Grid.SetColumn(prev, 2); row.Children.Add(prev);
            Button next = Ui.Button("↓", delegate { StepFind(1); }); next.Tag = "editor-find-next"; next.Padding = new Thickness(6, 2, 6, 2); next.ToolTip = "下一个匹配";
            Grid.SetColumn(next, 3); row.Children.Add(next);
            Button close = Ui.Button("×", CloseFindBar); close.Tag = "editor-find-close"; close.Padding = new Thickness(6, 2, 6, 2); close.ToolTip = "关闭查找（Esc）";
            Grid.SetColumn(close, 4); row.Children.Add(close);
            findBar.Child = row;
            toolbar.Children.Add(findBar);
        }

        public void OpenFindBar(string seed = null)
        {
            if (compact || findBar == null || note == null) return;
            findBar.Visibility = Visibility.Visible;
            if (!string.IsNullOrEmpty(seed)) findInput.Text = seed;
            RefreshFindMatches(true);
            findInput.Focus(); findInput.SelectAll();
        }

        public void CloseFindBar()
        {
            if (findBar == null) return;
            findBar.Visibility = Visibility.Collapsed;
            findMatches.Clear(); findIndex = -1;
            if (findCount != null) findCount.Text = "";
        }

        internal int RefreshFindMatches(bool jumpFirst)
        {
            findMatches.Clear(); findIndex = -1;
            if (note == null || findInput == null) { if (findCount != null) findCount.Text = ""; return 0; }
            string q = findInput.Text.Trim();
            if (q.Length == 0) { findCount.Text = ""; return 0; }
            if (note.Kind == "note")
            {
                foreach (Tuple<int, int> span in PinyinSearch.FindAllMatches(body.Text, q))
                    findMatches.Add(Tuple.Create(body, span.Item1, span.Item2));
            }
            else
            {
                foreach (Todo item in note.Todos)
                {
                    TodoRow view;
                    if (!rowViews.TryGetValue(item, out view)) continue;
                    foreach (Tuple<int, int> span in PinyinSearch.FindAllMatches(view.Text.Text, q))
                        findMatches.Add(Tuple.Create(view.Text, span.Item1, span.Item2));
                }
            }
            if (findMatches.Count == 0) { findCount.Text = "0 / 0"; return 0; }
            if (jumpFirst) { findIndex = 0; HighlightCurrentFind(false); }
            else findCount.Text = "0 / " + findMatches.Count;
            return findMatches.Count;
        }

        internal void StepFind(int delta)
        {
            if (findMatches.Count == 0) { RefreshFindMatches(true); return; }
            findIndex = (findIndex + delta + findMatches.Count) % findMatches.Count;
            HighlightCurrentFind(true);
        }

        void HighlightCurrentFind(bool focusEditor)
        {
            if (findIndex < 0 || findIndex >= findMatches.Count) return;
            Tuple<TextBox, int, int> match = findMatches[findIndex];
            findCount.Text = (findIndex + 1) + " / " + findMatches.Count;
            TextBox target = match.Item1;
            if (note.Kind == "todo")
            {
                Todo ownerTodo = rowViews.Where(kv => kv.Value.Text == target).Select(kv => kv.Key).FirstOrDefault();
                if (ownerTodo != null && ownerTodo.Done && !note.CompletedExpanded) { note.CompletedExpanded = true; BuildTodos(); }
            }
            target.BringIntoView();
            target.Select(match.Item2, match.Item3);
            if (focusEditor) target.Focus();
        }
    }
}
