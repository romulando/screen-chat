using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using ScreenChat.Chat;
using ScreenChat.Services;
using ScreenChat.Views;

namespace ScreenChat;

public partial class App : Application
{
    private readonly EventWaitHandle _showSignal;
    private readonly ConfigStore _store = new();
    private readonly AlertPlayer _alert = new();

    private AppConfig _config = new();
    private OverlayWindow _overlay = null!;
    private SettingsWindow? _settings;
    private ChatSessions _sessions = null!;
    private TrayIcon? _tray;
    private GlobalHotkeys? _hotkeys;
    private RegisteredWaitHandle? _showWait;

    public App(EventWaitHandle showSignal) => _showSignal = showSignal;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnUnhandledException;

        _config = _store.Load();

        _overlay = new OverlayWindow(_config);
        _overlay.SettingsRequested += OpenSettings;
        _overlay.ExitRequested += Quit;
        _overlay.Show();

        _sessions = new ChatSessions(message => Dispatcher.BeginInvoke(() => Receive(message)));
        _sessions.Apply(_config, restartYouTube: false);

        _tray = new TrayIcon(_overlay.ToggleTransparent, _overlay.Hide, ShowOverlay, Quit);
        RegisterHotkeys();

        // Abriram o app de novo: traz a janela existente para a frente
        _showWait = ThreadPool.RegisterWaitForSingleObject(
            _showSignal, (_, _) => Dispatcher.BeginInvoke(ShowOverlay), null, Timeout.Infinite, false);

        _ = Updater.CheckAsync(SaveWindowBounds);
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        SaveWindowBounds();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWait?.Unregister(null);
        _sessions?.Dispose();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        base.OnExit(e);
    }

    private void RegisterHotkeys()
    {
        _hotkeys = new GlobalHotkeys();

        var failed = new List<string>();
        if (!_hotkeys.Register('H', _overlay.ToggleTransparent)) failed.Add("Ctrl + Alt + H");
        if (!_hotkeys.Register('A', ToggleFocusMode)) failed.Add("Ctrl + Alt + A");

        if (failed.Count == 0) return;

        var message = $"Atalho em uso por outro programa: {string.Join(" e ", failed)}";
        Trace.TraceWarning(message);
        _tray?.Notify(message);
    }

    private void Receive(ChatMessage message)
    {
        _overlay.AddMessage(message);
        if (!message.IsSystem) _alert.Play(_config.AlertSound);
    }

    /// <summary>Reabrir também devolve o som cortado pelo modo foco.</summary>
    private void ShowOverlay()
    {
        _alert.Muted = false;
        _overlay.ShowOverlay();
    }

    /// <summary>Modo foco: some com o chat inteiro e silencia o alerta.</summary>
    private void ToggleFocusMode()
    {
        if (_overlay.IsVisible)
        {
            _alert.Muted = true;
            _alert.Stop();
            _overlay.Hide();
            return;
        }

        ShowOverlay();
        // Ao voltar, o chat mostra de novo as mensagens que já expiraram
        _overlay.Replay();
    }

    private void OpenSettings()
    {
        if (_settings != null)
        {
            _settings.Activate();
            return;
        }

        _settings = new SettingsWindow(_config.Clone(), SaveSettings);
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    private void SaveSettings(AppConfig updated)
    {
        updated.Window = _config.Window;
        _store.Save(updated);

        _config = updated;
        _overlay.ApplyConfig(updated);
        // Salvar o mesmo canal do YouTube também reconecta
        _sessions.Apply(updated, restartYouTube: true);
    }

    private void SaveWindowBounds()
    {
        try
        {
            _config.Window = _overlay.GetBounds() ?? _config.Window;
            _store.Save(_config);
        }
        catch (Exception error)
        {
            Trace.TraceWarning($"Não foi possível salvar a posição: {error.Message}");
        }
    }

    private void Quit()
    {
        SaveWindowBounds();
        Shutdown();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Um erro de exibição não pode derrubar o chat no meio da transmissão
        Trace.TraceError(e.Exception.ToString());
        e.Handled = _overlay is { IsLoaded: true };
    }
}
