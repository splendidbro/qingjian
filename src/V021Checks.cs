using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Qingjian
{
    internal static class V021Checks
    {
        static void Check(bool ok, string label, List<string> log)
        { if (!ok) throw new Exception("v0.21 UI: " + label); log.Add("PASS: " + label); }
        static T Tagged<T>(DependencyObject root, string tag) where T : FrameworkElement
        { return UiChecks.Find<T>(root).Single(x => object.Equals(x.Tag, tag)); }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static void Layout(FrameworkElement root, double w = 1120, double h = 720)
        { root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout(); }

        static BitmapSource SampleBitmap()
        {
            DrawingVisual visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Ui.Brush("#E8F2FC"), null, new Rect(0, 0, 160, 100));
                dc.DrawRoundedRectangle(Ui.Brush("#0067C0"), null, new Rect(16, 18, 128, 16), 4, 4);
                dc.DrawRoundedRectangle(Ui.Brush("#7AB4E8"), null, new Rect(16, 46, 92, 12), 4, 4);
                dc.DrawRoundedRectangle(Ui.Brush("#A8CEEE"), null, new Rect(16, 68, 110, 12), 4, 4);
            }
            RenderTargetBitmap bmp = new RenderTargetBitmap(160, 100, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual); bmp.Freeze(); return bmp;
        }

        internal static string Run(string artifacts)
        {
            List<string> log = new List<string>();
            Store store = new Store(Path.Combine(artifacts, "v021-data")); store.Load();
            Controller c = new Controller(store, new FixtureShortcutStartup());
            c.Settings.Current.AutoBackup = c.Settings.Current.ReminderSound = false;
            NoteCategory work = store.AddCategory("工作项目");
            NoteCategory life = store.AddCategory("日常记录");
            Note n1 = store.Add("note"); n1.Title = "周会讨论与实验记录"; n1.Body = "整理本周实验记录与关键图表。\n下周复核实验记录数据并输出报告。";
            store.SetNoteCategory(n1, work.Id);
            Note n2 = store.Add("todo"); n2.Title = "版本发布清单"; n2.Color = "blue";
            n2.Todos.Add(new Todo { Text = "核对深色模式与图标清晰度", DueDate = DateTime.Today });
            n2.Todos.Add(new Todo { Text = "准备发版说明文档" });
            store.SetNoteCategory(n2, work.Id);
            Note n3 = store.Add("note"); n3.Title = "周末采购备忘"; n3.Body = "咖啡豆、打印纸、中性笔。";
            store.SetNoteCategory(n3, life.Id);

            MainWindow main = c.Main = new MainWindow(c);
            FrameworkElement root = (FrameworkElement)main.Content;
            SettingsWindow settings = null;
            try
            {
                Layout(root);
                // 1. Custom categories navigation & creation inheritance
                Button workBtn = Tagged<Button>(root, "cat:" + work.Id);
                Click(workBtn); Layout(root);
                ListBox list = Tagged<ListBox>(root, "main-note-list");
                Check(list.Items.Count == 2, "Selecting a custom category filters the note list accurately", log);
                main.NewNote("note"); Layout(root);
                EditorPanel editor = UiChecks.Find<EditorPanel>(root).Single();
                Note createdInCat = editor.Current;
                Check(createdInCat.CategoryId == work.Id && list.Items.Count == 3, "Creating a note inside a custom category assigns it to that category automatically", log);
                store.Data.Notes.Remove(createdInCat); store.Touch(null, null); main.RefreshList(); Layout(root);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v021-categories-main.png"));

                // 2. Pinyin initial search, highlight runs & in-note find bar
                Click(Tagged<Button>(root, "所有便签")); Layout(root);
                TextBox search = Tagged<TextBox>(root, "main-search");
                search.Text = "syjl"; Layout(root);
                Check(list.Items.Count == 1 && ReferenceEquals(((ListBoxItem)list.Items[0]).Tag, n1), "Main search matches Chinese notes by pinyin initials", log);
                ListBoxItem hitRow = (ListBoxItem)list.Items[0];
                bool hasHighlight = UiChecks.Find<TextBlock>(hitRow).Any(tb => tb.Inlines.OfType<Run>().Any(r => r.FontWeight == FontWeights.SemiBold));
                Check(hasHighlight, "Matched search terms render highlighted inline runs in the note list", log);

                editor.OpenFindBar("syjl"); Layout(root);
                TextBlock findCount = Tagged<TextBlock>(editor, "editor-find-count");
                Check(findCount.Text == "1 / 2", "In-note find bar locates multiple pinyin-initial matches inside the note body", log);
                editor.StepFind(1); Layout(root);
                Check(findCount.Text == "2 / 2", "In-note find bar steps cleanly to the next match", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v021-search-find.png"));
                editor.CloseFindBar(); search.Clear(); Layout(root);

                // 3. Image attachment paste, thumbnail strip & removal
                main.SelectNote(n1); Layout(root);
                NoteAttachment att = editor.PasteBitmapSource(SampleBitmap()); Layout(root);
                string attPath = AttachmentStore.SafeFilePath(store, att);
                Check(att != null && File.Exists(attPath) && Tagged<Border>(editor, "attachment-section").Visibility == Visibility.Visible,
                    "Pasting a bitmap saves an image attachment and displays the thumbnail strip", log);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v021-attachments-main.png"));
                Check(AttachmentStore.Remove(store, n1, att) && !File.Exists(attPath),
                    "Removing the image attachment deletes its file from disk", log);

                // 4. Dark mode live toggle via SettingsWindow
                settings = new SettingsWindow(c);
                FrameworkElement sr = (FrameworkElement)settings.Content;
                Layout(sr, 660, 730);
                ComboBox themeBox = Tagged<ComboBox>(sr, "theme-mode");
                themeBox.SelectedIndex = 1; // dark
                UiChecks.Find<Button>(sr).Single(b => object.Equals(b.Content, "保存设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Layout(root); Layout(sr, 660, 730);
                Check(Ui.IsDark && c.Settings.Current.ThemeMode == "dark", "Saving dark theme switches application palette to dark mode immediately", log);
                Border sidebar = Tagged<Border>(root, "main-sidebar"), brand = Tagged<Border>(root, "main-caption-brand");
                Check(((SolidColorBrush)sidebar.Background).Color == ((SolidColorBrush)brand.Background).Color && ((SolidColorBrush)sidebar.Background).Color.R < 40,
                    "Dark mode updates sidebar and integrated caption bar consistently", log);
                n1.Color = "#252B32"; store.Touch(null, n1); main.SelectNote(n1); Layout(root);
                Program.Render(root, 1120, 720, Path.Combine(artifacts, "v021-main-dark.png"));
                Program.Render(sr, 660, 730, Path.Combine(artifacts, "v021-settings-dark.png"));
                using (TrayMenu darkTray = new TrayMenu(delegate { }, delegate { }))
                {
                    darkTray.ApplyScale(1);
                    using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(darkTray.Width + 20, darkTray.Height + 20))
                    {
                        using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            g.Clear(System.Drawing.Color.FromArgb(24, 26, 30));
                            darkTray.DrawToBitmap(bmp, new System.Drawing.Rectangle(10, 10, darkTray.Width, darkTray.Height));
                        }
                        bmp.Save(Path.Combine(artifacts, "v021-tray-dark.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return string.Join("\r\n", log);
            }
            finally
            {
                Ui.ApplyTheme(false);
                c.Exiting = true;
                if (settings != null) settings.Close();
                main.Close();
                c.Dispose();
            }
        }
    }
}
