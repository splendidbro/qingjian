using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        readonly HashSet<TextBox> composing = new HashSet<TextBox>();
        ContextMenu pasteMenu;
        void ConfigureInput(TextBox text, Todo item)
        {
            TextCompositionManager.AddPreviewTextInputStartHandler(text, delegate { composing.Add(text); });
            TextCompositionManager.AddPreviewTextInputHandler(text, delegate { composing.Remove(text); });
            text.LostKeyboardFocus += delegate { composing.Remove(text); };
            text.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) composing.Remove(text);
                if (e.Key != Key.Enter || (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return;
                if (HandleEnter(text, item, (Keyboard.Modifiers & ModifierKeys.Shift) != 0, composing.Contains(text))) e.Handled = true;
            };
            DataObject.AddPastingHandler(text, delegate(object sender, DataObjectPastingEventArgs e)
            {
                if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText)) return;
                string value = e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if (value == null) return;
                if (Checklist.PasteLines(value).Length < 2 && text.Text.Length - text.SelectionLength + value.Length <= text.MaxLength) return;
                e.CancelCommand(); ContextMenu menu = CreatePasteMenu(text, item, value); menu.IsOpen = true;
            });
        }
        internal bool HandleEnter(TextBox text, Todo item, bool shift, bool ime)
        {
            if (ime || note == null || note.Deleted || item != null && !Checklist.CanEdit(note, item)) return false;
            if (shift)
            {
                if (text.Text.Length - text.SelectionLength + Environment.NewLine.Length <= text.MaxLength) text.SelectedText = Environment.NewLine;
                text.CaretIndex = text.SelectionStart + text.SelectionLength; text.SelectionLength = 0; return true;
            }
            if (item == null) { AddTodo(); return true; }
            if (string.IsNullOrWhiteSpace(item.Text)) { add.Focus(); return true; }
            Todo[] added = Checklist.InsertItems(note, item, new[] { "" });
            if (added.Length > 0) { store.Touch(this, note); FocusItem(added[0]); } return true;
        }
        void FocusItem(Todo item)
        { TodoRow row; if (rowViews.TryGetValue(item, out row)) { row.Text.Focus(); row.Text.CaretIndex = row.Text.Text.Length; row.Text.BringIntoView(); } }
        internal ContextMenu CreatePasteMenu(TextBox text, Todo item, string value)
        {
            ClosePasteMenu(); Note owner = note; string original = text.Text; int start = text.SelectionStart, length = text.SelectionLength;
            string[] lines = Checklist.PasteLines(value);
            ContextMenu menu = pasteMenu = new ContextMenu { PlacementTarget = text, Placement = PlacementMode.Bottom };
            menu.Items.Add(new MenuItem { Header = "粘贴 " + lines.Length + " 行内容", IsEnabled = false }); menu.Items.Add(new Separator());
            bool canSplit = owner != null && !owner.Deleted && lines.Length > 0 && owner.Todos.Count + lines.Length <= 10000 && lines.All(x => x.Length <= 2000);
            MenuItem split = new MenuItem { Header = canSplit ? "拆成 " + lines.Length + " 条待办" : "无法拆分：超过条数或单项字数上限", Tag = "paste-split", IsEnabled = canSplit };
            split.Click += delegate
            {
                if (note != owner || text.Text != original) return;
                Todo[] added = Checklist.InsertItems(owner, item, lines); if (added.Length == 0) return;
                store.Touch(this, owner); FocusItem(added[0]);
            }; menu.Items.Add(split);
            bool canKeep = original.Length - length + value.Length <= 2000;
            MenuItem keep = new MenuItem { Header = canKeep ? "保留为一条多行内容" : "单条超过 2000 字，请选择拆分", Tag = "paste-keep", IsEnabled = canKeep };
            keep.Click += delegate
            {
                if (note != owner || owner == null || owner.Deleted || text.Text != original || item != null && !Checklist.CanEdit(owner, item)) return;
                text.Select(start, length); text.SelectedText = value; text.CaretIndex = start + value.Length; text.Focus();
            }; menu.Items.Add(keep);
            menu.Opened += delegate { StickyWindow window = Window.GetWindow(this) as StickyWindow; if (window != null) window.HoldForMenu(true); };
            menu.Closed += delegate { StickyWindow window = Window.GetWindow(this) as StickyWindow; if (window != null) window.HoldForMenu(false); if (pasteMenu == menu) pasteMenu = null; };
            return menu;
        }
        void ClosePasteMenu() { if (pasteMenu != null) { pasteMenu.IsOpen = false; pasteMenu = null; } }
    }
}
