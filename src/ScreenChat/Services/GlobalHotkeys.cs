using System.Windows.Interop;

namespace ScreenChat.Services;

/// <summary>Atalhos Ctrl+Alt+tecla que funcionam mesmo com o jogo em foco.</summary>
public sealed class GlobalHotkeys : IDisposable
{
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = [];

    public GlobalHotkeys()
    {
        _source = new HwndSource(new HwndSourceParameters("ScreenChatHotkeys")
        {
            ParentWindow = NativeMethods.HWND_MESSAGE,
            WindowStyle = 0
        });
        _source.AddHook(WndProc);
    }

    /// <summary>Devolve false se outro programa já usa o atalho.</summary>
    public bool Register(char key, Action action)
    {
        var id = _actions.Count + 1;
        var registered = NativeMethods.RegisterHotKey(
            _source.Handle,
            id,
            NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT,
            char.ToUpperInvariant(key));

        if (registered) _actions[id] = action;
        return registered;
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == NativeMethods.WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            handled = true;
            action();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        foreach (var id in _actions.Keys) NativeMethods.UnregisterHotKey(_source.Handle, id);
        _source.Dispose();
    }
}
