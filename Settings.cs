using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;

namespace AccountManager
{
    // Plain (not encrypted) preferences. Accounts and cookies live in accounts.dat, never here.
    public class AppSettings
    {
        // Appearance
        public string Theme { get; set; } = "Dark";      // a theme name, or "System" to follow Windows
        public string Layout { get; set; } = "Simple";   // "Simple", "Tiles" or "Studio"
        public string Accent { get; set; } = "";          // "" keeps the theme's own accent, otherwise "#RRGGBB"

        // Console
        public bool ShowTimestamps { get; set; } = true;
        public int ConsoleFontSize { get; set; } = 13;
        public bool ShowConsoleOnStart { get; set; } = true;

        // Behaviour
        public bool MultiRoblox { get; set; } = true;
        public bool AlwaysOnTop { get; set; } = false;
        public bool ConfirmRemove { get; set; } = true;
        public bool RememberWindow { get; set; } = true;

        // Security
        public int ClearClipboardSeconds { get; set; } = 30;   // 0 = never

        // Remembered window
        public double WindowLeft { get; set; }
        public double WindowTop { get; set; }
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }
        public bool WindowMaximized { get; set; }

        // ---------- storage ----------

        private static readonly string FilePath = Path.Combine(Store.Folder, "settings.json");

        public static AppSettings Current { get; private set; } = new AppSettings();

