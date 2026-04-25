using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace StrinovaOverlay
{
    public static class ThemeManager
    {
        public static event Action ThemeChanged;
        public static string CurrentThemeName { get; private set; } = "Default";

        public static void ApplyTheme(string themeName)
        {
            string themePath = Path.Combine("Themes", themeName + ".xaml");

            if (!File.Exists(themePath))
            {
                // fallback
                themeName = "Default";
                themePath = Path.Combine("Themes", "Default.xaml");
            }

            var dict = new ResourceDictionary();
            dict.Source = new Uri(themePath, UriKind.RelativeOrAbsolute);

            // Удаляем предыдущую тему из ресурсов приложения
            var oldDict = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains("Themes/"));
            if (oldDict != null)
                Application.Current.Resources.MergedDictionaries.Remove(oldDict);

            Application.Current.Resources.MergedDictionaries.Add(dict);
            CurrentThemeName = themeName;
            ThemeChanged?.Invoke();
        }
    }
}