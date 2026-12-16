using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Qingjian
{
    internal sealed class CategoryDialog : Window
    {
        readonly TextBox input;
        readonly TextBlock error;
        readonly Func<string, string> validate;
        public string EnteredName { get; private set; }
        internal CategoryDialog(string headingText, string initial, Func<string, string> validateName)
        {
            validate = validateName;
            Style = (Style)Application.Current.FindResource(typeof(Window));
            Title = "轻笺 · " + headingText; Width = 380; Height = 216; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            DialogUi.Install(this);
            Grid root = new Grid { Margin = new Thickness(20, 14, 20, 16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock heading = Ui.Text(headingText, 16, Ui.Ink); heading.SetResourceReference(TextBlock.ForegroundProperty, "AppInk");
            heading.FontFamily = Ui.DisplayFont; heading.FontWeight = FontWeights.SemiBold; heading.Margin = new Thickness(0, 0, 0, 10);
            root.Children.Add(heading);
            input = new TextBox { Tag = "category-name-input", Text = initial ?? "", MaxLength = 40, MinHeight = 32, BorderThickness = new Thickness(1), Padding = new Thickness(9, 5, 9, 5) };
            input.SetResourceReference(Control.BackgroundProperty, "AppInputBg"); input.SetResourceReference(Control.BorderBrushProperty, "AppControlBorder");
            Grid.SetRow(input, 1); root.Children.Add(input);
            error = Ui.Text("", 11.5, Ui.Danger); error.Tag = "category-name-error"; error.Margin = new Thickness(0, 6, 0, 0);
            Grid.SetRow(error, 2); root.Children.Add(error);
            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            actions.Children.Add(Ui.Button("取消", delegate { DialogResult = false; }));
            Button ok = Ui.Button("确定", Submit, true); ok.Tag = "category-name-ok"; ok.Margin = new Thickness(6, 0, 0, 0); actions.Children.Add(ok);
            Grid.SetRow(actions, 4); root.Children.Add(actions);
            Content = WindowFrame.Wrap(this, root, false, "关闭");
            input.TextChanged += delegate { error.Text = ""; };
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { Submit(); e.Handled = true; }
                else if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
            };
            Loaded += delegate { input.Focus(); input.SelectAll(); };
        }
        void Submit()
        {
            string value = (input.Text ?? "").Trim();
            string problem = validate != null ? validate(value) : (value.Length == 0 ? "分类名称不能为空。" : null);
            if (!string.IsNullOrEmpty(problem)) { error.Text = problem; return; }
            EnteredName = value; DialogResult = true;
        }
    }
}
