using System.Windows.Input;

namespace ScreenChat.Services;

/// <summary>Combinação de teclas de um atalho global, gravada na configuração como "Ctrl + Alt + A".</summary>
public sealed record Hotkey(ModifierKeys Modifiers, Key Key)
{
    public static readonly Hotkey DefaultTransparent = new(ModifierKeys.Control | ModifierKeys.Alt, Key.A);
    public static readonly Hotkey DefaultFocus = new(ModifierKeys.Control | ModifierKeys.Alt, Key.F);

    // Padrões até a 1.1.2: configuração que ainda tem exatamente estes passa para os novos
    internal static readonly Hotkey OldDefaultTransparent = new(ModifierKeys.Control | ModifierKeys.Alt, Key.H);
    internal static readonly Hotkey OldDefaultFocus = new(ModifierKeys.Control | ModifierKeys.Alt, Key.A);

    /// <summary>Exige Ctrl ou Alt (ou uma tecla F), para uma letra solta não ser roubada do jogo.</summary>
    public static bool IsValid(ModifierKeys modifiers, Key key)
    {
        if (key is Key.None or Key.System or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return false;

        if (modifiers.HasFlag(ModifierKeys.Windows)) return false;

        return (modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0 || key is >= Key.F1 and <= Key.F24;
    }

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = DefaultTransparent;
        var parts = (text ?? "").Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        var modifiers = ModifierKeys.None;
        foreach (var part in parts[..^1])
        {
            var modifier = part.ToUpperInvariant() switch
            {
                "CTRL" => ModifierKeys.Control,
                "ALT" => ModifierKeys.Alt,
                "SHIFT" => ModifierKeys.Shift,
                _ => ModifierKeys.None
            };
            if (modifier == ModifierKeys.None) return false;
            modifiers |= modifier;
        }

        var name = parts[^1];
        if (name.Length == 1 && char.IsAsciiDigit(name[0])) name = "D" + name;
        else if (name.StartsWith("Num ", StringComparison.OrdinalIgnoreCase)) name = "NumPad" + name[4..];
        else if (char.IsAsciiDigit(name[0])) return false;

        if (!Enum.TryParse<Key>(name, ignoreCase: true, out var key) || !IsValid(modifiers, key)) return false;

        hotkey = new Hotkey(modifiers, key);
        return true;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");

        parts.Add(Key switch
        {
            >= Key.D0 and <= Key.D9 => ((int)(Key - Key.D0)).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => $"Num {(int)(Key - Key.NumPad0)}",
            _ => Key.ToString()
        });

        return string.Join(" + ", parts);
    }
}

/// <summary>Atalho atual do Modo Foco (esconde e mostra a janela), citado nas mensagens de ajuda do chat.</summary>
public static class HotkeyLabels
{
    public static volatile string Focus = Hotkey.DefaultFocus.ToString();
}
