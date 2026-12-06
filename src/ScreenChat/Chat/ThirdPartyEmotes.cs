using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ScreenChat.Chat;

/// <summary>Emotes do 7TV e do BetterTTV: baixa os catálogos e troca os nomes nas mensagens por imagens.</summary>
public sealed partial class ThirdPartyEmotes
{
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, Catalog> _catalogs = new();
    private readonly ConcurrentDictionary<string, DateTime> _failures = new();
    private readonly ConcurrentDictionary<string, bool> _loading = new();

    private volatile bool _sevenTv;
    private volatile bool _betterTtv;

    // Canal da Twitch visto por último; as mensagens de Kick, YouTube e TikTok usam os emotes dele
    private volatile string? _activeRoom;

    private sealed class Catalog
    {
        public volatile Dictionary<string, EmotePart>? SevenTv;
        public volatile Dictionary<string, EmotePart>? BetterTtv;
    }

    public void Configure(bool sevenTv, bool betterTtv)
    {
        _sevenTv = sevenTv;
        _betterTtv = betterTtv;
        Load("global");
        if (_activeRoom is { } room) Load(room);
    }

    /// <summary>Devolve a mensagem com os emotes conhecidos trocados por imagens.</summary>
    public ChatMessage Resolve(ChatMessage message)
    {
        if (message.IsSystem || !(_sevenTv || _betterTtv)) return message;

        if (message.RoomId is { Length: > 0 } room && message.Platform == ChatPlatform.Twitch)
        {
            _activeRoom = room;
            Load(room);
        }

        _catalogs.TryGetValue("global", out var global);
        var channel = _activeRoom is { } active && _catalogs.TryGetValue(active, out var found) ? found : null;
        if (global is null && channel is null) return message;

        var parts = Replace(message.Parts, name => Find(channel, global, name));
        return ReferenceEquals(parts, message.Parts) ? message : message with { Parts = parts };
    }

    // O canal vale mais que o global, e o 7TV mais que o BetterTTV: o mesmo nome fica com o mais específico
    private EmotePart? Find(Catalog? channel, Catalog? global, string name)
    {
        EmotePart? emote = null;
        if (_sevenTv && channel?.SevenTv?.TryGetValue(name, out emote) == true) return emote;
        if (_betterTtv && channel?.BetterTtv?.TryGetValue(name, out emote) == true) return emote;
        if (_sevenTv && global?.SevenTv?.TryGetValue(name, out emote) == true) return emote;
        if (_betterTtv && global?.BetterTtv?.TryGetValue(name, out emote) == true) return emote;
        return null;
    }

