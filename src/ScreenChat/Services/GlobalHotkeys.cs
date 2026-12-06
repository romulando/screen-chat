using System.Windows.Input;
using System.Windows.Interop;

namespace ScreenChat.Services;

/// <summary>Atalhos que funcionam mesmo com o jogo em foco.</summary>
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
    public bool Register(Hotkey hotkey, Action action)
    {
        var id = _actions.Count == 0 ? 1 : _actions.Keys.Max() + 1;
        var registered = NativeMethods.RegisterHotKey(
            _source.Handle,
            id,
            // ModifierKeys usa os mesmos valores de MOD_ALT, MOD_CONTROL e MOD_SHIFT
            (uint)hotkey.Modifiers | NativeMethods.MOD_NOREPEAT,
            (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key));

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

    /// <summary>Libera todos os atalhos (para registrar outros ou capturar uma combinação nova).</summary>
    public void Clear()
    {
        foreach (var id in _actions.Keys) NativeMethods.UnregisterHotKey(_source.Handle, id);
        _actions.Clear();
    }

    public void Dispose()
    {
        Clear();
        _source.Dispose();
    }
}
