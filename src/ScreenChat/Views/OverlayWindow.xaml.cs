using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ScreenChat.Chat;
using ScreenChat.Services;
using static ScreenChat.Services.NativeMethods;
using Forms = System.Windows.Forms;

namespace ScreenChat.Views;

public partial class OverlayWindow : Window
{
    private const int MaxMessages = 200;
    private const double ResizeEdge = 6;

    private static readonly Brush NormalBorder = Frozen("#CC3A3A3A");
    private static readonly Brush StripeBackground = Frozen("#0CFFFFFF");

    private readonly DispatcherTimer _expiration = new() { Interval = TimeSpan.FromSeconds(1) };

    private AppConfig _config;
    private ChatFilter _filter;
    private Brush _normalBackground = Brushes.Black;
    private IntPtr _handle;
    private DateTime _replayAt = DateTime.MinValue;
    private bool _transparent;
    private bool _stripeNext = true;
    private WindowBounds? _beforeMaximize;

    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public OverlayWindow(AppConfig config)
    {
        _config = config;
        _filter = new ChatFilter(config);
        InitializeComponent();

        SettingsButton.Click += (_, _) => SettingsRequested?.Invoke();
        EyeButton.Click += (_, _) => ToggleTransparent();
        MinimizeButton.Click += (_, _) => Hide();
        MaximizeButton.Click += (_, _) => ToggleMaximize();
        CloseWindowButton.Click += (_, _) => ExitRequested?.Invoke();

        // Alt+F4 ou fechamento externo encerra o app salvando a posição
        Closing += (_, e) =>
        {
            e.Cancel = true;
            Dispatcher.BeginInvoke(() => ExitRequested?.Invoke());
        };

        // O Windows pode maximizar ao arrastar até o topo; troca pela área de trabalho
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Maximized) return;
            WindowState = WindowState.Normal;
            if (_beforeMaximize is null) ToggleMaximize();
        };

        _expiration.Tick += (_, _) => ApplyExpiration();
        ApplyConfig(config);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_handle).AddHook(WndProc);

        // Não rouba o foco do jogo; sem ativação o Windows só põe o ícone na barra de tarefas com APPWINDOW
        SetExtendedStyle(WS_EX_TOOLWINDOW, false);
        SetExtendedStyle(WS_EX_NOACTIVATE | WS_EX_APPWINDOW, true);

        if (_config.Window is { } saved && IsOnScreen(saved))
        {
            // Duas vezes: ao mudar de monitor o ajuste de DPI pode redimensionar a primeira
            SetBounds(saved);
            SetBounds(saved);
        }
    }

    /// <returns>false se o filtro de bots e usuários escondeu a mensagem.</returns>
    public bool AddMessage(ChatMessage message)
    {
        if (_filter.Blocks(message)) return false;

        var view = new MessageView(message, _config) { Tag = _stripeNext };
        _stripeNext = !_stripeNext;
        Paint(view);

        Messages.Children.Add(view);
        while (Messages.Children.Count > MaxMessages) Messages.Children.RemoveAt(0);

        ScrollToEndLater();
        return true;
    }

    public void ApplyConfig(AppConfig config)
    {
        SettingsButton.ToolTip = Loc.T("Overlay.Settings");
        EyeButton.ToolTip = Loc.T("Overlay.Transparent", config.TransparentHotkey);
        MinimizeButton.ToolTip = Loc.T("Overlay.MinimizeToTray");
        UpdateMaximizeButton();

        _config = config;
        _filter = new ChatFilter(config);
        _normalBackground = BackgroundBrush(config);
        if (!_transparent) Frame.Background = _normalBackground;

        // Recria as linhas para a fonte nova valer também nas mensagens antigas,
        // tira as de quem passou a ser ignorado e refaz as faixas alternadas
        var kept = Messages.Children.Cast<MessageView>()
            .Select(view => view.Message)
            .Where(message => !_filter.Blocks(message))
            .ToList();

        Messages.Children.Clear();
        _stripeNext = true;
        foreach (var message in kept)
        {
            var view = new MessageView(message, config) { Tag = _stripeNext };
            _stripeNext = !_stripeNext;
            Paint(view);
            Messages.Children.Add(view);
        }

        _expiration.IsEnabled = config.MessageDuration > 0 || config.SystemMessageDuration > 0;
        ApplyExpiration();
        ScrollToEndLater();
    }

    /// <summary>Modo transparente: só as mensagens aparecem e os cliques passam para o jogo.</summary>
    public void ToggleTransparent()
    {
        _transparent = !_transparent;

        Frame.Background = _transparent ? Brushes.Transparent : _normalBackground;
        Frame.BorderBrush = _transparent ? Brushes.Transparent : NormalBorder;
        Header.Opacity = _transparent ? 0 : 1;
        Scroller.VerticalScrollBarVisibility = _transparent ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;

        foreach (MessageView view in Messages.Children) Paint(view);

        SetExtendedStyle(WS_EX_TRANSPARENT, _transparent);
        BringToTop();
        ScrollToEndLater();
    }

    public void ShowOverlay()
    {
        Show();
        // Pode ter sido minimizada pela barra de tarefas
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        BringToTop();
        ScrollToEndLater();
    }

    /// <summary>Reexibe as mensagens expiradas pelo tempo configurado.</summary>
    public void Replay()
    {
        _replayAt = DateTime.UtcNow;
        ApplyExpiration();
        ScrollToEndLater();
    }

    /// <summary>Posição e tamanho em pixels; se maximizada, os de antes de maximizar.</summary>
    public WindowBounds? GetBounds()
    {
        if (_beforeMaximize is not null) return _beforeMaximize;
        if (_handle == IntPtr.Zero || !GetWindowRect(_handle, out var rect)) return null;

        return new WindowBounds(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private void SetBounds(WindowBounds bounds) =>
        SetWindowPos(_handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
            SWP_NOZORDER | SWP_NOACTIVATE);

    private static bool IsOnScreen(WindowBounds bounds)
    {
        // O cabeçalho precisa estar alcançável (um monitor pode ter sido desconectado)
        var header = new System.Drawing.Rectangle(bounds.X, bounds.Y, bounds.Width, 32);
        return bounds is { Width: > 0, Height: > 0 } &&
               Forms.Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(header));
    }

    private void ToggleMaximize()
    {
        if (_beforeMaximize is { } previous)
        {
            _beforeMaximize = null;
            SetBounds(previous);
        }
        else
        {
            var current = GetBounds();
            var area = Forms.Screen.FromHandle(_handle).WorkingArea;
            SetBounds(new WindowBounds(area.X, area.Y, area.Width, area.Height));
            _beforeMaximize = current;
        }

        UpdateMaximizeButton();
        ScrollToEndLater();
    }

    private void UpdateMaximizeButton()
    {
        MaximizeButton.Content = _beforeMaximize is null ? "" : "";
        MaximizeButton.ToolTip = Loc.T(_beforeMaximize is null ? "Overlay.Maximize" : "Overlay.Restore");
    }

    private void ApplyExpiration()
    {
        var now = DateTime.UtcNow;

        foreach (MessageView view in Messages.Children)
        {
            var seconds = view.Message.IsSystem ? _config.SystemMessageDuration : _config.MessageDuration;
            var duration = TimeSpan.FromSeconds(seconds);
            var since = view.Message.Timestamp > _replayAt ? view.Message.Timestamp : _replayAt;
            view.Visibility = duration == TimeSpan.Zero || now - since < duration
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void Paint(MessageView view) =>
        view.Background = !_transparent && view.Tag is true ? StripeBackground : Brushes.Transparent;

    private void ScrollToEndLater() =>
        Dispatcher.BeginInvoke(Scroller.ScrollToEnd, DispatcherPriority.Loaded);

    private void BringToTop()
    {
        if (_handle != IntPtr.Zero)
            SetWindowPos(_handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private void SetExtendedStyle(long flags, bool enabled)
    {
        if (_handle == IntPtr.Zero) return;

        var style = GetWindowLongPtr(_handle, GWL_EXSTYLE).ToInt64();
        style = enabled ? style | flags : style & ~flags;
        SetWindowLongPtr(_handle, GWL_EXSTYLE, new IntPtr(style));
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case WM_MOUSEACTIVATE:
                handled = true;
                return MA_NOACTIVATE;

            case WM_NCHITTEST:
                handled = true;
                return HitTest(lParam);

            case WM_NCLBUTTONDBLCLK when wParam.ToInt64() == HTCAPTION:
                handled = true;
                ToggleMaximize();
                break;

            case WM_MOVING:
            case WM_SIZING:
                // Janela sem ativação não acompanha o mouse sozinha durante o arraste
                var rect = Marshal.PtrToStructure<RECT>(lParam);
                SetWindowPos(hwnd, IntPtr.Zero, rect.Left, rect.Top, rect.Right - rect.Left,
                    rect.Bottom - rect.Top, SWP_NOZORDER | SWP_NOACTIVATE);
                if (_beforeMaximize is not null)
                {
                    _beforeMaximize = null;
                    UpdateMaximizeButton();
                }
                break;

            case WM_EXITSIZEMOVE:
                ScrollToEndLater();
                break;
        }

        return IntPtr.Zero;
    }

    /// <summary>Diz ao Windows onde a janela sem borda pode ser arrastada e redimensionada.</summary>
    private int HitTest(IntPtr lParam)
    {
        var packed = lParam.ToInt64();
        var point = PointFromScreen(new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF)));

        var left = point.X < ResizeEdge;
        var right = point.X >= ActualWidth - ResizeEdge;
        var top = point.Y < ResizeEdge;
        var bottom = point.Y >= ActualHeight - ResizeEdge;

        if (top && left) return HTTOPLEFT;
        if (top && right) return HTTOPRIGHT;
        if (bottom && left) return HTBOTTOMLEFT;
        if (bottom && right) return HTBOTTOMRIGHT;
        if (left) return HTLEFT;
        if (right) return HTRIGHT;
        if (top) return HTTOP;
        if (bottom) return HTBOTTOM;

        return point.Y < Header.ActualHeight && !IsButton(InputHitTest(point) as DependencyObject)
            ? HTCAPTION
            : HTCLIENT;
    }

    private static bool IsButton(DependencyObject? element)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ButtonBase) return true;
        }

        return false;
    }

    /// <summary>Cor e opacidade escolhidas nas configurações, como pincel do fundo da janela normal.</summary>
    private static Brush BackgroundBrush(AppConfig config)
    {
        var color = (Color)ColorConverter.ConvertFromString(config.BackgroundColor);
        color.A = (byte)Math.Round(config.BackgroundOpacity * 255 / 100.0);

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
