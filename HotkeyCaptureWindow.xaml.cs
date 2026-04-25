using System.Windows;
using System.Windows.Input;

namespace StrinovaOverlay
{
    public partial class HotkeyCaptureWindow : Window
    {
        public string CapturedHotkey { get; private set; }

        public HotkeyCaptureWindow()
        {
            InitializeComponent();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            // Игнорируем нажатия только модификаторов (без основной клавиши)
            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                e.Key == Key.LWin || e.Key == Key.RWin)
            {
                return;
            }

            // Получаем текущие активные модификаторы и основную клавишу
            Key key = e.Key;
            ModifierKeys modifiers = Keyboard.Modifiers;

            // Формируем строку типа "Ctrl+Shift+W"
            CapturedHotkey = BuildHotkeyString(modifiers, key);
            CapturedText.Text = CapturedHotkey;

            // Закрываем окно с результатом "ОК"
            this.DialogResult = true;
            this.Close();
        }

        private string BuildHotkeyString(ModifierKeys mod, Key key)
        {
            string result = "";
            if (mod.HasFlag(ModifierKeys.Control)) result += "Ctrl+";
            if (mod.HasFlag(ModifierKeys.Shift)) result += "Shift+";
            if (mod.HasFlag(ModifierKeys.Alt)) result += "Alt+";
            if (mod.HasFlag(ModifierKeys.Windows)) result += "Win+";
            result += key.ToString();
            return result;
        }
    }
}