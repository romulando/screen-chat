using System.Windows.Media;

namespace ScreenChat.Services;

/// <summary>Som de alerta de nova mensagem. Usar apenas na thread da interface.</summary>
public sealed class AlertPlayer
{
    private readonly MediaPlayer _player = new() { Volume = 0.6 };
    private long _lastPlayed;
    private string? _loaded;

    public bool Muted { get; set; }

    public void Play(string sound)
    {
        var file = sound switch
        {
            "alert1" => "alert-1.wav",
            "alert2" => "alert-2.wav",
            _ => null
        };

        // Várias mensagens chegando juntas tocam o alerta uma vez só
        if (file is null || Muted || Environment.TickCount64 - _lastPlayed < 250) return;
        _lastPlayed = Environment.TickCount64;

        if (_loaded != file)
        {
            _player.Open(new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", file)));
            _loaded = file;
        }

        _player.Stop();
        _player.Play();
    }

    public void Stop() => _player.Stop();
}
