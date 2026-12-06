using ScreenChat.Chat;
using ScreenChat.Services;

namespace ScreenChat.Tests;

public class TwitchTests
{
    private static ChatMessage? Parse(string raw) => TwitchParser.ToMessage(TwitchParser.ParseLine(raw));

    [Fact]
    public void Le_autor_cor_e_texto()
    {
        var message = Parse("@color=#FF0000;display-name=Fulano;emotes= :fulano!f@f PRIVMSG #canal :oi : tudo bem");

        Assert.NotNull(message);
        Assert.Equal("Fulano", message.Author);
        Assert.Equal("#FF0000", message.Color);
        Assert.Equal(new TextPart("oi : tudo bem"), Assert.Single(message.Parts));
    }

    [Fact]
    public void Emote_depois_de_emoji_usa_posicao_em_caracteres()
    {
        // O emoji ocupa 1 posição para a Twitch, mas 2 chars em UTF-16
        var message = Parse("@display-name=A;emotes=25:2-6 :a!a@a PRIVMSG #c :🔥 Kappa fim");

        Assert.Collection(message!.Parts,
            part => Assert.Equal("🔥 ", Assert.IsType<TextPart>(part).Text),
            part => Assert.Equal("Kappa", Assert.IsType<EmotePart>(part).Name),
            part => Assert.Equal(" fim", Assert.IsType<TextPart>(part).Text));
    }

    [Fact]
    public void Mesmo_emote_repetido_e_emotes_fora_de_ordem()
    {
        var parts = TwitchParser.SplitEmotes("Kappa LUL Kappa", "425618:6-8/25:0-4,10-14");

        Assert.Equal(["Kappa", "LUL", "Kappa"], parts.OfType<EmotePart>().Select(p => p.Name));
        Assert.Contains("/425618/", parts.OfType<EmotePart>().ElementAt(1).Url);
    }

    [Fact]
    public void Indice_invalido_e_ignorado() =>
        Assert.Equal(new TextPart("oi"), Assert.Single(TwitchParser.SplitEmotes("oi", "25:0-40")));

    [Fact]
    public void Ignora_comandos() => Assert.Null(Parse("@display-name=Fulano :f!f@f PRIVMSG #c :!comando"));

    [Fact]
    public void Guarda_login_e_canal()
    {
        var message = Parse("@display-name=Fulaninho;room-id=71092938 :fulano!f@f PRIVMSG #c :oi");

        Assert.Equal("Fulaninho", message!.Author);
        Assert.Equal("fulano", message.Login);
        Assert.Equal("71092938", message.RoomId);
    }

    [Fact]
    public void Acao_me_sem_nome_de_exibicao()
    {
        var message = Parse(":beltrano!b@b PRIVMSG #c :\u0001ACTION acena\u0001");

        Assert.Equal("beltrano", message!.Author);
        Assert.Equal(new TextPart("acena"), Assert.Single(message.Parts));
    }

    [Fact]
    public void Ping_e_tags_com_escape()
    {
        var ping = TwitchParser.ParseLine("PING :tmi.twitch.tv");
        Assert.Equal("PING", ping.Command);
        Assert.Equal("tmi.twitch.tv", Assert.Single(ping.Parameters));

        var line = TwitchParser.ParseLine(@"@msg=a\sb\:c :tmi.twitch.tv NOTICE #c :x");
        Assert.Equal("a b;c", line.Tags["msg"]);
    }
}

public class KickTests
{
    [Fact]
    public void Le_mensagem_com_emote()
    {
        var message = KickParser.ToMessage(
            """{"content":"oi [emote:37226:KEKW] ai","sender":{"username":"Ciclano","identity":{"color":"#75FD46"}}}""");

        Assert.Equal("Ciclano", message!.Author);
        Assert.Equal("#75FD46", message.Color);
        Assert.Collection(message.Parts,
            part => Assert.Equal("oi ", Assert.IsType<TextPart>(part).Text),
            part => Assert.Equal("https://files.kick.com/emotes/37226/fullsize", Assert.IsType<EmotePart>(part).Url),
            part => Assert.Equal(" ai", Assert.IsType<TextPart>(part).Text));
    }

