using System.Text;

namespace ScreenChat.Chat;

public sealed record IrcLine(
    IReadOnlyDictionary<string, string> Tags,
    string Prefix,
    string Command,
    IReadOnlyList<string> Parameters);

public static class TwitchParser
{
    private const string DefaultColor = "#4D7CFF";

    public static IrcLine ParseLine(string line)
    {
        var tags = new Dictionary<string, string>();
        var prefix = "";
        var rest = line.AsSpan();

        if (rest.StartsWith("@"))
        {
            var end = rest.IndexOf(' ');
            if (end < 0) end = rest.Length;

            foreach (var pair in rest[1..end].ToString().Split(';'))
            {
                var equals = pair.IndexOf('=');
                if (equals > 0) tags[pair[..equals]] = Unescape(pair[(equals + 1)..]);
            }

            rest = rest[Math.Min(end + 1, rest.Length)..];
        }

        if (rest.StartsWith(":"))
        {
            var end = rest.IndexOf(' ');
            if (end < 0) end = rest.Length;
            prefix = rest[1..end].ToString();
            rest = rest[Math.Min(end + 1, rest.Length)..];
        }

        var text = rest.ToString();
        string? trailing = null;
        var colon = text.IndexOf(" :", StringComparison.Ordinal);
        if (colon >= 0)
        {
            trailing = text[(colon + 2)..];
            text = text[..colon];
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var command = words.Count > 0 ? words[0] : "";
        if (words.Count > 0) words.RemoveAt(0);
        if (trailing != null) words.Add(trailing);

        return new IrcLine(tags, prefix, command, words);
    }

    /// <summary>Converte um PRIVMSG em mensagem; null para comandos ("!...").</summary>
    public static ChatMessage? ToMessage(IrcLine line)
    {
        if (line.Command != "PRIVMSG" || line.Parameters.Count < 2) return null;

        var text = line.Parameters[1];

        // "/me" chega como "\u0001ACTION texto\u0001"; os índices de emote ignoram esse invólucro
        if (text.StartsWith("\u0001ACTION ", StringComparison.Ordinal))
            text = text["\u0001ACTION ".Length..].TrimEnd('\u0001');

        var login = line.Prefix.Split('!')[0];
        var author = line.Tags.GetValueOrDefault("display-name");
        if (string.IsNullOrEmpty(author)) author = login;

        if (text.StartsWith('!')) return null;

        var color = line.Tags.GetValueOrDefault("color");
        if (string.IsNullOrEmpty(color)) color = DefaultColor;

        return new ChatMessage(
            ChatPlatform.Twitch, author, color, SplitEmotes(text, line.Tags.GetValueOrDefault("emotes")))
        {
            RoomId = line.Tags.GetValueOrDefault("room-id"),
            Login = login
        };
    }

    /// <summary>Formato da tag: "25:0-4,12-16/1902:6-10", com posições em caracteres Unicode.</summary>
    public static IReadOnlyList<MessagePart> SplitEmotes(string text, string? emotes)
    {
        if (string.IsNullOrEmpty(emotes)) return [new TextPart(text)];

        var ranges = new List<(int Start, int End, string Id)>();
        foreach (var emote in emotes.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = emote.IndexOf(':');
            if (colon <= 0) continue;

            var id = emote[..colon];
            foreach (var range in emote[(colon + 1)..].Split(','))
            {
                var bounds = range.Split('-');
                if (bounds.Length == 2 && int.TryParse(bounds[0], out var start) && int.TryParse(bounds[1], out var end))
                    ranges.Add((start, end, id));
            }
        }

        var runes = text.EnumerateRunes().ToArray();
        var parts = new List<MessagePart>();
        var position = 0;

        foreach (var (start, end, id) in ranges.OrderBy(r => r.Start))
        {
            if (start < position || end < start || end >= runes.Length) continue;

            if (start > position) parts.Add(new TextPart(Join(runes, position, start - position)));

            // "default" devolve a versão animada quando existe, senão a estática
            parts.Add(new EmotePart(
                Join(runes, start, end - start + 1),
                $"https://static-cdn.jtvnw.net/emoticons/v2/{Uri.EscapeDataString(id)}/default/light/3.0"));

            position = end + 1;
        }

        if (position < runes.Length) parts.Add(new TextPart(Join(runes, position, runes.Length - position)));

        return parts;
    }

    private static string Join(Rune[] runes, int start, int count)
    {
        var builder = new StringBuilder();
        for (var i = start; i < start + count; i++) builder.Append(runes[i].ToString());
        return builder.ToString();
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\')) return value;

        var builder = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\')
            {
                builder.Append(value[i]);
                continue;
            }

            if (++i >= value.Length) break;
            builder.Append(value[i] switch
            {
                's' => ' ',
                ':' => ';',
                'r' => '\r',
                'n' => '\n',
                var other => other
            });
        }

        return builder.ToString();
    }
}
