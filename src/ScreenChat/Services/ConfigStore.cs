using System.Diagnostics;
using System.Text.Json;

namespace ScreenChat.Services;

public sealed record WindowBounds(int X, int Y, int Width, int Height);

public sealed class AppConfig
{
    public string TwitchChannel { get; set; } = "";
    public string KickSlug { get; set; } = "";
    public string YouTubeChannel { get; set; } = "";
    public double FontSize { get; set; } = 16;
    public int FontWeight { get; set; } = 700;

    /// <summary>Segundos que cada mensagem fica na tela; 0 = sempre visível.</summary>
    public int MessageDuration { get; set; }

    /// <summary>"none", "alert1" ou "alert2".</summary>
    public string AlertSound { get; set; } = "none";

    /// <summary>Em pixels da tela; null até a janela ser fechada pela primeira vez.</summary>
    public WindowBounds? Window { get; set; }

    public AppConfig Clone() => (AppConfig)MemberwiseClone();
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
        config.AlertSound ??= "none";
        config.FontSize = Math.Clamp(config.FontSize, 10, 24);
        config.FontWeight = Math.Clamp(config.FontWeight, 300, 700);
        config.MessageDuration = Math.Max(0, config.MessageDuration);
        return config;
    }
}
