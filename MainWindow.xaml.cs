using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AccountManager
{
    public partial class MainWindow : Window
    {
        private readonly List<Account> accounts = new List<Account>();
        private Mutex multi;   // held while multi-Roblox is on so more than one Roblox can run
        private bool multiOwned;    // true when we really got the mutex (Roblox may already hold it)
        private bool multiWanted;   // what the setting said the last time we looked
        private DispatcherTimer clipTimer;   // wipes a copied password after a while
        private string copiedPassword;
        private bool canSave = true;
        private bool syncing;      // true while the code (not the user) moves the Explorer selection
        private bool launching;
        private string layout;
        private Account current;   // the account shown on the right
        private Account Current => current;

        private enum Level { Info, Warning, Error }

        public MainWindow()
        {
            InitializeComponent();
            StateChanged += (s, e) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            RestoreWindow();
            Closing += (s, e) =>
            {
                SaveWindow();
                FlushClipboard();
                AppSettings.Changed -= ApplySettings;
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control) { OpenSettings(null, null); e.Handled = true; }
            };

            multiWanted = AppSettings.Current.MultiRoblox;
            AppSettings.Changed += ApplySettings;


            var loadError = "";
            try { accounts.AddRange(Store.Load()); }
            catch (Exception ex) { canSave = false; loadError = ex.Message; }

            Refresh();
            if (accounts.Count > 0) Open(accounts[0]);
            ShowActive();

            UpdateMulti(false);
            ApplySettings();
            CheckForUpdate();
            if (!canSave) Log("Couldn't read saved accounts, so nothing will be overwritten: " + loadError, Level.Error);
        }

        // ---------- Version ----------

        private async void CheckForUpdate()
        {
            var current = UpdateCheck.Current;
            VersionBtn.Content = "v" + current;
            var latest = await UpdateCheck.Latest();
            if (latest == null || latest <= current) return;
            VersionBtn.Content = $"v{current} · Update to v{latest}";
            VersionBtn.SetResourceReference(Control.ForegroundProperty, "Danger");
        }

        private void OpenReleases(object sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo(UpdateCheck.ReleasesPage) { UseShellExecute = true });

        // ---------- Messages ----------

        // Only problems are shown. Routine messages are dropped.
        private void Log(string text, Level level = Level.Info)
        {
            if (level != Level.Info) MessageBox.Show(text, "Roblox Account Manager", MessageBoxButton.OK,
                level == Level.Error ? MessageBoxImage.Error : MessageBoxImage.Warning);
        }

        // ---------- Account list ----------

        private void Open(Account a)
        {
            current = a;
            ShowActive();
        }

        // Moves off an account that is being removed or replaced.
        private void CloseAccount(Account a)
        {
            if (current == a) Open(accounts.FirstOrDefault(x => x != a));
        }

        private void SidebarSelected(object s, SelectionChangedEventArgs e)
        {
            if (!syncing && List.SelectedItem is Account a) Open(a);
        }

        private void SyncSidebar()
        {
            syncing = true;
            List.SelectedItem = null;
            List.SelectedItem = Current;
            syncing = false;
        }

        private void ShowActive()
        {
            var a = Current;
            Editor.Visibility = a == null ? Visibility.Collapsed : Visibility.Visible;
            Empty.Visibility = a == null ? Visibility.Visible : Visibility.Collapsed;
            Empty.Text = accounts.Count == 0 ? "No accounts yet. Press + to add one." : "Pick an account, or press + to add one.";
            CrumbText.Text = a?.Username ?? "";
            Crumb.Visibility = a == null ? Visibility.Collapsed : Visibility.Visible;
            Desc.Text = a?.Description ?? "";
            Desc.Visibility = Desc.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            PassPanel.Visibility = string.IsNullOrEmpty(a?.Password) ? Visibility.Collapsed : Visibility.Visible;
            Pass.Text = "••••••••••";
            SyncSidebar();
        }

        private void Refresh()
        {
            var shown = accounts.Where(a => (a.Username + " " + a.Alias + " " + a.Description).IndexOf(Filter.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            syncing = true;
            List.ItemsSource = shown;
            syncing = false;
            SyncSidebar();
            NoAccounts.Text = accounts.Count == 0 ? "No accounts yet." : "No matching accounts.";
            NoAccounts.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            CountText.Text = accounts.Count == 1 ? "1 account" : $"{accounts.Count} accounts";
        }

        // ---------- Account actions ----------

        private void Save() { if (canSave) Store.Save(accounts); }

        private void AccountMenu(object s, MouseButtonEventArgs e)
        {
            if (!(ItemsControl.ContainerFromElement(List, (DependencyObject)e.OriginalSource) is ListBoxItem item) || !(item.DataContext is Account a)) return;
            e.Handled = true;
            List.SelectedItem = a;
            var menu = new ContextMenu { PlacementTarget = item, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
            menu.Items.Add(MenuEntry("Set alias", () => Edit(a, "Alias for " + a.Username, a.Alias, 40, text => a.Alias = text)));
            menu.Items.Add(MenuEntry("Set description", () => Edit(a, "Description for " + a.Username, a.Description, 500, text => a.Description = text)));
            menu.IsOpen = true;
        }

        private static MenuItem MenuEntry(string header, Action click)
        {
            var entry = new MenuItem { Header = header };
            entry.Click += (s, e) => click();
            return entry;
        }

        private void Edit(Account a, string title, string value, int maxLength, Action<string> apply)
        {
            if (!canSave) { Log("Editing is off because the save file couldn't be read.", Level.Warning); return; }
            var text = PromptWindow.Ask(this, title, value, maxLength);
            if (text == null) return;
            apply(text);
            Save();
            Refresh();
            List.Items.Refresh();
            ShowActive();
        }

        private void FilterChanged(object s, TextChangedEventArgs e)
        {
            FilterHint.Visibility = Filter.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            Refresh();
        }

        private void AddAccount(object s, RoutedEventArgs e)
        {
            if (!canSave) { Log("Adding is off because the save file couldn't be read.", Level.Warning); return; }
            var window = new AddWindow { Owner = this };
            if (window.ShowDialog() != true) return;
            var added = window.Result;
            var old = accounts.FirstOrDefault(a => a.UserId == added.UserId);
            if (old != null)
            {
                if (string.IsNullOrEmpty(added.Password)) added.Password = old.Password;
                if (string.IsNullOrEmpty(added.Description)) added.Description = old.Description;
                added.Alias = old.Alias;
                accounts.Remove(old);
                CloseAccount(old);
            }
            accounts.Add(added);
            Save();
            Filter.Text = "";
            Refresh();
            Open(added);
            Log($"Saved {added.Username}.");
        }

        private void Remove(object s, RoutedEventArgs e)
        {
            var a = Current;
            if (a == null) return;
            if (AppSettings.Current.ConfirmRemove && MessageBox.Show($"Remove {a.Username}?", "Remove account", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            accounts.Remove(a);
            Save();
            CloseAccount(a);
            Refresh();
            Log($"Removed {a.Username}.");
        }

        private void CopyPassword(object s, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(Current?.Password)) return;
            try
            {
                Clipboard.SetText(Current.Password);
                var seconds = AppSettings.Current.ClearClipboardSeconds;
                if (seconds > 0)
                {
                    copiedPassword = Current.Password;
                    clipTimer?.Stop();
                    clipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
                    clipTimer.Tick += (t, args) => FlushClipboard();
                    clipTimer.Start();
                    Log($"Password copied. The clipboard clears in {seconds} s.");
                }
                else Log("Password copied.");
            }
            catch (Exception ex) { Log(ex.Message, Level.Error); }
        }

        private async void Launch(object s, RoutedEventArgs e)
        {
            var a = Current;
            if (launching) return;
            if (a == null) { Log("Pick an account first.", Level.Warning); return; }
            launching = true;
            LaunchBtn.IsEnabled = false;
            try { await Roblox.Launch(a); }
            catch (Exception ex) { Log(ex.Message, Level.Error); }
            launching = false;
            LaunchBtn.IsEnabled = true;
        }

        // ---------- Settings ----------

        private void OpenSettings(object s, RoutedEventArgs e) => new SettingsWindow { Owner = this }.ShowDialog();

        // Runs at startup and after every settings change. Safe to run again and again.
        private void ApplySettings()
        {
            var settings = AppSettings.Current;
            Topmost = settings.AlwaysOnTop;
            if (settings.MultiRoblox != multiWanted)
            {
                multiWanted = settings.MultiRoblox;
                UpdateMulti(true);
            }
            ApplyLayout();
        }

        // Takes or lets go of the Roblox singleton mutex, which is what lets more than one Roblox run.
        private void UpdateMulti(bool announce)
        {
            if (multiWanted && multi == null)
            {
                multi = new Mutex(true, "ROBLOX_singletonMutex", out multiOwned);
                if (!multiOwned) Log("Roblox is already running and holds the lock. Close every Roblox window, then turn multi-Roblox off and on in Settings.", Level.Warning);
                else if (announce) Log("Multi-Roblox is on.");
            }
            else if (!multiWanted && multi != null)
            {
                try { if (multiOwned) multi.ReleaseMutex(); } catch { /* wasn't ours to release */ }
                multi.Dispose();
                multi = null;
                multiOwned = false;
                if (announce) Log("Multi-Roblox is off. Roblox will only open one window at a time.");
            }

        }

        // Clears the clipboard, but only if it still holds the password we put there.
        private void FlushClipboard()
        {
            clipTimer?.Stop();
            clipTimer = null;
            if (copiedPassword == null) return;
            try { if (Clipboard.ContainsText() && Clipboard.GetText() == copiedPassword) Clipboard.Clear(); }
            catch { /* the clipboard was busy, nothing more to do */ }
            copiedPassword = null;
        }

        private void RestoreWindow()
        {
            var s = AppSettings.Current;
            if (!s.RememberWindow || s.WindowWidth < MinWidth || s.WindowHeight < MinHeight) return;

            // ignore a saved spot that is no longer on any screen (a monitor was unplugged)
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (!screen.Contains(new Point(s.WindowLeft + 80, s.WindowTop + 20))) return;

            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = s.WindowLeft;
            Top = s.WindowTop;
            Width = s.WindowWidth;
            Height = s.WindowHeight;
            if (s.WindowMaximized) WindowState = WindowState.Maximized;
        }

        private void SaveWindow()
        {
            var s = AppSettings.Current;
            if (!s.RememberWindow) return;
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            s.WindowLeft = bounds.Left;
            s.WindowTop = bounds.Top;
            s.WindowWidth = bounds.Width;
            s.WindowHeight = bounds.Height;
            s.WindowMaximized = WindowState == WindowState.Maximized;
            AppSettings.Save();
        }

        // ---------- Layouts ----------

        // Same controls in every layout, only moved, resized or hidden.
        private void ApplyLayout()
        {
            var wanted = AppSettings.Current.Layout;
            if (wanted == layout) return;
            layout = wanted;
            var tiles = layout == "Tiles";

            DockPanel.SetDock(Sidebar, tiles ? Dock.Top : Dock.Left);
            Sidebar.Width = tiles ? double.NaN : 230;
            Sidebar.Height = tiles ? 230 : double.NaN;
            Sidebar.BorderThickness = tiles ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);
            List.ItemsPanel = (ItemsPanelTemplate)FindResource(tiles ? "Wrap" : "Rows");
            List.ItemContainerStyle = (Style)FindResource(tiles ? "TileItem" : "SimpleItem");
            List.ItemTemplate = (DataTemplate)FindResource(tiles ? "Tile" : "SimpleRow");
            ShowActive();
        }

        private void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void Maximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        private void CloseApp(object s, RoutedEventArgs e) => Close();
    }
}
