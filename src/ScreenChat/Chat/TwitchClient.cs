using System.Diagnostics;
using ScreenChat.Services;

namespace ScreenChat.Chat;

/// <summary>Leitura anônima do chat da Twitch por IRC sobre WebSocket.</summary>
public static class TwitchClient
{
    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    public static async Task RunAsync(string channelInput, Action<ChatMessage> emit, CancellationToken ct)
    {
        var channel = ChannelName.Twitch(channelInput);
        if (channel.Length == 0) return;

        void Status(string color, string text) =>
            emit(ChatMessage.System(ChatPlatform.Twitch, "CONEXÃO", color, text));

        Status("#3DDC63", "...CONECTANDO");

        var connectedBefore = false;
        var warnedFailure = false;

        while (!ct.IsCancellationRequested)
        {
            using var connection = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                using var socket = WebSocketExtensions.CreateSocket();
                await socket.ConnectAsync(new Uri("wss://irc-ws.chat.twitch.tv:443"), ct);

                await socket.SendTextAsync("CAP REQ :twitch.tv/tags twitch.tv/commands", ct);
                await socket.SendTextAsync("PASS SCHMOOPIIE", ct);
                await socket.SendTextAsync($"NICK justinfan{Random.Shared.Next(10000, 99999)}", ct);
                await socket.SendTextAsync($"JOIN #{channel}", ct);

                var joined = false;

                // Canal inexistente não gera erro: o JOIN simplesmente fica sem resposta
                _ = Task.Delay(JoinTimeout, connection.Token).ContinueWith(
                    _ =>
                    {
                        if (!Volatile.Read(ref joined)) Status("#FF4D4D", $"O canal {channel} não foi encontrado");
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnRanToCompletion,
                    TaskScheduler.Default);

                var reconnect = false;
                while (!reconnect && await socket.ReceiveTextAsync(ct) is { } frame)
                {
                    foreach (var raw in frame.Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
                    {
                        var line = TwitchParser.ParseLine(raw);
                        switch (line.Command)
                        {
                            case "PING":
                                await socket.SendTextAsync($"PONG :{line.Parameters.FirstOrDefault()}", ct);
                                break;

                            case "ROOMSTATE" when !joined:
                                Volatile.Write(ref joined, true);
                                warnedFailure = false;
                                if (connectedBefore)
                                {
                                    Status("#3DDC63", $"Reconectado ao chat de \"{channel}\"");
                                    break;
                                }

                                connectedBefore = true;
                                Status("#3DDC63",
                                    $"Conectado ao chat de \"{channel}\" Esconder/aparecer a janela com {HotkeyLabels.Transparent}");
                                emit(ChatMessage.System(ChatPlatform.Twitch, "AJUDA", "#FFA500",
                                    $"para esconder a janela (Esconder / aparecer) use \"{HotkeyLabels.Transparent}\""));
                                break;

                            case "RECONNECT":
                                reconnect = true;
                                break;

                            case "PRIVMSG":
                                if (TwitchParser.ToMessage(line) is { } message) emit(message);
                                break;
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                Trace.TraceWarning($"Twitch: {error.Message}");
            }
            finally
            {
                connection.Cancel();
            }

            if (ct.IsCancellationRequested) return;

            if (!warnedFailure)
            {
                warnedFailure = true;
                Status("#FF4D4D", "Conexão com a Twitch perdida. Reconectando...");
            }

            try { await Task.Delay(RetryDelay, ct); }
            catch (OperationCanceledException) { return; }
        }
    }
}