    /// <summary>Troca as palavras que são emotes; devolve a própria lista se nada mudou.</summary>
    internal static IReadOnlyList<MessagePart> Replace(
        IReadOnlyList<MessagePart> parts, Func<string, EmotePart?> find)
    {
        List<MessagePart>? result = null;

        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i] is not TextPart text)
            {
                result?.Add(parts[i]);
                continue;
            }

            var position = 0;
            List<MessagePart>? split = null;
            foreach (Match word in Word().Matches(text.Text))
            {
                if (find(word.Value) is not { } emote) continue;

                split ??= [];
                if (word.Index > position) split.Add(new TextPart(text.Text[position..word.Index]));
                split.Add(emote);
                position = word.Index + word.Length;
            }

            if (split is null)
            {
                result?.Add(text);
                continue;
            }

            if (position < text.Text.Length) split.Add(new TextPart(text.Text[position..]));
            result ??= [.. parts.Take(i)];
            result.AddRange(split);
        }

        return result ?? parts;
    }

    [GeneratedRegex(@"\S+")]
    private static partial Regex Word();

    /// <summary>Busca em segundo plano o que ainda falta para este escopo ("global" ou o ID de um canal).</summary>
    private void Load(string scope)
    {
        var catalog = _catalogs.GetOrAdd(scope, _ => new Catalog());
        var needSevenTv = _sevenTv && catalog.SevenTv is null;
        var needBetterTtv = _betterTtv && catalog.BetterTtv is null;

        if (needSevenTv) Start($"{scope}:7tv", async () => catalog.SevenTv = await FetchSevenTvAsync(scope));
        if (needBetterTtv) Start($"{scope}:bttv", async () => catalog.BetterTtv = await FetchBetterTtvAsync(scope));
    }

    private void Start(string key, Func<Task> fetch)
    {
        if (_failures.TryGetValue(key, out var failedAt) && DateTime.UtcNow - failedAt < RetryAfterFailure) return;
        if (!_loading.TryAdd(key, true)) return;

        _ = Task.Run(async () =>
        {
            try
            {
                await fetch();
                _failures.TryRemove(key, out _);
            }
            catch (Exception error)
            {
                Trace.TraceWarning($"Emotes {key}: {error.Message}");
                _failures[key] = DateTime.UtcNow;
            }
            finally
            {
                _loading.TryRemove(key, out _);
            }
        });
    }

    private static async Task<Dictionary<string, EmotePart>> FetchSevenTvAsync(string scope)
    {
        var url = scope == "global"
            ? "https://7tv.io/v3/emote-sets/global"
            : $"https://7tv.io/v3/users/twitch/{Uri.EscapeDataString(scope)}";

        using var response = await Http.Client.GetAsync(url);
        // Canal sem conta no 7TV: nada a mostrar, e não é erro
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return [];
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        if (scope != "global") root = root.TryGetProperty("emote_set", out var set) ? set : default;

        return ParseSevenTv(root);
    }

    internal static Dictionary<string, EmotePart> ParseSevenTv(JsonElement set)
    {
        var emotes = new Dictionary<string, EmotePart>(StringComparer.Ordinal);
        if (set.ValueKind != JsonValueKind.Object || !set.TryGetProperty("emotes", out var list) ||
            list.ValueKind != JsonValueKind.Array)
            return emotes;

        foreach (var item in list.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
            var name = item.TryGetProperty("name", out var nameValue) ? nameValue.GetString() : null;
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || !IsSafeId(id)) continue;

            var animated = item.TryGetProperty("data", out var data) &&
                           data.TryGetProperty("animated", out var flag) && flag.ValueKind == JsonValueKind.True;

            // O WPF não lê WebP: o CDN converte para GIF (animado) ou PNG (parado)
            emotes[name] = new EmotePart(name, $"https://cdn.7tv.app/emote/{id}/2x.{(animated ? "gif" : "png")}", true);
        }

        return emotes;
    }

    private static async Task<Dictionary<string, EmotePart>> FetchBetterTtvAsync(string scope)
    {
        var url = scope == "global"
            ? "https://api.betterttv.net/3/cached/emotes/global"
            : $"https://api.betterttv.net/3/cached/users/twitch/{Uri.EscapeDataString(scope)}";

        using var response = await Http.Client.GetAsync(url);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return [];
        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return ParseBetterTtv(document.RootElement);
    }

    /// <summary>A lista global é um array; a de canal traz "channelEmotes" e "sharedEmotes".</summary>
    internal static Dictionary<string, EmotePart> ParseBetterTtv(JsonElement root)
    {
        var emotes = new Dictionary<string, EmotePart>(StringComparer.Ordinal);

        void Add(JsonElement list)
        {
            if (list.ValueKind != JsonValueKind.Array) return;

            foreach (var item in list.EnumerateArray())
            {
                var id = item.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
                var name = item.TryGetProperty("code", out var codeValue) ? codeValue.GetString() : null;
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name) || !IsSafeId(id)) continue;

                emotes[name] = new EmotePart(name, $"https://cdn.betterttv.net/emote/{id}/2x", true);
            }
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            Add(root);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("sharedEmotes", out var shared)) Add(shared);
            if (root.TryGetProperty("channelEmotes", out var own)) Add(own);
        }

        return emotes;
    }

    // O ID entra na URL de download: só letras, números, "_" e "-"
    private static bool IsSafeId(string id) => id.Length <= 40 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}
