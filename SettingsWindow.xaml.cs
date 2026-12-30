using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AccountManager
{
    public partial class SettingsWindow : Window
    {
        private readonly Dictionary<string, RadioButton> themeButtons = new Dictionary<string, RadioButton>();
        private readonly List<RadioButton> swatches = new List<RadioButton>();
        private RadioButton defaultSwatch;
        private bool loading;

        private static readonly (string Name, string Hex)[] Accents =
        {
            ("Blue", "#4C8DFF"), ("Purple", "#A78BFA"), ("Pink", "#F472B6"), ("Red", "#F87171"),
            ("Orange", "#FB923C"), ("Yellow", "#FACC15"), ("Green", "#4ADE80"), ("Teal", "#2DD4BF")
        };

        public SettingsWindow()
        {
            InitializeComponent();
            StateChanged += (s, e) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            FolderText.Text = "Data folder: " + Store.Folder;
            BuildThemes();
            BuildAccents();
            LoadUi();
        }

        // ---------- building the pickers ----------

        private void BuildThemes()
        {
            foreach (var theme in ThemeManager.All) AddThemeCard(theme.Name, theme.Name, Preview(theme, 92));

            // "System" follows Windows: half a dark card and half a light one
            var dark = ThemeManager.All.First(t => !t.Light);
            var light = ThemeManager.All.First(t => t.Light);
            var both = new Grid { Width = 92, Height = 56 };
            both.Children.Add(Preview(dark, 92));
            var lightHalf = Preview(light, 92);
            lightHalf.Clip = new RectangleGeometry(new Rect(46, 0, 46, 56));
            both.Children.Add(lightHalf);
            AddThemeCard(ThemeManager.FollowSystem, "System", both);
        }

        private void AddThemeCard(string key, string label, UIElement preview)
        {
            var stack = new StackPanel { Width = 92 };
            stack.Children.Add(preview);
            stack.Children.Add(new TextBlock { Text = label, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
            var button = new RadioButton { Style = (Style)FindResource("ThemeCard"), GroupName = "theme", Tag = key, Content = stack };
            button.Click += ThemeClicked;
            themeButtons[key] = button;
            ThemePanel.Children.Add(button);
        }

        // A tiny picture of the app drawn with the theme's own colours.
        private static Border Preview(Theme t, double width)
        {
            Brush B(string key) => ThemeManager.Brush(t.Colors[key]);

            var sideLines = new StackPanel { Margin = new Thickness(5, 8, 5, 0) };
            for (var i = 0; i < 3; i++)
                sideLines.Children.Add(new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = B("TextDim"), Margin = new Thickness(0, 0, 0, 4), Width = i == 1 ? 10 : 14, HorizontalAlignment = HorizontalAlignment.Left });

            var main = new StackPanel { Margin = new Thickness(8, 8, 8, 0) };
            main.Children.Add(new Border { Height = 4, Width = 38, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2), Background = B("TextMuted") });
            main.Children.Add(new Border { Height = 4, Width = 24, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2), Background = B("TextDim"), Margin = new Thickness(0, 4, 0, 0) });
            main.Children.Add(new Border { Height = 9, Width = 24, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(3), Background = B("Accent"), Margin = new Thickness(0, 8, 0, 0) });

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(9) });
            layout.RowDefinitions.Add(new RowDefinition());

            var bar = new Border { Background = B("BgBar") };
            Grid.SetColumnSpan(bar, 2);
            var side = new Border { Background = B("BgSide"), Child = sideLines };
            Grid.SetRow(side, 1);
            Grid.SetRow(main, 1);
            Grid.SetColumn(main, 1);
            layout.Children.Add(bar);
            layout.Children.Add(side);
            layout.Children.Add(main);

            return new Border
            {
                Width = width, Height = 56, CornerRadius = new CornerRadius(6), ClipToBounds = true,
                Background = B("BgWindow"), BorderBrush = B("LineStrong"), BorderThickness = new Thickness(1), Child = layout
            };
        }

        private void BuildAccents()
        {
            defaultSwatch = AddSwatch("", "Theme default");
            foreach (var accent in Accents) AddSwatch(accent.Hex, accent.Name);
        }

        private RadioButton AddSwatch(string hex, string tip)
        {
            var swatch = new RadioButton
            {
                Style = (Style)FindResource("Swatch"), GroupName = "accent", Tag = hex, ToolTip = tip,
                Background = hex == "" ? ThemeManager.Brush(ThemeManager.ThemeAccent(AppSettings.Current.Theme)) : ThemeManager.Brush(hex)
            };
            swatch.Click += AccentClicked;
            swatches.Add(swatch);
            AccentPanel.Children.Add(swatch);
            return swatch;
        }

        // ---------- showing the current settings ----------

        private void LoadUi()
        {
            loading = true;
            var s = AppSettings.Current;

            (themeButtons.ContainsKey(s.Theme) ? themeButtons[s.Theme] : themeButtons["Dark"]).IsChecked = true;

            defaultSwatch.Background = ThemeManager.Brush(ThemeManager.ThemeAccent(s.Theme));
            foreach (var swatch in swatches)
                swatch.IsChecked = string.Equals((string)swatch.Tag, s.Accent, StringComparison.OrdinalIgnoreCase);
            CustomHex.Text = s.Accent;

            TimestampsSwitch.IsChecked = s.ShowTimestamps;
            ConsoleStartSwitch.IsChecked = s.ShowConsoleOnStart;
            LayoutSimple.IsChecked = s.Layout == "Simple";
            LayoutTiles.IsChecked = s.Layout == "Tiles";
            LayoutStudio.IsChecked = s.Layout == "Studio";
            MultiSwitch.IsChecked = s.MultiRoblox;
            TopSwitch.IsChecked = s.AlwaysOnTop;
            RememberSwitch.IsChecked = s.RememberWindow;
            ConfirmSwitch.IsChecked = s.ConfirmRemove;

            FontS.IsChecked = s.ConsoleFontSize == 12;
            FontM.IsChecked = s.ConsoleFontSize == 13;
            FontL.IsChecked = s.ConsoleFontSize == 15;
            ClipOff.IsChecked = s.ClearClipboardSeconds == 0;
            Clip15.IsChecked = s.ClearClipboardSeconds == 15;
            Clip30.IsChecked = s.ClearClipboardSeconds == 30;
            Clip60.IsChecked = s.ClearClipboardSeconds == 60;
            loading = false;
        }

        // ---------- reacting to clicks ----------

        private void LayoutClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            AppSettings.Current.Layout = (string)((RadioButton)sender).Tag;
            AppSettings.Commit();
        }

        private void ThemeClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            AppSettings.Current.Theme = (string)((RadioButton)sender).Tag;
            AppSettings.Commit();
            defaultSwatch.Background = ThemeManager.Brush(ThemeManager.ThemeAccent(AppSettings.Current.Theme));
        }

        private void AccentClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            AppSettings.Current.Accent = (string)((RadioButton)sender).Tag;
            CustomHex.Text = AppSettings.Current.Accent;
            AppSettings.Commit();
        }

        private void CustomHexKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            ApplyCustomHex();
            Keyboard.ClearFocus();
            e.Handled = true;
        }

        private void CustomHexLostFocus(object sender, RoutedEventArgs e) => ApplyCustomHex();

        private void ApplyCustomHex()
        {
            if (loading) return;
            var text = CustomHex.Text.Trim();
            if (text == AppSettings.Current.Accent) return;

            if (text == "") AppSettings.Current.Accent = "";
            else if (ThemeManager.TryParse(text, out var color)) AppSettings.Current.Accent = ThemeManager.Hex(color);
            else { CustomHex.Text = AppSettings.Current.Accent; return; }   // not a colour, put the old one back

            AppSettings.Commit();
            LoadUi();
        }

        private void SwitchClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            var box = (CheckBox)sender;
            var on = box.IsChecked == true;
            var s = AppSettings.Current;
            switch ((string)box.Tag)
            {
                case "Timestamps": s.ShowTimestamps = on; break;
                case "ConsoleStart": s.ShowConsoleOnStart = on; break;
                case "Multi": s.MultiRoblox = on; break;
                case "Top": s.AlwaysOnTop = on; break;
                case "Remember": s.RememberWindow = on; break;
                case "Confirm": s.ConfirmRemove = on; break;
            }
            AppSettings.Commit();
        }

        private void FontClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            AppSettings.Current.ConsoleFontSize = int.Parse((string)((RadioButton)sender).Tag);
            AppSettings.Commit();
        }

        private void ClipClicked(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            AppSettings.Current.ClearClipboardSeconds = int.Parse((string)((RadioButton)sender).Tag);
            AppSettings.Commit();
        }

        private void OpenFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(Store.Folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Store.Folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Open data folder"); }
        }

        private void ResetClicked(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Put every setting back to its default?", "Reset settings", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            AppSettings.Reset();
            LoadUi();
        }

        private void CloseClicked(object sender, RoutedEventArgs e) => Close();

        private void KeyPressed(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && !(Keyboard.FocusedElement is TextBox)) Close();
        }
    }
}
