using System.Diagnostics;
using System.Text.Json;
using ScreenChat.Chat;

namespace ScreenChat.Services;

public sealed record WindowBounds(int X, int Y, int Width, int Height);

public sealed class AppConfig
{
    public string TwitchChannel { get; set; } = "";
    public string KickSlug { get; set; } = "";
    public string YouTubeChannel { get; set; } = "";
    public string TikTokChannel { get; set; } = "";

    /// <summary>"pt" ou "en".</summary>
    public string Language { get; set; } = Loc.DetectDefault();

    public double FontSize { get; set; } = 16;
    public int FontWeight { get; set; } = 700;

    /// <summary>Cor do fundo da janela normal, em "#RRGGBB".</summary>
    public string BackgroundColor { get; set; } = DefaultBackground;

    /// <summary>Opacidade do fundo, de 0 a 100.</summary>
    public int BackgroundOpacity { get; set; } = 95;

    /// <summary>Troca o logo da plataforma por um círculo na cor dela.</summary>
    public bool PlatformColorDot { get; set; }

    /// <summary>Segundos que cada mensagem dos espectadores fica na tela; 0 = sempre visível.</summary>
    public int MessageDuration { get; set; }

    /// <summary>Segundos que cada aviso do app fica na tela; 0 = sempre visível.</summary>
    public int SystemMessageDuration { get; set; }

    public bool SevenTvEmotes { get; set; } = true;
    public bool BetterTtvEmotes { get; set; } = true;

    /// <summary>Nomes cujas mensagens não aparecem (bots).</summary>
    public List<string> IgnoredBots { get; set; } = [.. BotList.Defaults];

    /// <summary>Nomes de pessoas cujas mensagens não aparecem.</summary>
    public List<string> IgnoredUsers { get; set; } = [];

    /// <summary>"none", "alert1" ou "alert2".</summary>
    public string AlertSound { get; set; } = "none";

    /// <summary>Atalho do modo transparente, ex.: "Ctrl + Alt + A".</summary>
    public string TransparentHotkey { get; set; } = Hotkey.DefaultTransparent.ToString();

    /// <summary>Atalho do Modo Foco: esconde o chat e silencia o alerta.</summary>
    public string FocusHotkey { get; set; } = Hotkey.DefaultFocus.ToString();

    /// <summary>Em pixels da tela; null até a janela ser fechada pela primeira vez.</summary>
    public WindowBounds? Window { get; set; }

    public const string DefaultBackground = "#0B0B0B";

    public AppConfig Clone()
    {
        var copy = (AppConfig)MemberwiseClone();
        copy.IgnoredBots = [.. IgnoredBots];
        copy.IgnoredUsers = [.. IgnoredUsers];
        return copy;
    }
}

public sealed class ConfigStore(string? directory = null)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _path = Path.Combine(
        directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Screen Chat"),
        "config.json");

    public AppConfig Load()
    {
        try
        {
            if (File.Exists(_path))
                return Sanitize(JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(_path)) ?? new AppConfig());
        }
        catch (Exception error)
        {
            Trace.TraceWarning($"Configuração inválida, usando o padrão: {error.Message}");
        }

        return new AppConfig();
    }

    public void Save(AppConfig config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

        // Grava num temporário e troca, para uma queda no meio não corromper o arquivo
        var temporary = _path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(config, Options));
        File.Move(temporary, _path, overwrite: true);
    }

    private static AppConfig Sanitize(AppConfig config)
    {
        config.TwitchChannel ??= "";
        config.KickSlug ??= "";
        config.YouTubeChannel ??= "";
        config.TikTokChannel ??= "";
        config.Language = Loc.Normalize(config.Language);
        config.BackgroundColor = ColorText.TryNormalize(config.BackgroundColor, out var background)
            ? background
            : AppConfig.DefaultBackground;
        config.BackgroundOpacity = Math.Clamp(config.BackgroundOpacity, 0, 100);
        config.SystemMessageDuration = Math.Max(0, config.SystemMessageDuration);
        config.IgnoredBots = ChatFilter.NormalizeNames(config.IgnoredBots ?? [.. BotList.Defaults]);
        config.IgnoredUsers = ChatFilter.NormalizeNames(config.IgnoredUsers ?? []);
        config.AlertSound ??= "none";
        config.FontSize = Math.Clamp(config.FontSize, 10, 24);
        config.FontWeight = Math.Clamp(config.FontWeight, 300, 700);
        config.MessageDuration = Math.Max(0, config.MessageDuration);

        // Texto inválido ou os dois iguais: volta ao padrão
        var transparent = Hotkey.TryParse(config.TransparentHotkey, out var t) ? t : Hotkey.DefaultTransparent;
        var focus = Hotkey.TryParse(config.FocusHotkey, out var f) ? f : Hotkey.DefaultFocus;
        if (transparent == focus) (transparent, focus) = (Hotkey.DefaultTransparent, Hotkey.DefaultFocus);

        // Quem nunca mudou os atalhos ganha os padrões novos; quem personalizou fica como está
        if (transparent == Hotkey.OldDefaultTransparent && focus == Hotkey.OldDefaultFocus)
            (transparent, focus) = (Hotkey.DefaultTransparent, Hotkey.DefaultFocus);
        config.TransparentHotkey = transparent.ToString();
        config.FocusHotkey = focus.ToString();
        return config;
    }
}
