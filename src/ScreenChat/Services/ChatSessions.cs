using System.Diagnostics;
using ScreenChat.Chat;

namespace ScreenChat.Services;

/// <summary>Mantém uma conexão por plataforma e reconecta quando o canal muda.</summary>
/// <param name="emit">Recebe as mensagens na thread da conexão.</param>
public sealed class ChatSessions(Action<ChatMessage> emit) : IDisposable
{
    private readonly Dictionary<ChatPlatform, (string Channel, CancellationTokenSource Cancel)> _sessions = [];

    public void Apply(AppConfig config, bool restartYouTube)
    {
        Update(ChatPlatform.Twitch, config.TwitchChannel, TwitchClient.RunAsync, restart: false);
        Update(ChatPlatform.Kick, config.KickSlug, KickClient.RunAsync, restart: false);
        Update(ChatPlatform.YouTube, config.YouTubeChannel, YouTubeClient.RunAsync, restartYouTube);
        Update(ChatPlatform.TikTok, config.TikTokChannel, TikTokClient.RunAsync, restart: false);
    }

    private void Update(
        ChatPlatform platform,
        string channel,
        Func<string, Action<ChatMessage>, CancellationToken, Task> run,
        bool restart)
    {
        channel = channel.Trim();

        if (_sessions.TryGetValue(platform, out var session))
        {
            if (session.Channel == channel && !restart) return;

            session.Cancel.Cancel();
            _sessions.Remove(platform);
        }

        if (channel.Length == 0) return;

        var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        _sessions[platform] = (channel, cancel);

        _ = Task.Run(async () =>
        {
            try
            {
                await run(channel, message =>
                {
                    if (!token.IsCancellationRequested) emit(message);
                }, token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                Trace.TraceError($"{platform}: {error}");
            }
        });
    }

    public void Dispose()
    {
        foreach (var session in _sessions.Values) session.Cancel.Cancel();
        _sessions.Clear();
    }
}
