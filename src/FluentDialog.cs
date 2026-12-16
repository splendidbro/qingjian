using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Qingjian
{
    internal sealed class FluentDialog : Window
    {
        readonly Button primaryBtn;
        readonly Button secondaryBtn;

        internal FluentDialog(string title, string headingText, string detailText, string iconKey, string confirmLabel, string cancelLabel, bool danger, double width = 400)
        {
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = title ?? "轻笺";
            Width = width;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            DialogUi.Install(this);

            Grid root = new Grid { Tag = "fluent-dialog-body" };
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid body = new Grid { Margin = new Thickness(22, 16, 22, 18) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition());

            Brush badgeBg = danger ? Ui.Brush(Ui.IsDark ? "#3F2425" : "#FCECEB") : Ui.AccentSoft;
            Brush iconBrush = danger ? Ui.Danger : Ui.Green;
            Border badge = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = badgeBg,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 14, 0),
                Child = Icons.Glyph(iconKey ?? (danger ? "trash" : "info"), 17, iconBrush)
            };
            body.Children.Add(badge);

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(textCol, 1);
            if (!string.IsNullOrEmpty(headingText))
            {
                TextBlock heading = Ui.Text(headingText, 15, Ui.Ink);
                heading.Tag = "fluent-dialog-heading";
                heading.FontFamily = Ui.DisplayFont;
                heading.FontWeight = FontWeights.SemiBold;
                heading.LineHeight = 22;
                textCol.Children.Add(heading);
            }
            if (!string.IsNullOrEmpty(detailText))
            {
                TextBlock detail = Ui.Text(detailText, 12.5, Ui.Muted);
                detail.Tag = "fluent-dialog-detail";
                detail.LineHeight = 20;
                detail.Margin = new Thickness(0, string.IsNullOrEmpty(headingText) ? 0 : 6, 0, 0);
                if (detailText.Length > 260)
                {
                    ScrollViewer scroller = new ScrollViewer
                    {
                        Content = detail,
                        MaxHeight = 320,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                        Margin = new Thickness(0, string.IsNullOrEmpty(headingText) ? 0 : 6, 0, 0)
                    };
                    detail.Margin = new Thickness(0);
                    textCol.Children.Add(scroller);
                }
                else textCol.Children.Add(detail);
            }
            body.Children.Add(textCol);
            root.Children.Add(body);

            Border footer = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 12, 22, 14)
            };
            footer.SetResourceReference(Border.BackgroundProperty, "AppSidebar");
            footer.SetResourceReference(Border.BorderBrushProperty, "AppBorder");
            Grid.SetRow(footer, 1);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            if (!string.IsNullOrEmpty(cancelLabel))
            {
                secondaryBtn = Ui.Button(cancelLabel, delegate { DialogResult = false; });
                secondaryBtn.Tag = "fluent-dialog-cancel";
                secondaryBtn.MinWidth = 76;
                secondaryBtn.Padding = new Thickness(14, 6, 14, 6);
                secondaryBtn.BorderThickness = new Thickness(1);
                secondaryBtn.SetResourceReference(Control.BackgroundProperty, "AppCard");
                secondaryBtn.SetResourceReference(Control.BorderBrushProperty, "AppControlBorder");
                secondaryBtn.SetResourceReference(Control.ForegroundProperty, "AppInk");
                secondaryBtn.Margin = new Thickness(0, 0, 8, 0);
                actions.Children.Add(secondaryBtn);
            }

            primaryBtn = Ui.Button(confirmLabel ?? "确定", delegate { DialogResult = true; }, !danger);
            primaryBtn.Tag = "fluent-dialog-confirm";
            primaryBtn.MinWidth = 84;
            primaryBtn.Padding = new Thickness(15, 6, 15, 6);
            primaryBtn.FontWeight = FontWeights.SemiBold;
            if (danger)
            {
                primaryBtn.Background = Ui.Brush(Ui.IsDark ? "#D94B43" : "#C42B1C");
                primaryBtn.Foreground = Brushes.White;
            }
            actions.Children.Add(primaryBtn);
            footer.Child = actions;
            root.Children.Add(footer);

            Content = WindowFrame.Wrap(this, root, false, "关闭");

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
                else if (e.Key == Key.Enter && !danger) { DialogResult = true; e.Handled = true; }
            };
            Loaded += delegate
            {
                if (danger && secondaryBtn != null) secondaryBtn.Focus();
                else primaryBtn.Focus();
            };
        }

        static void AttachOwner(Window dialog, Window owner)
        {
            if (owner != null && owner.IsVisible)
            {
                dialog.Owner = owner;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        internal static bool Confirm(Window owner, string title, string heading, string detail, string confirmLabel, bool danger = false, string cancelLabel = "取消", string iconKey = null)
        {
            FluentDialog dialog = new FluentDialog(title, heading, detail, iconKey ?? (danger ? "trash" : "info"), confirmLabel, cancelLabel, danger);
            AttachOwner(dialog, owner);
            return dialog.ShowDialog() == true;
        }

        internal static void Notify(Window owner, string title, string heading, string detail = null, bool error = false, double width = 400)
        {
            FluentDialog dialog = new FluentDialog(title, heading, detail, error ? "alert" : "info", "知道了", null, error, width);
            AttachOwner(dialog, owner);
            dialog.ShowDialog();
        }
    }
}
