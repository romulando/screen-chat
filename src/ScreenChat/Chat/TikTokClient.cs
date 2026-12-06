using System.Diagnostics;
using ScreenChat.Services;
using TikTokLiveSharp.Client;

namespace ScreenChat.Chat;

/// <summary>Chat de uma live do TikTok pela biblioteca TikTokLiveSharp (assinatura pelo Euler Stream).</summary>
public static class TikTokClient
{
    private const string NameColor = "#5EA1FF";

    // Espaçado para não esbarrar no limite de conexões por hora do serviço de assinatura
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(60);

    public static async Task RunAsync(string channelInput, Action<ChatMessage> emit, CancellationToken ct)
    {
        var user = ChannelName.TikTok(channelInput);
        if (user.Length == 0) return;

        void Status(string color, string text) =>
            emit(ChatMessage.System(ChatPlatform.TikTok, "TikTok", color, text));

        Status("#3DDC63", Loc.T("Status.Connecting", user));

        var warnedFailure = false;

        while (!ct.IsCancellationRequested)
        {
            Exception? failure = null;
            var client = new TikTokLiveClient(user, logDebug: false);

            client.OnConnected += (_, connected) =>
            {
                if (!connected) return;
                warnedFailure = false;
                Status("#3DDC63", Loc.T("Status.Connected", user));
            };

            client.OnChatMessage += (_, chat) =>
            {
                if (ct.IsCancellationRequested || ToMessage(chat.Sender?.NickName, chat.Sender?.UniqueId, chat.Message)
                        is not { } message)
                    return;
                emit(message);
            };

            try
            {
                await client.RunAsync(ct, error => failure = error, false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                failure = error;
            }
            finally
            {
                try { await client.Stop(); }
                catch (Exception error) { Trace.TraceWarning($"TikTok (encerrando): {error.Message}"); }
            }

            if (ct.IsCancellationRequested) return;
            if (failure is not null) Trace.TraceWarning($"TikTok: {failure}");

            // Avisa só na primeira falha seguida para não encher o chat a cada tentativa
            if (!warnedFailure)
            {
                warnedFailure = true;
                Status("#FF4D4D", failure is null
                    ? Loc.T("Status.TikTokNotLive", user)
                    : Loc.T("Status.TikTokError", failure.Message));
            }

            try { await Task.Delay(RetryDelay, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Converte uma mensagem do chat; null para vazias e comandos ("!...").</summary>
    internal static ChatMessage? ToMessage(string? nickname, string? uniqueId, string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith('!')) return null;

        // Apelido feito só de caracteres invisíveis ficaria em branco na tela
        var author = !InvisibleText.IsBlank(nickname) ? nickname!
            : !InvisibleText.IsBlank(uniqueId) ? uniqueId!
            : "TikTok";

        return new ChatMessage(ChatPlatform.TikTok, author, NameColor, [new TextPart(text)]) { Login = uniqueId };
    }
}
