using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Newtonsoft.Json;

namespace StrinovaOverlay
{
    public partial class MainWindow : Window
    {
        private string settingsFilePath;
        private UserSettings settings;

        private GlobalHotkeyManager _hotkeyManager;

        private SeasonStats _currentSeasonStats = new SeasonStats();
        private string _currentSeasonFilePath;

        // Привязка к игре
        private DispatcherTimer _processCheckTimer;
        private string _gameProcessName = "strinova"; // Подправьте под точное имя процесса Strinova

        // Перетаскивание окна
        private bool _isDragging = false;
        private Point _dragStartPoint;

        // Сервис загрузки реплеев на Zipline
        private ReplayUploaderService _replayUploaderService;

        public MainWindow()
        {
            InitializeComponent();

            // Пути
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            settingsFilePath = Path.Combine(baseDir, "stats.json");
            Directory.CreateDirectory(Path.Combine(baseDir, "Stats"));

            // Иконка окна
            try { this.Icon = new BitmapImage(new Uri("pack://application:,,,/app.ico")); } catch { }

            // Загрузка настроек и темы
            LoadSettings();
            ApplyCurrentTheme();
            UpdateBackground();
            UpdateOverlayImage();

            // Сезоны
            LoadSeasonList();
            SelectCurrentSeason();
            UpdateUi();

            // Горячие клавиши после загрузки окна
            this.Loaded += MainWindow_Loaded;

            // Перетаскивание
            this.MouseLeftButtonDown += Window_MouseLeftButtonDown;
            this.MouseMove += Window_MouseMove;
            this.MouseLeftButtonUp += Window_MouseLeftButtonUp;

            // Привязка к процессу Strinova
            this.Visibility = Visibility.Collapsed;
            _processCheckTimer = new DispatcherTimer();
            _processCheckTimer.Interval = TimeSpan.FromSeconds(3);
            _processCheckTimer.Tick += CheckGameProcess;
            this.Loaded += (s, e) => {
                _processCheckTimer.Start();
                CheckGameProcess(null, null);
            };

            // Инициализация сервиса загрузки реплеев (если настроена папка)
            if (!string.IsNullOrWhiteSpace(settings.ReplayFolderPath) &&
                Directory.Exists(settings.ReplayFolderPath))
            {
                _replayUploaderService = new ReplayUploaderService(settings);
                _replayUploaderService.Start();
            }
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

        public void SaveSettings()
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
                DispatcherPriority.Loaded,
                new Action(() => { this.Left = left; this.Top = top; })
            );
        }

        private void UpdateBackground()
        {
            if (!(this.Content is Border mainBorder)) return;
            var imageBrush = TryFindResource("OverlayBackgroundImage") as ImageBrush;
            if (imageBrush != null)
                mainBorder.Background = imageBrush;
            else
                mainBorder.Background = (Brush)FindResource("OverlayBackground");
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

                    // Размеры – если не заданы, ставим 64x64 по умолчанию
                    double width = TryFindResource("OverlayImageWidth") as double? ?? 64;
                    double height = TryFindResource("OverlayImageHeight") as double? ?? 64;
                    OverlayImage.Width = width;
                    OverlayImage.Height = height;
                    OverlayImage.Stretch = Stretch.Uniform; // сохраняем пропорции

                    // Прозрачность
                    double opacity = TryFindResource("OverlayImageOpacity") as double? ?? 1.0;
                    OverlayImage.Opacity = opacity;

                    // Выравнивание
                    if (TryFindResource("OverlayImageHAlign") is HorizontalAlignment ha)
                        OverlayImage.HorizontalAlignment = ha;
                    else
                        OverlayImage.HorizontalAlignment = HorizontalAlignment.Center;

                    if (TryFindResource("OverlayImageVAlign") is VerticalAlignment va)
                        OverlayImage.VerticalAlignment = va;
                    else
                        OverlayImage.VerticalAlignment = VerticalAlignment.Center;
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
        }        // ==================== ГОРЯЧИЕ КЛАВИШИ ====================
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

        // ==================== ПРИВЯЗКА К ПРОЦЕССУ ====================
        private void CheckGameProcess(object sender, EventArgs e)
        {
            bool isRunning = Process.GetProcessesByName(_gameProcessName).Length > 0;
            if (!isRunning)
                isRunning = Process.GetProcessesByName("StrinovaClient").Length > 0;

            try
            {
                if (isRunning && this.Visibility != Visibility.Visible)
                    this.Visibility = Visibility.Visible;
                else if (!isRunning && this.Visibility == Visibility.Visible)
                    this.Visibility = Visibility.Collapsed;
            }
            catch { /* окно уже уничтожено */ }
        }

        // ==================== СЕРВИС ЗАГРУЗКИ РЕПЛЕЕВ ====================
        public void RestartReplayUploader()
        {
            _replayUploaderService?.Stop();
            _replayUploaderService = null;

            if (!string.IsNullOrWhiteSpace(settings.ReplayFolderPath) &&
                Directory.Exists(settings.ReplayFolderPath))
            {
                _replayUploaderService = new ReplayUploaderService(settings);
                _replayUploaderService.Start();
            }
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
            if (string.IsNullOrEmpty(_currentSeasonFilePath)) return;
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
            if (e.OriginalSource is Button || e.OriginalSource is ComboBox || e.OriginalSource is Image)
                return;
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
            _processCheckTimer?.Stop();
            _replayUploaderService?.Dispose();
            _hotkeyManager?.Dispose();
            base.OnClosed(e);
        }
    }

    // Модели данных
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

        // Zipline settings
        public string ZiplineUrl { get; set; } = "";
        public string ZiplineUsername { get; set; } = "";
        public string ZiplinePassword { get; set; } = "";
        public string ZiplineAuthType { get; set; } = "Bearer";
        public string ReplayFolderPath { get; set; } = "";
        public List<string> UploadedReplays { get; set; } = new List<string>();
    }
}