using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qingjian
{
    public sealed partial class EditorPanel
    {
        Border attachmentSection;
        WrapPanel attachmentStrip;

        void InitializeAttachments(StackPanel footerArea)
        {
            attachmentStrip = new WrapPanel { Tag = "attachment-strip" };
            attachmentSection = new Border
            {
                Tag = "attachment-section",
                BorderThickness = new Thickness(0, 1, 0, 0),
                BorderBrush = Ui.Brush("#18000000"),
                Margin = new Thickness(0, compact ? 4 : 10, 0, 0),
                Padding = new Thickness(0, compact ? 6 : 10, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = attachmentStrip
            };
            footerArea.Children.Insert(0, attachmentSection);
            PreviewKeyDown += HandleImagePasteKey;
        }

        void HandleImagePasteKey(object sender, KeyEventArgs e)
        {
            if (note == null || note.Deleted) return;
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.V)
            {
                try
                {
                    if (!Clipboard.ContainsText() && Clipboard.ContainsImage())
                    {
                        BitmapSource img = Clipboard.GetImage();
                        if (img != null)
                        {
                            PasteBitmapSource(img);
                            e.Handled = true;
                        }
                    }
                }
                catch { }
            }
        }

        internal NoteAttachment PasteBitmapSource(BitmapSource bitmap)
        {
            if (note == null || note.Deleted || bitmap == null) return null;
            using (MemoryStream ms = new MemoryStream())
            {
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                encoder.Save(ms);
                NoteAttachment saved = AttachmentStore.SaveBytes(store, note, ms.ToArray(), ".png", bitmap.PixelWidth, bitmap.PixelHeight, this);
                BuildAttachments();
                return saved;
            }
        }

        internal void InsertImageFromDialog()
        {
            if (note == null || note.Deleted) return;
            Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "插入图片到便签",
                Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                InsertImageFile(dialog.FileName);
            }
            catch (Exception ex)
            {
                FluentDialog.Notify(Window.GetWindow(this), "轻笺", "插入图片失败", ex.Message, true);
            }
        }

        internal NoteAttachment InsertImageFile(string path)
        {
            if (note == null || note.Deleted || string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            int width = 0, height = 0;
            try
            {
                BitmapImage probe = ImageViewerWindow.LoadBitmap(path);
                width = probe.PixelWidth; height = probe.PixelHeight;
            }
            catch { }
            NoteAttachment saved = AttachmentStore.SaveBytes(store, note, bytes, Path.GetExtension(path), width, height, this);
            BuildAttachments();
            return saved;
        }

        void BuildAttachments()
        {
            if (attachmentStrip == null || attachmentSection == null) return;
            attachmentStrip.Children.Clear();
            if (note == null || note.Attachments == null || note.Attachments.Count == 0)
            {
                attachmentSection.Visibility = Visibility.Collapsed;
                return;
            }
            attachmentSection.Visibility = Visibility.Visible;
            bool dark = AppearanceColors.LightText(note.Color);
            attachmentSection.BorderBrush = Ui.Brush(dark ? "#22FFFFFF" : "#18000000");
            int thumbSize = compact ? 52 : 68;
            foreach (NoteAttachment att in note.Attachments)
            {
                NoteAttachment current = att;
                string filePath = AttachmentStore.SafeFilePath(store, current);
                Grid tile = new Grid { Width = thumbSize, Height = thumbSize, Margin = new Thickness(0, 0, 8, 6), Tag = current };
                Border frame = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    BorderBrush = Ui.Brush(dark ? "#32FFFFFF" : "#22000000"),
                    Background = Ui.Brush(dark ? "#1AFFFFFF" : "#80FFFFFF"),
                    ClipToBounds = true,
                    Cursor = Cursors.Hand,
                    ToolTip = "点击查看大图" + (current.Width > 0 ? "（" + current.Width + " × " + current.Height + "）" : "")
                };
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    try
                    {
                        Image img = new Image { Source = ImageViewerWindow.LoadBitmap(filePath, thumbSize * 2), Stretch = Stretch.UniformToFill };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        frame.Child = img;
                    }
                    catch { frame.Child = Icons.Glyph("image", 20, Ui.NoteMuted(note.Color)); }
                }
                else
                {
                    frame.Child = Icons.Glyph("image", 20, Ui.NoteMuted(note.Color));
                }
                frame.MouseLeftButtonUp += delegate
                {
                    if (!string.IsNullOrEmpty(filePath))
                    {
                        Window viewer = new ImageViewerWindow(filePath, current) { Owner = Window.GetWindow(this) };
                        viewer.ShowDialog();
                    }
                };
                tile.Children.Add(frame);
                if (!note.Deleted)
                {
                    Button del = Ui.Button("×", delegate { if (AttachmentStore.Remove(store, note, current, this)) BuildAttachments(); });
                    del.Tag = "remove-attachment";
                    del.Width = 18; del.Height = 18; del.Padding = new Thickness(0); del.FontSize = 11;
                    del.Background = Ui.Brush("#B8000000"); del.Foreground = Brushes.White; Ui.SetInkRole(del, 5);
                    del.HorizontalAlignment = HorizontalAlignment.Right; del.VerticalAlignment = VerticalAlignment.Top;
                    del.Margin = new Thickness(0, 3, 3, 0); del.ToolTip = "移除图片";
                    del.Opacity = 0;
                    tile.MouseEnter += delegate { del.Opacity = 1; };
                    tile.MouseLeave += delegate { del.Opacity = 0; };
                    tile.Children.Add(del);
                }
                attachmentStrip.Children.Add(tile);
            }
        }
    }
}
