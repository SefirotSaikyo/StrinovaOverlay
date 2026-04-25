using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace StrinovaOverlay
{
    public partial class SettingsWindow : Window
    {
        private UserSettings settings;
        // Ссылка на главное окно для вызова перерегистрации горячих клавиш
        private MainWindow mainWindow;

        public SettingsWindow(UserSettings currentSettings, MainWindow mainWindow)
        {
            InitializeComponent();
            settings = currentSettings;
            this.mainWindow = mainWindow;
            this.Owner = mainWindow;   // чтобы окно было модальным

            LoadThemes();
            LoadCurrentHotkeys();
        }

        // ============ Темы ============
        private void LoadThemes()
        {
            if (!Directory.Exists("Themes"))
            {
                ThemeListBox.Items.Add("Default");
                return;
            }

            var themeFiles = Directory.GetFiles("Themes", "*.xaml")
                                      .Select(Path.GetFileNameWithoutExtension)
                                      .ToList();

            ThemeListBox.ItemsSource = themeFiles;
            // Выделяем текущую тему
            int index = themeFiles.IndexOf(settings.CurrentTheme);
            if (index >= 0)
                ThemeListBox.SelectedIndex = index;
        }

        private void ThemeListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ApplyTheme();
        }

        private void ApplyThemeButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            if (ThemeListBox.SelectedItem != null)
            {
                string selected = ThemeListBox.SelectedItem.ToString();
                mainWindow?.ApplyTheme(selected);   // mainWindow уже не будет null
            }
            else
            {
                MessageBox.Show("Сначала выберите тему.", "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // ============ Горячие клавиши ============
        private void LoadCurrentHotkeys()
        {
            LblWinHotkey.Content = settings.HotkeyWin;
            LblLossHotkey.Content = settings.HotkeyLoss;
            LblThemeDefaultHotkey.Content = settings.HotkeyThemeDefault;
            LblThemeCyberpunkHotkey.Content = settings.HotkeyThemeCyberpunk;
            LblThemeMinimalLightHotkey.Content = settings.HotkeyThemeMinimalLight;
        }

        private void ChangeWinHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyWin = capture.CapturedHotkey;
                LblWinHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }

        private void ChangeLossHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyLoss = capture.CapturedHotkey;
                LblLossHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }

        private void ChangeThemeDefaultHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyThemeDefault = capture.CapturedHotkey;
                LblThemeDefaultHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }

        private void ChangeThemeCyberpunkHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyThemeCyberpunk = capture.CapturedHotkey;
                LblThemeCyberpunkHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }

        private void ChangeThemeMinimalLightHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyThemeMinimalLight = capture.CapturedHotkey;
                LblThemeMinimalLightHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }
    }
}