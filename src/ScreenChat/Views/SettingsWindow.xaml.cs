using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ScreenChat.Chat;
using ScreenChat.Services;
using Forms = System.Windows.Forms;

namespace ScreenChat.Views;

public partial class SettingsWindow : Window
{
    private const int DefaultTimedSeconds = 15;

    private readonly AlertPlayer _preview = new();
    private readonly DispatcherTimer _appliedTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    private readonly Action<AppConfig> _save;

    // Última configuração salva; cada aplicação parte de uma cópia dela
    private AppConfig _applied;

    /// <param name="captureHotkey">true enquanto um campo de atalho está em foco.</param>
    public SettingsWindow(AppConfig config, Action<AppConfig> save, Action<bool> captureHotkey)
    {
        _applied = config;
        _save = save;
        InitializeComponent();

        SetUpNavigation();
        SetUpHotkeys(config, captureHotkey);

        // Geral
        foreach (var (code, name) in Loc.Languages)
            LanguageBox.Items.Add(new ComboBoxItem { Content = name, Tag = code });
        LanguageBox.SelectedValue = Loc.Normalize(config.Language);

        AlertBox.SelectionChanged += (_, _) => TestButton.IsEnabled = SelectedAlert != "none";
        AlertBox.SelectedValue = config.AlertSound;
        if (AlertBox.SelectedIndex < 0) AlertBox.SelectedIndex = 0;
        TestButton.IsEnabled = SelectedAlert != "none";
        TestButton.Click += (_, _) => _preview.Play(SelectedAlert);

        SetUpDuration(ViewersAlwaysSwitch, ViewersSecondsBox, ViewersTimedRow, config.MessageDuration);
        SetUpDuration(SystemAlwaysSwitch, SystemSecondsBox, SystemTimedRow, config.SystemMessageDuration);

        SevenTvSwitch.IsChecked = config.SevenTvEmotes;
        BetterTtvSwitch.IsChecked = config.BetterTtvEmotes;

        // Canais
        TwitchBox.Text = config.TwitchChannel;
        KickBox.Text = config.KickSlug;
        YouTubeBox.Text = config.YouTubeChannel;
        TikTokBox.Text = config.TikTokChannel;

        // Aparência
        FontSizeSlider.ValueChanged += (_, _) => FontSizeLabel.Text = Loc.T("Font.Size", FontSizeSlider.Value);
        FontSizeSlider.Value = config.FontSize;
        FontSizeLabel.Text = Loc.T("Font.Size", FontSizeSlider.Value);

        FontWeightBox.SelectedValue = config.FontWeight.ToString();
        if (FontWeightBox.SelectedIndex < 0) FontWeightBox.SelectedValue = "400";

        ColorBox.TextChanged += (_, _) => UpdateSwatch();
        ColorBox.Text = config.BackgroundColor;
        ColorSwatch.Click += (_, _) => PickColor();

        OpacitySlider.ValueChanged += (_, _) => OpacityLabel.Text = Loc.T("Background.Opacity", OpacitySlider.Value);
        OpacitySlider.Value = config.BackgroundOpacity;
        OpacityLabel.Text = Loc.T("Background.Opacity", OpacitySlider.Value);

        DotSwitch.IsChecked = config.PlatformColorDot;

        // Filtros
        BotsInput.Tags = config.IgnoredBots;
        UsersInput.Tags = config.IgnoredUsers;
        ResetBotsButton.Click += (_, _) => BotsInput.Tags = BotList.Defaults;

        VersionLabel.Text = Loc.T("Version", Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "");

        Header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        CloseWindowButton.Click += (_, _) => Close();
        CancelButton.Click += (_, _) => Close();

        // Aplicar deixa a janela aberta: o próprio botão confirma por um instante
        _appliedTimer.Tick += (_, _) =>
        {
            _appliedTimer.Stop();
            ApplyButton.Content = Loc.T("Button.Apply");
        };
        ApplyButton.Click += (_, _) =>
        {
            if (!TryApply()) return;
            ApplyButton.Content = Loc.T("Button.Applied");
            _appliedTimer.Stop();
            _appliedTimer.Start();
        };
        SaveButton.Click += (_, _) =>
        {
            if (TryApply()) Close();
        };

        Closed += (_, _) =>
        {
            captureHotkey(false);
            _preview.Stop();
            _appliedTimer.Stop();
        };
    }

