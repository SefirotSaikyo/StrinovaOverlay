using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Forms;

namespace StrinovaOverlay
{
    public partial class SettingsWindow : Window
    {
        private UserSettings settings;
        private MainWindow mainWindow;

        public SettingsWindow(UserSettings currentSettings, MainWindow mainWindow)
        {
            InitializeComponent();
            settings = currentSettings;
            this.mainWindow = mainWindow;
            this.Owner = mainWindow;

            LoadThemes();
            LoadCurrentHotkeys();
            LoadZiplineSettings();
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
                mainWindow?.ApplyTheme(selected);
            }
            else
            {
                System.Windows.MessageBox.Show("Сначала выберите тему.", "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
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
            LblToggleVisibilityHotkey.Content = settings.HotkeyToggleVisibility;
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

        private void ChangeToggleVisibilityHotkey_Click(object sender, RoutedEventArgs e)
        {
            var capture = new HotkeyCaptureWindow() { Owner = this };
            if (capture.ShowDialog() == true)
            {
                settings.HotkeyToggleVisibility = capture.CapturedHotkey;
                LblToggleVisibilityHotkey.Content = capture.CapturedHotkey;
                mainWindow?.RegisterAllHotkeys();
            }
        }

        // ============ Zipline ============
        private void LoadZiplineSettings()
        {
            ZiplineUrlTextBox.Text = settings.ZiplineUrl;
            ZiplineLoginTextBox.Text = settings.ZiplineUsername;
            ZiplinePasswordBox.Password = settings.ZiplinePassword;
            ReplayFolderTextBox.Text = settings.ReplayFolderPath;

            switch (settings.ZiplineAuthType)
            {
                case "Basic": AuthTypeComboBox.SelectedIndex = 2; break;
                case "Bearer": AuthTypeComboBox.SelectedIndex = 1; break;
                default: AuthTypeComboBox.SelectedIndex = 0; break;
            }
        }

        private void BrowseReplayFolder_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Выберите папку с реплеями Strinova";
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    ReplayFolderTextBox.Text = dialog.SelectedPath;
                }
            }
        }

        private async void SaveZiplineSettings_Click(object sender, RoutedEventArgs e)
        {
            settings.ZiplineUrl = ZiplineUrlTextBox.Text;
            settings.ZiplineUsername = ZiplineLoginTextBox.Text;
            settings.ZiplinePassword = ZiplinePasswordBox.Password;
            settings.ReplayFolderPath = ReplayFolderTextBox.Text;

            switch (AuthTypeComboBox.SelectedIndex)
            {
                case 0: settings.ZiplineAuthType = "Session"; break;
                case 1: settings.ZiplineAuthType = "Bearer"; break;
                case 2: settings.ZiplineAuthType = "ApiKey"; break;
            }

            mainWindow?.SaveSettings();
            LogToWindow("Настройки сохранены. Перезапуск сервиса...");
            mainWindow?.RestartReplayUploader();

            if (settings.ZiplineAuthType == "Session")
            {
                var loginService = new ReplayUploaderService(settings);
                loginService.OnLog += LogToWindow;
                await loginService.TryLoginAsync();
                loginService.OnLog -= LogToWindow;
            }
        }

        private async void UploadExisting_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(settings.ReplayFolderPath) ||
                string.IsNullOrWhiteSpace(settings.ZiplineUrl))
            {
                System.Windows.MessageBox.Show("Сначала настройте URL и папку реплеев.", "Ошибка");
                return;
            }

            var uploader = new ReplayUploaderService(settings);
            uploader.OnLog += LogToWindow;
            await uploader.UploadExistingFiles();
            uploader.OnLog -= LogToWindow;
        }

        private void LogToWindow(string message)
        {
            LogTextBox.AppendText(message + Environment.NewLine);
            LogTextBox.ScrollToEnd();
        }
    }
}