        // Raised after every change so open windows can update themselves.
        public static event Action Changed;

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                var loaded = new JavaScriptSerializer().Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded == null) return;
                loaded.Sanitize();
                Current = loaded;
            }
            catch { /* unreadable settings just mean defaults */ }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Store.Folder);
                File.WriteAllText(FilePath + ".tmp", new JavaScriptSerializer().Serialize(Current));
                if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, null);
                else File.Move(FilePath + ".tmp", FilePath);
            }
            catch { /* still applied for this session */ }
        }

        // Save, repaint the theme and tell every window.
        public static void Commit()
        {
            Save();
            ThemeManager.Apply();
            Changed?.Invoke();
        }

        public static void Reset()
        {
            Current = new AppSettings();
            Commit();
        }

        private void Sanitize()
        {
            if (Layout != "Tiles" && Layout != "Studio") Layout = "Simple";
            if (!ThemeManager.IsKnown(Theme)) Theme = "Dark";
            if (Accent == null || !ThemeManager.TryParse(Accent, out _)) Accent = "";
            if (ConsoleFontSize < 10 || ConsoleFontSize > 20) ConsoleFontSize = 13;
            if (ClearClipboardSeconds < 0) ClearClipboardSeconds = 0;
            if (double.IsNaN(WindowLeft) || double.IsNaN(WindowTop) || double.IsNaN(WindowWidth) || double.IsNaN(WindowHeight))
                WindowWidth = WindowHeight = 0;
        }
    }

    public class Theme
    {
        public string Name;
        public bool Light;
        public Dictionary<string, string> Colors;
    }

    // Every colour in the UI is a named brush in Application.Resources (see App.xaml).
    // Applying a theme swaps those brushes, and everything using {DynamicResource ...} repaints.
    public static class ThemeManager
    {
        public const string FollowSystem = "System";

        // The order of the values in every Make(...) call below.
        public static readonly string[] Keys =
        {
            "BgWindow", "BgBar", "BgSide", "BgStatus", "BgConsole", "BgInput", "BgPopup", "BgHover", "BgSelected",
            "BgSecondary", "BgSecondaryHover", "Line", "LineStrong", "Scroll", "Focus",
            "Text", "TextStrong", "TextBright", "TextMuted", "TextLabel", "TextDim",
            "Accent", "AccentHover", "AccentText", "TabLine", "Danger", "Warn"
        };

        private static Theme Make(string name, bool light, params string[] values)
        {
            if (values.Length != Keys.Length) throw new InvalidOperationException($"Theme {name} has {values.Length} colours, expected {Keys.Length}.");
            var colors = new Dictionary<string, string>();
            for (var i = 0; i < Keys.Length; i++) colors[Keys[i]] = values[i];
            return new Theme { Name = name, Light = light, Colors = colors };
        }

        public static readonly List<Theme> All = new List<Theme>
        {
            Make("Dark", false,
                "#1C1C1C", "#1A1A1A", "#161616", "#141414", "#171717", "#101010", "#1F1F1F", "#262626", "#252525",
                "#222222", "#2C2C2C", "#272728", "#303030", "#343434", "#5A5A5A",
                "#C4C4C4", "#D4D4D4", "#F4F4F4", "#9A9A9A", "#A8A8A8", "#6E6E6E",
                "#FEFEFE", "#E2E2E2", "#111111", "#807E7D", "#E5707A", "#D7B46A"),
            Make("Black", false,
                "#000000", "#0A0A0A", "#050505", "#0A0A0A", "#050505", "#0F0F0F", "#111111", "#1A1A1A", "#1C1C1C",
                "#161616", "#222222", "#1F1F1F", "#2A2A2A", "#2E2E2E", "#555555",
                "#BDBDBD", "#D0D0D0", "#F2F2F2", "#8F8F8F", "#A0A0A0", "#666666",
                "#FFFFFF", "#DDDDDD", "#000000", "#777777", "#E5707A", "#D7B46A"),
            Make("Midnight", false,
                "#0F1420", "#0C111B", "#0B101A", "#090D16", "#0C111B", "#090D16", "#141B2B", "#1A2338", "#1B2640",
                "#172036", "#1F2A45", "#1C2438", "#27324D", "#2A3552", "#4A5E96",
                "#B8C2DA", "#D0D8EC", "#EEF2FF", "#8D98B5", "#9AA5C2", "#5F6B8A",
                "#6C8CFF", "#5577F0", "#0B1020", "#6C8CFF", "#F07178", "#E6C07B"),
            Make("Nord", false,
                "#2E3440", "#2B303B", "#292E39", "#252A34", "#2A303B", "#242933", "#343B49", "#3B4252", "#3F4759",
                "#3B4252", "#434C5E", "#3A4150", "#4C566A", "#4C566A", "#81A1C1",
                "#D8DEE9", "#E5E9F0", "#ECEFF4", "#A3ABBB", "#AEB6C6", "#7B8498",
                "#88C0D0", "#7AB0C0", "#1F2530", "#88C0D0", "#D9707A", "#EBCB8B"),
            Make("Dracula", false,
                "#282A36", "#21222C", "#21222C", "#191A21", "#1E1F29", "#1B1C25", "#2D2F3D", "#343746", "#3A3D50",
                "#343746", "#3E4155", "#343746", "#44475A", "#44475A", "#6272A4",
                "#D6D6E0", "#E8E8F0", "#F8F8F2", "#A0A4BE", "#B0B4CC", "#6C7193",
                "#BD93F9", "#A97DF0", "#1E1F29", "#BD93F9", "#FF6E6E", "#F1FA8C"),
            Make("Mocha", false,
                "#1E1E2E", "#181825", "#181825", "#11111B", "#181825", "#11111B", "#232336", "#2B2B3D", "#313244",
                "#2A2B3C", "#353749", "#313244", "#45475A", "#45475A", "#7F849C",
                "#CDD6F4", "#DCE3FA", "#F2F5FF", "#A6ADC8", "#B4BBD6", "#6C7086",
                "#CBA6F7", "#B98EF0", "#1E1E2E", "#CBA6F7", "#F38BA8", "#F9E2AF"),
            Make("Light", true,
                "#F7F7F8", "#EDEDEF", "#F0F0F2", "#E8E8EB", "#F3F3F5", "#FFFFFF", "#FFFFFF", "#E4E4E8", "#DCDCE2",
                "#E6E6EA", "#D9D9DF", "#DADADF", "#C9C9D0", "#BDBDC6", "#8A8A96",
                "#3A3A42", "#24242A", "#111114", "#62626C", "#55555F", "#8C8C96",
                "#2B2B33", "#44444E", "#FFFFFF", "#2B2B33", "#C8353F", "#A8741A"),
        };

        public static bool IsKnown(string name) => name == FollowSystem || All.Any(t => t.Name == name);

        public static Theme Get(string name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];

        // The theme that is actually painted, which for "System" depends on Windows.
        public static Theme Resolve(string name)
        {
            if (name == FollowSystem) return All.First(t => t.Light == SystemIsLight());
            return Get(name);
        }

        public static string ThemeAccent(string name) => Resolve(name).Colors["Accent"];

        private static bool SystemIsLight()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    return key?.GetValue("AppsUseLightTheme") is int v && v == 1;
            }
            catch { return false; }
        }

        public static void Apply()
        {
            if (Application.Current == null) return;
            var s = AppSettings.Current;
            var colors = new Dictionary<string, string>(Resolve(s.Theme).Colors);

            if (!string.IsNullOrEmpty(s.Accent) && TryParse(s.Accent, out var accent))
            {
                colors["Accent"] = Hex(accent);
                colors["AccentHover"] = Hex(Shade(accent, 0.12));
                colors["AccentText"] = Luminance(accent) > 0.55 ? "#111111" : "#FFFFFF";
                colors["TabLine"] = Hex(accent);
                colors["Focus"] = Hex(accent);
            }

            foreach (var pair in colors)
            {
                TryParse(pair.Value, out var color);
                Application.Current.Resources[pair.Key] = Brush(color);
            }
        }

        public static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush Brush(string hex)
        {
            TryParse(hex, out var color);
            return Brush(color);
        }

        public static bool TryParse(string text, out Color color)
        {
            color = Black;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (!text.StartsWith("#")) text = "#" + text;
            if (text.Length != 7 && text.Length != 4) return false;
            try
            {
                var parsed = (Color)ColorConverter.ConvertFromString(text);
                color = Color.FromRgb(parsed.R, parsed.G, parsed.B);
                return true;
            }
            catch { return false; }
        }

        private static readonly Color Black = Color.FromRgb(0, 0, 0);

        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        private static double Luminance(Color c) => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;

        private static Color Shade(Color c, double amount) =>
            Color.FromRgb((byte)(c.R * (1 - amount)), (byte)(c.G * (1 - amount)), (byte)(c.B * (1 - amount)));
    }
}
