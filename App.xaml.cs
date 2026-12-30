using System.Windows;

namespace AccountManager
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // load the theme before any window exists, so nothing flashes in the wrong colours
            AppSettings.Load();
            ThemeManager.Apply();
            base.OnStartup(e);
        }
    }
}
