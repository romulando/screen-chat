using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ScreenChat.Chat;

public sealed record YouTubeChatPage(string ApiKey, string ClientVersion, string Continuation);

/// <param name="Continuation">Token da próxima consulta; null quando o chat acabou.</param>
public sealed record YouTubeBatch(
    IReadOnlyList<(string Id, ChatMessage Message)> Messages,
    string? Continuation,
    int TimeoutMs);

public static partial class YouTubeParser
{
    [GeneratedRegex(@"<link rel=""canonical"" href=""https://www\.youtube\.com/watch\?v=([\w-]{11})""")]
    private static partial Regex LiveVideoRegex();

    [GeneratedRegex(@"""INNERTUBE_API_KEY"":""([^""]+)""")]
    private static partial Regex ApiKeyRegex();

    [GeneratedRegex(@"""INNERTUBE_CONTEXT_CLIENT_VERSION"":""([^""]+)""")]
    private static partial Regex ClientVersionRegex();

    [GeneratedRegex(@"(?:window\[""ytInitialData""\]|var ytInitialData)\s*=\s*(\{.+?\});\s*</script>", RegexOptions.Singleline)]
    private static partial Regex InitialDataRegex();

    /// <summary>A página /live de um canal ao vivo aponta o canonical para o vídeo.</summary>
    public static string? FindLiveVideoId(string html)
    {
        var match = LiveVideoRegex().Match(html);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>Lê a página live_chat; null se o vídeo não tem chat ao vivo.</summary>
    public static YouTubeChatPage? ParseChatPage(string html)
    {
        var apiKey = ApiKeyRegex().Match(html);
        var version = ClientVersionRegex().Match(html);
        var data = InitialDataRegex().Match(html);
        if (!apiKey.Success || !version.Success || !data.Success) return null;

        var renderer = JsonNode.Parse(data.Groups[1].Value)?["contents"]?["liveChatRenderer"];
        if (renderer is null) return null;

        // O segundo item do seletor é "Chat ao vivo" (todas as mensagens); o padrão é "Principais"
        var views = renderer["header"]?["liveChatHeaderRenderer"]?["viewSelector"]?
            ["sortFilterSubMenuRenderer"]?["subMenuItems"] as JsonArray;
        var allMessages = views is { Count: > 1 }
            ? Text(views[1]?["continuation"]?["reloadContinuationData"]?["continuation"])
            : null;

        var continuation = allMessages ?? ReadContinuation(renderer["continuations"]).Token;

        return continuation is null
            ? null
            : new YouTubeChatPage(apiKey.Groups[1].Value, version.Groups[1].Value, continuation);
    }

    public static YouTubeBatch ParseBatch(string json)
    {
        var chat = JsonNode.Parse(json)?["continuationContents"]?["liveChatContinuation"];
        var messages = new List<(string, ChatMessage)>();

        foreach (var action in chat?["actions"] as JsonArray ?? [])
        {
            var item = action?["addChatItemAction"]?["item"];
            var renderer = item?["liveChatTextMessageRenderer"]
                           ?? item?["liveChatPaidMessageRenderer"]
                           ?? item?["liveChatMembershipItemRenderer"];
            if (renderer is null) continue;

            var parts = ParseRuns(renderer["message"] ?? renderer["headerSubtext"]);
            if (parts.Count == 0) continue;

            var author = Text(renderer["authorName"]?["simpleText"]) ?? "Usuário";
            var id = Text(renderer["id"]) ?? Guid.NewGuid().ToString();

            messages.Add((id, new ChatMessage(ChatPlatform.YouTube, author, UserColor(author), parts)));
        }

        var (token, timeout) = ReadContinuation(chat?["continuations"]);
        return new YouTubeBatch(messages, token, timeout);
    }

    private static List<MessagePart> ParseRuns(JsonNode? message)
    {
        var parts = new List<MessagePart>();
        if (message is null) return parts;

        if (Text(message["simpleText"]) is { Length: > 0 } simple)
        {
            parts.Add(new TextPart(simple));
            return parts;
        }

        foreach (var run in message["runs"] as JsonArray ?? [])
        {
            if (Text(run?["text"]) is { } text)
            {
                parts.Add(new TextPart(text));
                continue;
            }

            if (run?["emoji"] is not { } emoji) continue;

            var emojiId = Text(emoji["emojiId"]) ?? "";

            // Emoji padrão vem como o próprio caractere; só os do canal são imagens
            if (emoji["isCustomEmoji"]?.GetValue<bool>() != true)
            {
                parts.Add(new TextPart(emojiId));
                continue;
            }

            var name = Text((emoji["shortcuts"] as JsonArray)?.FirstOrDefault()) ?? emojiId;
            var url = Text((emoji["image"]?["thumbnails"] as JsonArray)?.LastOrDefault()?["url"]);
            parts.Add(url is null ? new TextPart(name) : new EmotePart(name, url));
        }

        return parts;
    }

    private static (string? Token, int TimeoutMs) ReadContinuation(JsonNode? continuations)
    {
        var first = (continuations as JsonArray)?.FirstOrDefault();
        var data = first?["invalidationContinuationData"]
                   ?? first?["timedContinuationData"]
                   ?? first?["reloadContinuationData"];

        return (Text(data?["continuation"]), data?["timeoutMs"]?.GetValue<int>() ?? 1500);
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>Mesma cor por nome do app original (hash do nome em HSL), devolvida em hexadecimal.</summary>
    public static string UserColor(string name)
    {
        var hash = 0;
        foreach (var character in name) hash = unchecked((hash << 5) - hash + character);

        var absolute = Math.Abs((long)hash);
        return HslToHex(absolute % 360, (70 + absolute % 30) / 100.0, (50 + absolute % 20) / 100.0);
    }

    private static string HslToHex(double hue, double saturation, double lightness)
    {
        var amplitude = saturation * Math.Min(lightness, 1 - lightness);

        int Channel(int n)
        {
            var k = (n + hue / 30) % 12;
            var value = lightness - amplitude * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1));
            return (int)Math.Round(value * 255);
        }

        return $"#{Channel(0):X2}{Channel(8):X2}{Channel(4):X2}";
    }
}
