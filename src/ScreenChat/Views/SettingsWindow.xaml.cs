using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScreenChat.Services;

namespace ScreenChat.Views;

public partial class SettingsWindow : Window
{
    private readonly AlertPlayer _preview = new();

    /// <param name="captureHotkey">true enquanto um campo de atalho está em foco.</param>
    public SettingsWindow(AppConfig config, Action<AppConfig> save, Action<bool> captureHotkey)
    {
        InitializeComponent();

        TransparentHotkeyBox.Text = config.TransparentHotkey;
        FocusHotkeyBox.Text = config.FocusHotkey;
        // Os atalhos globais só ficam soltos com esta janela ativa e o cursor num campo de atalho;
        // trocar para o jogo ou fechar a janela os devolve
        void UpdateCapture() => captureHotkey(
            IsActive && (TransparentHotkeyBox.IsKeyboardFocused || FocusHotkeyBox.IsKeyboardFocused));

        foreach (var box in new[] { TransparentHotkeyBox, FocusHotkeyBox })
        {
            box.GotKeyboardFocus += (_, _) => UpdateCapture();
            box.LostKeyboardFocus += (_, _) => UpdateCapture();
            box.PreviewKeyDown += CaptureKeys;
        }

        Activated += (_, _) => UpdateCapture();
        Deactivated += (_, _) => UpdateCapture();

        ResetHotkeysButton.Click += (_, _) =>
        {
            TransparentHotkeyBox.Text = Hotkey.DefaultTransparent.ToString();
            FocusHotkeyBox.Text = Hotkey.DefaultFocus.ToString();
        };

        TwitchBox.Text = config.TwitchChannel;
        KickBox.Text = config.KickSlug;
        YouTubeBox.Text = config.YouTubeChannel;

        DurationBox.TextChanged += (_, _) => UpdateDurationLabel();
        DurationBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
        DurationBox.Text = config.MessageDuration.ToString();
        UpdateDurationLabel();

        AlertBox.SelectionChanged += (_, _) => TestButton.IsEnabled = SelectedAlert != "none";
        AlertBox.SelectedValue = config.AlertSound;
        if (AlertBox.SelectedIndex < 0) AlertBox.SelectedIndex = 0;
        TestButton.IsEnabled = SelectedAlert != "none";
        TestButton.Click += (_, _) => _preview.Play(SelectedAlert);

        FontSizeSlider.ValueChanged += (_, _) => FontSizeLabel.Text = $"Tamanho da fonte: {FontSizeSlider.Value}px";
        FontSizeSlider.Value = config.FontSize;
        FontSizeLabel.Text = $"Tamanho da fonte: {FontSizeSlider.Value}px";

        FontWeightBox.SelectedValue = config.FontWeight.ToString();
        if (FontWeightBox.SelectedIndex < 0) FontWeightBox.SelectedValue = "400";

        VersionLabel.Text = $"Versão {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";

        Header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseWindowButton.Click += (_, _) => Close();
        CancelButton.Click += (_, _) => Close();

        SaveButton.Click += (_, _) =>
        {
            if (TransparentHotkeyBox.Text == FocusHotkeyBox.Text)
            {
                MessageBox.Show(this, "Os dois atalhos precisam ser diferentes.", "Screen Chat",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            config.TransparentHotkey = TransparentHotkeyBox.Text;
            config.FocusHotkey = FocusHotkeyBox.Text;
            config.TwitchChannel = TwitchBox.Text.Trim();
            config.KickSlug = KickBox.Text.Trim();
            config.YouTubeChannel = YouTubeBox.Text.Trim();
            config.MessageDuration = Duration;
            config.AlertSound = SelectedAlert;
            config.FontSize = FontSizeSlider.Value;
            config.FontWeight = int.Parse((string)FontWeightBox.SelectedValue);

            try
            {
                save(config);
                Close();
            }
            catch (Exception error)
            {
                Trace.TraceError(error.ToString());
                MessageBox.Show(this, $"Erro ao salvar configurações: {error.Message}", "Screen Chat",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        Closed += (_, _) =>
        {
            captureHotkey(false);
            _preview.Stop();
        };
    }

    private static void CaptureKeys(object sender, KeyEventArgs e)
    {
        // Com Alt, a tecla chega como "System"; teclados com acento usam os outros dois casos
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };
        var modifiers = Keyboard.Modifiers;

        // Tab, Esc e Enter sozinhos continuam navegando, cancelando e salvando
        if (modifiers is ModifierKeys.None or ModifierKeys.Shift && key is Key.Tab or Key.Escape or Key.Enter) return;

        e.Handled = true;
        if (Hotkey.IsValid(modifiers, key)) ((TextBox)sender).Text = new Hotkey(modifiers, key).ToString();
    }

    private string SelectedAlert => AlertBox.SelectedValue as string ?? "none";

    private int Duration => int.TryParse(DurationBox.Text, out var seconds) ? Math.Max(0, seconds) : 0;

    private void UpdateDurationLabel() =>
        DurationLabel.Text = "Tempo de exibição das mensagens: " +
                             (Duration == 0 ? "Sempre visível" : $"{Duration} segundos");
}
