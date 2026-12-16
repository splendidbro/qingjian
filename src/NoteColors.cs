using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Qingjian
{
    public static partial class Ui
    {
        static readonly DependencyProperty InkRoleProperty = DependencyProperty.RegisterAttached("InkRole", typeof(int), typeof(Ui), new PropertyMetadata(0));
        internal static void SetInkRole(DependencyObject element, int role) { element.SetValue(InkRoleProperty, role); }
        static bool Custom(string color) { string hex; return AppearanceColors.TryHex(color, out hex); }
        public static Brush NoteInk(string color)
        { return !Custom(color) ? Ui.PaperInk : AppearanceColors.LightText(color) ? Brushes.White : Brushes.Black; }
        public static Brush NoteMuted(string color)
        { return !Custom(color) ? Ui.PaperMuted : AppearanceColors.LightText(color) ? Brush("#D4DAE2") : Brush("#4A5158"); }
        public static Brush NoteWarning(string color)
        { return AppearanceColors.LightText(color) ? Brush("#FFD2BE") : Brush("#C42B1C"); }
        static bool Same(Brush a, Brush b)
        { return a is SolidColorBrush && b is SolidColorBrush && ((SolidColorBrush)a).Color == ((SolidColorBrush)b).Color; }
        // Walk logical content only: popup menus keep their own light surface and colors.
        internal static void TintNote(DependencyObject root, Note note)
        {
            if (note == null) return;
            Control control = root as Control; TextBlock text = root as TextBlock;
            FrameworkElement fe = root as FrameworkElement;
            if (fe != null && (object.Equals(fe.Tag, "editor-find-bar") || object.Equals(fe.Tag, "attachment-section") || object.Equals(fe.Tag, "link-strip"))) return;
            bool skip = control != null && object.Equals(control.Tag, "undo-delete");
            if ((control != null || text != null) && !skip)
            {
                Brush original = control != null ? control.Foreground : text.Foreground;
                int role = (int)root.GetValue(InkRoleProperty);
                if (role == 0) { role = Same(original, Muted) ? 2 : Same(original, Green) ? 4 : 1; SetInkRole(root, role); }
                Brush ink = role == 5 ? Brushes.White : role == 3 ? NoteWarning(note.Color) : role == 2 ? NoteMuted(note.Color) : role == 4 && !Custom(note.Color) ? Green : NoteInk(note.Color);
                if (control != null) control.Foreground = ink; else text.Foreground = ink;
                TextBox box = root as TextBox; if (box != null) box.CaretBrush = NoteInk(note.Color);
            }
            foreach (object child in LogicalTreeHelper.GetChildren(root)) { DependencyObject node = child as DependencyObject; if (node != null && !(node is ContextMenu)) TintNote(node, note); }
        }
    }
}
