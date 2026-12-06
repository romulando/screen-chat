using System.Globalization;
using System.Windows.Markup;

namespace ScreenChat.Services;

/// <summary>Textos da interface em português e inglês.</summary>
public static class Loc
{
    public const string Portuguese = "pt";
    public const string English = "en";

    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
        [(Portuguese, "Português (Brasil)"), (English, "English")];

    public static string Language { get; private set; } = Portuguese;

    /// <summary>Português para quem usa o Windows em português; inglês para o resto.</summary>
    public static string DetectDefault() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? Portuguese : English;

    public static string Normalize(string? code) => code == English ? English : Portuguese;

    public static void Use(string? code) => Language = Normalize(code);

    public static string T(string key)
    {
        if (!Texts.TryGetValue(key, out var pair)) return key;
        return Language == English ? pair.En : pair.Pt;
    }

    public static string T(string key, params object[] args) => string.Format(T(key), args);

    private static readonly Dictionary<string, (string Pt, string En)> Texts = new()
    {
        // Janela de configurações
        ["Settings.Title"] = ("Configurações - Screen Chat", "Settings - Screen Chat"),
        ["Nav.General"] = ("Geral", "General"),
        ["Nav.Channels"] = ("Canais", "Channels"),
        ["Nav.Appearance"] = ("Aparência", "Appearance"),
        ["Nav.Filters"] = ("Filtros", "Filters"),
        ["Nav.Hotkeys"] = ("Atalhos", "Hotkeys"),
        ["Button.Cancel"] = ("Cancelar", "Cancel"),
        ["Button.Save"] = ("Confirmar", "OK"),
        ["Button.Apply"] = ("Aplicar", "Apply"),
        ["Button.Applied"] = ("Aplicado ✓", "Applied ✓"),
        ["Button.Test"] = ("Testar", "Test"),
        ["Version"] = ("Versão {0}", "Version {0}"),
        ["Tooltip.Close"] = ("Fechar", "Close"),
        ["Tooltip.Minimize"] = ("Minimizar", "Minimize"),

        // Geral
        ["General.Title"] = ("Geral", "General"),
        ["General.Intro"] = ("Idioma, alertas, tempo de exibição e emotes.", "Language, alerts, display time and emotes."),
        ["Language.Label"] = ("Idioma do aplicativo", "App language"),
        ["Language.Help"] = ("Define o idioma dos menus, avisos e configurações.", "Sets the language of menus, notices and settings."),
        ["Alert.Label"] = ("Som de alerta para novas mensagens", "Alert sound for new messages"),
        ["Alert.None"] = ("Sem som", "No sound"),
        ["Alert.One"] = ("Alerta 1", "Alert 1"),
        ["Alert.Two"] = ("Alerta 2", "Alert 2"),
        ["Visibility.Viewers"] = ("Mensagens dos espectadores", "Viewer messages"),
        ["Visibility.ViewersHelp"] = ("Quanto tempo cada mensagem do chat fica na tela.", "How long each chat message stays on screen."),
        ["Visibility.System"] = ("Avisos do sistema", "System notices"),
        ["Visibility.SystemHelp"] = ("Quanto tempo ficam os avisos de conexão do app.", "How long the app's connection notices stay on screen."),
        ["Visibility.Always"] = ("Sempre visível", "Always visible"),
        ["Visibility.HideAfter"] = ("Esconder depois de", "Hide after"),
        ["Visibility.Seconds"] = ("segundos", "seconds"),
        ["Emotes.Title"] = ("Emotes", "Emotes"),
        ["Emotes.SevenTv"] = ("Emotes do 7TV", "7TV emotes"),
        ["Emotes.BetterTtv"] = ("Emotes do BetterTTV", "BetterTTV emotes"),
        ["Emotes.Help"] = ("Mostra os emotes de terceiros como imagem nas mensagens.", "Shows third-party emotes as images in messages."),

        // Canais
        ["Channels.Title"] = ("Canais", "Channels"),
        ["Channels.Intro"] = ("Conecte os chats da Twitch, Kick, YouTube e TikTok.", "Connect the Twitch, Kick, YouTube and TikTok chats."),
        ["Channels.Twitch"] = ("Nome do canal da Twitch", "Twitch channel name"),
        ["Channels.Kick"] = ("Nome do canal da Kick", "Kick channel name"),
        ["Channels.YouTube"] = ("Nome do canal do YouTube", "YouTube channel name"),
        ["Channels.TikTok"] = ("Nome do canal do TikTok", "TikTok channel name"),
        ["Channels.TwitchHelp"] = ("Nome do canal ou o link dele. Ex.: xqc", "Channel name or its link. Example: xqc"),
        ["Channels.KickHelp"] = ("Nome do canal ou o link dele na Kick.", "Channel name or its link on Kick."),
        ["Channels.YouTubeHelp"] = ("O @ do canal ou o link de uma live. Conecta na live em andamento.", "The channel's @ or a live link. Connects to the live in progress."),
        ["Channels.TikTokHelp"] = ("O @ de quem está em live no TikTok.", "The @ of whoever is live on TikTok."),
        ["Channels.TwitchPlaceholder"] = ("Digite o nome do canal ex: devrogerinho", "Type the channel name e.g.: devrogerinho"),
        ["Channels.YouTubePlaceholder"] = ("Ex: @OCodigodoRogerinho ou https://youtube.com/watch?v=...", "E.g.: @OCodigodoRogerinho or https://youtube.com/watch?v=..."),
        ["Channels.TikTokPlaceholder"] = ("Ex: @devrogerinho ou devrogerinho", "E.g.: @devrogerinho or devrogerinho"),

        // Aparência
        ["Appearance.Title"] = ("Aparência", "Appearance"),
        ["Appearance.Intro"] = ("Fonte, fundo e ícones das mensagens.", "Font, background and message icons."),
        ["Font.Title"] = ("Configurações de Fonte", "Font settings"),
        ["Font.Size"] = ("Tamanho da fonte: {0}px", "Font size: {0}px"),
        ["Font.Weight"] = ("Espessura da fonte", "Font weight"),
        ["Font.W300"] = ("Leve (300)", "Light (300)"),
        ["Font.W400"] = ("Normal (400)", "Normal (400)"),
        ["Font.W500"] = ("Médio (500)", "Medium (500)"),
        ["Font.W600"] = ("Semi-negrito (600)", "Semi-bold (600)"),
        ["Font.W700"] = ("Negrito (700)", "Bold (700)"),
        ["Background.Title"] = ("Fundo da janela", "Window background"),
        ["Background.Color"] = ("Cor do fundo", "Background color"),
        ["Background.ColorHelp"] = ("Vale para a janela normal; no modo transparente o fundo some.", "Applies to the normal window; the background disappears in transparent mode."),
        ["Background.Opacity"] = ("Opacidade do fundo: {0}%", "Background opacity: {0}%"),
        ["Dot.Title"] = ("Ícone da plataforma", "Platform icon"),
        ["Dot.Label"] = ("Usar círculo colorido", "Use a colored circle"),
        ["Dot.Help"] = ("Troca o logo da Twitch, Kick, YouTube e TikTok por um círculo na cor de cada plataforma.", "Replaces the Twitch, Kick, YouTube and TikTok logos with a circle in each platform's color."),

        // Filtros
        ["Filters.Title"] = ("Filtros", "Filters"),
        ["Filters.Intro"] = ("Esconda mensagens de bots e de quem fala demais.", "Hide messages from bots and from users who talk too much."),
        ["Filters.Bots"] = ("Ignorar bots", "Ignore bots"),
        ["Filters.BotsHelp"] = ("Mensagens desses nomes não aparecem. Digite o nome e aperte Enter, vírgula ou espaço.", "Messages from these names are hidden. Type a name and press Enter, comma or space."),
        ["Filters.BotsPlaceholder"] = ("Adicionar bot...", "Add a bot..."),
        ["Filters.BotsReset"] = ("Restaurar bots padrão", "Restore default bots"),
        ["Filters.Users"] = ("Ignorar usuários", "Ignore users"),
        ["Filters.UsersHelp"] = ("Esconde as mensagens de quem você não quer ler, em qualquer plataforma.", "Hides messages from people you don't want to read, on any platform."),
        ["Filters.UsersPlaceholder"] = ("Adicionar usuário...", "Add a user..."),
        ["Filters.Remove"] = ("Remover {0}", "Remove {0}"),

        // Atalhos
        ["Hotkeys.Title"] = ("Atalhos de teclado", "Keyboard shortcuts"),
        ["Hotkeys.Intro"] = ("Clique no campo e aperte a combinação nova (com Ctrl ou Alt, ou uma tecla F).", "Click the field and press the new combination (with Ctrl or Alt, or an F key)."),
        ["Hotkeys.Transparent"] = ("Modo transparente", "Transparent mode"),
        ["Hotkeys.TransparentHelp"] = ("Deixa o chat transparente. Aperte de novo para voltar ao normal.", "Makes the chat transparent. Press again to return to normal."),
        ["Hotkeys.Focus"] = ("Modo Foco", "Focus mode"),
        ["Hotkeys.FocusHelp"] = ("Esconde o chat e silencia o alerta. Aperte de novo para o chat voltar, mostrando outra vez as mensagens pelo tempo de exibição configurado.", "Hides the chat and mutes the alert. Press again to bring the chat back, showing the messages again for the configured display time."),
        ["Hotkeys.Reset"] = ("Restaurar atalhos padrão", "Restore default shortcuts"),
        ["Hotkeys.Different"] = ("Os dois atalhos precisam ser diferentes.", "The two shortcuts must be different."),
        ["Hotkeys.InUse"] = ("Atalho em uso por outro programa: {0}", "Shortcut already used by another program: {0}"),
        ["Hotkeys.And"] = (" e ", " and "),
        ["Error.Save"] = ("Erro ao salvar configurações: {0}", "Error saving settings: {0}"),

        // Janela do chat e bandeja
        ["Overlay.Transparent"] = ("Deixar transparente ({0})", "Make transparent ({0})"),
        ["Overlay.Settings"] = ("Configurações", "Settings"),
        ["Overlay.Maximize"] = ("Maximizar", "Maximize"),
        ["Overlay.Restore"] = ("Restaurar", "Restore"),
        ["Overlay.MinimizeToTray"] = ("Minimizar para a bandeja", "Minimize to tray"),
        ["Tray.Toggle"] = ("Esconder/aparecer", "Hide/show"),
        ["Tray.Minimize"] = ("Minimizar", "Minimize"),
        ["Tray.Open"] = ("Abrir janela", "Open window"),
        ["Tray.Exit"] = ("Sair", "Exit"),

        // Atualização
        ["Update.AvailableTitle"] = ("Atualização Disponível", "Update available"),
        ["Update.Available"] = ("A versão {0} está disponível. Deseja baixar agora?", "Version {0} is available. Download it now?"),
        ["Update.ErrorTitle"] = ("Erro de Atualização", "Update error"),
        ["Update.Error"] = ("Não foi possível baixar a atualização: {0}", "Could not download the update: {0}"),
        ["Update.DownloadedTitle"] = ("Atualização Baixada", "Update downloaded"),
        ["Update.Downloaded"] = ("A atualização foi baixada. Reiniciar agora para aplicar?", "The update was downloaded. Restart now to apply it?"),

        // Avisos de conexão
        ["Status.Connecting"] = ("Conectando com o canal \"{0}\"...", "Connecting to channel \"{0}\"..."),
        ["Status.Connected"] = ("Conectado ao chat do canal \"{0}\"", "Connected to the chat of channel \"{0}\""),
        ["Status.Reconnected"] = ("Reconectado ao chat de \"{0}\"", "Reconnected to the chat of \"{0}\""),
        ["Status.TwitchConnected"] = ("Conectado ao chat de \"{0}\" Esconder/aparecer a janela com {1}", "Connected to the chat of \"{0}\" Hide/show the window with {1}"),
        ["Status.NotFound"] = ("O canal {0} não foi encontrado", "Channel {0} was not found"),
        ["Status.KickNotFound"] = ("Canal \"{0}\" não encontrado na Kick", "Channel \"{0}\" was not found on Kick"),
        ["Status.KickRetry"] = ("Sem conexão com a Kick (\"{0}\"). Tentando novamente...", "No connection to Kick (\"{0}\"). Trying again..."),
        ["Status.TwitchLost"] = ("Conexão com a Twitch perdida. Reconectando...", "Lost the connection to Twitch. Reconnecting..."),
        ["Status.YouTubeConnecting"] = ("Conectando ao canal \"{0}\" ...", "Connecting to channel \"{0}\" ..."),
        ["Status.YouTubeConnected"] = ("Conectado ao \"{0}\"", "Connected to \"{0}\""),
        ["Status.YouTubeOffline"] = ("Sem live em \"{0}\" no momento. Tentando novamente a cada {1}s...", "No live on \"{0}\" right now. Trying again every {1}s..."),
        ["Status.TikTokNotLive"] = ("\"{0}\" não está em live no TikTok no momento. Tentando novamente...", "\"{0}\" is not live on TikTok right now. Trying again..."),
        ["Status.TikTokError"] = ("Não foi possível conectar ao TikTok: {0}", "Could not connect to TikTok: {0}"),
        ["Status.TwitchConnecting"] = ("...CONECTANDO", "...CONNECTING"),
        ["Status.Help"] = ("AJUDA", "HELP"),
        ["Status.HelpText"] = ("para esconder a janela (Esconder / aparecer) use \"{0}\"", "to hide the window (Hide / show) use \"{0}\""),
        ["Status.Connection"] = ("CONEXÃO", "CONNECTION"),
    };
}

/// <summary>Uso em XAML: <c>Text="{l:T Chave}"</c>. O texto é resolvido uma vez, ao criar a janela.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(key);
}
