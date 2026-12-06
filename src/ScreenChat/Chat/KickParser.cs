using System.Text.Json;
using System.Text.RegularExpressions;

namespace ScreenChat.Chat;

public static partial class KickParser
{
    private const string DefaultColor = "#00FF00";

    [GeneratedRegex(@"\[emote:(\d+):([^\]]*)\]")]
    private static partial Regex EmoteRegex();

    /// <summary>Converte o "data" de um App\Events\ChatMessageEvent.</summary>
    public static ChatMessage? ToMessage(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var content = root.TryGetProperty("content", out var c) ? c.GetString() : null;
        if (string.IsNullOrEmpty(content)) return null;

        var author = "Kick User";
        var color = DefaultColor;

        if (root.TryGetProperty("sender", out var sender))
        {
            if (sender.TryGetProperty("username", out var name)) author = name.GetString() ?? author;
            if (sender.TryGetProperty("identity", out var identity) &&
                identity.ValueKind == JsonValueKind.Object &&
                identity.TryGetProperty("color", out var value))
                color = value.GetString() ?? color;
        }

        return new ChatMessage(ChatPlatform.Kick, author, color, SplitEmotes(content));
    }

    /// <summary>Lê data.connections[] da negociação; null se não houver Pusher.</summary>
    public static (string Key, string Cluster)? ReadPusherCredentials(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("connections", out var connections))
            return null;

        foreach (var connection in connections.EnumerateArray())
        {
            if (!connection.TryGetProperty("provider", out var provider) || provider.GetString() != "pusher")
                continue;

            var credentials = connection.GetProperty("credentials");
            var key = credentials.GetProperty("app_key").GetString();
            var cluster = credentials.GetProperty("cluster").GetString();

            // Os valores entram no endereço do WebSocket: só letras e números
            if (key is { Length: > 0 } && cluster is { Length: > 0 } &&
                key.All(char.IsAsciiLetterOrDigit) && cluster.All(char.IsAsciiLetterOrDigit))
                return (key, cluster);
        }

        return null;
    }

    public static IReadOnlyList<MessagePart> SplitEmotes(string content)
    {
        var parts = new List<MessagePart>();
        var position = 0;

        foreach (Match match in EmoteRegex().Matches(content))
        {
            if (match.Index > position) parts.Add(new TextPart(content[position..match.Index]));
            parts.Add(new EmotePart(
                match.Groups[2].Value, $"https://files.kick.com/emotes/{match.Groups[1].Value}/fullsize"));
            position = match.Index + match.Length;
        }

        if (position < content.Length) parts.Add(new TextPart(content[position..]));

        return parts;
    }
}
