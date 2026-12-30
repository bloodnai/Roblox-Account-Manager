using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
        private readonly ObservableCollection<Account> tabs = new ObservableCollection<Account>();   // open accounts
        private readonly List<(DateTime Time, string Text, Level Level)> entries = new List<(DateTime, string, Level)>();
        private bool syncing;      // true while the code (not the user) moves the Explorer selection
        private bool launching;
        private string layout;
        private DataTemplate studioRow;
        private double consoleHeight = 188;
        private Account Current => Tabs.SelectedItem as Account;

        private enum Level { Info, Warning, Error }

        public MainWindow()
        {
            var startup = Stopwatch.StartNew();
            InitializeComponent();
            StateChanged += (s, e) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            RestoreWindow();
            Closing += (s, e) =>
            {
                SaveDesc(null, null);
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

            studioRow = List.ItemTemplate;
            Tabs.ItemsSource = tabs;

            var loadError = "";
            try { accounts.AddRange(Store.Load()); }
            catch (Exception ex) { canSave = false; loadError = ex.Message; }

            Refresh();
            if (accounts.Count > 0) Open(accounts[0]);
            ShowActive();

            Log($"Account Manager initialized in {startup.ElapsedMilliseconds} ms.");
            UpdateMulti(false);
            ApplySettings();
            if (!canSave) Log("Couldn't read saved accounts, so nothing will be overwritten: " + loadError, Level.Error);
        }

        // ---------- Console ----------

        private void Log(string text, Level level = Level.Info)
        {
            entries.Add((DateTime.Now, text, level));
            RenderLog();
        }

        private void RenderLog()
        {
            ErrorCount.Text = entries.Count(x => x.Level == Level.Error).ToString();
            WarningCount.Text = entries.Count(x => x.Level == Level.Warning).ToString();

            var problemsOnly = ProblemsTab.IsChecked == true;
            LastMessage.Text = entries.Count > 0 && layout != "Studio" ? entries[entries.Count - 1].Text : "";
            Console.Document.Blocks.Clear();
            foreach (var x in entries)
            {
                if (problemsOnly && x.Level == Level.Info) continue;
                if (x.Text.IndexOf(Search.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;

                var line = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
                if (AppSettings.Current.ShowTimestamps) line.Inlines.Add(new Run($"{x.Time:HH:mm:ss}   ") { Foreground = Paint("TextDim") });
                line.Inlines.Add(new Run(x.Text) { Foreground = Paint(x.Level == Level.Error ? "Danger" : x.Level == Level.Warning ? "Warn" : "Text") });
                Console.Document.Blocks.Add(line);
            }
            Console.ScrollToEnd();
        }

        // the colour comes from the current theme, so it follows theme changes (RenderLog runs again on each one)
        private Brush Paint(string key) => (Brush)FindResource(key);

        private void ClearLog(object s, RoutedEventArgs e) { entries.Clear(); RenderLog(); }
        private void PanelChanged(object s, RoutedEventArgs e) { SetConsole(true); RenderLog(); }
        private void ShowOptions(object s, RoutedEventArgs e) => Options.IsOpen = true;

        private void ToggleTimes(object s, RoutedEventArgs e)
        {
            AppSettings.Current.ShowTimestamps = !AppSettings.Current.ShowTimestamps;
            Options.IsOpen = false;
            AppSettings.Commit();   // ApplySettings updates the button text and redraws the log
        }

        private void SearchChanged(object s, TextChangedEventArgs e)
        {
            SearchHint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            RenderLog();
        }

        private bool ConsoleExpanded => ConsolePanel.Visibility == Visibility.Visible && Console.Visibility == Visibility.Visible;

        private void SetConsole(bool expanded)
        {
            if (!expanded && ConsoleExpanded) consoleHeight = ConsoleRow.ActualHeight;
            ConsolePanel.Visibility = Visibility.Visible;
            Console.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            Splitter.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            ConsoleRow.MinHeight = expanded ? 90 : 0;
            ConsoleRow.Height = new GridLength(expanded ? consoleHeight : 40);
            ConsoleChevron.Data = (Geometry)FindResource(expanded ? "IDown" : "IUp");
        }

        private void ToggleConsole(object s, RoutedEventArgs e) => SetConsole(!ConsoleExpanded);

        private void HideConsole(object s, RoutedEventArgs e)
        {
            if (ConsoleExpanded && ConsoleRow.ActualHeight > 0) consoleHeight = ConsoleRow.ActualHeight;
            ConsolePanel.Visibility = Splitter.Visibility = Visibility.Collapsed;
            ConsoleRow.MinHeight = 0;
            ConsoleRow.Height = new GridLength(0);
        }

        // The error/warning counters in the status bar also bring a closed panel back.
        private void ShowProblems(object s, RoutedEventArgs e)
        {
            ProblemsTab.IsChecked = true;
            SetConsole(true);
            RenderLog();
        }

        // ---------- Tabs and Explorer ----------

        private void Open(Account a)
        {
            if (!tabs.Contains(a)) tabs.Add(a);
            Tabs.SelectedItem = a;
            Tabs.ScrollIntoView(a);
        }

        private void CloseTab(object s, RoutedEventArgs e)
        {
            if ((s as FrameworkElement)?.DataContext is Account a) CloseAccount(a);
        }

        private void CloseAccount(Account a)
        {
            var index = tabs.IndexOf(a);
            if (index < 0) return;
            var wasActive = Current == a;
            if (wasActive) SaveDesc(null, null);
            tabs.RemoveAt(index);
            // show the neighbouring tab, or nothing if that was the last one
            if (wasActive) Tabs.SelectedIndex = Math.Min(Math.Max(index - 1, 0), tabs.Count - 1);
        }

        private void TabSelected(object s, SelectionChangedEventArgs e) => ShowActive();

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
            SaveDesc(null, null);   // Desc.Tag is still the account we're leaving
            var a = Current;
            Editor.Visibility = a == null ? Visibility.Collapsed : Visibility.Visible;
            Empty.Visibility = a == null ? Visibility.Visible : Visibility.Collapsed;
            Empty.Text = accounts.Count == 0 ? "No accounts yet. Press + to add one." : "Pick an account, or press + to add one.";
            CrumbText.Text = StatusName.Text = a?.Username ?? "";
            StatusAccount.Visibility = a == null ? Visibility.Collapsed : Visibility.Visible;
            Crumb.Visibility = a == null || layout == "Simple" ? Visibility.Collapsed : Visibility.Visible;
            Desc.Text = a?.Description ?? "";
            Desc.Tag = a;
            PassPanel.Visibility = string.IsNullOrEmpty(a?.Password) ? Visibility.Collapsed : Visibility.Visible;
            Pass.Text = "••••••••••";
            SyncSidebar();
        }

        private void Refresh()
        {
            var shown = accounts.Where(a => (a.Username + " " + a.Description).IndexOf(Filter.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            syncing = true;
            List.ItemsSource = shown;
            syncing = false;
            SyncSidebar();
            NoAccounts.Text = accounts.Count == 0 ? "No accounts yet." : "No matching accounts.";
            NoAccounts.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            CountText.Text = accounts.Count == 1 ? "1 account" : $"{accounts.Count} accounts";
        }

        private void ToggleSidebar(object s, RoutedEventArgs e)
        {
            var show = Sidebar.Visibility != Visibility.Visible;
            Sidebar.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            ExpandBtn.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ToggleAccounts(object s, RoutedEventArgs e)
        {
            var show = AccountsBody.Visibility != Visibility.Visible;
            AccountsBody.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            AccountsChevron.Data = (Geometry)FindResource(show ? "IDown" : "IRight");
        }

        // ---------- Account actions ----------

        private void Save() { if (canSave) Store.Save(accounts); }

        private void SaveDesc(object s, RoutedEventArgs e)
        {
            if (Desc.Tag is Account a && a.Description != Desc.Text) { a.Description = Desc.Text; Save(); }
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

        private void Launch(object s, RoutedEventArgs e) => Start(null);

        private void Join(object s, RoutedEventArgs e)
        {
            if (Current != null && JoinName.Text.Trim() == "") { Log("Type a username to join first.", Level.Warning); JoinName.Focus(); return; }
            Start(JoinName.Text.Trim());
        }

        private async void Start(string target)
        {
            var a = Current;
            if (launching) return;
            if (a == null) { Log("Pick an account first.", Level.Warning); return; }
            launching = true;
            LaunchBtn.IsEnabled = JoinBtn.IsEnabled = false;
            try
            {
                Log(target == null ? $"Opening Roblox as {a.Username}..." : $"Joining {target} as {a.Username}...");
                await Roblox.Launch(a, target);
                Log("Sent to Roblox.");
            }
            catch (Exception ex) { Log(ex.Message, Level.Error); }
            launching = false;
            LaunchBtn.IsEnabled = JoinBtn.IsEnabled = true;
        }

        // ---------- Settings ----------

        private void OpenSettings(object s, RoutedEventArgs e) => new SettingsWindow { Owner = this }.ShowDialog();

        // Runs at startup and after every settings change. Safe to run again and again.
        private void ApplySettings()
        {
            var settings = AppSettings.Current;
            Topmost = settings.AlwaysOnTop;
            Console.FontSize = settings.ConsoleFontSize;
            TimeBtn.Content = settings.ShowTimestamps ? "Hide timestamps" : "Show timestamps";
            if (settings.MultiRoblox != multiWanted)
            {
                multiWanted = settings.MultiRoblox;
                UpdateMulti(true);
            }
            ApplyLayout();
            RenderLog();   // log colours come from the theme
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

            var on = multi != null && multiOwned;
            MultiText.Text = on ? "Multi-Roblox on" : "Multi-Roblox off";
            MultiDot.Fill = on ? Brushes.LightGreen : Brushes.IndianRed;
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
            var studio = layout == "Studio";
            var tiles = layout == "Tiles";
            var studioOnly = studio ? Visibility.Visible : Visibility.Collapsed;

            SideHeader.Visibility = AccountsHeader.Visibility = Tabs.Visibility = studioOnly;
            Sidebar.Visibility = AccountsBody.Visibility = Visibility.Visible;
            ExpandBtn.Visibility = Visibility.Collapsed;

            DockPanel.SetDock(Sidebar, tiles ? Dock.Top : Dock.Left);
            Sidebar.Width = tiles ? double.NaN : studio ? 252 : 230;
            Sidebar.Height = tiles ? 230 : double.NaN;
            Sidebar.BorderThickness = tiles ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);
            List.ItemsPanel = (ItemsPanelTemplate)FindResource(tiles ? "Wrap" : "Rows");
            if (studio)
            {
                List.ClearValue(ItemsControl.ItemContainerStyleProperty);
            }
            else
            {
                List.ItemContainerStyle = (Style)FindResource(tiles ? "TileItem" : "SimpleItem");
                List.ItemTemplate = (DataTemplate)FindResource(tiles ? "Tile" : "SimpleRow");
            }
            if (studio) List.ItemTemplate = studioRow;

            if (studio && AppSettings.Current.ShowConsoleOnStart) SetConsole(true);
            else HideConsole(null, null);
            ShowActive();
        }

        private void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void Maximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        private void CloseApp(object s, RoutedEventArgs e) => Close();
    }
}
