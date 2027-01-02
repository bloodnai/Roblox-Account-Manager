using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AccountManager
{
    // A small themed box that asks for one line of text.
    public class PromptWindow : Window
    {
        private readonly TextBox input = new TextBox { Height = 32, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };

        private PromptWindow(string title, string value, int maxLength)
        {
            Title = title;
            Width = 380; SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "BgWindow");
            SetResourceReference(ForegroundProperty, "Text");
            FontFamily = new FontFamily("Inter, Segoe UI Variable Text, Segoe UI");
            FontSize = 13;
            input.Text = value ?? "";
            input.MaxLength = maxLength;

            var save = new Button { Content = "Save", IsDefault = true, Margin = new Thickness(0, 0, 6, 0), Style = (Style)Application.Current.FindResource("Primary") };
            save.Click += (s, e) => DialogResult = true;
            var cancel = new Button { Content = "Cancel", IsCancel = true, Style = (Style)Application.Current.FindResource("Secondary") };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(save);
            buttons.Children.Add(cancel);

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(input);
            root.Children.Add(buttons);
            Content = root;
            Loaded += (s, e) => { input.Focus(); input.SelectAll(); };
        }

        // Returns the new text, or null if the box was cancelled.
        public static string Ask(Window owner, string title, string value, int maxLength)
        {
            var window = new PromptWindow(title, value, maxLength) { Owner = owner };
            return window.ShowDialog() == true ? window.input.Text.Trim() : null;
        }
    }
}
