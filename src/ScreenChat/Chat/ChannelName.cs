namespace ScreenChat.Chat;

/// <summary>Aceita o que a pessoa costuma colar no campo: nome, #nome, @nome ou o link do canal.</summary>
public static class ChannelName
{
    public static string Twitch(string input) => LastSegment(input).TrimStart('#', '@').ToLowerInvariant();

    public static string Kick(string input) => LastSegment(input).TrimStart('@').ToLowerInvariant();

    /// <summary>Aceita "@nome", "nome" ou o link "tiktok.com/@nome/live".</summary>
    public static string TikTok(string input)
    {
        var value = input.Trim();
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Host.EndsWith("tiktok.com"))
            value = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(segment => segment.StartsWith('@')) ?? "";

        return value.TrimStart('@').Trim().ToLowerInvariant();
    }

    /// <summary>Devolve o caminho do canal no YouTube: "@handle" ou "channel/UC...".</summary>
    public static string YouTubePath(string input)
    {
        var value = input.Trim();

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Host.EndsWith("youtube.com"))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && segments[0] is "channel" or "c" or "user")
                return $"{segments[0]}/{segments[1]}";
            value = segments.FirstOrDefault() ?? "";
        }

        if (value.Length == 0) return "";
        if (value.StartsWith("UC") && value.Length == 24) return $"channel/{value}";

        // Handles não têm espaço; quem digita o nome de exibição costuma separá-lo
        return "@" + Uri.EscapeDataString(value.TrimStart('@').Replace(" ", ""));
    }

    private static string LastSegment(string input) =>
        input.Trim().TrimEnd('/').Split('/').Last().Split('?')[0];
}