    [Fact]
    public void Le_a_chave_atual_do_pusher()
    {
        Assert.Equal(("abc123", "us2"), KickParser.ReadPusherCredentials(
            """{"data":{"connections":[{"credentials":{"app_key":"abc123","cluster":"us2"},"provider":"pusher"}]}}"""));
        Assert.Null(KickParser.ReadPusherCredentials(
            """{"data":{"connections":[{"credentials":{"url":"wss://x"},"provider":"centrifugo"}]}}"""));
        Assert.Null(KickParser.ReadPusherCredentials(
            """{"data":{"connections":[{"credentials":{"app_key":"a/b","cluster":"us2"},"provider":"pusher"}]}}"""));
    }

    [Fact]
    public void Mensagem_vazia_e_ignorada() => Assert.Null(KickParser.ToMessage("""{"content":""}"""));
}

public class YouTubeTests
{
    [Fact]
    public void Acha_o_video_da_live_pelo_canonical()
    {
        Assert.Equal("abcdefghijk", YouTubeParser.FindLiveVideoId(
            """<link rel="canonical" href="https://www.youtube.com/watch?v=abcdefghijk">"""));
        Assert.Null(YouTubeParser.FindLiveVideoId(
            """<link rel="canonical" href="https://www.youtube.com/channel/UC123">"""));
    }

    [Fact]
    public void Prefere_o_chat_com_todas_as_mensagens()
    {
        var page = YouTubeParser.ParseChatPage(
            """
            <script>ytcfg.set({"INNERTUBE_API_KEY":"chave","INNERTUBE_CONTEXT_CLIENT_VERSION":"2.0"});</script>
            <script>window["ytInitialData"] = {"contents":{"liveChatRenderer":{
              "continuations":[{"invalidationContinuationData":{"continuation":"principais"}}],
              "header":{"liveChatHeaderRenderer":{"viewSelector":{"sortFilterSubMenuRenderer":{"subMenuItems":[
                {"continuation":{"reloadContinuationData":{"continuation":"principais"}}},
                {"continuation":{"reloadContinuationData":{"continuation":"todas"}}}]}}}}}}};</script>
            """);

        Assert.Equal(new YouTubeChatPage("chave", "2.0", "todas"), page);
    }

    [Fact]
    public void Le_mensagens_e_o_proximo_token()
    {
        var batch = YouTubeParser.ParseBatch(
            """
            {"continuationContents":{"liveChatContinuation":{
              "continuations":[{"timedContinuationData":{"timeoutMs":5000,"continuation":"proximo"}}],
              "actions":[
                {"addChatItemAction":{"item":{"liveChatTextMessageRenderer":{
                  "id":"m1","authorName":{"simpleText":"Ana"},
                  "message":{"runs":[
                    {"text":"oi "},
                    {"emoji":{"emojiId":"🔥"}},
                    {"emoji":{"emojiId":"UC/x","isCustomEmoji":true,"shortcuts":[":gg:"],
                      "image":{"thumbnails":[{"url":"https://yt3.ggpht.com/p"},{"url":"https://yt3.ggpht.com/g"}]}}}]}}}}},
                {"addChatItemAction":{"item":{"liveChatViewerEngagementMessageRenderer":{"id":"aviso"}}}}
              ]}}}
            """);

        Assert.Equal("proximo", batch.Continuation);
        Assert.Equal(5000, batch.TimeoutMs);

        var (id, message) = Assert.Single(batch.Messages);
        Assert.Equal("m1", id);
        Assert.Equal("Ana", message.Author);
        Assert.Equal("https://yt3.ggpht.com/g", message.Parts.OfType<EmotePart>().Single().Url);
        Assert.Equal("oi 🔥", string.Concat(message.Parts.OfType<TextPart>().Select(p => p.Text)));
    }

