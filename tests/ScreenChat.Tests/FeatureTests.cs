using System.Text.Json;
using ScreenChat.Chat;
using ScreenChat.Services;

namespace ScreenChat.Tests;

public class FilterTests
{
    private static ChatMessage From(string author, string? login = null) =>
        new(ChatPlatform.Twitch, author, "#FFFFFF", [new TextPart("oi")]) { Login = login };

    [Fact]
    public void Esconde_bots_e_usuarios_sem_diferenciar_maiusculas_nem_arroba()
    {
        var filter = new ChatFilter(new AppConfig { IgnoredBots = ["nightbot"], IgnoredUsers = ["@Tagarela"] });

        Assert.True(filter.Blocks(From("Nightbot")));
        Assert.True(filter.Blocks(From("tagarela")));
        Assert.False(filter.Blocks(From("Fulano")));
    }

    [Fact]
    public void Compara_tambem_o_login()
    {
        var filter = new ChatFilter(new AppConfig { IgnoredBots = [], IgnoredUsers = ["fulano123"] });

        Assert.True(filter.Blocks(From("Nome Bonito", login: "fulano123")));
    }

    [Fact]
    public void Nunca_esconde_avisos_do_app()
    {
        var filter = new ChatFilter(new AppConfig { IgnoredBots = ["kick-connect"] });

        Assert.False(filter.Blocks(ChatMessage.System(ChatPlatform.Kick, "Kick-connect", "#FFFFFF", "Conectando")));
    }

    [Fact]
    public void Limpa_a_lista_de_nomes() =>
        Assert.Equal(["a", "b"], ChatFilter.NormalizeNames([" A ", "@b", "", null, "a"]));

    [Fact]
    public void Lista_padrao_de_bots_esta_na_configuracao_nova() =>
        Assert.Contains("streamelements", new AppConfig().IgnoredBots);
}

public class EmoteTests
{
    private static readonly Dictionary<string, EmotePart> Known = new()
    {
        ["KEKW"] = new EmotePart("KEKW", "https://cdn/kekw", true),
        ["catJAM"] = new EmotePart("catJAM", "https://cdn/catjam", true)
    };

    [Fact]
    public void Troca_palavras_que_sao_emotes()
    {
        var parts = ThirdPartyEmotes.Replace([new TextPart("isso KEKW muito catJAM")], Known.GetValueOrDefault);

        Assert.Collection(parts,
            part => Assert.Equal("isso ", Assert.IsType<TextPart>(part).Text),
            part => Assert.Equal("KEKW", Assert.IsType<EmotePart>(part).Name),
            part => Assert.Equal(" muito ", Assert.IsType<TextPart>(part).Text),
            part => Assert.Equal("catJAM", Assert.IsType<EmotePart>(part).Name));
    }

    [Fact]
    public void Nao_troca_parte_de_palavra_e_devolve_a_mesma_lista()
    {
        IReadOnlyList<MessagePart> original = [new TextPart("KEKWW kekw")];

        Assert.Same(original, ThirdPartyEmotes.Replace(original, Known.GetValueOrDefault));
    }

    [Fact]
    public void Preserva_emotes_nativos()
    {
        var native = new EmotePart("Kappa", "https://twitch/kappa");
        var parts = ThirdPartyEmotes.Replace([native, new TextPart(" KEKW")], Known.GetValueOrDefault);

        Assert.Equal(3, parts.Count);
        Assert.Same(native, parts[0]);
        Assert.Equal("KEKW", Assert.IsType<EmotePart>(parts[2]).Name);
    }

    [Fact]
    public void Le_o_catalogo_do_7tv_em_gif_ou_png()
    {
        using var json = JsonDocument.Parse("""
            {"emotes":[
              {"id":"01AAA","name":"catJAM","data":{"animated":true}},
              {"id":"01BBB","name":"KEKW","data":{"animated":false}},
              {"id":"../x","name":"Ruim","data":{}}
            ]}
            """);

        var emotes = ThirdPartyEmotes.ParseSevenTv(json.RootElement);

        Assert.Equal(2, emotes.Count);
        Assert.Equal("https://cdn.7tv.app/emote/01AAA/2x.gif", emotes["catJAM"].Url);
        Assert.Equal("https://cdn.7tv.app/emote/01BBB/2x.png", emotes["KEKW"].Url);
    }

