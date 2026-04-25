using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StrinovaOverlay
{
    public partial class MainWindow : Window
    {
        private string settingsFilePath;
        private UserSettings settings;

        private GlobalHotkeyManager _hotkeyManager;

        private SeasonStats _currentSeasonStats = new SeasonStats();
        private string _currentSeasonFilePath;

        private bool _isDragging = false;
        private Point _dragStartPoint;

        public MainWindow()
        {
            InitializeComponent();

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            settingsFilePath = Path.Combine(baseDir, "stats.json");
            Directory.CreateDirectory(Path.Combine(baseDir, "Stats"));

            LoadSettings();
            ApplyCurrentTheme();
            UpdateBackground();
            UpdateOverlayImage();

            LoadSeasonList();
            SelectCurrentSeason();
            UpdateUi();

            this.Loaded += MainWindow_Loaded;

            this.MouseLeftButtonDown += Window_MouseLeftButtonDown;
            this.MouseMove += Window_MouseMove;
            this.MouseLeftButtonUp += Window_MouseLeftButtonUp;
        }

        // ==================== ОБЩИЕ НАСТРОЙКИ ====================
        private void LoadSettings()
        {
            if (File.Exists(settingsFilePath))
            {
                try
                {
                    string json = File.ReadAllText(settingsFilePath);
                    settings = JsonConvert.DeserializeObject<UserSettings>(json) ?? new UserSettings();
                }
                catch { settings = new UserSettings(); }
            }
            else settings = new UserSettings();
        }

        private void SaveSettings()
        {
            string json = JsonConvert.SerializeObject(settings, Formatting.Indented);
            File.WriteAllText(settingsFilePath, json);
        }

        private void ApplyCurrentTheme()
        {
            ThemeManager.ApplyTheme(settings.CurrentTheme);
        }

        public void ApplyTheme(string themeName)
        {
            if (settings.CurrentTheme == themeName) return;
            double left = this.Left, top = this.Top;
            settings.CurrentTheme = themeName;
            ThemeManager.ApplyTheme(themeName);
            UpdateBackground();
            UpdateOverlayImage();
            SaveSettings();
            Application.Current.Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Loaded,
                new Action(() => { this.Left = left; this.Top = top; })
            );
        }

        private void UpdateBackground()
        {
            var imageBrush = TryFindResource("OverlayBackgroundImage") as ImageBrush;
            if (imageBrush != null)
                MainBorder.Background = imageBrush;
            else
                MainBorder.Background = (Brush)FindResource("OverlayBackground");
        }

        private void UpdateOverlayImage()
        {
            // Ищем строку с именем файла в текущей теме
            var fileName = TryFindResource("OverlayImageFileName") as string;
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                // Файл должен лежать в папке Themes рядом с exe
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Themes", fileName);
                if (File.Exists(path))
                {
                    OverlayImage.Source = new BitmapImage(new Uri(path));
                    OverlayImage.Visibility = Visibility.Visible;

                    if (TryFindResource("OverlayImageWidth") is double w) OverlayImage.Width = w;
                    if (TryFindResource("OverlayImageHeight") is double h) OverlayImage.Height = h;
                    if (TryFindResource("OverlayImageOpacity") is double op) OverlayImage.Opacity = op;
                    if (TryFindResource("OverlayImageHAlign") is HorizontalAlignment ha) OverlayImage.HorizontalAlignment = ha;
                    if (TryFindResource("OverlayImageVAlign") is VerticalAlignment va) OverlayImage.VerticalAlignment = va;
                }
                else
                {
                    // Файл не найден — скрываем картинку и выводим предупреждение в отладку
                    System.Diagnostics.Debug.WriteLine($"Overlay image not found: {path}");
                    OverlayImage.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                OverlayImage.Visibility = Visibility.Collapsed;
            }
        }
        // ==================== ГОРЯЧИЕ КЛАВИШИ ====================
        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_hotkeyManager == null)
            {
                _hotkeyManager = new GlobalHotkeyManager(this);
                RegisterAllHotkeys();
            }
        }

        public void RegisterAllHotkeys()
        {
            _hotkeyManager?.UnregisterAll();
            RegisterHotkey(settings.HotkeyWin, () => Dispatcher.Invoke(() => AddWin()));
            RegisterHotkey(settings.HotkeyLoss, () => Dispatcher.Invoke(() => AddLoss()));
            RegisterHotkey(settings.HotkeyThemeDefault, () => Dispatcher.Invoke(() => ApplyTheme("Default")));
            RegisterHotkey(settings.HotkeyThemeCyberpunk, () => Dispatcher.Invoke(() => ApplyTheme("Cyberpunk")));
            RegisterHotkey(settings.HotkeyThemeMinimalLight, () => Dispatcher.Invoke(() => ApplyTheme("MinimalLight")));
        }

        private void RegisterHotkey(string hotkeyString, Action action)
        {
            try
            {
                var (modifiers, key) = ParseHotkeyString(hotkeyString);
                _hotkeyManager.RegisterHotkey(action, modifiers, key);
            }
            catch { }
        }

        private (ModifierKeys, Key) ParseHotkeyString(string hotkey)
        {
            var parts = hotkey.Split('+');
            ModifierKeys mod = ModifierKeys.None;
            Key key = Key.None;
            foreach (var part in parts)
            {
                switch (part.Trim())
                {
                    case "Ctrl": mod |= ModifierKeys.Control; break;
                    case "Shift": mod |= ModifierKeys.Shift; break;
                    case "Alt": mod |= ModifierKeys.Alt; break;
                    case "Win": mod |= ModifierKeys.Windows; break;
                    default: key = (Key)Enum.Parse(typeof(Key), part.Trim()); break;
                }
            }
            return (mod, key);
        }

        // ==================== СЕЗОНЫ ====================
        private string StatsFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Stats");

        private void LoadSeasonList()
        {
            SeasonComboBox.Items.Clear();
            if (!Directory.Exists(StatsFolder)) return;

            var files = Directory.GetFiles(StatsFolder, "*.json")
                                 .Select(Path.GetFileNameWithoutExtension)
                                 .OrderBy(f => f);
            foreach (var name in files)
                SeasonComboBox.Items.Add(name);

            if (SeasonComboBox.Items.Count == 0)
            {
                string defaultName = "Season1";
                File.WriteAllText(Path.Combine(StatsFolder, defaultName + ".json"), JsonConvert.SerializeObject(new SeasonStats()));
                SeasonComboBox.Items.Add(defaultName);
                settings.CurrentSeasonFile = defaultName;
                SaveSettings();
            }
        }

        private void SelectCurrentSeason()
        {
            string target = settings.CurrentSeasonFile;
            if (string.IsNullOrWhiteSpace(target) || !SeasonComboBox.Items.Contains(target))
            {
                target = SeasonComboBox.Items[0]?.ToString() ?? "Season1";
                settings.CurrentSeasonFile = target;
                SaveSettings();
            }
            SeasonComboBox.SelectedItem = target;
            LoadSeasonStats(target);
        }

        private void LoadSeasonStats(string seasonName)
        {
            _currentSeasonFilePath = Path.Combine(StatsFolder, seasonName + ".json");
            if (File.Exists(_currentSeasonFilePath))
            {
                try
                {
                    string json = File.ReadAllText(_currentSeasonFilePath);
                    _currentSeasonStats = JsonConvert.DeserializeObject<SeasonStats>(json) ?? new SeasonStats();
                }
                catch { _currentSeasonStats = new SeasonStats(); }
            }
            else
            {
                _currentSeasonStats = new SeasonStats();
                SaveSeasonStats();
            }
        }

        private void SaveSeasonStats()
        {
            string json = JsonConvert.SerializeObject(_currentSeasonStats, Formatting.Indented);
            File.WriteAllText(_currentSeasonFilePath, json);
        }

        private void SeasonComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SeasonComboBox.SelectedItem == null) return;
            string newSeason = SeasonComboBox.SelectedItem.ToString();
            if (newSeason == settings.CurrentSeasonFile) return;

            SaveSeasonStats();
            settings.CurrentSeasonFile = newSeason;
            SaveSettings();
            LoadSeasonStats(newSeason);
            UpdateUi();
        }

        private void SeasonComboBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            string oldName = SeasonComboBox.SelectedItem?.ToString();
            if (string.IsNullOrWhiteSpace(oldName)) return;

            string newName = ShowInputDialog("Переименовать сезон", "Введите новое название:", oldName);
            if (string.IsNullOrWhiteSpace(newName) || newName == oldName) return;

            string oldPath = Path.Combine(StatsFolder, oldName + ".json");
            string newPath = Path.Combine(StatsFolder, newName + ".json");

            if (File.Exists(newPath))
            {
                MessageBox.Show("Сезон с таким именем уже существует.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                File.Move(oldPath, newPath);
                LoadSeasonList();
                SeasonComboBox.SelectedItem = newName;
                settings.CurrentSeasonFile = newName;
                SaveSettings();
                LoadSeasonStats(newName);
                UpdateUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось переименовать файл:\n{ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddSeason_Click(object sender, RoutedEventArgs e)
        {
            string newName = ShowInputDialog("Новый сезон", "Введите название:", "Season" + (SeasonComboBox.Items.Count + 1));
            if (string.IsNullOrWhiteSpace(newName)) return;

            string newPath = Path.Combine(StatsFolder, newName + ".json");
            if (File.Exists(newPath))
            {
                MessageBox.Show("Сезон с таким именем уже существует.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            File.WriteAllText(newPath, JsonConvert.SerializeObject(new SeasonStats()));
            LoadSeasonList();
            SeasonComboBox.SelectedItem = newName;
        }

        private string ShowInputDialog(string title, string prompt, string defaultText = "")
        {
            var dialog = new InputDialog(title, prompt, defaultText);
            dialog.Owner = this;
            if (dialog.ShowDialog() == true)
                return dialog.Answer;
            return null;
        }

        // ==================== СТАТИСТИКА ====================
        private void UpdateUi()
        {
            WinsText.Text = _currentSeasonStats.Wins.ToString();
            LossesText.Text = _currentSeasonStats.Losses.ToString();
            double total = _currentSeasonStats.Wins + _currentSeasonStats.Losses;
            double wr = total > 0 ? Math.Round((_currentSeasonStats.Wins / total) * 100, 1) : 50.0;
            WinrateText.Text = $"{wr}%";
        }

        private void AddWin()
        {
            _currentSeasonStats.Wins++;
            SaveSeasonStats();
            UpdateUi();
        }

        private void AddLoss()
        {
            _currentSeasonStats.Losses++;
            SaveSeasonStats();
            UpdateUi();
        }

        // ==================== ОКНО НАСТРОЕК ====================
        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new SettingsWindow(settings, this);
            settingsWindow.ShowDialog();
        }

        // ==================== ПЕРЕТАСКИВАНИЕ ====================
        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is Button || e.OriginalSource is ComboBox) return;
            _isDragging = true;
            _dragStartPoint = e.GetPosition(this);
        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPos = e.GetPosition(this);
                this.Left += currentPos.X - _dragStartPoint.X;
                this.Top += currentPos.Y - _dragStartPoint.Y;
            }
        }

        private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isDragging = false;
        }

        protected override void OnClosed(EventArgs e)
        {
            SaveSeasonStats();
            _hotkeyManager?.Dispose();
            base.OnClosed(e);
        }
    }

    // Модели данных (можно оставить здесь или вынести в отдельные файлы)
    public class SeasonStats
    {
        public int Wins { get; set; } = 0;
        public int Losses { get; set; } = 0;
    }

    public class UserSettings
    {
        public int Wins { get; set; } = 0;
        public int Losses { get; set; } = 0;
        public string CurrentTheme { get; set; } = "Default";
        public string CurrentSeasonFile { get; set; } = "Season1";

        public string HotkeyWin { get; set; } = "Ctrl+Shift+W";
        public string HotkeyLoss { get; set; } = "Ctrl+Shift+L";
        public string HotkeyThemeDefault { get; set; } = "Ctrl+Shift+1";
        public string HotkeyThemeCyberpunk { get; set; } = "Ctrl+Shift+2";
        public string HotkeyThemeMinimalLight { get; set; } = "Ctrl+Shift+3";
    }
}