    [Fact]
    public void Chat_encerrado_nao_tem_token() => Assert.Null(YouTubeParser.ParseBatch("{}").Continuation);

    [Fact]
    public void Cor_do_nome_e_estavel_e_valida()
    {
        Assert.Matches("^#[0-9A-F]{6}$", YouTubeParser.UserColor("um nome bem comprido para estourar o hash"));
        Assert.Equal(YouTubeParser.UserColor("Ana"), YouTubeParser.UserColor("Ana"));
    }
}

public class ChannelNameTests
{
    [Theory]
    [InlineData("Gaules", "gaules")]
    [InlineData("#Gaules", "gaules")]
    [InlineData("https://www.twitch.tv/Gaules/", "gaules")]
    public void Twitch(string input, string expected) => Assert.Equal(expected, ChannelName.Twitch(input));

    [Theory]
    [InlineData("@Canal", "@Canal")]
    [InlineData("Canal", "@Canal")]
    [InlineData("UCabcdefghijklmnopqrstuv", "channel/UCabcdefghijklmnopqrstuv")]
    [InlineData("https://www.youtube.com/@Canal/live", "@Canal")]
    [InlineData("https://www.youtube.com/channel/UC123", "channel/UC123")]
    [InlineData("  ", "")]
    public void YouTube(string input, string expected) => Assert.Equal(expected, ChannelName.YouTubePath(input));
}

public class GifTests
{
    // GIF 2x1 de dois quadros: o primeiro pinta tudo de vermelho (200 ms), o segundo
    // desenha um único pixel verde na direita por cima dele (300 ms)
    private static readonly byte[] TwoFrames =
    [
        0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 2, 0, 1, 0, 0x81, 0, 0,
        255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0,
        0x21, 0xF9, 4, 0x04, 20, 0, 0, 0,
        0x2C, 0, 0, 0, 0, 2, 0, 1, 0, 0, 2, 2, 0x04, 0x0A, 0,
        0x21, 0xF9, 4, 0x04, 30, 0, 0, 0,
        0x2C, 1, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x4C, 0x01, 0,
        0x3B
    ];

    [Fact]
    public void Monta_os_quadros_sobre_o_anterior()
    {
        var gif = ScreenChat.Views.GifFrames.Decode(TwoFrames, 60);

        Assert.Equal((2, 1), (gif.Width, gif.Height));
        Assert.Equal([200, 500], gif.Ends);
        Assert.Equal([0, 0, 255, 255, 0, 0, 255, 255], gif.Pixels[0]); // BGRA: vermelho, vermelho
        Assert.Equal([0, 0, 255, 255, 0, 255, 0, 255], gif.Pixels[1]); // vermelho, verde
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(199, 0)]
    [InlineData(200, 1)]
    [InlineData(499, 1)]
    [InlineData(500, 0)]
    public void Escolhe_o_quadro_pelo_tempo(long time, int expected) =>
        Assert.Equal(expected, ScreenChat.Views.GifFrames.Decode(TwoFrames, 60).IndexAt(time));
}

public class ConfigTests
{
    [Fact]
    public void Salva_e_carrega()
    {
        var folder = Directory.CreateTempSubdirectory("screenchat").FullName;
        try
        {
            var store = new ConfigStore(folder);
            store.Save(new AppConfig { TwitchChannel = "x", Window = new WindowBounds(1, 2, 3, 4), FontSize = 99 });

            var loaded = store.Load();
            Assert.Equal("x", loaded.TwitchChannel);
            Assert.Equal(new WindowBounds(1, 2, 3, 4), loaded.Window);
            Assert.Equal(24, loaded.FontSize);

            File.WriteAllText(Path.Combine(folder, "config.json"), "{quebrado");
            Assert.Equal("", store.Load().TwitchChannel);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
