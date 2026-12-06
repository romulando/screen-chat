using ScreenChat.Services;
using System.Diagnostics;
using System.Net.Http.Json;

namespace ScreenChat.Chat;

/// <summary>Chat do YouTube sem API key, usando os mesmos endpoints da página.</summary>
public static class YouTubeClient
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    public static async Task RunAsync(string channelInput, Action<ChatMessage> emit, CancellationToken ct)
    {
        var path = ChannelName.YouTubePath(channelInput);
        if (path.Length == 0) return;

        var label = channelInput.Trim();

        void Status(string text) =>
            emit(ChatMessage.System(ChatPlatform.YouTube, "YouTube-connect", "#FF4D4D", text));

        Status(Loc.T("Status.YouTubeConnecting", label));

        var warnedFailure = false;
        var seen = new HashSet<string>();
        var order = new Queue<string>();

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var page = await FindChatAsync(path, ct);
                if (page != null)
                {
                    warnedFailure = false;
                    Status(Loc.T("Status.YouTubeConnected", label));
                    await PollAsync(page, message =>
                    {
                        if (!seen.Add(message.Id)) return;

                        order.Enqueue(message.Id);
                        if (order.Count > 2000) seen.Remove(order.Dequeue());
                        emit(message.Message);
                    }, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                Trace.TraceWarning($"YouTube: {error.Message}");
            }

            if (ct.IsCancellationRequested) return;

            // Avisa só na primeira falha para não encher o chat a cada tentativa
            if (!warnedFailure)
            {
                warnedFailure = true;
                Status(Loc.T("Status.YouTubeOffline", label, RetryDelay.TotalSeconds));
            }

            try { await Task.Delay(RetryDelay, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static async Task<YouTubeChatPage?> FindChatAsync(string path, CancellationToken ct)
    {
        var live = await Http.Client.GetStringAsync($"https://www.youtube.com/{path}/live", ct);
        var videoId = YouTubeParser.FindLiveVideoId(live);
        if (videoId is null) return null;

        var chat = await Http.Client.GetStringAsync(
            $"https://www.youtube.com/live_chat?is_popout=1&v={videoId}", ct);
        return YouTubeParser.ParseChatPage(chat);
    }

    /// <summary>Consulta o chat até a live acabar, seguindo o token devolvido a cada resposta.</summary>
    private static async Task PollAsync(
        YouTubeChatPage page, Action<(string Id, ChatMessage Message)> emit, CancellationToken ct)
    {
        var url = $"https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?key={page.ApiKey}&prettyPrint=false";
        var continuation = page.Continuation;
        var failures = 0;

        while (!ct.IsCancellationRequested)
        {
            YouTubeBatch batch;
            try
            {
                using var response = await Http.Client.PostAsJsonAsync(url, new
                {
                    context = new
                    {
                        client = new { clientName = "WEB", clientVersion = page.ClientVersion, hl = "pt", gl = "BR" }
                    },
                    continuation
                }, ct);
                response.EnsureSuccessStatusCode();
                batch = YouTubeParser.ParseBatch(await response.Content.ReadAsStringAsync(ct));
                failures = 0;
            }
            catch (Exception error) when (!ct.IsCancellationRequested && ++failures < 5)
            {
                Trace.TraceWarning($"YouTube: {error.Message}");
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
                continue;
            }

            foreach (var message in batch.Messages) emit(message);

            if (batch.Continuation is null) return;
            continuation = batch.Continuation;

            await Task.Delay(Math.Clamp(batch.TimeoutMs, 1000, 2000), ct);
        }
    }
}
