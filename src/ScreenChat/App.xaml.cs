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
    private readonly ThirdPartyEmotes _emotes = new();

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
        Loc.Use(_config.Language);
        _emotes.Configure(_config.SevenTvEmotes, _config.BetterTtvEmotes);

        _overlay = new OverlayWindow(_config);
        _overlay.SettingsRequested += OpenSettings;
        _overlay.ExitRequested += Quit;
        _overlay.Show();

        _sessions = new ChatSessions(message => Dispatcher.BeginInvoke(() => Receive(message)));
        _sessions.Apply(_config, restartYouTube: false);

        _tray = new TrayIcon(_overlay.ToggleTransparent, _overlay.Hide, ShowOverlay, Quit);
        _hotkeys = new GlobalHotkeys();
        RegisterHotkeys(notify: true);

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

    private void RegisterHotkeys(bool notify)
    {
        if (_hotkeys is null) return;
        _hotkeys.Clear();
        HotkeyLabels.Transparent = _config.TransparentHotkey;

        var failed = new List<string>();
        Register(_config.TransparentHotkey, _overlay.ToggleTransparent);
        Register(_config.FocusHotkey, ToggleFocusMode);

        void Register(string text, Action action)
        {
            if (Hotkey.TryParse(text, out var hotkey) && !_hotkeys.Register(hotkey, action)) failed.Add(text);
        }

        if (failed.Count == 0 || !notify) return;

        var message = Loc.T("Hotkeys.InUse", string.Join(Loc.T("Hotkeys.And"), failed));
        Trace.TraceWarning(message);
        _tray?.Notify(message);
    }

    private void Receive(ChatMessage message)
    {
        // Mensagem de bot ou de usuário ignorado não aparece nem toca o alerta
        if (!_overlay.AddMessage(_emotes.Resolve(message))) return;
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

        _settings = new SettingsWindow(_config.Clone(), SaveSettings, CaptureHotkey);
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        _settings.Activate();
    }

    /// <summary>Enquanto um campo de atalho está em foco, os atalhos globais ficam soltos para serem digitados.</summary>
    private void CaptureHotkey(bool capturing)
    {
        if (capturing) _hotkeys?.Clear();
        else RegisterHotkeys(notify: false);
    }

    private void SaveSettings(AppConfig updated)
    {
        updated.Window = _config.Window;
        _store.Save(updated);

        _config = updated;
        Loc.Use(updated.Language);
        _tray?.Localize();
        _emotes.Configure(updated.SevenTvEmotes, updated.BetterTtvEmotes);
        _overlay.ApplyConfig(updated);
        RegisterHotkeys(notify: true);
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