    [Fact]
    public void Le_o_catalogo_do_betterttv_global_e_de_canal()
    {
        using var global = JsonDocument.Parse("""[{"id":"54fa","code":"FeelsGoodMan"}]""");
        using var channel = JsonDocument.Parse("""
            {"channelEmotes":[{"id":"aa1","code":"Meu"}],"sharedEmotes":[{"id":"bb2","code":"Outro"}]}
            """);

        Assert.Equal("https://cdn.betterttv.net/emote/54fa/2x",
            ThirdPartyEmotes.ParseBetterTtv(global.RootElement)["FeelsGoodMan"].Url);
        Assert.Equal(["Outro", "Meu"], ThirdPartyEmotes.ParseBetterTtv(channel.RootElement).Keys);
    }
}

public class TikTokTests
{
    [Theory]
    [InlineData("@DevRogerinho", "devrogerinho")]
    [InlineData("devrogerinho", "devrogerinho")]
    [InlineData("https://www.tiktok.com/@devrogerinho/live", "devrogerinho")]
    [InlineData("  ", "")]
    public void Le_o_nome_do_canal(string input, string expected) => Assert.Equal(expected, ChannelName.TikTok(input));

    [Fact]
    public void Usa_o_apelido_e_guarda_o_usuario()
    {
        var message = TikTokClient.ToMessage("Apelido", "usuario1", "oi");

        Assert.Equal("Apelido", message!.Author);
        Assert.Equal("usuario1", message.Login);
        Assert.Equal(ChatPlatform.TikTok, message.Platform);
    }

    [Theory]
    [InlineData("!comando")]
    [InlineData("   ")]
    public void Ignora_comandos_e_vazias(string text) => Assert.Null(TikTokClient.ToMessage("a", "a", text));
}

public class SettingsDataTests
{
    [Theory]
    [InlineData("#0b0b0b", "#0B0B0B")]
    [InlineData("fff", "#FFFFFF")]
    [InlineData("#12AB9f", "#12AB9F")]
    public void Aceita_cores_em_hexadecimal(string input, string expected)
    {
        Assert.True(ColorText.TryNormalize(input, out var color));
        Assert.Equal(expected, color);
    }

    [Theory]
    [InlineData("vermelho")]
    [InlineData("#12345")]
    [InlineData("")]
    public void Recusa_cores_invalidas(string input) => Assert.False(ColorText.TryNormalize(input, out _));

