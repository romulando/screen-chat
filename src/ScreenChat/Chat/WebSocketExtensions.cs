using System.Net.WebSockets;
using System.Text;

namespace ScreenChat.Chat;

internal static class WebSocketExtensions
{
    public static ClientWebSocket CreateSocket()
    {
        var socket = new ClientWebSocket();
        // Detecta conexão morta (queda de rede) em vez de esperar para sempre
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(20);
        return socket;
    }

    public static Task SendTextAsync(this WebSocket socket, string text, CancellationToken ct) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, ct);

    /// <summary>Lê uma mensagem inteira; null quando o servidor fecha a conexão.</summary>
    public static async Task<string?> ReceiveTextAsync(this WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var message = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(), ct);
            if (result.MessageType == WebSocketMessageType.Close) return null;

            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.ToArray());
        }
    }
}
