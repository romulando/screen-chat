using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ScreenChat.Chat;

/// <summary>Chat da Kick: busca o ID do chatroom e assina o canal no Pusher.</summary>
public static class KickClient
{
    private const string NegotiationUrl = "https://web.kick.com/api/v1/realtime/connection";

    // Usados só se a consulta falhar; a Kick já trocou a chave uma vez (outubro de 2026)
    private const string FallbackKey = "34bf7a0ff419a2a775b9";
    private const string FallbackCluster = "us2";

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    public static async Task RunAsync(string slugInput, Action<ChatMessage> emit, CancellationToken ct)
    {
        var slug = ChannelName.Kick(slugInput);
        if (slug.Length == 0) return;

        void Status(string text) =>
            emit(ChatMessage.System(ChatPlatform.Kick, "Kick-connect", "#52FB17", text));

        Status($"Conectando com o canal \"{slug}\"...");

        long? chatroomId = null;
        var warnedFailure = false;

        while (!ct.IsCancellationRequested)
        {
            var delay = ReconnectDelay;
            try
            {
                chatroomId ??= await GetChatroomIdAsync(slug, ct);

                if (chatroomId is null)
                {
                    if (!warnedFailure) Status($"Canal \"{slug}\" não encontrado na Kick");
                    warnedFailure = true;
                    delay = RetryDelay;
                }
                else
                {
                    await ListenAsync(chatroomId.Value, emit, () =>
                    {
                        warnedFailure = false;
                        Status($"Conectado ao chat do canal \"{slug}\"");
                    }, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                Trace.TraceWarning($"Kick: {error.Message}");
                if (!warnedFailure) Status($"Sem conexão com a Kick (\"{slug}\"). Tentando novamente...");
                warnedFailure = true;
            }

            try { await Task.Delay(delay, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static async Task<long?> GetChatroomIdAsync(string slug, CancellationToken ct)
    {
        using var response = await Http.Client.GetAsync(
            $"https://kick.com/api/v1/channels/{Uri.EscapeDataString(slug)}", ct);

        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.TryGetProperty("chatroom", out var chatroom) &&
               chatroom.TryGetProperty("id", out var id)
            ? id.GetInt64()
            : null;
    }

    /// <summary>Pergunta à Kick qual é a chave atual do Pusher, como o site faz.</summary>
    private static async Task<(string Key, string Cluster)> GetPusherCredentialsAsync(CancellationToken ct)
    {
        try
        {
            using var response = await Http.Client.PostAsJsonAsync(NegotiationUrl, new
            {
                client = new { id = Guid.NewGuid(), type = "web" },
                capabilities = new { accepted_providers = new[] { new { provider = "pusher" } } }
            }, ct);
            response.EnsureSuccessStatusCode();

            return KickParser.ReadPusherCredentials(await response.Content.ReadAsStringAsync(ct))
                   ?? (FallbackKey, FallbackCluster);
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            Trace.TraceWarning($"Kick (chave do Pusher): {error.Message}");
            return (FallbackKey, FallbackCluster);
        }
    }

    private static async Task ListenAsync(
        long chatroomId, Action<ChatMessage> emit, Action onSubscribed, CancellationToken ct)
    {
        var (key, cluster) = await GetPusherCredentialsAsync(ct);

        using var socket = WebSocketExtensions.CreateSocket();
        await socket.ConnectAsync(new Uri(
            $"wss://ws-{cluster}.pusher.com/app/{key}?protocol=7&client=js&version=8.4.0&flash=false"), ct);

        while (await socket.ReceiveTextAsync(ct) is { } frame)
        {
            using var document = JsonDocument.Parse(frame);
            var name = document.RootElement.GetProperty("event").GetString();

            switch (name)
            {
                case "pusher:connection_established":
                    await socket.SendTextAsync(JsonSerializer.Serialize(new
                    {
                        @event = "pusher:subscribe",
                        data = new { auth = "", channel = $"chatrooms.{chatroomId}.v2" }
                    }), ct);
                    break;

                case "pusher_internal:subscription_succeeded":
                    onSubscribed();
                    break;

                case "pusher:ping":
                    await socket.SendTextAsync("""{"event":"pusher:pong","data":{}}""", ct);
                    break;

                case "pusher:error":
                    Trace.TraceWarning($"Kick (Pusher): {frame}");
                    return;

                case @"App\Events\ChatMessageEvent":
                    if (document.RootElement.GetProperty("data").GetString() is { } data &&
                        KickParser.ToMessage(data) is { } message)
                        emit(message);
                    break;
            }
        }
    }
}
