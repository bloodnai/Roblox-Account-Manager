using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace AccountManager
{
    public class AddWindow : Window
    {
        public Account Result { get; private set; }
        private readonly WebView2 web = new WebView2();
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly string profile = Path.Combine(Path.GetTempPath(), "am-" + Guid.NewGuid().ToString("N"));
        private bool busy;

        public AddWindow()
        {
            Title = "Add account";
            Width = 900; Height = 700; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "BgWindow");
            SetResourceReference(ForegroundProperty, "Text");
            FontFamily = new FontFamily("Inter, Segoe UI Variable Text, Segoe UI");
            FontSize = 13;
            UseLayoutRounding = true;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 40, ResizeBorderThickness = new Thickness(5), GlassFrameThickness = new Thickness(0, 0, 0, 1), UseAeroCaptionButtons = false });

            var close = new Button
            {
                Style = (Style)Application.Current.FindResource("CloseButton"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Content = new System.Windows.Shapes.Path
                {
                    Style = (Style)Application.Current.FindResource("Icon"),
                    Data = (Geometry)Application.Current.FindResource("IClose"),
                    StrokeThickness = 1
                }
            };
            close.Click += (s, e) => Close();
            WindowChrome.SetIsHitTestVisibleInChrome(close, true);

            var heading = new Grid();
            var headingText = new TextBlock { Text = "Log in to add an account", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            headingText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            heading.Children.Add(headingText);
            heading.Children.Add(close);
            var titleBar = new Border { Height = 41, Child = heading, BorderThickness = new Thickness(0, 0, 0, 1) };
            titleBar.SetResourceReference(Border.BackgroundProperty, "BgBar");
            titleBar.SetResourceReference(Border.BorderBrushProperty, "Line");

            var root = new DockPanel();
            StateChanged += (s, e) => root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
            web.Margin = new Thickness(5, 0, 5, 5);   // leaves the window edges free for resizing
            DockPanel.SetDock(titleBar, Dock.Top);
            root.Children.Add(titleBar);
            root.Children.Add(web);
            Content = root;

            Loaded += async (s, e) =>
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(null, profile);
                    await web.EnsureCoreWebView2Async(env);
                    web.CoreWebView2.Navigate("https://www.roblox.com/login");
                    timer.Start();
                }
                catch (Exception ex) { MessageBox.Show("Couldn't open the login page: " + ex.Message); }
            };
            timer.Tick += async (s, e) =>
            {
                if (busy) return;
                busy = true;
                try
                {
                    var cookies = await web.CoreWebView2.CookieManager.GetCookiesAsync("https://www.roblox.com");
                    var session = cookies.FirstOrDefault(c => c.Name == ".ROBLOSECURITY");
                    if (session != null)
                    {
                        var account = await Roblox.WhoAmI(session.Value);
                        account.Description = "";
                        Result = account;
                        timer.Stop();
                        web.CoreWebView2.CookieManager.DeleteAllCookies(); // local only, the session stays valid
                        DialogResult = true;
                    }
                }
                catch { /* not fully signed in yet, try again on the next tick */ }
                busy = false;
            };
            Closed += (s, e) =>
            {
                timer.Stop();
                web.Dispose();
                try { Directory.Delete(profile, true); } catch { /* still locked, Windows temp cleanup gets it */ }
            };
        }
    }
}