    /// <summary>Salva o que está na tela sem fechar; false se algo impediu (o aviso já foi mostrado).</summary>
    private bool TryApply()
    {
        if (TransparentHotkeyBox.Text == FocusHotkeyBox.Text)
        {
            NavHotkeys.IsChecked = true;
            MessageBox.Show(this, Loc.T("Hotkeys.Different"), "Screen Chat",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // Cópia nova a cada vez: o app guarda a configuração aplicada e ela não pode mudar por fora
        var config = _applied.Clone();
        config.Language = LanguageBox.SelectedValue as string ?? Loc.Language;
        config.AlertSound = SelectedAlert;
        config.MessageDuration = Duration(ViewersAlwaysSwitch, ViewersSecondsBox);
        config.SystemMessageDuration = Duration(SystemAlwaysSwitch, SystemSecondsBox);
        config.SevenTvEmotes = SevenTvSwitch.IsChecked == true;
        config.BetterTtvEmotes = BetterTtvSwitch.IsChecked == true;

        config.TwitchChannel = TwitchBox.Text.Trim();
        config.KickSlug = KickBox.Text.Trim();
        config.YouTubeChannel = YouTubeBox.Text.Trim();
        config.TikTokChannel = TikTokBox.Text.Trim();

        config.FontSize = FontSizeSlider.Value;
        config.FontWeight = int.Parse((string)FontWeightBox.SelectedValue);
        // Cor digitada inválida: mantém a que estava
        if (ColorText.TryNormalize(ColorBox.Text, out var color)) config.BackgroundColor = color;
        config.BackgroundOpacity = (int)OpacitySlider.Value;
        config.PlatformColorDot = DotSwitch.IsChecked == true;

        config.IgnoredBots = [.. BotsInput.Tags];
        config.IgnoredUsers = [.. UsersInput.Tags];

        config.TransparentHotkey = TransparentHotkeyBox.Text;
        config.FocusHotkey = FocusHotkeyBox.Text;

        try
        {
            _save(config);
            _applied = config;
            return true;
        }
        catch (Exception error)
        {
            Trace.TraceError(error.ToString());
            MessageBox.Show(this, Loc.T("Error.Save", error.Message), "Screen Chat",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void SetUpNavigation()
    {
        var pages = new (RadioButton Item, FrameworkElement Panel)[]
        {
            (NavGeneral, GeneralPanel),
            (NavChannels, ChannelsPanel),
            (NavAppearance, AppearancePanel),
            (NavFilters, FiltersPanel),
            (NavHotkeys, HotkeysPanel)
        };

        foreach (var (item, panel) in pages)
        {
            item.Checked += (_, _) =>
            {
                foreach (var (_, other) in pages) other.Visibility = Visibility.Collapsed;
                panel.Visibility = Visibility.Visible;
                Scroller.ScrollToTop();
            };
        }
    }

    private void SetUpHotkeys(AppConfig config, Action<bool> captureHotkey)
    {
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
    }

    /// <summary>"Sempre visível" ligado esconde o campo de segundos; 0 na configuração é sempre visível.</summary>
    private static void SetUpDuration(ToggleButton always, TextBox seconds, FrameworkElement timedRow, int value)
    {
        seconds.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
        DataObject.AddPastingHandler(seconds, (_, e) =>
        {
            if (e.DataObject.GetData(typeof(string)) is not string text || !text.All(char.IsAsciiDigit))
                e.CancelCommand();
        });

        always.Checked += (_, _) => timedRow.Visibility = Visibility.Collapsed;
        always.Unchecked += (_, _) =>
        {
            timedRow.Visibility = Visibility.Visible;
            if (!int.TryParse(seconds.Text, out var current) || current <= 0)
                seconds.Text = DefaultTimedSeconds.ToString();
        };

        seconds.Text = value > 0 ? value.ToString() : DefaultTimedSeconds.ToString();
        always.IsChecked = value <= 0;
        timedRow.Visibility = value <= 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static int Duration(ToggleButton always, TextBox seconds) =>
        always.IsChecked == true ? 0
        : int.TryParse(seconds.Text, out var value) && value > 0 ? value
        : DefaultTimedSeconds;

    private void UpdateSwatch()
    {
        if (!ColorText.TryNormalize(ColorBox.Text, out var color)) return;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        ColorSwatch.Background = brush;
    }

    private void PickColor()
    {
        using var dialog = new Forms.ColorDialog { FullOpen = true, AnyColor = true };
        if (ColorText.TryNormalize(ColorBox.Text, out var current))
            dialog.Color = System.Drawing.ColorTranslator.FromHtml(current);

        // A janela das configurações fica no topo; sem dono, a caixa de cor nasceria atrás dela
        var owner = new Forms.NativeWindow();
        owner.AssignHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        try
        {
            if (dialog.ShowDialog(owner) == Forms.DialogResult.OK)
                ColorBox.Text = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
        }
        finally
        {
            owner.ReleaseHandle();
        }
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
}