    [Fact]
    public void Configuracao_antiga_ganha_os_padroes_novos()
    {
        var folder = Directory.CreateTempSubdirectory("screenchat").FullName;
        try
        {
            // Arquivo da versão 1.0.1, sem os campos novos
            File.WriteAllText(Path.Combine(folder, "config.json"),
                """{"TwitchChannel":"x","MessageDuration":20,"AlertSound":"alert1"}""");

            var loaded = new ConfigStore(folder).Load();

            Assert.Equal(20, loaded.MessageDuration);
            Assert.Equal(0, loaded.SystemMessageDuration);
            Assert.Equal("", loaded.TikTokChannel);
            Assert.Equal(AppConfig.DefaultBackground, loaded.BackgroundColor);
            Assert.True(loaded.SevenTvEmotes);
            Assert.Contains("nightbot", loaded.IgnoredBots);
            Assert.Empty(loaded.IgnoredUsers);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Corrige_valores_fora_do_limite_e_listas_sujas()
    {
        var folder = Directory.CreateTempSubdirectory("screenchat").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "config.json"),
                """{"Language":"xx","BackgroundColor":"azul","BackgroundOpacity":300,"IgnoredUsers":["@Fulano","fulano",""],"IgnoredBots":null}""");

            var loaded = new ConfigStore(folder).Load();

            Assert.Equal("pt", loaded.Language);
            Assert.Equal(AppConfig.DefaultBackground, loaded.BackgroundColor);
            Assert.Equal(100, loaded.BackgroundOpacity);
            Assert.Equal(["fulano"], loaded.IgnoredUsers);
            Assert.Equal(BotList.Defaults, loaded.IgnoredBots);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Copia_nao_divide_as_listas()
    {
        var original = new AppConfig { IgnoredUsers = ["a"] };
        var copy = original.Clone();
        copy.IgnoredUsers.Add("b");

        Assert.Equal(["a"], original.IgnoredUsers);
    }

    [Fact]
    public void Traduz_para_ingles_e_volta()
    {
        try
        {
            Loc.Use("en");
            Assert.Equal("Apply", Loc.T("Button.Apply"));
            Loc.Use("pt");
            Assert.Equal("Aplicar", Loc.T("Button.Apply"));
            Assert.Equal("Confirmar", Loc.T("Button.Save"));
        }
        finally
        {
            Loc.Use("pt");
        }
    }
}

public class EmoteCacheTests
{
    private static Task<(string, long)> Loaded(long bytes) => Task.FromResult(("emote", bytes));

    [Fact]
    public void Passando_do_teto_descarta_o_usado_ha_mais_tempo()
    {
        var cache = new ScreenChat.Views.EmoteCache<string>(budget: 100);
        cache.Add("a", Loaded(40));
        cache.Add("b", Loaded(40));
        Assert.True(cache.TryGet("a", out _)); // "a" vira o mais recente

        cache.Add("c", Loaded(40));

        Assert.True(cache.TryGet("a", out _));
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("c", out _));
        Assert.Equal(80, cache.Bytes);
    }

    [Fact]
    public void Mantem_o_que_acabou_de_chegar_mesmo_maior_que_o_teto()
    {
        var cache = new ScreenChat.Views.EmoteCache<string>(budget: 100);
        cache.Add("a", Loaded(30));
        cache.Add("grande", Loaded(500));

        Assert.True(cache.TryGet("grande", out _));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Remover_desconta_os_bytes()
    {
        var cache = new ScreenChat.Views.EmoteCache<string>(budget: 100);
        cache.Add("a", Loaded(30));
        cache.Remove("a");

        Assert.Equal(0, cache.Bytes);
        Assert.Equal(0, cache.Count);
    }
}

public class InvisibleTextTests
{
    [Theory]
    [InlineData("R\u180E\u180E\u180E.", "R.")]
    [InlineData("R\uFE0F\uFE0F.", "R.")]
    [InlineData("a\u3164b\uFFA0c\u115Fd", "abcd")]
    [InlineData("tag\U000E0041\U000E0042", "tag")]
    [InlineData("vs\U000E0100", "vs")]
    [InlineData("a\u200Bb\u2060c\u202Ed", "abcd")]
    [InlineData("normal \u2800 braille", "normal \u2800 braille")]
    [InlineData("Ação 漢字 مرحبا", "Ação 漢字 مرحبا")]
    public void Tira_so_o_que_o_navegador_esconde(string value, string expected) =>
        Assert.Equal(expected, InvisibleText.Strip(value));

    [Fact]
    public void Nome_so_de_invisiveis_usa_o_login_do_tiktok()
    {
        var message = TikTokClient.ToMessage("\u3164\u3164\u180E", "fulano123", "oi");

        Assert.Equal("fulano123", message!.Author);
    }

    [Fact]
    public void Nome_com_enfeite_invisivel_fica_como_veio_e_a_tela_limpa()
    {
        var message = TikTokClient.ToMessage("R\u180E\u180E\u180E.", "fulano123", "oi");

        Assert.Equal("R\u180E\u180E\u180E.", message!.Author);
    }
}
